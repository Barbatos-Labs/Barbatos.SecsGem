// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;

namespace Barbatos.SecsGem.Gem;

/// <summary><c>GRANT</c> - the answer to an inquire, at S2F2 and S2F40.</summary>
/// <remarks>
/// <strong>Not <see cref="GemMultiBlockGrant"/>, which is <c>GRANT6</c>.</strong> Two items, two
/// tables, two types: <c>GRANT</c> names four codes and reserves 4 to 63, where <c>GRANT6</c> names
/// three. The extra one is <see cref="DuplicateOrInvalid"/>, which a stream 6 grant has no room for
/// because nothing there is being named.
/// </remarks>
public enum GemGrant : byte
{
    /// <summary>OK, will accept.</summary>
    Accepted = 0,

    /// <summary>Busy, try again.</summary>
    Busy = 1,

    /// <summary>No space available.</summary>
    NoSpace = 2,

    /// <summary>Duplicate identifier, or one this equipment will not take.</summary>
    DuplicateOrInvalid = 3,

    /// <summary>A code E5 reserves for the equipment and does not name.</summary>
    Other = 4,
}

/// <summary><c>SPAACK</c> - the answer to a service program send, S2F4.</summary>
/// <remarks>
/// One refusal for the whole of 1 to 63. The arriving byte is logged by the host when it is not 1,
/// because a machine may mean something by it.
/// </remarks>
public enum GemServiceProgramAcknowledgement : byte
{
    /// <summary>Everything correct.</summary>
    Accepted = 0,

    /// <summary>Error, with no reason the item can carry.</summary>
    Error = 1,
}

/// <summary><c>CSAACK</c> - the answer to a request to run a service program, S2F8.</summary>
public enum GemServiceProgramRunAcknowledgement : byte
{
    /// <summary>Everything correct: the machine is running it.</summary>
    Accepted = 0,

    /// <summary>Busy. The same request may be taken later.</summary>
    Busy = 1,

    /// <summary>The machine has no program of that name.</summary>
    NoSuchProgram = 2,

    /// <summary>Invalid data: the machine has the program and it is not one it can run.</summary>
    InvalidData = 3,

    /// <summary>A code from 4 up, which is reserved.</summary>
    Other = 4,
}

/// <summary>What running a service program came to: whether it ran, and what it produced.</summary>
/// <remarks>
/// The two stores in this package keep one of these per program until the program is replaced or the
/// process ends. <strong>The results are held encoded</strong>, so the item given to
/// <see cref="Completed"/> stays the caller's and every reader gets one of its own.
/// </remarks>
public sealed class GemServiceProgramRun
{
    private readonly ReadOnlyMemory<byte> _results;

    private GemServiceProgramRun(GemServiceProgramRunAcknowledgement acknowledgement, ReadOnlyMemory<byte> results)
    {
        Acknowledgement = acknowledgement;
        _results = results;
    }

    /// <summary>Gets <c>CSAACK</c>.</summary>
    public GemServiceProgramRunAcknowledgement Acknowledgement { get; }

    /// <summary>Gets whether the program ran.</summary>
    public bool IsAccepted => Acknowledgement == GemServiceProgramRunAcknowledgement.Accepted;

    /// <summary>The program ran.</summary>
    /// <param name="results">
    /// <c>SPR</c>: one item in any format but a list, or <see langword="null"/> when it produced
    /// nothing. Copied, and still the caller's to dispose.
    /// </param>
    /// <returns>The run.</returns>
    /// <exception cref="ArgumentException"><paramref name="results"/> is a list.</exception>
    public static GemServiceProgramRun Completed(SecsItem? results = null)
    {
        if (results is { IsList: true })
        {
            throw new ArgumentException("SPR is one item and never a list.", nameof(results));
        }

        return new GemServiceProgramRun(
            GemServiceProgramRunAcknowledgement.Accepted,
            results is null ? default : results.ToByteArray());
    }

    /// <summary>The program did not run.</summary>
    /// <param name="acknowledgement">Why.</param>
    /// <returns>The refusal.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="acknowledgement"/> is an acceptance.</exception>
    public static GemServiceProgramRun Refuse(GemServiceProgramRunAcknowledgement acknowledgement)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(
            (byte)acknowledgement,
            (byte)GemServiceProgramRunAcknowledgement.Accepted);

