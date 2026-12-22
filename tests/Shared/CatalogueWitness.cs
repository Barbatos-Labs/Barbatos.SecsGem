// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.IO.Pipelines;
using Barbatos.SecsGem.Catalog;
using Barbatos.SecsGem.Hsms;

namespace Barbatos.SecsGem.Testing;

/// <summary>Reads every frame both ends of a link write and holds it against the catalogue.</summary>
/// <remarks>
/// <para>
/// <strong>Two ends of one library agree with each other whatever they write.</strong> Every pair
/// harness here has this library at both ends, so a message with a level of list too many, or one
/// sent under a number that means something else, passes every test the pair can run. This reads
/// what actually crossed and asks the catalogue, which nobody here wrote from the code.
/// </para>
/// <para>
/// It records and does not assert, because plenty of tests write a wrong body on purpose. One test
/// a package drives everything the package sends and asserts then.
/// </para>
/// <para>
/// <strong>An empty item fits every row</strong>, because empty is how E5 says that there is nothing. So
/// a field that a test never fills is a field nobody has checked: S1F10 went out as text for a hundred
/// chapters where its two items are bytes, and this passed it because both were empty.
/// <see cref="NeverFilled"/> names those.
/// </para>
/// </remarks>
internal sealed class CatalogueWitness
{
    private readonly ConcurrentQueue<Sighting> _seen = new();
    private readonly ConcurrentDictionary<string, bool> _fields = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, byte> _foreign = new(StringComparer.Ordinal);

    /// <summary>Gets every data message either end has written, in the order each end wrote them.</summary>
    public IReadOnlyCollection<Sighting> Seen => _seen;

    /// <summary>Gets the messages that do not have the body the catalogue prints, once each.</summary>
    public IReadOnlyList<string> Mismatches
        => [.. _seen.Where(one => one.Mismatch is not null).Select(one => one.ToString()).Distinct().Order(StringComparer.Ordinal)];

    /// <summary>Gets the fields that crossed and were empty each time, as <c>S1F10 TSIP</c>.</summary>
    public IReadOnlyList<string> NeverFilled
        => [.. _fields.Where(one => !one.Value).Select(one => one.Key).Order(StringComparer.Ordinal)];

    /// <summary>Gets the fields that were empty in a format their item does not have, as <c>S1F10 TSIP (A)</c>.</summary>
    public IReadOnlyList<string> EmptyInAnotherFormat => [.. _foreign.Keys.Order(StringComparer.Ordinal)];

    /// <summary>Puts the witness on one end of a link.</summary>
    /// <param name="inner">The transport that end would otherwise use.</param>
    /// <returns>A transport that records what the end writes.</returns>
    public ISecsTransport Wrap(ISecsTransport inner)
    {
        ArgumentNullException.ThrowIfNull(inner);

        return new WitnessedTransport(inner, this);
    }

    private void Read(byte stream, byte function, ReadOnlyMemory<byte> body)
    {
        using var message = new SecsMessage(stream, function, replyExpected: false)
        {
            Item = body.IsEmpty ? null : SecsItem.Decode(body),
        };

        var row = message.Catalogued();

        if (row is not null && message.Item is { } item && row.FindMismatch(message) is null)
        {
            Fill($"S{stream}F{function}", row.Body, item);
        }

        _seen.Enqueue(new Sighting(
            stream,
            function,
            row is null ? "the catalogue has no such message" : row.FindMismatch(message)));
    }

    private void Fill(string message, SecsBodyStructure node, SecsItem item)
    {
        switch (node.Kind)
        {
            case SecsBodyNodeKind.Item:
                var name = $"{message} {node.ItemName}";

                _fields.AddOrUpdate(name, item.Count > 0, (_, filled) => filled || item.Count > 0);

                if (item.Count == 0 && SecsCatalog.TryGetDataItem(node.ItemName!, out var defined) && !defined!.Formats.Contains(item.Format))
                {
                    _foreign.TryAdd($"{name} ({item.Format.ToSmlToken()})", 0);
                }

                break;

            case SecsBodyNodeKind.Choice:
                Fill(message, node.Children.First(child => child.FindMismatch(item) is null), item);
                break;

            case SecsBodyNodeKind.List or SecsBodyNodeKind.Repeat when item.IsList:
                for (var i = 0; i < item.Count; i++)
                {
                    Fill(message, node.Children[Math.Min(i, node.Children.Count - 1)], item[i]);
                }

                break;
        }
    }

