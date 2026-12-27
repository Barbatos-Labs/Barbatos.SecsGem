// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Buffers;
using System.IO.Pipelines;
using Barbatos.SecsGem.Hsms;

namespace Barbatos.SecsGemStudio.Spikes.Cable;

/// <summary>A cable between one host session and one machine, that can be pulled out and plugged in again.</summary>
/// <remarks>
/// <c>InMemorySecsTransport</c> has one pair of pipes for as long as it lives, so no link over it ever
/// breaks. Here every connection gets a pair of its own, and nothing connects until the passive end listens.
/// </remarks>
internal sealed class VirtualCable(string name, Trace trace)
{
    private readonly object _gate = new();
    private TaskCompletionSource<ISecsTransportConnection>? _listening;
    private (Pipe ToMachine, Pipe ToHost)? _pipes;
    private bool _isCut;
    private int _plugged;

    /// <summary>Gets the end an active entity connects from. The host's, here.</summary>
    public ISecsTransport Active => new End(this, isActive: true);

    /// <summary>Gets the end a passive entity listens on.</summary>
    public ISecsTransport Passive => new End(this, isActive: false);

    /// <summary>Gets how many times a link was made over this cable.</summary>
    public int TimesPlugged => Volatile.Read(ref _plugged);

    /// <summary>Pulls the cable out. Both ends lose the link, and neither gets it back until <see cref="Mend"/>.</summary>
    public void Cut()
    {
        lock (_gate)
        {
            _isCut = true;

            if (_pipes is { } pipes)
            {
                var pulled = new IOException($"{name}: the cable was pulled out.");
                pipes.ToMachine.Writer.Complete(pulled);
                pipes.ToHost.Writer.Complete(pulled);
                _pipes = null;
            }
        }
    }

    /// <summary>Plugs it in again.</summary>
    public void Mend()
    {
        lock (_gate)
        {
            _isCut = false;
        }
    }

    private Task<ISecsTransportConnection> ListenAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            _listening = new TaskCompletionSource<ISecsTransportConnection>(TaskCreationOptions.RunContinuationsAsynchronously);
            return _listening.Task.WaitAsync(cancellationToken);
        }
    }

    private ISecsTransportConnection Knock()
    {
        lock (_gate)
        {
            if (_isCut || _listening is not { } listener)
            {
                throw new IOException($"{name}: nobody answers.");
            }

            var toMachine = new Pipe();
            var toHost = new Pipe();
            var link = $"{name}#{++_plugged}";

            _pipes = (toMachine, toHost);
            _listening = null;

            listener.SetResult(new Connection(
                toMachine.Reader,
                new TappedWriter(toHost.Writer, bytes => trace.Add(link, fromHost: false, RunningNode.Current, bytes)),
                "host"));

            return new Connection(
                toHost.Reader,
                new TappedWriter(toMachine.Writer, bytes => trace.Add(link, fromHost: true, RunningNode.Current, bytes)),
                "machine");
        }
    }

    private sealed class End(VirtualCable cable, bool isActive) : ISecsTransport
    {
        public bool IsActive => isActive;

        public string Description => $"cable://{(isActive ? "active" : "passive")}";

        public async ValueTask<ISecsTransportConnection> ConnectAsync(CancellationToken cancellationToken = default)
            => isActive ? cable.Knock() : await cable.ListenAsync(cancellationToken).ConfigureAwait(false);

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class Connection(PipeReader input, PipeWriter output, string peer) : ISecsTransportConnection
    {
        public IDuplexPipe Pipe { get; } = new DuplexPipe(input, output);

        public string RemoteDescription => peer;

        // What closing a socket does: the far end reads to the end, and whatever it still writes goes nowhere.
        public async ValueTask DisposeAsync()
        {
            await output.CompleteAsync().ConfigureAwait(false);
            await input.CompleteAsync().ConfigureAwait(false);
        }
    }

    /// <summary>Hands on what is written, and shows each flush to somebody on the way.</summary>
    /// <remarks>
    /// The connection writes one frame and flushes it under a lock, on the flow of whoever sends. So a flush
    /// is a frame, and what is running at that moment is what sent it.
    /// </remarks>
    private sealed class TappedWriter(PipeWriter inner, TappedWriter.Tap tap) : PipeWriter
    {
        private readonly ArrayBufferWriter<byte> _pending = new();

        internal delegate void Tap(ReadOnlySpan<byte> flushed);

        public override void Advance(int bytes) => _pending.Advance(bytes);

        public override Memory<byte> GetMemory(int sizeHint = 0) => _pending.GetMemory(sizeHint);

        public override Span<byte> GetSpan(int sizeHint = 0) => _pending.GetSpan(sizeHint);

        public override void CancelPendingFlush() => inner.CancelPendingFlush();

        public override void Complete(Exception? exception = null) => inner.Complete(exception);

        public override async ValueTask<FlushResult> FlushAsync(CancellationToken cancellationToken = default)
        {
            tap(_pending.WrittenSpan);

            try
            {
                inner.Write(_pending.WrittenSpan);
            }
            finally
            {
                _pending.ResetWrittenCount();
            }

            return await inner.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
