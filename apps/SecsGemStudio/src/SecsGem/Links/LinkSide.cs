// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;
using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.SecsGem.Links;

/// <summary>Somebody who wants to know of messages that arrive.</summary>
/// <param name="Stream">The stream.</param>
/// <param name="Function">The function.</param>
/// <param name="Matches">Which of those.</param>
/// <param name="Begin">Told of one. What it returns completes when it has done with it.</param>
/// <param name="Answers">Whether it may answer, so that the standard has to wait for it.</param>
internal sealed record Listener(byte Stream, byte Function, Func<FrameSent, bool> Matches, Func<Arrival, Task> Begin, bool Answers = false)
{
    public bool Wants(FrameSent frame) => frame.Stream == Stream && frame.Function == Function && Matches(frame);
}

/// <summary>One end of a link: what arrives there, and who hears of it.</summary>
/// <remarks>
/// It stands between the connection and the standard. A node that answers goes first, then the standard, and
/// everybody else hears of a message when its answer has gone, as it is with a real program.
/// </remarks>
internal sealed class LinkSide(EndpointRole role, TimeProvider clock) : IDisposable
{
    private readonly ConcurrentDictionary<int, FrameSent> _coming = [];
    private readonly Lock _gate = new();
    private Listener[] _listeners = [];

    public EndpointRole Role => role;

    /// <summary>Gets the messages that have arrived and been dealt with.</summary>
    public FrameHistory Arrivals { get; } = new(clock);

    /// <summary>Gets the message that the standard is dealing with.</summary>
    public Arrival? Current { get; private set; }

    /// <summary>Gets something that says when the connection of this end is in another state.</summary>
    public Signal Changed { get; } = new();

    /// <summary>Gets a value indicating whether it is in Studio, and has a connection.</summary>
    public bool IsOurs => Connection is not null;

    /// <summary>Gets its connection. An end outside has one too, but not here.</summary>
    public HsmsConnection Connection { get; private set; } = null!;

    public void Attach(HsmsConnection connection)
    {
        Connection = connection;
        connection.StateChanged += OnStateChanged;
    }

    /// <summary>Takes note of a message that the other end has sent, by which this end knows it again.</summary>
    public void Expect(FrameSent frame)
    {
        if (frame.Kind == FrameKind.Data && (frame.Function & 1) != 0)
        {
            _coming[FrameTap.HeaderOf(frame).SystemBytes] = frame;
        }
    }

    /// <summary>Begins to tell somebody of what arrives.</summary>
    public IDisposable Listen(Listener listener)
    {
        lock (_gate)
        {
            _listeners = [.. _listeners, listener];
        }

        return new Ending(() =>
        {
            lock (_gate)
            {
                _listeners = [.. _listeners.Where(other => other != listener)];
            }
        });
    }

    /// <summary>Puts this end between the connection and the standard.</summary>
    public ISecsMessageRouter Wrap(ISecsMessageRouter standard) => new Router(this, standard);

    /// <inheritdoc/>
    public void Dispose() => Connection.StateChanged -= OnStateChanged;

    private void OnStateChanged(object? sender, HsmsConnectionStateChangedEventArgs e)
    {
        if (e.Current == HsmsConnectionState.NotConnected)
        {
            _coming.Clear();
        }

        Changed.Pulse();
    }

    private async ValueTask HandleAsync(SecsPrimaryHandler? standard, bool isKnownStream, SecsTransaction transaction, CancellationToken cancellationToken)
    {
        if (!_coming.TryRemove(transaction.SystemBytes, out var frame))
        {
            // Nothing of this end's own doing, so nobody is told of it.
            await (standard?.Invoke(transaction, cancellationToken) ?? ValueTask.CompletedTask).ConfigureAwait(false);
            return;
        }

        var arrival = new Arrival(frame, transaction);
        var listeners = Volatile.Read(ref _listeners).Where(listener => listener.Wants(frame)).ToArray();

        try
        {
            // Those who only want to know count as going from now on, so that a run does not end between the
            // answer and the first of their steps.
            foreach (var listener in listeners.Where(listener => !listener.Answers))
            {
                _ = listener.Begin(arrival);
            }

            foreach (var listener in listeners.Where(listener => listener.Answers))
            {
                await Task.WhenAny(listener.Begin(arrival), arrival.Answered).WaitAsync(cancellationToken).ConfigureAwait(false);

                if (arrival.Answered.IsCompleted)
                {
                    return;
                }
            }

            Current = arrival;

            if (standard is not null)
            {
                await standard(transaction, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                // Without somebody who listens the connection would have said this itself.
                var header = FrameTap.HeaderOf(frame);
                using var report = isKnownStream ? S9Messages.UnrecognizedFunction(header) : S9Messages.UnrecognizedStream(header);
                await Connection.PostAsync(report, cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            Current = null;
            Arrivals.Add(frame);
            arrival.Finish();
        }
    }

    private sealed class Router(LinkSide side, ISecsMessageRouter standard) : ISecsMessageRouter
    {
        public bool IsEmpty => false;

        // Whatever the standard would do with it is done in the handler below.
        public SecsPrimaryHandler? CatchAll => null;

        public bool TryGetHandler(byte stream, byte function, out SecsPrimaryHandler? handler)
        {
            var known = standard.TryGetHandler(stream, function, out var found) ? found : standard.CatchAll;

            if (known is null && !Volatile.Read(ref side._listeners).Any(listener => listener.Stream == stream && listener.Function == function))
            {
                handler = null;
                return false;
            }

            handler = (transaction, cancellationToken) => side.HandleAsync(known, standard.IsKnownStream(stream), transaction, cancellationToken);
            return true;
        }

        public bool IsKnownStream(byte stream) => standard.IsKnownStream(stream);
    }

    private sealed class Ending(Action end) : IDisposable
    {
        public void Dispose() => end();
    }
}