    /// <summary>One data message that crossed.</summary>
    /// <param name="Stream">S.</param>
    /// <param name="Function">F.</param>
    /// <param name="Mismatch">What is wrong with it, or null when it is what the catalogue prints.</param>
    internal sealed record Sighting(byte Stream, byte Function, string? Mismatch)
    {
        /// <inheritdoc/>
        public override string ToString() => $"S{Stream}F{Function}: {Mismatch ?? "as printed"}";
    }

    private sealed class WitnessedTransport(ISecsTransport inner, CatalogueWitness witness) : ISecsTransport
    {
        public bool IsActive => inner.IsActive;

        public string Description => inner.Description;

        public async ValueTask<ISecsTransportConnection> ConnectAsync(CancellationToken cancellationToken = default)
            => new WitnessedConnection(await inner.ConnectAsync(cancellationToken).ConfigureAwait(false), witness);

        public ValueTask DisposeAsync() => inner.DisposeAsync();
    }

    private sealed class WitnessedConnection(ISecsTransportConnection inner, CatalogueWitness witness)
        : ISecsTransportConnection
    {
        private readonly DuplexPipe _pipe = new(inner.Pipe.Input, new WitnessedWriter(inner.Pipe.Output, witness));

        public IDuplexPipe Pipe => _pipe;

        public string RemoteDescription => inner.RemoteDescription;

        public ValueTask DisposeAsync() => inner.DisposeAsync();
    }

    /// <summary>A writer that keeps what is written until a whole frame is there to be read.</summary>
    /// <remarks>The connection writes under one lock, so nothing here needs one of its own.</remarks>
    private sealed class WitnessedWriter(PipeWriter inner, CatalogueWitness witness) : PipeWriter
    {
        private const int LengthBytes = 4;
        private const int HeaderBytes = 10;

        private readonly List<byte> _pending = [];
        private Memory<byte> _lent;

        public override void Advance(int bytes)
        {
            foreach (var value in _lent.Span[..bytes])
            {
                _pending.Add(value);
            }

            _lent = _lent[bytes..];
            inner.Advance(bytes);
        }

        public override Memory<byte> GetMemory(int sizeHint = 0) => _lent = inner.GetMemory(sizeHint);

        public override Span<byte> GetSpan(int sizeHint = 0) => GetMemory(sizeHint).Span;

        public override void CancelPendingFlush() => inner.CancelPendingFlush();

        public override void Complete(Exception? exception = null) => inner.Complete(exception);

        public override ValueTask<FlushResult> FlushAsync(CancellationToken cancellationToken = default)
        {
            // Before the flush, so that whoever the frame wakes finds it already recorded.
            ReadWholeFrames();

            return inner.FlushAsync(cancellationToken);
        }

        private void ReadWholeFrames()
        {
            while (_pending.Count >= LengthBytes)
            {
                byte[] written = [.. _pending];
                var length = BinaryPrimitives.ReadInt32BigEndian(written);

                if (written.Length < LengthBytes + length)
                {
                    return;
                }

                // An SType of nought is a data message; the rest are HSMS talking to itself.
                if (written[LengthBytes + 5] == 0)
                {
                    witness.Read(
                        (byte)(written[LengthBytes + 2] & 0x7F),
                        written[LengthBytes + 3],
                        written.AsMemory(LengthBytes + HeaderBytes, length - HeaderBytes));
                }

                _pending.RemoveRange(0, LengthBytes + length);
            }
        }
    }
}
