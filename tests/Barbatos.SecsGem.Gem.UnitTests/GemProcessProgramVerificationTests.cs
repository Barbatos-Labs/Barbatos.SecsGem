// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;
using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Gem.UnitTests;

/// <summary>
/// The part of stream 7 about whether a machine will take a formatted program: what it can do, what
/// a check finds, and in which forms it holds one.
/// </summary>
public class GemProcessProgramVerificationTests
{
    internal static GemProcessCapabilities Capabilities() => new(
        "BRBTOS-1",
        "0.1.0",
        [
            new GemProcessCommandSpecification(
                12,
                "SETPOINT",
                [
                    new GemProcessParameterSpecification("LEVEL", GemProcessParameterKind.Numeric)
                    {
                        IsRequired = true,
                        Default = 20,
                        MaximumCount = 2,
                        LowerLimit = 0,
                        UpperLimit = 400.5,
                        Units = "degC",
                        ResolutionCode = 1,
                        Resolution = 0.5,
                    },
                    new GemProcessParameterSpecification("MODE", GemProcessParameterKind.Text)
                    {
                        Default = "RAMP",
                        MaximumCount = 8,
                        Templates = ["RAMP", "HOLD "],
                    },
                    new GemProcessParameterSpecification("WAIT", GemProcessParameterKind.Boolean) { MaximumCount = 1 },
                ])
            {
                BlockDefinition = -1,
                Before = [300],
                ImmediatelyBefore = [1, 2],
                NotBefore = [3],
                After = [4],
                ImmediatelyAfter = [5],
                NotAfter = [6, 65_535],
            },
            new GemProcessCommandSpecification(300, "END", []),
        ])
    {
        MaximumCommands = 3,
        MaximumBytes = 200,
    };

    private static GemFormattedProcessProgram Program(params GemProcessProgramCommand[] commands)
        => new("RECIPE-7", "BRBTOS-1", "0.1.0", commands);

    private static GemProcessProgramCommand SetPoint(params GemProcessParameter[] parameters) => new(12, parameters);

    // ----------------------------------------------------------------- S7F33 and S7F34

