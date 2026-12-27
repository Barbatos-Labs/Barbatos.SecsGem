// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Reflection;
using Barbatos.SecsGem.Catalog;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Gem.UnitTests;

/// <summary>
/// Data reports one request at a time, and traces of whole reports: stream 17, and S6F27 to F30.
/// </summary>
public sealed class GemDataReportTests
{
    private const uint Start = 1_000;
    private const uint Stop = 1_001;
    private const uint Other = 1_002;
    private const uint SpoolEnded = 1_004;

    private double _pressure = 1;
    private int _flow = 1;
    private int _reads;
    private volatile ManualResetEventSlim? _held;

    private void Model(GemEquipmentModelBuilder builder) => builder
        .AddStatusVariable(1, "Flow", () => SecsItem.I4(_flow))
        .AddStatusVariable(2, "Pressure", ReadPressure, "mbar")
        .AddDataVariable(10, "LotId", () => SecsItem.A("LOT-1"))
        .AddEvent(Start, "Start")
        .AddEvent(Stop, "Stop", enabledByDefault: false)
        .AddEvent(Other, "Other")
        .AddSpoolEvents(1_003, SpoolEnded, 1_005, enabledByDefault: false)
        .AddAlarm(new GemAlarm { Id = 9_000, Text = "Hot", SetEventId = Start, ClearEventId = Stop });

    private SecsItem ReadPressure()
    {
        Interlocked.Increment(ref _reads);
        _held?.Wait(TimeSpan.FromSeconds(10));
        return SecsItem.F8(Volatile.Read(ref _pressure));
    }

    private async Task<(GemPair Pair, List<string> Groups)> OpenAsync(Action<GemOptions>? options = null, IGemSpool? spool = null)
    {
        var pair = GemPair.Start(Model, options, traces: true, spool: spool);
        List<string> groups = [];

        pair.Host.TraceReportReceived += (_, args) =>
        {
            lock (groups)
            {
                groups.Add($"{args.TraceId}: {string.Join(" / ", args.Samples.Select(Print))}");
            }
        };

        await pair.OpenAsync();

        Assert.True((await GemPair.SentAsync(pair.Host.CreateReportAsync(5, [2], cancellationToken: GemPair.Token))).IsSuccessful);
        Assert.True((await GemPair.SentAsync(pair.Host.CreateReportAsync(6, [1, 10], cancellationToken: GemPair.Token))).IsSuccessful);

        return (pair, groups);
    }

    private static string Print(IReadOnlyList<GemReceivedReport> sample)
        => string.Join(' ', sample.Select(static report => $"{report.Id}({string.Join(',', report.Values.Select(Print))})"));

    private static string Print(SecsItem value) => value.Format switch
    {
        SecsFormat.F8 => value.FirstValue<double>().ToString(System.Globalization.CultureInfo.InvariantCulture),
        SecsFormat.I4 => value.FirstValue<int>().ToString(System.Globalization.CultureInfo.InvariantCulture),
        _ => value.GetString(),
    };

    private static GemReportTrace Trace(uint id = 1, uint? total = null, uint group = 1, params uint[] reports)
        => new() { Id = id, ReportIds = reports.Length == 0 ? [5u] : reports, Period = TimeSpan.FromSeconds(1), TotalSamples = total, GroupSize = group };

    private static async Task<uint> CreateAsync(GemPair pair, GemReportTrace trace)
        => (await GemPair.SentAsync(pair.Host.CreateTraceAsync(trace, GemPair.Token))).ErrorCode;

    private static async Task<string> DeleteAsync(GemPair pair, params uint[] traces)
        => (await GemPair.SentAsync(pair.Host.DeleteTracesAsync(traces, GemPair.Token))).ToString();

    /// <summary>Lets a second pass, and waits for the machine to have taken the sample.</summary>
    private async Task SampleAsync(GemPair pair)
    {
        var before = Volatile.Read(ref _reads);

        pair.Clock.Advance(TimeSpan.FromSeconds(1));
        await GemPair.WaitUntilAsync(() => Volatile.Read(ref _reads) > before, "a sample to be taken");
    }

    /// <summary>Asks the machine something it answers from the loop that samples nothing, so what was due has been seen to.</summary>
    private static async Task SettleAsync(GemPair pair)
    {
        for (var i = 0; i < 5; i++)
        {
            await GemPair.SentAsync(pair.Host.AreYouThereAsync(GemPair.Token));
            await Task.Delay(2, GemPair.Token);
        }
    }

    private static Task GroupsAsync(List<string> groups, int count) => GemPair.WaitUntilAsync(
        () =>
        {
            lock (groups)
            {
                return groups.Count == count;
            }
        },
        $"{count} group(s) to arrive");

    // ----------------------------------------------------------------- what is declared

    [Fact]
    public void What_is_declared_is_what_a_host_sends()
    {
        Assert.Equal(
            [(6, 29), (17, 1), (17, 3), (17, 5), (17, 7), (17, 9), (17, 11), (17, 13)],
            GemEquipment.DataReportMessages.Select(static one => ((int)one.Stream, (int)one.Function)));
        Assert.Empty(GemEquipment.DataReportMessages.Intersect(GemEquipment.HandledMessages.Concat(GemEquipment.TraceMessages)));
        Assert.Contains(((byte)6, (byte)27), GemHost.HandledMessages);
        Assert.Contains(((byte)6, (byte)27), GemEquipment.SpoolableMessages);

        foreach (var (stream, function) in GemEquipment.DataReportMessages)
        {
            Assert.True(SecsCatalog.TryGetMessage(stream, function, out var row));
            Assert.True(row!.IsConfirmed);
        }
    }

    [Fact]
    public void Every_error_is_the_catalogues()
    {
        Assert.True(SecsCatalog.TryGetDataItem("ERRCODE", out var item));

        var words = typeof(GemReportErrors)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .ToDictionary(static field => field.Name, field => item!.MeaningOf(Convert.ToString(field.GetRawConstantValue(), System.Globalization.CultureInfo.InvariantCulture)!));

        Assert.Equal(
            new Dictionary<string, string?>
            {
                ["None"] = "No error",
                ["UnknownSource"] = "Unknown object in Object Specifier",
                ["UnknownVariable"] = "Unknown attribute name",
                ["SyntaxError"] = "Syntax error",
                ["InsufficientParameters"] = "Insufficient parameters specified",
                ["Busy"] = "Busy",
                ["UnknownEvent"] = "Unknown event",
                ["DuplicateReport"] = "Duplicate report ID",
                ["UnknownReport"] = "Unknown data report",
                ["ReportNotLinked"] = "Data report not linked",
                ["UnknownTrace"] = "Unknown trace report",
                ["DuplicateTrace"] = "Duplicate trace ID",
                ["TooManyReports"] = "Too many data reports",
                ["PeriodOutOfRange"] = "Sample period out of range",
                ["GroupTooLarge"] = "Group size too large",
                ["InvalidParameter"] = "Invalid parameter",
            },
            words);
    }

