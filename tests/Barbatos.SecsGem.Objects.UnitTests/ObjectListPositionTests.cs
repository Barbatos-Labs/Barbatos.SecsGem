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
    private const string Chamber = "PM1";

    private static ObjectInMemoryProvider Carriers()
    {
        var provider = new ObjectInMemoryProvider();

        provider.Add("CAR-001", "Carrier");
        provider.Set("CAR-001", "SlotCount", SecsItem.U1(25));
        provider.Set("CAR-001", "LotId", SecsItem.A("LOT-2026-1115"));

        return provider;
    }

    private static void TwoVariables(EnhancedInMemoryProvider store)
    {
        store.SetVariable(Chamber, EnhancedVariableKind.StatusVariable, 1, SecsItem.U4(10));
        store.SetVariable(Chamber, EnhancedVariableKind.StatusVariable, 2, SecsItem.U4(20));
    }

    // ------------------------------------------------------------ enhanced stream 2

    [Fact]
    public async Task A_value_request_of_one_unreadable_identifier_is_not_a_request_for_everything()
    {
        await using var pair = EnhancedPair.Start(TwoVariables);
        await pair.OpenAsync();

        using var primary = new SecsMessage(2, 57, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.A(Chamber), SecsItem.L(SecsItem.U4())),
        };

        using var reply = await pair.HostLink.SendAsync(primary, EnhancedPair.Token);

        // One position, holding the placeholder an unknown identifier gets. It used to be both
        // variables, which a host reading positionally would take for the first one asked about.
        Assert.NotNull(reply.Item);
        Assert.Equal(1, reply.Item.Count);
        Assert.True(reply.Item.Items[0] is { IsList: true, Count: 0 });
    }

    [Fact]
    public async Task An_unreadable_identifier_keeps_its_place_between_two_readable_ones()
    {
        await using var pair = EnhancedPair.Start(TwoVariables);
        await pair.OpenAsync();

        using var primary = new SecsMessage(2, 57, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.A(Chamber), SecsItem.L(SecsItem.U4(1), SecsItem.A("x"), SecsItem.U4(2))),
        };

        using var reply = await pair.HostLink.SendAsync(primary, EnhancedPair.Token);

        // Three positions. The middle one used to be dropped and the alignment then trimmed the
        // answer to two - both right, and at the wrong positions for a host that asked three.
        Assert.NotNull(reply.Item);
        Assert.Equal(3, reply.Item.Count);
        Assert.Equal(10u, reply.Item.Items[0].FirstValueOrDefault<uint>());
        Assert.True(reply.Item.Items[1] is { IsList: true, Count: 0 });
        Assert.Equal(20u, reply.Item.Items[2].FirstValueOrDefault<uint>());
    }

    [Fact]
    public async Task A_provider_is_not_asked_for_everything_when_nothing_asked_about_could_be_read()
    {
        var provider = new RecordingProvider();

        await using var pair = EnhancedPair.Start(provider: provider);
        await pair.OpenAsync();

        using var primary = new SecsMessage(2, 57, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.A(Chamber), SecsItem.L(SecsItem.U4(), SecsItem.A("x"))),
        };

        using var reply = await pair.HostLink.SendAsync(primary, EnhancedPair.Token);

        // The reply would come out the same either way, because the alignment puts placeholders
        // at unreadable positions whatever the provider returns. What differs is the provider's
        // work: the empty list is its "everything", and a machine with thousands of variables
        // would read every one of them to answer a host that named none it could read.
        Assert.Equal(2, reply.Item!.Count);
        Assert.Empty(provider.Asked);

        using var mixed = new SecsMessage(2, 57, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.A(Chamber), SecsItem.L(SecsItem.U4(), SecsItem.U4(3))),
        };

        using var answered = await pair.HostLink.SendAsync(mixed, EnhancedPair.Token);

        // And with one readable identifier, that one alone is what the provider is asked about.
        Assert.Equal<uint[]>([3], [.. Assert.Single(provider.Asked)]);
    }

    [Fact]
    public async Task An_identifier_no_U4_holds_is_not_clamped_onto_the_largest_one()
    {
        await using var pair = EnhancedPair.Start(store =>
            store.SetVariable(Chamber, EnhancedVariableKind.StatusVariable, uint.MaxValue, SecsItem.A("the largest")));

        await pair.OpenAsync();

        using var primary = new SecsMessage(2, 57, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.A(Chamber), SecsItem.L(SecsItem.U8(1UL << 32))),
        };

        using var reply = await pair.HostLink.SendAsync(primary, EnhancedPair.Token);

        Assert.NotNull(reply.Item);
        Assert.Equal(1, reply.Item.Count);
        Assert.True(reply.Item.Items[0] is { IsList: true, Count: 0 });
    }

    [Fact]
    public async Task An_alarm_request_of_one_unreadable_identifier_lists_no_alarm()
    {
        await using var pair = EnhancedPair.Start(store =>
        {
            store.SetAlarm(Chamber, new EnhancedAlarm { Id = 1, Code = 0x80, Text = "door" });
            store.SetAlarm(Chamber, new EnhancedAlarm { Id = 2, Code = 0x00, Text = "vacuum" });
        });

        await pair.OpenAsync();

        using var primary = new SecsMessage(2, 61, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.A(Chamber), SecsItem.L(SecsItem.U4())),
        };

        using var reply = await pair.HostLink.SendAsync(primary, EnhancedPair.Token);

        // S2F62's entries name their alarms, so nothing to keep a place for - and nothing asked
        // about that anybody could read. It used to be both alarms.
        Assert.NotNull(reply.Item);
        Assert.Equal(0, reply.Item.Count);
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

    /// <summary>A provider that records which identifiers it was asked about.</summary>
    private sealed class RecordingProvider : IEnhancedServiceProvider
    {
        public List<uint[]> Asked { get; } = [];

        public ValueTask<IReadOnlyList<SecsItem>> GetStatusVariablesAsync(
            EnhancedValueRequest request,
            CancellationToken cancellationToken)
        {
            Asked.Add([.. request.Ids]);
            return ValueTask.FromResult<IReadOnlyList<SecsItem>>([.. request.Ids.Select(id => SecsItem.U4(id))]);
        }
    }
}
