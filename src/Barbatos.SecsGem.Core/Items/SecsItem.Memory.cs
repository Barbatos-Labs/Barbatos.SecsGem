// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using CommunityToolkit.HighPerformance;

namespace Barbatos.SecsGem;

public partial class SecsItem
{
    /// <summary>
    /// A value-array item - every format except <see cref="SecsFormat.List"/>,
    /// <see cref="SecsFormat.ASCII"/> and <see cref="SecsFormat.JIS8"/>.
    /// </summary>
    /// <typeparam name="T">The element type matching the item's format.</typeparam>
    /// <remarks>
    /// Owns nothing: the <see cref="Memory{T}"/> belongs to whoever built the item.
    /// <see cref="PooledMemoryItem{T}"/> is the variant that owns a rented buffer.
    /// </remarks>
    [DebuggerTypeProxy(typeof(MemoryItem<>.MemoryItemDebugView))]
    [SkipLocalsInit]
    private class MemoryItem<T> : SecsItem
        where T : unmanaged, IEquatable<T>
    {
        private readonly Memory<T> _memory;
        private volatile bool _isReleased;

        internal MemoryItem(SecsFormat format, Memory<T> value)
            : base(format)
            => _memory = value;

        // The length is the item's own, and says nothing that could be somebody else's.
        public sealed override int Count => _memory.Length;

        /// <summary>The payload, while it is this item's.</summary>
        /// <remarks>
        /// The memory goes on pointing into the array after that has gone back to the pool, and the next message
        /// is in it by then. Reading it would give another message's values under this one's name.
        /// </remarks>
        private Memory<T> Value
        {
            get
            {
                ObjectDisposedException.ThrowIf(_isReleased, typeof(SecsItem));

                return _memory;
            }
        }

        public sealed override ref TResult FirstValue<TResult>()
        {
            var span = Value.Span;
            if (span.Length * Unsafe.SizeOf<T>() < Unsafe.SizeOf<TResult>())
            {
                ThrowTooShort();
            }

            return ref Unsafe.As<T, TResult>(ref MemoryMarshal.GetReference(span));

            [DoesNotReturn]
            static void ThrowTooShort()
                => throw new IndexOutOfRangeException(
                    $"The item is empty or its payload is shorter than {typeof(TResult).Name}.");
        }

        public sealed override TResult FirstValueOrDefault<TResult>(TResult defaultValue = default)
        {
            var span = Value.Span;
            return span.Length * Unsafe.SizeOf<T>() < Unsafe.SizeOf<TResult>()
                ? defaultValue
                : Unsafe.As<T, TResult>(ref MemoryMarshal.GetReference(span));
        }

        public sealed override Memory<TResult> GetMemory<TResult>() => Value.Cast<T, TResult>();

        public sealed override ReadOnlySpan<TResult> GetSpan<TResult>()
            => MemoryMarshal.Cast<T, TResult>(Value.Span);

        public sealed override bool TryGetSpan<TResult>(out ReadOnlySpan<TResult> values)
        {
            values = MemoryMarshal.Cast<T, TResult>(Value.Span);
            return true;
        }

        public sealed override void EncodeTo(IBufferWriter<byte> writer, SecsCodecOptions options)
        {
            ArgumentNullException.ThrowIfNull(writer);
            ArgumentNullException.ThrowIfNull(options);

            var value = Value;
            if (value.IsEmpty)
            {
                WriteEmptyItemHeader(Format, writer);
                return;
            }

            var sourceBytes = MemoryMarshal.AsBytes(value.Span);
            var byteLength = sourceBytes.Length;

            WriteItemHeader(Format, byteLength, writer);

            // Copy straight into the writer's span and byte-swap in place: one pass, no scratch
            // buffer, and nothing the Large Object Heap ever sees.
            var destination = writer.GetSpan(byteLength)[..byteLength];
            sourceBytes.CopyTo(destination);
            EndiannessHelper.SwapIfNeeded(MemoryMarshal.Cast<byte, T>(destination));
            writer.Advance(byteLength);
        }

        private protected sealed override bool EqualsCore(SecsItem other)
            => Format == other.Format
            && other is MemoryItem<T> memory
            && Value.Span.SequenceEqual(memory.Value.Span);

        /// <summary>Has every read from now on throw. Called before the buffer goes back.</summary>
        private protected void Release() => _isReleased = true;

        private sealed class MemoryItemDebugView(MemoryItem<T> item)
        {
            [DebuggerBrowsable(DebuggerBrowsableState.RootHidden)]
            public T[] Values => item.Value.ToArray();
        }
    }

    /// <summary>
    /// A value-array item whose payload is rented from a pool and returned on <see cref="Dispose"/>.
    /// </summary>
    /// <typeparam name="T">The element type matching the item's format.</typeparam>
    /// <remarks>
    /// The decoder picks this over <see cref="MemoryItem{T}"/> once a payload passes
    /// <see cref="SecsCodecOptions.PooledPayloadThreshold"/>, which is how a stream of large
    /// messages runs without allocating - and why disposing a received message matters.
    /// </remarks>
    private sealed class PooledMemoryItem<T> : MemoryItem<T>
        where T : unmanaged, IEquatable<T>
    {
        private IMemoryOwner<T>? _owner;

        internal PooledMemoryItem(SecsFormat format, IMemoryOwner<T> owner)
            : base(format, owner.Memory)
            => _owner = owner;

        // Once, whoever comes first. Two ends of a closing connection may each let go of a message, and a
        // buffer that goes back twice is lent to two messages at a time.
        protected override void DisposeCore()
        {
            if (Interlocked.Exchange(ref _owner, null) is { } owner)
            {
                Release();
                owner.Dispose();
            }
        }
    }
}
