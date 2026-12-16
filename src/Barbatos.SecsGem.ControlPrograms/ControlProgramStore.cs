// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;

namespace Barbatos.SecsGem.ControlPrograms;

/// <summary>
/// Where the equipment keeps its control programs, and where an arriving one goes.
/// </summary>
/// <remarks>
/// <para>
/// Eight methods, one per primary the equipment end answers: decide whether a program may be sent,
/// take it whole or a block at a time, hand a named one back whole or a block at a time, list
/// them, abort a transfer, and report a revision. The two block methods came last and are
/// defaulted, so a store written before them answers every block request with "no such block" and
/// refuses every block sent - which is true of a store that cuts none and takes none.
/// </para>
/// <para>
/// <strong>This is the arrival point, not a notification</strong> - the same choice
/// <c>IWaferMapStore</c>, <c>IDataSetStore</c> and <c>ISubsystemStore</c> make, for the same reason:
/// an application that cares about a program needs the program, and a store method already has it,
/// can refuse it, and is awaited before the acknowledgement goes back.
/// </para>
/// <para>
/// <strong>Half of these can refuse and half cannot.</strong> S8F2 carries a <c>GRANT</c> and S8F4,
/// S8F8 and S8F14 carry an <c>ACKC8</c>, so the inquire, both sends and the abort all have
/// somewhere to put a no. S8F6, S8F10, S8F12 and S8F16 carry no code at all - a program, a block, a directory
/// and a revision are data and nothing else - so a program this machine does not have comes back as
/// an empty body, a block it does not have as a zero-length one, and an unknown revision as an
/// empty string.
/// </para>
/// <para>
/// Every method is awaited inside the transaction the host is waiting on, so none should be slow.
/// Writing a megabyte of firmware to flash while a host holds its T3 open is how a transfer times
/// out; keep the bytes and acknowledge.
/// </para>
/// </remarks>
public interface IControlProgramStore
{
    /// <summary>Decides whether a control program may be sent - S8F1.</summary>
    /// <param name="length">How long the host says it is - <c>LENGTH</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The grant.</returns>
    /// <remarks>
    /// <para>
    /// The cheap place to say no: after the grant come the program's bytes. The inquire carries
    /// <strong>only</strong> a length - no identifier - and its row is the
    /// "Boot/<em>Control</em> Program Load Inquire", so it is asked about the next transfer, whichever
    /// row brings it: the anonymous boot program in one S8F3, or a named program in a run of S8F7s.
    /// The grant does not know which until the bytes arrive.
    /// </para>
    /// <para>
    /// For a blocked send the length is also <strong>the end</strong>. S8F7 carries no
    /// <c>BLKEND</c>, and needs none: the block that brings what has arrived to this length is the
    /// last one.
    /// </para>
    /// </remarks>
    ValueTask<ControlProgramGrant> InquireAsync(uint length, CancellationToken cancellationToken);

    /// <summary>Takes the control program the host sent - S8F3.</summary>
    /// <param name="body">The program. Already copied out of the arriving message, so it is the store's to keep.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was accepted.</returns>
    /// <remarks>
    /// <strong>It arrives with no identifier</strong>, which is E5's shape and not an omission
    /// here: S8F3's whole body is a <c>CPBODY</c>. A machine has one boot program, so the send does
    /// not name it - while the request three functions later must. The asymmetry is worth knowing
    /// before designing a store around it.
    /// </remarks>
    ValueTask<ControlProgramAcknowledgement> SaveAsync(
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken);

