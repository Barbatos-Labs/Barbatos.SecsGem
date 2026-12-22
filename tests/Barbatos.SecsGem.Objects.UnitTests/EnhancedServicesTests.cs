// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Catalog;
using Barbatos.SecsGem.Hsms;

namespace Barbatos.SecsGem.Objects.UnitTests;

/// <summary>The enhanced remote command over a real link, both ends.</summary>
/// <remarks>S2F41 commands the machine. A cluster tool has four chambers, and S2F49 says which.</remarks>
public class EnhancedServicesTests
{
    private const string Chamber = "PM1";

    private static EnhancedPair Loaded(Func<SecsTransaction, SecsMessage?>? answer = null)
        => EnhancedPair.Start(
            store =>
            {
                store.SetCommand(Chamber, "PP-SELECT", _ => EnhancedCommandResult.From(EnhancedCommandAcknowledgement.Accepted));
                store.SetCommand(Chamber, "START", _ => EnhancedCommandResult.From(EnhancedCommandAcknowledgement.CompletionLater));
                store.SetCommand(
                    Chamber,
                    "SET-TEMP",
                    request => new EnhancedCommandResult
                    {
                        Acknowledgement = EnhancedCommandAcknowledgement.InvalidParameter,
                        Parameters =
                        [
                            new EnhancedParameterResult
                            {
                                Name = request.Parameters.Count > 0 ? request.Parameters[0].Name : "?",
                                Acknowledgement = EnhancedParameterAcknowledgement.IllegalValue,
                            },
                        ],
                    });
            },
            answer);

    [Fact(Timeout = 15_000)]
    public async Task Both_messages_are_the_ones_the_catalogue_prints()
    {
        _ = TestContext.Current.CancellationToken;

        List<string> mismatches = [];

        void Hold(SecsMessage message)
        {
            Assert.True(SecsCatalog.TryGetMessage(message.S, message.F, out var row));

            if (row!.FindMismatch(message) is { } mismatch)
            {
                mismatches.Add($"S{message.S}F{message.F}: {mismatch}");
            }
        }

        // One end is played here, so what the host wrote is in hand. The other end's answer is read
        // off the link below.
        await using (var asking = EnhancedPair.Start(answer: transaction =>
        {
            Hold(transaction.Message);
            return new SecsMessage(2, 50, replyExpected: false) { Item = SecsItem.L(SecsItem.B(0), SecsItem.L()) };
        }))
        {
            await asking.OpenAsync();
            await asking.Host.CommandAsync(
                Chamber,
                "SET-TEMP",
                [new ObjectParameter { Name = "TEMP", Value = "450" }],
                dataId: 11,
                EnhancedPair.Token);
        }

        await using var pair = Loaded();
        await pair.OpenAsync();

        using var primary = new SecsMessage(2, 49, replyExpected: true)
        {
            Item = SecsItem.L(
                SecsItem.U4(11),
                SecsItem.A(Chamber),
                SecsItem.A("SET-TEMP"),
                SecsItem.L(SecsItem.L(SecsItem.A("TEMP"), SecsItem.A("450")))),
        };
        using var reply = await pair.HostLink.SendAsync(primary, EnhancedPair.Token);

        Hold(reply);

        // CEPACK, which is a U1. This package wrote S2F42's CPACK there, which is a binary.
        Assert.Equal(1, reply.Item![1].Count);
        Assert.Empty(mismatches);
    }

    [Fact]
    public void Only_the_enhanced_command_is_answered_here()
        => Assert.Equal([((byte)2, (byte)49)], EnhancedServicesEquipment.HandledMessages);

    [Fact]
    public async Task A_command_is_addressed_to_an_object()
    {
        await using var pair = Loaded();
        await pair.OpenAsync();

        var result = await pair.Host.CommandAsync(Chamber, "PP-SELECT", cancellationToken: EnhancedPair.Token);

        Assert.Equal(EnhancedCommandAcknowledgement.Accepted, result.Acknowledgement);
        Assert.True(result.IsAccepted);
        Assert.Empty(result.Parameters);
        pair.AssertAsked(2, 49);
    }

    [Fact]
    public async Task A_command_that_will_finish_later_is_still_accepted()
    {
        await using var pair = Loaded();
        await pair.OpenAsync();

        var result = await pair.Host.CommandAsync(Chamber, "START", cancellationToken: EnhancedPair.Token);

        // HCACK 4 is a success. A caller comparing the code to nought treats every long-running
        // command as a failure, which is the commonest mistake made against this message.
        Assert.Equal(EnhancedCommandAcknowledgement.CompletionLater, result.Acknowledgement);
        Assert.True(result.IsAccepted);
    }

