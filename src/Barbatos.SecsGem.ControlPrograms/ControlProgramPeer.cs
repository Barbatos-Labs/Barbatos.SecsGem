// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Runtime.InteropServices;
using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGem.ControlPrograms;

/// <summary>One end of stream 8, and there is only one kind of end.</summary>
/// <remarks>
/// <para>
/// <strong>The whole stream is two questions.</strong> S8F1 asks for the boot program and S8F2 is that
/// program; S8F3 asks for the executive program and S8F4 is that one. Either end may ask, so both ends
/// answer: this type sends the same two primaries it handles.
/// </para>
/// <para>
/// <strong>A program is fetched, never pushed.</strong> There is no message that sends one unasked, none
/// that names one, and nothing that acknowledges one. A host that wants a machine to load new firmware makes
/// it available and has the machine ask - with a remote command, or by restarting it.
/// </para>
/// <para>
/// <strong>Nothing to give is an item with nothing in it.</strong> Neither reply has a code to refuse with,
/// and no source this library was checked against says what a machine without a program answers. A program of
/// no bytes cannot be started, so that is what an empty one is taken to mean at both ends.
/// </para>
/// <para>
/// A program travels in one item, and SECS-II gives an item three bytes to say how long it is. More than
/// <see cref="MaximumLength"/> does not fit, and this stream has no way to send it in parts. The link has a
/// limit of its own as well: <see cref="SecsGemOptions.MaxMessageLength"/> starts at 16 MiB for the whole
/// message, which leaves room for a program of 16 777 202 bytes. Both ends have to raise it for the last 13.
/// </para>
/// </remarks>
public sealed class ControlProgramPeer
{
    /// <summary>The most bytes a program can have and still fit the one item it travels in.</summary>
    public const int MaximumLength = 0xFF_FFFF;

    /// <summary>The ten bytes of a message's header, and the four that begin a long item.</summary>
    private const int Envelope = 14;

    private readonly HsmsConnection _connection;
    private readonly IControlProgramSource _source;
    private readonly ILogger _logger;

    /// <summary>Initialises one end over a connection.</summary>
    /// <param name="connection">The link.</param>
    /// <param name="source">What this end has to give when it is asked.</param>
    /// <param name="logger">Diagnostics. <see langword="null"/> discards them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="connection"/> or <paramref name="source"/> is <see langword="null"/>.</exception>
    public ControlProgramPeer(
        HsmsConnection connection,
        IControlProgramSource source,
        ILogger<ControlProgramPeer>? logger = null)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _logger = logger ?? NullLogger<ControlProgramPeer>.Instance;
    }

    /// <summary>Gets every primary this end answers, which are the two it sends.</summary>
    public static IReadOnlyList<(byte Stream, byte Function)> HandledMessages { get; } =
    [
        (8, 1),    // Boot Program Request
        (8, 3),    // Executive Program Request
    ];

    /// <summary>Asks the other end for the boot program - S8F1, answered by S8F2.</summary>
    /// <param name="read">
    /// Takes the program while the reply is still alive: writes it to a file, or to a device. It is awaited
    /// once, and the memory is not the caller's afterwards. It is not called when there is no program.
    /// </param>
    /// <param name="cancellationToken">Cancels the work, and is what <paramref name="read"/> is given.</param>
    /// <returns><see langword="true"/> when there was a program; <see langword="false"/> when the other end has none.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="read"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply carried something that is not a program.</exception>
    /// <remarks>
    /// The program goes to a callback because it can be sixteen megabytes, and it is already in memory once.
    /// Returning it would mean copying all of it to somewhere the reply does not own.
    /// </remarks>
    public ValueTask<bool> RequestBootProgramAsync(
        Func<ReadOnlyMemory<byte>, CancellationToken, ValueTask> read,
        CancellationToken cancellationToken = default)
        => RequestAsync(1, "BootProgramRequest", read, cancellationToken);

    /// <summary>Asks the other end for the executive program - S8F3, answered by S8F4.</summary>
    /// <param name="read">Takes the program, on the terms of <see cref="RequestBootProgramAsync"/>.</param>
    /// <param name="cancellationToken">Cancels the work, and is what <paramref name="read"/> is given.</param>
    /// <returns><see langword="true"/> when there was a program; <see langword="false"/> when the other end has none.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="read"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply carried something that is not a program.</exception>
    public ValueTask<bool> RequestExecutiveProgramAsync(
        Func<ReadOnlyMemory<byte>, CancellationToken, ValueTask> read,
        CancellationToken cancellationToken = default)
        => RequestAsync(3, "ExecutiveProgramRequest", read, cancellationToken);

    /// <summary>Answers one of the primaries in <see cref="HandledMessages"/>.</summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once the reply is on the wire.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="transaction"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// A request has no body, and one that came with something in it is answered all the same: there is only
    /// one thing it can be asking for. A program too long for the item or for the link is logged and answered as
    /// none, because the end that asked is waiting and cannot be sent half of it.
    /// </remarks>
    public async ValueTask HandleAsync(SecsTransaction transaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        if ((transaction.S, transaction.F) is not ((8, 1) or (8, 3)))
        {
            _logger.LogWarning(
                "S{S}F{F} reached the control program handler, which has nothing to answer it with.",
                transaction.S,
                transaction.F);

            return;
        }

        if (!transaction.ReplyExpected)
        {
            // The program is the reply, so a request that wants none has asked for nothing.
            return;
        }

        var isBoot = transaction.F == 1;
        var program = isBoot
            ? await _source.GetBootProgramAsync(cancellationToken).ConfigureAwait(false)
            : await _source.GetExecutiveProgramAsync(cancellationToken).ConfigureAwait(false);

        var bytes = program ?? default;
        var room = Math.Min(MaximumLength, _connection.MaxMessageLength - Envelope);

        if (bytes.Length > room)
        {
            _logger.LogError(
                "S8F{F} asked for a program of {Length} bytes, and a message here has room for {Room}; answering that there is none.",
                transaction.F,
                bytes.Length,
                room);

            bytes = default;
        }

        using var reply = new SecsMessage(8, (byte)(transaction.F + 1), replyExpected: false)
        {
            Name = isBoot ? "BootProgramData" : "ExecutiveProgramData",

            // The item is only read, and it does not own what it was given, so nothing is copied here.
            Item = SecsItem.B(MemoryMarshal.AsMemory(bytes)).Named(isBoot ? "BPD" : "EPD"),
        };

        await transaction.ReplyAsync(reply, cancellationToken).ConfigureAwait(false);
    }

    private async ValueTask<bool> RequestAsync(
        byte function,
        string name,
        Func<ReadOnlyMemory<byte>, CancellationToken, ValueTask> read,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(read);

        using var primary = new SecsMessage(8, function, replyExpected: true) { Name = name };
        using var reply = await _connection.SendAsync(primary, cancellationToken).ConfigureAwait(false);

        if (reply.Item is not { Count: > 0 } program)
        {
            return false;
        }

        if (program.Format is not SecsFormat.Binary)
        {
            throw new SecsException($"S8F{function + 1} carried {program.Format} where a program is binary.");
        }

        await read(program.GetMemory<byte>(), cancellationToken).ConfigureAwait(false);

        return true;
    }
}
