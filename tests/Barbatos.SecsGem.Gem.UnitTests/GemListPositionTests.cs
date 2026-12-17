// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Gem.UnitTests;

/// <summary>
/// A list of n identifiers is n, whatever this end could read of it.
/// </summary>
/// <remarks>
/// <para>
/// Every reader here used to skip an element it could not read, and in GEM the list of none means
/// <em>every</em>: every status variable at S1F3, every event at S2F37, every program at S7F17, the
/// whole stream at S2F43. So a list of one element nobody could read - a zero-length <c>U4</c>, a
/// number in a text item, an empty <c>PPID</c> - did the most a host can ask for. None of these
/// tests could fail before this file existed, because no test had ever sent one.
/// </para>
/// <para>
/// The rule is the host's own zero-length list and nothing else. A row that changes something
/// refuses the element; a row that answers puts the zero-length item an unknown identifier gets
/// in its place, which keeps a positional reply positional; and a single-identifier row answers
/// an unreadable one as an identifier it does not have - never as identifier zero, which is what
/// an absent one used to become.
/// </para>
/// </remarks>
public class GemListPositionTests
{
    private static SecsItem DataIdList(params SecsItem[] entries)
        => SecsItem.L(SecsItem.U4(1u), SecsItem.L(entries));

    /// <summary>The default model with identifier zero declared everywhere it can be.</summary>
    private static void ModelWithZeros(GemEquipmentModelBuilder builder)
    {
        GemLink.DefaultModel(builder);

        builder
            .AddEvent(0, "Zero")
            .AddReport(0, 1);
    }

    // ----------------------------------------------------------------- rows that answer

    [Fact(Timeout = 15_000)]
    public async Task A_status_request_of_one_unreadable_identifier_is_not_a_request_for_every_variable()
    {
        await using var link = GemLink.Start();
        await link.OpenAsync();

        using var reply = await link.RequestAsync(new SecsMessage(1, 3, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.U4()),
        });