    /// <summary>Takes one block of a named control program - S8F7.</summary>
    /// <param name="controlProgramId">Which program - <c>CPID</c>.</param>
    /// <param name="blockNumber">Which block - <c>BLKNUM</c>, as the host numbered it.</param>
    /// <param name="block">The block. Already copied out of the arriving message, so it is the store's to keep.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the block was taken - and, for the last one, whether the program was stored.</returns>
    /// <remarks>
    /// <para>
    /// <strong>Defaulted: refuses.</strong> A store written before this method takes no blocks,
    /// and <c>ACKC8</c>'s one refusal says so.
    /// </para>
    /// <para>
    /// <strong>The end is the grant's.</strong> S8F7 carries no <c>BLKEND</c> where S8F10 does,
    /// and the difference is not an omission: of the reference's four messages that carry a block,
    /// the two whose receiver was told a <c>LENGTH</c> first - this one and S13F9 - name no end,
    /// and the two whose receiver was not - S8F10 and S21F11 - name one. So a store takes blocks
    /// until what has arrived reaches the <c>LENGTH</c> it granted at S8F1, stores the program
    /// with that block, and refuses a block that would carry the total past it.
    /// </para>
    /// <para>
    /// <strong>A refused block changes nothing</strong>: the grant and the blocks already taken
    /// stand, so a host can send the right one, abort with S8F13 or start again with S8F1 - a new
    /// grant begins a new transfer and drops whatever the old one had taken. <c>ACKC8</c> has one
    /// refusal and no reason, so this is the most a host can be told, and it is enough to be safe.
    /// </para>
    /// <para>
    /// The shipped stores take blocks in order with the first setting the base, S21F11's two
    /// rules; refuse a block naming another program once a run has begun, since the grant is one;
    /// refuse the empty <c>CPID</c>, which names the boot program and is S8F3's; and hold what
    /// arrives in memory until the last block, because a transfer in flight writes nothing.
    /// </para>
    /// </remarks>
    ValueTask<ControlProgramAcknowledgement> SaveBlockAsync(
        string controlProgramId,
        uint blockNumber,
        ReadOnlyMemory<byte> block,
        CancellationToken cancellationToken)
        => ValueTask.FromResult(ControlProgramAcknowledgement.Denied);

    /// <summary>Hands back a named control program - S8F5.</summary>
    /// <param name="controlProgramId">Which program - <c>CPID</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Its bytes, or <see langword="null"/> when there is no such program.</returns>
    /// <remarks><see langword="null"/> goes out as a zero-length <c>CPBODY</c>, because S8F6 has no code to refuse with.</remarks>
    ValueTask<ReadOnlyMemory<byte>?> LoadAsync(string controlProgramId, CancellationToken cancellationToken);

    /// <summary>Hands back one block of a named control program - S8F9.</summary>
    /// <param name="controlProgramId">Which program - <c>CPID</c>.</param>
    /// <param name="blockNumber">Which block - <c>BLKNUM</c>, as the host named it.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The block, or <see langword="null"/> when the program has no such block or there is no such program.</returns>
    /// <remarks>
    /// <para>
    /// <strong>Defaulted: there is no such block.</strong> <see langword="null"/> goes out as a
    /// zero-length body, the shape every reply in this repository with no acknowledgement item says
    /// no with - S7F6, S7F26, S6F16, S6F20 and S6F28 - and S8F10 has none. It is told apart from the
    /// one block of an empty program, which comes back with its identifier, its number and
    /// <c>BLKEND</c> set.
    /// </para>
    /// <para>
    /// <strong>The store decides where counting starts and how long a block is</strong>, because the
    /// reference says neither: S8F9 carries a name and a number, and the reply carries the bytes. The
    /// two shipped stores count from <see cref="ControlProgramBlock.FirstNumber"/>, for the reason
    /// that type's remarks give, and cut blocks of their own <c>BlockSize</c>. What goes out is the
    /// block's own <see cref="ControlProgramBlock.ControlProgramId"/> and
    /// <see cref="ControlProgramBlock.Number"/>, so a store that answers a different block from the
    /// one it was asked for is caught by the host's echo check - the only correlation the row has.
    /// </para>
    /// </remarks>
    ValueTask<ControlProgramBlock?> LoadBlockAsync(
        string controlProgramId,
        uint blockNumber,
        CancellationToken cancellationToken)
        => ValueTask.FromResult<ControlProgramBlock?>(null);

    /// <summary>Lists the control programs this machine has - S8F11.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Their identifiers. Empty is a legitimate answer.</returns>
    /// <remarks>S8F11 carries no body, like the directory request in stream 7 and the one in stream 13.</remarks>
    ValueTask<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Aborts a transfer - S8F13.</summary>
    /// <param name="controlProgramId">Which program's transfer - <c>CPID</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was aborted.</returns>
    /// <remarks>
    /// <para>
    /// <strong>The transfer a <c>CPID</c> can name is a blocked send</strong>, which is the one
    /// transfer in the stream that carries one: S8F3 is anonymous, and S8F9 is a question asked one
    /// block at a time with nothing held between them. So the shipped stores abort a run of S8F7s
    /// only when the abort names its program, and an outstanding grant no block has yet named under
    /// any name - the reading this row had before the blocked send was served, kept because an
    /// anonymous transfer has no name to check.
    /// </para>
    /// <para>
    /// Aborting is not deleting. Stream 8 has no message that removes a control program from a
    /// machine - stream 7 has S7F17 for a process program and stream 8 has no equivalent - so one
    /// that deleted would be this library inventing a message. What a run had taken is dropped,
    /// because it was never a program.
    /// </para>
    /// </remarks>
    ValueTask<ControlProgramAcknowledgement> AbortAsync(
        string controlProgramId,
        CancellationToken cancellationToken);

