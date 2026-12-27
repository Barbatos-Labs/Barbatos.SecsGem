// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGem;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Equipment;

namespace Barbatos.SecsGemStudio.SecsGem.Messages;

/// <summary>Makes items of the values that a project has, and values of the items that arrive.</summary>
internal static class Items
{
    /// <summary>Makes an item of a format, or nothing if the value does not go into it.</summary>
    /// <remarks>
    /// A variable of a scenario is often a text, whatever it is for, so a text that reads as a number is one
    /// where a number is wanted, and a number can be written where a text is.
    /// </remarks>
    public static SecsItem? Make(ItemFormat format, ParameterValue value)
    {
        var fitting = Fit(format, value);

        return fitting is null || !format.Holds(fitting) ? null : (format, fitting) switch
        {
            (ItemFormat.Ascii, TextValue text) => SecsItem.A(text.Text),
            (ItemFormat.Boolean, FlagValue flag) => SecsItem.Boolean(flag.Flag),
            (ItemFormat.Binary, NumberValue number) => SecsItem.B((byte)number.Number),
            (ItemFormat.U1, NumberValue number) => SecsItem.U1((byte)number.Number),
            (ItemFormat.U2, NumberValue number) => SecsItem.U2((ushort)number.Number),
            (ItemFormat.U4, NumberValue number) => SecsItem.U4((uint)number.Number),
            (ItemFormat.U8, NumberValue number) => SecsItem.U8((ulong)number.Number),
            (ItemFormat.I1, NumberValue number) => SecsItem.I1((sbyte)number.Number),
            (ItemFormat.I2, NumberValue number) => SecsItem.I2((short)number.Number),
            (ItemFormat.I4, NumberValue number) => SecsItem.I4((int)number.Number),
            (ItemFormat.I8, NumberValue number) => SecsItem.I8((long)number.Number),
            (ItemFormat.F4, NumberValue number) => SecsItem.F4((float)number.Number),
            (ItemFormat.F8, NumberValue number) => SecsItem.F8((double)number.Number),
            _ => null,
        };
    }

    /// <summary>Makes an item where nobody has said which format it has.</summary>
    public static SecsItem Make(ParameterValue value) => value switch
    {
        FlagValue flag => SecsItem.Boolean(flag.Flag),
        NumberValue number when ItemFormat.U4.Holds(number) => SecsItem.U4((uint)number.Number),
        NumberValue number when ItemFormat.I4.Holds(number) => SecsItem.I4((int)number.Number),
        NumberValue number when ItemFormat.I8.Holds(number) => SecsItem.I8((long)number.Number),
        NumberValue number => SecsItem.F8((double)number.Number),
        _ => SecsItem.A(value.ToString()),
    };

    /// <summary>Makes an item with nothing in it.</summary>
    public static SecsItem Empty(ItemFormat format) => SecsItem.Empty(format switch
    {
        ItemFormat.Ascii => SecsFormat.ASCII,
        ItemFormat.Binary => SecsFormat.Binary,
        ItemFormat.Boolean => SecsFormat.Boolean,
        ItemFormat.I1 => SecsFormat.I1,
        ItemFormat.I2 => SecsFormat.I2,
        ItemFormat.I4 => SecsFormat.I4,
        ItemFormat.I8 => SecsFormat.I8,
        ItemFormat.U1 => SecsFormat.U1,
        ItemFormat.U2 => SecsFormat.U2,
        ItemFormat.U4 => SecsFormat.U4,
        ItemFormat.U8 => SecsFormat.U8,
        ItemFormat.F4 => SecsFormat.F4,
        ItemFormat.F8 => SecsFormat.F8,
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, "There is no such format."),
    });

    /// <summary>Reads what is in an item, or nothing for a list or an empty one.</summary>
    /// <remarks>Several values in one item are one text, with a space between them, as SML writes them.</remarks>
    public static ParameterValue? ToValue(SecsItem item) => item.Format switch
    {
        SecsFormat.List => null,
        SecsFormat.Boolean => Of<bool>(item, flag => new FlagValue(flag)),
        SecsFormat.Binary or SecsFormat.U1 => Of<byte>(item, number => new NumberValue(number)),
        SecsFormat.U2 => Of<ushort>(item, number => new NumberValue(number)),
        SecsFormat.U4 => Of<uint>(item, number => new NumberValue(number)),
        SecsFormat.U8 => Of<ulong>(item, number => new NumberValue(number)),
        SecsFormat.I1 => Of<sbyte>(item, number => new NumberValue(number)),
        SecsFormat.I2 => Of<short>(item, number => new NumberValue(number)),
        SecsFormat.I4 => Of<int>(item, number => new NumberValue(number)),
        SecsFormat.I8 => Of<long>(item, number => new NumberValue(number)),
        SecsFormat.F4 => Of<float>(item, number => Real(number, number.ToString(CultureInfo.InvariantCulture))),
        SecsFormat.F8 => Of<double>(item, number => Real(number, number.ToString(CultureInfo.InvariantCulture))),
        _ => new TextValue(item.GetString()),
    };

    /// <summary>Reads a number that names something: a CEID, an ALID, a TRID.</summary>
    public static ulong? ToId(SecsItem? item)
        => item is not null && ToValue(item) is NumberValue { Number: >= 0 and <= ulong.MaxValue } id && decimal.IsInteger(id.Number) ? (ulong)id.Number : null;

    /// <summary>Goes into a list by places: 1.0 is the first in the second.</summary>
    /// <returns>The item, or nothing if there is none there.</returns>
    public static SecsItem? At(SecsItem item, IEnumerable<int> path)
    {
        var at = item;

        foreach (var place in path)
        {
            if (!at.IsList || place < 0 || place >= at.Count)
            {
                return null;
            }

            at = at[place];
        }

        return at;
    }

    private static ParameterValue? Fit(ItemFormat format, ParameterValue value) => (format, value) switch
    {
        (ItemFormat.Ascii, NumberValue or FlagValue) => new TextValue(value.ToString()!),
        (ItemFormat.Boolean, TextValue text) => bool.TryParse(text.Text, out var flag) ? new FlagValue(flag) : null,
        (ItemFormat.Ascii or ItemFormat.Boolean, _) => value,
        (_, TextValue text) => decimal.TryParse(text.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? new NumberValue(number) : null,
        _ => value,
    };

    private static ParameterValue? Of<T>(SecsItem item, Func<T, ParameterValue> one)
        where T : unmanaged, IEquatable<T>
    {
        var values = item.GetSpan<T>();

        if (values.Length <= 1)
        {
            return values.Length == 0 ? null : one(values[0]);
        }

        var texts = new string[values.Length];

        for (var index = 0; index < values.Length; index++)
        {
            texts[index] = one(values[index]).ToString()!;
        }

        return new TextValue(string.Join(' ', texts));
    }

    /// <summary>
    /// What a machine measures can be no number at all, or more than a decimal holds. The shortest text that
    /// means it is what a person expects: 12.1 and not 12.1000003815.
    /// </summary>
    private static ParameterValue Real(double number, string text)
        => double.IsFinite(number) && decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var exact) ? new NumberValue(exact) : new TextValue(text);
}
