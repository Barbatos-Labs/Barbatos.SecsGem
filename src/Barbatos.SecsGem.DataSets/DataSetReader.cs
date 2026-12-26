// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.DataSets;

/// <summary>A data set of the other end's that this end has open.</summary>
/// <remarks>
/// Read it until <see cref="DataSetBlock.IsEnd"/> and dispose it, which closes it. One read at a time: each
/// goes on where the last one stopped.
/// </remarks>
public sealed class DataSetReader : IAsyncDisposable
{
    private readonly DataSetPeer _peer;
    private bool _isClosed;

    internal DataSetReader(DataSetPeer peer, uint handle, string name, DataSetRecordType recordType, uint recordLength)
    {
        _peer = peer;
        Handle = handle;
        Name = name;
        RecordType = recordType;
        RecordLength = recordLength;
    }

    /// <summary>Gets the number this end gave it - <c>HANDLE</c>.</summary>
    public uint Handle { get; }

    /// <summary>Gets what it is called - <c>DSNAME</c>.</summary>
    public string Name { get; }

    /// <summary>Gets whether it is divided into records - <c>RTYPE</c>.</summary>
    public DataSetRecordType RecordType { get; }

    /// <summary>Gets how long a record can be - <c>RECLEN</c>.</summary>
    /// <remarks>What it means for a stream is not printed. This library sends how much it gives at once.</remarks>
    public uint RecordLength { get; }

    /// <summary>Reads on - S13F5, answered by S13F6.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What was read.</returns>
    /// <exception cref="ObjectDisposedException">It is closed.</exception>
    /// <exception cref="SecsException">The reply could not be read, or is about another handle.</exception>
    /// <remarks>
    /// As many bytes as <see cref="DataSetOptions.ReadLength"/> says are asked for, or as a record needs.
    /// </remarks>
    public async ValueTask<DataSetBlock> ReadAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_isClosed, this);

        var content = new DataSetContentBuilder();
        var (code, checkpoint) = await _peer.ReadAsync(this, content, cancellationToken).ConfigureAwait(false);

        return new DataSetBlock(code, checkpoint, content.Build(RecordType));
    }

    /// <summary>Closes it - S13F7, answered by S13F8. The second time does nothing.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What was said. <see cref="DataSetAcknowledgement.NotOpen"/> when the other end had closed it already.</returns>
    /// <exception cref="SecsException">The reply could not be read, or is about another handle.</exception>
    public async ValueTask<DataSetAcknowledgement> CloseAsync(CancellationToken cancellationToken = default)
    {
        if (_isClosed)
        {
            return DataSetAcknowledgement.Accepted;
        }

        _isClosed = true;

        return await _peer.CloseAsync(this, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Closes it, unless that was done.</summary>
    /// <returns>A task that completes once it is closed, or cannot be.</returns>
    /// <remarks>
    /// It does not throw. A data set that was read has been read, and one that cannot be closed is closed by the
    /// other end when the link breaks, or in time.
    /// </remarks>
    public async ValueTask DisposeAsync()
    {
        try
        {
            await CloseAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            _peer.LogNotClosed(this, exception);
        }
    }
}
