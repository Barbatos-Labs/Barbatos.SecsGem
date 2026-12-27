// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;

namespace Barbatos.SecsGemStudio.Domain.UnitTests;

public sealed class ValueTests
{
    [Fact]
    public void ValuesAreEqualByWhatTheySay()
    {
        ParameterValue one = new ListValue([1, "a", new GroupValue([new("x", true)])]);
        ParameterValue other = new ListValue([1.0m, "a", new GroupValue([new("x", true)])]);

        Assert.Equal(one, other);
        Assert.Equal(one.GetHashCode(), other.GetHashCode());
        Assert.NotEqual<ParameterValue>(1, "1");
        Assert.NotEqual<ParameterValue>("lot", new VariableValue("lot"));
    }

    [Fact]
    public void AFieldIsThereOnce()
    {
        ValueList<Field> twice = [new("a", 1), new("b", 2), new("a", 3)];

        Assert.Throws<ArgumentException>(() => new GroupValue(twice));
        Assert.Throws<ArgumentException>(() => new GroupValue([]) with { Fields = twice });
        Assert.Throws<ArgumentException>(() => new Node { Id = new("n"), Type = "flow.start", Parameters = twice });
    }

    [Theory]
    [InlineData(ItemFormat.U1, 0, true)]
    [InlineData(ItemFormat.U1, 255, true)]
    [InlineData(ItemFormat.U1, 256, false)]
    [InlineData(ItemFormat.U1, -1, false)]
    [InlineData(ItemFormat.U1, 1.5, false)]
    [InlineData(ItemFormat.Binary, 255, true)]
    [InlineData(ItemFormat.Binary, 256, false)]
    [InlineData(ItemFormat.U2, 65535, true)]
    [InlineData(ItemFormat.U2, 65536, false)]
    [InlineData(ItemFormat.U4, 4294967295, true)]
    [InlineData(ItemFormat.U4, 4294967296, false)]
    [InlineData(ItemFormat.I1, -128, true)]
    [InlineData(ItemFormat.I1, 128, false)]
    [InlineData(ItemFormat.I2, -32768, true)]
    [InlineData(ItemFormat.I2, 32768, false)]
    [InlineData(ItemFormat.I4, -2147483648, true)]
    [InlineData(ItemFormat.I4, 2147483648, false)]
    [InlineData(ItemFormat.F4, 1.5, true)]
    [InlineData(ItemFormat.F8, -1.5, true)]
    [InlineData(ItemFormat.Ascii, 1, false)]
    [InlineData(ItemFormat.Boolean, 1, false)]
    public void ANumberFitsIntoAFormatOrDoesNot(ItemFormat format, double number, bool fits)
        => Assert.Equal(fits, format.Holds((decimal)number));

    [Fact]
    public void EightBytesAreHeldExactly()
    {
        Assert.True(ItemFormat.U8.Holds(new NumberValue(ulong.MaxValue)));
        Assert.False(ItemFormat.U8.Holds(new NumberValue((decimal)ulong.MaxValue + 1)));
        Assert.True(ItemFormat.I8.Holds(new NumberValue(long.MinValue)));
        Assert.False(ItemFormat.I8.Holds(new NumberValue((decimal)long.MinValue - 1)));
    }

    [Fact]
    public void OnlyWhatArrivesAsItWasSentFitsIntoAscii()
    {
        Assert.True(ItemFormat.Ascii.Holds("LOT-001"));
        Assert.False(ItemFormat.Ascii.Holds("Lô 1"));
        Assert.True(ItemFormat.Boolean.Holds(true));
        Assert.False(ItemFormat.U4.Holds("5"));
    }

    [Fact]
    public void APlaceIsANumber()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Placement(double.NaN, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Placement(0, 0, double.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CanvasPoint(0, double.NegativeInfinity));
    }

    [Fact]
    public void TheLinesOfAMessageEndInOneWay()
        => Assert.Equal("a\nb\n", new MessageTemplate { Id = new("m"), Sml = "a\r\nb\r" }.Sml);

    [Fact]
    public void TheMarkOfAFileIsNoPartOfAMessage()
        => Assert.Equal("S1F1 W .", new MessageTemplate { Id = new("m"), Sml = "\uFEFFS1F1 W ." }.Sml);
}