    [Fact(Timeout = 15_000)]
    public async Task A_program_is_available_in_the_forms_it_is_held_in()
    {
        await using var pair = GemPair.Start(
            programs: new GemInMemoryProcessProgramStore(),
            formatted: new GemInMemoryFormattedProcessProgramStore());
        await pair.OpenAsync();
        var host = pair.Host;
        var both = new GemFormattedProcessProgram("BOTH", "BRBTOS-1", "0.1.0", [SetPoint(5)]);

        await host.SendProcessProgramAsync("PLAIN", new byte[] { 1, 2, 3 }, GemPair.Token);
        await host.SendProcessProgramAsync("BOTH", new byte[] { 1, 2 }, GemPair.Token);
        await host.SendFormattedProcessProgramAsync(both, GemPair.Token);

        var plain = await host.ReadProcessProgramAvailabilityAsync("PLAIN", GemPair.Token);
        Assert.Equal(("PLAIN", 3UL, 0UL, true), (plain.ProgramId, plain.UnformattedLength, plain.FormattedLength, plain.IsAvailable));

        // The formatted length is what S7F26 would bring: 4 lists' and items' headers and all.
        using var raw = await pair.AskEquipmentAsync(new SecsMessage(7, 25, replyExpected: true) { Item = SecsItem.A("BOTH") });
        var held = await host.ReadProcessProgramAvailabilityAsync("BOTH", GemPair.Token);
        Assert.Equal((2UL, (ulong)raw.Item!.ToByteArray().Length), (held.UnformattedLength, held.FormattedLength));

        var none = await host.ReadProcessProgramAvailabilityAsync("NOPE", GemPair.Token);
        Assert.Equal(("NOPE", 0UL, 0UL, false), (none.ProgramId, none.UnformattedLength, none.FormattedLength, none.IsAvailable));
        Assert.Equal("NOPE: unformatted 0, formatted 0", none.ToString());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_name_the_machine_cannot_read_is_answered_with_nothing_and_not_with_noughts()
    {
        var log = new RecordingLogger<GemEquipment>();
        await using var link = GemLink.Start(formatted: new GemInMemoryFormattedProcessProgramStore(), logger: log);
        await link.OpenAsync();

        using var reply = await link.RequestAsync(new SecsMessage(7, 33, replyExpected: true) { Item = SecsItem.U4(7u) });

        Assert.Equal(34, reply.F);
        Assert.Equal(SecsItem.L(), reply.Item);
        Assert.Contains(log.From(LogLevel.Warning), static one => one.Contains("S7F33", StringComparison.Ordinal));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("nothing")]
    [InlineData("another program")]
    [InlineData("a length that is a word")]
    [InlineData("an item more")]
    public async Task An_availability_nobody_can_read_is_no_answer(string shape)
    {
        await using var pair = GemPair.Start(
            formatted: new GemInMemoryFormattedProcessProgramStore(),
            answerEquipment: transaction => transaction.Message is not { S: 7, F: 33 }
                ? null
                : new SecsMessage(7, 34, replyExpected: false)
                {
                    Item = shape switch
                    {
                        "nothing" => SecsItem.L(),
                        "another program" => SecsItem.L(SecsItem.A("OTHER"), SecsItem.U4(1u), SecsItem.U4(0u)),
                        "a length that is a word" => SecsItem.L(SecsItem.A("RECIPE-7"), SecsItem.U4(1u), SecsItem.A("long")),
                        _ => SecsItem.L(SecsItem.A("RECIPE-7"), SecsItem.U4(1u), SecsItem.U4(0u), SecsItem.U4(0u)),
                    },
                });
        await pair.OpenAsync();

        var thrown = await Assert.ThrowsAsync<SecsException>(() => GemPair.SentAsync(
            pair.Host.ReadProcessProgramAvailabilityAsync("RECIPE-7", TestContext.Current.CancellationToken)));

        Assert.Contains("S7F34", thrown.Message, StringComparison.Ordinal);
    }

    // ----------------------------------------------------------------- S7F21 and S7F22

    [Fact(Timeout = 15_000)]
    public async Task A_host_reads_what_the_machine_can_do_as_the_machine_said_it()
    {
        await using var pair = GemPair.Start(capabilities: Capabilities());
        await pair.OpenAsync();

        var read = await pair.Host.ReadProcessCapabilitiesAsync(GemPair.Token);

        Assert.Equal(("BRBTOS-1", "0.1.0", 3u, 200u), (read.ModelName, read.SoftwareRevision, read.MaximumCommands, read.MaximumBytes));
        Assert.Equal("BRBTOS-1 0.1.0, 2 commands", read.ToString());
        Assert.Equal("CCODE 300 END (0 parameters)", read.Find(300)!.ToString());
        Assert.Null(read.Find(13));

        var command = read.Find(12)!;
        Assert.Equal(("SETPOINT", false, (sbyte)-1), (command.Name, command.IsRequired, command.BlockDefinition));
        Assert.Equal<ushort[]>([300], [.. command.Before]);
        Assert.Equal<ushort[]>([1, 2], [.. command.ImmediatelyBefore]);
        Assert.Equal<ushort[]>([3], [.. command.NotBefore]);
        Assert.Equal<ushort[]>([4], [.. command.After]);
        Assert.Equal<ushort[]>([5], [.. command.ImmediatelyAfter]);
        Assert.Equal<ushort[]>([6, 65_535], [.. command.NotAfter]);

        var level = command.Parameters[0];
        Assert.Equal(("LEVEL", GemProcessParameterKind.Numeric, true, 2u), (level.Name, level.Kind, level.IsRequired, level.MaximumCount));
        Assert.Equal<GemProcessParameter[]>(
            [20, 0, 400.5, 0.5],
            [level.Default!, level.LowerLimit!, level.UpperLimit!, level.Resolution!]);
        Assert.Equal(("degC", (sbyte)1), (level.Units, level.ResolutionCode));

        var mode = command.Parameters[1];
        Assert.Equal((GemProcessParameterKind.Text, false, 8u), (mode.Kind, mode.IsRequired, mode.MaximumCount));
        Assert.Equal<GemProcessParameter>("RAMP", mode.Default!);
        Assert.Equal<string[]>(["RAMP", "HOLD "], [.. mode.Templates]);

        var wait = command.Parameters[2];
        Assert.Equal((GemProcessParameterKind.Boolean, false, 1u), (wait.Kind, wait.IsRequired, wait.MaximumCount));
        Assert.Null(wait.Default);
    }

    [Fact(Timeout = 15_000)]
    public async Task What_a_parameter_may_be_has_nine_items_or_five_or_four()
    {
        await using var pair = GemPair.Start(capabilities: Capabilities());
        await pair.OpenAsync();

        using var reply = await pair.AskEquipmentAsync(new SecsMessage(7, 21, replyExpected: true));
        var parameters = reply.Item![4][0][10];

        // The catalogue leaves these open, because there are three of them, so this is where the
        // layouts are held against the source.
        Assert.Equal(
            SecsItem.L(
                SecsItem.A("LEVEL"),
                SecsItem.Boolean(true),
                SecsItem.I4(20),
                SecsItem.U4(2u),
                SecsItem.I4(0),
                SecsItem.F8(400.5),
                SecsItem.A("degC"),
                SecsItem.I1(1),
                SecsItem.F8(0.5)),
            parameters[0]);

        Assert.Equal(
            SecsItem.L(
                SecsItem.A("MODE"),
                SecsItem.Boolean(false),
                SecsItem.A("RAMP"),
                SecsItem.U4(8u),
                SecsItem.L(SecsItem.A("RAMP"), SecsItem.A("HOLD "))),
            parameters[1]);

        // A default nobody gave is an item of no values in the parameter's own format.
        Assert.Equal(
            SecsItem.L(SecsItem.A("WAIT"), SecsItem.Boolean(false), SecsItem.Boolean(), SecsItem.U4(1u)),
            parameters[2]);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("nothing")]
    [InlineData("a limit that is a word")]
    [InlineData("a command of ten items")]
    [InlineData("a code no U2 holds")]
    [InlineData("a negative code in a list")]
    [InlineData("a parameter of six items")]
    [InlineData("a flag that is a number")]
    [InlineData("a template that is a number")]
    [InlineData("a block definition no byte holds")]
    [InlineData("two codes")]
    public async Task Capabilities_with_a_part_nobody_can_read_are_no_answer(string shape)
    {
        await using var pair = GemPair.Start(
            capabilities: Capabilities(),
            answerEquipment: transaction => transaction.Message is { S: 7, F: 21 }
                ? new SecsMessage(7, 22, replyExpected: false) { Item = Body(shape) }
                : null);
        await pair.OpenAsync();

        // A command or a parameter left out would look like one the machine does not have.
        var thrown = await Assert.ThrowsAsync<SecsException>(() => GemPair.SentAsync(
            pair.Host.ReadProcessCapabilitiesAsync(TestContext.Current.CancellationToken)));

        Assert.Contains("S7F22", thrown.Message, StringComparison.Ordinal);
    }

    [Fact(Timeout = 15_000)]
    public async Task Capabilities_in_the_other_formats_a_machine_may_use_are_read()
    {
        await using var pair = GemPair.Start(
            capabilities: Capabilities(),
            answerEquipment: transaction => transaction.Message is { S: 7, F: 21 }
                ? new SecsMessage(7, 22, replyExpected: false) { Item = Body("good") }
                : null);
        await pair.OpenAsync();

        var command = Assert.Single((await pair.Host.ReadProcessCapabilitiesAsync(GemPair.Token)).Commands);

        Assert.Equal((12, (sbyte)1), (command.Code, command.BlockDefinition));
        Assert.Equal<ushort[]>([7, 8], [.. command.Before]);
        Assert.Equal<string[]>(["ON", string.Empty], [.. Assert.Single(command.Parameters).Templates]);
    }

    private static SecsItem Body(string shape)
    {
        if (shape == "nothing")
        {
            return SecsItem.L();
        }

        SecsItem[] parameter =
        [
            SecsItem.A("MODE"),
            shape == "a flag that is a number" ? SecsItem.U1(1) : SecsItem.Boolean(true),
            SecsItem.A(string.Empty),
            SecsItem.U1(4),
            SecsItem.L(SecsItem.A("ON"), shape == "a template that is a number" ? SecsItem.U1(1) : SecsItem.A(string.Empty)),
        ];

        if (shape == "a parameter of six items")
        {
            parameter = [.. parameter, SecsItem.A(string.Empty)];
        }

        if (shape == "a limit that is a word")
        {
            parameter =
            [
                .. parameter[..4], SecsItem.A("low"), SecsItem.U4(9u), SecsItem.A("mm"), SecsItem.U1(0), SecsItem.U4(1u),
            ];
        }

        SecsItem[] command =
        [
            shape switch
            {
                "a code no U2 holds" => SecsItem.U4(65_536u),
                "two codes" => SecsItem.U2(12, 13),
                _ => SecsItem.I2(12),
            },
            SecsItem.A("SWITCH"),
            SecsItem.Boolean(false),
            shape == "a block definition no byte holds" ? SecsItem.U1(200) : SecsItem.U1(1),
            shape == "a negative code in a list" ? SecsItem.I2(7, -8) : SecsItem.I2(7, 8),
            SecsItem.U2(),
            SecsItem.U2(),
            SecsItem.U2(),
            SecsItem.U2(),
            SecsItem.U2(),
            SecsItem.L(SecsItem.L(parameter)),
        ];

        return SecsItem.L(
            SecsItem.A("BRBTOS-1"),
            SecsItem.A("0.1.0"),
            SecsItem.U2(3),
            SecsItem.U2(200),
            SecsItem.L(SecsItem.L(shape == "a command of ten items" ? command[..10] : command)));
    }

    [Fact]
    public void A_machine_cannot_describe_one_code_twice()
    {
        var one = new GemProcessCommandSpecification(12, "A", []);

        Assert.Throws<ArgumentException>(() => new GemProcessCapabilities("M", "R", [one, one]));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new GemProcessParameterSpecification("P", (GemProcessParameterKind)3));
    }

