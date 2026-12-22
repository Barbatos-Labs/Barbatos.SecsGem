// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;
using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.Logging;
using static Barbatos.SecsGem.Material.UnitTests.MaterialPair;

namespace Barbatos.SecsGem.Material.UnitTests;

/// <summary>The handshake at a port, S4F1 to S4F18, from both ends.</summary>
public sealed class MaterialHandoffTests
{
    [Fact(Timeout = 15_000)]
    public async Task Either_end_may_offer_and_either_may_ask()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await OpenAsync();

        foreach (var (asking, answering) in ((MaterialHandoff, MaterialHandoff)[])[(pair.HostHandoff, pair.MachineHandoff), (pair.MachineHandoff, pair.HostHandoff)])
        {
            List<string> told = [];
            answering.HandoffReported += (_, e) => told.Add(e.ToString());

            // Nobody has made room, so the answer is no.
            Assert.Equal(MaterialSendAcknowledgement.InvalidPort, await asking.OfferAsync(0, "LOT-1", token));
            Assert.Equal(MaterialReceiveAcknowledgement.InvalidPort, await asking.RequestMaterialAsync(0, "LOT-1", token));

            answering.AnswerOffer = static (port, material) => (port, material) == (2, "LOT-7") ? MaterialSendAcknowledgement.Accepted : MaterialSendAcknowledgement.PortOccupied;
            answering.AnswerRequest = static (port, material) => (port, material) == (2, string.Empty) ? MaterialReceiveAcknowledgement.Accepted : MaterialReceiveAcknowledgement.PortNotOccupied;

            Assert.Equal(MaterialSendAcknowledgement.Accepted, await asking.OfferAsync(2, "LOT-7", token));
            Assert.Equal(MaterialSendAcknowledgement.PortOccupied, await asking.OfferAsync(3, "LOT-7", token));
            Assert.Equal(MaterialReceiveAcknowledgement.Accepted, await asking.RequestMaterialAsync(2, string.Empty, token));
            Assert.Equal(MaterialReceiveAcknowledgement.PortNotOccupied, await asking.RequestMaterialAsync(3, string.Empty, token));

            Assert.Equal(
                [
                    "ReadyToSend port 0 (LOT-1)",
                    "RequestToReceive port 0 (LOT-1)",
                    "ReadyToSend port 2 (LOT-7)",
                    "ReadyToSend port 3 (LOT-7)",
                    "RequestToReceive port 2",
                    "RequestToReceive port 3",
                ],
                told);
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task Seven_steps_are_told_and_have_no_answer()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await OpenAsync();
        ConcurrentQueue<MaterialHandoffStep> told = new();
        pair.MachineHandoff.HandoffReported += (_, e) => told.Enqueue(e.Step);

        MaterialHandoffStep[] steps =
        [
            MaterialHandoffStep.SendMaterial,
            MaterialHandoffStep.HandshakeComplete,
            MaterialHandoffStep.NotReadyToSend,
            MaterialHandoffStep.StuckInSender,
            MaterialHandoffStep.StuckInReceiver,
            MaterialHandoffStep.SendIncompleteTimeout,
            MaterialHandoffStep.MaterialReceived,
        ];

        foreach (var step in steps)
        {
            await pair.HostHandoff.ReportAsync(step, 1, "LOT-1", token);
        }

        await WaitUntilAsync(() => told.Count == steps.Length, "seven steps");
        Assert.Equal(steps, told);
        Assert.DoesNotContain(pair.Witness.Seen, static one => one.Function % 2 == 0);

        foreach (var step in (MaterialHandoffStep[])[MaterialHandoffStep.ReadyToSend, MaterialHandoffStep.RequestToReceive, 0, (MaterialHandoffStep)19])
        {
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await pair.HostHandoff.ReportAsync(step, 1, "LOT-1", token));
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task A_step_nobody_could_read_raises_nothing_and_agrees_to_nothing()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await OpenAsync();
        ConcurrentQueue<string> told = new();
        pair.MachineHandoff.HandoffReported += (_, e) => told.Enqueue(e.ToString());
        pair.MachineHandoff.AnswerOffer = static (_, _) => MaterialSendAcknowledgement.Accepted;
        pair.MachineHandoff.AnswerRequest = static (_, _) => MaterialReceiveAcknowledgement.Accepted;

        foreach (var function in (byte[])[1, 17])
        {
            foreach (var body in (SecsItem?[])[null, SecsItem.L(SecsItem.A("one"), SecsItem.A("LOT")), SecsItem.L(SecsItem.U1(1), SecsItem.U4(7))])
            {
                using var reply = await AskAsync(pair.HostLink, 4, function, body, token);
                Assert.Equal(1, reply.Item!.FirstValueOrDefault<byte>());
            }
        }

        await PostAsync(pair.HostLink, 4, 15, SecsItem.L(SecsItem.U2(256), SecsItem.A("LOT")), token);
        await PostAsync(pair.HostLink, 4, 15, SecsItem.L(SecsItem.B(1), SecsItem.A("LOT")), token);
        await WaitUntilAsync(() => !told.IsEmpty, "the one that can be read");

        Assert.Equal(["MaterialReceived port 1 (LOT)"], told);
        Assert.Equal(7, pair.HandoffLog.From(LogLevel.Warning).Count(static line => line.Contains("could not read", StringComparison.Ordinal)));
    }

    /// <summary>A step that asks for a reply it does not have is told, and not answered with somebody else's code.</summary>
    [Fact(Timeout = 15_000)]
    public async Task A_step_with_no_answer_is_not_answered_when_somebody_waits_for_one()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await OpenAsync();
        ConcurrentQueue<string> told = new();
        pair.MachineHandoff.HandoffReported += (_, e) => told.Enqueue(e.ToString());

        using var gaveUp = CancellationTokenSource.CreateLinkedTokenSource(token);
        var asking = AskAsync(pair.HostLink, 4, 3, SecsItem.L(SecsItem.U1(1), SecsItem.A("LOT")), gaveUp.Token);
        await pair.HostHandoff.ReportAsync(MaterialHandoffStep.HandshakeComplete, 1, "LOT", token);
        await WaitUntilAsync(() => told.Count == 2, "both steps");

        await gaveUp.CancelAsync();
        await Assert.ThrowsAnyAsync<Exception>(async () => await asking);
        Assert.DoesNotContain(pair.Witness.Seen, static one => one.Function == 4);
    }
}
