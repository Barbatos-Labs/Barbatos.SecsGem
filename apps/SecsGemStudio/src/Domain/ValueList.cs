// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;

namespace Barbatos.SecsGemStudio.Domain;

/// <summary>A list that never changes and is equal to another with the same elements.</summary>
/// <remarks>
/// A project is a tree of records. With an ordinary list in it, two trees that say the same would not be
/// equal, and a project that was saved and opened again could not be compared with the one before. A change
/// that changes nothing gives the same list back, so what was not touched can be told by its reference.
/// </remarks>
/// <typeparam name="T">What is in it.</typeparam>
[CollectionBuilder(typeof(ValueList), nameof(ValueList.Create))]
public sealed class ValueList<T> : IReadOnlyList<T>, IEquatable<ValueList<T>>
{
    private readonly ImmutableArray<T> _items;

    internal ValueList(ImmutableArray<T> items) => _items = items;

    /// <summary>Gets the list with nothing in it.</summary>
    public static ValueList<T> Empty { get; } = new([]);

    /// <inheritdoc/>
    public int Count => _items.Length;

    /// <inheritdoc/>
    public T this[int index] => _items[index];

    /// <summary>Compares two lists by what is in them, as the records that hold them are compared.</summary>
    public static bool operator ==(ValueList<T>? one, ValueList<T>? other) => one is null ? other is null : one.Equals(other);

    /// <summary>Compares two lists by what is in them.</summary>
    public static bool operator !=(ValueList<T>? one, ValueList<T>? other) => !(one == other);

    /// <summary>Puts one more at the end.</summary>
    public ValueList<T> Add(T item) => new(_items.Add(item));

    /// <summary>Puts some more at the end.</summary>
    public ValueList<T> AddRange(IEnumerable<T> items)
    {
        var added = _items.AddRange(items);
        return added.Length == _items.Length ? this : new ValueList<T>(added);
    }

    /// <summary>Takes out every element that fits.</summary>
    public ValueList<T> RemoveAll(Predicate<T> match)
    {
        var left = _items.RemoveAll(match);
        return left.Length == _items.Length ? this : new ValueList<T>(left);
    }

    /// <summary>Puts another in the place of each element.</summary>
    /// <returns>This list, if every element stayed what it was.</returns>
    public ValueList<T> Map(Func<T, T> change)
    {
        ImmutableArray<T>.Builder? changed = null;

        for (var index = 0; index < _items.Length; index++)
        {
            var before = _items[index];
            var after = change(before);

            if (!EqualityComparer<T>.Default.Equals(before, after))
            {
                changed ??= _items.ToBuilder();
                changed[index] = after;
            }
        }

        return changed is null ? this : new ValueList<T>(changed.MoveToImmutable());
    }

    /// <summary>Looks for the first element that fits.</summary>
    public T? Find(Func<T, bool> match) => _items.FirstOrDefault(match);

    /// <inheritdoc/>
    public bool Equals(ValueList<T>? other)
        => ReferenceEquals(this, other) || (other is not null && _items.AsSpan().SequenceEqual(other._items.AsSpan(), null));

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as ValueList<T>);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = default(HashCode);

        foreach (var item in _items)
        {
            hash.Add(item);
        }

        return hash.ToHashCode();
    }

    /// <summary>Goes through the elements without an allocation.</summary>
    public ImmutableArray<T>.Enumerator GetEnumerator() => _items.GetEnumerator();

    /// <inheritdoc/>
    public override string ToString() => $"[{string.Join(", ", _items)}]";

    IEnumerator<T> IEnumerable<T>.GetEnumerator() => ((IEnumerable<T>)_items).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable)_items).GetEnumerator();
}

/// <summary>Makes lists.</summary>
public static class ValueList
{
    /// <summary>Makes a list of what is there now.</summary>
    public static ValueList<T> Create<T>(ReadOnlySpan<T> items)
        => items.IsEmpty ? ValueList<T>.Empty : new ValueList<T>([.. items]);

    /// <summary>Makes a list of what is there now.</summary>
    public static ValueList<T> ToValueList<T>(this IEnumerable<T> items)
        => items as ValueList<T> ?? Create<T>([.. items]);
}