        // One position asked about, one answered - and with the placeholder an unknown SVID gets.
        // It used to be both of this model's status variables.
        Assert.Equal(1, reply.Item!.Count);
        Assert.True(reply.Item[0] is { IsList: true, Count: 0 });
    }

    [Fact(Timeout = 15_000)]
    public async Task An_unreadable_identifier_keeps_its_place_so_the_values_after_it_stay_on_their_variables()
    {
        await using var link = GemLink.Start();
        await link.OpenAsync();

        // Text that is not digits, and a U8 no U4 holds - both are identifiers this machine does
        // not have, and both used to be dropped, shifting the pressure onto the second position.
        using var reply = await link.RequestAsync(new SecsMessage(1, 3, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.U4(1u), SecsItem.A("pressure"), SecsItem.U8(1UL << 32), SecsItem.U4(2u)),
        });

        Assert.Equal(4, reply.Item!.Count);
        Assert.Equal(5, reply.Item[0].FirstValueOrDefault<byte>());
        Assert.True(reply.Item[1] is { IsList: true, Count: 0 });
        Assert.True(reply.Item[2] is { IsList: true, Count: 0 });
        Assert.Equal(1013.25d, reply.Item[3].FirstValueOrDefault<double>());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_constant_request_keeps_the_position_of_an_unreadable_identifier()
    {
        await using var link = GemLink.Start();
        await link.OpenAsync();

        using var reply = await link.RequestAsync(new SecsMessage(2, 13, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.U4(), SecsItem.U4(100u)),
        });

        Assert.Equal(2, reply.Item!.Count);
        Assert.True(reply.Item[0] is { IsList: true, Count: 0 });
        Assert.Equal(42u, reply.Item[1].FirstValueOrDefault<uint>());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_namelist_entry_for_an_unreadable_identifier_is_a_zero_length_item_in_its_place()
    {
        await using var link = GemLink.Start();
        await link.OpenAsync();

        using var status = await link.RequestAsync(new SecsMessage(1, 11, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.U4()),
        });

        Assert.Equal(1, status.Item!.Count);
        Assert.True(status.Item[0] is { IsList: true, Count: 0 });

        using var events = await link.RequestAsync(new SecsMessage(1, 23, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.U4(1_000u), SecsItem.A("x")),
        });

        Assert.Equal(2, events.Item!.Count);
        Assert.Equal(1_000u, events.Item[0][0].FirstValueOrDefault<uint>());
        Assert.True(events.Item[1] is { IsList: true, Count: 0 });

        using var constants = await link.RequestAsync(new SecsMessage(2, 29, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.U4()),
        });

        Assert.Equal(1, constants.Item!.Count);
        Assert.True(constants.Item[0] is { IsList: true, Count: 0 });

        using var data = await link.RequestAsync(new SecsMessage(1, 21, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.U4()),
        });

        Assert.Equal(1, data.Item!.Count);
        Assert.True(data.Item[0] is { IsList: true, Count: 0 });
    }

    [Fact(Timeout = 15_000)]
    public async Task An_alarm_list_request_of_one_unreadable_identifier_lists_no_alarm()
    {
        await using var link = GemLink.Start();
        await link.OpenAsync();

        using var reply = await link.RequestAsync(new SecsMessage(5, 5, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.U4()),
        });

        Assert.Equal(1, reply.Item!.Count);
        Assert.True(reply.Item[0] is { IsList: true, Count: 0 });
    }

    [Fact(Timeout = 15_000)]
    public async Task A_limit_request_keeps_the_position_of_an_unreadable_or_oversized_identifier()
    {
        await using var link = GemLink.Start(limits: true);
        await link.OpenAsync();

        using var reply = await link.RequestAsync(new SecsMessage(2, 47, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.U4(), SecsItem.U8(1UL << 32), SecsItem.U4(2u)),
        });

        // Three positions. Both unreadable ones used to be dropped, which put variable 2's entry
        // first - and a request of only the first would have been "every variable with limits".
        Assert.Equal(3, reply.Item!.Count);
        Assert.True(reply.Item[0] is { IsList: true, Count: 0 });
        Assert.True(reply.Item[1] is { IsList: true, Count: 0 });
        Assert.Equal(2u, reply.Item[2][0].FirstValueOrDefault<uint>());
    }

    // ----------------------------------------------------------------- rows that change something

    [Fact(Timeout = 15_000)]
    public async Task One_unreadable_event_does_not_switch_every_event()
    {
        await using var link = GemLink.Start();
        await link.OpenAsync();

        using var reply = await link.RequestAsync(new SecsMessage(2, 37, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.Boolean(false), SecsItem.L(SecsItem.U4())),
        });

        // ERACK's one refusal. It used to be Accepted, with every event on the machine disabled.
        Assert.Equal((byte)GemEnableEventAcknowledgement.UnknownEvent, reply.Item!.FirstValueOrDefault<byte>());
        Assert.True(link.Equipment.Model.IsEventEnabled(1_000));
        Assert.True(link.Equipment.Model.IsEventEnabled(2_001));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_bare_unreadable_identifier_is_still_one_position()
    {
        await using var link = GemLink.Start();
        await link.OpenAsync();

        // A bare value where the list belongs is tolerated as a list of one, and one that cannot be
        // read is still one: dropping it left the list of none, which is the request for every
        // status variable and, at S2F37, the switch for every event.
        using (var status = await link.RequestAsync(new SecsMessage(1, 3, replyExpected: true)
        {
            Item = SecsItem.A("pressure"),
        }))
        {
            Assert.Equal(1, status.Item!.Count);
            Assert.True(status.Item[0] is { IsList: true, Count: 0 });
        }

        using var enable = await link.RequestAsync(new SecsMessage(2, 37, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.Boolean(false), SecsItem.U4()),
        });

        Assert.Equal((byte)GemEnableEventAcknowledgement.UnknownEvent, enable.Item!.FirstValueOrDefault<byte>());
        Assert.True(link.Equipment.Model.IsEventEnabled(1_000));
        Assert.True(link.Equipment.Model.IsEventEnabled(2_001));
    }

    [Fact(Timeout = 15_000)]
    public async Task One_unreadable_variable_does_not_delete_the_report_being_defined()
    {
        await using var link = GemLink.Start();
        await link.OpenAsync();

        using var reply = await link.RequestAsync(new SecsMessage(2, 33, replyExpected: true)
        {
            Item = DataIdList(SecsItem.L(SecsItem.U4(5_000u), SecsItem.L(SecsItem.U4()))),
        });

        // A definition with no variables deletes the report, so this used to answer Accepted and
        // take report 5000 away.
        Assert.Equal((byte)GemDefineReportAcknowledgement.InvalidFormat, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Equal<uint[]>([1, 2], [.. link.Equipment.Model.VariablesForReport(5_000)]);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_variable_no_U4_holds_is_unknown_rather_than_wrapped_onto_variable_zero()
    {
        await using var link = GemLink.Start(builder =>
        {
            GemLink.DefaultModel(builder);
            builder.AddStatusVariable(0, "Zero", () => SecsItem.U1(0));
        });

        await link.OpenAsync();

        using var reply = await link.RequestAsync(new SecsMessage(2, 33, replyExpected: true)
        {
            Item = DataIdList(SecsItem.L(SecsItem.U4(6_000u), SecsItem.L(SecsItem.U8(1UL << 32)))),
        });

        // The cast this replaced turned 2^32 into 0, and this model has a variable 0.
        Assert.Equal((byte)GemDefineReportAcknowledgement.UnknownVariable, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Empty(link.Equipment.Model.VariablesForReport(6_000));
    }

    [Fact(Timeout = 15_000)]
    public async Task One_unreadable_report_does_not_unlink_every_report_from_the_event()
    {
        await using var link = GemLink.Start();
        await link.OpenAsync();

        using var linked = await link.RequestAsync(new SecsMessage(2, 35, replyExpected: true)
        {
            Item = DataIdList(SecsItem.L(SecsItem.U4(1_000u), SecsItem.L(SecsItem.U4(5_000u)))),
        });

        Assert.Equal((byte)GemLinkReportAcknowledgement.Accepted, linked.Item!.FirstValueOrDefault<byte>());

        using var reply = await link.RequestAsync(new SecsMessage(2, 35, replyExpected: true)
        {
            Item = DataIdList(SecsItem.L(SecsItem.U4(1_000u), SecsItem.L(SecsItem.A("5000x")))),
        });

        Assert.Equal((byte)GemLinkReportAcknowledgement.InvalidFormat, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Equal<uint[]>([5_000], [.. link.Equipment.Model.ReportsForEvent(1_000)]);
    }

    [Fact(Timeout = 15_000)]
    public async Task One_unreadable_function_does_not_suppress_the_whole_stream()
    {
        await using var link = GemLink.Start(spool: new GemInMemorySpool());
        await link.OpenAsync();

        using var reply = await link.RequestAsync(new SecsMessage(2, 43, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.L(SecsItem.U1(6), SecsItem.L(SecsItem.U1()))),
        });

        // RSPACK 1 and no STRACK for the entry, the way an unreadable entry is answered. The empty
        // function list names the whole stream, so this used to stop spooling every report.
        Assert.Equal(SecsItem.B(1), reply.Item![0]);
        Assert.Equal(0, reply.Item[1].Count);
        Assert.Empty(link.Equipment.SpoolSuppressedMessages);
    }

    // ----------------------------------------------------------------- S7F17

    private static async Task<GemInMemoryProcessProgramStore> StoreOfThreeAsync(GemLink link, GemInMemoryProcessProgramStore store)
    {
        foreach (var id in new[] { "A", "B", "C" })
        {
            using var sent = await link.RequestAsync(new SecsMessage(7, 3, replyExpected: true)
            {
                Item = SecsItem.L(SecsItem.A(id), SecsItem.B(1)),
            });

            Assert.Equal((byte)GemProcessProgramAcknowledgement.Accepted, sent.Item!.FirstValueOrDefault<byte>());
        }

        Assert.Equal(3, store.Count);
        return store;
    }

    [Theory(Timeout = 15_000)]
    [InlineData("zero-length")]
    [InlineData("spaces")]
    public async Task An_empty_program_identifier_in_a_list_of_one_deletes_nothing(string shape)
    {
        var store = new GemInMemoryProcessProgramStore();

        await using var link = GemLink.Start(programs: store);
        await link.OpenAsync();
        await StoreOfThreeAsync(link, store);

        using var reply = await link.RequestAsync(new SecsMessage(7, 17, replyExpected: true)
        {
            Item = SecsItem.L(shape == "spaces" ? SecsItem.A("        ") : SecsItem.A(string.Empty)),
        });

        // A program nobody has. The zero-length one used to be skipped, the list came out empty,
        // and S7F17's empty list deleted all three.
        Assert.Equal((byte)GemProcessProgramAcknowledgement.NotFound, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Equal(3, store.Count);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("number in the list")]
    [InlineData("bare number")]
    [InlineData("no body")]
    public async Task A_delete_whose_body_is_not_a_list_of_text_deletes_nothing(string shape)
    {
        var store = new GemInMemoryProcessProgramStore();

        await using var link = GemLink.Start(programs: store);
        await link.OpenAsync();
        await StoreOfThreeAsync(link, store);

        var request = new SecsMessage(7, 17, replyExpected: true)
        {
            Item = shape switch
            {
                "number in the list" => SecsItem.L(SecsItem.U4(7u)),
                "bare number" => SecsItem.U4(7u),
                _ => null,
            },
        };

        using var reply = await link.RequestAsync(request);

        // LengthError, S7F3's answer to a body this stack could not read. Each of the three used
        // to read as the empty list and delete every program the machine held.
        Assert.Equal((byte)GemProcessProgramAcknowledgement.LengthError, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Equal(3, store.Count);
    }

    [Fact(Timeout = 15_000)]
    public async Task The_hosts_own_empty_list_still_deletes_every_program()
    {
        var store = new GemInMemoryProcessProgramStore();

        await using var link = GemLink.Start(programs: store);
        await link.OpenAsync();
        await StoreOfThreeAsync(link, store);

        using var reply = await link.RequestAsync(new SecsMessage(7, 17, replyExpected: true) { Item = SecsItem.L() });

        Assert.Equal((byte)GemProcessProgramAcknowledgement.Accepted, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Equal(0, store.Count);
    }

    // ----------------------------------------------------------------- single-identifier rows

    [Theory(Timeout = 15_000)]
    [InlineData("no body")]
    [InlineData("zero-length")]
    [InlineData("two of them")]
    public async Task An_event_report_request_naming_no_readable_event_is_not_event_zeros(string shape)
    {
        await using var link = GemLink.Start(ModelWithZeros);
        await link.OpenAsync();

        using var reply = await link.RequestAsync(new SecsMessage(6, 15, replyExpected: true) { Item = SingleIdShape(shape) });

        // This machine declares CEID 0, and an absent or unreadable CEID used to become it.
        Assert.Equal(0, reply.Item!.Count);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("no body")]
    [InlineData("zero-length")]
    public async Task A_report_request_naming_no_readable_report_is_not_report_zeros(string shape)
    {
        await using var link = GemLink.Start(ModelWithZeros);
        await link.OpenAsync();

        using var individual = await link.RequestAsync(new SecsMessage(6, 19, replyExpected: true) { Item = SingleIdShape(shape) });
        Assert.Equal(0, individual.Item!.Count);

        using var annotated = await link.RequestAsync(new SecsMessage(6, 17, replyExpected: true) { Item = SingleIdShape(shape) });
        Assert.Equal(0, annotated.Item!.Count);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("no body")]
    [InlineData("zero-length")]
    public async Task A_notification_report_request_naming_no_readable_event_is_not_event_zeros(string shape)
    {
        await using var link = GemLink.Start(ModelWithZeros);
        await link.OpenAsync();

        using var reply = await link.RequestAsync(new SecsMessage(6, 27, replyExpected: true) { Item = SingleIdShape(shape) });

        Assert.Equal(0, reply.Item!.Count);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_unreadable_data_identifier_never_reaches_the_application_as_zero()
    {
        await using var link = GemLink.Start();
        await link.OpenAsync();

        List<uint> asked = [];

        link.Equipment.AnswerDataTransfer = id =>
        {
            asked.Add(id);
            return SecsItem.A("filed");
        };

        using var reply = await link.RequestAsync(new SecsMessage(6, 7, replyExpected: true) { Item = SecsItem.U4() });

        Assert.Equal(0, reply.Item!.Count);
        Assert.Empty(asked);

        using var named = await link.RequestAsync(new SecsMessage(6, 7, replyExpected: true) { Item = SecsItem.U4(0u) });

        // Zero itself is an identifier and is asked about - the fix is about absence, not zero.
        Assert.Equal(2, named.Item!.Count);
        Assert.Equal<uint[]>([0], [.. asked]);
    }

    private static SecsItem? SingleIdShape(string shape) => shape switch
    {
        "zero-length" => SecsItem.U4(),
        "two of them" => SecsItem.L(SecsItem.U4(0u), SecsItem.U4(1_000u)),
        _ => null,
    };
}
