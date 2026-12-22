// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;

namespace Barbatos.SecsGem.Gem;

/// <summary>One PPARM: a parameter of a formatted process program's command, with its format.</summary>
/// <remarks>
/// <para>
/// A PPARM is text, a boolean, or a number of any width, and which of them it is matters: a machine
/// that is sent <c>350</c> as text and as an <c>F4</c> has been sent two different programs. So this
/// keeps the item exactly as it arrived, and S7F26 gives back what S7F23 brought.
/// </para>
/// <para>
/// It holds a copy of the value and nothing of the message it came in, so it is safe to keep. Text,
/// <see cref="bool"/>, <see cref="int"/> and <see cref="double"/> convert to one by themselves, as
/// <c>A</c>, <c>BOOLEAN</c>, <c>I4</c> and <c>F8</c>; <see cref="From"/> takes any other format.
/// </para>
/// </remarks>
public sealed class GemProcessParameter : IEquatable<GemProcessParameter>
{
    private readonly byte[] _encoded;

    private GemProcessParameter(SecsItem item)
    {
        Format = item.Format;
        Count = item.Count;
        _encoded = item.ToByteArray();
    }

    /// <summary>Gets the format the parameter is sent in.</summary>
    public SecsFormat Format { get; }

    /// <summary>Gets how many characters or values it has.</summary>
    public int Count { get; }

    /// <summary>Gets the text, or <see langword="null"/> when the parameter is not text.</summary>
    /// <remarks>
    /// Not trimmed: a fixed-width parameter that arrived padded with spaces goes back padded the
    /// same way.
    /// </remarks>
    public string? Text
    {
        get
        {
            if (!Format.IsText())
            {
                return null;
            }

            using var item = ToItem();

            return item.Count == 0 ? string.Empty : item.GetString();
        }
    }

    /// <summary>Gets the first value of a boolean, or <see langword="null"/> when it is not one or is empty.</summary>
    public bool? Flag
    {
        get
        {
            if (Format != SecsFormat.Boolean || Count == 0)
            {
                return null;
            }

            using var item = ToItem();

            return item.FirstValueOrDefault<bool>();
        }
    }

    /// <summary>Gets the first value of a number, or <see langword="null"/> when it is not one or is empty.</summary>
    /// <remarks>
    /// A <see cref="double"/>, so an <c>I8</c> or <c>U8</c> past 2^53 is rounded here.
    /// <see cref="ToItem"/> has it exactly.
    /// </remarks>
    public double? Number => Numbers() is [var first, ..] ? first.Real : null;

    /// <summary>Converts text to an <c>A</c> parameter.</summary>
    /// <param name="value">The text.</param>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    public static implicit operator GemProcessParameter(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        using var item = SecsItem.A(value);

