// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Domain.Equipment;

/// <summary>How a value goes over the wire: the formats of SECS-II that hold one value or a text.</summary>
public enum ItemFormat
{
    /// <summary>Text.</summary>
    Ascii,

    /// <summary>One byte.</summary>
    Binary,

    /// <summary>True or false.</summary>
    Boolean,

    /// <summary>A signed number of one byte.</summary>
    I1,

    /// <summary>A signed number of two bytes.</summary>
    I2,

    /// <summary>A signed number of four bytes.</summary>
    I4,

    /// <summary>A signed number of eight bytes.</summary>
    I8,

    /// <summary>A number of one byte.</summary>
    U1,

    /// <summary>A number of two bytes.</summary>
    U2,

    /// <summary>A number of four bytes.</summary>
    U4,

    /// <summary>A number of eight bytes.</summary>
    U8,

    /// <summary>A real number of four bytes.</summary>
    F4,

    /// <summary>A real number of eight bytes.</summary>
    F8,
}

/// <summary>What fits into which format.</summary>
public static class ItemFormats
{
    /// <summary>Asks whether a value can be sent in a format without becoming another.</summary>
    public static bool Holds(this ItemFormat format, ParameterValue value) => (format, value) switch
    {
        // One byte for each letter is what the wire has. A letter beyond that would arrive as another one.
        (ItemFormat.Ascii, TextValue text) => text.Text.All(char.IsAscii),
        (ItemFormat.Boolean, FlagValue) => true,
        (ItemFormat.Binary or ItemFormat.U1, NumberValue number) => IsWhole(number, byte.MinValue, byte.MaxValue),
        (ItemFormat.U2, NumberValue number) => IsWhole(number, ushort.MinValue, ushort.MaxValue),
        (ItemFormat.U4, NumberValue number) => IsWhole(number, uint.MinValue, uint.MaxValue),
        (ItemFormat.U8, NumberValue number) => IsWhole(number, ulong.MinValue, ulong.MaxValue),
        (ItemFormat.I1, NumberValue number) => IsWhole(number, sbyte.MinValue, sbyte.MaxValue),
        (ItemFormat.I2, NumberValue number) => IsWhole(number, short.MinValue, short.MaxValue),
        (ItemFormat.I4, NumberValue number) => IsWhole(number, int.MinValue, int.MaxValue),
        (ItemFormat.I8, NumberValue number) => IsWhole(number, long.MinValue, long.MaxValue),
        (ItemFormat.F4 or ItemFormat.F8, NumberValue) => true,
        _ => false,
    };

    private static bool IsWhole(NumberValue value, decimal least, decimal most)
        => decimal.IsInteger(value.Number) && value.Number >= least && value.Number <= most;
}
