// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.IO.Pipelines;
using Barbatos.SecsGem;
using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.SecsGem.Links;

/// <summary>A cable between a host and a machine that are both in Studio.</summary>
/// <remarks>
/// Both ends run from the beginning, as they do in a factory, and nothing comes of it until the cable is
/// plugged in. What goes over it is seen in its <see cref="Wire"/>s: a frame when it is sent, and not when it
/// arrives.
/// </remarks>
internal sealed class Cable(Link link, TimeProvider clock, FrameTap tap) : IDisposable
{
    private readonly Lock _gate = new();
    private readonly Signal _changed = new();
    private TaskCompletionSource<ISecsTransportConnection>? _listener;
    private Line? _line;
    private bool _isPlugged;

    /// <summary>Gets one end of it.</summary>
    public ISecsTransport End(EndpointRole side, bool isActive) => new CableEnd(this, side, isActive);

    /// <summary>Gets what is to go wrong on it.</summary>
    public Faults Faults { get; } = new();

    /// <summary>Lets the two ends meet, or meet again.</summary>
    public void Plug()
    {
        lock (_gate)
        {
            _isPlugged = true;
            _line?.ToHost.Release();
            _line?.ToMachine.Release();
        }

        _changed.Pulse();
    }

    /// <summary>Ends the connection, and keeps the two apart until the cable is plugged in again.</summary>
    /// <param name="by">Who ends it. What that side has sent still arrives, and what is on its way to it does not.</param>
    /// <param name="separate">Whether it says so first.</param>
    public void Unplug(EndpointRole by, bool separate)
    {
        Line? line;

        lock (_gate)
        {
            _isPlugged = false;
            (line, _line) = (_line, null);
        }

        if (line is null)
        {
            return;
        }

        var (outward, inward) = by == EndpointRole.Host ? (line.ToMachine, line.ToHost) : (line.ToHost, line.ToMachine);

        if (separate)
        {
            outward.Send(ControlFrame(MessageType.SeparateRequest));
        }

        // A cable that was pulled is put back for this: whoever hangs up is heard.
        outward.Release();
        outward.Complete();
        inward.Cut();
    }

    /// <summary>Has something happen to the cable, and keeps the two apart until it is plugged in again.</summary>
    /// <param name="isNoticed">
    /// Whether both ends know at once. If they do not, what they send is on its way until the cable is back, and
    /// each of them believes in the connection for as long as its timers do.
    /// </param>
    public void Pull(bool isNoticed)
    {
        Line? line;

        lock (_gate)
        {
            _isPlugged = false;
            line = _line;

            if (isNoticed)
            {
                _line = null;
            }
        }

        tap.Note(null, FaultKind.Cut, null);

        if (isNoticed)
        {
            line?.Cut();
        }
        else
        {
            line?.ToHost.Hold();
            line?.ToMachine.Hold();
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_gate)
        {
            _line?.Cut();
            _line = null;
        }
    }

    /// <summary>Makes a frame that the library does not send by itself.</summary>
    private static byte[] ControlFrame(MessageType type)
    {
        var frame = new byte[FrameTap.LengthBytes + MessageHeader.Length];
        frame[FrameTap.LengthBytes - 1] = MessageHeader.Length;
        new MessageHeader { SessionId = 0xFFFF, MessageType = type, SystemBytes = Random.Shared.Next() }.WriteTo(frame.AsSpan(FrameTap.LengthBytes));
        return frame;
    }

    private async ValueTask<ISecsTransportConnection> ListenAsync(CancellationToken cancellationToken)
    {
        var listener = new TaskCompletionSource<ISecsTransportConnection>(TaskCreationOptions.RunContinuationsAsynchronously);

        lock (_gate)
        {
            _listener = listener;
        }

        _changed.Pulse();
        return await listener.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    private async ValueTask<ISecsTransportConnection> ConnectAsync(EndpointRole side, CancellationToken cancellationToken)
    {
        ISecsTransportConnection? connection = null;
        await _changed.UntilAsync(() => (connection = TryConnect(side)) is not null, cancellationToken).ConfigureAwait(false);
        return connection!;
    }

    private Connection? TryConnect(EndpointRole side)
    {
        lock (_gate)
        {
            if (!_isPlugged || _listener is not { } listener)
            {
                return null;
            }

            // Both ends have left the last one, or they would not be here.
            _line?.Cut();
            tap.BeginConnection();
            var (atHost, atMachine) = (new Pipe(new PipeOptions(useSynchronizationContext: false)), new Pipe(new PipeOptions(useSynchronizationContext: false)));

            _line = new Line(
                new Wire(EndpointRole.Host, link.Delay, clock, tap, Faults, atMachine.Writer),
                new Wire(EndpointRole.Equipment, link.Delay, clock, tap, Faults, atHost.Writer));
            _listener = null;

            var host = new Connection(atHost.Reader, _line.ToMachine);
            var machine = new Connection(atMachine.Reader, _line.ToHost);
            listener.SetResult(side == EndpointRole.Host ? machine : host);
            return side == EndpointRole.Host ? host : machine;
        }
    }

    /// <summary>The two directions of one connection.</summary>
    private sealed record Line(Wire ToMachine, Wire ToHost)
    {
        public void Cut()
        {
            ToMachine.Cut();
            ToHost.Cut();
        }
    }

    private sealed class CableEnd(Cable cable, EndpointRole side, bool isActive) : ISecsTransport
    {
        public bool IsActive => isActive;

        public string Description => $"cable://{(side == EndpointRole.Host ? "host" : "machine")}";

        public ValueTask<ISecsTransportConnection> ConnectAsync(CancellationToken cancellationToken = default)
            => isActive ? cable.ConnectAsync(side, cancellationToken) : cable.ListenAsync(cancellationToken);

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class Connection(PipeReader input, Wire output) : ISecsTransportConnection
    {
        public IDuplexPipe Pipe { get; } = new DuplexPipe(input, output.Writer());

        public string RemoteDescription => "cable";

        // What closing a socket does: the far end reads to the end, and whatever it still writes goes nowhere.
        public async ValueTask DisposeAsync()
        {
            output.Complete();
            await input.CompleteAsync().ConfigureAwait(false);
        }
    }
}
