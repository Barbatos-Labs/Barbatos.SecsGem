// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Gem.UnitTests;

/// <summary>Stream 7 the other way round: the machine asks, and the host answers from what it keeps.</summary>
public class GemHostProcessProgramTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static GemFormattedProcessProgram Shaped(string id) => new(
        id,
        "BRBTOS-1",
        "0.1.0",
        [new GemProcessProgramCommand(12, [350.5, "RAMP", true])]);

    // ----------------------------------------------------------------- the lot that has just arrived

    [Fact(Timeout = 15_000)]
    public async Task A_machine_asks_which_program_a_lot_needs_and_then_for_the_program()
    {
        var programs = new GemInMemoryProcessProgramStore();
        var matrix = new GemInMemoryProcessMatrix();
        await programs.SaveAsync("ETCH", new byte[] { 1, 2, 3 }, Token);
        await matrix.UpdateAsync([new("ETCH", ["LOT-1"]), new("NOT-KEPT", ["LOT-2"])], Token);

        await using var pair = GemPair.Start(hostPrograms: programs, hostMatrix: matrix);
        await pair.OpenAsync();
        var asked = pair.Equipment.HostProcessPrograms;

        Assert.Equal("ETCH", await asked.FindForMaterialAsync("LOT-1", GemPair.Token));

        var body = await asked.RequestAsync("ETCH", GemPair.Token);
        Assert.Equal<byte[]>([1, 2, 3], body!.Value.ToArray());

        // Or both at once.
        var found = await asked.RequestForMaterialAsync("LOT-1", GemPair.Token);
        Assert.Equal("LOT-1: ETCH, 3 bytes", found?.ToString());
        Assert.Equal<byte[]>([1, 2, 3], found!.Body.ToArray());

        Assert.Equal(
            "ETCH: LOT-1; NOT-KEPT: LOT-2",
            string.Join("; ", await asked.ReadMatrixAsync(GemPair.Token)));

        Assert.Empty(pair.Asked);
        Assert.Empty(pair.Witness.Mismatches);
    }

    [Fact(Timeout = 15_000)]
    public async Task What_the_host_does_not_have_is_null_and_not_an_exception()
    {
        var matrix = new GemInMemoryProcessMatrix();
        await matrix.UpdateAsync([new("NOT-KEPT", ["LOT-2"])], Token);

        await using var pair = GemPair.Start(
            hostPrograms: new GemInMemoryProcessProgramStore(),
            hostFormatted: new GemInMemoryFormattedProcessProgramStore(),
            hostMatrix: matrix);
        await pair.OpenAsync();
        var asked = pair.Equipment.HostProcessPrograms;

        Assert.Null(await asked.FindForMaterialAsync("LOT-9", GemPair.Token));
        Assert.Null(await asked.RequestForMaterialAsync("LOT-9", GemPair.Token));
        Assert.Null(await asked.RequestAsync("NOPE", GemPair.Token));
        Assert.Null(await asked.RequestFormattedAsync("NOPE", GemPair.Token));
        Assert.True(await asked.ReadAvailabilityAsync("NOPE", GemPair.Token) is { UnformattedLength: 0, FormattedLength: 0 });

        // The host knows which program it is and has no such program to send.
        Assert.Equal("NOT-KEPT", await asked.FindForMaterialAsync("LOT-2", GemPair.Token));
        Assert.Null(await asked.RequestForMaterialAsync("LOT-2", GemPair.Token));
    }

    // ----------------------------------------------------------------- the program an operator has edited

    [Fact(Timeout = 15_000)]
    public async Task A_machine_sends_the_host_a_program_to_keep()
    {
        var programs = new GemInMemoryProcessProgramStore();
        var formatted = new GemInMemoryFormattedProcessProgramStore();

        await using var pair = GemPair.Start(hostPrograms: programs, hostFormatted: formatted);
        await pair.OpenAsync();
        var asked = pair.Equipment.HostProcessPrograms;

        Assert.Equal(GemProcessProgramGrant.Ok, await asked.InquireAsync("EDITED", 2, GemPair.Token));
        Assert.Equal(
            GemProcessProgramAcknowledgement.Accepted,
            await asked.SendAsync("EDITED", new byte[] { 7, 8 }, GemPair.Token));
        Assert.Equal(GemProcessProgramGrant.AlreadyHave, await asked.InquireAsync("EDITED", 2, GemPair.Token));
        Assert.Equal(
            GemProcessProgramAcknowledgement.Accepted,
            await asked.SendFormattedAsync(Shaped("SHAPED"), GemPair.Token));

        Assert.Equal<byte[]>([7, 8], (await programs.LoadAsync("EDITED", Token))!.Value.ToArray());

        var kept = await formatted.LoadAsync("SHAPED", Token);
        Assert.Equal((12u, 3), (kept!.Commands[0].Code, kept.Commands[0].Parameters.Count));

        var read = await asked.RequestFormattedAsync("SHAPED", GemPair.Token);
        Assert.Equal(("SHAPED", 1), (read!.Id, read.Commands.Count));

        var held = await asked.ReadAvailabilityAsync("EDITED", GemPair.Token);
        Assert.Equal((2L, 0L), ((long)held.UnformattedLength, (long)held.FormattedLength));

        held = await asked.ReadAvailabilityAsync("SHAPED", GemPair.Token);
        Assert.Equal(0L, (long)held.UnformattedLength);
        Assert.True(held.FormattedLength > 0);

        Assert.Empty(pair.Witness.Mismatches);
    }

    /// <summary>What a machine asks of its host's store is not asked of its own, nor the other way round.</summary>
    [Fact(Timeout = 15_000)]
    public async Task Each_end_answers_from_its_own_store()
    {
        var atTheMachine = new GemInMemoryProcessProgramStore();
        var atTheHost = new GemInMemoryProcessProgramStore();
        await atTheMachine.SaveAsync("ETCH", new byte[] { 1 }, Token);
        await atTheHost.SaveAsync("ETCH", new byte[] { 2, 2 }, Token);

        await using var pair = GemPair.Start(programs: atTheMachine, hostPrograms: atTheHost);
        await pair.OpenAsync();

        Assert.Equal<byte[]>([1], (await pair.Host.RequestProcessProgramAsync("ETCH", GemPair.Token))!.Value.ToArray());
        Assert.Equal<byte[]>(
            [2, 2],
            (await pair.Equipment.HostProcessPrograms.RequestAsync("ETCH", GemPair.Token))!.Value.ToArray());
    }

    // ----------------------------------------------------------------- nobody to ask

    public static TheoryData<string> Questions => ["S7F1", "S7F3", "S7F5", "S7F7", "S7F9", "S7F23", "S7F25", "S7F33", "S7F35"];

    private static Task AskAsync(string question, GemHostProcessPrograms asked) => question switch
    {
        "S7F1" => GemPair.SentAsync(asked.InquireAsync("ETCH", 1, GemPair.Token)),
        "S7F3" => GemPair.SentAsync(asked.SendAsync("ETCH", new byte[] { 1 }, GemPair.Token)),
        "S7F5" => GemPair.SentAsync(asked.RequestAsync("ETCH", GemPair.Token)),
        "S7F7" => GemPair.SentAsync(asked.FindForMaterialAsync("LOT-1", GemPair.Token)),
        "S7F9" => GemPair.SentAsync(asked.ReadMatrixAsync(GemPair.Token)),
        "S7F23" => GemPair.SentAsync(asked.SendFormattedAsync(Shaped("ETCH"), GemPair.Token)),
        "S7F25" => GemPair.SentAsync(asked.RequestFormattedAsync("ETCH", GemPair.Token)),
        "S7F33" => GemPair.SentAsync(asked.ReadAvailabilityAsync("ETCH", GemPair.Token)),
        "S7F35" => GemPair.SentAsync(asked.RequestForMaterialAsync("LOT-1", GemPair.Token)),
        _ => throw new ArgumentOutOfRangeException(nameof(question), question, "No such question."),
    };

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(Questions))]
    public async Task A_host_that_keeps_none_does_not_understand_the_question(string question)
    {
        _ = TestContext.Current.CancellationToken;
        await using var pair = GemPair.Start();
        await pair.OpenAsync();

        // S9F5 is a report and no reply, so the question ends with T3 and as an exception. "No such
        // program" would be a host that looked.
        var asking = AskAsync(question, pair.Equipment.HostProcessPrograms);
        await GemPair.WaitUntilAsync(
            () => pair.Witness.Seen.Any(static one => (one.Stream, one.Function) == (9, 5)),
            "the host to report S9F5");
        pair.Clock.Advance(TimeSpan.FromSeconds(46));

        await Assert.ThrowsAsync<SecsTimeoutException>(() => asking);
    }

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(Questions))]
    public async Task An_off_line_machine_asks_nothing_and_says_so(string question)
    {
        _ = TestContext.Current.CancellationToken;
        await using var pair = GemPair.Start(
            hostPrograms: new GemInMemoryProcessProgramStore(),
            hostFormatted: new GemInMemoryFormattedProcessProgramStore(),
            hostMatrix: new GemInMemoryProcessMatrix());
        await pair.OpenAsync();
        Assert.True(pair.Equipment.GoOffline());

        var thrown = await Assert.ThrowsAsync<SecsException>(
            () => AskAsync(question, pair.Equipment.HostProcessPrograms));

        Assert.Contains($"{question} was not sent", thrown.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(pair.Witness.Seen, static one => one.Stream == 7);

        // On-line again, local as well as remote, it asks.
        foreach (var remote in new[] { false, true })
        {
            Assert.True(pair.Equipment.GoOnline(remote));
            await AskAsync(question, pair.Equipment.HostProcessPrograms);
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task A_machine_with_no_link_says_there_is_no_host_to_ask()
    {
        await using var pair = GemPair.Start(
            gem: static options => options.CommunicationEnabled = false,
            hostPrograms: new GemInMemoryProcessProgramStore());

        await GemPair.WaitUntilAsync(() => pair.EquipmentLink.IsSelected && pair.HostLink.IsSelected, "both ends to be selected");
        _ = TestContext.Current.CancellationToken;

        // Selected, and on-line for all the control state says, and still not communicating.
        var thrown = await Assert.ThrowsAsync<SecsException>(
            () => AskAsync("S7F5", pair.Equipment.HostProcessPrograms));

        Assert.Contains("S7F5 was not sent", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// The control state follows the communication state a moment later, so on-line is not enough.
    /// </summary>
    [Fact(Timeout = 15_000)]
    public async Task A_machine_that_has_just_lost_its_host_asks_nothing_though_it_is_still_on_line()
    {
        await using var pair = GemPair.Start(hostPrograms: new GemInMemoryProcessProgramStore());
        await pair.OpenAsync();
        var equipment = pair.Equipment;
        var asked = new TaskCompletionSource<(GemControlState Control, Exception? Thrown)>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        equipment.CommunicationStateChanged += (_, change) =>
        {
            if (change.Previous == GemCommunicationState.Communicating)
            {
                asked.TrySetResult((
                    equipment.ControlState,
                    Record.ExceptionAsync(async () => await equipment.HostProcessPrograms.RequestAsync("ETCH", GemPair.Token)).Result));
            }
        };

        await pair.HostLink.DeselectAsync(GemPair.Token);
        var (control, thrown) = await asked.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal(GemControlState.OnlineRemote, control);
        Assert.IsType<SecsException>(thrown);
        Assert.Contains("S7F5 was not sent", thrown.Message, StringComparison.Ordinal);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_machine_that_is_disposed_asks_nothing()
    {
        await using var pair = GemPair.Start(hostPrograms: new GemInMemoryProcessProgramStore());
        await pair.OpenAsync();
        _ = TestContext.Current.CancellationToken;
        await pair.Equipment.DisposeAsync();

        await Assert.ThrowsAsync<ObjectDisposedException>(() => AskAsync("S7F5", pair.Equipment.HostProcessPrograms));
    }

    // ----------------------------------------------------------------- what cannot be read

    [Fact(Timeout = 15_000)]
    public async Task A_reply_a_machine_cannot_read_or_that_is_about_something_else_throws()
    {
        SecsItem? answer = null;
        await using var pair = GemPair.Start(
            answerHost: transaction => new SecsMessage(7, (byte)(transaction.F + 1), replyExpected: false) { Item = answer });
        await pair.OpenAsync();
        _ = TestContext.Current.CancellationToken;

        async Task ThrowsAsync(string question, SecsItem? body)
        {
            answer = body;
            await Assert.ThrowsAsync<SecsException>(() => AskAsync(question, pair.Equipment.HostProcessPrograms));
        }

        await ThrowsAsync("S7F1", SecsItem.L());
        await ThrowsAsync("S7F3", null);
        await ThrowsAsync("S7F5", SecsItem.L(SecsItem.A("CLEAN"), SecsItem.B(1)));
        await ThrowsAsync("S7F5", SecsItem.A("ETCH"));
        await ThrowsAsync("S7F7", SecsItem.L(SecsItem.A("ETCH"), SecsItem.A("LOT-2")));
        await ThrowsAsync("S7F9", SecsItem.L(SecsItem.L(SecsItem.A("ETCH"), SecsItem.L(SecsItem.B(1)))));
        await ThrowsAsync("S7F25", SecsItem.L(SecsItem.A("ETCH")));
        await ThrowsAsync("S7F33", SecsItem.L(SecsItem.A("CLEAN"), SecsItem.U4(1), SecsItem.U4(1)));
        await ThrowsAsync("S7F35", SecsItem.L(SecsItem.A("LOT-2"), SecsItem.A("ETCH"), SecsItem.B(1)));

        // A refusal it can read is not one of those, reserved codes included.
        answer = SecsItem.B(3);
        Assert.Equal(
            GemProcessProgramGrant.InvalidId,
            await pair.Equipment.HostProcessPrograms.InquireAsync("ETCH", 1, GemPair.Token));

        answer = SecsItem.B(200);
        Assert.Equal(
            GemProcessProgramGrant.Other,
            await pair.Equipment.HostProcessPrograms.InquireAsync("ETCH", 1, GemPair.Token));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_question_the_host_cannot_read_is_answered_and_changes_nothing()
    {
        var log = new RecordingLogger<GemHost>();
        var programs = new GemInMemoryProcessProgramStore();
        var formatted = new GemInMemoryFormattedProcessProgramStore();
        await programs.SaveAsync("ETCH", new byte[] { 1, 2, 3 }, Token);

        await using var pair = GemPair.Start(
            hostLogger: log,
            hostPrograms: programs,
            hostFormatted: formatted,
            hostMatrix: new GemInMemoryProcessMatrix());
        await pair.OpenAsync();

        async Task<SecsMessage> AnswerAsync(byte function, SecsItem? body)
        {
            using var primary = new SecsMessage(7, function, replyExpected: true) { Item = body };
            var reply = await pair.AskHostAsync(primary);

            Assert.Equal((7, function + 1), (reply.S, reply.F));
            return reply;
        }

        using (var grant = await AnswerAsync(1, SecsItem.A("ETCH")))
        {
            Assert.Equal((byte)GemProcessProgramGrant.InvalidId, grant.Item!.FirstValueOrDefault<byte>());
        }

        foreach (var function in new byte[] { 3, 23 })
        {
            using var refused = await AnswerAsync(function, SecsItem.L(SecsItem.A("ETCH"), SecsItem.A("text")));
            Assert.NotEqual((byte)0, refused.Item!.FirstValueOrDefault<byte>());
        }

        foreach (var function in new byte[] { 5, 7, 25, 33, 35 })
        {
            using var nothing = await AnswerAsync(function, SecsItem.B(1, 2));
            Assert.True(nothing.Item is { IsList: true, Count: 0 });
        }

        Assert.Equal<byte[]>([1, 2, 3], (await programs.LoadAsync("ETCH", Token))!.Value.ToArray());
        Assert.Empty(await formatted.ListAsync(Token));
        Assert.Contains(log.From(LogLevel.Warning), static one => one.Contains("S7F35 did not carry a MID", StringComparison.Ordinal));
        Assert.Contains(log.From(LogLevel.Warning), static one => one.Contains("S7F33 did not carry a PPID", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task What_names_nothing_is_refused_before_anything_is_sent()
    {
        await using var pair = GemPair.Start();
        _ = TestContext.Current.CancellationToken;
        var asked = pair.Equipment.HostProcessPrograms;

        await Assert.ThrowsAsync<ArgumentNullException>(async () => await asked.InquireAsync(null!, 1, GemPair.Token));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await asked.InquireAsync("ETCH", -1, GemPair.Token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await asked.SendAsync(null!, default, GemPair.Token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await asked.RequestAsync(null!, GemPair.Token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await asked.FindForMaterialAsync(null!, GemPair.Token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await asked.RequestForMaterialAsync(null!, GemPair.Token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await asked.SendFormattedAsync(null!, GemPair.Token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await asked.RequestFormattedAsync(null!, GemPair.Token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await asked.ReadAvailabilityAsync(null!, GemPair.Token));
    }

    // ----------------------------------------------------------------- registration

    private static ServiceProvider BuildHost(Action<ISecsGemBuilder> add)
    {
        var services = new ServiceCollection();
        var builder = services
            .AddSecsGem(configure: static link => link.Mode = HsmsConnectionMode.Active)
            .UseInMemoryTransport(isActive: true);
        add(builder);

        return services.BuildServiceProvider();
    }

    private static string Declared(IServiceProvider provider)
    {
        var router = provider.GetRequiredService<ISecsMessageRouter>();

        // S7F27 and S7F29 are what a machine says about a program the host sent it: every host's.
        return string.Join(
            ' ',
            Enumerable.Range(1, 127).Where(one => one is not (27 or 29) && router.TryGetHandler(7, (byte)one, out _)).Select(static one => $"F{one}"));
    }

    [Fact]
    public async Task A_host_declares_only_what_it_was_given()
    {
        await using var none = BuildHost(static builder => builder.AddGemHost());
        await using var programs = BuildHost(static builder => builder.AddGemHost().AddGemHostProcessPrograms());
        await using var formatted = BuildHost(static builder => builder.AddGemHostFormattedProcessPrograms().AddGemHost());
        await using var matrix = BuildHost(static builder => builder.AddGemHost().AddGemHostProcessMatrix());
        await using var all = BuildHost(static builder =>
        {
            for (var time = 0; time < 2; time++)
            {
                builder.AddGemHost().AddGemHostProcessPrograms().AddGemHostFormattedProcessPrograms().AddGemHostProcessMatrix();
            }
        });

        Assert.Equal(string.Empty, Declared(none));
        Assert.Equal("F1 F3 F5 F33", Declared(programs));
        Assert.Equal("F23 F25 F33", Declared(formatted));
        Assert.Equal("F7 F9 F35", Declared(matrix));
        Assert.Equal("F1 F3 F5 F7 F9 F23 F25 F33 F35", Declared(all));
        Assert.NotNull(all.GetRequiredService<GemHost>());
    }

    [Fact]
    public async Task A_host_uses_the_store_it_is_given_and_else_the_one_in_the_container()
    {
        var programs = new GemInMemoryProcessProgramStore();
        var formatted = new GemInMemoryFormattedProcessProgramStore();
        var matrix = new GemInMemoryProcessMatrix();

        await using var given = BuildHost(builder => builder
            .AddGemHost()
            .AddGemHostProcessPrograms(programs)
            .AddGemHostFormattedProcessPrograms(formatted)
            .AddGemHostProcessMatrix(matrix));

        Assert.Same(programs, given.GetRequiredService<IGemProcessProgramStore>());
        Assert.Same(formatted, given.GetRequiredService<IGemFormattedProcessProgramStore>());
        Assert.Same(matrix, given.GetRequiredService<IGemProcessMatrix>());

        await using var found = BuildHost(builder =>
        {
            builder.Services.AddSingleton<IGemProcessProgramStore>(programs);
            builder.AddGemHost().AddGemHostProcessPrograms();
        });

        Assert.Same(programs, found.GetRequiredService<IGemProcessProgramStore>());

        Assert.Throws<ArgumentNullException>(static () => GemServiceCollectionExtensions.AddGemHostProcessPrograms(null!));
        Assert.Throws<ArgumentNullException>(static () => GemServiceCollectionExtensions.AddGemHostFormattedProcessPrograms(null!));
        Assert.Throws<ArgumentNullException>(static () => GemServiceCollectionExtensions.AddGemHostProcessMatrix(null!));
    }

    /// <summary>The registrations over a real link: the container's stores are the ones that answer.</summary>
    [Fact(Timeout = 15_000)]
    public async Task A_registered_host_answers_a_registered_machine()
    {
        var token = TestContext.Current.CancellationToken;
        var (active, passive) = InMemorySecsTransport.CreatePair();

        await using var atTheHost = Register(active, HsmsConnectionMode.Active, static builder => builder
            .AddGemHost()
            .AddGemHostProcessPrograms()
            .AddGemHostFormattedProcessPrograms()
            .AddGemHostProcessMatrix());
        await using var atTheMachine = Register(passive, HsmsConnectionMode.Passive, static builder => builder
            .AddGemEquipment(
                static model => model.AddStatusVariable(1, "A", static () => SecsItem.U4(1u)),
                configure: static options => options.DefaultControlState = GemControlState.OnlineLocal,
                runAsHostedService: false));

        await atTheHost.GetRequiredService<IGemProcessProgramStore>().SaveAsync("ETCH", new byte[] { 5 }, token);
        await atTheHost.GetRequiredService<IGemFormattedProcessProgramStore>().SaveAsync(Shaped("SHAPED"), token);
        await atTheHost.GetRequiredService<IGemProcessMatrix>().UpdateAsync([new("ETCH", ["LOT-1"])], token);

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(token);
        var equipment = atTheMachine.GetRequiredService<GemEquipment>();
        var host = atTheHost.GetRequiredService<GemHost>();
        Task[] running =
        [
            atTheHost.GetRequiredService<HsmsConnection>().RunAsync(stop.Token),
            atTheMachine.GetRequiredService<HsmsConnection>().RunAsync(stop.Token),
            equipment.RunAsync(stop.Token),
        ];

        await GemPair.WaitUntilAsync(() => equipment.IsCommunicating && host.IsCommunicating, "both ends to be communicating");

        var found = await GemPair.SentAsync(equipment.HostProcessPrograms.RequestForMaterialAsync("LOT-1", token));
        Assert.Equal("LOT-1: ETCH, 1 bytes", found?.ToString());
        Assert.NotNull(await GemPair.SentAsync(equipment.HostProcessPrograms.RequestFormattedAsync("SHAPED", token)));

        await stop.CancelAsync();
        await Task.WhenAll(running).ContinueWith(static _ => { }, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
    }

    private static ServiceProvider Register(ISecsTransport transport, HsmsConnectionMode mode, Action<ISecsGemBuilder> add)
    {
        var services = new ServiceCollection();
        services.AddSingleton(transport);
        add(services.AddSecsGem(configure: link => link.Mode = mode));

        return services.BuildServiceProvider();
    }
}