        return new GemProcessParameter(item);
    }

    /// <summary>Converts a boolean to a <c>BOOLEAN</c> parameter.</summary>
    /// <param name="value">The value.</param>
    public static implicit operator GemProcessParameter(bool value)
    {
        using var item = SecsItem.Boolean(value);

        return new GemProcessParameter(item);
    }

    /// <summary>Converts a whole number to an <c>I4</c> parameter.</summary>
    /// <param name="value">The value.</param>
    public static implicit operator GemProcessParameter(int value)
    {
        using var item = SecsItem.I4(value);

        return new GemProcessParameter(item);
    }

    /// <summary>Converts a number to an <c>F8</c> parameter.</summary>
    /// <param name="value">The value.</param>
    public static implicit operator GemProcessParameter(double value)
    {
        using var item = SecsItem.F8(value);

        return new GemProcessParameter(item);
    }

    /// <summary>Copies an item into a parameter.</summary>
    /// <param name="value">The item: text, a boolean, or numbers. Stays the caller's.</param>
    /// <returns>The parameter.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The item is a list or binary, which no PPARM is.</exception>
    public static GemProcessParameter From(SecsItem value)
    {
        ArgumentNullException.ThrowIfNull(value);

        return TryFrom(value, out var parameter)
            ? parameter!
            : throw new ArgumentException(
                $"A PPARM is text, a boolean or a number, and this is a {value.Format.GetName()}.",
                nameof(value));
    }

    /// <summary>Gets the parameter as an item of its own.</summary>
    /// <returns>A new item. The caller disposes it, or gives it to a message, which does.</returns>
    public SecsItem ToItem() => SecsItem.Decode(_encoded);

    /// <summary>Compares two parameters by format and value.</summary>
    /// <param name="other">The other one.</param>
    /// <returns><see langword="true"/> when both would be sent as the same bytes.</returns>
    /// <remarks>An <c>I4</c> of 5 and a <c>U1</c> of 5 are two parameters.</remarks>
    public bool Equals(GemProcessParameter? other)
        => other is not null && _encoded.AsSpan().SequenceEqual(other._encoded);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as GemProcessParameter);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = default(HashCode);
        hash.AddBytes(_encoded);

        return hash.ToHashCode();
    }

    /// <summary>Returns the value, with its format when it is not text.</summary>
    /// <returns>For example <c>SETPOINT</c>, <c>F8 350.5</c> or <c>Boolean True</c>.</returns>
    public override string ToString()
    {
        if (Text is { } text)
        {
            return text;
        }

        if (Format == SecsFormat.Boolean)
        {
            using var item = ToItem();

            return $"Boolean {string.Join(' ', item.GetSpan<bool>().ToArray())}";
        }

        return $"{Format.GetName()} {string.Join(' ', Numbers().Select(static one => one.ToString()))}";
    }

    internal static bool TryFrom(SecsItem item, out GemProcessParameter? parameter)
    {
        parameter = item.Format is SecsFormat.List or SecsFormat.Binary ? null : new GemProcessParameter(item);

        return parameter is not null;
    }

    /// <summary>Every value of a numeric parameter, or none when it is not one.</summary>
    internal IReadOnlyList<ProcessNumber> Numbers()
    {
        if (Format is SecsFormat.Boolean || Format.IsText())
        {
            return [];
        }

        using var item = ToItem();

        return Format switch
        {
            SecsFormat.U1 => Whole(item.GetSpan<byte>()),
            SecsFormat.U2 => Whole(item.GetSpan<ushort>()),
            SecsFormat.U4 => Whole(item.GetSpan<uint>()),
            SecsFormat.U8 => Whole(item.GetSpan<ulong>()),
            SecsFormat.I1 => Whole(item.GetSpan<sbyte>()),
            SecsFormat.I2 => Whole(item.GetSpan<short>()),
            SecsFormat.I4 => Whole(item.GetSpan<int>()),
            SecsFormat.I8 => Whole(item.GetSpan<long>()),
            SecsFormat.F4 => Real(item.GetSpan<float>()),
            _ => Real(item.GetSpan<double>()),
        };

        static ProcessNumber[] Whole<T>(ReadOnlySpan<T> values)
            where T : unmanaged, System.Numerics.IBinaryInteger<T>
        {
            var numbers = new ProcessNumber[values.Length];

            for (var i = 0; i < values.Length; i++)
            {
                numbers[i] = new ProcessNumber(double.CreateChecked(values[i]), decimal.CreateChecked(values[i]));
            }

            return numbers;
        }

        static ProcessNumber[] Real<T>(ReadOnlySpan<T> values)
            where T : unmanaged, System.Numerics.IFloatingPoint<T>
        {
            var numbers = new ProcessNumber[values.Length];

            for (var i = 0; i < values.Length; i++)
            {
                numbers[i] = new ProcessNumber(double.CreateChecked(values[i]), null);
            }

            return numbers;
        }
    }
}

/// <summary>A number out of a parameter, exact when it is a whole one.</summary>
/// <param name="Real">The number, rounded when it is past 2^53.</param>
/// <param name="Exact">The number when its format is an integer.</param>
internal readonly record struct ProcessNumber(double Real, decimal? Exact)
{
    /// <summary>Whether this one is no more than another. A NaN is no more than nothing.</summary>
    internal bool IsAtMost(ProcessNumber other)
        => Exact is { } mine && other.Exact is { } theirs ? mine <= theirs : Real <= other.Real;

    /// <inheritdoc/>
    public override string ToString()
        => Exact?.ToString(CultureInfo.InvariantCulture) ?? Real.ToString("R", CultureInfo.InvariantCulture);
}