    /// <summary>Reports what revision a control program is - S8F15.</summary>
    /// <param name="controlProgramId">Which program - <c>CPID</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Its revision - <c>SOFTREV</c> - or <see langword="null"/> when there is no such program.</returns>
    /// <remarks>
    /// The one transaction stream 8 has that stream 7 does not, and the only place <c>SOFTREV</c>
    /// appears in this package. It is defined, as an <c>A[20]</c>.
    /// </remarks>
    ValueTask<string?> RevisionAsync(string controlProgramId, CancellationToken cancellationToken);
}

/// <summary>
/// A control program store that keeps everything in memory.
/// </summary>
/// <remarks>
/// <para>
/// Enough for a simulator, a test, or a controller that passes firmware straight on to whatever
/// flashes it. A machine whose programs are real writes its own store; the interface is eight
/// methods, and there is no snapshot pair here on purpose - a control program is not state a
/// machine claims about itself, so it survives a restart through an implementation rather than
/// through a <c>Capture</c>, the same answer <c>IGemSpool</c> and <c>IDataSetStore</c> give.
/// </para>
/// <para>
/// <strong>The boot program is held under the empty identifier</strong>, which is this class's
/// choice and not E5's: S8F3 sends a program with no name, and something has to be done with it.
/// It is therefore <em>not</em> in the directory - S8F12 lists what a host can ask for by name, and
/// a nameless program is not one of those.
/// </para>
/// </remarks>
public sealed class ControlProgramInMemoryStore : IControlProgramStore
{
    /// <summary>The identifier the boot program is held under, because S8F3 does not carry one.</summary>
    public const string BootProgramId = "";

    private readonly ConcurrentDictionary<string, Held> _programs = new(StringComparer.Ordinal);
    private readonly object _gate = new();

    private int _blockSize = ControlProgramBlock.MaximumSize;
    private ControlProgramSendRun? _run;

    /// <summary>Gets or sets how many named programs may be held, not counting the boot program. Default 16.</summary>
    /// <remarks>An inquire beyond this is refused with <see cref="ControlProgramGrant.NoSpace"/>, which is what the code is for.</remarks>
    public int Capacity { get; set; } = 16;

    /// <summary>Gets or sets how large a program may be, in bytes. Default 4 MiB. Zero means no limit.</summary>
    /// <remarks>
    /// Checked against the <c>LENGTH</c> the inquire declares, which is the one number in stream 8
    /// a store can act on before the bytes arrive - and, unlike stream 13, a length this package
    /// <em>can</em> compare afterwards, because <c>CPBODY</c> has a format and therefore a byte
    /// count. A mismatch is refused with <see cref="ControlProgramAcknowledgement.Denied"/>, the
    /// only refusal <c>ACKC8</c> has.
    /// </remarks>
    public int MaxLength { get; set; } = 4 * 1024 * 1024;

    /// <summary>Gets how many programs are held, the boot program included.</summary>
    public int Count => _programs.Count;

