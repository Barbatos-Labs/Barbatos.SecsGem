// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Buffers;
using System.IO.Pipelines;
using System.Net.Sockets;
using System.Threading.Channels;
using Barbatos.SecsGem;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.SecsGem.Links;

/// <summary>One direction of a connection, in which a frame takes as long as the link says.</summary>
/// <remarks>Everything that one end sends is seen here, and here it is that something goes wrong with it.</remarks>
internal sealed class Wire
{
    private readonly PipeWriter _farEnd;
    private readonly Channel<(byte[] Frame, Task Travel)> _onTheWay = Channel.CreateUnbounded<(byte[] Frame, Task Travel)>(new() { SingleReader = true });
    private readonly CancellationTokenSource _cut = new();
    private readonly Lock _gate = new();
    private readonly EndpointRole _from;
    private readonly TimeSpan _delay;
    private readonly TimeProvider _clock;
    private readonly FrameTap _tap;
    private readonly Faults _faults;
    private readonly int _connection;
    private readonly Passage _passage = new();
    private bool _isComplete;
    private bool _isStuck;

    /// <summary>Makes one.</summary>
    /// <param name="from">Who sends.</param>
    /// <param name="delay">How long a frame is on its way.</param>
    /// <param name="clock">The clock of the run.</param>
    /// <param name="tap">Told of each frame.</param>
    /// <param name="faults">What is to go wrong.</param>
    /// <param name="farEnd">Where the bytes arrive.</param>
    public Wire(EndpointRole from, TimeSpan delay, TimeProvider clock, FrameTap tap, Faults faults, PipeWriter farEnd)
    {
        (_from, _delay, _clock, _tap, _faults, _farEnd, _connection) = (from, delay, clock, tap, faults, farEnd, tap.Connection);

        using (ExecutionContext.SuppressFlow())
        {
            Delivered = Task.Run(DeliverAsync);
        }
    }

    /// <summary>Gets what completes when it takes no more and all of it has been handed over, or was cut.</summary>
    public Task Delivered { get; }

    /// <summary>Gets a value indicating whether nothing gets through at present.</summary>
    public bool IsHeld => _passage.IsHeld;

    /// <summary>Makes what the library writes into.</summary>
    public PipeWriter Writer() => new FrameWriter(this);

    /// <summary>Sends a frame, or what a fault leaves of it.</summary>
    /// <returns>Whether there is still somebody at the other end, as far as this end knows.</returns>
    public bool Write(byte[] frame)
    {
        if (_faults.Take(_from, MessageHeader.Parse(frame.AsSpan(FrameTap.LengthBytes))) is not { } fault)
        {
            return Send(frame);
        }

        switch (fault.Kind)
        {
            case FaultKind.Late:
                // Its time begins before anybody can see it in the trace and move the clock.
                var wait = Task.Delay(fault.Delay, _clock, _cut.Token);
                _tap.Note(_from, fault.Kind, frame);
                _ = SendLateAsync(frame, wait);
                return true;

            case FaultKind.Corrupt:
                _tap.Note(_from, fault.Kind, frame);
                return Send(Faults.Corrupt(frame));

            case FaultKind.Stalled:
                return Stall(frame);

            default:
                _tap.Note(_from, fault.Kind, frame);
                return true;
        }
    }

    /// <summary>Sends a frame as it is, if there is still somebody at the other end.</summary>
    public bool Send(byte[] frame)
    {
        // Both under one lock, so that the trace has them in the order in which they arrive.
        lock (_gate)
        {
            if (_isComplete)
            {
                return false;
            }

            var travel = Travel();
            _tap.Add(_from, _connection, frame);
            return _isStuck || _onTheWay.Writer.TryWrite((frame, travel));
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

    /// <summary>Lets nothing arrive any more, not even that this end has gone, and tells nobody.</summary>
    public void Hold() => _passage.Hold();

    /// <summary>Lets arrive what was held back, as TCP does it when a cable is put back in time.</summary>
    public void Release() => _passage.Release();

    private Task Travel() => _delay > TimeSpan.Zero ? Task.Delay(_delay, _clock, _cut.Token) : Task.CompletedTask;

    private async Task SendLateAsync(byte[] frame, Task wait)
    {
        await wait.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

        if (wait.IsCompletedSuccessfully)
        {
            Send(frame);
        }
    }

    /// <summary>Sends half of a frame, and nothing that comes behind it.</summary>
    private bool Stall(byte[] frame)
    {
        lock (_gate)
        {
            if (_isComplete)
            {
                return false;
            }

            var travel = Travel();
            _tap.Note(_from, FaultKind.Stalled, frame);
            _onTheWay.Writer.TryWrite((frame[..(frame.Length / 2)], travel));
            _isStuck = true;
            return true;
        }
    }

    private async Task DeliverAsync()
    {
        try
        {
            await foreach (var (frame, travel) in _onTheWay.Reader.ReadAllAsync(_cut.Token).ConfigureAwait(false))
            {
                await travel.ConfigureAwait(false);
                await _passage.PassAsync(_cut.Token).ConfigureAwait(false);
                await _farEnd.WriteAsync(frame, _cut.Token).ConfigureAwait(false);
            }

            await _passage.PassAsync(_cut.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // It was cut.
        }
        catch (Exception exception) when (exception is SocketException or InvalidOperationException)
        {
            // There is nobody at the other end any more, and this end hears that on the way in.
        }

        await _farEnd.CompleteAsync().ConfigureAwait(false);
    }

    /// <summary>What the library writes into. It writes a frame and flushes it, one at a time.</summary>
    /// <remarks>
    /// It does so on the flow of whoever sends, so a flush is one frame, and the node that runs there is the
    /// one that sent it.
    /// </remarks>
    private sealed class FrameWriter(Wire wire) : PipeWriter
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
            return new(new FlushResult(isCanceled: false, isCompleted: !wire.Write(frame)));
        }
    }
}
