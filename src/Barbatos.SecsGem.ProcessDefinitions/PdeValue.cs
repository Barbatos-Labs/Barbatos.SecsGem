// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ProcessDefinitions;

/// <summary>What an attribute of a process definition element says - <c>PDEATTRIBUTEVALUE</c>.</summary>
/// <remarks>
/// Text most of the time, and any other format where the attribute wants one: <c>executable</c> is a yes or a
/// no. It is kept as bytes and not as the item, because an item belongs to the message it arrived in and goes
/// with it.
/// </remarks>
public sealed class PdeValue
{
    private readonly byte[] _value;

    /// <summary>Copies a value.</summary>
    /// <param name="value">The value. Copied: it stays the caller's.</param>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    public PdeValue(SecsItem value)
    {
        ArgumentNullException.ThrowIfNull(value);

        Text = value.Format.IsText() ? value.GetString() : null;
        _value = value.ToByteArray();
    }

    /// <summary>Gets the text, or <see langword="null"/> when the value is something else.</summary>
    public string? Text { get; }

    /// <summary>Makes a value of a text.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The value.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    public static PdeValue From(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        using var item = SecsItem.A(text);

        return new PdeValue(item);
    }

    /// <summary>Makes a value of a yes or a no.</summary>
    /// <param name="flag">Which.</param>
    /// <returns>The value.</returns>
    public static PdeValue From(bool flag)
    {
        using var item = SecsItem.Boolean(flag);

        return new PdeValue(item);
    }

    /// <summary>Makes an item of the value.</summary>
    /// <returns>A new item, which the caller disposes.</returns>
    public SecsItem CreateItem() => SecsItem.Decode(_value);

    /// <summary>Returns the text, or the format of what is not text.</summary>
    /// <returns>For example <c>ETCH</c>, or <c>&lt;BOOLEAN [1]&gt;</c>.</returns>
    public override string ToString()
    {
        if (Text is { } text)
        {
            return text;
        }

        using var item = CreateItem();

        return item.ToString() ?? string.Empty;
    }
}
