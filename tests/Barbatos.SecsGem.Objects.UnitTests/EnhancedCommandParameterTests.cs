// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Objects.UnitTests;

/// <summary>
/// S2F49 read whole at the equipment and S2F50 read whole at the host, and the identifiers on the
/// enhanced rows read as what the host sent or not at all.
/// </summary>
/// <remarks>
/// Chapter 99 made GEM's S2F41 run with what the host sent or not at all, and chapter 100 made the
/// two hosts that read S2F42 and S18F2 keep every entry of the fault list. This package serves the
/// same pair one stream over and had all of both defects: an entry of three items read as its first
/// two, a list <c>CPVAL</c> read as the empty string, an unreadable <c>DATAID</c> read as nought and
/// a wide one clamped - and at the host, a zero-length <c>HCACK</c> read as success.
/// </remarks>
public class EnhancedCommandParameterTests
{
    private const string Chamber = "PM1";

    private static SecsMessage Reply(byte function, SecsItem body)
        => new(2, function, replyExpected: false) { Item = body };

    private static SecsItem Command(SecsItem parameters, SecsItem? dataId = null)
        => SecsItem.L(dataId ?? SecsItem.U4(1), SecsItem.A(Chamber), SecsItem.A("SET"), parameters);

    /// <summary>Sends one S2F49 by hand and reads what came back, and whether the command ran.</summary>
    private static async Task<(byte Hcack, List<(string Name, byte Code)> Faults, EnhancedCommandRequest? Ran)> SendAsync(
        SecsItem body,
        CancellationToken cancellationToken)
    {
        EnhancedCommandRequest? ran = null;

        await using var pair = EnhancedPair.Start(store => store.SetCommand(Chamber, "SET", request =>
        {
            ran = request;
            return EnhancedCommandResult.From(EnhancedCommandAcknowledgement.Accepted);
        }));

        await pair.OpenAsync();

        using var primary = new SecsMessage(2, 49, replyExpected: true) { Item = body };
        using var reply = await pair.HostLink.SendAsync(primary, cancellationToken);

        Assert.Equal(50, reply.F);

        List<(string Name, byte Code)> faults = [];

        foreach (var entry in reply.Item!.Items[1].Items)
        {
            faults.Add((entry.Items[0].GetString(), entry.Items[1].FirstValueOrDefault<byte>()));
        }

        return (reply.Item.Items[0].FirstValueOrDefault<byte>(), faults, ran);
    }

    // ------------------------------------------------- S2F49, at the equipment