    // ----------------------------------------------------------------- S7F31 and S7F27

    [Fact(Timeout = 15_000)]
    public async Task A_host_has_a_program_checked_without_the_machine_keeping_it()
    {
        await using var pair = GemPair.Start(
            formatted: new GemInMemoryFormattedProcessProgramStore(),
            verifier: new GemCapabilityVerifier(Capabilities()));
        await pair.OpenAsync();
        var found = Listen(pair);

        Assert.Equal(
            GemProcessProgramAcknowledgement.Accepted,
            await pair.Host.VerifyProcessProgramAsync(Program(SetPoint(900), new GemProcessProgramCommand(13, [])), GemPair.Token));

        await GemPair.WaitUntilAsync(() => found.Count == 1, "the result of the check");

        var result = found.Single();
        Assert.Equal(("RECIPE-7", false), (result.ProgramId, result.IsAccepted));
        Assert.Equal<string[]>(
            ["InvalidParameter at command 1: LEVEL is 900, more than 400.5", "InvalidCommandCode at command 2: CCODE 13 is not one of this machine's"],
            [.. result.Errors.Select(static one => one.ToString())]);

        Assert.Empty(await pair.Host.ListProcessProgramsAsync(GemPair.Token));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_program_the_machine_stores_is_checked_as_well()
    {
        await using var pair = GemPair.Start(
            formatted: new GemInMemoryFormattedProcessProgramStore(),
            verifier: new GemCapabilityVerifier(Capabilities()));
        await pair.OpenAsync();
        var found = Listen(pair);

        await pair.Host.SendFormattedProcessProgramAsync(Program(SetPoint(20, "RAMP", true)), GemPair.Token);
        await GemPair.WaitUntilAsync(() => found.Count == 1, "the result of the check");

        Assert.True(found.Single().IsAccepted);
        Assert.Empty(found.Single().Errors);
        Assert.Equal<string[]>(["RECIPE-7"], [.. await pair.Host.ListProcessProgramsAsync(GemPair.Token)]);
    }

    [Fact(Timeout = 15_000)]
    public async Task The_result_follows_the_acknowledgement_and_the_link_goes_on_meanwhile()
    {
        var verifier = new HeldVerifier();
        await using var link = GemLink.Start(verifier: verifier);
        await link.OpenAsync();

        using var body = SecsItem.L(SecsItem.A("RECIPE-7"), SecsItem.A("M"), SecsItem.A("R"), SecsItem.L());
        using var accepted = await link.RequestAsync(new SecsMessage(7, 31, replyExpected: true)
        {
            Item = SecsItem.Decode(body.ToByteArray()),
        });

        Assert.Equal(32, accepted.F);
        Assert.Equal((byte)GemProcessProgramAcknowledgement.Accepted, accepted.Item!.FirstValueOrDefault<byte>());

        // The check has not ended, and the machine answers something else.
        using var there = await link.RequestAsync(new SecsMessage(1, 1, replyExpected: true));
        Assert.Equal(2, there.F);

        verifier.Release.SetResult();
        using var result = await link.ReceiveAsync(body: SecsItem.L());

        Assert.Equal((7, 27), (result.S, result.F));
        Assert.Equal("RECIPE-7", result.Item![0].GetString());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_program_nobody_can_read_or_store_is_refused_and_not_checked()
    {
        var verifier = new CountingVerifier();
        await using var pair = GemPair.Start(
            formatted: new GemInMemoryFormattedProcessProgramStore { Capacity = 0 },
            verifier: verifier);
        await pair.OpenAsync();

        using var unreadable = await pair.AskEquipmentAsync(new SecsMessage(7, 31, replyExpected: true) { Item = SecsItem.A("RECIPE-7") });
        Assert.Equal((byte)GemProcessProgramAcknowledgement.LengthError, unreadable.Item!.FirstValueOrDefault<byte>());

        Assert.Equal(
            GemProcessProgramAcknowledgement.PermissionNotGranted,
            await pair.Host.SendFormattedProcessProgramAsync(Program(), GemPair.Token));

        // One that is checked, so that the two above have had their turn.
        await pair.Host.VerifyProcessProgramAsync(Program(), GemPair.Token);
        await GemPair.WaitUntilAsync(() => verifier.Count > 0, "the check of the third");
        Assert.Equal(1, verifier.Count);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_check_that_fails_is_a_result_too()
    {
        await using var pair = GemPair.Start(verifier: new ThrowingVerifier());
        await pair.OpenAsync();
        var found = Listen(pair);

        await pair.Host.VerifyProcessProgramAsync(Program(), GemPair.Token);
        await GemPair.WaitUntilAsync(() => found.Count == 1, "the result of the check");

        // The host was told to expect one, and an empty list would say the program is good.
        Assert.Equal(GemProcessProgramErrorCode.Described, Assert.Single(found.Single().Errors).Code);

        // And the loop that ran it goes on.
        await pair.Host.VerifyProcessProgramAsync(Program(), GemPair.Token);
        await GemPair.WaitUntilAsync(() => found.Count == 2, "the next result");
    }

    [Fact(Timeout = 15_000)]
    public async Task A_result_a_host_can_read_is_raised_and_one_it_cannot_is_confirmed_and_not_raised()
    {
        var log = new RecordingLogger<GemHost>();
        await using var pair = GemPair.Start(hostLogger: log);
        await pair.OpenAsync();
        var found = Listen(pair);

        SecsItem Entry(SecsItem code, SecsItem number) => SecsItem.L(code, number, SecsItem.A("why"));

        SecsItem?[] unreadable =
        [
            null,
            SecsItem.L(SecsItem.A("RECIPE-7")),
            SecsItem.L(SecsItem.U4(7u), SecsItem.L()),
            SecsItem.L(SecsItem.A("RECIPE-7"), SecsItem.L(Entry(SecsItem.A("bad"), SecsItem.U4(1u)))),
            SecsItem.L(SecsItem.A("RECIPE-7"), SecsItem.L(Entry(SecsItem.U1(3), SecsItem.I4(-1)))),
            SecsItem.L(SecsItem.A("RECIPE-7"), SecsItem.L(SecsItem.L(SecsItem.U1(3), SecsItem.U4(1u)))),
        ];

        foreach (var body in unreadable)
        {
            using var confirmed = await pair.AskHostAsync(new SecsMessage(7, 27, replyExpected: true) { Item = body });

            Assert.Equal(28, confirmed.F);
            Assert.Null(confirmed.Item);
        }

        Assert.Empty(found);
        Assert.Equal(unreadable.Length, log.From(LogLevel.Warning).Count(static one => one.Contains("S7F27", StringComparison.Ordinal)));

        using var good = await pair.AskHostAsync(new SecsMessage(7, 27, replyExpected: true)
        {
            Item = SecsItem.L(
                SecsItem.A("RECIPE-7"),
                SecsItem.L(
                    Entry(SecsItem.I1(0), SecsItem.U8(5_000_000_000)),
                    Entry(SecsItem.U1(5), SecsItem.I2(2)),
                    Entry(SecsItem.U1(6), SecsItem.U1(3)),
                    Entry(SecsItem.U1(63), SecsItem.U1(4)))),
        });

        Assert.Null(good.Item);

        var errors = Assert.Single(found).Errors;
        Assert.Equal<(GemProcessProgramErrorCode, ulong)[]>(
            [
                (GemProcessProgramErrorCode.Accepted, 5_000_000_000),
                (GemProcessProgramErrorCode.Described, 2),
                (GemProcessProgramErrorCode.Other, 3),
                (GemProcessProgramErrorCode.Other, 4),
            ],
            [.. errors.Select(static one => (one.Code, one.CommandNumber))]);
        Assert.Contains(log.From(LogLevel.Information), static one => one.Contains("ACKC7A 6,", StringComparison.Ordinal));
    }

    [Fact]
    public void A_program_is_good_when_every_entry_says_so()
    {
        var accepted = new GemProcessProgramError(GemProcessProgramErrorCode.Accepted, 1, string.Empty);
        var other = new GemProcessProgramError(GemProcessProgramErrorCode.Other, 1, string.Empty);

        Assert.True(new GemProcessProgramVerification("A", []).IsAccepted);
        Assert.True(new GemProcessProgramVerification("A", [accepted]).IsAccepted);
        Assert.False(new GemProcessProgramVerification("A", [accepted, other]).IsAccepted);
        Assert.Equal("A: accepted", new GemProcessProgramVerification("A", []).ToString());
        Assert.Equal("A: 2 error(s)", new GemProcessProgramVerification("A", [accepted, other]).ToString());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_result_with_nobody_to_tell_is_not_sent_and_not_kept()
    {
        var spool = new GemInMemorySpool();
        await using var link = GemLink.Start(spool: spool);

        await link.SelectAsync();
        using var denied = await link.EstablishAsync(GemCommunicationAcknowledgement.Denied);
        await GemLink.WaitUntilAsync(
            () => !link.Equipment.IsCommunicating && link.Equipment.IsSpooling,
            "the equipment to be spooling with nobody to talk to");

        Assert.False(await link.Equipment.ReportProcessProgramVerificationAsync(
            new GemProcessProgramVerification("RECIPE-7", []),
            GemLink.Token));
        Assert.Equal(GemProcessProgramGrant.Busy, await link.Equipment.InquireProcessProgramVerificationAsync(1, GemLink.Token));
        Assert.Equal(0, link.Equipment.SpoolCountActual);
    }

    // ----------------------------------------------------------------- S7F29 and S7F30

    [Fact(Timeout = 15_000)]
    public async Task A_host_grants_a_long_result_unless_it_says_otherwise()
    {
        await using var pair = GemPair.Start();
        await pair.OpenAsync();

        Assert.Equal(GemProcessProgramGrant.Ok, await pair.Equipment.InquireProcessProgramVerificationAsync(900, GemPair.Token));

        List<uint> asked = [];
        pair.Host.ProcessProgramVerificationInquired += (_, e) =>
        {
            asked.Add(e.Length);
            e.Grant = GemProcessProgramGrant.NoSpace;
        };

        Assert.Equal(GemProcessProgramGrant.NoSpace, await pair.Equipment.InquireProcessProgramVerificationAsync(uint.MaxValue, GemPair.Token));
        Assert.Equal<uint[]>([uint.MaxValue], [.. asked]);

        // More than any length it can be told about, and no length at all.
        using var past = await pair.AskHostAsync(new SecsMessage(7, 29, replyExpected: true) { Item = SecsItem.U8(4_294_967_296) });
        using var none = await pair.AskHostAsync(new SecsMessage(7, 29, replyExpected: true) { Item = SecsItem.A("long") });

        Assert.Equal((byte)GemProcessProgramGrant.NoSpace, past.Item!.FirstValueOrDefault<byte>());
        Assert.Equal((byte)GemProcessProgramGrant.WillNotAccept, none.Item!.FirstValueOrDefault<byte>());
        Assert.Single(asked);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(5, GemProcessProgramGrant.WillNotAccept)]
    [InlineData(6, GemProcessProgramGrant.Other)]
    [InlineData(63, GemProcessProgramGrant.Other)]
    [InlineData(-1, GemProcessProgramGrant.WillNotAccept)]
    public async Task What_a_host_answers_to_the_inquiry_is_what_the_machine_is_told(int code, GemProcessProgramGrant expected)
    {
        await using var link = GemLink.Start();
        await link.OpenAsync();

        var sent = link.Equipment.InquireProcessProgramVerificationAsync(900, TestContext.Current.CancellationToken).AsTask();
        using var asked = await link.ReceiveAsync(body: code < 0 ? SecsItem.L() : SecsItem.B((byte)code));

        Assert.Equal((7, 29), (asked.S, asked.F));
        Assert.Equal(expected, await sent.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
    }

    // ----------------------------------------------------------------- the check itself

    [Fact]
    public void The_check_finds_everything_the_capabilities_describe()
    {
        Assert.Equal([], Found(Program(SetPoint(20))));
        Assert.Equal([], Found(Program(SetPoint(0, "HOLD ON", false), new GemProcessProgramCommand(300, []))));
        Assert.Equal([], Found(Program(SetPoint(400.5, "RAMP"))));

        Assert.Equal(
            ["1@0 written for X, and this is BRBTOS-1", "2@0 written for Y, and this is 0.1.0"],
            Found(new GemFormattedProcessProgram("P", "X", "Y", [])));
        Assert.Equal(["3@1 CCODE 13 is not one of this machine's"], Found(Program(new GemProcessProgramCommand(13, []))));
        Assert.Equal(
            ["3@1 CCODE 13 is not one of this machine's", "3@2 CCODE 14 is not one of this machine's"],
            Found(Program(new GemProcessProgramCommand(13, []), new GemProcessProgramCommand(14, []))));
        Assert.Equal(["4@1 LEVEL is required and is not there"], Found(Program(SetPoint())));
        Assert.Equal(["4@1 4 parameters, and it takes 3"], Found(Program(SetPoint(20, "RAMP", true, 1))));
        Assert.Equal(["4@1 LEVEL is ASCII, and it is Numeric"], Found(Program(SetPoint("20"))));
        Assert.Equal(["4@1 MODE is Boolean, and it is Text"], Found(Program(SetPoint(20, true))));
        Assert.Equal(["4@1 WAIT is I4, and it is Boolean"], Found(Program(SetPoint(20, "RAMP", 1))));
        Assert.Equal(["4@1 LEVEL is -1, less than 0"], Found(Program(SetPoint(-1))));
        Assert.Equal(["4@1 LEVEL is 401, more than 400.5"], Found(Program(SetPoint(401))));
        Assert.Equal(["4@1 LEVEL is NaN, less than 0"], Found(Program(SetPoint(double.NaN))));
        Assert.Equal(["4@1 LEVEL is 500, more than 400.5"], Found(Program(SetPoint(Several(1, 500)))));
        Assert.Equal(["4@1 LEVEL has 3 values, more than 2"], Found(Program(SetPoint(Several(1, 2, 3)))));
        Assert.Equal(["4@1 MODE is 'HOLD', which matches none of its templates"], Found(Program(SetPoint(20, "HOLD"))));
        Assert.Equal(["4@1 MODE has 9 values, more than 8"], Found(Program(SetPoint(20, "RAMP LONG"))));

        var end = new GemProcessProgramCommand(300, []);
        Assert.Equal([], Found(Program(end, end, end)));
        Assert.Equal(["5@0 4 commands, more than 3"], Found(Program(end, end, end, end)));

        static GemProcessParameter Several(params int[] values)
        {
            using var item = SecsItem.I4(values);
            return GemProcessParameter.From(item);
        }
    }

    [Fact]
    public void A_program_past_the_length_or_without_a_required_command_is_found_too()
    {
        var end = new GemProcessCommandSpecification(300, "END", []) { IsRequired = true };
        var program = Program();
        using var body = SecsItem.L(SecsItem.A("RECIPE-7"), SecsItem.A("BRBTOS-1"), SecsItem.A("0.1.0"), SecsItem.L());
        var length = (uint)body.ToByteArray().Length;

        Assert.Equal(
            [$"5@0 {length} bytes, more than {length - 1}", "5@0 CCODE 300 END is required and is not there"],
            Found(program, new GemProcessCapabilities("BRBTOS-1", "0.1.0", [end]) { MaximumBytes = length - 1 }));
        Assert.Equal(
            ["5@0 CCODE 300 END is required and is not there"],
            Found(program, new GemProcessCapabilities("BRBTOS-1", "0.1.0", [end]) { MaximumBytes = length }));

        // Nought sets no limit.
        Assert.Equal([], Found(Program(new GemProcessProgramCommand(300, [])), new GemProcessCapabilities("BRBTOS-1", "0.1.0", [end])));
    }

    [Fact]
    public void A_text_with_no_templates_may_be_anything()
    {
        var any = new GemProcessParameterSpecification("NOTE", GemProcessParameterKind.Text);
        var capabilities = new GemProcessCapabilities("BRBTOS-1", "0.1.0", [new GemProcessCommandSpecification(12, "NOTE", [any])]);

        Assert.Equal([], Found(Program(SetPoint("hello"), SetPoint(string.Empty)), capabilities));
    }

    [Fact]
    public void A_whole_number_is_compared_exactly()
    {
        // 2^53 and the one after it are the same double.
        var limits = new GemProcessParameterSpecification("N", GemProcessParameterKind.Numeric) { UpperLimit = Wide(9_007_199_254_740_992) };
        var capabilities = new GemProcessCapabilities("BRBTOS-1", "0.1.0", [new GemProcessCommandSpecification(12, "N", [limits])]);

        Assert.Equal([], Found(Program(SetPoint(Wide(9_007_199_254_740_992))), capabilities));
        Assert.Single(Found(Program(SetPoint(Wide(9_007_199_254_740_993))), capabilities));

        static GemProcessParameter Wide(ulong value)
        {
            using var item = SecsItem.U8(value);
            return GemProcessParameter.From(item);
        }
    }

    // ----------------------------------------------------------------- a parameter on its own

    [Fact]
    public void A_parameter_is_its_format_and_its_value()
    {
        GemProcessParameter text = "350", whole = 350, real = 350.0, flag = true, empty = string.Empty;

        Assert.Equal<SecsFormat[]>(
            [SecsFormat.ASCII, SecsFormat.I4, SecsFormat.F8, SecsFormat.Boolean, SecsFormat.ASCII],
            [text.Format, whole.Format, real.Format, flag.Format, empty.Format]);
        Assert.Equal<string?[]>(["350", null, null, null, string.Empty], [text.Text, whole.Text, real.Text, flag.Text, empty.Text]);
        Assert.Equal<double?[]>([null, 350, 350, null, null], [text.Number, whole.Number, real.Number, flag.Number, empty.Number]);
        Assert.Equal<bool?[]>([null, null, null, true, null], [text.Flag, whole.Flag, real.Flag, flag.Flag, empty.Flag]);
        Assert.Equal<string[]>(["350", "I4 350", "F8 350", "Boolean True", string.Empty], [.. new[] { text, whole, real, flag, empty }.Select(static one => one.ToString())]);

        Assert.NotEqual(text, whole);
        Assert.NotEqual(whole, real);
        Assert.Equal<GemProcessParameter>(350, whole);
        Assert.Equal(whole.GetHashCode(), ((GemProcessParameter)350).GetHashCode());

        using var list = SecsItem.L();
        using var binary = SecsItem.B(1);
        Assert.Throws<ArgumentException>(() => GemProcessParameter.From(list));
        Assert.Throws<ArgumentException>(() => GemProcessParameter.From(binary));
        Assert.Throws<ArgumentNullException>(() => (GemProcessParameter)(string)null!);
    }

    [Fact]
    public void A_parameter_keeps_nothing_of_the_message_it_came_in()
    {
        // Longer than 1024 bytes, so that the codec rents the memory, and the pool is used again
        // between the reads.
        var bytes = SecsItem.U1([.. Enumerable.Repeat((byte)7, 4_096)]).ToByteArray();
        var arrived = SecsItem.Decode(bytes);
        var parameter = GemProcessParameter.From(arrived);
        arrived.Dispose();

        for (var i = 0; i < 8; i++)
        {
            using var other = SecsItem.Decode(SecsItem.U1([.. Enumerable.Repeat((byte)9, 4_096)]).ToByteArray());
        }

        using var kept = parameter.ToItem();
        Assert.Equal(bytes, kept.ToByteArray());
    }

    // ----------------------------------------------------------------- registration

    [Fact(Timeout = 15_000)]
    public async Task Describing_what_the_machine_can_do_declares_both_messages_and_the_check_can_be_left_out()
    {
        await using var both = Registered(static builder => builder.AddGemProcessCapabilities(Capabilities()));
        Assert.True(both.GetRequiredService<ISecsMessageRouter>().TryGetHandler(7, 21, out _));
        Assert.True(both.GetRequiredService<ISecsMessageRouter>().TryGetHandler(7, 31, out _));
        Assert.IsType<GemCapabilityVerifier>(both.GetRequiredService<IGemProcessProgramVerifier>());
        Assert.Equal(2, both.GetRequiredService<GemEquipment>().ProcessCapabilities!.Commands.Count);

        await using var described = Registered(static builder => builder.AddGemProcessCapabilities(Capabilities(), verify: false));
        Assert.True(described.GetRequiredService<ISecsMessageRouter>().TryGetHandler(7, 21, out _));
        Assert.False(described.GetRequiredService<ISecsMessageRouter>().TryGetHandler(7, 31, out _));
        Assert.Null(described.GetService<IGemProcessProgramVerifier>());

        // A verifier of its own, registered first, is kept.
        await using var own = Registered(static builder => builder
            .AddGemProcessProgramVerifier<CountingVerifier>()
            .AddGemProcessCapabilities(Capabilities()));
        Assert.IsType<CountingVerifier>(own.GetRequiredService<IGemProcessProgramVerifier>());
        Assert.True(own.GetRequiredService<ISecsMessageRouter>().TryGetHandler(7, 31, out _));
    }

    [Fact(Timeout = 15_000)]
    public async Task Equipment_that_was_registered_checks_a_program()
    {
        await using var provider = Registered(static builder => builder.AddGemProcessCapabilities(Capabilities()));
        await using var link = GemLink.From(provider);
        await link.OpenAsync();

        using var accepted = await link.RequestAsync(new SecsMessage(7, 31, replyExpected: true)
        {
            Item = SecsItem.L(
                SecsItem.A("RECIPE-7"),
                SecsItem.A("BRBTOS-1"),
                SecsItem.A("0.1.0"),
                SecsItem.L(SecsItem.L(SecsItem.U2(13), SecsItem.L()))),
        });

        using var result = await link.ReceiveAsync(body: SecsItem.L());

        Assert.Equal((32, 27), (accepted.F, result.F));
        Assert.Equal((byte)GemProcessProgramErrorCode.InvalidCommandCode, result.Item![1][0][0].FirstValueOrDefault<byte>());
    }

    [Fact(Timeout = 15_000)]
    public async Task Programs_that_arrive_during_a_check_are_checked_after_it_in_order()
    {
        var verifier = new HeldVerifier();
        await using var pair = GemPair.Start(verifier: verifier, formatted: new GemInMemoryFormattedProcessProgramStore());
        await pair.OpenAsync();
        var found = Listen(pair);

        foreach (var id in new[] { "A", "B", "C" })
        {
            await pair.Host.SendFormattedProcessProgramAsync(new GemFormattedProcessProgram(id, "M", "R", []), GemPair.Token);
        }

        verifier.Release.SetResult();
        await GemPair.WaitUntilAsync(() => found.Count == 3, "all three results");

        Assert.Equal<string[]>(["A", "B", "C"], [.. found.Select(static one => one.ProgramId)]);
    }

    private static ServiceProvider Registered(Action<ISecsGemBuilder> add)
    {
        var services = new ServiceCollection();
        var builder = services
            .AddSecsGem(configure: static link => link.Mode = HsmsConnectionMode.Passive)
            .UseInMemoryTransport(isActive: false)
            .AddGemEquipment(static model => model.AddStatusVariable(1, "A", () => SecsItem.U4(1u)), runAsHostedService: false);

        add(builder);

        return services.BuildServiceProvider();
    }

    private static ConcurrentQueue<GemProcessProgramVerification> Listen(GemPair pair)
    {
        ConcurrentQueue<GemProcessProgramVerification> found = new();
        pair.Host.ProcessProgramVerified += (_, e) => found.Enqueue(e.Verification);

        return found;
    }

    private static string[] Found(GemFormattedProcessProgram program, GemProcessCapabilities? capabilities = null)
        => [.. new GemCapabilityVerifier(capabilities ?? Capabilities()).Verify(program).Errors
            .Select(static one => $"{(byte)one.Code}@{one.CommandNumber} {one.Text}")];

    private sealed class HeldVerifier : IGemProcessProgramVerifier
    {
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async ValueTask<GemProcessProgramVerification> VerifyAsync(
            GemFormattedProcessProgram program,
            CancellationToken cancellationToken)
        {
            await Release.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            return new GemProcessProgramVerification(program.Id, []);
        }
    }

    private sealed class ThrowingVerifier : IGemProcessProgramVerifier
    {
        public ValueTask<GemProcessProgramVerification> VerifyAsync(
            GemFormattedProcessProgram program,
            CancellationToken cancellationToken)
            => throw new InvalidOperationException("no");
    }

    private sealed class CountingVerifier : IGemProcessProgramVerifier
    {
        private int _count;

        internal int Count => Volatile.Read(ref _count);

        public ValueTask<GemProcessProgramVerification> VerifyAsync(
            GemFormattedProcessProgram program,
            CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _count);
            return ValueTask.FromResult(new GemProcessProgramVerification(program.Id, []));
        }
    }
}
