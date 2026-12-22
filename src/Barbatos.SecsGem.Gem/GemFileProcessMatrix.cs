// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Internal;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGem.Gem;

/// <summary>
/// A material and process program matrix that outlives the process, by keeping it in a file.
/// </summary>
/// <remarks>
/// <para>
/// It follows the rules of <see cref="GemInMemoryProcessMatrix"/>. The whole matrix and the selected
/// mode are one record, which is written under a temporary name and committed with a rename. So an
/// S7F11 that moves material between ten programs is on the disk whole or not at all.
/// </para>
/// <para>
/// A record this version cannot read is left where it is and logged, and the matrix opens without
/// it. Give the matrix a directory of its own: whatever opens a directory removes the unfinished
/// writes in it.
/// </para>
/// </remarks>
public sealed class GemFileProcessMatrix : IGemProcessMatrix
{
    /// <summary>The extension a finished matrix record carries.</summary>
    public const string RecordExtension = ".processmatrix";

    /// <summary>The extension appended to any file while it is being written.</summary>
    public const string PartialExtension = DurableRecordDirectory.PartialExtension;

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly DurableRecordDirectory _records;
    private readonly ILogger _logger;
    private readonly long _sequence;

    private GemProcessMatrixMap _map = GemProcessMatrixMap.Empty;

    /// <summary>Opens the matrix in a directory, taking over the one that is there.</summary>
    /// <param name="directory">Where the record lives. Created if it does not exist.</param>
    /// <param name="logger">Diagnostics. <see langword="null"/> discards them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="directory"/> is <see langword="null"/>.</exception>
    /// <exception cref="IOException">The directory cannot be created or read.</exception>
    public GemFileProcessMatrix(string directory, ILogger<GemFileProcessMatrix>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(directory);

        _logger = logger ?? NullLogger<GemFileProcessMatrix>.Instance;
        _records = new DurableRecordDirectory(directory, RecordExtension, _logger);

        foreach (var (sequence, path) in _records.Records())
        {
            if (Read(path) is { } held)
            {
                (_map, Mode) = held;
                _sequence = sequence;
            }
            else
            {
                // The next write goes beside it and not over it.
                _logger.LogWarning("The matrix record {Path} could not be read, and was left alone.", path);
                _sequence = sequence + 1;
            }
        }

        if (_map.Count > 0 || _records.Swept > 0)
        {
            _logger.LogInformation(
                "Matrix directory {Directory} opened with {Materials} material(s) and {Partial} unfinished write(s) removed.",
                Directory,
                _map.Count,
                _records.Swept);
        }
    }

    /// <summary>Gets the directory the record lives in, as a full path.</summary>
    public string Directory => _records.Path;

    /// <summary>Gets or sets how many materials may be in the matrix at once.</summary>
    public int Capacity { get; set; } = 4096;

    /// <summary>Gets or sets the MMODE values this machine has. None by default, so S7F15 is refused.</summary>
    /// <remarks>
    /// What the machine has, so it is set on every start and never written down.
    /// </remarks>
    public IReadOnlyCollection<byte> Modes { get; set; } = [];

    /// <summary>Gets the MMODE a host selected last, or <see langword="null"/> when none has.</summary>
    /// <remarks>
    /// Kept through a restart. After an upgrade it may be a mode that <see cref="Modes"/> no longer
    /// has.
    /// </remarks>
    public byte? Mode { get; private set; }

    /// <summary>Gets how many materials are in the matrix.</summary>
    public int Count => Volatile.Read(ref _map).Count;

    /// <inheritdoc/>
    public ValueTask<string?> FindProgramAsync(string material, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(material);

        return ValueTask.FromResult(Volatile.Read(ref _map).Find(material));
    }

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<GemProcessMatrixEntry>> ListAsync(CancellationToken cancellationToken)
        => ValueTask.FromResult(Volatile.Read(ref _map).Entries());

    /// <inheritdoc/>
    /// <exception cref="IOException">The disk refused the write. Nothing changed.</exception>
    public async ValueTask<GemProcessProgramAcknowledgement> UpdateAsync(
        IReadOnlyList<GemProcessMatrixEntry> entries,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entries);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            var acknowledgement = _map.Update(entries, Capacity, out var updated);
            await KeepAsync(updated, Mode, cancellationToken).ConfigureAwait(false);

            return acknowledgement;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc/>
    /// <exception cref="IOException">The disk refused the write. Nothing changed.</exception>
    public async ValueTask<GemProcessProgramAcknowledgement> DeleteAsync(
        IReadOnlyList<GemProcessMatrixEntry> entries,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entries);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            var acknowledgement = _map.Delete(entries, out var updated);
            await KeepAsync(updated, Mode, cancellationToken).ConfigureAwait(false);

            return acknowledgement;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc/>
    /// <exception cref="IOException">The disk refused the write. Nothing changed.</exception>
    public async ValueTask<GemProcessProgramAcknowledgement> SelectModeAsync(byte mode, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (!Modes.Contains(mode))
            {
                return GemProcessProgramAcknowledgement.ModeUnsupported;
            }

            await KeepAsync(_map, mode, cancellationToken).ConfigureAwait(false);

            return GemProcessProgramAcknowledgement.Accepted;
        }
        finally
        {
            _gate.Release();
        }
    }

    // ---------------------------------------------------------------- the file

    // The disk first and memory second, so a write that is refused changes neither.
    private async ValueTask KeepAsync(GemProcessMatrixMap map, byte? mode, CancellationToken cancellationToken)
    {
        if (ReferenceEquals(map, _map) && mode == Mode)
        {
            return;
        }

        List<ReadOnlyMemory<byte>> fields = [mode is { } selected ? new[] { selected } : default];

        foreach (var entry in map.Entries())
        {
            foreach (var material in entry.Materials)
            {
                fields.Add(DurableRecordDirectory.Bytes(material));
                fields.Add(DurableRecordDirectory.Bytes(entry.ProgramId));
            }
        }

        await _records.WriteRecordAsync(_sequence, fields, (ReadOnlyMemory<byte>?)null, cancellationToken).ConfigureAwait(false);

        Volatile.Write(ref _map, map);
        Mode = mode;
    }

    private (GemProcessMatrixMap Map, byte? Mode)? Read(string path)
    {
        if (_records.TryReadRecord(path) is not { Tail: null, Fields: { } fields }
            || fields.Count % 2 == 0
            || fields[0].Length > 1)
        {
            return null;
        }

        List<GemProcessMatrixEntry> entries = [];

        for (var i = 1; i < fields.Count; i += 2)
        {
            entries.Add(new GemProcessMatrixEntry(
                DurableRecordDirectory.Text(fields[i + 1]),
                [DurableRecordDirectory.Text(fields[i])]));
        }

        var map = GemProcessMatrixMap.Empty;

        // The same rules as a message, except that a machine may have lowered its capacity since.
        return entries.Count > 0
            && GemProcessMatrixMap.Empty.Update(entries, int.MaxValue, out map) != GemProcessProgramAcknowledgement.Accepted
                ? null
                : (map, fields[0].Length == 0 ? null : fields[0][0]);
    }
}
