// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Gem.UnitTests;

/// <summary>
/// S2F19/F20, the reset - the last row of stream 2, driven end to end.
/// </summary>
/// <remarks>
/// <para>
/// It was refused for several chapters as the clearest case in the reference: <c>RSTC</c> is the
/// whole of S2F19 and the reference never defines it, and <c>RIACK</c> is undefined too. What
/// nobody had asked is whether the dictionary writes the two items down under other names, and it
/// does - <c>RIC</c>, a <c>B[1]</c> with no table, and <c>RAC</c>, a <c>U1</c> with OK and Denied,
/// both named by no row. <c>SecsCatalogStream2Tests</c> holds that measurement.
/// </para>
/// <para>
/// A code with no table is then S1F5's <c>SFCD</c> exactly: the machine's own vocabulary, declared
/// in its model, with a refusal for every code it does not declare. What this file drives is the
/// part the reference says nothing about - that an accepted reset is performed <em>after</em> its
/// answer, because a reset that drops the link first loses it.
/// </para>
/// </remarks>
public class GemResetTests
{
    private readonly List<string> _performed = [];
    private readonly List<byte> _decided = [];

    private void Model(GemEquipmentModelBuilder builder)
    {
        GemLink.DefaultModel(builder);

        builder
            .AddReset(new GemReset
            {
                Code = 1,
                Handler = Decide(GemResetAcknowledgement.Ok),
                AfterReply = Perform("power-up"),
            })
            .AddReset(new GemReset
            {
                Code = 2,
                Handler = Decide(GemResetAcknowledgement.Ok),
                AfterReply = Perform("axes"),
                RequiresRemoteControl = false,
            })
            .AddReset(new GemReset
            {
                Code = 3,
                Handler = Decide(GemResetAcknowledgement.Denied),
                AfterReply = Perform("never"),
                RequiresRemoteControl = false,
            })
            .AddReset(new GemReset
            {
                Code = 0,
                Handler = Decide(GemResetAcknowledgement.Ok),
                RequiresRemoteControl = false,
            });
    }

    private GemResetHandler Decide(GemResetAcknowledgement answer)
        => (code, _) =>
        {
            lock (_decided)
            {
                _decided.Add(code);
            }

            return ValueTask.FromResult(answer);
        };

    private Func<byte, CancellationToken, ValueTask> Perform(string what)
        => (_, _) =>
        {
            lock (_performed)
            {
                _performed.Add(what);
            }

            return ValueTask.CompletedTask;
        };

    private string[] Performed()
    {
        lock (_performed)
        {
            return [.. _performed];
        }
    }

    private byte[] Decided()
    {
        lock (_decided)
        {
            return [.. _decided];
        }
    }

    private static SecsMessage Reset(SecsItem code, bool replyExpected = true) => new(2, 19, replyExpected)
    {
        Name = "ResetInitializeSend",
        Item = code,
    };

    // --------------------------------------------------------------- the two ends together

    [Fact(Timeout = 15_000)]
    public async Task A_declared_reset_is_accepted_and_then_performed()
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        Assert.Equal(
            GemResetAcknowledgement.Ok,
            await GemPair.SentAsync(pair.Host.ResetAsync(1, GemPair.Token)));

        await GemPair.WaitUntilAsync(() => Performed().Length > 0, "the reset to be performed");

        Assert.Equal<byte[]>([1], Decided());
        Assert.Equal<string[]>(["power-up"], Performed());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_code_the_machine_does_not_declare_is_denied_and_nothing_runs()
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        // RAC has one refusal code, so "no such reset" is Denied - and no application code is
        // asked anything, which is the half a byte cannot show.
        Assert.Equal(
            GemResetAcknowledgement.Denied,
            await GemPair.SentAsync(pair.Host.ResetAsync(9, GemPair.Token)));

        Assert.Empty(Decided());
        Assert.Empty(Performed());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_handler_that_refuses_is_answered_denied_and_nothing_is_performed()
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        Assert.Equal(
            GemResetAcknowledgement.Denied,
            await GemPair.SentAsync(pair.Host.ResetAsync(3, GemPair.Token)));

        // The handler was asked and said no, so the performing half never ran. A test that only
        // checked the byte would pass against an equipment that performed it anyway.
        Assert.Equal<byte[]>([3], Decided());
        Assert.Empty(Performed());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_reset_that_needs_remote_control_is_denied_off_line_and_one_that_does_not_runs()
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        await GemPair.SentAsync(pair.Host.RequestOfflineAsync(GemPair.Token));

