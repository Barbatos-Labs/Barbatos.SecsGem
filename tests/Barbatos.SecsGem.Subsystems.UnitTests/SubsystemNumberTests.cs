// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Subsystems.UnitTests;

/// <summary>
/// Every number in stream 18 is matched - a subsystem, a variable, an event, an alarm, a status -
/// so each is read as itself or the row refuses, where a value no <c>U4</c> holds used to be clamped
/// onto 4294967295 and name a different one.
/// </summary>
public sealed class SubsystemNumberTests
{
    private const ulong JustTooWide = (ulong)uint.MaxValue + 1;

    // ------------------------------------------------------------------ the equipment

    [Theory(Timeout = 15_000)]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(7)]
    public async Task A_subsystem_no_U4_holds_is_refused_and_the_store_is_never_asked(byte function)
    {
        var store = new Watching();

        await using var pair = SubsystemPair.Start(store);
        await pair.OpenAsync();

        using var reply = await pair.HostLink.SendAsync(
            Primary(function, SecsItem.U8(JustTooWide)),
            TestContext.Current.CancellationToken);

        // Clamped, it was subsystem 4294967295 - and the store was asked about that one.
        Assert.Empty(store.Asked);
        AssertRefused(function, reply);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(5)]
    [InlineData(7)]
    public async Task A_variable_no_U4_holds_is_refused_and_the_store_is_never_asked(byte function)
    {
        var store = new Watching();

        await using var pair = SubsystemPair.Start(store);
        await pair.OpenAsync();

        using var reply = await pair.HostLink.SendAsync(
            Primary(function, SecsItem.U4(9u), vid: SecsItem.U8(JustTooWide)),
            TestContext.Current.CancellationToken);

        Assert.Empty(store.Asked);
        AssertRefused(function, reply);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(7)]
    public async Task The_largest_number_a_U4_holds_still_reaches_the_store_as_itself(byte function)
    {
        var store = new Watching();

        await using var pair = SubsystemPair.Start(store);
        await pair.OpenAsync();

        // The boundary, sent wider than it needs to be: a U8 carrying a number a U4 holds is a
        // machine being loose with a format, not a number this end cannot read.
        using var reply = await pair.HostLink.SendAsync(
            Primary(function, SecsItem.U8(uint.MaxValue), vid: SecsItem.U8(uint.MaxValue)),
            TestContext.Current.CancellationToken);

        var (id, vid) = Assert.Single(store.Asked);
        Assert.Equal(SubsystemId.Numbered(uint.MaxValue), id);

        if (function is 5 or 7)
        {
            Assert.Equal(uint.MaxValue, vid);
        }
    }

    // ------------------------------------------------------------------ the host's events

    [Theory(Timeout = 15_000)]
    [InlineData("a subsystem no U4 holds")]
    [InlineData("an event no U4 holds")]
    [InlineData("an event that is text")]
    public async Task An_event_report_this_host_cannot_read_is_answered_Other_and_raised_to_nobody(string shape)
    {
        await using var pair = SubsystemPair.Start();
        await pair.OpenAsync();

        var raised = 0;
        pair.Host.EventReported += (_, _) => raised++;

        using var reply = await pair.EquipmentLink.SendAsync(
            new SecsMessage(18, 11, replyExpected: true)
            {
                Name = "SubsystemEventReportSend",
                Item = SecsItem.L(
                    shape == "a subsystem no U4 holds" ? SecsItem.U8(JustTooWide) : SecsItem.A("CHAMBER-A"),
                    shape switch
                    {
                        "an event no U4 holds" => SecsItem.U8(JustTooWide),
                        "an event that is text" => SecsItem.A("seven"),
                        _ => SecsItem.U4(7u),
                    },
                    SecsItem.A("2026121700000000")),
            },
            TestContext.Current.CancellationToken);

        // Event 4294967295, or event nought, used to be raised and acknowledged as Accepted.
        Assert.Equal((byte)SubsystemAcknowledgement.Other, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Equal(0, raised);
        Assert.Contains(
            pair.HostLog.From(LogLevel.Warning),
            message => message.Contains("S18F11", StringComparison.Ordinal)
                && message.Contains("nothing was raised", StringComparison.Ordinal));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("a subsystem no U4 holds")]
    [InlineData("an alarm no U4 holds")]
    [InlineData("an alarm that is text")]
    public async Task An_alarm_report_this_host_cannot_read_is_answered_Other_and_raised_to_nobody(string shape)
    {
        await using var pair = SubsystemPair.Start();
        await pair.OpenAsync();

        var raised = 0;
        pair.Host.AlarmReported += (_, _) => raised++;

        using var reply = await pair.EquipmentLink.SendAsync(
            new SecsMessage(18, 13, replyExpected: true)
            {
                Name = "SubsystemAlarmReportSend",
                Item = SecsItem.L(
                    shape == "a subsystem no U4 holds" ? SecsItem.U8(JustTooWide) : SecsItem.A("CHAMBER-A"),
                    SecsItem.B(0x81),
                    shape switch
                    {
                        "an alarm no U4 holds" => SecsItem.U8(JustTooWide),
                        "an alarm that is text" => SecsItem.A("nine"),
                        _ => SecsItem.U4(9u),
                    },
                    SecsItem.A("overheat")),
            },
            TestContext.Current.CancellationToken);

        Assert.Equal((byte)SubsystemAcknowledgement.Other, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Equal(0, raised);
        Assert.Contains(
            pair.HostLog.From(LogLevel.Warning),
            message => message.Contains("S18F13", StringComparison.Ordinal)
                && message.Contains("nothing was raised", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task The_largest_event_and_alarm_a_U4_holds_are_raised_as_themselves()
    {
        await using var pair = SubsystemPair.Start();
        await pair.OpenAsync();

        SubsystemEvent? reported = null;
        SubsystemAlarm? alarmed = null;
        pair.Host.EventReported += (_, args) => reported = args.Report;
        pair.Host.AlarmReported += (_, args) => alarmed = args.Alarm;

        using var eventReply = await pair.EquipmentLink.SendAsync(
            new SecsMessage(18, 11, replyExpected: true)
            {
                Item = SecsItem.L(SecsItem.U8(uint.MaxValue), SecsItem.U8(uint.MaxValue), SecsItem.A("t")),
            },
            TestContext.Current.CancellationToken);

        using var alarmReply = await pair.EquipmentLink.SendAsync(
            new SecsMessage(18, 13, replyExpected: true)
            {
                Item = SecsItem.L(SecsItem.A("CHAMBER-A"), SecsItem.B(0x81), SecsItem.U8(uint.MaxValue), SecsItem.A("x")),
            },
            TestContext.Current.CancellationToken);

        Assert.Equal((byte)SubsystemAcknowledgement.Accepted, eventReply.Item!.FirstValueOrDefault<byte>());
        Assert.Equal((byte)SubsystemAcknowledgement.Accepted, alarmReply.Item!.FirstValueOrDefault<byte>());
        Assert.Equal(SubsystemId.Numbered(uint.MaxValue), reported?.Subsystem);
        Assert.Equal(uint.MaxValue, reported?.EventId);
        Assert.Equal(uint.MaxValue, alarmed?.AlarmId);
    }

    // ------------------------------------------------------------------ the host's replies

    [Theory(Timeout = 15_000)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(6)]
    public async Task A_reply_echoing_a_subsystem_no_U4_holds_is_no_answer(byte function)
    {
        await using var pair = SubsystemPair.Start(answerEquipment: _ => new SecsMessage(18, function, replyExpected: false)
        {
            Item = function switch
            {
                2 => SecsItem.L(SecsItem.U8(JustTooWide), SecsItem.B(0), SecsItem.L()),
                4 => SecsItem.L(SecsItem.U8(JustTooWide), SecsItem.A("Idle")),
                _ => SecsItem.L(SecsItem.U8(JustTooWide), SecsItem.U4(1u), SecsItem.A("12")),
            },
        });

        await pair.OpenAsync();

        // Clamped, it was subsystem 4294967295 - which a host that had asked about that one would
        // have taken as its own answer.
        await Assert.ThrowsAsync<SecsException>(() => Ask(pair, function, TestContext.Current.CancellationToken));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_variable_read_back_as_one_no_U4_holds_is_no_answer()
    {
        await using var pair = SubsystemPair.Start(answerEquipment: _ => new SecsMessage(18, 6, replyExpected: false)
        {
            Item = SecsItem.L(SecsItem.U4(9u), SecsItem.U8(JustTooWide), SecsItem.A("12")),
        });

        await pair.OpenAsync();

        await Assert.ThrowsAsync<SecsException>(() => Ask(pair, 6, TestContext.Current.CancellationToken));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("a subsystem no U4 holds")]
    [InlineData("a flat run with a field left over")]
    [InlineData("an entry that is not a list")]
    public async Task A_listing_with_an_entry_this_host_cannot_read_is_no_answer(string shape)
    {
        await using var pair = SubsystemPair.Start(answerEquipment: _ => new SecsMessage(18, 10, replyExpected: false)
        {
            Item = shape switch
            {
                "a subsystem no U4 holds" => SecsItem.L(
                    SecsItem.L(SecsItem.A("A"), SecsItem.A("first"), SecsItem.A("Idle")),
                    SecsItem.L(SecsItem.U8(JustTooWide), SecsItem.A("second"), SecsItem.A("Idle"))),
                "a flat run with a field left over" => SecsItem.L(
                    SecsItem.A("A"), SecsItem.A("first"), SecsItem.A("Idle"), SecsItem.A("B")),
                _ => SecsItem.L(
                    SecsItem.L(SecsItem.A("A"), SecsItem.A("first"), SecsItem.A("Idle")),
                    SecsItem.A("B")),
            },
        });

        await pair.OpenAsync();

        // Each used to be skipped, so a machine listing two subsystems was reported as having one.
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.ListAsync(TestContext.Current.CancellationToken));
    }

    [Fact(Timeout = 15_000)]
    public async Task An_empty_listing_is_still_a_machine_with_no_subsystems()
    {
        await using var pair = SubsystemPair.Start(answerEquipment: _ => new SecsMessage(18, 10, replyExpected: false)
        {
            Item = SecsItem.L(),
        });

        await pair.OpenAsync();

        Assert.Empty(await pair.Host.ListAsync(TestContext.Current.CancellationToken));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("a status no byte holds")]
    [InlineData("a status that is text")]
    [InlineData("a status that is a list")]
    public async Task A_code_condition_whose_status_this_host_cannot_read_is_no_answer(string shape)
    {
        await using var pair = SubsystemPair.Start(answerEquipment: _ => CodeCondition(shape switch
        {
            "a status no byte holds" => SecsItem.U2(256),
            "a status that is text" => SecsItem.A("7"),
            _ => SecsItem.L(),
        }));

        await pair.OpenAsync();

        // STATUS is a U1 with no table, a code the caller compares: 256 used to read as 255 and
        // text as nought, each another status.
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.ReadCodeAsync("T1", TestContext.Current.CancellationToken));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("the largest status a byte holds", (byte)255)]
    [InlineData("a zero-length status", (byte)0)]
    public async Task A_code_condition_status_is_read_as_itself_and_an_empty_one_as_none(string shape, byte expected)
    {
        await using var pair = SubsystemPair.Start(answerEquipment: _ => CodeCondition(
            shape == "a zero-length status" ? SecsItem.U1(Array.Empty<byte>()) : SecsItem.U2(255)));

        await pair.OpenAsync();

        var condition = await pair.Host.ReadCodeAsync("T1", TestContext.Current.CancellationToken);

        Assert.Equal(expected, condition.Status);
    }

    // ------------------------------------------------------------------ the pieces

    private static SecsMessage CodeCondition(SecsItem status) => new(18, 16, replyExpected: false)
    {
        Item = SecsItem.L(
            SecsItem.A("T1"),
            SecsItem.B(0),
            SecsItem.A("MID-1"),
            status,
            SecsItem.A("OK")),
    };

    private static SecsMessage Primary(byte function, SecsItem ssid, SecsItem? vid = null) => new(18, function, replyExpected: true)
    {
        Item = function switch
        {
            1 => SecsItem.L(ssid, SecsItem.A("PUMP"), SecsItem.L()),
            3 => ssid,
            5 => SecsItem.L(ssid, vid ?? SecsItem.U4(1u)),
            _ => SecsItem.L(ssid, vid ?? SecsItem.U4(1u), SecsItem.A("12")),
        },
    };

    private static void AssertRefused(byte function, SecsMessage reply)
    {
        switch (function)
        {
            case 1:
                Assert.Equal((byte)SubsystemCommandAcknowledgement.InvalidParameter, reply.Item![1].FirstValueOrDefault<byte>());
                break;
            case 3:
            case 5:
                // S18F4 and S18F6 have nowhere to put a refusal, so the answer is an empty body.
                Assert.Equal(0, reply.Item!.Count);
                break;
            default:
                Assert.Equal((byte)SubsystemAcknowledgement.UnknownVariable, reply.Item![^1].FirstValueOrDefault<byte>());
                break;
        }
    }

    private static async Task Ask(SubsystemPair pair, byte function, CancellationToken token)
    {
        var id = SubsystemId.Numbered(9);

        switch (function)
        {
            case 2:
                await pair.Host.CommandAsync(new SubsystemCommand { Subsystem = id, Command = "PUMP" }, token);
                break;
            case 4:
                await pair.Host.StatusAsync(id, token);
                break;
            default:
                await pair.Host.ReadAsync(id, 1, token);
                break;
        }
    }

    /// <summary>A store that records which subsystem and variable it was asked about, and answers yes.</summary>
    private sealed class Watching : ISubsystemStore
    {
        public List<(SubsystemId Id, uint VariableId)> Asked { get; } = [];

        public ValueTask<SubsystemCommandResult> CommandAsync(SubsystemCommand command, CancellationToken cancellationToken)
        {
            Asked.Add((command.Subsystem, 0));

            return ValueTask.FromResult(new SubsystemCommandResult
            {
                Subsystem = command.Subsystem,
                Acknowledgement = SubsystemCommandAcknowledgement.Accepted,
            });
        }

        public ValueTask<string?> StatusAsync(SubsystemId id, CancellationToken cancellationToken)
        {
            Asked.Add((id, 0));
            return ValueTask.FromResult<string?>("Idle");
        }

        public ValueTask<string?> ReadAsync(SubsystemId id, uint variableId, CancellationToken cancellationToken)
        {
            Asked.Add((id, variableId));
            return ValueTask.FromResult<string?>("12");
        }

        public ValueTask<SubsystemAcknowledgement> WriteAsync(SubsystemVariable variable, CancellationToken cancellationToken)
        {
            Asked.Add((variable.Subsystem, variable.VariableId));
            return ValueTask.FromResult(SubsystemAcknowledgement.Accepted);
        }

        public ValueTask<IReadOnlyList<Subsystem>> ListAsync(CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<Subsystem>>([]);

        public ValueTask<SubsystemCodeCondition?> ReadCodeAsync(string targetId, CancellationToken cancellationToken)
            => ValueTask.FromResult<SubsystemCodeCondition?>(null);
    }
}
