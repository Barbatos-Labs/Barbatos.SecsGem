// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;
using Barbatos.SecsGem.Objects;
using Microsoft.Extensions.Logging;
using static Barbatos.SecsGem.Material.UnitTests.MaterialPair;

namespace Barbatos.SecsGem.Material.UnitTests;

/// <summary>What two machines say to each other during a transfer, S4F27 to S4F41.</summary>
public sealed class MaterialTransferPartnerTests
{
    [Fact(Timeout = 15_000)]
    public async Task A_machine_that_is_ready_says_what_it_is_ready_for()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await OpenAsync();
        ConcurrentQueue<MaterialTransferReadyEventArgs> ready = new();
        pair.OtherPartner.PartnerReady += (_, e) => ready.Enqueue(e);

        await pair.MachinePartner.ReportReadyAsync("ETCH-1", Movements.One(7), cancellationToken: token);
        await pair.MachinePartner.ReportReadyAsync("ETCH-1", Movements.One(8), SecsItem.L(SecsItem.U4(1)), token);
        await WaitUntilAsync(() => ready.Count == 2, "both to be ready");

        var first = ready.First();
        var transfer = first.Transfer;
        Assert.Equal("ETCH-1", first.EquipmentName);
        Assert.Equal((7u, 21u, "CAR-1", 22u), (transfer.Link, transfer.Port, transfer.ObjectName, transfer.ObjectType));
        Assert.Equal((MaterialTransferRole.Secondary, "AGV-3", 23u), (transfer.Role, transfer.PartnerName, transfer.PartnerPort));
        Assert.Equal((MaterialTransferDirection.Send, MaterialTransferType.Passive, 24u), (transfer.Direction, transfer.Type, transfer.Location));

