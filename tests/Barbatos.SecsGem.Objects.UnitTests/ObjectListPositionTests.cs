// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;

namespace Barbatos.SecsGem.Objects.UnitTests;

/// <summary>
/// A list of n names or identifiers is n, whatever this end could read of it.
/// </summary>
/// <remarks>
/// The same defect <c>Barbatos.SecsGem.Gem</c> had, two packages along: an element this end could
/// not read was skipped, and the list of none is "everything" on E39's enhanced stream 2 and on
/// stream 14's attribute lists alike. A host asking about one variable got every one, with no
/// identifier in the reply to say which was which; a host asking for one attribute by a numeric
/// <c>ATTRID</c> got the whole object, through every provider on stream 14.
/// </remarks>
public class ObjectListPositionTests
{
    private static ObjectInMemoryProvider Carriers()
    {
        var provider = new ObjectInMemoryProvider();

        provider.Add("CAR-001", "Carrier");
        provider.Set("CAR-001", "SlotCount", SecsItem.U1(25));
        provider.Set("CAR-001", "LotId", SecsItem.A("LOT-2026-1115"));

        return provider;
    }

    // ------------------------------------------------------------ stream 14 and S1F19

    [Fact]
    public async Task An_attribute_list_holding_a_number_is_not_a_request_for_every_attribute()
    {
        await using var pair = ObjectPair.Start(Carriers());
        await pair.OpenAsync();

        using var primary = new SecsMessage(14, 1, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.A("CAR-001"), SecsItem.A("Carrier"), SecsItem.L(SecsItem.U4(7))),
        };

        using var reply = await pair.AskerLink.SendAsync(primary, ObjectPair.Token);

        // A body this end could not read, and the zero-length list is S14F2's only way to say so.
        // It used to be the object with both of its attributes.
        Assert.Equal(2, reply.F);
        Assert.NotNull(reply.Item);
        Assert.Equal(0, reply.Item.Count);
    }

    [Fact]
    public async Task A_multi_object_attribute_list_holding_a_number_is_refused_too()
    {
        await using var pair = ObjectPair.Start(Carriers());
        await pair.OpenAsync();

        using var primary = new SecsMessage(14, 19, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.L(SecsItem.A("CAR-001")), SecsItem.L(SecsItem.U4(7))),
        };

        using var reply = await pair.AskerLink.SendAsync(primary, ObjectPair.Token);

        Assert.Equal(20, reply.F);
        Assert.NotNull(reply.Item);
        Assert.Equal(0, reply.Item.Count);
    }

    [Fact]
    public async Task An_empty_attribute_name_is_a_name_nothing_has_rather_than_every_name()
    {
        await using var pair = ObjectPair.Start(Carriers());
        await pair.OpenAsync();

        using var primary = new SecsMessage(14, 1, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.A("CAR-001"), SecsItem.A("Carrier"), SecsItem.L(SecsItem.A("    "))),
        };

        using var reply = await pair.AskerLink.SendAsync(primary, ObjectPair.Token);

        // The object is there, so the reply names it - with no attribute, because none is called
        // nothing. Both of its attributes would mean the padded name had read as the empty list.
        Assert.NotNull(reply.Item);
        Assert.Equal(2, reply.Item.Count);
        Assert.Equal(0, reply.Item.Items[1].Count);
    }

    [Fact]
    public async Task S1F19_says_why_when_its_attribute_list_cannot_be_read()
    {
        await using var pair = ObjectPair.Start(Carriers());
        await pair.OpenAsync();

        using var primary = new SecsMessage(1, 19, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.A("Carrier"), SecsItem.A("CAR-001"), SecsItem.L(SecsItem.U4(7))),
        };

        using var reply = await pair.AskerLink
            .SendAsync(primary, ObjectPair.Token)
            .AsTask()
            .WaitAsync(TimeSpan.FromSeconds(5), ObjectPair.Token);

        // The row that can give a reason gives one. It used to answer with every attribute and
        // ERRCODE 0.
        Assert.Equal(20, reply.F);
        Assert.Equal(0, reply.Item![0].Count);
        Assert.Equal(1u, reply.Item[1].FirstValueOrDefault<uint>());
        Assert.Contains("ATTRID", reply.Item[2].GetString(), StringComparison.Ordinal);
    }
}
