// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Buffers;
using System.IO.Pipelines;
using System.Threading.Channels;
using Barbatos.SecsGem;
using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGemStudio.Domain;

namespace Barbatos.SecsGemStudio.SecsGem.Links;

/// <summary>A cable between a host and a machine that are both in Studio.</summary>
/// <remarks>
/// Both ends run from the beginning, as they do in a factory, and nothing comes of it until the cable is
/// plugged in. Everything that goes over it is seen here: a frame when it is sent, and not when it arrives.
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

    /// <summary>Lets the two ends meet.</summary>
    public void Plug()
    {
        lock (_gate)
        {
            _isPlugged = true;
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

        outward.Complete();
        inward.Cut();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_gate)
        {
            _line?.ToHost.Cut();
            _line?.ToMachine.Cut();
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

            tap.BeginConnection();
            _line = new Line(new Wire(EndpointRole.Host, link.Delay, clock, tap), new Wire(EndpointRole.Equipment, link.Delay, clock, tap));
            _listener = null;

            var host = new Connection(_line.ToHost, _line.ToMachine);
            var machine = new Connection(_line.ToMachine, _line.ToHost);
            listener.SetResult(side == EndpointRole.Host ? machine : host);
            return side == EndpointRole.Host ? host : machine;
        }
    }

    /// <summary>The two directions of one connection.</summary>
    private sealed record Line(Wire ToMachine, Wire ToHost);

    private sealed class CableEnd(Cable cable, EndpointRole side, bool isActive) : ISecsTransport
    {
        public bool IsActive => isActive;

        public string Description => $"cable://{(side == EndpointRole.Host ? "host" : "machine")}";

        public ValueTask<ISecsTransportConnection> ConnectAsync(CancellationToken cancellationToken = default)
            => isActive ? cable.ConnectAsync(side, cancellationToken) : cable.ListenAsync(cancellationToken);

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class Connection(Wire input, Wire output) : ISecsTransportConnection
    {
        public IDuplexPipe Pipe { get; } = new DuplexPipe(input.Reader, new TappedWriter(output));

        public string RemoteDescription => "cable";

        // What closing a socket does: the far end reads to the end, and whatever it still writes goes nowhere.
        public async ValueTask DisposeAsync()
        {
            output.Complete();
            await input.Reader.CompleteAsync().ConfigureAwait(false);
        }
    }

    /// <summary>One direction, in which a frame takes as long as the link says.</summary>
    private sealed class Wire
    {
        private readonly Pipe _pipe = new(new PipeOptions(useSynchronizationContext: false));
        private readonly Channel<(byte[] Frame, Task Travel)> _onTheWay = Channel.CreateUnbounded<(byte[] Frame, Task Travel)>(new() { SingleReader = true });
        private readonly CancellationTokenSource _cut = new();
        private readonly Lock _gate = new();
        private readonly EndpointRole _from;
        private readonly TimeSpan _delay;
        private readonly TimeProvider _clock;
        private readonly FrameTap _tap;
        private readonly int _connection;
        private bool _isComplete;

        public Wire(EndpointRole from, TimeSpan delay, TimeProvider clock, FrameTap tap)
        {
            (_from, _delay, _clock, _tap, _connection) = (from, delay, clock, tap, tap.Connection);

            using (ExecutionContext.SuppressFlow())
            {
                _ = Task.Run(DeliverAsync);
            }
        }

        public PipeReader Reader => _pipe.Reader;

        /// <summary>Sends a frame, if there is still somebody at the other end.</summary>
        public bool Send(byte[] frame)
        {
            // Both under one lock, so that the trace has them in the order in which they arrive.
            lock (_gate)
            {
                if (_isComplete)
                {
                    return false;
                }

                // Its time begins here, before anybody can see it in the trace and move the clock.
                var travel = _delay > TimeSpan.Zero ? Task.Delay(_delay, _clock, _cut.Token) : Task.CompletedTask;
                _tap.Add(_from, _connection, frame);
                return _onTheWay.Writer.TryWrite((frame, travel));
            }
        }

        /// <summary>Takes no more. What is on its way still arrives.</summary>
        public void Complete()
        {
            lock (_gate)
            {
                _isComplete = true;
                _onTheWay.Writer.TryComplete();
            }
        }

        /// <summary>Takes no more, and what is on its way is lost.</summary>
        public void Cut()
        {
            Complete();
            _ = _cut.CancelAsync();
        }

        private async Task DeliverAsync()
        {
            try
            {
                await foreach (var (frame, travel) in _onTheWay.Reader.ReadAllAsync(_cut.Token).ConfigureAwait(false))
                {
                    await travel.ConfigureAwait(false);
                    await _pipe.Writer.WriteAsync(frame, _cut.Token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                // It was cut.
            }

            await _pipe.Writer.CompleteAsync().ConfigureAwait(false);
        }
    }

    /// <summary>What the library writes into. It writes a frame and flushes it, one at a time.</summary>
    /// <remarks>
    /// It does so on the flow of whoever sends, so a flush is one frame, and the node that runs there is the
    /// one that sent it.
    /// </remarks>
    private sealed class TappedWriter(Wire wire) : PipeWriter
    {
        private readonly ArrayBufferWriter<byte> _pending = new();

        public override void Advance(int bytes) => _pending.Advance(bytes);

        public override Memory<byte> GetMemory(int sizeHint = 0) => _pending.GetMemory(sizeHint);

        public override Span<byte> GetSpan(int sizeHint = 0) => _pending.GetSpan(sizeHint);

        public override void CancelPendingFlush()
        {
            // There is never one: a flush hands over and is done.
        }

        public override void Complete(Exception? exception = null) => wire.Complete();

        public override ValueTask<FlushResult> FlushAsync(CancellationToken cancellationToken = default)
        {
            if (_pending.WrittenCount == 0)
            {
                return new(new FlushResult(isCanceled: false, isCompleted: false));
            }

            var frame = _pending.WrittenSpan.ToArray();
            _pending.ResetWrittenCount();
            return new(new FlushResult(isCanceled: false, isCompleted: !wire.Send(frame)));
        }
    }
}
