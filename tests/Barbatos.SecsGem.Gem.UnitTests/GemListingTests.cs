// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Catalog;

namespace Barbatos.SecsGem.Gem.UnitTests;

/// <summary>
/// A listing of n is n, or no answer. What a host does with one is compare it with its own, so an
/// entry this end could not read, left out, was a machine without the thing - and the machine never
/// said that. The fault lists are the other case: the verdict stands without a name, so the entry
/// keeps its place.
/// </summary>
public sealed class GemListingTests
{
    private const ulong PastAnyU4 = (ulong)uint.MaxValue + 1;

    /// <summary>Drives one host method against a machine that answers with a hand-built body.</summary>
    private static async Task<T> AskAsync<T>(byte stream, byte function, Func<SecsItem?> body, Func<GemHost, ValueTask<T>> ask)
    {
        // Every optional capability, because a machine answers only the rows it has declared.
        await using var pair = GemPair.Start(
            programs: new GemInMemoryProcessProgramStore(),
            servicePrograms: new GemInMemoryServiceProgramStore(),
            spool: new GemInMemorySpool(),
            limits: true,
            answerEquipment: transaction => transaction.S == stream && transaction.F == function
                ? new SecsMessage(stream, (byte)(function + 1), replyExpected: false) { Item = body() }
                : null);

        await pair.OpenAsync();

        return await GemPair.SentAsync(ask(pair.Host));
    }

    /// <summary>Every listing, as how many entries it came back with.</summary>
    private static Task<int> CountAsync(string row, Func<SecsItem?> body, bool asked = true)
    {
        var token = TestContext.Current.CancellationToken;
        ulong[] ids = asked ? [1, 2] : [];

        return row switch
        {
            "S1F12" => AskAsync(1, 11, body, async host => (await host.ReadStatusNamelistAsync(ids, token)).Count),
            "S1F22" => AskAsync(1, 21, body, async host => (await host.ReadDataVariableNamelistAsync(ids, token)).Count),
            "S1F24" => AskAsync(1, 23, body, async host => (await host.ReadCollectionEventNamelistAsync(ids, token)).Count),
            "S2F12" => AskAsync(2, 11, body, async host => (await host.ListServiceProgramsAsync(token)).Count),
            "S2F30" => AskAsync(2, 29, body, async host => (await host.ReadConstantNamelistAsync(ids, token)).Count),
            "S2F48" => AskAsync(2, 47, body, async host => (await host.ReadVariableLimitsAsync(ids, token)).Count),
            "S5F6" => AskAsync(5, 5, body, async host => (await host.ListAlarmsAsync(ids, token)).Count),
            "S5F8" => AskAsync(5, 7, body, async host => (await host.ListEnabledAlarmsAsync(token)).Count),
            "S6F28" => AskAsync(6, 27, body, async host => (await host.RequestNotificationReportsAsync(1_000, token)).Count),
            "S7F8" => AskAsync(7, 7, body, async host => (await host.ReadProcessProgramDirectoryAsync(token)).Count),
            "S7F20" => AskAsync(7, 19, body, async host => (await host.ListProcessProgramsAsync(token)).Count),
            _ => throw new ArgumentOutOfRangeException(nameof(row), row, "No such listing."),
        };
    }

    private static SecsItem Entry(string row, SecsItem id) => row switch
    {
        "S1F12" or "S1F22" => SecsItem.L(id, SecsItem.A("Pressure"), SecsItem.A("mbar")),
        "S1F24" => SecsItem.L(id, SecsItem.A("ProcessEnd"), SecsItem.L(SecsItem.U4(7))),
        "S2F30" => SecsItem.L(id, SecsItem.A("Limit"), SecsItem.U4(0), SecsItem.U4(9), SecsItem.U4(5), SecsItem.A("mm")),
        "S2F48" => Limits(id, SecsItem.L(Band(SecsItem.U4(1), 1_100d, 900d))),
        "S5F6" or "S5F8" => SecsItem.L(SecsItem.B(0x81), id, SecsItem.A("Chamber pressure")),
        _ => id,
    };

