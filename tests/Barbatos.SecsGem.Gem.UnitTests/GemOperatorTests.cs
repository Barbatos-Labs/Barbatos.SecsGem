// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Gem.UnitTests;

/// <summary>What an operator does at the machine, and what the host hears of it.</summary>
public sealed class GemOperatorTests
{
    private const uint Seen = 20;
    private const uint ConstantChanged = 21;
    private const uint ProgramChanged = 22;
    private const uint ConstantVariable = 30;
    private const uint NameVariable = 31;
    private const uint StatusVariable = 32;

    private static void Model(GemEquipmentModelBuilder builder)
        => builder
            .AddMessageRecognitionEvent(Seen)
            .AddConstantChangeEvent(ConstantChanged, ConstantVariable)
            .AddProcessProgramChangeEvent(ProgramChanged, NameVariable, StatusVariable)
            .AddStandardConstant(7, GemStandardConstant.WBitS5)
            .AddStandardConstant(8, GemStandardConstant.WBitS6)
            .AddReport(1, ConstantVariable)
            .AddReport(2, NameVariable, StatusVariable);

    // ----------------------------------------------------------------- a message somebody has read

    [Fact(Timeout = 15_000)]
    public async Task The_host_hears_once_that_its_message_was_read()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = await OpenAsync();
        Assert.Empty(link.Equipment.UnrecognizedMessages);
        Assert.False(await RecognizeAsync(link));

        await ShowAsync(link, 0, "first");
        await ShowAsync(link, 0, "second");
        Assert.Equal<string[]>(["0: second"], Waiting(link));