    /// <summary>Gets or sets how long a block is, in bytes. Default and maximum <see cref="ControlProgramBlock.MaximumSize"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is below one or above <see cref="ControlProgramBlock.MaximumSize"/>.</exception>
    /// <remarks>
    /// This machine's choice and nothing a host sees: S8F9 names a program and a number, and the
    /// reply carries the bytes. Capped because a block is what this store allocates per request -
    /// see <see cref="ControlProgramBlock.MaximumSize"/>.
    /// </remarks>
    public int BlockSize
    {
        get => _blockSize;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, ControlProgramBlock.MaximumSize);
            _blockSize = value;
        }
    }

    /// <summary>Puts a named program in without a transaction, for a simulator or a test.</summary>
    /// <param name="controlProgramId">What it is called.</param>
    /// <param name="body">Its bytes.</param>
    /// <param name="revision">What revision it is - <c>SOFTREV</c>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="controlProgramId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// How a machine offers a program a host can go and fetch, which stream 8 has no message for:
    /// there is no "I have a new control program" primary, so a host finds out with S8F11.
    /// </remarks>
    public void Add(string controlProgramId, ReadOnlyMemory<byte> body, string revision = "")
    {
        ArgumentNullException.ThrowIfNull(controlProgramId);

        _programs[controlProgramId] = new Held(body, revision);
    }

    /// <summary>Gets a program, or <see langword="null"/> when there is none.</summary>
    /// <param name="controlProgramId">Which program. Empty for the boot program.</param>
    /// <returns>It.</returns>
    public ControlProgram? Find(string controlProgramId)
        => _programs.TryGetValue(controlProgramId, out var held)
            ? new ControlProgram { Id = controlProgramId, Body = held.Body }
            : null;

    /// <summary>Gets how long the last inquire said the program would be, or <see langword="null"/> when none has been granted.</summary>
    /// <remarks>
    /// Kept so <see cref="SaveAsync"/> can compare it with what arrives - see <see cref="MaxLength"/> -
    /// and so <see cref="SaveBlockAsync"/> knows which block is the last.
    /// </remarks>
    public uint? GrantedLength { get; private set; }

    /// <summary>Gets the program a blocked send has begun to fill, or <see langword="null"/> when no S8F7 has been taken under the grant.</summary>
    /// <remarks>Named by the run's first block; the grant itself names nothing.</remarks>
    public string? ReceivingProgramId
    {
        get
        {
            lock (_gate)
            {
                return _run?.Id;
            }
        }
    }

    /// <summary>Gets how many bytes the blocked send in progress has taken - nought when there is none.</summary>
    /// <remarks>The program is stored, and this goes back to nought, with the block that brings it to <see cref="GrantedLength"/>.</remarks>
    public long ReceivedLength
    {
        get
        {
            lock (_gate)
            {
                return _run?.Received ?? 0;
            }
        }
    }

    /// <inheritdoc />
    /// <remarks>A grant begins a new transfer, so one given here drops whatever a blocked send had taken under the last.</remarks>
    public ValueTask<ControlProgramGrant> InquireAsync(uint length, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            if (MaxLength > 0 && length > (uint)MaxLength)
            {
                return ValueTask.FromResult(ControlProgramGrant.NoSpace);
            }

            if (!_programs.ContainsKey(BootProgramId) && _programs.Count >= Capacity + 1)
            {
                return ValueTask.FromResult(ControlProgramGrant.NoSpace);
            }

            GrantedLength = length;
            _run = null;

            return ValueTask.FromResult(ControlProgramGrant.Accepted);
        }
    }

    /// <inheritdoc />
    public ValueTask<ControlProgramAcknowledgement> SaveAsync(
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            if (GrantedLength is null || _run is not null)
            {
                // Nothing was granted, so nothing was offered - or a blocked send of a named
                // program is already spending the grant, and this would be a second transfer on
                // it. ACKC8 has one refusal and no way to say which of these happened, which is the
                // limit of the item rather than of this store.
                return ValueTask.FromResult(ControlProgramAcknowledgement.Denied);
            }

            if (GrantedLength != (uint)body.Length)
            {
                // The check stream 13 could not make: there, LENGTH had nothing to measure against
                // because DSDATA has no format. Here CPBODY is a B, so the bytes have a count.
                GrantedLength = null;

                return ValueTask.FromResult(ControlProgramAcknowledgement.Denied);
            }

            GrantedLength = null;
            _programs[BootProgramId] = new Held(body, string.Empty);

            return ValueTask.FromResult(ControlProgramAcknowledgement.Accepted);
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// The program is stored with the block that brings what has arrived to
    /// <see cref="GrantedLength"/>, joined into one array - the shape every program here is held in,
    /// S8F3's included. Until then the blocks are held as they came, and nothing is in
    /// <see cref="Find"/> or the directory.
    /// </para>
    /// <para>
    /// A program sent this way <strong>has no revision</strong>: S8F7 carries no <c>SOFTREV</c>,
    /// and the one a replaced program had described the bytes it replaced - the reason a stream 15
    /// send clears a recipe's version. <see cref="Capacity"/> is checked at the first block, which
    /// is the first moment a name is known: a new program beyond it is refused there.
    /// </para>
    /// </remarks>
    public ValueTask<ControlProgramAcknowledgement> SaveBlockAsync(
        string controlProgramId,
        uint blockNumber,
        ReadOnlyMemory<byte> block,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(controlProgramId);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            if (GrantedLength is not { } granted || controlProgramId.Length == 0)
            {
                return ValueTask.FromResult(ControlProgramAcknowledgement.Denied);
            }

            if (_run is null && !_programs.ContainsKey(controlProgramId) && NamedCount() >= Capacity)
            {
                return ValueTask.FromResult(ControlProgramAcknowledgement.Denied);
            }

            if (!ControlProgramSendRun.TryAdmit(_run, granted, controlProgramId, blockNumber, block.Length, out var run))
            {
                // Out of order, another program's, or past the grant. Nothing changes: the run and
                // the grant stand for the block that should have come.
                return ValueTask.FromResult(ControlProgramAcknowledgement.Denied);
            }

            if (!run.Completes(block.Length, granted))
            {
                run.Take(block);
                _run = run;

                return ValueTask.FromResult(ControlProgramAcknowledgement.Accepted);
            }

            _programs[controlProgramId] = new Held(ControlProgramSendRun.Join(run.With(block)), string.Empty);
            _run = null;
            GrantedLength = null;

            return ValueTask.FromResult(ControlProgramAcknowledgement.Accepted);
        }
    }

    /// <inheritdoc />
    public ValueTask<ReadOnlyMemory<byte>?> LoadAsync(
        string controlProgramId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(controlProgramId);
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult<ReadOnlyMemory<byte>?>(
            _programs.TryGetValue(controlProgramId, out var held) ? held.Body : null);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Counts from <see cref="ControlProgramBlock.FirstNumber"/> and cuts <see cref="BlockSize"/>
    /// bytes at a time. The boot program has no name, so no block of it can be asked for - the same
    /// reason it is write-only to S8F5.
    /// </remarks>
    public ValueTask<ControlProgramBlock?> LoadBlockAsync(
        string controlProgramId,
        uint blockNumber,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(controlProgramId);
        cancellationToken.ThrowIfCancellationRequested();

        if (controlProgramId.Length == 0
            || !_programs.TryGetValue(controlProgramId, out var held)
            || !ControlProgramCodec.TrySlice(held.Body.Length, _blockSize, blockNumber, out var offset, out var count, out var last))
        {
            return ValueTask.FromResult<ControlProgramBlock?>(null);
        }

        return ValueTask.FromResult<ControlProgramBlock?>(new ControlProgramBlock
        {
            ControlProgramId = controlProgramId,
            Number = blockNumber,
            IsLast = last,
            Body = held.Body.Slice((int)offset, count),
        });
    }

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Sorted, so a host can diff two listings - and the boot program left out, because it has
        // no name for a host to ask with.
        IReadOnlyList<string> identifiers =
        [
            .. _programs.Keys
                .Where(id => id.Length > 0)
                .Order(StringComparer.Ordinal),
        ];

        return ValueTask.FromResult(identifiers);
    }

    /// <inheritdoc />
    public ValueTask<ControlProgramAcknowledgement> AbortAsync(
        string controlProgramId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(controlProgramId);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            if (GrantedLength is null
                || (_run is not null && !string.Equals(_run.Id, controlProgramId, StringComparison.Ordinal)))
            {
                // No transfer, or a blocked send of some other program: this abort names a
                // transfer that is not the one in progress, so nothing is aborted.
                return ValueTask.FromResult(ControlProgramAcknowledgement.Denied);
            }

            // Aborting forgets the grant and whatever a blocked send had taken, and keeps what is
            // already stored: stream 8 has no message that deletes a program, so an abort that
            // threw one away would be inventing one.
            GrantedLength = null;
            _run = null;

            return ValueTask.FromResult(ControlProgramAcknowledgement.Accepted);
        }
    }

    /// <inheritdoc />
    public ValueTask<string?> RevisionAsync(string controlProgramId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(controlProgramId);
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult(
            _programs.TryGetValue(controlProgramId, out var held) && held.Revision.Length > 0
                ? held.Revision
                : null);
    }

    /// <summary>How many named programs are held - every one but the boot program.</summary>
    private int NamedCount() => _programs.Count - (_programs.ContainsKey(BootProgramId) ? 1 : 0);

    /// <summary>A held program: its bytes and what revision it is.</summary>
    private sealed record Held(ReadOnlyMemory<byte> Body, string Revision);
}