    [Fact]
    public async Task A_command_to_an_object_nobody_declared_says_so_in_the_code_the_catalogue_kept_for_it()
    {
        await using var pair = Loaded();
        await pair.OpenAsync();

        var result = await pair.Host.CommandAsync("PM9", "PP-SELECT", cancellationToken: EnhancedPair.Token);

        // HCACK 6. Nothing in GEM can ever return it - S2F41 commands the equipment and there is
        // only one of those - so a code for "no such object" is the catalogue saying out loud that
        // a command is expected to be addressed to something.
        Assert.Equal(EnhancedCommandAcknowledgement.NoSuchObject, result.Acknowledgement);
        Assert.False(result.IsAccepted);
    }

    [Fact]
    public async Task A_command_nobody_registered_is_told_apart_from_an_object_nobody_declared()
    {
        await using var pair = Loaded();
        await pair.OpenAsync();

        var result = await pair.Host.CommandAsync(Chamber, "LAUNCH", cancellationToken: EnhancedPair.Token);

        Assert.Equal(EnhancedCommandAcknowledgement.InvalidCommand, result.Acknowledgement);
    }

    [Fact]
    public async Task A_command_names_which_parameter_was_wrong()
    {
        await using var pair = Loaded();
        await pair.OpenAsync();

        var result = await pair.Host.CommandAsync(
            Chamber,
            "SET-TEMP",
            [new ObjectParameter { Name = "TEMP", Value = "9000" }],
            dataId: 11,
            EnhancedPair.Token);

        Assert.Equal(EnhancedCommandAcknowledgement.InvalidParameter, result.Acknowledgement);

        var parameter = Assert.Single(result.Parameters);

        Assert.Equal("TEMP", parameter.Name);
        Assert.Equal(EnhancedParameterAcknowledgement.IllegalValue, parameter.Acknowledgement);
    }

    [Fact]
    public async Task A_parameter_value_survives_the_round_trip()
    {
        string? name = null;
        string? value = null;

        await using var pair = EnhancedPair.Start(store => store.SetCommand(Chamber, "SET-TEMP", request =>
        {
            name = request.Parameters[0].Name;
            value = request.Parameters[0].Value;

            return EnhancedCommandResult.From(EnhancedCommandAcknowledgement.Accepted);
        }));

        await pair.OpenAsync();

        await pair.Host.CommandAsync(
            Chamber,
            "SET-TEMP",
            [new ObjectParameter { Name = "TEMP", Value = "450" }],
            cancellationToken: EnhancedPair.Token);

        Assert.Equal("TEMP", name);
        Assert.Equal("450", value);
    }

    [Fact]
    public async Task A_handler_that_throws_does_not_take_the_link_down()
    {
        await using var pair = EnhancedPair.Start(store => store.SetCommand(
            Chamber,
            "BREAK",
            _ => throw new InvalidOperationException("the application has a bug")));

        await pair.OpenAsync();

        var result = await pair.Host.CommandAsync(Chamber, "BREAK", cancellationToken: EnhancedPair.Token);

        // The same guard GEM puts on a remote command handler: a bug in the application is not a
        // reason to drop a link that is serving everything else.
        Assert.Equal(EnhancedCommandAcknowledgement.CannotPerformNow, result.Acknowledgement);

        // And the link still works afterwards, which is the half worth asserting.
        Assert.Equal(
            EnhancedCommandAcknowledgement.InvalidCommand,
            (await pair.Host.CommandAsync(Chamber, "OTHER", cancellationToken: EnhancedPair.Token)).Acknowledgement);
    }

    [Fact]
    public async Task A_provider_that_implements_nothing_answers_nothing_rather_than_failing()
    {
        await using var pair = EnhancedPair.Start(provider: new BareProvider());
        await pair.OpenAsync();

        // The interface default. An equipment that serves no commands does not write a method saying so.
        Assert.Equal(
            EnhancedCommandAcknowledgement.InvalidCommand,
            (await pair.Host.CommandAsync(Chamber, "ANY", cancellationToken: EnhancedPair.Token)).Acknowledgement);
    }

    [Fact]
    public async Task Null_arguments_throw()
    {
        await using var pair = Loaded();
        await pair.OpenAsync();

        Assert.Throws<ArgumentNullException>(() => new EnhancedServicesHost(null!));
        Assert.Throws<ArgumentNullException>(() => new EnhancedServicesEquipment(null!));

        await Assert.ThrowsAsync<ArgumentNullException>(async () =>
            await pair.Host.CommandAsync(null!, "X", cancellationToken: EnhancedPair.Token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () =>
            await pair.Host.CommandAsync(Chamber, null!, cancellationToken: EnhancedPair.Token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () =>
            await pair.Equipment.HandleAsync(null!, EnhancedPair.Token));
    }

    /// <summary>A provider that overrides nothing, so every call lands on an interface default.</summary>
    private sealed class BareProvider : IEnhancedServiceProvider;
}