        var recognizing = RecognizeAsync(link);
        await AssertReportAsync(link, Seen);
        Assert.True(await recognizing);
        Assert.Empty(link.Equipment.UnrecognizedMessages);
        Assert.False(await RecognizeAsync(link));
        await AssertQuietAsync(link);
    }

    [Fact(Timeout = 15_000)]
    public async Task Each_terminal_has_its_own_and_a_broadcast_is_on_all_of_them()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = await OpenAsync(static builder => builder.AddEvent(9, "Other"));
        await ShowAsync(link, 1, "one");
        await ShowAsync(link, 2, "two");
        Assert.Equal<string[]>(["1: one", "2: two"], Waiting(link));

        // Nobody asked for an event here, so there is none. It is seen all the same.
        Assert.False(await RecognizeAsync(link, 1));
        Assert.Equal<string[]>(["2: two"], Waiting(link));
        Assert.False(await RecognizeAsync(link, 1));
        Assert.Equal<string[]>(["2: two"], Waiting(link));

        await BroadcastAsync(link, "all");
        Assert.Equal<string[]>(["*: all"], Waiting(link));
        await ShowAsync(link, 2, "again");
        Assert.Equal<string[]>(["*: all", "2: again"], Waiting(link));
        Assert.False(await RecognizeAsync(link, 1));
        Assert.Equal<string[]>(["2: again"], Waiting(link));
        await BroadcastAsync(link, "more");
        Assert.False(await RecognizeAsync(link, 5));
        Assert.Empty(Waiting(link));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_message_that_was_not_shown_is_not_waiting_and_the_one_before_it_is()
    {
        _ = TestContext.Current.CancellationToken;
        var terminal = new ScriptedTerminal();
        await using var link = await OpenAsync(terminal: terminal);
        await ShowAsync(link, 0, "first");

        terminal.Show = static _ => GemTerminalAcknowledgement.WillNotDisplay;
        await ShowAsync(link, 0, "refused", GemTerminalAcknowledgement.WillNotDisplay);
        Assert.Equal<string[]>(["0: first"], Waiting(link));

        // Somebody presses the button between the two, and has then seen the one that is on the screen.
        terminal.Show = static _ => GemTerminalAcknowledgement.Accepted;
        await ShowAsync(link, 3, "old");
        terminal.Show = _ =>
        {
            terminal.Pressed = link.Equipment.RecognizeMessageAsync(3).AsTask();
            return GemTerminalAcknowledgement.TerminalNotAvailable;
        };
        await ShowAsync(link, 3, "refused", GemTerminalAcknowledgement.TerminalNotAvailable, seenMeanwhile: true);
        Assert.Equal<string[]>(["0: first"], Waiting(link));

        terminal.Show = static _ => throw new InvalidOperationException("no screen");
        using var asked = new SecsMessage(10, 3, replyExpected: false) { Item = SecsItem.L(SecsItem.B(0), SecsItem.A("thrown")) };
        await link.SendDataAsync(asked, 0x7001);
        await AssertQuietAsync(link);
        Assert.Equal<string[]>(["0: first"], Waiting(link));
    }

    [Fact(Timeout = 15_000)]
    public async Task An_operator_who_is_quicker_than_the_answer_has_seen_it()
    {
        _ = TestContext.Current.CancellationToken;
        var terminal = new ScriptedTerminal();
        await using var link = await OpenAsync(terminal: terminal);
        terminal.Show = _ =>
        {
            terminal.Pressed = link.Equipment.RecognizeMessageAsync().AsTask();
            return GemTerminalAcknowledgement.Accepted;
        };

        await ShowAsync(link, 0, "quick", seenMeanwhile: true);
        Assert.True(await terminal.Pressed!);
        Assert.Empty(link.Equipment.UnrecognizedMessages);
    }

    // ----------------------------------------------------------------- a constant

    [Fact(Timeout = 15_000)]
    public async Task The_host_hears_which_constant_an_operator_changed_and_not_of_its_own()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = await OpenAsync();
        using (var before = await link.RequestAsync(new SecsMessage(6, 19) { Item = SecsItem.U4(1) }))
        {
            Assert.Equal(SecsItem.L(SecsItem.U4()), before.Item);
        }

        var reporting = link.Equipment.ReportConstantChangeAsync(7, GemLink.Token).AsTask();
        await AssertReportAsync(link, ConstantChanged, 1, SecsItem.U4(7));
        Assert.True(await reporting);

        using var set = await link.RequestAsync(new SecsMessage(2, 15)
        {
            Item = SecsItem.L(SecsItem.L(SecsItem.U4(8), SecsItem.Boolean(true))),
        });
        Assert.Equal((2, 16, (byte)0), (set.S, set.F, set.Item!.FirstValueOrDefault<byte>()));
        await AssertQuietAsync(link);

        // Asked later, it is still the last one an operator changed.
        using var after = await link.RequestAsync(new SecsMessage(6, 19) { Item = SecsItem.U4(1) });
        Assert.Equal(SecsItem.L(SecsItem.U4(7)), after.Item);

        Assert.Throws<ArgumentException>(() => { _ = link.Equipment.ReportConstantChangeAsync(99, GemLink.Token); });
    }

    // ----------------------------------------------------------------- a process program

    [Theory(Timeout = 15_000)]
    [InlineData(GemProcessProgramChange.Created, 1)]
    [InlineData(GemProcessProgramChange.Edited, 2)]
    [InlineData(GemProcessProgramChange.Deleted, 3)]
    public async Task The_host_hears_which_program_and_what_was_done(GemProcessProgramChange change, byte status)
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = await OpenAsync();
        using (var before = await link.RequestAsync(new SecsMessage(6, 19) { Item = SecsItem.U4(2) }))
        {
            Assert.Equal(SecsItem.L(SecsItem.A(string.Empty), SecsItem.U1()), before.Item);
        }

        var reporting = link.Equipment.ReportProcessProgramChangeAsync("ETCH-1", change, GemLink.Token).AsTask();
        await AssertReportAsync(link, ProgramChanged, 2, SecsItem.A("ETCH-1"), SecsItem.U1(status));
        Assert.True(await reporting);

        Assert.Throws<ArgumentNullException>(() => { _ = link.Equipment.ReportProcessProgramChangeAsync(null!, change, GemLink.Token); });
        Assert.Throws<ArgumentOutOfRangeException>(() => { _ = link.Equipment.ReportProcessProgramChangeAsync("ETCH-1", (GemProcessProgramChange)4, GemLink.Token); });
    }

    [Fact(Timeout = 15_000)]
    public async Task Two_changes_at_once_are_two_reports_and_each_is_about_its_own()
    {
        _ = TestContext.Current.CancellationToken;

        // The first report is half built when the second change is made, by the variable in between.
        GemEquipment? equipment = null;
        Task? second = null;
        await using var link = await OpenAsync(
            builder => builder
                .AddProcessProgramChangeEvent(ProgramChanged, NameVariable, StatusVariable)
                .AddStatusVariable(1, "Between", () =>
                {
                    if (second is null)
                    {
                        second = Task.CompletedTask;
                        second = Task.Run(() => equipment!.ReportProcessProgramChangeAsync("B", GemProcessProgramChange.Deleted, GemLink.Token).AsTask());
                        SpinWait.SpinUntil(() => equipment!.Model.Variables[NameVariable].Read().GetString() != "A" || second.IsCompleted, 200);
                    }

                    return SecsItem.U1(0);
                })
                .AddReport(2, 1, NameVariable, StatusVariable));
        equipment = link.Equipment;

        var first = Task.Run(() => link.Equipment.ReportProcessProgramChangeAsync("A", GemProcessProgramChange.Created, GemLink.Token).AsTask(), GemLink.Token);
        List<(string Name, byte Status)> heard = [];

        for (var i = 0; i < 2; i++)
        {
            using var report = await link.ReceiveAsync();
            var values = report.Item![2][0][1];
            heard.Add((values[1].GetString(), values[2].FirstValueOrDefault<byte>()));
        }

        await first;
        await second!;
        Assert.Equal<(string, byte)[]>([("A", 1), ("B", 3)], [.. heard.Order()]);

        // And the last one is the one that is there to be asked for.
        Assert.Equal("B", link.Equipment.Model.Variables[NameVariable].Read().GetString());
    }

    [Fact(Timeout = 15_000)]
    public async Task What_is_not_reported_is_remembered_and_what_the_host_missed_is_held()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = await OpenAsync(spool: new GemInMemorySpool());
        using (var disabled = await link.RequestAsync(new SecsMessage(2, 37)
        {
            Item = SecsItem.L(SecsItem.Boolean(false), SecsItem.L(SecsItem.U4(ProgramChanged))),
        }))
        {
            Assert.Equal((byte)0, disabled.Item!.FirstValueOrDefault<byte>());
        }

        Assert.False(await link.Equipment.ReportProcessProgramChangeAsync("ETCH-1", GemProcessProgramChange.Edited, GemLink.Token));
        Assert.Equal("ETCH-1", link.Equipment.Model.Variables[NameVariable].Read().GetString());

        await link.DeselectAsync();
        await GemLink.WaitUntilAsync(() => link.Equipment.SpoolState == GemSpoolState.Active, "the spool");
        Assert.False(await link.Equipment.ReportProcessProgramChangeAsync("ETCH-2", GemProcessProgramChange.Edited, GemLink.Token));
        Assert.False(await link.Equipment.ReportConstantChangeAsync(7, GemLink.Token));
        Assert.Equal(1, link.Equipment.SpoolCountActual);
    }

    // ----------------------------------------------------------------- declaring them

    [Fact]
    public void The_events_are_ordinary_ones_that_say_what_they_are_about()
    {
        var builder = new GemEquipmentModelBuilder();
        Model(builder);
        var model = builder.Build();

        Assert.Equal((Seen, ConstantChanged, ProgramChanged), (model.MessageRecognitionEvent, model.ConstantChangeEvent, model.ProcessProgramChangeEvent));
        Assert.Equal(("MessageRecognition", "OperatorECChange", "PPChange"), (model.Events[Seen].Name, model.Events[ConstantChanged].Name, model.Events[ProgramChanged].Name));
        Assert.Equal<uint[]>([ConstantVariable], [.. model.Events[ConstantChanged].VariableIds]);
        Assert.Equal<uint[]>([NameVariable, StatusVariable], [.. model.Events[ProgramChanged].VariableIds]);
        Assert.Equal(
            ("ECIDChange", "PPChangeName", "PPChangeStatus"),
            (model.Variables[ConstantVariable].Name, model.Variables[NameVariable].Name, model.Variables[StatusVariable].Name));
        Assert.All(model.Variables.Values, static variable => Assert.Equal(GemVariableKind.Data, variable.Kind));

        Assert.Throws<InvalidOperationException>(() => builder.AddMessageRecognitionEvent(50));
        Assert.Throws<InvalidOperationException>(() => builder.AddConstantChangeEvent(50, 60));
        Assert.Throws<InvalidOperationException>(() => builder.AddProcessProgramChangeEvent(50, 60, 61));

        var none = new GemEquipmentModelBuilder().Build();
        Assert.True(none is { MessageRecognitionEvent: null, ConstantChangeEvent: null, ProcessProgramChangeEvent: null });

        var quiet = new GemEquipmentModelBuilder()
            .AddMessageRecognitionEvent(1, enabledByDefault: false)
            .AddConstantChangeEvent(2, 1, enabledByDefault: false)
            .AddProcessProgramChangeEvent(3, 2, 3, enabledByDefault: false)
            .Build();
        Assert.False(quiet.IsEventEnabled(1) || quiet.IsEventEnabled(2) || quiet.IsEventEnabled(3));
    }

    // ----------------------------------------------------------------- the host, by hand

    /// <summary>A machine on-line, whose events have the reports that are about them.</summary>
    private static async Task<GemLink> OpenAsync(
        Action<GemEquipmentModelBuilder>? model = null,
        IGemTerminal? terminal = null,
        IGemSpool? spool = null)
    {
        var link = GemLink.Start(model ?? Model, terminal: terminal ?? new GemInMemoryTerminal(), spool: spool);
        await link.OpenAsync();
        await LinkAsync(link, ConstantChanged, 1);
        await LinkAsync(link, ProgramChanged, 2);

        return link;
    }

    private static async Task LinkAsync(GemLink link, uint eventId, uint reportId)
    {
        if (!link.Equipment.Model.Events.ContainsKey(eventId))
        {
            return;
        }

        using var linked = await link.RequestAsync(new SecsMessage(2, 35)
        {
            Item = SecsItem.L(SecsItem.U4(1), SecsItem.L(SecsItem.L(SecsItem.U4(eventId), SecsItem.L(SecsItem.U4(reportId))))),
        });
        Assert.Equal((byte)0, linked.Item!.FirstValueOrDefault<byte>());
    }

    private static async Task ShowAsync(
        GemLink link,
        byte terminalId,
        string text,
        GemTerminalAcknowledgement expected = GemTerminalAcknowledgement.Accepted,
        bool seenMeanwhile = false)
    {
        using var shown = new SecsMessage(10, 3) { Item = SecsItem.L(SecsItem.B(terminalId), SecsItem.A(text)) };

        if (!seenMeanwhile)
        {
            using var reply = await link.RequestAsync(shown);
            Assert.Equal((10, 4, (byte)expected), (reply.S, reply.F, reply.Item!.FirstValueOrDefault<byte>()));
            return;
        }

        // The event and the answer go out in either order.
        await link.SendDataAsync(shown, 0x6001);
        List<(byte S, byte F)> heard = [];

        for (var i = 0; i < 2; i++)
        {
            using var frame = await link.ReceiveAsync();
            heard.Add((frame.S, frame.F));
        }

        Assert.Equal<(byte, byte)[]>([(6, 11), (10, 4)], [.. heard.Order()]);
    }

    private static async Task BroadcastAsync(GemLink link, string text)
    {
        using var reply = await link.RequestAsync(new SecsMessage(10, 9) { Item = SecsItem.A(text) });
        Assert.Equal((10, 10, (byte)0), (reply.S, reply.F, reply.Item!.FirstValueOrDefault<byte>()));
    }

    private static Task<bool> RecognizeAsync(GemLink link, byte terminalId = 0)
        => link.Equipment.RecognizeMessageAsync(terminalId, GemLink.Token).AsTask();

    private static string[] Waiting(GemLink link)
        => [.. link.Equipment.UnrecognizedMessages.Select(static one => $"{(one.IsBroadcast ? "*" : one.TerminalId)}: {one.Lines[0]}")];

    private static async Task AssertReportAsync(GemLink link, uint eventId, uint? reportId = null, params SecsItem[] values)
    {
        using var report = await link.ReceiveAsync();
        Assert.Equal((6, 11, eventId), (report.S, report.F, report.Item![1].FirstValueOrDefault<uint>()));
        Assert.Equal(reportId is { } id ? SecsItem.L(SecsItem.L(SecsItem.U4(id), SecsItem.L(values))) : SecsItem.L(), report.Item[2]);
    }

    /// <summary>The next thing the machine sends is the answer to this, so it had sent nothing else.</summary>
    private static async Task AssertQuietAsync(GemLink link)
    {
        using var answer = await link.RequestAsync(new SecsMessage(1, 1));
        Assert.Equal((1, 2), (answer.S, answer.F));
    }

    private sealed class ScriptedTerminal : IGemTerminal
    {
        public Func<GemTerminalMessage, GemTerminalAcknowledgement> Show { get; set; } = static _ => GemTerminalAcknowledgement.Accepted;

        public Task<bool>? Pressed { get; set; }

        public ValueTask<GemTerminalAcknowledgement> DisplayAsync(GemTerminalMessage message, CancellationToken cancellationToken)
            => ValueTask.FromResult(Show(message));
    }
}
