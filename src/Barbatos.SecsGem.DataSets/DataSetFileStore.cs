// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Buffers.Binary;
using Barbatos.SecsGem.Internal;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGem.DataSets;

/// <summary>A data set store that outlives the process, with each data set in a file of its own.</summary>
/// <remarks>
/// <para>
/// A data set is written under a temporary name and renamed, so a file is a whole data set or there is none.
/// The name of the file is a number: what the data set is called came from the other end and is kept inside, so
/// it can never become part of a path.
/// </para>
/// <para>
/// <strong>Only what a data set is stays in memory.</strong> What is in it is read from the disk when the other
/// end opens it, and is in memory until it is closed.
/// </para>
/// <para>
/// An offer replaces a data set of the same name, one that this end's own application put there too. Set
/// <see cref="AcceptsOffers"/> to <see langword="false"/> where nothing may be sent.
/// </para>
/// <para>One store to a directory. Two would give two data sets one number.</para>
/// </remarks>
public sealed class DataSetFileStore : IDataSetStore, IDisposable
{
    /// <summary>The extension a finished data set has.</summary>
    public const string RecordExtension = ".dataset";

    /// <summary>The first field of a file, which says how to read the rest.</summary>
    /// <remarks>The files of before had no such field and held an encoded item. They are left alone.</remarks>
    private const string Layout = "data-set-2";

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly SortedDictionary<string, Held> _dataSets = new(StringComparer.Ordinal);
    private readonly DataSetStoreRules _rules = new();
    private readonly DurableRecordDirectory _records;
    private readonly ILogger _logger;
    private long _next;

    /// <summary>Opens a store over a directory and takes up what is in it.</summary>
    /// <param name="directory">Where the data sets are. It is created when it is not there.</param>
    /// <param name="logger">Diagnostics. <see langword="null"/> discards them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="directory"/> is <see langword="null"/>.</exception>
    /// <exception cref="IOException">The directory cannot be created or read.</exception>
    /// <remarks>A file this version cannot read is left where it is.</remarks>
    public DataSetFileStore(string directory, ILogger<DataSetFileStore>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(directory);

        _logger = logger ?? NullLogger<DataSetFileStore>.Instance;
        _records = new DurableRecordDirectory(directory, RecordExtension, _logger);

        foreach (var (sequence, path) in _records.Records())
        {
            _next = sequence + 1;

            if (Read(sequence, path) is not { } held)
            {
                _logger.LogWarning("The file {Path} is not a data set this version can read. It was left alone.", path);
                continue;
            }

            if (_dataSets.TryGetValue(held.What.Name, out var older))
            {
                _logger.LogWarning("Two files are data set {Name}. The older, number {Number}, is deleted.", held.What.Name, older.Sequence);
                _records.Delete(older.Sequence);
            }

            _dataSets[held.What.Name] = held;
        }
    }

    /// <summary>Gets how many data sets it takes. 1000 unless it is set.</summary>
    /// <remarks>A directory that already has more keeps them all, and takes no new one.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The value is not positive.</exception>
    public int MaximumDataSets
    {
        get => _rules.MaximumDataSets;
        init => _rules.MaximumDataSets = value;
    }

    /// <summary>Gets whether the other end may send data sets here. It may unless this is set.</summary>
    public bool AcceptsOffers
    {
        get => _rules.AcceptsOffers;
        init => _rules.AcceptsOffers = value;
    }

    /// <summary>Gets the directory, as a full path.</summary>
    public string Directory => _records.Path;

    /// <summary>Lists what there is, by name.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The data sets, without what is in them.</returns>
    /// <remarks>Stream 13 has no message for this. The other end has to know the names some other way.</remarks>
    public ValueTask<IReadOnlyList<DataSetDescription>> ListAsync(CancellationToken cancellationToken = default)
        => GuardAsync<IReadOnlyList<DataSetDescription>>(() => [.. _dataSets.Values.Select(static held => held.What)], cancellationToken);

    /// <summary>Puts a data set in the store. One of the same name is replaced.</summary>
    /// <param name="dataSet">The data set.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once the data set is on the disk.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="dataSet"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The store is full.</exception>
    /// <exception cref="IOException">The data set could not be written. The store is as it was.</exception>
    public ValueTask PutAsync(DataSet dataSet, CancellationToken cancellationToken = default) => SaveAsync(dataSet, cancellationToken);

    /// <summary>Takes a data set out of the store. Whoever has it open reads it to the end.</summary>
    /// <param name="name">Which.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether there was one.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    /// <exception cref="IOException">The disk did not let it go. It is still here.</exception>
    public ValueTask<bool> DeleteAsync(string name, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(name);

        return GuardAsync(
            () =>
            {
                if (!_dataSets.TryGetValue(name, out var held))
                {
                    return false;
                }

                _records.Delete(held.Sequence);

                // A data set said to be gone and still on the disk would be back after a restart.
                if (File.Exists(_records.PathFor(held.Sequence)))
                {
                    throw new IOException($"Data set '{name}' could not be deleted from the disk, and is still here.");
                }

                return _dataSets.Remove(name);
            },
            cancellationToken);
    }

