// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;

namespace Barbatos.SecsGem.Objects.UnitTests;

/// <summary>What S2F49 and S2F50 are read as from an end that is not this library.</summary>
public class EnhancedWireTests
{
    private const string Chamber = "PM1";

    private static SecsMessage Reply(byte function, SecsItem body)
        => new(2, function, replyExpected: false) { Item = body };

    // ----------------------------------------------- what the asking end accepts

    [Fact]
    public async Task A_command_answered_with_no_code_is_a_link_failure_and_never_a_success()
    {
        await using var pair = EnhancedPair.Start(answer: _ => Reply(50, SecsItem.L()));
        await pair.OpenAsync();

        // Nought is HCACK Accepted, so a reader that takes the first byte of an empty body reports
        // a command that was never performed.
        await Assert.ThrowsAsync<SecsException>(async () =>
            await pair.Host.CommandAsync(Chamber, "START", cancellationToken: EnhancedPair.Token));
    }

    [Fact]
    public async Task A_command_answered_with_a_bare_code_is_still_read()
    {
        // The item list says L,2 and a machine that sends the code alone has still said what it
        // meant. The dangerous direction is the other one, and the test above covers it.
        await using var pair = EnhancedPair.Start(answer: _ => Reply(50, SecsItem.B(2)));
        await pair.OpenAsync();

        var result = await pair.Host.CommandAsync(Chamber, "START", cancellationToken: EnhancedPair.Token);

        Assert.Equal(EnhancedCommandAcknowledgement.CannotPerformNow, result.Acknowledgement);
        Assert.False(result.IsAccepted);
    }

    [Fact]
    public async Task A_command_code_in_a_numeric_format_is_still_read()
    {
        await using var pair = EnhancedPair.Start(answer: _ => Reply(
            50,
            SecsItem.L(SecsItem.U1(6), SecsItem.L())));

        await pair.OpenAsync();

        var result = await pair.Host.CommandAsync(Chamber, "START", cancellationToken: EnhancedPair.Token);

        Assert.Equal(EnhancedCommandAcknowledgement.NoSuchObject, result.Acknowledgement);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_parameter_acknowledgement_list_keeps_an_entry_with_no_code_in_its_place()
    {
        await using var pair = EnhancedPair.Start(answer: _ => Reply(
            50,
            SecsItem.L(
                SecsItem.B(3),
                SecsItem.L(
                    SecsItem.L(SecsItem.A("TEMP"), SecsItem.B(2)),

                    // An entry with no code at all. The reader used to skip it, so the host was
                    // told the machine had refused TEMP and TIME alone - a reply's list of n is n
                    // at the end that reads it, and a code nobody sent reads as Error, never as
                    // nought.
                    SecsItem.L(SecsItem.A("RATE")),
                    SecsItem.L(SecsItem.A("TIME"), SecsItem.U4(1))))));

        await pair.OpenAsync();

        var result = await pair.Host.CommandAsync(Chamber, "SET", cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(EnhancedCommandAcknowledgement.InvalidParameter, result.Acknowledgement);
        Assert.Equal(
            [
                ("TEMP", EnhancedParameterAcknowledgement.IllegalValue),
                ("RATE", EnhancedParameterAcknowledgement.Error),
                ("TIME", EnhancedParameterAcknowledgement.NameDoesNotExist),
            ],
            result.Parameters.Select(parameter => (parameter.Name, parameter.Acknowledgement)));
    }

    // -------------------------------------------- what the answering end accepts

    [Fact]
    public async Task A_command_this_end_cannot_read_is_refused_with_a_code_rather_than_with_silence()
    {
        await using var pair = EnhancedPair.Start();
        await pair.OpenAsync();

        using var primary = new SecsMessage(2, 49, replyExpected: true) { Item = SecsItem.A("not a list") };
        using var reply = await pair.HostLink.SendAsync(primary, EnhancedPair.Token);

        // S2F50 carries a code, so an unreadable body is said. Three is the only
        // defined code for "what you sent was wrong" that does not also claim the command does not
        // exist, which this end cannot know.
        Assert.Equal(50, reply.F);
        Assert.NotNull(reply.Item);
        Assert.Equal(
            (byte)EnhancedCommandAcknowledgement.InvalidParameter,
            reply.Item.Items[0].FirstValueOrDefault<byte>());
    }

    [Fact]
    public async Task A_command_with_its_parameters_flat_rather_than_nested_is_still_read()
    {
        string? value = null;

        await using var pair = EnhancedPair.Start(store => store.SetCommand(Chamber, "SET", request =>
        {
            value = request.Parameters.Count > 0 ? request.Parameters[0].Value : null;

            return EnhancedCommandResult.From(EnhancedCommandAcknowledgement.Accepted);
        }));

        await pair.OpenAsync();

        using var primary = new SecsMessage(2, 49, replyExpected: true)
        {
            Item = SecsItem.L(
                SecsItem.U4(1),
                SecsItem.A(Chamber),
                SecsItem.A("SET"),

                // Flat pairs rather than two-element lists, and a numeric CPVAL where the
                // catalogue says A - both of which the shared stream 14 reader already tolerates.
                SecsItem.L(SecsItem.A("TEMP"), SecsItem.U4(450))),
        };

        using var reply = await pair.HostLink.SendAsync(primary, EnhancedPair.Token);

        Assert.NotNull(reply.Item);
        Assert.Equal(
            (byte)EnhancedCommandAcknowledgement.Accepted,
            reply.Item.Items[0].FirstValueOrDefault<byte>());
        Assert.Equal("450", value);
    }
}
