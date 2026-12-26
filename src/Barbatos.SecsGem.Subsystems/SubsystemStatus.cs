// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Subsystems;

/// <summary>What a subsystem says about itself beside an answer - the list of <c>STATUS</c>.</summary>
/// <remarks>
/// <para>
/// <strong>The place is the only name.</strong> No message says which entry is which. The order here is that
/// of a carrier ID reader's manual, which is the only source that prints one, and it is what the four
/// properties read. <see cref="Values"/> is what was sent, for a subsystem that sends something else.
/// </para>
/// <para>A reader sends the list with an answer that is <see cref="SubsystemResult.Normal"/>, and an empty one with the rest.</para>
/// </remarks>
public sealed class SubsystemStatus
{
    /// <summary>Initialises a status from what is sent, in order.</summary>
    /// <param name="values">The entries.</param>
    /// <exception cref="ArgumentNullException"><paramref name="values"/> or one of its entries is <see langword="null"/>.</exception>
    public SubsystemStatus(params string[] values)
        : this((IReadOnlyList<string>)values)
    {
    }

    /// <summary>Initialises a status from what is sent, in order.</summary>
    /// <param name="values">The entries, which are copied.</param>
    /// <exception cref="ArgumentNullException"><paramref name="values"/> or one of its entries is <see langword="null"/>.</exception>
    public SubsystemStatus(IReadOnlyList<string> values)
    {
        ArgumentNullException.ThrowIfNull(values);

        string[] copy = [.. values];

        foreach (var value in copy)
        {
            ArgumentNullException.ThrowIfNull(value, nameof(values));
        }

        Values = copy;
    }

    /// <summary>Gets a status that says nothing: an empty list.</summary>
    public static SubsystemStatus None { get; } = new();

    /// <summary>Gets every entry, in the order it was sent.</summary>
    public IReadOnlyList<string> Values { get; }

    /// <summary>Gets the first entry: whether maintenance is due. <c>NE</c> is that it runs normally. <see langword="null"/> when it was not sent.</summary>
    public string? Maintenance => At(0);

    /// <summary>Gets the second entry: <c>0</c> for no alarm and <c>1</c> for one. <see langword="null"/> when it was not sent.</summary>
    public string? Alarm => At(1);

    /// <summary>Gets the third entry: <c>IDLE</c>, <c>BUSY</c>, or <c>MANT</c> for maintenance. <see langword="null"/> when it was not sent.</summary>
    public string? Operational => At(2);

    /// <summary>Gets the fourth entry: <c>IDLE</c>, <c>BUSY</c>, or <c>NOOP</c> for a head that does not work. <see langword="null"/> when it was not sent.</summary>
    /// <remarks>Empty when the target is the subsystem itself and not one of its heads.</remarks>
    public string? Head => At(3);

    /// <inheritdoc/>
    public override string ToString() => string.Join(", ", Values);

    private string? At(int place) => place < Values.Count ? Values[place] : null;
}