    /// <inheritdoc/>
    /// <exception cref="IOException">The data set is here and could not be read.</exception>
    public async ValueTask<DataSetResult> GetAsync(string name, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(name);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (!_dataSets.TryGetValue(name, out var held))
            {
                return DataSetResult.Refused(DataSetAcknowledgement.UnknownDataSet);
            }

            var bytes = new ChunkedBytes(await _records.ReadTailAsync(
                held.Sequence,
                held.Offset,
                (int)held.What.Length,
                ChunkedBytes.ChunkSize,
                cancellationToken).ConfigureAwait(false));

            var ends = held.What.RecordType is DataSetRecordType.Discrete
                ? await ReadEndsAsync(held, cancellationToken).ConfigureAwait(false)
                : null;

            return DataSetResult.Found(new DataSet
            {
                Name = held.What.Name,
                Kind = held.What.Kind,
                Content = new DataSetContent(bytes, ends),
            });
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc/>
    public ValueTask<DataSetAcknowledgement> InquireAsync(string name, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(name);

        return GuardAsync(() => _rules.Inquire(Others(name)), cancellationToken);
    }

    /// <inheritdoc/>
    public ValueTask<LargeProcessProgramAcknowledgement> InquireProgramAsync(string name, DataSetKind kind, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(name);

        return GuardAsync(() => _rules.InquireProgram(Others(name)), cancellationToken);
    }

    /// <inheritdoc/>
    public ValueTask<LargeProcessProgramAcknowledgement> PrepareProgramAsync(string name, DataSetKind kind, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(name);

        return GuardAsync(() => DataSetStoreRules.Prepare(_dataSets.GetValueOrDefault(name)?.What.Kind, kind), cancellationToken);
    }

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">The store has become full since the data set was offered.</exception>
    /// <exception cref="IOException">The data set could not be written. The store is as it was.</exception>
    public async ValueTask SaveAsync(DataSet dataSet, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dataSet);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            _rules.RequireRoom(dataSet.Name, Others(dataSet.Name));

            // One that is replaced keeps its number, so the rename that puts the new one there is what takes
            // the old one away.
            var sequence = _dataSets.TryGetValue(dataSet.Name, out var held) ? held.Sequence : _next;
            var content = dataSet.Content;

            ReadOnlyMemory<byte>[] fields =
            [
                DurableRecordDirectory.Bytes(Layout),
                DurableRecordDirectory.Bytes(dataSet.Name),
                DurableRecordDirectory.Bytes((uint)dataSet.Kind),
                DurableRecordDirectory.Bytes((uint)content.RecordType),
                DurableRecordDirectory.Bytes((uint)content.RecordCount),
            ];

            // The bytes come first, so that they are read back in the chunks they are kept in. The lengths of
            // the records are after them.
            await _records.WriteRecordAsync(sequence, fields, [.. content.Chunks, .. WriteLengths(content).Chunks], cancellationToken)
                .ConfigureAwait(false);

            _next = Math.Max(_next, sequence + 1);
            _dataSets[dataSet.Name] = Read(sequence, _records.PathFor(sequence))
                ?? throw new IOException($"Data set '{dataSet.Name}' was written and could not be read back.");
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Releases the store. What is on the disk stays there.</summary>
    public void Dispose() => _gate.Dispose();

    private static ChunkedBytes WriteLengths(DataSetContent content)
    {
        var lengths = new ChunkedBytesBuilder();
        Span<byte> length = stackalloc byte[sizeof(int)];

        for (var i = 0; i < content.RecordCount; i++)
        {
            BinaryPrimitives.WriteInt32BigEndian(length, content.GetRecordLength(i));
            lengths.Append(length);
        }

        return lengths.Build();
    }

    private async ValueTask<IReadOnlyList<long>> ReadEndsAsync(Held held, CancellationToken cancellationToken)
    {
        var chunks = await _records.ReadTailAsync(
            held.Sequence,
            held.Offset + held.What.Length,
            held.RecordCount * sizeof(int),
            ChunkedBytes.ChunkSize,
            cancellationToken).ConfigureAwait(false);

        List<long> ends = new(held.RecordCount);
        var end = 0L;

        foreach (var chunk in chunks)
        {
            for (var at = 0; at < chunk.Length; at += sizeof(int))
            {
                var length = BinaryPrimitives.ReadInt32BigEndian(chunk.Span[at..]);

                if (length < 0)
                {
                    throw Damaged(held);
                }

                end += length;
                ends.Add(end);
            }
        }

        // Read as they are, records that do not add up would be cut in the wrong places.
        return end == held.What.Length ? ends : throw Damaged(held);
    }

    private static IOException Damaged(Held held)
        => new($"The records of data set '{held.What.Name}' are not as long as the data set is.");

    private async ValueTask<T> GuardAsync<T>(Func<T> work, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            return work();
        }
        finally
        {
            _gate.Release();
        }
    }

    private int Others(string name) => _dataSets.Count - (_dataSets.ContainsKey(name) ? 1 : 0);

    private Held? Read(long sequence, string path)
    {
        if (_records.TryReadFields(path) is not ({ Count: 5 } fields, { } length, var offset)
            || DurableRecordDirectory.Text(fields[0]) != Layout
            || DurableRecordDirectory.Number(fields[2]) is not { } kind
            || kind > (uint)DataSetKind.FormattedProcessProgram
            || DurableRecordDirectory.Number(fields[3]) is not { } recordType
            || recordType > (uint)DataSetRecordType.Discrete
            || DurableRecordDirectory.Number(fields[4]) is not { } count
            || count * (long)sizeof(int) > length)
        {
            return null;
        }

        return new Held(
            sequence,
            new DataSetDescription
            {
                Name = DurableRecordDirectory.Text(fields[1]),
                Kind = (DataSetKind)kind,
                RecordType = (DataSetRecordType)recordType,
                Length = length - (count * (long)sizeof(int)),
            },
            (int)count,
            offset);
    }

    private sealed record Held(long Sequence, DataSetDescription What, int RecordCount, long Offset);
}