        // Neither is in the message, so neither is what the sender's own says.
        Assert.Equal((string.Empty, false), (transfer.Recipe, transfer.StartsAutomatically));
        Assert.Equal(8u, ready.Last().Transfer.Link);
    }

    /// <summary>The catalogue cannot hold this one: an entry nobody names fits whatever is there, or is not.</summary>
    [Fact(Timeout = 15_000)]
    public async Task The_entry_nobody_names_is_an_empty_text_or_what_the_application_gives()
    {
        var token = TestContext.Current.CancellationToken;
        ConcurrentQueue<string> eleventh = new();
        await using var pair = await OpenAsync(reply: static () => null, arrived: message =>
        {
            var described = message.Item!.Items[1];
            eleventh.Enqueue($"{described.Count} {described.Items[^1].Format} {described.Items[^1].Count}");
        });

        await pair.MachinePartner.ReportReadyAsync("ETCH-1", Movements.One(7), cancellationToken: token);
        await pair.MachinePartner.ReportReadyAsync("ETCH-1", Movements.One(7), SecsItem.U2(5, 6), token);
        await WaitUntilAsync(() => eleventh.Count == 2, "both to be ready");

        Assert.Equal(["11 ASCII 0", "11 U2 2"], eleventh);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_machine_that_counts_ten_is_read_and_one_that_counts_nine_is_not()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await OpenAsync();
        ConcurrentQueue<string> ready = new();
        pair.MachinePartner.PartnerReady += (_, e) => ready.Enqueue(e.EquipmentName);

        foreach (var (name, count) in ((string, int)[])[("NINE", 9), ("TWELVE", 12), ("TEN", 10), ("ELEVEN", 11)])
        {
            SecsItem[] items =
            [
                SecsItem.U4(1), SecsItem.U4(2), SecsItem.A("CAR"), SecsItem.U4(3), SecsItem.U1(1), SecsItem.A("AGV"),
                SecsItem.U4(4), SecsItem.U1(2), SecsItem.U1(1), SecsItem.U4(5), SecsItem.F8(1), SecsItem.F8(1),
            ];

            await PostAsync(pair.HostLink, 4, 27, SecsItem.L(SecsItem.A(name), SecsItem.L(items[..count])), token);
        }

        await WaitUntilAsync(() => ready.Contains("ELEVEN"), "the last of them");
        Assert.Equal(["TEN", "ELEVEN"], ready);
    }

    [Fact(Timeout = 15_000)]
    public async Task Every_other_message_says_which_handoff_and_only_what_it_has()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await OpenAsync();
        ConcurrentQueue<string> told = new();
        pair.OtherPartner.NoticeReceived += (_, e) => told.Enqueue(Describe(e));

        var machine = pair.MachinePartner;
        ServiceError[] errors = [new ServiceError(17, "stuck")];

        await machine.SendCommandAsync(7, 41, "LOAD", [new MaterialCommandParameter("SPEED", "SLOW")], token);
        await machine.ReportCommandCompleteAsync(7, 41, cancellationToken: token);
        await machine.ReportCommandCompleteAsync(7, 0, errors, token);
        await machine.ReportVerifiedAsync(7, cancellationToken: token);
        await machine.ReportVerifiedAsync(7, errors, token);
        await machine.RequestCancelAsync(7, token);
        await machine.AnswerCancelAsync(7, MaterialTransferCancelAcknowledgement.AlreadyStarted, token);
        await machine.RequestHaltAsync(7, token);
        await machine.AnswerHaltAsync(7, MaterialTransferHaltAcknowledgement.Accepted, token);
        await PostAsync(pair.MachineLink, 4, 37, SecsItem.L(SecsItem.U4(7), SecsItem.U1(200)), token);
        await PostAsync(pair.MachineLink, 4, 41, SecsItem.L(SecsItem.U4(7), SecsItem.U1(200)), token);

        await WaitUntilAsync(() => told.Count == 11, "eleven messages");

        Assert.Equal(
            [
                "Command #7 index 41 LOAD SPEED",
                "CommandComplete #7 index 41 True",
                "CommandComplete #7 index 0 False 17 stuck",
                "Verified #7 True",
                "Verified #7 False 17 stuck",
                "CancelRequest #7",
                "CancelAnswer #7 cancel AlreadyStarted",
                "HaltRequest #7",
                "HaltAnswer #7 halt Accepted",
                "CancelAnswer #7 cancel Other",
                "HaltAnswer #7 halt Other",
            ],
            told);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_message_nobody_could_read_is_logged_and_raises_nothing()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await OpenAsync();
        ConcurrentQueue<string> told = new();
        pair.MachinePartner.PartnerReady += (_, _) => told.Enqueue("ready");
        pair.MachinePartner.NoticeReceived += (_, e) => told.Enqueue(e.ToString());

        (byte Function, SecsItem? Body)[] unreadable =
        [
            (27, null),
            (27, SecsItem.L(SecsItem.A("ETCH-1"), SecsItem.L())),
            (29, SecsItem.L(SecsItem.U4(7), SecsItem.U4(1), SecsItem.A("LOAD"), SecsItem.L(SecsItem.A("SPEED")))),
            (29, SecsItem.L(SecsItem.U4(7), SecsItem.U4(1), SecsItem.U4(1), SecsItem.L())),
            (29, SecsItem.L(SecsItem.U4(7), SecsItem.A("1"), SecsItem.A("LOAD"), SecsItem.L())),
            (31, SecsItem.L(SecsItem.U4(7), SecsItem.U4(1), SecsItem.L(SecsItem.U1(1), SecsItem.L()))),
            (31, SecsItem.L(SecsItem.U4(7), SecsItem.A("1"), Good())),
            (33, SecsItem.L(SecsItem.A("7"), Good())),
            (33, SecsItem.L(SecsItem.U4(7), SecsItem.Boolean(true))),
            (35, null),
            (35, SecsItem.A("7")),
            (37, SecsItem.L(SecsItem.U4(7), SecsItem.A("no"))),
            (37, SecsItem.L(SecsItem.U4(7))),
            (39, SecsItem.L()),
            (41, SecsItem.L(SecsItem.U4(7), SecsItem.U1())),
        ];

        foreach (var (function, body) in unreadable)
        {
            await PostAsync(pair.HostLink, 4, function, body, token);
        }

        await pair.OtherPartner.RequestHaltAsync(9, token);
        await WaitUntilAsync(() => !told.IsEmpty, "the one that can be read");

        Assert.Equal(["HaltRequest #9"], told);
        Assert.Equal(unreadable.Length, pair.PartnerLog.From(LogLevel.Warning).Count(static line => line.Contains("could not read", StringComparison.Ordinal)));
    }

    private static SecsItem Good() => SecsItem.L(SecsItem.Boolean(true), SecsItem.L());

    private static string Describe(MaterialTransferNoticeEventArgs e)
        => string.Join(' ', new[]
        {
            e.ToString(),
            e.Index is { } index ? $"index {index}" : null,
            e.Command,
            string.Join(',', e.Parameters.Select(static one => one.Name)),
            e.IsSuccessful?.ToString(),
            string.Join(',', e.Errors),
            e.CancelAcknowledgement is { } cancel ? $"cancel {cancel}" : null,
            e.HaltAcknowledgement is { } halt ? $"halt {halt}" : null,
        }.Where(static part => !string.IsNullOrEmpty(part)));
}
