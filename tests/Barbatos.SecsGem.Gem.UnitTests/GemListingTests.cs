// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.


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
        "S2F48" => Limits(id, SecsItem.L(Limit(SecsItem.B(1), 1_100d, 900d))),
        "S5F6" or "S5F8" => SecsItem.L(SecsItem.B(0x81), id, SecsItem.A("Chamber pressure")),
        _ => id,
    };

    private static SecsItem Limits(SecsItem id, SecsItem limits) => SecsItem.L(
        id,
        SecsItem.L(SecsItem.A("mbar"), SecsItem.F8(), SecsItem.F8(), limits));

    private static SecsItem Limit(SecsItem id, double upper, double lower)
        => SecsItem.L(id, SecsItem.F8(upper), SecsItem.F8(lower));

    private static SecsItem Good(string row) => IsText(row) ? SecsItem.A("RECIPE") : SecsItem.U4(1);

    private static bool IsText(string row) => row is "S2F12" or "S7F8" or "S7F20";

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
            () => Entry(row, IsText(row) ? SecsItem.U4(7) : SecsItem.A("seven")),
            // Blank is no PPID. It is a SPID, because nothing says a program may not have that name.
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

    [Theory(Timeout = 15_000)]
    [InlineData("upside down")]
    [InlineData("an upper bound that is not a number")]
    [InlineData("a lower bound with nothing in it")]
    [InlineData("one bound")]
    [InlineData("a limit with no name")]
    [InlineData("a limit past one byte")]
    [InlineData("a limit that is not a list")]
    [InlineData("the shape this library used to write")]
    [InlineData("three of the four facts")]
    [InlineData("a range that is not a number")]
    public async Task A_limit_that_cannot_be_read_is_not_a_limit_that_is_not_there(string shape)
    {
        _ = TestContext.Current.CancellationToken;

        SecsItem Second() => shape switch
        {
            "upside down" => Limit(SecsItem.B(2), 900d, 1_100d),
            "an upper bound that is not a number" => SecsItem.L(SecsItem.B(2), SecsItem.A("high"), SecsItem.F8(1d)),
            "a lower bound with nothing in it" => SecsItem.L(SecsItem.B(2), SecsItem.F8(1d), SecsItem.F8()),
            "one bound" => SecsItem.L(SecsItem.B(2), SecsItem.F8(1d)),
            "a limit with no name" => Limit(SecsItem.A("two"), 2d, 1d),
            "a limit past one byte" => Limit(SecsItem.U2(258), 2d, 1d),
            "a limit that is not a list" => SecsItem.B(2),
            _ => SecsItem.L(SecsItem.B(2), SecsItem.L(SecsItem.F8(2d), SecsItem.F8(1d))),
        };

        await Assert.ThrowsAsync<SecsException>(() => CountAsync("S2F48", () => SecsItem.L(shape switch
        {
            "three of the four facts" => SecsItem.L(
                SecsItem.U4(1), SecsItem.L(SecsItem.A("mbar"), SecsItem.F8(), SecsItem.F8())),
            "a range that is not a number" => SecsItem.L(
                SecsItem.U4(1), SecsItem.L(SecsItem.A("mbar"), SecsItem.A("low"), SecsItem.F8(), SecsItem.L())),
            _ => Limits(SecsItem.U4(1), SecsItem.L(Limit(SecsItem.B(1), 1_100d, 900d), Second())),
        })));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_variable_past_any_U4_is_itself_and_one_with_no_facts_cannot_be_watched()
    {
        var token = TestContext.Current.CancellationToken;

        var read = await AskAsync(
            2,
            47,
            () => SecsItem.L(
                Limits(SecsItem.U8(PastAnyU4 + 1), SecsItem.L()),
                SecsItem.L(SecsItem.U4(2), SecsItem.L())),
            host => host.ReadVariableLimitsAsync([], token));

        // Cast, 4294967297 came back as variable 1.
        Assert.Equal<(ulong, bool)[]>(
            [(PastAnyU4 + 1, true), (2, false)],
            [.. read.Select(entry => (entry.VariableId, entry.SupportsLimits))]);
    }

    // --------------------------------------------------------------- the fault list

    private static Task<GemVariableLimitReply> DefineAsync(Func<SecsItem> body)
        => AskAsync(
            2,
            45,
            body,
            host => host.DefineVariableLimitsAsync([], TestContext.Current.CancellationToken));

    [Fact(Timeout = 15_000)]
    public async Task Every_fault_the_machine_named_keeps_its_place()
    {
        _ = TestContext.Current.CancellationToken;

        static SecsItem Fault(SecsItem id, SecsItem code, params SecsItem[] limit)
            => SecsItem.L(id, code, SecsItem.L(limit));

        var reply = await DefineAsync(() => SecsItem.L(SecsItem.B(1), SecsItem.L(
            Fault(SecsItem.U4(1), SecsItem.B(1)),
            Fault(SecsItem.U8(PastAnyU4 + 1), SecsItem.B(2)),
            Fault(SecsItem.A("three"), SecsItem.B(3)),
            Fault(SecsItem.U4(4), SecsItem.A("no")),
            SecsItem.U4(5),
            Fault(SecsItem.U4(6), SecsItem.B(4), SecsItem.B(1), SecsItem.B(7)),
            Fault(SecsItem.U4(7), SecsItem.B(4), SecsItem.B(2), SecsItem.B(8)),
            Fault(SecsItem.U4(8), SecsItem.B(40), SecsItem.A("x"), SecsItem.B(4)),
            Fault(SecsItem.U4(9), SecsItem.B(4), SecsItem.B(3)),
            SecsItem.L(SecsItem.U4(10), SecsItem.B(4), SecsItem.B(3)),
            SecsItem.L())));

        const GemLimitVariableAcknowledgement Value = GemLimitVariableAcknowledgement.LimitValueError;
        const GemLimitVariableAcknowledgement Other = GemLimitVariableAcknowledgement.Other;

        Assert.Equal<GemVariableLimitError[]>(
            [
                new(1, GemLimitVariableAcknowledgement.NoSuchVariable),
                new(PastAnyU4 + 1, GemLimitVariableAcknowledgement.NoLimitsCapability),
                new(null, GemLimitVariableAcknowledgement.RepeatedVariable),
                new(4, Other),
                new(5, Other),
                new(6, Value, 1, GemVariableLimitAcknowledgement.DuplicateLimit),
                new(7, Value, 2, GemVariableLimitAcknowledgement.Other),
                new(8, Other, null, GemVariableLimitAcknowledgement.UpperBelowLower),
                new(9, Value, 3, GemVariableLimitAcknowledgement.Other),
                new(10, Value, null, GemVariableLimitAcknowledgement.Other),
                new(null, Other),
            ],
            [.. reply.Errors]);

        Assert.Equal("variable ?: Other", reply.Errors[^1].ToString());
        Assert.Equal("variable 8, limit ?: UpperBelowLower", reply.Errors[7].ToString());
    }

    [Theory(Timeout = 15_000)]
    [InlineData(0, GemLimitDefinitionAcknowledgement.Accepted)]
    [InlineData(2, GemLimitDefinitionAcknowledgement.CannotPerformNow)]
    [InlineData(3, GemLimitDefinitionAcknowledgement.Other)]
    [InlineData(63, GemLimitDefinitionAcknowledgement.Other)]
    public async Task A_reserved_VLAACK_is_not_an_acceptance(byte code, GemLimitDefinitionAcknowledgement expected)
    {
        _ = TestContext.Current.CancellationToken;

        var reply = await DefineAsync(() => SecsItem.L(SecsItem.B(code), SecsItem.L()));

        Assert.Equal((expected, code == 0), (reply.Acknowledgement, reply.IsAccepted));
        await Assert.ThrowsAsync<SecsException>(() => DefineAsync(() => SecsItem.B(code)));
    }
}