        // Reset 1 takes the default, which is E30's rule for anything that changes what the
        // machine does - and S2F19 being one byte long does not make it safer than S2F41.
        Assert.Equal(
            GemResetAcknowledgement.Denied,
            await GemPair.SentAsync(pair.Host.ResetAsync(1, GemPair.Token)));

        Assert.Empty(Decided());

        // And the flag is what decided it, not the control state on its own: reset 2 arrives over
        // the same message in the same state and runs.
        Assert.Equal(
            GemResetAcknowledgement.Ok,
            await GemPair.SentAsync(pair.Host.ResetAsync(2, GemPair.Token)));

        await GemPair.WaitUntilAsync(() => Performed().Length > 0, "reset 2 to be performed");

        Assert.Equal<byte[]>([2], Decided());
        Assert.Equal<string[]>(["axes"], Performed());
    }

    [Fact(Timeout = 15_000)]
    public async Task Code_zero_is_an_ordinary_code_because_nothing_reserves_it()
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        // RIC has no table, so the builder lets a machine declare zero - the position AddStatusForm
        // takes for SFCD - and a reset with no performing half is still a reset.
        Assert.Equal(
            GemResetAcknowledgement.Ok,
            await GemPair.SentAsync(pair.Host.ResetAsync(0, GemPair.Token)));

        Assert.Equal<byte[]>([0], Decided());
        Assert.Empty(Performed());
    }

    // --------------------------------------------------------------- the order

    [Fact(Timeout = 15_000)]
    public async Task The_reset_is_performed_only_after_its_answer_has_gone_out()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        await using var link = GemLink.Start(builder => builder.AddReset(new GemReset
        {
            Code = 4,
            Handler = (_, _) => ValueTask.FromResult(GemResetAcknowledgement.Ok),

            // Holds until the test lets go. If the equipment performed the reset before answering,
            // the answer below could not arrive until this returned - and nothing releases it until
            // the answer has arrived, so the run would end on the test's timeout instead of passing.
            AfterReply = async (_, token) =>
            {
                started.TrySetResult();
                await release.Task.WaitAsync(token).ConfigureAwait(false);
            },
            RequiresRemoteControl = false,
        }));

        await link.OpenAsync();

        try
        {
            using var reply = await link.RequestAsync(Reset(SecsItem.B(4)));

            Assert.Equal(2, reply.S);
            Assert.Equal(20, reply.F);
            Assert.Equal(SecsItem.U1(0), reply.Item);

            // And it does start, once the answer is out. Bounded on the real clock, because a
            // performing half that never ran is silence rather than a red test.
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5), GemLink.Token);
        }
        finally
        {
            release.TrySetResult();
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task A_host_that_does_not_wait_for_the_answer_still_gets_the_reset()
    {
        await using var link = GemLink.Start(Model);
        await link.OpenAsync();

        // W clear: the host is not waiting, and is entitled to the reset it asked for - the position
        // S6F23 takes for a spool transmit.
        using (var primary = Reset(SecsItem.B(2), replyExpected: false))
        {
            await link.SendDataAsync(primary, 9_000);
        }

        await GemLink.WaitUntilAsync(() => Performed().Length > 0, "the reset to be performed with no reply");

        Assert.Equal<string[]>(["axes"], Performed());
    }

    // --------------------------------------------------------------- the wire

    [Fact(Timeout = 15_000)]
    public async Task The_equipment_reads_the_code_whatever_unsigned_format_it_arrives_in_and_answers_a_U1()
    {
        await using var link = GemLink.Start(Model);
        await link.OpenAsync();

        // RIC's B[1], and then the same code as a number: an item carries its own format, so a host
        // that thinks of the code as one is understood without this end having to choose.
        foreach (var code in new[] { SecsItem.B(2), SecsItem.U1(2), SecsItem.U4(2) })
        {
            using var reply = await link.RequestAsync(Reset(code));

            // RAC's U1, pinned on the wire rather than through this library's own reader, which
            // would read a B just as happily and so could not tell the two apart.
            Assert.Equal(SecsItem.U1(0), reply.Item);
        }

        await GemLink.WaitUntilAsync(() => Performed().Length == 3, "three resets to be performed");
    }

    [Fact(Timeout = 15_000)]
    public async Task A_body_that_is_not_a_code_is_denied_and_the_log_says_so()
    {
        var log = new RecordingLogger<GemEquipment>();

        await using var link = GemLink.Start(Model, logger: log);
        await link.OpenAsync();

        using var reply = await link.RequestAsync(Reset(SecsItem.A("RESET")));

        Assert.Equal(SecsItem.U1(1), reply.Item);
        Assert.Empty(Decided());

        // One refusal code on the wire, so the reason is in the log - matched on the equipment's own
        // words, never on a short number a temporary path could contain.
        await GemLink.WaitUntilAsync(() => log.From(LogLevel.Warning).Count > 0, "the warning");

        Assert.Contains(log.From(LogLevel.Warning), line => line.Contains("did not carry a reset code", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_handler_that_throws_is_denied_and_the_log_says_why()
    {
        var log = new RecordingLogger<GemEquipment>();
        var performed = false;

        await using var link = GemLink.Start(
            builder => builder.AddReset(new GemReset
            {
                Code = 5,
                Handler = (_, _) => throw new InvalidOperationException("the axes are moving"),
                AfterReply = (_, _) =>
                {
                    performed = true;
                    return ValueTask.CompletedTask;
                },
                RequiresRemoteControl = false,
            }),
            logger: log);

        await link.OpenAsync();

        using var reply = await link.RequestAsync(Reset(SecsItem.B(5)));

        // A handler that threw has decided nothing, and refusing leaves the machine where it was.
        Assert.Equal(SecsItem.U1(1), reply.Item);
        Assert.False(performed);

        await GemLink.WaitUntilAsync(() => log.From(LogLevel.Error).Count > 0, "the error");

        Assert.Contains(log.From(LogLevel.Error), line => line.Contains("handler for reset 5 threw", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_reset_that_fails_while_being_performed_is_logged_and_the_host_was_still_told_yes()
    {
        var log = new RecordingLogger<GemEquipment>();

        await using var link = GemLink.Start(
            builder => builder.AddReset(new GemReset
            {
                Code = 6,
                Handler = (_, _) => ValueTask.FromResult(GemResetAcknowledgement.Ok),
                AfterReply = (_, _) => throw new InvalidOperationException("the controller would not restart"),
                RequiresRemoteControl = false,
            }),
            logger: log);

        await link.OpenAsync();

        using var reply = await link.RequestAsync(Reset(SecsItem.B(6)));

        // Yes went out first, and nothing on the wire can take it back - which is the cost of the
        // order, and the reason the failure is logged at error rather than swallowed.
        Assert.Equal(SecsItem.U1(0), reply.Item);

        await GemLink.WaitUntilAsync(() => log.From(LogLevel.Error).Count > 0, "the error");

        Assert.Contains(log.From(LogLevel.Error), line => line.Contains("Reset 6 was accepted and then failed", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task The_host_sends_RICs_B_and_reads_either_format_of_the_answer()
    {
        SecsItem? sent = null;
        var answer = SecsItem.B(0);

        await using var pair = GemPair.Start(
            Model,
            answerEquipment: transaction =>
            {
                if (transaction.Message is not { S: 2, F: 19 })
                {
                    return null;
                }

                // Copied out, because the primary is the transaction's and goes with it.
                sent = SecsItem.Decode(transaction.Message.Item!.ToByteArray());

                return new SecsMessage(2, 20, replyExpected: false) { Item = answer };
            });

        await pair.OpenAsync();

        // A B answer, as a machine reading RIACK off the *ACK family would write it: the zero is
        // what both readings agree on, so it reads as Ok.
        Assert.Equal(
            GemResetAcknowledgement.Ok,
            await GemPair.SentAsync(pair.Host.ResetAsync(7, GemPair.Token)));

        Assert.Equal(SecsItem.B(7), sent);

        // And a code RAC's table does not have. No reserved range, so no member for it - COMMACK's
        // position - and the value comes back as itself, which is never Ok.
        answer = SecsItem.U1(2);

        var outside = await GemPair.SentAsync(pair.Host.ResetAsync(7, GemPair.Token));

        Assert.Equal((GemResetAcknowledgement)2, outside);
        Assert.False(Enum.IsDefined(outside));
    }

    // --------------------------------------------------------------- the builder

    [Fact(Timeout = 15_000)]
    public void A_code_can_be_declared_once_and_a_reset_needs_a_handler()
    {
        var builder = new GemEquipmentModelBuilder()
            .AddReset(new GemReset { Code = 1, Handler = Decide(GemResetAcknowledgement.Ok) });

        Assert.Throws<ArgumentException>(
            () => builder.AddReset(new GemReset { Code = 1, Handler = Decide(GemResetAcknowledgement.Ok) }));

        Assert.Throws<ArgumentException>(() => builder.AddReset(new GemReset { Code = 2, Handler = null! }));

        Assert.Throws<ArgumentNullException>(() => builder.AddReset(null!));

        var model = builder.Build();

        Assert.Equal<byte[]>([1], [.. model.Resets.Keys]);
        Assert.True(model.Resets[1].RequiresRemoteControl);
        Assert.Null(model.Resets[1].AfterReply);
    }
}
