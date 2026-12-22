// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Material.UnitTests;

/// <summary>Atomic transfers in which no two numbers are the same, so that one read for another shows.</summary>
internal static class Movements
{
    public static MaterialTransfer One(uint link) => new()
    {
        Link = link,
        Port = 21,
        ObjectName = "CAR-1",
        ObjectType = 22,
        Role = MaterialTransferRole.Secondary,
        Recipe = "SOFT",
        PartnerName = "AGV-3",
        PartnerPort = 23,
        Direction = MaterialTransferDirection.Send,
        Type = MaterialTransferType.Passive,
        Location = 24,
        StartsAutomatically = true,
    };

    public static MaterialTransferJobRequest Job(int transfers) => new()
    {
        DataId = 5,
        JobName = "JOB-1",
        Transfers = [.. Enumerable.Range(1, transfers).Select(static link => One((uint)link))],
    };
}
