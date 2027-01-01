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
/// <remarks>What goes over it is seen in its <see cref="Wire"/>s: a frame when it is sent, and not when it arrives.</remarks>
internal sealed class Cable(Link link, RunSetup setup, FrameTap tap) : ICable
{
    private readonly Lock _gate = new();
    private readonly Signal _changed = new();
    private TaskCompletionSource<ISecsTransportConnection>? _listener;
    private Line? _line;
    private bool _isPlugged;

    /// <inheritdoc/>
    public Faults Faults { get; } = new();

    /// <inheritdoc/>
    public string? Trouble => null;

    /// <summary>Makes a frame that the library does not send by itself.</summary>
    public static byte[] ControlFrame(MessageType type)
    {
        var frame = new byte[FrameTap.LengthBytes + MessageHeader.Length];
        frame[FrameTap.LengthBytes - 1] = MessageHeader.Length;
        new MessageHeader { SessionId = 0xFFFF, MessageType = type, SystemBytes = Random.Shared.Next() }.WriteTo(frame.AsSpan(FrameTap.LengthBytes));
        return frame;
    }

    /// <inheritdoc/>
    public ISecsTransport End(EndpointRole side, SecsGemOptions options) => new CableEnd(this, side, options.Mode == HsmsConnectionMode.Active);

    /// <inheritdoc/>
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

    /// <inheritdoc/>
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

    /// <inheritdoc/>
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
    public ValueTask DisposeAsync()
    {
        lock (_gate)
        {
            _line?.Cut();
            _line = null;
        }

        return ValueTask.CompletedTask;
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
                new Wire(EndpointRole.Host, link.Delay, setup.Clock, tap, Faults, atMachine.Writer),
                new Wire(EndpointRole.Equipment, link.Delay, setup.Clock, tap, Faults, atHost.Writer));
            _listener = null;

            var host = new Connection(Seen(atHost.Reader), _line.ToMachine);
            var machine = new Connection(Seen(atMachine.Reader), _line.ToHost);
            listener.SetResult(side == EndpointRole.Host ? machine : host);
            return side == EndpointRole.Host ? host : machine;
        }
    }

    private PipeReader Seen(PipeReader reader) => setup.Pace is null ? reader : new CarefulReader(reader, setup.Pace);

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
