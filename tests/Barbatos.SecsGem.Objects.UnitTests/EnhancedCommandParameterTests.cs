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
    [InlineData("a name with no value")]
    [InlineData("a name among pairs")]
    public async Task A_parameter_this_end_cannot_read_is_named_and_nothing_runs(string shape)
    {
        var parameters = shape switch
        {
            "an entry of three items" => SecsItem.L(SecsItem.L(SecsItem.A("TEMP"), SecsItem.A("450"), SecsItem.A("C"))),
            "a name with no value" => SecsItem.L(SecsItem.L(SecsItem.A("TEMP"))),
            _ => SecsItem.L(SecsItem.L(SecsItem.A("RATE"), SecsItem.A("2")), SecsItem.A("TEMP")),
        };

        var (hcack, faults, ran) = await SendAsync(Command(parameters), TestContext.Current.CancellationToken);

        Assert.Equal((byte)EnhancedCommandAcknowledgement.InvalidParameter, hcack);
        Assert.Equal([("TEMP", (byte)EnhancedParameterAcknowledgement.IllegalFormat)], faults);
        Assert.Null(ran);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_value_may_be_a_list_or_several_numbers_and_a_name_may_be_a_number()
    {
        var token = TestContext.Current.CancellationToken;
        List<string> read = [];

        await using var pair = EnhancedPair.Start(store => store.SetCommand(Chamber, "SET", request =>
        {
            // Read here: the values are gone when the handler returns.
            read.AddRange(request.Parameters.Select(static one => $"{one.Name} {one.Value.Format} {one.Value.Count}"));
            return EnhancedCommandResult.From(EnhancedCommandAcknowledgement.Accepted);
        }));
        await pair.OpenAsync();

        using var primary = new SecsMessage(2, 49, replyExpected: true)
        {
            Item = Command(SecsItem.L(
                SecsItem.L(SecsItem.U4(7), SecsItem.A("450")),
                SecsItem.L(SecsItem.A("ZONES"), SecsItem.U4(450, 451)),
                SecsItem.L(SecsItem.A("LIST"), SecsItem.L(SecsItem.A("a"), SecsItem.A("b"), SecsItem.A("c"))),
                SecsItem.L(SecsItem.A("NESTED"), SecsItem.L(SecsItem.L(SecsItem.A("GAS"), SecsItem.A("N2")))))),
        };
        using var reply = await pair.HostLink.SendAsync(primary, token);

        Assert.Equal((byte)EnhancedCommandAcknowledgement.Accepted, reply.Item!.Items[0].FirstValue<byte>());
        Assert.Equal(["7 ASCII 3", "ZONES U4 2", "LIST List 3", "NESTED List 1"], read);
    }

    [Fact(Timeout = 15_000)]
    public async Task The_answer_to_a_list_has_the_shape_of_the_list()
    {
        static EnhancedParameterResult Part(string? name, EnhancedParameterAcknowledgement code) => new() { Name = name, Acknowledgement = code };

        await using var pair = EnhancedPair.Start(store => store.SetCommand(Chamber, "SET", static _ => new EnhancedCommandResult
        {
            Acknowledgement = EnhancedCommandAcknowledgement.InvalidParameter,
            Parameters =
            [
                new EnhancedParameterResult
                {
                    Name = "ZONES",
                    Acknowledgement = EnhancedParameterAcknowledgement.Error,
                    Parts = [Part(null, EnhancedParameterAcknowledgement.Accepted), Part(null, EnhancedParameterAcknowledgement.IllegalValue)],
                },
                new EnhancedParameterResult
                {
                    Name = "GASES",
                    Acknowledgement = EnhancedParameterAcknowledgement.Error,
                    Parts = [Part("N2", EnhancedParameterAcknowledgement.Accepted), Part("AR", EnhancedParameterAcknowledgement.NameDoesNotExist)],
                },
                new EnhancedParameterResult
                {
                    Name = "FINE",
                    Acknowledgement = EnhancedParameterAcknowledgement.Accepted,
                    Parts = [Part(null, EnhancedParameterAcknowledgement.Accepted)],
                },
            ],
        }));
        await pair.OpenAsync();

        var result = await pair.Host.CommandAsync(Chamber, "SET", cancellationToken: TestContext.Current.CancellationToken);

        static string Say(EnhancedParameterResult one)
            => $"{one.Name ?? "-"}={(byte)one.Acknowledgement}{(one.Parts.Count == 0 ? "" : $"({string.Join(' ', one.Parts.Select(Say))})")}";

        // The message has no code for a list as a whole, so the host is given the first that is not fine.
        Assert.Equal(["ZONES=2(-=0 -=2)", "GASES=1(N2=0 AR=1)", "FINE=0(-=0)"], result.Parameters.Select(Say));
        Assert.Empty(pair.Witness.Mismatches);
    }

    [Fact(Timeout = 15_000)]
    public async Task One_bad_parameter_among_good_ones_refuses_the_command_rather_than_running_it_short()
    {
        var (hcack, faults, ran) = await SendAsync(Command(SecsItem.L(
            SecsItem.L(SecsItem.A("GOOD"), SecsItem.A("1")),
            SecsItem.L(SecsItem.A("TEMP")),
            SecsItem.L(SecsItem.A("RATE"), SecsItem.A("2")))), TestContext.Current.CancellationToken);

        Assert.Equal((byte)EnhancedCommandAcknowledgement.InvalidParameter, hcack);
        Assert.Equal([("TEMP", (byte)EnhancedParameterAcknowledgement.IllegalFormat)], faults);
        Assert.Null(ran);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("an empty entry")]
    [InlineData("a name that is a list")]
    public async Task A_pair_with_nothing_to_name_it_by_refuses_the_command_with_an_empty_list(string shape)
    {
        var bad = shape switch
        {
            "an empty entry" => SecsItem.L(),
            _ => SecsItem.L(SecsItem.L(SecsItem.A("TEMP")), SecsItem.A("450")),
        };

        var (hcack, faults, ran) = await SendAsync(Command(SecsItem.L(SecsItem.L(SecsItem.A("RATE"), SecsItem.A("2")), bad)), TestContext.Current.CancellationToken);

        Assert.Equal((byte)EnhancedCommandAcknowledgement.InvalidParameter, hcack);
        Assert.Empty(faults);
        Assert.Null(ran);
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
                        SecsItem.L(SecsItem.A("USED"), SecsItem.U1(4)),
                        SecsItem.L(SecsItem.A("NEXT"), SecsItem.U1(5)),
                        SecsItem.A("BARE"),
                        SecsItem.L()))),
            hostLogger: log);

        await pair.OpenAsync();

        var result = await pair.Host.CommandAsync(Chamber, "SET", cancellationToken: TestContext.Current.CancellationToken);

        // Eleven entries sent, eleven kept. A reserved code, a zero-length one and none at all read as
        // Error, never as nought, which CEPACK has for a parameter that was fine.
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
                ("USED", EnhancedParameterAcknowledgement.NotValidAsUsed),
                ("NEXT", EnhancedParameterAcknowledgement.Error),
                ("BARE", EnhancedParameterAcknowledgement.Error),
                ("", EnhancedParameterAcknowledgement.Error),
            ],
            result.Parameters.Select(parameter => (parameter.Name, parameter.Acknowledgement)));

        // The reserved codes that arrived are logged. A missing code was never a code.
        Assert.Collection(
            log.From(LogLevel.Warning),
            warning => Assert.Contains("CEPACK 40 for TEMP", warning, StringComparison.Ordinal),
            warning => Assert.Contains("CEPACK 5 for NEXT", warning, StringComparison.Ordinal));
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

    [Fact(Timeout = 15_000)]
    public async Task A_reserved_HCACK_has_a_name_and_is_logged_rather_than_being_a_cast()
    {
        var log = new RecordingLogger<EnhancedServicesHost>();

        await using var pair = EnhancedPair.Start(answer: _ => Reply(50, SecsItem.L(SecsItem.B(40), SecsItem.L())), hostLogger: log);
        await pair.OpenAsync();

        var result = await pair.Host.CommandAsync(Chamber, "SET", cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(EnhancedCommandAcknowledgement.Other, result.Acknowledgement);
        Assert.False(result.IsAccepted);
        Assert.Contains("HCACK 40", Assert.Single(log.From(LogLevel.Warning)), StringComparison.Ordinal);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("a bare code")]
    [InlineData("no list")]
    [InlineData("nothing")]
    public async Task A_reply_of_another_shape_is_no_answer(string shape)
    {
        await using var pair = EnhancedPair.Start(answer: _ => Reply(50, shape switch
        {
            "a bare code" => SecsItem.B(0),
            "no list" => SecsItem.L(SecsItem.B(0), SecsItem.A("x")),
            _ => SecsItem.L(),
        }));
        await pair.OpenAsync();

        await Assert.ThrowsAsync<SecsException>(async () =>
            await pair.Host.CommandAsync(Chamber, "SET", cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact(Timeout = 15_000)]
    public async Task The_last_named_HCACK_is_still_itself()
    {
        await using var pair = EnhancedPair.Start(answer: _ => Reply(50, SecsItem.L(SecsItem.B(6), SecsItem.L())));
        await pair.OpenAsync();

        var result = await pair.Host.CommandAsync(Chamber, "SET", cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(EnhancedCommandAcknowledgement.NoSuchObject, result.Acknowledgement);
    }
}