    // ----------------------------------------------------------------- reports and links

    [Fact(Timeout = 15_000)]
    public async Task A_report_is_the_one_an_event_sends()
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, _) = await OpenAsync();
        await using var closing = pair;
        var (host, model) = (pair.Host, pair.Equipment.Model);

        Assert.Equal([1, 10], model.VariablesForReport(6));

        Assert.Equal(GemReportErrors.DuplicateReport, (await host.CreateReportAsync(5, [1], cancellationToken: token)).ErrorCode);
        Assert.Equal(GemReportErrors.UnknownVariable, (await host.CreateReportAsync(7, [1, 99], cancellationToken: token)).ErrorCode);
        Assert.Equal(GemReportErrors.InsufficientParameters, (await host.CreateReportAsync(7, [], cancellationToken: token)).ErrorCode);
        Assert.Equal(GemReportErrors.UnknownSource, (await host.CreateReportAsync(7, [1], "Chamber", token)).ErrorCode);
        Assert.Equal([5u, 6u], model.DefinedReports.Order());
        Assert.Equal([2], model.VariablesForReport(5));

        // Beside the ones it has, all or none.
        Assert.True((await host.LinkReportsAsync(Start, [6], cancellationToken: token)).IsSuccessful);
        Assert.Equal(GemReportErrors.UnknownReport, (await host.LinkReportsAsync(Start, [5, 7], cancellationToken: token)).ErrorCode);
        Assert.Equal(GemReportErrors.DuplicateReport, (await host.LinkReportsAsync(Start, [5, 6], cancellationToken: token)).ErrorCode);
        Assert.Equal(GemReportErrors.DuplicateReport, (await host.LinkReportsAsync(Start, [5, 5], cancellationToken: token)).ErrorCode);
        Assert.Equal(GemReportErrors.InsufficientParameters, (await host.LinkReportsAsync(Start, [], cancellationToken: token)).ErrorCode);
        Assert.Equal(GemReportErrors.UnknownEvent, (await host.LinkReportsAsync(77, [5], cancellationToken: token)).ErrorCode);
        Assert.Equal(GemReportErrors.UnknownSource, (await host.LinkReportsAsync(Start, [5], "Chamber", token)).ErrorCode);
        Assert.Equal([6], model.ReportsForEvent(Start));
        Assert.True((await host.LinkReportsAsync(Start, [5], cancellationToken: token)).IsSuccessful);
        Assert.Equal([6, 5], model.ReportsForEvent(Start));

        List<string> events = [];
        host.EventReportReceived += (_, args) => events.Add($"{args.EventId}: {Print(args.Reports)}");
        await pair.Equipment.TriggerEventAsync(Start, token);
        Assert.Equal(["1000: 6(1,LOT-1) 5(1)"], events);

        Assert.Equal(GemReportErrors.UnknownEvent, (await host.UnlinkReportAsync(77, 6, cancellationToken: token)).ErrorCode);
        Assert.Equal(GemReportErrors.UnknownReport, (await host.UnlinkReportAsync(Start, 7, cancellationToken: token)).ErrorCode);
        Assert.Equal(GemReportErrors.ReportNotLinked, (await host.UnlinkReportAsync(Other, 6, cancellationToken: token)).ErrorCode);
        Assert.Equal(GemReportErrors.UnknownSource, (await host.UnlinkReportAsync(Start, 6, "Chamber", token)).ErrorCode);
        Assert.True((await host.UnlinkReportAsync(Start, 6, cancellationToken: token)).IsSuccessful);
        Assert.Equal([5], model.ReportsForEvent(Start));

        // What can be deleted is, and what cannot is named.
        Assert.True((await host.LinkReportsAsync(Other, [5, 6], cancellationToken: token)).IsSuccessful);
        Assert.Equal("refused: 9: 31 Unknown data report.", (await host.DeleteReportsAsync([9, 5], token)).ToString());
        Assert.Equal([6], model.DefinedReports);
        Assert.Empty(model.ReportsForEvent(Start));
        Assert.Equal([6], model.ReportsForEvent(Other));

        Assert.Equal("accepted", (await host.DeleteReportsAsync([], token)).ToString());
        Assert.Empty(model.DefinedReports);
        Assert.Empty(model.ReportsForEvent(Other));
        Assert.Empty(pair.Witness.Mismatches);
    }

    // ----------------------------------------------------------------- traces

    [Fact(Timeout = 15_000)]
    public async Task A_trace_sends_its_samples_in_groups_and_ends()
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, groups) = await OpenAsync();
        await using var closing = pair;

        Assert.Equal(GemReportErrors.None, await CreateAsync(pair, Trace(1, total: 5, group: 2, 6, 5)));

        for (var i = 1; i <= 5; i++)
        {
            _pressure = i;
            await SampleAsync(pair);
        }

        // The last is no whole group, and nothing would ever fill it.
        await GroupsAsync(groups, 3);
        Assert.Equal(["1: 6(1,LOT-1) 5(1) / 6(1,LOT-1) 5(2)", "1: 6(1,LOT-1) 5(3) / 6(1,LOT-1) 5(4)", "1: 6(1,LOT-1) 5(5)"], groups);

        // It is over and still there: it can be asked, its identifier is taken, and it samples nothing.
        pair.Clock.Advance(TimeSpan.FromSeconds(5));
        await SettleAsync(pair);
        Assert.Equal(3, groups.Count);
        Assert.Equal(GemReportErrors.DuplicateTrace, await CreateAsync(pair, Trace()));

        _pressure = 9;
        using (var reply = await pair.Host.RequestTraceReportAsync(1, token))
        {
            Assert.Equal("6(1,LOT-1) 5(9)", Print(GemHost.ReadTraceReport(reply).Reports));
            Assert.Equal(0u, GemHost.ReadTraceReport(reply).ErrorCode);
            Assert.Equal(0, reply.Item![2].Count);
        }

        // Reset is what makes it run again, from nought.
        Assert.Equal("accepted", (await pair.Host.ResetTracesAsync([1], token)).ToString());
        await SampleAsync(pair);
        await SampleAsync(pair);
        await GroupsAsync(groups, 4);
        await SampleAsync(pair);
        await SampleAsync(pair);
        await SampleAsync(pair);
        await GroupsAsync(groups, 6);
        Assert.Equal("1: 6(1,LOT-1) 5(9)", groups[5]);

        await pair.Host.ResetTracesAsync([1], token);
        Assert.Equal("accepted", await DeleteAsync(pair, 1));
        pair.Clock.Advance(TimeSpan.FromSeconds(5));
        await SettleAsync(pair);
        Assert.Equal(6, groups.Count);

        using (var reply = await pair.Host.RequestTraceReportAsync(1, token))
        {
            Assert.Equal("0 report(s), error 33", GemHost.ReadTraceReport(reply).ToString());
        }

        Assert.Empty(pair.Witness.Mismatches);
    }

    [Fact(Timeout = 15_000)]
    public async Task Events_start_a_trace_and_end_it()
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, groups) = await OpenAsync();
        await using var closing = pair;
        var trace = new GemReportTrace
        {
            Id = 1, ReportIds = [5], Period = TimeSpan.FromSeconds(1), GroupSize = 10, StartEventId = Start, StopEventId = Stop,
        };

        Assert.Equal(GemReportErrors.None, await CreateAsync(pair, trace));

        pair.Clock.Advance(TimeSpan.FromSeconds(5));
        await pair.Equipment.TriggerEventAsync(Other, token);
        await pair.Equipment.TriggerEventAsync(Stop, token);
        pair.Clock.Advance(TimeSpan.FromSeconds(5));
        await SettleAsync(pair);
        Assert.Equal(0, _reads);

        // A period after the event and not at it, and an event nobody is told about ends it as well.
        await pair.Equipment.TriggerEventAsync(Start, token);
        await SettleAsync(pair);
        Assert.Equal(0, _reads);
        await SampleAsync(pair);
        await pair.Equipment.TriggerEventAsync(Other, token);
        await SampleAsync(pair);
        Assert.False(await pair.Equipment.TriggerEventAsync(Stop, token));
        await GroupsAsync(groups, 1);
        Assert.Equal("1: 5(1) / 5(1)", groups[0]);

        // Over is over, until it is reset; then it waits again.
        await pair.Equipment.TriggerEventAsync(Start, token);
        pair.Clock.Advance(TimeSpan.FromSeconds(5));
        await SettleAsync(pair);
        Assert.Equal(2, _reads);

        await pair.Host.ResetTracesAsync([], token);
        pair.Clock.Advance(TimeSpan.FromSeconds(5));
        await SettleAsync(pair);
        Assert.Equal(2, _reads);

        // An alarm's events are events, and so are the ones that go with their own data.
        await pair.Equipment.SetAlarmAsync(9_000, token);
        await SampleAsync(pair);
        await pair.Equipment.SendDiscreteVariableDataAsync(new GemDiscreteData(Stop, []), token);
        await GroupsAsync(groups, 2);
        Assert.Equal("1: 5(1)", groups[1]);
    }

    /// <summary>A trace that has not begun cannot end, even when the machine learns of both at once.</summary>
    [Fact(Timeout = 15_000)]
    public async Task An_end_before_the_start_is_not_the_end()
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, groups) = await OpenAsync();
        await using var closing = pair;
        using var held = new ManualResetEventSlim();

        await CreateAsync(pair, new GemReportTrace
        {
            Id = 1, ReportIds = [6], Period = TimeSpan.FromSeconds(2), StartEventId = Start, StopEventId = Stop,
        });
        await CreateAsync(pair, new GemReportTrace { Id = 2, ReportIds = [5], Period = TimeSpan.FromSeconds(1), TotalSamples = 1 });

        // The machine's loop waits in the other trace's sample while both events happen.
        _held = held;
        await SampleAsync(pair);
        await pair.Equipment.TriggerEventAsync(Stop, token);
        await pair.Equipment.TriggerEventAsync(Start, token);
        _held = null;
        held.Set();
        await GroupsAsync(groups, 1);

        pair.Clock.Advance(TimeSpan.FromSeconds(2));
        await GroupsAsync(groups, 2);
        Assert.Equal(["2: 5(1)", "1: 6(1,LOT-1)"], groups);
    }

    /// <summary>The values are read with nothing held, and the report may be deleted meanwhile.</summary>
    [Fact(Timeout = 15_000)]
    public async Task A_report_deleted_while_it_is_read_is_in_no_sample()
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, groups) = await OpenAsync();
        await using var closing = pair;
        using var held = new ManualResetEventSlim();

        await CreateAsync(pair, Trace(1, null, 2, 5, 6));
        _held = held;
        await SampleAsync(pair);
        await pair.Host.DefineReportsAsync([(6, [])], token);
        await pair.Host.DefineReportsAsync([(6, [2])], token);
        _held = null;
        held.Set();
        await SettleAsync(pair);
        await SampleAsync(pair);
        await GroupsAsync(groups, 1);
        Assert.Equal("1: 5(1) / 5(1)", groups[0]);
    }

    [Fact(Timeout = 15_000)]
    public async Task No_timer_is_left_behind()
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, groups) = await OpenAsync();
        await using var closing = pair;
        var clock = (CountingClock)pair.Clock;
        var period = TimeSpan.FromSeconds(1);

        await CreateAsync(pair, Trace(1, total: 1));
        await CreateAsync(pair, Trace(2));
        await CreateAsync(pair, Trace(3));
        Assert.Equal(3, clock.Running(period));

        await SampleAsync(pair);
        await GroupsAsync(groups, 3);
        Assert.Equal(2, clock.Running(period));

        await pair.Host.ResetTracesAsync([1, 2], token);
        Assert.Equal(3, clock.Running(period));
        await pair.Host.DeleteTracesAsync([1], token);
        Assert.Equal(2, clock.Running(period));
        await pair.Equipment.DisposeAsync();
        Assert.Equal(0, clock.Running(period));
    }

    [Fact(Timeout = 15_000)]
    public async Task Samples_that_were_due_before_the_end_are_taken()
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, groups) = await OpenAsync();
        await using var closing = pair;

        await CreateAsync(pair, new GemReportTrace { Id = 1, ReportIds = [5], Period = TimeSpan.FromSeconds(1), GroupSize = 10, StopEventId = Stop });

        pair.Clock.Advance(TimeSpan.FromSeconds(3));
        await pair.Equipment.TriggerEventAsync(Stop, token);
        await GroupsAsync(groups, 1);
        Assert.Equal("1: 5(1) / 5(1) / 5(1)", groups[0]);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_alarm_nobody_is_told_about_starts_a_trace_all_the_same()
    {
        await using var link = await TracedAsync(static options => options.ResetLinkStateOnDisconnect = false, startEvent: Start);
        await link.DropAsync();
        await GemLink.WaitUntilAsync(() => !link.Equipment.IsCommunicating, "the machine to notice");

        Assert.False(await link.Equipment.SetAlarmAsync(9_000, TestContext.Current.CancellationToken));
        link.Clock.Advance(TimeSpan.FromSeconds(1));
        await GemLink.WaitUntilAsync(() => Volatile.Read(ref _reads) == 1, "a sample to be taken");
    }

    [Theory(Timeout = 15_000)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_trace_deletes_itself_when_it_was_asked_to(bool byEvent)
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, groups) = await OpenAsync();
        await using var closing = pair;
        var trace = new GemReportTrace
        {
            Id = 1, ReportIds = [5], Period = TimeSpan.FromSeconds(1), GroupSize = 2,
            TotalSamples = byEvent ? null : 3, StopEventId = byEvent ? Stop : null, DeletesItself = true,
        };

        Assert.Equal(GemReportErrors.None, await CreateAsync(pair, trace));

        for (var i = 0; i < 3; i++)
        {
            await SampleAsync(pair);
        }

        if (byEvent)
        {
            await pair.Equipment.TriggerEventAsync(Stop, token);
        }

        await GroupsAsync(groups, 2);
        Assert.Equal("refused: 1: 33 Unknown trace.", await DeleteAsync(pair, 1));
        Assert.Equal(GemReportErrors.None, await CreateAsync(pair, trace));
    }

    [Fact(Timeout = 15_000)]
    public async Task Only_what_changed_is_sent_and_a_sample_keeps_its_place()
    {
        var (pair, groups) = await OpenAsync();
        await using var closing = pair;

        await CreateAsync(pair, new GemReportTrace { Id = 1, ReportIds = [5, 6], Period = TimeSpan.FromSeconds(1), GroupSize = 3, SendsOnlyChanges = true });

        await SampleAsync(pair);
        await SampleAsync(pair);
        _pressure = 2;
        await SampleAsync(pair);
        await GroupsAsync(groups, 1);
        Assert.Equal("1: 5(1) 6(1,LOT-1) /  / 5(2)", groups[0]);

        // Three in which nothing changed are no message.
        await SampleAsync(pair);
        await SampleAsync(pair);
        await SampleAsync(pair);
        _flow = 7;
        await SampleAsync(pair);
        _pressure = 1;
        await SampleAsync(pair);
        await SampleAsync(pair);
        await GroupsAsync(groups, 2);
        Assert.Equal("1: 6(7,LOT-1) / 5(1) / ", groups[1]);

        // A reset forgets what was sent.
        await pair.Host.ResetTracesAsync([1], TestContext.Current.CancellationToken);
        await SampleAsync(pair);
        await SampleAsync(pair);
        await SampleAsync(pair);
        await GroupsAsync(groups, 3);
        Assert.Equal("1: 5(1) 6(7,LOT-1) /  / ", groups[2]);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_trace_that_is_not_enabled_only_answers()
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, _) = await OpenAsync();
        await using var closing = pair;

        await CreateAsync(pair, new GemReportTrace { Id = 1, ReportIds = [6], Period = TimeSpan.FromSeconds(1), IsEnabled = false });
        await CreateAsync(pair, new GemReportTrace { Id = 2, ReportIds = [5], Period = TimeSpan.FromSeconds(1), IsEnabled = false, StartEventId = Start });
        await pair.Equipment.TriggerEventAsync(Start, token);
        await pair.Host.ResetTracesAsync([1, 2], token);
        await pair.Equipment.TriggerEventAsync(Start, token);
        pair.Clock.Advance(TimeSpan.FromSeconds(5));
        await SettleAsync(pair);
        Assert.Equal(0, _reads);

        using var reply = await pair.Host.RequestTraceReportAsync(1, token);
        Assert.Equal("6(1,LOT-1)", Print(GemHost.ReadTraceReport(reply).Reports));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_deleted_report_is_in_no_trace()
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, groups) = await OpenAsync();
        await using var closing = pair;

        await CreateAsync(pair, Trace(1, null, 2, 5, 6));
        await CreateAsync(pair, new GemReportTrace { Id = 2, ReportIds = [6], Period = TimeSpan.FromSeconds(1), StartEventId = Start });
        await SampleAsync(pair);

        // Deleted by the other stream, and there again under the same number before the next sample.
        await pair.Host.DefineReportsAsync([(6, [])], token);
        await pair.Host.DefineReportsAsync([(6, [2])], token);
        await SampleAsync(pair);
        await GroupsAsync(groups, 1);
        Assert.Equal("1: 5(1) / 5(1)", groups[0]);

        // The one that had no other report is gone, though nothing had looked at it.
        Assert.Equal("refused: 2: 33 Unknown trace.", await DeleteAsync(pair, 2));
        Assert.Equal("accepted", (await pair.Host.DeleteReportsAsync([], token)).ToString());
        Assert.Equal(GemReportErrors.UnknownReport, await CreateAsync(pair, Trace()));
        await pair.Host.CreateReportAsync(5, [2], cancellationToken: token);
        Assert.Equal(GemReportErrors.None, await CreateAsync(pair, Trace()));
    }

    [Fact(Timeout = 15_000)]
    public async Task What_a_trace_cannot_have_is_refused_with_its_code()
    {
        var (pair, _) = await OpenAsync(static options =>
        {
            options.MaxTraces = 2;
            options.MaxTraceVariables = 2;
            options.MaxTraceGroupSize = 4;
            options.MinTracePeriod = TimeSpan.FromMilliseconds(500);
        });
        await using var closing = pair;

        await Refused(GemReportErrors.TooManyReports, Trace(1, null, 1, 5, 6));
        await Refused(GemReportErrors.UnknownReport, Trace(1, null, 1, 5, 7));
        await Refused(GemReportErrors.DuplicateReport, Trace(1, null, 1, 5, 5));
        await Refused(GemReportErrors.InsufficientParameters, new GemReportTrace { Id = 1, ReportIds = [], Period = TimeSpan.FromSeconds(1) });
        await Refused(GemReportErrors.InvalidParameter, Trace(1, total: 0));
        await Refused(GemReportErrors.InvalidParameter, Trace(1, group: 0));
        await Refused(GemReportErrors.GroupTooLarge, Trace(1, total: 2, group: 3));
        await Refused(GemReportErrors.GroupTooLarge, Trace(1, group: 5));
        await Refused(GemReportErrors.PeriodOutOfRange, new GemReportTrace { Id = 1, ReportIds = [5], Period = TimeSpan.FromMilliseconds(499) });
        await Refused(GemReportErrors.PeriodOutOfRange, new GemReportTrace { Id = 1, ReportIds = [5], Period = TimeSpan.FromDays(60) });
        await Refused(GemReportErrors.PeriodOutOfRange, new GemReportTrace { Id = 1, ReportIds = [5], Period = TimeSpan.FromSeconds(-1) });
        await Refused(GemReportErrors.UnknownEvent, new GemReportTrace { Id = 1, ReportIds = [5], Period = TimeSpan.FromSeconds(1), StartEventId = 77 });
        await Refused(GemReportErrors.UnknownEvent, new GemReportTrace { Id = 1, ReportIds = [5], Period = TimeSpan.FromSeconds(1), StopEventId = 77 });
        await Refused(GemReportErrors.UnknownSource, new GemReportTrace { Id = 1, ReportIds = [5], Period = TimeSpan.FromSeconds(1), StartEventSource = "Chamber" });
        await Refused(GemReportErrors.UnknownSource, new GemReportTrace { Id = 1, ReportIds = [5], Period = TimeSpan.FromSeconds(1), StopEventSource = "Chamber" });
        Assert.Equal("refused: 1: 33 Unknown trace.", await DeleteAsync(pair, 1));

        Assert.Equal(GemReportErrors.None, await CreateAsync(pair, Trace(1, group: 4)));
        Assert.Equal(GemReportErrors.None, await CreateAsync(pair, new GemReportTrace { Id = 2, ReportIds = [5], Period = TimeSpan.FromMilliseconds(500) }));
        await Refused(GemReportErrors.Busy, Trace(3));

        // The other kind is counted apart, and has the same bounds.
        var token = TestContext.Current.CancellationToken;
        Assert.Equal(GemTraceAcknowledgement.Accepted, await pair.Host.StartTraceAsync(new GemTraceRequest(1, TimeSpan.FromSeconds(1), 9, 4, [1]), token));
        Assert.Equal(GemTraceAcknowledgement.InvalidGroupSize, await pair.Host.StartTraceAsync(new GemTraceRequest(1, TimeSpan.FromSeconds(1), 9, 5, [1]), token));
        Assert.Equal(GemTraceAcknowledgement.InvalidPeriod, await pair.Host.StartTraceAsync(new GemTraceRequest(1, TimeSpan.FromMilliseconds(490), 9, 1, [1]), token));

        Assert.Equal("accepted", await DeleteAsync(pair));
        Assert.Equal([1ul], await pair.Host.ReadTraceIdsAsync(token));
        Assert.Equal(GemReportErrors.None, await CreateAsync(pair, Trace(3)));

        async Task Refused(uint code, GemReportTrace trace) => Assert.Equal(code, await CreateAsync(pair, trace));
    }

    [Fact(Timeout = 15_000)]
    public async Task Several_are_answered_one_by_one()
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, _) = await OpenAsync();
        await using var closing = pair;

        await CreateAsync(pair, Trace(1));
        await CreateAsync(pair, Trace(2));
        Assert.Equal("refused: 8: 33 Unknown trace.; 9: 33 Unknown trace.", (await pair.Host.ResetTracesAsync([8, 1, 9], token)).ToString());
        Assert.Equal("refused: 8: 33 Unknown trace.", await DeleteAsync(pair, 8, 2));
        Assert.Equal("refused: 2: 33 Unknown trace.", await DeleteAsync(pair, 2, 1));

        // One that nobody can read is answered in its place, and is not an empty list.
        await CreateAsync(pair, Trace(1));
        Assert.Equal("False {A 'x':8 TRID could not be read.}", await SendAsync(7, SecsItem.L(SecsItem.A("x"))));
        Assert.Equal("False {U4 '':8 TRID could not be read.}", await SendAsync(7, SecsItem.L(SecsItem.U4(1, 2))));
        Assert.Equal("False {U4 '':8 The message could not be read.}", await SendAsync(7, null));
        Assert.Equal("False {U4 '':8 The message could not be read.}", await SendAsync(7, SecsItem.U4()));
        Assert.Equal("False {U4 '':8 RPTID could not be read.}", await SendAsync(3, SecsItem.L(SecsItem.U8(4_294_967_301))));
        Assert.Equal([5u, 6u], pair.Equipment.Model.DefinedReports.Order());
        Assert.Equal("True ", await SendAsync(13, SecsItem.U4(1)));
        Assert.Equal("True ", await SendAsync(7, SecsItem.U4(1)));
        Assert.Equal("refused: 1: 33 Unknown trace.", await DeleteAsync(pair, 1));

        async Task<string> SendAsync(byte function, SecsItem? body)
        {
            using var primary = new SecsMessage(17, function, replyExpected: true) { Item = body };
            using var reply = await pair.AskEquipmentAsync(primary);

            return $"{reply.Item![0].FirstValue<bool>()} " + string.Concat(reply.Item[1].Items.ToArray().Select(static fault
                => $"{{{fault[0].Format.ToString().Replace("ASCII", "A", StringComparison.Ordinal)} '{(fault[0].Format is SecsFormat.ASCII ? fault[0].GetString() : fault[0].Count == 0 ? "" : fault[0].FirstValue<uint>())}':{fault[1].FirstValue<uint>()} {fault[2].GetString()}}}"));
        }
    }

    // ----------------------------------------------------------------- what cannot be read, asked

    public static TheoryData<int, SecsItem?> Unreadable => new()
    {
        { 1, null },
        { 1, L(U4(1), U4(7), A("")) },
        { 1, L(U4(1), A("x"), A(""), L(U4(1))) },
        { 1, L(U4(1), U4(7), U4(1), L(U4(1))) },
        { 1, L(U4(1), U4(7), L(), L(U4(1))) },
        { 1, L(U4(1), U4(7), A(""), L(U4(1), A("x"))) },
        { 1, L(U4(1), U4(7), A(""), SecsItem.U4()) },
        { 1, L(U4(1), U4(7), A(""), SecsItem.U4(1, 2)) },
        { 5, null },
        { 5, L(U4(1), U4(7), Yes(), L(U4(5)), F8(1)) },
        { 5, L(U4(1), A("x"), Yes(), L(U4(5)), F8(1), L()) },
        { 5, L(U4(1), U4(7), U4(1), L(U4(5)), F8(1), L()) },
        { 5, L(U4(1), U4(7), SecsItem.Boolean(), L(U4(5)), F8(1), L()) },
        { 5, L(U4(1), U4(7), Yes(), L(A("x")), F8(1), L()) },
        { 5, L(U4(1), U4(7), Yes(), L(U4(5)), A("1"), L()) },
        { 5, L(U4(1), U4(7), Yes(), L(U4(5)), F8(1, 2), L()) },
        { 5, L(U4(1), U4(7), Yes(), L(U4(5)), F8(1), A("")) },
        { 5, L(U4(1), U4(7), Yes(), L(U4(5)), F8(1), L(U4(1), U4(1))) },
        { 5, L(U4(1), U4(7), Yes(), L(U4(5)), F8(1), L(A("x"), U4(1), A(""), U4(1), A(""), U4(1), Yes(), Yes())) },
        { 5, L(U4(1), U4(7), Yes(), L(U4(5)), F8(1), L(U4(1), A("x"), A(""), U4(1), A(""), U4(1), Yes(), Yes())) },
        { 5, L(U4(1), U4(7), Yes(), L(U4(5)), F8(1), L(U4(1), U4(1), U4(1), U4(Start), A(""), U4(Stop), Yes(), Yes())) },
        { 5, L(U4(1), U4(7), Yes(), L(U4(5)), F8(1), L(U4(1), U4(1), A(""), A("x"), A(""), U4(Stop), Yes(), Yes())) },
        { 5, L(U4(1), U4(7), Yes(), L(U4(5)), F8(1), L(U4(1), U4(1), A(""), U4(Start), U4(1), U4(Stop), Yes(), Yes())) },
        { 5, L(U4(1), U4(7), Yes(), L(U4(5)), F8(1), L(U4(1), U4(1), A(""), U4(Start), A(""), A("x"), Yes(), Yes())) },
        { 5, L(U4(1), U4(7), Yes(), L(U4(5)), F8(1), L(U4(1), U4(1), A(""), U4(Start), A(""), U4(Stop), U4(1), Yes())) },
        { 5, L(U4(1), U4(7), Yes(), L(U4(5)), F8(1), L(U4(1), U4(1), A(""), U4(Start), A(""), U4(Stop), Yes(), U4(1))) },
        { 9, null },
        { 9, L(U4(1), U4(1), U4(Start), L(U4(5))) },
        { 9, L(U4(1), A(""), A("x"), L(U4(5))) },
        { 9, L(U4(1), A(""), U4(Start), L(U4(5), A("x"))) },
        { 11, null },
        { 11, L(A(""), U4(Start)) },
        { 11, L(U4(1), U4(Start), U4(6)) },
        { 11, L(A(""), A("x"), U4(6)) },
        { 11, L(A(""), U4(Start), A("x")) },
    };

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(Unreadable))]
    public async Task What_cannot_be_read_is_refused_and_changes_nothing(int function, SecsItem? body)
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, _) = await OpenAsync();
        await using var closing = pair;
        await pair.Host.LinkReportsAsync(Start, [6], cancellationToken: token);

        using var primary = new SecsMessage(17, (byte)function, replyExpected: true) { Item = body };
        using var reply = await pair.AskEquipmentAsync(primary);

        Assert.Equal(GemReportErrors.SyntaxError, reply.Item![reply.Item.Count - 1].FirstValue<uint>());
        Assert.Equal([5u, 6u], pair.Equipment.Model.DefinedReports.Order());
        Assert.Equal([6], pair.Equipment.Model.ReportsForEvent(Start));
        Assert.Equal("refused: 7: 33 Unknown trace.", await DeleteAsync(pair, 7));

        // The refusal is the row's shape as well, and says of what as far as that was readable.
        Assert.DoesNotContain(pair.Witness.Mismatches, one => one.Contains($"S17F{function + 1}", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task What_a_refusal_is_about_is_in_it()
    {
        var (pair, _) = await OpenAsync();
        await using var closing = pair;

        Assert.Equal("7", await Echoed(1, L(U4(1), U4(7), A(""), L(A("x"))), 0));
        Assert.Equal("7", await Echoed(5, L(U4(1), U4(7), Yes(), L(), A("x"), L()), 0));
        Assert.Equal("", await Echoed(5, L(U4(1), A("x"), Yes(), L(), A("x"), L()), 0));
        Assert.Equal("Chamber", await Echoed(9, L(U4(1), A("Chamber"), A("x"), L()), 0));
        Assert.Equal("7", await Echoed(9, L(U4(1), U4(1), U4(7), L()), 1));
        Assert.Equal("Chamber", await Echoed(11, L(A("Chamber"), U4(7), A("x")), 0));
        Assert.Equal("7", await Echoed(11, L(A("Chamber"), U4(7), A("x")), 1));
        Assert.Equal("8", await Echoed(11, L(A("Chamber"), A("x"), U4(8)), 2));
        Assert.Equal("", await Echoed(11, L(A("Chamber"), A("x"), U4(8)), 1));

        using var primary = new SecsMessage(6, 29, replyExpected: true) { Item = A("x") };
        using var answer = await pair.AskEquipmentAsync(primary);
        Assert.Equal((0, 0, GemReportErrors.SyntaxError), (answer.Item![0].Count, answer.Item[1].Count, answer.Item[2].FirstValue<uint>()));

        async Task<string> Echoed(byte function, SecsItem body, int index)
        {
            using var primary = new SecsMessage(17, function, replyExpected: true) { Item = body };
            using var reply = await pair.AskEquipmentAsync(primary);
            var item = reply.Item![index];

            return item.Count == 0 ? "" : item.Format is SecsFormat.ASCII ? item.GetString() : item.FirstValue<uint>().ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    public static TheoryData<SecsItem, double> Periods => new()
    {
        { F8(0.25), 250 },
        { SecsItem.F4(1000.1f), 1_000_100 },
        { SecsItem.U1(2), 2_000 },
    };

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(Periods))]
    public async Task A_period_is_seconds_in_any_format_and_the_rest_may_be_left_out(SecsItem period, double milliseconds)
    {
        var (pair, groups) = await OpenAsync();
        await using var closing = pair;

        await CreatedAsync(L(U4(1), U4(1), Yes(), U4(5), period, L()));
        pair.Clock.Advance(TimeSpan.FromMilliseconds(milliseconds) - TimeSpan.FromTicks(1));
        await SettleAsync(pair);
        Assert.Empty(groups);
        pair.Clock.Advance(TimeSpan.FromTicks(1));
        await GroupsAsync(groups, 1);
        Assert.Equal("1: 5(1)", groups[0]);
        await DeleteAsync(pair);

        // Each of the eight left out by itself: no number of samples, one at a time, no events, neither flag.
        await CreatedAsync(L(U4(1), U4(1), Yes(), L(U4(5)), F8(1), L(SecsItem.U4(), SecsItem.U4(), A(""), SecsItem.U4(), SecsItem.U4(), SecsItem.U4(), SecsItem.Boolean(), SecsItem.Boolean())));
        await SampleAsync(pair);
        await SampleAsync(pair);
        await GroupsAsync(groups, 3);

        async Task CreatedAsync(SecsItem body)
        {
            using var primary = new SecsMessage(17, 5, replyExpected: true) { Item = body };
            using var reply = await pair.AskEquipmentAsync(primary);
            Assert.Equal(GemReportErrors.None, reply.Item![1].FirstValue<uint>());
        }
    }

    [Theory(Timeout = 15_000)]
    [InlineData(0d)]
    [InlineData(-1d)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(4_294_967.295d)]
    public async Task No_timer_runs_at_such_a_period(double seconds)
    {
        var (pair, _) = await OpenAsync();
        await using var closing = pair;
        using var primary = new SecsMessage(17, 5, replyExpected: true) { Item = L(U4(1), U4(1), Yes(), L(U4(5)), F8(seconds), L()) };
        using var reply = await pair.AskEquipmentAsync(primary);

        Assert.Equal(GemReportErrors.PeriodOutOfRange, reply.Item![1].FirstValue<uint>());
    }

    // ----------------------------------------------------------------- the link

    /// <summary>A machine with a trace of a report it had from the beginning, and a host played by hand.</summary>
    private async Task<GemLink> TracedAsync(Action<GemOptions>? options = null, IGemSpool? spool = null, uint? startEvent = null)
    {
        var link = GemLink.Start(builder => Model(builder.AddStatusVariable(3, "Level", ReadPressure).AddReport(5, 3)), options, spool: spool, traces: true);

        await link.OpenAsync();
        Assert.Equal(GemReportErrors.None, await CreateAsync(link, startEvent));

        return link;
    }

    private static async Task<uint> CreateAsync(GemLink link, uint? startEvent = null)
    {
        var start = startEvent is { } id ? U4(id) : SecsItem.U4();
        using var reply = await link.RequestAsync(new SecsMessage(17, 5, replyExpected: true)
        {
            Item = L(U4(1), U4(1), Yes(), L(U4(5)), F8(1), L(SecsItem.U4(), U4(1), A(""), start, A(""), SecsItem.U4(), SecsItem.Boolean(false), SecsItem.Boolean(false))),
        });

        return reply.Item![1].FirstValue<uint>();
    }

    [Fact(Timeout = 15_000)]
    public async Task A_group_nobody_is_there_for_is_held()
    {
        await using var link = await TracedAsync(spool: new GemInMemorySpool());
        await link.DropAsync();
        await GemLink.WaitUntilAsync(() => !link.Equipment.IsCommunicating, "the machine to notice");

        link.Clock.Advance(TimeSpan.FromSeconds(1));
        await GemLink.WaitUntilAsync(() => link.Equipment.SpoolCountActual == 1, "the group to be held");
    }

    /// <summary>What happens off-line is not reported, and it has happened all the same.</summary>
    [Fact(Timeout = 15_000)]
    public async Task A_trace_begins_with_the_end_of_a_spool_that_nobody_is_told_of()
    {
        await using var link = await TracedAsync(
            static options => options.ResetLinkStateOnDisconnect = false,
            spool: new GemInMemorySpool(),
            startEvent: SpoolEnded);
        Assert.True(link.Equipment.GoOffline());
        await link.DeselectAsync();
        await GemLink.WaitUntilAsync(() => link.Equipment.SpoolState == GemSpoolState.Active, "the spool to begin");
        await link.OpenAsync();

        // Its values are read off-line too. The sample is sent once there is somebody to have it.
        await GemLink.WaitUntilAsync(
            () =>
            {
                link.Clock.Advance(TimeSpan.FromSeconds(1));
                return Volatile.Read(ref _reads) > 0;
            },
            "the trace to have begun");
    }

    [Fact(Timeout = 15_000)]
    public async Task A_group_goes_behind_the_ones_the_host_has_not_had()
    {
        await using var link = await TracedAsync(
            static options => options.ResetLinkStateOnDisconnect = false,
            spool: new GemInMemorySpool());
        await link.DeselectAsync();
        link.Clock.Advance(TimeSpan.FromSeconds(1));
        await GemLink.WaitUntilAsync(() => link.Equipment.SpoolCountActual == 1, "the first group to be held");

        await link.OpenAsync();
        link.Clock.Advance(TimeSpan.FromSeconds(1));
        await GemLink.WaitUntilAsync(() => link.Equipment.SpoolCountActual == 2, "the second to be held behind it");
    }

    [Theory(Timeout = 15_000)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_host_that_comes_back_finds_a_trace_only_where_it_finds_its_reports(bool isReset)
    {
        await using var link = await TracedAsync(options => options.ResetLinkStateOnDisconnect = isReset, startEvent: Start);
        await link.DeselectAsync();
        await link.OpenAsync();

        // The report is the machine's own and is there in both.
        Assert.Contains(5u, link.Equipment.Model.DefinedReports);
        Assert.Equal(isReset ? GemReportErrors.None : GemReportErrors.DuplicateTrace, await CreateAsync(link));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_machine_that_is_disposed_samples_nothing()
    {
        await using var link = await TracedAsync();

        await link.Equipment.DisposeAsync();
        link.Clock.Advance(TimeSpan.FromSeconds(5));
        await Task.Delay(20, TestContext.Current.CancellationToken);
        Assert.Equal(0, _reads);
    }

    [Fact(Timeout = 15_000)]
    public async Task What_the_host_answers_is_no_code()
    {
        var log = new RecordingLogger<GemEquipment>();
        await using var link = GemLink.Start(builder => Model(builder.AddReport(5, 2)), traces: true, logger: log);
        await link.OpenAsync();
        await CreateAsync(link);
        var before = log.From(LogLevel.Warning).Count;

        link.Clock.Advance(TimeSpan.FromSeconds(1));

        // S6F28 is the TRID, and 1 would be a refusal in the reply of any other report.
        using var group = await link.ReceiveAsync(body: U4(1));
        Assert.Equal((6, 27, true), ((int)group.S, (int)group.F, group.ReplyExpected));

        link.Clock.Advance(TimeSpan.FromSeconds(1));
        using var next = await link.ReceiveAsync(body: U4(1));
        Assert.Equal(before, log.From(LogLevel.Warning).Count);
    }

    // ----------------------------------------------------------------- what cannot be read, answered

    public static TheoryData<string, SecsItem?> UnreadableAnswers => new()
    {
        { "create", null },
        { "create", U4(0) },
        { "create", L(U4(7)) },
        { "create", L(U4(8), U4(0)) },
        { "create", L(U4(7), A("0")) },
        { "create", L(U4(7), SecsItem.U4(0, 1)) },
        { "create", L(U4(7), A("")) },
        { "create", L(U4(7), L()) },
        { "create", L(U4(7), U4(0), A("")) },
        { "link", L(A("Chamber"), U4(Start), U4(0)) },
        { "link", L(A(""), U4(Stop), U4(0)) },
        { "link", L(U4(Start), U4(0)) },
        { "unlink", L(A(""), U4(Start), U4(8), U4(0)) },
        { "unlink", L(A(""), U4(Stop), U4(7), U4(0)) },
        { "trace", L(U4(8), U4(0)) },
        { "delete", null },
        { "delete", L(Yes()) },
        { "delete", L(U4(1), L()) },
        { "delete", L(Yes(), A("")) },
        { "ask", L(U4(8), L(), SecsItem.U4()) },
        { "read", null },
        { "read", L(U4(7), L()) },
        { "read", L(U4(7), A(""), U4(0)) },
        { "read", L(U4(7), L(L(U4(1), A("x"))), U4(0)) },
        { "read", L(U4(7), L(), A("x")) },
    };

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(UnreadableAnswers))]
    public async Task An_answer_that_cannot_be_read_or_is_about_something_else_throws(string what, SecsItem? answer)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await AnsweringAsync(() => answer);
        var host = pair.Host;

        await Assert.ThrowsAsync<SecsException>(async () => await (what switch
        {
            "create" => host.CreateReportAsync(7, [1], cancellationToken: token).AsTask(),
            "link" => host.LinkReportsAsync(Start, [7], cancellationToken: token).AsTask(),
            "unlink" => host.UnlinkReportAsync(Start, 7, cancellationToken: token).AsTask(),
            "trace" => host.CreateTraceAsync(Trace(7), token).AsTask(),
            "delete" => host.DeleteTracesAsync([7], token).AsTask(),
            "ask" => host.RequestTraceReportAsync(7, token).AsTask(),
            _ => (Task)ReadAsync(),
        }));

        async Task<GemReceivedTraceReport> ReadAsync()
        {
            using var reply = await host.RequestTraceReportAsync(7, token);
            return GemHost.ReadTraceReport(reply);
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task What_a_machine_may_leave_out_it_may()
    {
        var token = TestContext.Current.CancellationToken;
        SecsItem? answer = null;
        await using var pair = await AnsweringAsync(() => answer);

        answer = L(SecsItem.U4(), SecsItem.U4());
        Assert.Equal("done", (await pair.Host.CreateReportAsync(7, [1], cancellationToken: token)).ToString());

        answer = L(A("7"), U4(70_000));
        Assert.Equal("refused: 70000", (await pair.Host.CreateReportAsync(7, [1], cancellationToken: token)).ToString());

        // A fault this end cannot read is one all the same.
        answer = L(SecsItem.Boolean(false), L(U4(1), L(A("x"), A("y"), A("z")), L(U4(1), U4(33), A(""))));
        Assert.Equal("refused: unnamed: no code; unnamed: no code z; 1: 33", (await pair.Host.DeleteReportsAsync([1], token)).ToString());

        answer = L(SecsItem.Boolean(false), L());
        Assert.Equal("refused", (await pair.Host.ResetTracesAsync([1], token)).ToString());
    }

    /// <summary>An acknowledgement is one code as well.</summary>
    [Fact(Timeout = 15_000)]
    public async Task Two_codes_are_no_code()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await AnsweringAsync(static () => SecsItem.B(0, 1));

        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.DefineReportsAsync([], token));
    }

    private static async Task<GemPair> AnsweringAsync(Func<SecsItem?> answer)
    {
        var pair = GemPair.Start(traces: true, answerEquipment: transaction => new SecsMessage(transaction.S, (byte)(transaction.F + 1), replyExpected: false)
        {
            Item = transaction.S == 1 ? L(SecsItem.B(0), L()) : answer(),
        });

        await GemPair.WaitUntilAsync(() => pair.HostLink.IsSelected, "the link to be selected");

        return pair;
    }

    [Fact(Timeout = 15_000)]
    public async Task Samples_that_cannot_be_read_raise_nothing()
    {
        var log = new RecordingLogger<GemHost>();
        await using var pair = GemPair.Start(Model, hostLogger: log);
        await pair.OpenAsync();
        List<string> raised = [];
        pair.Host.TraceReportReceived += (_, args) => raised.Add($"{args.DataId} {args} {string.Join('/', args.Samples.Select(Print))}");

        Assert.Equal("", await SendAsync(null));
        Assert.Equal("", await SendAsync(L(U4(1), A("x"), L())));
        Assert.Equal("", await SendAsync(L(U4(1), U4(7), L(), L())));
        Assert.Equal("7", await SendAsync(L(A("x"), U4(7), L())));
        Assert.Equal("7", await SendAsync(L(U4(1), U4(7), A(""))));
        Assert.Equal("7", await SendAsync(L(U4(1), U4(7), L(L(), A("x")))));
        Assert.Equal("7", await SendAsync(L(U4(1), U4(7), L(L(L(U4(5), L()), L(A("x"), L()))))));
        Assert.Empty(raised);
        Assert.Equal(7, log.From(LogLevel.Warning).Count);

        Assert.Equal("7", await SendAsync(L(U4(3), U4(7), L(L(L(U4(5), L(F8(2)))), L()))));
        Assert.Equal(["3 trace 7: 2 sample(s) 5(2)/"], raised);

        async Task<string> SendAsync(SecsItem? body)
        {
            using var primary = new SecsMessage(6, 27, replyExpected: true) { Item = body };
            using var reply = await pair.AskHostAsync(primary);
            return reply.Item!.Count == 0 ? "" : reply.Item.FirstValue<uint>().ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task Null_arguments_throw()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = GemPair.Start(Model);
        var host = pair.Host;

        await Assert.ThrowsAsync<ArgumentNullException>(async () => await host.CreateReportAsync(1, null!, cancellationToken: token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await host.CreateReportAsync(1, [1], null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await host.DeleteReportsAsync(null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await host.LinkReportsAsync(1, null!, cancellationToken: token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await host.LinkReportsAsync(1, [1], null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await host.UnlinkReportAsync(1, 1, null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await host.CreateTraceAsync(null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await host.CreateTraceAsync(new GemReportTrace { Id = 1, ReportIds = null!, Period = default }, token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await host.DeleteTracesAsync(null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await host.ResetTracesAsync(null!, token));
        Assert.Throws<ArgumentNullException>(() => GemHost.ReadTraceReport(null!));
        Assert.Throws<ArgumentNullException>(() => pair.Equipment.Model.LinkReports(1, null!));
        Assert.False(pair.Equipment.Model.DeleteReport(1));
    }

    [Theory]
    [InlineData(1, 1, null)]
    [InlineData(0, 1, "MaxTraceGroupSize must be at least 1.")]
    [InlineData(1, 0.9, "MinTracePeriod must be at least a millisecond, which is the finest a timer has.")]
    public void A_bound_nothing_could_keep_is_refused_on_start(int group, double milliseconds, string? failure)
    {
        var options = new GemOptions { MaxTraceGroupSize = group, MinTracePeriod = TimeSpan.FromMilliseconds(milliseconds) };

        Assert.Equal(failure, new GemOptionsValidator().Validate(null, options).FailureMessage);
    }

    [Fact]
    public void Everything_says_what_it_is()
        => Assert.Equal("trace 1: 1 report(s) every 00:00:01, any number of samples in groups of 1", Trace().ToString());

    private static SecsItem L(params SecsItem[] items) => SecsItem.L(items);

    private static SecsItem A(string text) => SecsItem.A(text);

    private static SecsItem U4(uint number) => SecsItem.U4(number);

    private static SecsItem F8(params double[] numbers) => SecsItem.F8(numbers);

    private static SecsItem Yes() => SecsItem.Boolean(true);
}