        return new GemServiceProgramRun(acknowledgement, default);
    }

    /// <summary>Gets what the program produced.</summary>
    /// <returns><c>SPR</c>, the caller's to dispose, or <see langword="null"/> when it produced nothing.</returns>
    public SecsItem? ReadResults() => _results.IsEmpty ? null : SecsItem.Decode(_results);
}

/// <summary>
/// Where a piece of equipment keeps its service programs - E5's stream 2, S2F1 to S2F12.
/// </summary>
/// <remarks>
/// <para>
/// <strong>A service program is not a recipe, because it runs.</strong> Stream 7 can send a recipe,
/// fetch it, verify it and delete it; stream 2 can send a service program, fetch it, <em>run</em> it
/// and read what it produced. S2F7 and S2F9 have no stream 7 equivalent, which is why this is a
/// capability of its own rather than a second flavour of <see cref="IGemProcessProgramStore"/>.
/// </para>
/// <para>
/// Named by text, <c>SPID</c>, and made of bytes, <c>SPD</c>. What the bytes mean is between the
/// machine and whoever writes programs for it.
/// </para>
/// </remarks>
public interface IGemServiceProgramStore
{
    /// <summary>Answers S2F1 - may the host send program <paramref name="id"/>.</summary>
    /// <param name="id">SPID.</param>
    /// <param name="length">LENGTH, in bytes, as the host declared it.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>GRANT.</returns>
    ValueTask<GemGrant> InquireAsync(string id, int length, CancellationToken cancellationToken);

    /// <summary>Takes the program the host was granted permission to send - S2F3.</summary>
    /// <param name="id">The SPID from the inquire this send answers.</param>
    /// <param name="program">SPD. Valid only until this returns, so a store that keeps it copies it.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>SPAACK.</returns>
    /// <remarks>
    /// <strong>S2F3 carries no SPID</strong>, only the program, so the identifier is the one from the
    /// S2F1 before it. A host that sends S2F3 without an inquire is refused, because there is nothing
    /// to file the program under.
    /// </remarks>
    ValueTask<GemServiceProgramAcknowledgement> SaveAsync(
        string id,
        ReadOnlyMemory<byte> program,
        CancellationToken cancellationToken);

    /// <summary>Hands back a program - S2F5.</summary>
    /// <param name="id">SPID.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>SPD, or <see langword="null"/> for a program this machine does not have.</returns>
    ValueTask<ReadOnlyMemory<byte>?> LoadAsync(string id, CancellationToken cancellationToken);

    /// <summary>Runs a program - S2F7.</summary>
    /// <param name="id">SPID.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>CSAACK.</returns>
    /// <remarks>
    /// Accepted means the machine started it, not that it finished: S2F9 is how a host asks what it
    /// produced. Nothing in the row carries a duration, so a store that would block belongs behind
    /// its own queue.
    /// </remarks>
    ValueTask<GemServiceProgramRunAcknowledgement> RunAsync(string id, CancellationToken cancellationToken);

    /// <summary>Hands back what a run produced - S2F9.</summary>
    /// <param name="id">SPID.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>
    /// SPR, one item that is not a list, or <see langword="null"/> for a program that has not run or
    /// produced nothing. <strong>Consumed</strong>: it goes into the reply, which disposes it, so
    /// return a fresh one each time.
    /// </returns>
    ValueTask<SecsItem?> ResultsAsync(string id, CancellationToken cancellationToken);

    /// <summary>Lists what this machine holds - S2F11.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Every SPID, in whatever order the store keeps them.</returns>
    ValueTask<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken);
}

