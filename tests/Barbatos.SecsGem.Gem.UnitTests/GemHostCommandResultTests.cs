// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Gem.UnitTests;

/// <summary>
/// S2F42 read whole: the equipment names each parameter it refused, and the host hands every one
/// of them back, where <see cref="GemHost.SendCommandAsync"/> returns the code alone.
/// </summary>
public class GemHostCommandResultTests
{
    private int _runs;

    [Fact(Timeout = 15_000)]
    public async Task A_parameter_the_equipment_refused_comes_back_by_name()
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        // The one refusal a host built on this library can provoke from a machine built on it: the
        // same name twice, which the equipment will not choose between for the handler.
        var result = await pair.Host.SendHostCommandAsync(
            "START",
            [("LOTID", "LOT-1"), ("LOTID", "LOT-2")],
            TestContext.Current.CancellationToken);

        Assert.Equal(GemHostCommandAcknowledgement.InvalidParameter, result.Acknowledgement);
        Assert.False(result.IsAccepted);
        Assert.Equal([new GemCommandParameterFault("LOTID", GemCommandParameterAcknowledgement.IllegalValue)], result.Faults);
        Assert.Equal("InvalidParameter, 1 bad parameter(s)", result.ToString());
        Assert.Equal(0, _runs);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_command_that_ran_has_no_faults_and_is_accepted()
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        var result = await pair.Host.SendHostCommandAsync(
            "START",
            [("LOTID", "LOT-1")],
            TestContext.Current.CancellationToken);

        Assert.Equal(GemHostCommandAcknowledgement.Accepted, result.Acknowledgement);
        Assert.True(result.IsAccepted);
        Assert.Empty(result.Faults);
        Assert.Equal("Accepted", result.ToString());
        Assert.Equal(1, _runs);
    }

    [Fact(Timeout = 15_000)]
    public async Task Every_entry_the_machine_sent_is_kept_in_order_whatever_it_could_not_say()
    {
        var log = new RecordingLogger<GemHost>();

        await using var pair = GemPair.Start(
            Model,
            hostLogger: log,
            answerEquipment: _ => new SecsMessage(2, 42, replyExpected: false)
            {
                Item = SecsItem.L(
                    SecsItem.B(3).Named("HCACK"),
                    SecsItem.L(
                        SecsItem.L(SecsItem.A("SLOT  "), SecsItem.B(3)),
                        SecsItem.L(SecsItem.U4(7u), SecsItem.B(1)),
                        SecsItem.L(SecsItem.A("TEMP"), SecsItem.B(40)),
                        SecsItem.L(SecsItem.A("ZERO"), SecsItem.B(0)),
                        SecsItem.L(SecsItem.A("RECIPE")),
                        SecsItem.L(SecsItem.A("FLOW"), SecsItem.U1(2)),
                        SecsItem.A("BARE"))),
            });

        await pair.OpenAsync();

        var result = await pair.Host.SendHostCommandAsync("START", [], TestContext.Current.CancellationToken);

        // Seven entries sent, seven read. A reserved code, a zero the table does not name and an
        // entry with no code at all each keep their place as Other, where a reader that skipped
        // what it could not read would have handed back three and called the rest fine.
        Assert.Equal(GemHostCommandAcknowledgement.InvalidParameter, result.Acknowledgement);
        Assert.Equal(
            [
                new GemCommandParameterFault("SLOT", GemCommandParameterAcknowledgement.IllegalFormat),
                new GemCommandParameterFault("7", GemCommandParameterAcknowledgement.UnknownName),
                new GemCommandParameterFault("TEMP", GemCommandParameterAcknowledgement.Other),
                new GemCommandParameterFault("ZERO", GemCommandParameterAcknowledgement.Other),
                new GemCommandParameterFault("RECIPE", GemCommandParameterAcknowledgement.Other),
                new GemCommandParameterFault("FLOW", GemCommandParameterAcknowledgement.IllegalValue),
                new GemCommandParameterFault("BARE", GemCommandParameterAcknowledgement.Other),
            ],
            result.Faults);

        // The arriving code survives only in the log, so the log is asserted.
        Assert.Contains(
            log.From(LogLevel.Information),
            message => message.Contains("CPACK 40", StringComparison.Ordinal)
                && message.Contains("TEMP", StringComparison.Ordinal)
                && message.Contains("reserves", StringComparison.Ordinal));
        Assert.Contains(log.From(LogLevel.Information), message => message.Contains("CPACK 0", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_reply_with_no_list_has_no_faults_and_a_reply_with_no_code_is_a_fault_of_the_link()
    {
        await using (var pair = GemPair.Start(
            Model,
            answerEquipment: _ => new SecsMessage(2, 42, replyExpected: false) { Item = SecsItem.L(SecsItem.B(2)) }))
        {
            await pair.OpenAsync();

            var result = await pair.Host.SendHostCommandAsync("START", [], TestContext.Current.CancellationToken);

            Assert.Equal(GemHostCommandAcknowledgement.CannotPerformNow, result.Acknowledgement);
            Assert.Empty(result.Faults);
        }

        await using (var pair = GemPair.Start(
            Model,
            answerEquipment: _ => new SecsMessage(2, 42, replyExpected: false) { Item = SecsItem.L() }))
        {
            await pair.OpenAsync();

            await Assert.ThrowsAsync<SecsException>(async () =>
                await pair.Host.SendHostCommandAsync("START", [], TestContext.Current.CancellationToken));
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task The_code_alone_is_still_the_same_code()
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        var hcack = await pair.Host.SendCommandAsync(
            "START",
            [("LOTID", "LOT-1"), ("LOTID", "LOT-2")],
            TestContext.Current.CancellationToken);

        Assert.Equal(GemHostCommandAcknowledgement.InvalidParameter, hcack);
    }

    private void Model(GemEquipmentModelBuilder builder)
        => builder.AddRemoteCommand("START", (_, _) =>
        {
            _runs++;
            return ValueTask.FromResult(GemHostCommandAcknowledgement.Accepted);
        });
}
