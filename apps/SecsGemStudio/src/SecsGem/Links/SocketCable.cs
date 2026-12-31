// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Buffers;
using System.IO.Pipelines;
using Barbatos.SecsGem;
using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Simulation;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Barbatos.SecsGemStudio.SecsGem.Links;

/// <summary>The way out of Studio: TCP, with somebody at the other end who is not Studio's, or who is.</summary>
/// <remarks>
/// The connection is the library's. What an end of Studio sends goes over a <see cref="Wire"/>, as it does inside,
/// so that it is seen and can be made to fail. What somebody outside sends is seen when it arrives.
/// </remarks>
/// <param name="ours">The ends that are in Studio.</param>
/// <param name="clock">The clock of the run.</param>
/// <param name="tap">Told of each frame.</param>
/// <param name="loggers">Where the library writes, if anywhere.</param>
internal sealed class SocketCable(IReadOnlyCollection<EndpointRole> ours, TimeProvider clock, FrameTap tap, ILoggerFactory? loggers) : ICable
{
    private readonly Lock _gate = new();
    private readonly Signal _changed = new();
    private readonly List<Line> _lines = [];
    private readonly HashSet<EndpointRole> _met = [];
    private CancellationTokenSource? _plug;

    private ILoggerFactory Loggers => loggers ?? NullLoggerFactory.Instance;

    private TimeProvider Clock => clock;

    /// <inheritdoc/>
    public Faults Faults { get; } = new();

    /// <inheritdoc/>
    public string? Trouble { get; private set; }

    /// <inheritdoc/>
    public ISecsTransport End(EndpointRole side, SecsGemOptions options) => new SocketEnd(this, side, options);

    /// <inheritdoc/>
    public void Plug()
    {
        lock (_gate)
        {
            _plug ??= new CancellationTokenSource();
            _lines.ForEach(line => line.Release());
        }

        _changed.Pulse();
    }

    /// <inheritdoc/>
    public void Unplug(EndpointRole by, bool separate)
    {
        foreach (var line in TakeOut().Where(line => line.Side == by))
        {
            line.HangUp(separate);
        }
    }

