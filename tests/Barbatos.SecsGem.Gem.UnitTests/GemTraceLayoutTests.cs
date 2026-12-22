// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Gem.UnitTests;

/// <summary>
/// The fourth item of S6F1 is one list of SV, however many samples the group holds.
/// </summary>
/// <remarks>
/// Both ends of this library agreed on a list for each sample, so every test that drove one with the
/// other passed while neither could trace with anybody else's machine. These read the message itself.
/// </remarks>
public class GemTraceLayoutTests
{
    private int _reads;

    private void Model(GemEquipmentModelBuilder builder)
        => builder
            .AddStatusVariable(1, "Reads", () => SecsItem.U4((uint)Interlocked.Increment(ref _reads)))
            .AddStatusVariable(2, "Pressure", () => SecsItem.A("P"))
            .AddStatusVariable(3, "Gas", () => SecsItem.L(SecsItem.A("N2"), SecsItem.A("O2")));

    private static GemTraceRequest Trace(params uint[] variables)
        => new(1, TimeSpan.FromSeconds(1), totalSamples: 4, groupSize: 2, variables);

    private static SecsMessage Group(uint trace, params SecsItem[] values)
        => new(6, 1, replyExpected: true)
        {
            Item = SecsItem.L(
                SecsItem.U4(trace),
                SecsItem.U4(2u),
                SecsItem.A("2026121700000000"),
                SecsItem.L(values)),
        };

    private static SecsItem[] Texts(int count)
        => [.. Enumerable.Range(1, count).Select(i => SecsItem.A($"v{i}"))];

    /// <summary>Renders each group inside the handler: samples apart by a bar, or the values alone.</summary>
    private static List<string> Collect(GemHost host)
    {
        List<string> groups = [];

        host.TraceDataReceived += (_, e) =>
        {
            var text = e.Samples is { } samples
                ? string.Join('|', samples.Select(Render))
                : "undivided " + Render(e.Values);

            lock (groups)
            {
                groups.Add(text);
            }
        };

        return groups;
    }

    private static string Render(IEnumerable<SecsItem> values)
        => string.Join(',', values.Select(value => value.IsList
            ? $"L{value.Count}"
            : value.Format.IsText() ? value.GetString() : value.FirstValueOrDefault<uint>().ToString()));

    // ----------------------------------------------------------------- the equipment

    [Fact(Timeout = 15_000)]
    public async Task A_group_of_several_samples_is_one_list_of_values()
    {
        _ = TestContext.Current.CancellationToken;

        await using var pair = GemPair.Start(Model, traces: true);
        await pair.OpenAsync();

        List<string> wire = [];

        // What arrived, rather than what this library's own host makes of it.
        pair.Host.TraceDataReceived += (_, e) =>
        {
            lock (wire)
            {
                wire.Add(Render(e.Values));
            }
        };

        Assert.Equal(
            GemTraceAcknowledgement.Accepted,
            await pair.Host.StartTraceAsync(Trace(1, 2), GemPair.Token));

        pair.Clock.Advance(TimeSpan.FromSeconds(2));
        await GemPair.WaitUntilAsync(() => wire.Count == 1, "the first group to arrive");
        pair.Clock.Advance(TimeSpan.FromSeconds(2));
        await GemPair.WaitUntilAsync(() => wire.Count == 2, "the second group to arrive");

        // Two samples of two variables: four values, none of them a list. And the second group has
        // only its own.
        Assert.Equal(["1,P,2,P", "3,P,4,P"], wire);
    }

    [Fact(Timeout = 15_000)]
    public async Task The_host_divides_a_group_by_the_variables_it_asked_for()
    {
        _ = TestContext.Current.CancellationToken;

        await using var pair = GemPair.Start(Model, traces: true);
        await pair.OpenAsync();

        var groups = Collect(pair.Host);

        Assert.Equal(
            GemTraceAcknowledgement.Accepted,
            await pair.Host.StartTraceAsync(Trace(1, 3, 2), GemPair.Token));

        pair.Clock.Advance(TimeSpan.FromSeconds(2));
        await GemPair.WaitUntilAsync(() => groups.Count == 1, "the first group to arrive");

        // A variable that is itself a list is still one value.
        Assert.Equal("1,L2,P|2,L2,P", groups[0]);
    }

    // ----------------------------------------------------------------- the host

