// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;
using Barbatos.SecsGem.Testing;

namespace Barbatos.SecsGem.Substrates.UnitTests;

/// <summary>An attribute value this end cannot read is refused, and changes nothing.</summary>
/// <remarks>
/// A lot may be set to the empty string, and nought is a wafer and product, so neither may stand for a value
/// that could not be read.
/// </remarks>
public class SubstrateUnreadableValueTests
{
    private const string Type = SubstrateObjectProvider.SubstrateType;

    private static (SubstrateTracker Tracker, SubstrateObjectProvider Provider) Loaded()
    {
        var tracker = new SubstrateTracker();

        tracker.AddLocation("SLOT-1");
        tracker.Add("W01", "SLOT-1");
        tracker.Describe("W01", "LOT-7", SubstrateUsage.Test, SubstrateKind.FlatPanel);

        return (tracker, new SubstrateObjectProvider(tracker));
    }

    private static void AssertLabels(SubstrateTracker tracker, string lotId = "LOT-7")
    {
        var substrate = tracker.FindSubstrate("W01")!;

        Assert.Equal(
            (lotId, SubstrateUsage.Test, SubstrateKind.FlatPanel),
            (substrate.LotId, substrate.Usage, substrate.Kind));
    }

    private static SecsItem Shape(string shape) => shape switch
    {
        "a number" => SecsItem.U4(7),
        "a list" => SecsItem.L(SecsItem.A("LOT-9")),
        "bytes" => SecsItem.B(1, 2),
        "a word" => SecsItem.A("Wafer"),
        "no code" => SecsItem.U1(),
        "two codes" => SecsItem.U1(0, 1),
        "a code past a byte" => SecsItem.U2(256),
        "a negative code" => SecsItem.I1(-1),
        _ => throw new ArgumentOutOfRangeException(nameof(shape)),
    };

    [Theory]
    [InlineData("LotID", "a number")]
    [InlineData("LotID", "a list")]
    [InlineData("LotID", "bytes")]
    [InlineData("SubstType", "a number")]
    [InlineData("SubstType", "a word")]
    [InlineData("SubstType", "a list")]
    [InlineData("SubstType", "no code")]
    [InlineData("SubstType", "two codes")]
    [InlineData("SubstType", "a code past a byte")]
    [InlineData("SubstUsage", "a word")]
    [InlineData("SubstUsage", "no code")]
    [InlineData("SubstUsage", "two codes")]
    [InlineData("SubstUsage", "a code past a byte")]
    [InlineData("SubstUsage", "a negative code")]
    public async Task A_label_that_cannot_be_read_is_refused_and_leaves_every_label_alone(string name, string shape)
    {
        var (tracker, provider) = Loaded();

        // The one before it is not written either.
        var other = name == "LotID" ? ("SubstUsage", SecsItem.U1(0)) : ("LotID", SecsItem.A("LOT-9"));

        Assert.Equal([ServiceErrorCodes.InvalidAttributeValue], await provider.TellAsync(Type, "W01", other, (name, Shape(shape))));
        AssertLabels(tracker);
    }

    [Fact]
    public async Task An_empty_lot_is_still_a_value_whatever_it_is_empty_of()
    {
        var (tracker, provider) = Loaded();

        Assert.Empty(await provider.TellAsync(Type, "W01", ("LotID", SecsItem.U4())));
        AssertLabels(tracker, lotId: string.Empty);
    }
}
