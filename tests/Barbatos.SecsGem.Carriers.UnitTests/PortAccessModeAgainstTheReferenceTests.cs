// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Catalog;

namespace Barbatos.SecsGem.Carriers.UnitTests;

/// <summary><see cref="PortAccessMode"/> against <c>ACCESSMODE</c>, the item S3F27 carries.</summary>
/// <remarks>
/// This file used to record a disagreement: the catalogue's old source numbered the two modes the
/// other way round, and the enum was left alone because no number crossed the link. The three
/// sources behind the catalogue now number them as this package always has.
/// </remarks>
public class PortAccessModeAgainstTheReferenceTests
{
    [Fact]
    public void The_two_modes_are_numbered_as_the_item_numbers_them()
    {
        Assert.True(SecsCatalog.TryGetDataItem("ACCESSMODE", out var defined));

        Assert.True(defined!.AreCodesConfirmed);
        Assert.Equal<byte[]>([3], [.. defined.Streams]);
        Assert.Equal("Manual", defined.MeaningOf("0"));
        Assert.Equal("Auto", defined.MeaningOf("1"));

        Assert.Equal((byte)0, (byte)PortAccessMode.Manual);
        Assert.Equal((byte)1, (byte)PortAccessMode.Auto);
        Assert.Equal(defined.Codes.Count, Enum.GetValues<PortAccessMode>().Length);
    }
}
