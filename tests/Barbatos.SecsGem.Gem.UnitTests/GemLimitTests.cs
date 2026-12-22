// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Gem.UnitTests;

/// <summary>Limits monitoring: S2F45 to S2F48, and the crossing they are for.</summary>
public class GemLimitTests
{
    private const uint Pressure = 2;
    private const uint Recipe = 3;
    private const uint Bounded = 4;
    private const uint LimitEvent = 2_500;
    private const uint LimitReport = 6_500;

    private double _pressure = 1_013.25d;

    private void Model(GemEquipmentModelBuilder builder)
        => builder
            .AddStatusVariable(1, "ControlState", () => SecsItem.U1(5))
            .AddStatusVariable(Pressure, "Pressure", () => SecsItem.F8(_pressure), "mbar", LimitEvent)
            .AddStatusVariable(Recipe, "Recipe", () => SecsItem.A("RECIPE-1"), limitEventId: LimitEvent)
            .AddStatusVariable(
                Bounded, "Flow", () => SecsItem.F8(5d), "sccm", LimitEvent, limitMinimum: 0d, limitMaximum: 100d)
            .AddDataVariable(10, "LotId", () => SecsItem.A("LOT-1"))
            .AddEvent(LimitEvent, "PressureLimitCrossed")
            .AddReport(LimitReport, Pressure);

    private static GemVariableLimitDefinition Limit(
        uint variableId = Pressure,
        byte limitId = 1,
        double lower = 900d,
        double upper = 1_100d)
        => new(variableId, [new GemVariableLimit(limitId, lower, upper)]);

    private async Task<GemPair> OpenAsync(bool watch = false)
    {
        var pair = GemPair.Start(Model, limits: true);
        await pair.OpenAsync();

        if (watch)
        {
            Assert.Equal(
                GemLinkReportAcknowledgement.Accepted,
                await pair.Host.LinkEventsAsync([(LimitEvent, [LimitReport])], GemPair.Token));

            Assert.Equal(
                GemEnableEventAcknowledgement.Accepted,
                await pair.Host.EnableEventsAsync(true, [LimitEvent], GemPair.Token));
        }

        return pair;
    }

    private static async Task<byte[]> InForceAsync(GemPair pair, uint variableId = Pressure)
        => [.. (await pair.Host.ReadVariableLimitsAsync([variableId], GemPair.Token)).Single().Limits.Select(limit => limit.Id)];

    [Fact(Timeout = 15_000)]
    public void Limit_messages_are_declared_on_their_own()
    {
        Assert.Equal([((byte)2, (byte)45), ((byte)2, (byte)47)], GemEquipment.LimitMessages);
        Assert.All(GemEquipment.LimitMessages, pair => Assert.DoesNotContain(pair, GemEquipment.HandledMessages));
    }

    // ----------------------------------------------------------------- defining

