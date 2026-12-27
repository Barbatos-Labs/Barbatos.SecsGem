// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;

namespace Barbatos.SecsGem.Gem.UnitTests;

/// <summary>An event whose report says what the event is about, and not what the machine is at.</summary>
public sealed class GemEventValueTests
{
    private const uint Arrived = 40;
    private const uint Other = 41;
    private const uint Level = 1;
    private const uint CarrierId = 10;
    private const uint Unlinked = 11;
    private const uint Missing = 99;

    private static void Model(GemEquipmentModelBuilder builder)
        => builder
            .AddStatusVariable(Level, "Level", static () => SecsItem.U4(5))
            .AddDataVariable(CarrierId, "CarrierID")
            .AddDataVariable(Unlinked, "Unlinked", units: "mm")
            .AddReport(1, Level, CarrierId)
            .AddReport(2, CarrierId)
            .AddEvent(Arrived, "Arrived")
            .AddEvent(Other, "Other");

    [Theory(Timeout = 15_000)]
    [InlineData(GemEventReportForm.EventReport)]
    [InlineData(GemEventReportForm.AnnotatedEventReport)]
    [InlineData(GemEventReportForm.DiscreteVariables)]
    public async Task The_value_that_came_with_the_event_is_in_its_report(GemEventReportForm form)
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Model, options =>
        {
            options.EventReportsExpectReply = false;
            options.EventReportForm = form;
        });

        await link.OpenAsync();
        await LinkAsync(link);
        Assert.True(await link.Equipment.TriggerEventAsync(Arrived, Carrier("FOUP-1"), GemLink.Token));

        using var report = await link.ReadAsync();
        Assert.Equal((6, (byte)form), (report.Data!.S, report.Data.F));

        // Both reports have the variable, and what nobody gave a value for is read as ever.
        var reports = report.Data.Item![2];
        Assert.Equal(2, reports.Count);
        Assert.Equal(5u, Value(reports[0], 0).FirstValueOrDefault<uint>());
        Assert.Equal("FOUP-1", Value(reports[0], 1).GetString());
        Assert.Equal("FOUP-1", Value(reports[1], 0).GetString());

        SecsItem Value(SecsItem one, int at) => form is GemEventReportForm.EventReport ? one[1][at] : one[1][at][1];
    }

    [Fact(Timeout = 15_000)]
    public async Task A_value_goes_before_what_the_variable_reads()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Model, static options => options.EventReportsExpectReply = false);

        await link.OpenAsync();
        await LinkAsync(link);
        Assert.True(await link.Equipment.TriggerEventAsync(
            Arrived,
            new Dictionary<uint, Func<SecsItem>> { [Level] = static () => SecsItem.U4(77) },
            GemLink.Token));

        using var report = await link.ReadAsync();
        var values = report.Data!.Item![2][0][1];
        Assert.Equal(77u, values[0].FirstValueOrDefault<uint>());

        // Nothing came for the carrier, and it reads as a variable that has no value.
        Assert.Equal(SecsItem.L(), values[1]);

        // It was for that one event.
        Assert.True(await link.Equipment.TriggerEventAsync(Arrived, GemLink.Token));
        using var next = await link.ReadAsync();
        Assert.Equal(5u, next.Data!.Item![2][0][1][0].FirstValueOrDefault<uint>());
    }

    [Fact(Timeout = 15_000)]
    public async Task Two_events_at_once_have_each_their_own()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Model, static options => options.EventReportsExpectReply = false);

        await link.OpenAsync();
        await LinkAsync(link);

        string[] carriers = [.. Enumerable.Range(1, 20).Select(static one => $"FOUP-{one}")];
        await Task.WhenAll(carriers.Select(one => Task.Run(
            () => link.Equipment.TriggerEventAsync(Arrived, Carrier(one), GemLink.Token).AsTask())));

        List<string> told = [];

        foreach (var _ in carriers)
        {
            using var report = await link.ReadAsync();
            told.Add(report.Data!.Item![2][1][1][0].GetString());
        }

        Assert.Equal(carriers.Order(), told.Order());
    }

    [Fact(Timeout = 15_000)]
    public async Task Only_what_the_host_asked_for_is_read()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Model, static options => options.EventReportsExpectReply = false);
        ConcurrentQueue<uint> read = new();
        var values = new Dictionary<uint, Func<SecsItem>>
        {
            [CarrierId] = () => Note(CarrierId),
            [Unlinked] = () => Note(Unlinked),
        };

        // Nobody is there to tell, and then somebody who has linked nothing to it.
        Assert.False(await link.Equipment.TriggerEventAsync(Arrived, values, GemLink.Token));
        await link.OpenAsync();
        await LinkAsync(link);
        Assert.True(await link.Equipment.TriggerEventAsync(Other, values, GemLink.Token));
        using var bare = await link.ReadAsync();
        Assert.Equal(0, bare.Data!.Item![2].Count);
        Assert.Empty(read);

        // One for each report it is in.
        Assert.True(await link.Equipment.TriggerEventAsync(Arrived, values, GemLink.Token));
        using var report = await link.ReadAsync();
        Assert.Equal<uint[]>([CarrierId, CarrierId], [.. read]);

        SecsItem Note(uint variableId)
        {
            read.Enqueue(variableId);

            return SecsItem.A("FOUP-1");
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task A_report_that_is_held_has_it()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(
            Model,
            static options => options.EventReportsExpectReply = false,
            spool: new GemInMemorySpool());

        await link.OpenAsync();
        await LinkAsync(link);
        await link.DeselectAsync();
        await GemLink.WaitUntilAsync(() => !link.Equipment.IsCommunicating, "the link to end");

        var carrier = "FOUP-1";
        Assert.False(await link.Equipment.TriggerEventAsync(
            Arrived,
            new Dictionary<uint, Func<SecsItem>> { [CarrierId] = () => SecsItem.A(carrier) },
            GemLink.Token));
        carrier = "FOUP-2";
        Assert.Equal(1, link.Equipment.SpoolCountActual);

        await link.OpenAsync();
        using var reply = await link.RequestAsync(new SecsMessage(6, 23) { Item = SecsItem.U1((byte)GemSpooledDataRequest.Transmit) });
        using var report = await link.ReadAsync();
        Assert.Equal("FOUP-1", report.Data!.Item![2][1][1][0].GetString());
        Assert.Equal("FOUP-2", carrier);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_variable_the_machine_does_not_have_is_found_without_a_host()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Model);
        List<uint> heard = [];
        link.Equipment.EventOccurred += (_, happened) => heard.Add(happened.EventId);

        var wrong = await Assert.ThrowsAsync<ArgumentException>(() => link.Equipment.TriggerEventAsync(
            Arrived,
            new Dictionary<uint, Func<SecsItem>> { [CarrierId] = static () => SecsItem.A("FOUP-1"), [Missing] = static () => SecsItem.U4(1) },
            GemLink.Token).AsTask());
        Assert.Equal("values", wrong.ParamName);
        Assert.Contains("99", wrong.Message, StringComparison.Ordinal);
        await Assert.ThrowsAsync<ArgumentNullException>(() => link.Equipment.TriggerEventAsync(Arrived, null!, GemLink.Token).AsTask());
        Assert.Empty(heard);

        // And the event happens to the machine as any other does.
        Assert.False(await link.Equipment.TriggerEventAsync(Arrived, Carrier("FOUP-1"), GemLink.Token));
        Assert.Equal<uint[]>([Arrived], [.. heard]);
    }

    [Fact(Timeout = 15_000)]
    public async Task Outside_its_event_it_is_a_variable_with_no_value()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Model, static options => options.EventReportsExpectReply = false);

        await link.OpenAsync();
        await LinkAsync(link);
        Assert.True(await link.Equipment.TriggerEventAsync(Arrived, Carrier("FOUP-1"), GemLink.Token));
        using var report = await link.ReadAsync();

        using var asked = await link.RequestAsync(new SecsMessage(6, 15) { Item = SecsItem.U4(Arrived) });
        Assert.Equal(SecsItem.L(), asked.Item![2][1][1][0]);

        // A host can still be told that there is one, and in what units.
        var known = link.Equipment.Model.Variables[Unlinked];
        Assert.Equal(("Unlinked", "mm", GemVariableKind.Data), (known.Name, known.Units, known.Kind));
    }

    private static Dictionary<uint, Func<SecsItem>> Carrier(string carrierId)
        => new() { [CarrierId] = () => SecsItem.A(carrierId) };

    private static async Task LinkAsync(GemLink link)
    {
        using var reply = await link.RequestAsync(new SecsMessage(2, 35)
        {
            Item = SecsItem.L(SecsItem.U4(1), SecsItem.L(
                SecsItem.L(SecsItem.U4(Arrived), SecsItem.L(SecsItem.U4(1), SecsItem.U4(2))))),
        });
        Assert.Equal((byte)0, reply.Item!.FirstValueOrDefault<byte>());
    }
}