    [Theory(Timeout = 15_000)]
    [InlineData("an entry of three items")]
    [InlineData("a value that is a list")]
    [InlineData("a value of several numbers")]
    [InlineData("a name with no value")]
    [InlineData("a flat run ending in a name")]
    [InlineData("a flat run with a list for a value")]
    public async Task A_parameter_this_end_cannot_read_is_named_and_nothing_runs(string shape)
    {
        var parameters = shape switch
        {
            "an entry of three items" => SecsItem.L(SecsItem.L(SecsItem.A("TEMP"), SecsItem.A("450"), SecsItem.A("C"))),
            "a value that is a list" => SecsItem.L(SecsItem.L(SecsItem.A("TEMP"), SecsItem.L(SecsItem.A("450")))),
            "a value of several numbers" => SecsItem.L(SecsItem.L(SecsItem.A("TEMP"), SecsItem.U4(450, 451))),
            "a name with no value" => SecsItem.L(SecsItem.L(SecsItem.A("TEMP"))),
            "a flat run ending in a name" => SecsItem.L(SecsItem.A("RATE"), SecsItem.A("2"), SecsItem.A("TEMP")),
            _ => SecsItem.L(SecsItem.A("TEMP"), SecsItem.L()),
        };

        var (hcack, faults, ran) = await SendAsync(Command(parameters), TestContext.Current.CancellationToken);

        // CPACK 3, "illegal format specified for CPVAL" - the row's own code. The first two shapes
        // are the tolerances HANDOVER named: the three-item entry used to run as its first two, and
        // the list value as the empty string.
        Assert.Equal((byte)EnhancedCommandAcknowledgement.InvalidParameter, hcack);
        Assert.Equal([("TEMP", (byte)EnhancedParameterAcknowledgement.IllegalFormat)], faults);
        Assert.Null(ran);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_numeric_name_is_named_by_its_digits_as_a_name_that_does_not_exist()
    {
        var (hcack, faults, ran) = await SendAsync(Command(SecsItem.L(SecsItem.L(SecsItem.U4(7), SecsItem.A("450")))), TestContext.Current.CancellationToken);

        Assert.Equal((byte)EnhancedCommandAcknowledgement.InvalidParameter, hcack);
        Assert.Equal([("7", (byte)EnhancedParameterAcknowledgement.NameDoesNotExist)], faults);
        Assert.Null(ran);
    }

    [Fact(Timeout = 15_000)]
    public async Task One_bad_parameter_among_good_ones_refuses_the_command_rather_than_running_it_short()
    {
        var (hcack, faults, ran) = await SendAsync(Command(SecsItem.L(
            SecsItem.L(SecsItem.A("GOOD"), SecsItem.A("1")),
            SecsItem.L(SecsItem.A("TEMP"), SecsItem.L()),
            SecsItem.L(SecsItem.A("RATE"), SecsItem.A("2")))), TestContext.Current.CancellationToken);

        Assert.Equal((byte)EnhancedCommandAcknowledgement.InvalidParameter, hcack);
        Assert.Equal([("TEMP", (byte)EnhancedParameterAcknowledgement.IllegalFormat)], faults);
        Assert.Null(ran);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("an empty entry")]
    [InlineData("a bare item among entries")]
    [InlineData("a name that is a list")]
    public async Task A_pair_with_nothing_to_name_it_by_refuses_the_command_with_an_empty_list(string shape)
    {
        var bad = shape switch
        {
            "an empty entry" => SecsItem.L(),
            "a bare item among entries" => SecsItem.A("TEMP"),
            _ => SecsItem.L(SecsItem.L(SecsItem.A("TEMP")), SecsItem.A("450")),
        };

        var (hcack, faults, ran) = await SendAsync(Command(SecsItem.L(SecsItem.L(SecsItem.A("RATE"), SecsItem.A("2")), bad)), TestContext.Current.CancellationToken);

        Assert.Equal((byte)EnhancedCommandAcknowledgement.InvalidParameter, hcack);
        Assert.Empty(faults);
        Assert.Null(ran);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_single_value_of_any_format_and_an_empty_one_are_still_read()
    {
        var (hcack, faults, ran) = await SendAsync(Command(SecsItem.L(
            SecsItem.L(SecsItem.A("TEMP"), SecsItem.U4(450)),
            SecsItem.L(SecsItem.A("NOTE"), SecsItem.U4(Array.Empty<uint>())),
            SecsItem.L(SecsItem.A("PURGE"), SecsItem.Boolean(true)),
            SecsItem.L(SecsItem.A("TEMP"), SecsItem.A("455")))), TestContext.Current.CancellationToken);

        // The tolerances that lose nothing stay: one number is its digits, an empty item is the
        // empty value, and a repeated name is kept twice because the handler gets a list.
        Assert.Equal((byte)EnhancedCommandAcknowledgement.Accepted, hcack);
        Assert.Empty(faults);
        Assert.NotNull(ran);
        Assert.Equal(
            [("TEMP", "450"), ("NOTE", ""), ("PURGE", "True"), ("TEMP", "455")],
            ran.Parameters.Select(parameter => (parameter.Name, parameter.Value)));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("zero-length")]
    [InlineData("a list")]
    [InlineData("wider than a U4")]
    [InlineData("negative")]
    public async Task A_DATAID_this_end_cannot_read_refuses_the_command(string shape)
    {
        var dataId = shape switch
        {
            "zero-length" => SecsItem.U4(Array.Empty<uint>()),
            "a list" => SecsItem.L(),
            "wider than a U4" => SecsItem.U8(4_294_967_296UL),
            _ => SecsItem.I4(-1),
        };

        var (hcack, faults, ran) = await SendAsync(Command(SecsItem.L(), dataId), TestContext.Current.CancellationToken);

        // It used to reach the handler as nought, or as 4294967295 - correlation numbers the host
        // never chose.
        Assert.Equal((byte)EnhancedCommandAcknowledgement.InvalidParameter, hcack);
        Assert.Empty(faults);
        Assert.Null(ran);
    }

    [Fact(Timeout = 15_000)]
    public async Task The_widest_DATAID_a_U4_holds_reaches_the_handler_as_itself()
    {
        var (hcack, _, ran) = await SendAsync(Command(SecsItem.L(), SecsItem.U8(uint.MaxValue)), TestContext.Current.CancellationToken);

        Assert.Equal((byte)EnhancedCommandAcknowledgement.Accepted, hcack);
        Assert.Equal(uint.MaxValue, ran!.DataId);
    }

    // ------------------------------------------------------ S2F50, at the host

    [Fact(Timeout = 15_000)]
    public async Task Every_entry_the_machine_sent_is_kept_in_order_whatever_it_could_not_say()
    {
        var log = new RecordingLogger<EnhancedServicesHost>();

        await using var pair = EnhancedPair.Start(
            answer: _ => Reply(
                50,
                SecsItem.L(
                    SecsItem.B(3),
                    SecsItem.L(
                        SecsItem.L(SecsItem.A("SLOT  "), SecsItem.B(3)),
                        SecsItem.L(SecsItem.U4(7), SecsItem.B(1)),
                        SecsItem.L(SecsItem.A("TEMP"), SecsItem.B(40)),
                        SecsItem.L(SecsItem.A("RATE"), SecsItem.B(Array.Empty<byte>())),
                        SecsItem.L(SecsItem.A("RECIPE")),
                        SecsItem.L(SecsItem.A("FLOW"), SecsItem.U1(2)),
                        SecsItem.L(SecsItem.A("GOOD"), SecsItem.B(0)),
                        SecsItem.L(SecsItem.A("OWN"), SecsItem.B(4)),
                        SecsItem.A("BARE"),
                        SecsItem.L()))),
            hostLogger: log);

        await pair.OpenAsync();

        var result = await pair.Host.CommandAsync(Chamber, "SET", cancellationToken: TestContext.Current.CancellationToken);

        // Ten entries sent, ten kept. A reserved code, a zero-length one and none at all read as
        // Error, never as nought; nought itself is this package's own Accepted.
        Assert.Equal(EnhancedCommandAcknowledgement.InvalidParameter, result.Acknowledgement);
        Assert.Equal(
            [
                ("SLOT", EnhancedParameterAcknowledgement.IllegalFormat),
                ("7", EnhancedParameterAcknowledgement.NameDoesNotExist),
                ("TEMP", EnhancedParameterAcknowledgement.Error),
                ("RATE", EnhancedParameterAcknowledgement.Error),
                ("RECIPE", EnhancedParameterAcknowledgement.Error),
                ("FLOW", EnhancedParameterAcknowledgement.IllegalValue),
                ("GOOD", EnhancedParameterAcknowledgement.Accepted),
                ("OWN", EnhancedParameterAcknowledgement.Error),
                ("BARE", EnhancedParameterAcknowledgement.Error),
                ("", EnhancedParameterAcknowledgement.Error),
            ],
            result.Parameters.Select(parameter => (parameter.Name, parameter.Acknowledgement)));

        // Only the reserved code that arrived is logged; Error itself is a member, and a missing
        // code was never a code.
        var warning = Assert.Single(log.From(LogLevel.Warning));
        Assert.Contains("CPACK 40 for 'TEMP'", warning, StringComparison.Ordinal);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("a zero-length code")]
    [InlineData("a list for a code")]
    [InlineData("text for a code")]
    public async Task An_HCACK_this_end_cannot_read_is_no_answer_and_never_a_success(string shape)
    {
        var code = shape switch
        {
            "a zero-length code" => SecsItem.B(Array.Empty<byte>()),
            "a list for a code" => SecsItem.L(SecsItem.B(0)),
            _ => SecsItem.A("0"),
        };

        await using var pair = EnhancedPair.Start(answer: _ => Reply(50, SecsItem.L(code, SecsItem.L())));
        await pair.OpenAsync();

        // A zero-length HCACK used to read as nought, which is Accepted: a command the machine
        // said nothing about was reported performed.
        await Assert.ThrowsAsync<SecsException>(async () =>
            await pair.Host.CommandAsync(Chamber, "SET", cancellationToken: TestContext.Current.CancellationToken));
    }

    [Theory(Timeout = 15_000)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_reserved_HCACK_has_a_name_and_is_logged_rather_than_being_a_cast(bool bare)
    {
        var log = new RecordingLogger<EnhancedServicesHost>();

        await using var pair = EnhancedPair.Start(
            answer: _ => Reply(50, bare ? SecsItem.B(7) : SecsItem.L(SecsItem.B(40), SecsItem.L())),
            hostLogger: log);

        await pair.OpenAsync();

        var result = await pair.Host.CommandAsync(Chamber, "SET", cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(EnhancedCommandAcknowledgement.Other, result.Acknowledgement);
        Assert.False(result.IsAccepted);
        Assert.Contains(bare ? "HCACK 7" : "HCACK 40", Assert.Single(log.From(LogLevel.Warning)), StringComparison.Ordinal);
    }

    [Fact(Timeout = 15_000)]
    public async Task The_last_named_HCACK_is_still_itself()
    {
        await using var pair = EnhancedPair.Start(answer: _ => Reply(50, SecsItem.L(SecsItem.B(6), SecsItem.L())));
        await pair.OpenAsync();

        var result = await pair.Host.CommandAsync(Chamber, "SET", cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(EnhancedCommandAcknowledgement.NoSuchObject, result.Acknowledgement);
    }

    // ------------------------------------------------- the other identifiers

    [Fact(Timeout = 15_000)]
    public async Task A_report_wider_than_a_U4_is_not_bound_as_report_4294967295()
    {
        await using var pair = EnhancedPair.Start(store => store.AddObject(Chamber));
        await pair.OpenAsync();

        using var primary = new SecsMessage(2, 51, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.U8(4_294_967_296UL), SecsItem.A(Chamber)),
        };

        using var reply = await pair.HostLink.SendAsync(primary, TestContext.Current.CancellationToken);

        Assert.Equal((byte)EnhancedReportAcknowledgement.Denied, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Empty(pair.Provider.Bindings);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_diagnostic_wider_than_a_U4_is_answered_with_no_DATAID_and_no_data()
    {
        await using var pair = EnhancedPair.Start(store => store.SetDiagnostic(Chamber, uint.MaxValue, SecsItem.A("clamped")));
        await pair.OpenAsync();

        using var primary = new SecsMessage(2, 63, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.A(Chamber), SecsItem.U8(4_294_967_296UL)),
        };

        using var reply = await pair.HostLink.SendAsync(primary, TestContext.Current.CancellationToken);

        // It used to be asked as 4294967295 and answered with that diagnostic, echoed as that
        // DATAID. Nought would be no better: a host may well have used it. A zero-length DATAID is
        // E5's answer for an identifier a machine does not have.
        Assert.Equal(SecsFormat.U4, reply.Item!.Items[0].Format);
        Assert.Equal(0, reply.Item.Items[0].Count);
        Assert.True(reply.Item.Items[1].IsList);
        Assert.Equal(0, reply.Item.Items[1].Count);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("zero-length")]
    [InlineData("wider than a U4")]
    public async Task A_DATAID_echo_this_end_cannot_read_is_said_and_the_data_still_handed_over(string shape)
    {
        var log = new RecordingLogger<EnhancedServicesHost>();

        await using var pair = EnhancedPair.Start(
            answer: _ => Reply(
                64,
                SecsItem.L(
                    shape == "zero-length" ? SecsItem.U4(Array.Empty<uint>()) : SecsItem.U8(4_294_967_296UL),
                    SecsItem.A("something"))),
            hostLogger: log);

        await pair.OpenAsync();

        var text = string.Empty;

        // Asked as nought and as 4294967295, the two numbers the echo used to read as - so a
        // reader that still did would match the request and say nothing.
        Assert.True(await pair.Host.GetDiagnosticsAsync(
            Chamber,
            shape == "zero-length" ? 0u : uint.MaxValue,
            data => text = data.GetString(),
            TestContext.Current.CancellationToken));

        Assert.Equal("something", text);
        Assert.Contains("no DATAID this end could read", Assert.Single(log.From(LogLevel.Warning)), StringComparison.Ordinal);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("an ALID that is zero-length")]
    [InlineData("an ALID that is text")]
    [InlineData("an ALCD that is zero-length")]
    public async Task An_alarm_entry_this_end_cannot_read_fails_the_reply(string shape)
    {
        var entry = shape switch
        {
            "an ALID that is zero-length" => SecsItem.L(SecsItem.B(0x80), SecsItem.U4(Array.Empty<uint>()), SecsItem.A("HOT")),
            "an ALID that is text" => SecsItem.L(SecsItem.B(0x80), SecsItem.A("HOT"), SecsItem.A("HOT")),
            _ => SecsItem.L(SecsItem.B(Array.Empty<byte>()), SecsItem.U4(9000), SecsItem.A("HOT")),
        };

        await using var pair = EnhancedPair.Start(answer: _ => Reply(
            62,
            SecsItem.L(SecsItem.L(SecsItem.B(0x80), SecsItem.U4(9001), SecsItem.A("COLD")), entry)));

        await pair.OpenAsync();

        // An unreadable ALID used to be alarm nought, and an unreadable ALCD a cleared alarm.
        await Assert.ThrowsAsync<SecsException>(async () =>
            await pair.Host.GetAlarmsAsync(Chamber, [], TestContext.Current.CancellationToken));
    }

    [Fact(Timeout = 15_000)]
    public async Task An_alarm_wider_than_a_U4_is_reported_as_itself_and_two_of_them_stay_two()
    {
        await using var pair = EnhancedPair.Start(store =>
        {
            store.SetAlarm(Chamber, new EnhancedAlarm { Code = 0x81, Id = 4_294_967_296UL, Text = "first" });
            store.SetAlarm(Chamber, new EnhancedAlarm { Code = 0x82, Id = 4_294_967_297UL, Text = "second" });
            store.SetAlarm(Chamber, new EnhancedAlarm { Code = 0x83, Id = uint.MaxValue, Text = "widest U4" });
        });

        await pair.OpenAsync();

        // Each used to be filed and written as 4294967295, so the two wide ones replaced each other
        // and both were reported as an alarm the machine does not have.
        var all = await pair.Host.GetAlarmsAsync(Chamber, [], TestContext.Current.CancellationToken);

        Assert.Equal(
            [(4_294_967_295UL, "widest U4"), (4_294_967_296UL, "first"), (4_294_967_297UL, "second")],
            all.Select(alarm => (alarm.Id, alarm.Text)));

        // And the U4 one is still the one a host asking by U4 gets.
        var asked = await pair.Host.GetAlarmsAsync(Chamber, [uint.MaxValue], TestContext.Current.CancellationToken);

        Assert.Equal("widest U4", Assert.Single(asked).Text);
    }

    // ------------------------------------------ the same reader on stream 14

    private sealed class ActingProvider : IObjectProvider
    {
        public List<ObjectActionRequest> Acted { get; } = [];

        public ValueTask<IReadOnlyList<string>> GetObjectTypesAsync(CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<string>>([]);

        public ValueTask<IReadOnlyList<string>> GetInstancesAsync(string objectType, CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<string>>([]);

        public ValueTask<IReadOnlyList<string>> GetAttributeNamesAsync(
            string objectSpecification,
            string objectType,
            CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<string>>([]);

        public ValueTask<IReadOnlyList<ObjectAttributeValues>> GetAttributesAsync(
            ObjectAttributeRequest request,
            CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<ObjectAttributeValues>>([]);

        public ValueTask<IReadOnlyList<ObjectSetResult>> SetAttributesAsync(
            ObjectAttributeWrite write,
            CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<ObjectSetResult>>([]);

        public ValueTask<IReadOnlyList<ObjectActionResult>> ActAsync(
            ObjectActionRequest request,
            CancellationToken cancellationToken)
        {
            Acted.Add(request);

            return ValueTask.FromResult<IReadOnlyList<ObjectActionResult>>(
                [.. request.Objects.Select(name => new ObjectActionResult
                {
                    ObjectSpecification = name,
                    Acknowledgement = ObjectAcknowledgement.Successful,
                })]);
        }
    }

    [Theory(Timeout = 15_000)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task An_object_action_with_a_parameter_of_three_items_is_refused_and_not_performed(bool malformed)
    {
        var provider = new ActingProvider();

        // The asking end has a provider, so it answers stream 14 too, and the other end sends.
        await using var pair = ObjectPair.Start(askerProvider: provider);
        await pair.OpenAsync();

        var parameter = malformed
            ? SecsItem.L(SecsItem.A("TEMP"), SecsItem.A("450"), SecsItem.A("C"))
            : SecsItem.L(SecsItem.A("TEMP"), SecsItem.A("450"));

        using var primary = new SecsMessage(14, 9, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.A("JOB-1"), SecsItem.A("ControlJob"), SecsItem.A("Start"), SecsItem.L(parameter)),
        };

        using var reply = await pair.AnswererLink.SendAsync(primary, TestContext.Current.CancellationToken);

        // The well-formed half is the control: the same action with a pair of two is performed.
        Assert.Equal(malformed ? 0 : 1, provider.Acted.Count);
    }
}