    [Fact(Timeout = 15_000)]
    public async Task A_limit_is_set_and_reported_back()
    {
        await using var pair = await OpenAsync();

        var reply = await pair.Host.DefineVariableLimitsAsync([Limit(), Limit(Bounded, 200, 10, 20)], GemPair.Token);

        // Only what is wrong is listed, and nothing was.
        Assert.True(reply.IsAccepted);
        Assert.Empty(reply.Errors);
        Assert.Equal("Accepted, 0 error(s)", reply.ToString());

        // An empty request is about every variable that can have a limit, and Recipe has none.
        var all = await pair.Host.ReadVariableLimitsAsync([], GemPair.Token);

        Assert.Equal<ulong[]>([Pressure, Recipe, Bounded], [.. all.Select(entry => entry.VariableId)]);
        Assert.Equal([1, 0, 1], all.Select(entry => entry.Limits.Count));
        Assert.All(all, entry => Assert.True(entry.SupportsLimits));

        Assert.Equal("mbar", all[0].Units);
        Assert.Equal((1, 900d, 1_100d), (all[0].Limits[0].Id, all[0].Limits[0].Lower, all[0].Limits[0].Upper));

        // No documented range is null and never nought, which is a range Flow does document.
        Assert.Equal((null, null), (all[0].Minimum, all[0].Maximum));
        Assert.Equal((0d, 100d), (all[2].Minimum, all[2].Maximum));
        Assert.Equal((byte)200, all[2].Limits[0].Id);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_definition_changes_the_limits_it_names_and_leaves_the_others()
    {
        await using var pair = await OpenAsync();
        var host = pair.Host;
        var token = GemPair.Token;

        Assert.True((await host.DefineVariableLimitsAsync(
            [new(Pressure, [new(3, 1, 2), new(1, 5, 6)]), Limit(Recipe, 9)], token)).IsAccepted);

        Assert.True((await host.DefineVariableLimitsAsync([Limit(limitId: 2)], token)).IsAccepted);
        Assert.Equal<byte[]>([1, 2, 3], await InForceAsync(pair));

        // One moved and one removed by the same entry, and removing one that is not there is no fault.
        Assert.True((await host.DefineVariableLimitsAsync(
            [new(Pressure, [new(1, 7, 8)], [3, 77])], token)).IsAccepted);

        var after = (await host.ReadVariableLimitsAsync([Pressure], token)).Single().Limits;
        Assert.Equal<(byte, double)[]>([(1, 7d), (2, 900d)], [.. after.Select(limit => (limit.Id, limit.Lower))]);

        // Naming no limit removes the variable's, and naming no variable removes everybody's.
        Assert.True((await host.DefineVariableLimitsAsync([new(Pressure, [])], token)).IsAccepted);
        Assert.Empty(await InForceAsync(pair));
        Assert.Equal<byte[]>([9], await InForceAsync(pair, Recipe));

        Assert.True((await host.DeleteAllVariableLimitsAsync(token)).IsAccepted);
        Assert.Empty(pair.Equipment.Model.DefinedLimits);
    }

    [Fact(Timeout = 15_000)]
    public async Task One_fault_refuses_the_whole_definition_and_every_fault_is_named()
    {
        await using var pair = await OpenAsync();

        Assert.True((await pair.Host.DefineVariableLimitsAsync([Limit(limitId: 7)], GemPair.Token)).IsAccepted);

        var reply = await pair.Host.DefineVariableLimitsAsync(
            [
                Limit(),
                Limit(999),
                Limit(1),
                Limit(10),
                Limit(),
                new(Bounded, [new(1, 5, 101), new(2, -1, 5), new(3, 5, 6), new(3, 5, 6), new(4, 0, 100)]),
            ],
            GemPair.Token);

        Assert.Equal(GemLimitDefinitionAcknowledgement.DefinitionError, reply.Acknowledgement);
        Assert.False(reply.IsAccepted);

        Assert.Equal<GemVariableLimitError[]>(
            [
                new(999, GemLimitVariableAcknowledgement.NoSuchVariable),

                // A status variable with no event to report a crossing by, and a data value.
                new(1, GemLimitVariableAcknowledgement.NoLimitsCapability),
                new(10, GemLimitVariableAcknowledgement.NoLimitsCapability),
                new(Pressure, GemLimitVariableAcknowledgement.RepeatedVariable),
                new(Bounded, GemLimitVariableAcknowledgement.LimitValueError, 1, GemVariableLimitAcknowledgement.UpperAboveMaximum),
                new(Bounded, GemLimitVariableAcknowledgement.LimitValueError, 2, GemVariableLimitAcknowledgement.LowerBelowMinimum),
                new(Bounded, GemLimitVariableAcknowledgement.LimitValueError, 3, GemVariableLimitAcknowledgement.DuplicateLimit),
            ],
            [.. reply.Errors]);

        Assert.Equal("variable 999: NoSuchVariable", reply.Errors[0].ToString());
        Assert.Equal("variable 4, limit 1: UpperAboveMaximum", reply.Errors[4].ToString());

        // The first one was right, and is not in force: partial changes are what a host cannot undo.
        Assert.Equal<byte[]>([7], await InForceAsync(pair));
        Assert.Empty(await InForceAsync(pair, Bounded));
    }

    private static SecsItem Entry(SecsItem limitId, params SecsItem[] bounds) => SecsItem.L(limitId, SecsItem.L(bounds));

    [Fact(Timeout = 15_000)]
    public async Task A_limit_no_host_of_this_library_could_send_is_named_in_its_place()
    {
        await using var pair = await OpenAsync();

        // Hand-built, because GemVariableLimit will not hold most of these.
        using var request = new SecsMessage(2, 45, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.U4(1), SecsItem.L(
                SecsItem.L(SecsItem.U4(Pressure), SecsItem.L(
                    Entry(SecsItem.B(1), SecsItem.F8(100), SecsItem.F8(900)),
                    Entry(SecsItem.B(2), SecsItem.A("high"), SecsItem.F8(1)),
                    Entry(SecsItem.B(3), SecsItem.F8(1), SecsItem.B(1)),
                    Entry(SecsItem.B(4), SecsItem.F8()),
                    Entry(SecsItem.B(5), SecsItem.F8(5), SecsItem.F8()),
                    Entry(SecsItem.U4(256), SecsItem.F8(5), SecsItem.F8(4)),
                    SecsItem.B(6),
                    Entry(SecsItem.B(7), SecsItem.A(" 9.5 "), SecsItem.U1(9)))),
                SecsItem.L(SecsItem.A("two"), SecsItem.L()),
                SecsItem.L(SecsItem.U8(4_294_967_298), SecsItem.L()),
                SecsItem.L(SecsItem.U4(Recipe)))),
        };

        using var reply = await pair.HostLink.SendAsync(request, GemPair.Token);

        Assert.Null(Barbatos.SecsGem.Catalog.SecsCatalog.TryGetMessage(2, 46, out var row) ? row!.FindMismatch(reply) : "no row");
        Assert.Equal(SecsItem.B(1), reply.Item![0]);

        var entries = reply.Item[1].Items.ToArray();

        // Text that is a number is one, so limit 7 is not in the list.
        Assert.Equal<byte[]>([4, 4, 4, 4, 4, 4, 4, 1, 1, 4], [.. entries.Select(entry => entry[1].FirstValueOrDefault<byte>())]);
        Assert.Equal<(int, byte)[]>(
            [(1, 4), (1, 6), (1, 5), (1, 5), (1, 5), (0, 1), (0, 5)],
            [.. entries.Take(7).Select(entry => (entry[2][0].Count, entry[2][1].FirstValueOrDefault<byte>()))]);

        // The last three have no limit to name, and the VID is there when there was one.
        Assert.All(entries.Skip(7), entry => Assert.Equal(0, entry[2].Count));
        Assert.Equal([0, 1, 1], entries.Skip(7).Select(entry => entry[0].Count));
        Assert.Equal(4_294_967_298UL, entries[8][0].FirstValueOrDefault<ulong>());

        Assert.Empty(pair.Equipment.Model.DefinedLimits);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("nothing")]
    [InlineData("a number")]
    [InlineData("no list of variables")]
    public async Task A_body_that_is_not_a_definition_is_refused_and_is_not_an_empty_one(string shape)
    {
        await using var pair = await OpenAsync();
        Assert.True((await pair.Host.DefineVariableLimitsAsync([Limit()], GemPair.Token)).IsAccepted);

        using var request = new SecsMessage(2, 45, replyExpected: true)
        {
            Item = shape switch
            {
                "nothing" => null,
                "a number" => SecsItem.U4(1),
                _ => SecsItem.L(SecsItem.U4(1), SecsItem.U4(2)),
            },
        };

        using var reply = await pair.HostLink.SendAsync(request, GemPair.Token);

        // The empty definition removes every limit there is.
        Assert.Equal(SecsItem.B(1), reply.Item![0]);
        Assert.Equal<byte[]>([1], await InForceAsync(pair));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_variable_that_cannot_be_watched_says_so_in_its_place()
    {
        await using var pair = await OpenAsync();

        var read = await pair.Host.ReadVariableLimitsAsync([1, Pressure, 999, 4_294_967_298, 10], GemPair.Token);

        // One entry each and in order; the last bits of the fourth name the second.
        Assert.Equal<(ulong, bool)[]>(
            [(1, false), (Pressure, true), (999, false), (4_294_967_298, false), (10, false)],
            [.. read.Select(entry => (entry.VariableId, entry.SupportsLimits))]);

        Assert.Equal("variable 1: no limits capability", read[0].ToString());
        Assert.Equal("variable 2 (mbar): 0 limit(s)", read[1].ToString());
    }

    // ----------------------------------------------------------------- the crossing

    [Fact(Timeout = 15_000)]
    public async Task A_crossing_is_reported_once_and_a_wobble_on_the_threshold_is_not()
    {
        await using var pair = await OpenAsync(watch: true);

        List<ulong> events = [];
        pair.Host.EventReportReceived += (_, e) =>
        {
            lock (events)
            {
                events.Add(e.EventId);
            }
        };

        List<(double, GemLimitTransition, byte)> crossed = [];
        pair.Equipment.LimitsCrossed += (_, e) => crossed.Add((e.Value, e.Transition, Assert.Single(e.LimitIds)));

        Assert.True((await pair.Host.DefineVariableLimitsAsync([Limit()], GemPair.Token)).IsAccepted);

        foreach (var (value, reported) in new[]
        {
            // The first look finds the side and has nothing to have crossed from.
            (800d, false),

            // Into the deadband and about in it: still below.
            (1_000d, false), (1_099d, false), (901d, false),

            // Up through the top of it, on the number itself.
            (1_100d, true),

            // Back into it, which used to be a crossing, and out of the top again, which did too.
            (1_099d, false), (1_101d, false), (901d, false), (5_000d, false),

            // And down through the bottom.
            (900d, true), (1_000d, false),
        })
        {
            _pressure = value;
            Assert.Equal((value, reported), (value, await pair.Equipment.CheckLimitsAsync(Pressure, GemPair.Token)));
        }

        await GemPair.WaitUntilAsync(() => events.Count == 2, "both crossings to reach the host");

        Assert.Equal([LimitEvent, LimitEvent], events);
        Assert.Equal(
            [(1_100d, GemLimitTransition.LowerToUpper, 1), (900d, GemLimitTransition.UpperToLower, 1)],
            crossed);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_value_that_goes_through_several_limits_is_one_event_that_names_them()
    {
        await using var pair = await OpenAsync(watch: true);

        Assert.True((await pair.Host.DefineVariableLimitsAsync(
            [new(Pressure, [new(1, 10, 11), new(2, 20, 21), new(3, 30, 31), new(4, 5, 5)])],
            GemPair.Token)).IsAccepted);

        List<string> crossed = [];
        pair.Equipment.LimitsCrossed += (_, e) =>
            crossed.Add($"{e.Variable.Name} {e.Transition} {string.Join(',', e.LimitIds)}");

        foreach (var value in new[] { 0d, 25d, 40d, 5d, 4d })
        {
            _pressure = value;
            await pair.Equipment.CheckLimitsAsync(Pressure, GemPair.Token);
            await pair.Equipment.CheckLimitsAsync(Pressure, GemPair.Token);
        }

        // Limit 4 has no deadband, and its one number is above it - every time it is looked at.
        Assert.Equal(
            [
                "Pressure LowerToUpper 1,2,4", "Pressure LowerToUpper 3",
                "Pressure UpperToLower 1,2,3", "Pressure UpperToLower 4",
            ],
            crossed);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_side_nobody_has_seen_is_not_a_side()
    {
        await using var pair = await OpenAsync(watch: true);
        Assert.True((await pair.Host.DefineVariableLimitsAsync([Limit()], GemPair.Token)).IsAccepted);

        // Watched from inside the deadband, so there is no telling which way it came in.
        foreach (var value in new[] { 1_000d, 1_200d })
        {
            _pressure = value;
            Assert.False(await pair.Equipment.CheckLimitsAsync(Pressure, GemPair.Token));
        }

        _pressure = 800d;
        Assert.True(await pair.Equipment.CheckLimitsAsync(Pressure, GemPair.Token));
    }

    [Fact(Timeout = 15_000)]
    public async Task Moving_a_limit_is_not_a_crossing_and_does_not_forget_the_others()
    {
        await using var pair = await OpenAsync(watch: true);
        var token = GemPair.Token;

        Assert.True((await pair.Host.DefineVariableLimitsAsync(
            [new(Pressure, [new(1, 900, 1_100), new(2, 1, 2)])], token)).IsAccepted);

        _pressure = 1_200d;
        Assert.False(await pair.Equipment.CheckLimitsAsync(Pressure, token));

        // The host lifts the limit over the value. That is the host's own edit.
        Assert.True((await pair.Host.DefineVariableLimitsAsync([Limit(lower: 1_300, upper: 1_400)], token)).IsAccepted);
        Assert.False(await pair.Equipment.CheckLimitsAsync(Pressure, token));

        // Limit 2 still knows it was above, which it learnt before the edit.
        byte[] named = [];
        pair.Equipment.LimitsCrossed += (_, e) => named = [.. e.LimitIds];

        _pressure = 0d;
        Assert.True(await pair.Equipment.CheckLimitsAsync(Pressure, token));
        Assert.Equal<byte[]>([2], named);

        // And the moved limit works from where the first look at it left it.
        _pressure = 1_400d;
        Assert.True(await pair.Equipment.CheckLimitsAsync(Pressure, token));
        Assert.Equal<byte[]>([1, 2], named);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_variable_with_no_limit_or_no_number_reports_nothing()
    {
        await using var pair = await OpenAsync(watch: true);
        var token = GemPair.Token;

        Assert.False(await pair.Equipment.CheckLimitsAsync(Pressure, token));
        Assert.False(await pair.Equipment.CheckLimitsAsync(999, token));

        // Text that is no number is on neither side of one, twice over.
        Assert.True((await pair.Host.DefineVariableLimitsAsync([Limit(Recipe, 4)], token)).IsAccepted);
        Assert.False(await pair.Equipment.CheckLimitsAsync(Recipe, token));
        Assert.False(await pair.Equipment.CheckLimitsAsync(Recipe, token));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_crossing_with_no_host_listening_is_not_reported_but_is_remembered()
    {
        await using var link = GemLink.Start(Model, limits: true);

        await link.SelectAsync();
        using var denied = await link.EstablishAsync(GemCommunicationAcknowledgement.Denied);
        await GemLink.WaitUntilAsync(() => !link.Equipment.IsCommunicating, "the equipment to be not communicating");

        Assert.True(link.Equipment.Model.DefineVariableLimits([Limit()]).IsAccepted);

        var crossings = 0;
        link.Equipment.LimitsCrossed += (_, _) => crossings++;

        foreach (var value in new[] { 800d, 1_200d, 1_200d, 800d })
        {
            _pressure = value;
            Assert.False(await link.Equipment.CheckLimitsAsync(Pressure, GemLink.Token));
        }

        // The machine heard of both, whoever else did.
        Assert.Equal(2, crossings);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("a switch")]
    [InlineData("a number in text")]
    [InlineData("a signed byte")]
    public async Task A_value_counts_in_any_format_that_holds_one_number(string format)
    {
        var high = false;

        await using var link = GemLink.Start(
            builder => builder
                .AddStatusVariable(
                    5,
                    "Door",
                    () => format switch
                    {
                        "a switch" => SecsItem.Boolean(high),
                        "a number in text" => SecsItem.A(high ? "1.0" : "0"),
                        _ => SecsItem.I1((sbyte)(high ? 1 : -1)),
                    },
                    limitEventId: LimitEvent)
                .AddEvent(LimitEvent, "DoorMoved"),
            limits: true);

        // No conversation, because nothing here is about the host.
        Assert.True(link.Equipment.Model.DefineVariableLimits([Limit(5, 1, 0, 1)]).IsAccepted);

        var crossings = 0;
        link.Equipment.LimitsCrossed += (_, _) => crossings++;

        await link.Equipment.CheckLimitsAsync(5, GemLink.Token);
        high = true;
        await link.Equipment.CheckLimitsAsync(5, GemLink.Token);

        Assert.Equal(1, crossings);
    }

    // ----------------------------------------------------------------- the types on their own

    [Fact(Timeout = 15_000)]
    public void A_limit_refuses_what_cannot_be_one_and_knows_its_sides()
    {
        var limit = new GemVariableLimit(1, 900d, 1_100d);

        Assert.True(limit.SideOf(1_100d, null));
        Assert.False(limit.SideOf(900d, true));
        Assert.Null(limit.SideOf(1_000d, null));
        Assert.True(limit.SideOf(1_000d, true));
        Assert.False(limit.SideOf(1_000d, false));
        Assert.Equal("limit 1 [900, 1100]", limit.ToString());

        Assert.True(new GemVariableLimit(1, 5d, 5d).SideOf(5d, false));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GemVariableLimit(1, 1_100d, 900d));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GemVariableLimit(1, double.NaN, 900d));
        Assert.Throws<ArgumentNullException>(() => new GemVariableLimitDefinition(1, null!));

        Assert.Equal("variable 1: no limits", new GemVariableLimitDefinition(1, []).ToString());
        Assert.Equal("variable 1: 1 defined, 2 removed", new GemVariableLimitDefinition(1, [limit], [4, 5]).ToString());
    }
}