    private static SecsItem Limits(SecsItem id, SecsItem bands) => SecsItem.L(
        id,
        SecsItem.L(SecsItem.L(SecsItem.A("mbar"), SecsItem.L(), SecsItem.L()), bands));

    private static SecsItem Band(SecsItem id, double upper, double lower)
        => SecsItem.L(id, SecsItem.L(SecsItem.F8(upper), SecsItem.F8(lower)));

    private static SecsItem Good(string row) => row is "S7F8" or "S7F20" ? SecsItem.A("RECIPE") : SecsItem.U4(1);

    /// <summary>Wraps a listing in what the row carries around it, which only S6F28 does.</summary>
    private static SecsItem Body(string row, params SecsItem[] entries)
        => row == "S6F28" ? SecsItem.L(SecsItem.U4(1_000), SecsItem.L(entries)) : SecsItem.L(entries);

    public static TheoryData<string> Rows =>
        ["S1F12", "S1F22", "S1F24", "S2F12", "S2F30", "S2F48", "S5F6", "S5F8", "S6F28", "S7F8", "S7F20"];

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(Rows))]
    public async Task An_entry_with_no_identifier_is_no_answer(string row)
    {
        _ = TestContext.Current.CancellationToken;

        // An entry whose identifier is not one, blank or a list, and an entry that is not an entry.
        foreach (var bad in new Func<SecsItem>[]
        {
            () => Entry(row, row is "S7F8" or "S7F20" ? SecsItem.U4(7) : SecsItem.A("seven")),
            () => Entry(row, row is "S7F8" or "S7F20" ? SecsItem.A("   ") : SecsItem.I4(-1)),
            () => Entry(row, SecsItem.L(SecsItem.U4(1))),
            () => SecsItem.F8(1.5d),
        })
        {
            var thrown = await Assert.ThrowsAsync<SecsException>(
                () => CountAsync(row, () => Body(row, Entry(row, Good(row)), bad(), Entry(row, Good(row)))));

            Assert.Contains(row, thrown.Message, StringComparison.Ordinal);
        }

        Assert.Equal(2, await CountAsync(row, () => Body(row, Entry(row, Good(row)), Entry(row, Good(row)))));
    }

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(Rows))]
    public async Task A_reply_with_nothing_in_it_is_a_machine_with_none(string row)
    {
        _ = TestContext.Current.CancellationToken;

        Assert.Equal(0, await CountAsync(row, () => null));
        Assert.Equal(0, await CountAsync(row, () => SecsItem.L()));
        Assert.Equal(0, await CountAsync(row, () => SecsItem.A(string.Empty)));
    }

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(Rows))]
    public async Task A_body_that_is_not_a_listing_is_not_a_machine_with_none(string row)
    {
        _ = TestContext.Current.CancellationToken;

        // One floating point value is neither a list nor an identifier in any of these rows.
        await Assert.ThrowsAsync<SecsException>(() => CountAsync(row, () => SecsItem.F8(1.5d)));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("S1F12")]
    [InlineData("S1F22")]
    [InlineData("S1F24")]
    [InlineData("S2F30")]
    [InlineData("S2F48")]
    [InlineData("S5F6")]
    public async Task A_zero_length_entry_is_no_such_thing_when_the_host_asked_by_name(string row)
    {
        _ = TestContext.Current.CancellationToken;

        SecsItem Reply() => Body(row, SecsItem.L(), Entry(row, Good(row)));

        // The machine's own way of saying it has no such thing, and leaving it out says the same.
        Assert.Equal(1, await CountAsync(row, Reply));

        // A machine listing what it has names each of them.
        await Assert.ThrowsAsync<SecsException>(() => CountAsync(row, Reply, asked: false));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("S2F12")]
    [InlineData("S5F8")]
    [InlineData("S6F28")]
    [InlineData("S7F8")]
    [InlineData("S7F20")]
    public async Task A_zero_length_entry_names_nothing_where_the_host_named_nothing(string row)
    {
        _ = TestContext.Current.CancellationToken;

        await Assert.ThrowsAsync<SecsException>(
            () => CountAsync(row, () => Body(row, SecsItem.L(), Entry(row, Good(row)))));
    }

    [Fact(Timeout = 15_000)]
    public async Task This_librarys_own_answer_for_an_unknown_alarm_is_read_as_one_it_does_not_have()
    {
        await using var pair = GemPair.Start(model => model.AddAlarm(new GemAlarm { Id = 9_000, Text = "Chamber pressure" }));
        await pair.OpenAsync();

        var listed = await GemPair.SentAsync(
            pair.Host.ListAlarmsAsync([1, 9_000], TestContext.Current.CancellationToken));

        Assert.Equal(9_000UL, Assert.Single(listed).Id);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("S5F6")]
    [InlineData("S5F8")]
    public async Task An_alarm_whose_state_cannot_be_read_has_not_cleared(string row)
    {
        _ = TestContext.Current.CancellationToken;

        // The top bit of ALCD is whether the alarm is set, so an unreadable one read as nought was
        // an alarm the machine said was over.
        await Assert.ThrowsAsync<SecsException>(() => CountAsync(
            row,
            () => SecsItem.L(SecsItem.L(SecsItem.A("SET"), SecsItem.U4(9_000), SecsItem.A("Pressure")))));
    }

    [Fact(Timeout = 15_000)]
    public async Task An_events_variables_are_read_whole_or_not_at_all()
    {
        var token = TestContext.Current.CancellationToken;

        async Task<IReadOnlyList<ulong>> VariablesAsync(Func<SecsItem?> variables)
            => Assert.Single(await AskAsync(
                1,
                23,
                () => SecsItem.L(variables() is { } list
                    ? SecsItem.L(SecsItem.U4(1), SecsItem.A("ProcessEnd"), list)
                    : SecsItem.L(SecsItem.U4(1), SecsItem.A("ProcessEnd"))),
                host => host.ReadCollectionEventNamelistAsync([], token))).VariableIds;

        await Assert.ThrowsAsync<SecsException>(() => VariablesAsync(() => SecsItem.L(SecsItem.U4(7), SecsItem.A("x"))));
        await Assert.ThrowsAsync<SecsException>(() => VariablesAsync(() => SecsItem.A("x")));

        Assert.Equal<ulong>([7, 8], await VariablesAsync(() => SecsItem.L(SecsItem.U4(7), SecsItem.U1(8))));
        Assert.Equal<ulong>([7], await VariablesAsync(() => SecsItem.U4(7)));
        Assert.Empty(await VariablesAsync(() => SecsItem.L()));
        Assert.Empty(await VariablesAsync(() => null));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("S2F12")]
    [InlineData("S6F28")]
    [InlineData("S7F8")]
    [InlineData("S7F20")]
    public async Task One_identifier_sent_without_its_list_is_a_list_of_one(string row)
    {
        _ = TestContext.Current.CancellationToken;

        Assert.Equal(1, await CountAsync(
            row,
            () => row == "S6F28" ? SecsItem.L(SecsItem.U4(1_000), Good(row)) : Good(row)));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("three items")]
    [InlineData("the reports without their event")]
    public async Task A_notification_reply_that_is_not_an_event_and_its_reports_is_not_an_event_with_none(string shape)
    {
        _ = TestContext.Current.CancellationToken;

        await Assert.ThrowsAsync<SecsException>(() => CountAsync("S6F28", () => shape == "three items"
            ? SecsItem.L(SecsItem.U4(1_000), SecsItem.L(SecsItem.U4(5)), SecsItem.L())
            : SecsItem.L(SecsItem.L(SecsItem.U4(5)))));
    }

    // ------------------------------------------------------------------ the limits

    [Fact(Timeout = 15_000)]
    public async Task A_variable_past_any_U4_is_not_the_one_its_low_bits_name()
    {
        _ = TestContext.Current.CancellationToken;

        // Cast, 4294967297 came back as variable 1, and a limit the same way.
        await Assert.ThrowsAsync<SecsException>(() => CountAsync(
            "S2F48",
            () => SecsItem.L(Limits(SecsItem.U8(PastAnyU4 + 1), SecsItem.L()))));

        await Assert.ThrowsAsync<SecsException>(() => CountAsync(
            "S2F48",
            () => SecsItem.L(Limits(SecsItem.U4(1), SecsItem.L(Band(SecsItem.U8(PastAnyU4 + 1), 2d, 1d))))));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("a band upside down")]
    [InlineData("an upper bound that is not a number")]
    [InlineData("a lower bound that is not a number")]
    [InlineData("one bound")]
    [InlineData("a limit with no name")]
    [InlineData("a limit that is not a pair")]
    public async Task A_band_that_cannot_be_read_is_not_a_band_that_is_not_there(string shape)
    {
        _ = TestContext.Current.CancellationToken;

        await Assert.ThrowsAsync<SecsException>(() => CountAsync("S2F48", () => SecsItem.L(Limits(
            SecsItem.U4(1),
            SecsItem.L(
                Band(SecsItem.U4(1), 1_100d, 900d),
                shape switch
                {
                    "a band upside down" => Band(SecsItem.U4(2), 900d, 1_100d),
                    "an upper bound that is not a number" =>
                        SecsItem.L(SecsItem.U4(2), SecsItem.L(SecsItem.A("high"), SecsItem.F8(1d))),
                    "a lower bound that is not a number" =>
                        SecsItem.L(SecsItem.U4(2), SecsItem.L(SecsItem.F8(1d), SecsItem.A("low"))),
                    "one bound" => SecsItem.L(SecsItem.U4(2), SecsItem.L(SecsItem.F8(1d))),
                    "a limit with no name" => Band(SecsItem.A("two"), 2d, 1d),
                    _ => SecsItem.U4(2),
                })))));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_limit_with_nothing_in_it_is_one_that_is_not_in_force()
    {
        var token = TestContext.Current.CancellationToken;

        var attributes = Assert.Single(await AskAsync(
            2,
            47,
            () => SecsItem.L(Limits(
                SecsItem.U4(1),
                SecsItem.L(SecsItem.L(SecsItem.U4(1), SecsItem.L()), Band(SecsItem.U4(2), 1_100d, 900d)))),
            host => host.ReadVariableLimitsAsync([], token)));

        Assert.Equal(2u, Assert.Single(attributes.Limits).Id);
    }

    // --------------------------------------------------------------- the fault lists

    private static Task<GemVariableLimitReply> DefineAsync(Func<SecsItem> variables)
        => AskAsync(
            2,
            45,
            () => SecsItem.L(SecsItem.B(1), variables()),
            host => host.DefineVariableLimitsAsync([], TestContext.Current.CancellationToken));

    [Fact(Timeout = 15_000)]
    public async Task Every_variable_the_machine_answered_for_keeps_its_place()
    {
        _ = TestContext.Current.CancellationToken;

        static SecsItem Answer(SecsItem id, SecsItem code) => SecsItem.L(id, SecsItem.L(code, SecsItem.L()));

        var reply = await DefineAsync(() => SecsItem.L(
            Answer(SecsItem.U4(1), SecsItem.B(0)),
            Answer(SecsItem.U8(PastAnyU4 + 1), SecsItem.B(1)),
            Answer(SecsItem.A("three"), SecsItem.B(0)),
            Answer(SecsItem.U4(4), SecsItem.A("no")),
            SecsItem.U4(5),
            SecsItem.L(SecsItem.U4(6)),
            SecsItem.L(SecsItem.U4(7), SecsItem.B(0)),
            SecsItem.L()));

        Assert.False(reply.Accepted);
        Assert.Equal<uint?[]>([1, null, null, 4, 5, 6, 7, null], [.. reply.Variables.Select(variable => variable.VariableId)]);

        // An LVACK nobody could read is not an acceptance.
        Assert.Equal<bool[]>(
            [true, false, true, false, false, false, true, false],
            [.. reply.Variables.Select(variable => variable.Accepted)]);

        Assert.Equal("variable 1: accepted", reply.Variables[0].ToString());
        Assert.Equal("variable ?: rejected", reply.Variables[1].ToString());
    }

    [Fact(Timeout = 15_000)]
    public async Task Every_limit_the_machine_answered_for_keeps_its_place_and_a_code_the_table_does_not_name_is_Other()
    {
        _ = TestContext.Current.CancellationToken;

        var reply = await DefineAsync(() => SecsItem.L(SecsItem.L(SecsItem.U4(1), SecsItem.L(SecsItem.B(1), SecsItem.L(
            SecsItem.L(SecsItem.U4(1), SecsItem.B(4)),
            SecsItem.L(SecsItem.U4(2), SecsItem.B(6)),
            SecsItem.L(SecsItem.U4(3), SecsItem.B(77)),
            SecsItem.L(SecsItem.U4(4), SecsItem.A("no")),
            SecsItem.L(SecsItem.A("five"), SecsItem.B(3)),
            SecsItem.U4(6),
            SecsItem.L(SecsItem.U8(PastAnyU4 + 1), SecsItem.B(0)))))));

        Assert.Equal<(uint?, GemVariableLimitAcknowledgement)[]>(
            [
                (1, GemVariableLimitAcknowledgement.ValueError),
                (2, GemVariableLimitAcknowledgement.Other),
                (3, GemVariableLimitAcknowledgement.Other),
                (4, GemVariableLimitAcknowledgement.Other),
                (null, GemVariableLimitAcknowledgement.NoSuchVariable),
                (6, GemVariableLimitAcknowledgement.Other),
                (null, GemVariableLimitAcknowledgement.Accepted),
            ],
            [.. Assert.Single(reply.Variables).Limits]);
    }

    [Fact(Timeout = 15_000)]
    public void Every_code_LIMITACK_names_is_a_member_and_Other_is_the_first_it_does_not()
    {
        Assert.True(SecsCatalog.TryGetDataItem("LIMITACK", out var item));

        var named = item!.Codes.Select(code => code.Value).ToArray();

        Assert.Equal((int)GemVariableLimitAcknowledgement.Other, named.Length);
        Assert.Equal(named.Length + 1, Enum.GetValues<GemVariableLimitAcknowledgement>().Length);
    }

    [Fact(Timeout = 15_000)]
    public async Task Every_stream_the_machine_answered_for_keeps_its_place()
    {
        var token = TestContext.Current.CancellationToken;

        var reply = await AskAsync(
            2,
            43,
            () => SecsItem.L(SecsItem.B(1), SecsItem.L(
                SecsItem.L(SecsItem.U1(6), SecsItem.B(1), SecsItem.L(SecsItem.A("x"))),
                SecsItem.L(SecsItem.U2(300), SecsItem.B(0), SecsItem.L()),
                SecsItem.U1(5),
                SecsItem.L(SecsItem.U1(7), SecsItem.B(0)),
                SecsItem.L(SecsItem.U1(8), SecsItem.A("no"), SecsItem.U1(3)),
                SecsItem.L())),
            host => host.ResetSpoolingAsync([new GemSpoolStreamReset(6, [11])], token));

        Assert.Equal<byte?[]>([6, null, 5, 7, 8, null], [.. reply.Streams.Select(stream => stream.Stream)]);
        Assert.Equal<bool[]>([false, true, false, true, false, false], [.. reply.Streams.Select(stream => stream.Accepted)]);

        // An empty list names the whole stream, so a function dropped out of a list of one made the
        // entry about every function of stream 6.
        Assert.Equal<byte?[]>([null], [.. reply.Streams[0].Functions]);
        Assert.Equal<byte?[]>([3], [.. reply.Streams[4].Functions]);
        Assert.Empty(reply.Streams[1].Functions);
    }
}