    [Fact(Timeout = 15_000)]
    public async Task A_group_that_is_not_whole_samples_is_refused_and_raised_to_nobody()
    {
        _ = TestContext.Current.CancellationToken;

        var log = new RecordingLogger<GemHost>();

        await using var pair = GemPair.Start(Model, traces: true, hostLogger: log);
        await pair.OpenAsync();

        var groups = Collect(pair.Host);

        await pair.Host.StartTraceAsync(Trace(1, 2), GemPair.Token);

        using var broken = Group(1, Texts(3));
        using var refused = await pair.AskHostAsync(broken);

        Assert.Equal(2, refused.F);
        Assert.Equal((byte)GemReportAcknowledgement.Error, refused.Item!.FirstValueOrDefault<byte>());
        Assert.Empty(groups);
        Assert.Contains(log.From(LogLevel.Warning), line => line.Contains("whole samples of the 2 variable(s)", StringComparison.Ordinal));

        using var whole = Group(1, Texts(4));
        using var accepted = await pair.AskHostAsync(whole);

        Assert.Equal((byte)GemReportAcknowledgement.Accepted, accepted.Item!.FirstValueOrDefault<byte>());
        Assert.Equal(["v1,v2|v3,v4"], groups);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_trace_this_host_did_not_start_is_raised_undivided()
    {
        _ = TestContext.Current.CancellationToken;

        await using var pair = GemPair.Start(Model, traces: true);
        await pair.OpenAsync();

        var groups = Collect(pair.Host);
        string? text = null;
        pair.Host.TraceDataReceived += (_, e) => text = e.ToString();

        using var group = Group(9, Texts(3));
        using var reply = await pair.AskHostAsync(group);

        Assert.Equal((byte)GemReportAcknowledgement.Accepted, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Equal(["undivided v1,v2,v3"], groups);
        Assert.Equal("trace 9 up to sample 2: 3 value(s)", text);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_group_that_was_spooled_is_still_divided_after_the_trace_was_stopped()
    {
        _ = TestContext.Current.CancellationToken;

        await using var pair = GemPair.Start(Model, traces: true);
        await pair.OpenAsync();

        var groups = Collect(pair.Host);

        await pair.Host.StartTraceAsync(Trace(1, 2), GemPair.Token);
        Assert.Equal(GemTraceAcknowledgement.Accepted, await pair.Host.StopTraceAsync(1, GemPair.Token));

        using var late = Group(1, Texts(4));
        using var reply = await pair.AskHostAsync(late);

        Assert.Equal((byte)GemReportAcknowledgement.Accepted, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Equal(["v1,v2|v3,v4"], groups);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_trace_started_again_is_divided_by_its_new_variables_and_a_refused_one_by_its_old()
    {
        _ = TestContext.Current.CancellationToken;

        await using var pair = GemPair.Start(Model, traces: true);
        await pair.OpenAsync();

        var groups = Collect(pair.Host);

        await pair.Host.StartTraceAsync(Trace(1, 2), GemPair.Token);
        Assert.Equal(
            GemTraceAcknowledgement.Accepted,
            await pair.Host.StartTraceAsync(Trace(1, 2, 3), GemPair.Token));

        using var renewed = Group(1, Texts(6));
        using var first = await pair.AskHostAsync(renewed);

        // Variable 77 does not exist, so the trace of three goes on.
        Assert.NotEqual(
            GemTraceAcknowledgement.Accepted,
            await pair.Host.StartTraceAsync(Trace(1, 77), GemPair.Token));

        using var kept = Group(1, Texts(6));
        using var second = await pair.AskHostAsync(kept);

        Assert.Equal(["v1,v2,v3|v4,v5,v6", "v1,v2,v3|v4,v5,v6"], groups);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_group_that_arrives_while_a_trace_is_being_changed_is_not_divided()
    {
        _ = TestContext.Current.CancellationToken;

        GemPair? link = null;
        var changing = false;
        Task<SecsMessage>? during = null;
        using var group = Group(1, Texts(6));

        await using var pair = GemPair.Start(Model, traces: true, answerEquipment: transaction =>
        {
            if (transaction.Message is not { S: 2, F: 23 })
            {
                return null;
            }

            // An old group still on its way when the S2F23 that changes the trace arrives.
            if (changing)
            {
                during = link!.AskHostAsync(group);
                Assert.True(SpinWait.SpinUntil(() => during.IsCompleted, TimeSpan.FromSeconds(5)));
            }

            return new SecsMessage(2, 24, replyExpected: false) { Item = SecsItem.B(0) };
        });

        link = pair;
        await pair.OpenAsync();

        var groups = Collect(pair.Host);

        await pair.Host.StartTraceAsync(Trace(1, 2), GemPair.Token);
        changing = true;
        await pair.Host.StartTraceAsync(Trace(1, 2, 3), GemPair.Token);

        using var reply = await during!;
        Assert.Equal(["undivided v1,v2,v3,v4,v5,v6"], groups);
    }
}
