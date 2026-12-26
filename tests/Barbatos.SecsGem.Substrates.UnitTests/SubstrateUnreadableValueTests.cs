// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;
using Barbatos.SecsGem.Testing;

namespace Barbatos.SecsGem.Substrates.UnitTests;

/// <summary>An attribute value this end cannot read is refused, and changes nothing.</summary>
/// <remarks>
/// Every one of the five settable attributes is text a host may set to the empty string, so reading
/// a number as empty cleared the label and answered <c>Successful</c>.
/// </remarks>
public class SubstrateUnreadableValueTests
{
    private static (SubstrateTracker Tracker, SubstrateObjectProvider Provider) Loaded()
    {
        var tracker = new SubstrateTracker();

        tracker.AddLocation("SLOT-1");
        tracker.AddLocation("SLOT-OUT");
        tracker.Add("W01", "SLOT-1");
        tracker.Describe("W01", "LOT-7", "Product", "Wafer", "SLOT-OUT", "READ-1");

        return (tracker, new SubstrateObjectProvider(tracker));
    }

    private static string[] Labels(SubstrateTracker tracker)
    {
        var substrate = tracker.FindSubstrate("W01")!;

        return [substrate.LotId, substrate.Usage, substrate.SubstrateType, substrate.DestinationLocationId, substrate.AcquiredId];
    }

    private static readonly string[] Original = ["LOT-7", "Product", "Wafer", "SLOT-OUT", "READ-1"];

    private const string Type = SubstrateObjectProvider.SubstrateType;

    /// <summary>Items that are there and are not text.</summary>
    private static SecsItem Shape(string shape) => shape switch
    {
        "a number" => SecsItem.U4(7),
        "a list" => SecsItem.L(SecsItem.A("LOT-9")),
        "a float" => SecsItem.F4(1.5f),
        "bytes" => SecsItem.B(1, 2),
        _ => throw new ArgumentOutOfRangeException(nameof(shape)),
    };

    [Theory]
    [InlineData("a number")]
    [InlineData("a list")]
    [InlineData("a float")]
    [InlineData("bytes")]
    public async Task A_label_that_is_not_text_is_refused_and_leaves_every_label_alone(string shape)
    {
        var (tracker, provider) = Loaded();

        foreach (var name in (string[])["LotID", "SubstrateUsage", "SubstrateType", "SubstrateDestinationLocID", "AcquiredID"])
        {
            Assert.Equal([ServiceErrorCodes.InvalidAttributeValue], await provider.TellAsync(Type, "W01", (name, Shape(shape))));
            Assert.Equal(Original, Labels(tracker));
        }

        // The one before it is not written either.
        Assert.Equal(
            [ServiceErrorCodes.InvalidAttributeValue],
            await provider.TellAsync(Type, "W01", ("LotID", SecsItem.A("LOT-9")), ("AcquiredID", Shape(shape))));

        Assert.Equal(Original, Labels(tracker));
    }

    [Fact]
    public async Task A_refused_destination_leaves_the_label_beside_it_alone()
    {
        var (tracker, provider) = Loaded();

        Assert.Equal(
            [ServiceErrorCodes.InvalidAttributeValue],
            await provider.TellAsync(Type, "W01", ("LotID", SecsItem.A("LOT-9")),
                ("SubstrateDestinationLocID", SecsItem.A("NOWHERE"))));

        Assert.Equal(Original, Labels(tracker));
    }

    [Fact]
    public async Task An_empty_label_is_still_a_value_whatever_it_is_empty_of()
    {
        var (tracker, provider) = Loaded();

        Assert.Empty(await provider.TellAsync(
                Type,
                "W01",
                ("LotID", SecsItem.A(string.Empty)),
                ("SubstrateUsage", SecsItem.L()),
                ("SubstrateDestinationLocID", SecsItem.U4())));

        Assert.Equal(["", "", "Wafer", "", "READ-1"], Labels(tracker));
    }
}