/// <summary>A service program store in memory, for a machine with nowhere else to put them.</summary>
/// <remarks>
/// <para>
/// The counterpart of <see cref="GemInMemoryProcessProgramStore"/> and useful for the same two
/// things: getting a machine talking before its storage exists, and tests.
/// </para>
/// <para>
/// <strong>It cannot run anything</strong>, so <see cref="Run"/> refuses by default: a store that was
/// never told how to run a program would be claiming one had started when nothing did.
/// </para>
/// </remarks>
public sealed class GemInMemoryServiceProgramStore : IGemServiceProgramStore
{
    private readonly ConcurrentDictionary<string, byte[]> _programs = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, GemServiceProgramRun> _runs = new(StringComparer.Ordinal);

    /// <summary>Gets or sets how many programs may be stored at once.</summary>
    public int Capacity { get; set; } = 64;

    /// <summary>Gets or sets how many bytes a program may be.</summary>
    /// <remarks>
    /// The store's own limit, and what lets <see cref="InquireAsync"/> answer
    /// <see cref="GemGrant.NoSpace"/> before the program arrives, which is the point of the inquire.
    /// </remarks>
    public int MaxLength { get; set; } = 64 * 1024;

    /// <summary>Gets or sets what runs a program, given its identifier and its bytes.</summary>
    /// <remarks>
    /// Refuses with <see cref="GemServiceProgramRunAcknowledgement.InvalidData"/> by default, because
    /// nothing in memory can run anything and a host told "busy" would keep asking.
    /// </remarks>
    public Func<string, ReadOnlyMemory<byte>, GemServiceProgramRun> Run { get; set; }
        = static (_, _) => GemServiceProgramRun.Refuse(GemServiceProgramRunAcknowledgement.InvalidData);

    /// <inheritdoc />
    public ValueTask<GemGrant> InquireAsync(string id, int length, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(id);
        cancellationToken.ThrowIfCancellationRequested();

        if (length < 0 || length > MaxLength)
        {
            return ValueTask.FromResult(GemGrant.NoSpace);
        }

        // Replacing a program this store already holds is allowed and takes no new room, so the
        // capacity check is only for a program that is new. DuplicateOrInvalid is deliberately not
        // used for that: E5 offers it, and a store that refused every overwrite could never be
        // updated.
        return ValueTask.FromResult(
            !_programs.ContainsKey(id) && _programs.Count >= Capacity
                ? GemGrant.NoSpace
                : GemGrant.Accepted);
    }

    /// <inheritdoc />
    public ValueTask<GemServiceProgramAcknowledgement> SaveAsync(
        string id,
        ReadOnlyMemory<byte> program,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(id);
        cancellationToken.ThrowIfCancellationRequested();

        if (program.Length > MaxLength || (!_programs.ContainsKey(id) && _programs.Count >= Capacity))
        {
            return ValueTask.FromResult(GemServiceProgramAcknowledgement.Error);
        }

        _programs[id] = program.ToArray();

        // Whatever the old program produced is not this one's results. Leaving them would answer
        // S2F9 with the output of code that is no longer here.
        _runs.TryRemove(id, out _);

        return ValueTask.FromResult(GemServiceProgramAcknowledgement.Accepted);
    }

    /// <inheritdoc />
    public ValueTask<ReadOnlyMemory<byte>?> LoadAsync(string id, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(id);
        cancellationToken.ThrowIfCancellationRequested();

        // Spelt out, because a null array converts to an empty program and not to none.
        return ValueTask.FromResult(
            _programs.TryGetValue(id, out var program) ? new ReadOnlyMemory<byte>(program) : (ReadOnlyMemory<byte>?)null);
    }

    /// <inheritdoc />
    public ValueTask<GemServiceProgramRunAcknowledgement> RunAsync(string id, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(id);
        cancellationToken.ThrowIfCancellationRequested();

        if (!_programs.TryGetValue(id, out var program))
        {
            return ValueTask.FromResult(GemServiceProgramRunAcknowledgement.NoSuchProgram);
        }

        var run = Run(id, program);

        if (run.IsAccepted)
        {
            _runs[id] = run;
        }

        return ValueTask.FromResult(run.Acknowledgement);
    }

    /// <inheritdoc />
    public ValueTask<SecsItem?> ResultsAsync(string id, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(id);
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult(_runs.TryGetValue(id, out var run) ? run.ReadResults() : null);
    }

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult<IReadOnlyList<string>>([.. _programs.Keys]);
    }
}