    /// <inheritdoc/>
    public void Pull(bool isNoticed)
    {
        var lines = TakeOut();
        tap.Note(null, FaultKind.Cut, null);

        foreach (var line in lines)
        {
            if (isNoticed)
            {
                line.Cut();
            }
            else
            {
                line.Hold();
            }
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        var lines = TakeOut();

        foreach (var line in lines.Where(line => line.IsHeld))
        {
            line.Cut();
        }

        await Task.WhenAll(lines.Select(line => line.DisposeAsync().AsTask())).ConfigureAwait(false);
    }

    /// <summary>Keeps the ends apart from now on, and says what there is between them.</summary>
    private Line[] TakeOut()
    {
        CancellationTokenSource? plug;
        Line[] lines;

        lock (_gate)
        {
            (plug, _plug) = (_plug, null);
            lines = [.. _lines];
        }

        // Whoever knocks or listens stops.
        plug?.Cancel();
        return lines;
    }

    /// <summary>Waits until it is plugged in.</summary>
    /// <returns>What is cancelled when it is taken out.</returns>
    private async Task<CancellationToken> PluggedAsync(CancellationToken cancellationToken)
    {
        CancellationToken? takenOut = null;
        await _changed.UntilAsync(() => (takenOut = Current()) is not null, cancellationToken).ConfigureAwait(false);
        return takenOut!.Value;

        CancellationToken? Current()
        {
            lock (_gate)
            {
                return _plug?.Token;
            }
        }
    }

    /// <summary>Puts a connection between an end of Studio and whoever is there, if the cable is still plugged in.</summary>
    private Line? TryOpen(EndpointRole side, SecsGemOptions options, ISecsTransportConnection connection)
    {
        lock (_gate)
        {
            if (_plug is null)
            {
                return null;
            }

            // If both ends are in Studio, it is one connection that each of them finds.
            if (_met.Count == 0 || _met.Contains(side))
            {
                tap.BeginConnection();
                _met.Clear();
            }

            _met.Add(side);
            Trouble = null;

            var far = side == EndpointRole.Host ? EndpointRole.Equipment : EndpointRole.Host;
            var number = tap.Connection;
            var framer = ours.Contains(far) ? null : new Framer(options.MaxMessageLength, frame => tap.Add(far, number, frame));
            var line = new Line(side, connection, new Wire(side, TimeSpan.Zero, clock, tap, Faults, connection.Pipe.Output), framer, Forget);
            _lines.Add(line);
            return line;
        }
    }

    private void Forget(Line line)
    {
        lock (_gate)
        {
            _lines.Remove(line);
        }
    }

    private sealed class SocketEnd(SocketCable cable, EndpointRole side, SecsGemOptions options) : ISecsTransport
    {
        private readonly IOptions<SecsGemOptions> _options = Options.Create(options);

        private readonly ILogger<TcpSecsTransport> _logger = cable.Loggers.CreateLogger<TcpSecsTransport>();

        public bool IsActive => options.Mode == HsmsConnectionMode.Active;

        public string Description => $"tcp://{options.IpAddress}:{options.Port} ({(IsActive ? "active" : "passive")})";

        public async ValueTask<ISecsTransportConnection> ConnectAsync(CancellationToken cancellationToken = default)
        {
            while (true)
            {
                var takenOut = await cable.PluggedAsync(cancellationToken).ConfigureAwait(false);
                using var either = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, takenOut);

                // One for each connection. So an end that waits only listens while it does, and whoever calls while
                // the cable is out or somebody else is there is refused, and does not wait for nothing.
                await using var way = new TcpSecsTransport(_options, _logger, cable.Clock);

                try
                {
                    var connection = await way.ConnectAsync(either.Token).ConfigureAwait(false);

                    if (cable.TryOpen(side, options, connection) is { } line)
                    {
                        return line;
                    }

                    await connection.DisposeAsync().ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    // It was taken out. Then it is as if nobody had tried.
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    // The library tries again after T5. Whoever waits for it in vain can say what it was.
                    cable.Trouble = exception.Message;
                    throw;
                }
            }
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    /// <summary>One connection, as an end of Studio has it.</summary>
    private sealed class Line : ISecsTransportConnection
    {
        private readonly ISecsTransportConnection _connection;
        private readonly Wire _wire;
        private readonly Framer? _framer;
        private readonly Pipe _arriving = new(new PipeOptions(useSynchronizationContext: false));
        private readonly Passage _inward = new();
        private readonly CancellationTokenSource _deaf = new();
        private readonly Task _receiving;
        private readonly Task _life;

        public Line(EndpointRole side, ISecsTransportConnection connection, Wire wire, Framer? framer, Action<Line> forget)
        {
            (Side, _connection, _wire, _framer) = (side, connection, wire, framer);
            Pipe = new DuplexPipe(_arriving.Reader, wire.Writer());

            using (ExecutionContext.SuppressFlow())
            {
                _receiving = Task.Run(ReceiveAsync);
                _life = Task.Run(() => LiveAsync(forget));
            }
        }

        public EndpointRole Side { get; }

        public IDuplexPipe Pipe { get; }

        public string RemoteDescription => _connection.RemoteDescription;

        public bool IsHeld => _wire.IsHeld;

        /// <summary>Ends it from this end. What this end has sent still arrives.</summary>
        public void HangUp(bool separate)
        {
            if (separate)
            {
                _wire.Send(Cable.ControlFrame(MessageType.SeparateRequest));
            }

            _wire.Release();
            _wire.Complete();
            _deaf.Cancel();
        }

        public void Cut()
        {
            _wire.Cut();
            _deaf.Cancel();
        }

        public void Hold()
        {
            _wire.Hold();
            _inward.Hold();
        }

        public void Release()
        {
            _wire.Release();
            _inward.Release();
        }

        public async ValueTask DisposeAsync()
        {
            _wire.Complete();
            await _arriving.Reader.CompleteAsync().ConfigureAwait(false);

            // While the cable is out and nobody has noticed, the other end does not hear of it. So the connection
            // stays until the cable is back.
            if (!IsHeld)
            {
                await _life.ConfigureAwait(false);
            }
        }

        private async Task LiveAsync(Action<Line> forget)
        {
            await _wire.Delivered.ConfigureAwait(false);
            await _connection.DisposeAsync().ConfigureAwait(false);
            await _deaf.CancelAsync().ConfigureAwait(false);
            await _receiving.ConfigureAwait(false);
            forget(this);
        }

        /// <summary>Hands on what arrives. A frame is written down before the library can have all of it.</summary>
        private async Task ReceiveAsync()
        {
            Exception? failure = null;

            try
            {
                var input = _connection.Pipe.Input;

                while (true)
                {
                    var read = await input.ReadAsync(_deaf.Token).ConfigureAwait(false);
                    await _inward.PassAsync(_deaf.Token).ConfigureAwait(false);

                    foreach (var piece in read.Buffer)
                    {
                        _framer?.Take(piece.Span);
                        _arriving.Writer.Write(piece.Span);
                    }

                    input.AdvanceTo(read.Buffer.End);
                    var flush = await _arriving.Writer.FlushAsync(_deaf.Token).ConfigureAwait(false);

                    if (read.IsCompleted || flush.IsCompleted)
                    {
                        break;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // This end has gone, or the cable was cut.
            }
            catch (Exception exception)
            {
                failure = exception;
            }

            await _arriving.Writer.CompleteAsync(failure).ConfigureAwait(false);
        }
    }
}
