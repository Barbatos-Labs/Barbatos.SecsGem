// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Subsystems.UnitTests;

/// <summary>A command or a target this end cannot read reaches no store.</summary>
public sealed class SubsystemNameFieldTests
{
    /// <summary>Items that are there and hold no word. Several numbers are not one of them.</summary>
    private static SecsItem Shape(string shape) => shape switch
    {
        "a list" => SecsItem.L(SecsItem.A("X"), SecsItem.A("Y")),
        "a float" => SecsItem.F4(1.5f),
        "a negative number" => SecsItem.I4(-1),
        "several numbers" => SecsItem.U4(7, 8),
        _ => throw new ArgumentOutOfRangeException(nameof(shape)),
    };

    [Theory(Timeout = 15_000)]
    [InlineData("a list")]
    [InlineData("a float")]
    [InlineData("a negative number")]
    [InlineData("several numbers")]
    public async Task A_command_or_a_target_that_is_not_a_word_is_put_to_nobody(string shape)
    {
        var token = TestContext.Current.CancellationToken;
        var store = new Watching();
        await using var pair = SubsystemPair.Start(store: store);
        await pair.OpenAsync();

        using var command = new SecsMessage(18, 1, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.U1(9), Shape(shape), SecsItem.L()),
        };

        using var target = new SecsMessage(18, 15, replyExpected: true) { Item = Shape(shape) };

        using var commanded = await pair.HostLink.SendAsync(command, token);
        using var read = await pair.HostLink.SendAsync(target, token);

        Assert.Equal((byte)SubsystemCommandAcknowledgement.InvalidParameter, commanded.Item![1].FirstValueOrDefault<byte>());
        Assert.Equal(0, read.Item!.Count);
        Assert.Empty(store.Commands);
        Assert.Empty(store.Targets);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_empty_command_and_a_target_named_by_a_number_are_what_the_host_sent()
    {
        var token = TestContext.Current.CancellationToken;
        var store = new Watching();
        await using var pair = SubsystemPair.Start(store: store);
        await pair.OpenAsync();

        using var command = new SecsMessage(18, 1, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.U1(9), SecsItem.L(), SecsItem.L()),
        };

        using var target = new SecsMessage(18, 15, replyExpected: true) { Item = SecsItem.U4(7) };
        using var none = new SecsMessage(18, 15, replyExpected: true) { Item = SecsItem.A(string.Empty) };

        using var commanded = await pair.HostLink.SendAsync(command, token);
        using var read = await pair.HostLink.SendAsync(target, token);
        using var blank = await pair.HostLink.SendAsync(none, token);

        Assert.Equal([string.Empty], store.Commands);
        Assert.Equal(["7", string.Empty], store.Targets);
    }

    /// <summary>A store that records which subsystem it was asked about, and answers yes.</summary>
    private sealed class Watching : ISubsystemStore
    {
        public List<string> Commands { get; } = [];

        public List<string> Targets { get; } = [];

        public ValueTask<SubsystemCommandResult> CommandAsync(SubsystemCommand command, CancellationToken cancellationToken)
        {
            Commands.Add(command.Command);

            return ValueTask.FromResult(new SubsystemCommandResult
            {
                Subsystem = command.Subsystem,
                Acknowledgement = SubsystemCommandAcknowledgement.Accepted,
            });
        }

        public ValueTask<string?> StatusAsync(SubsystemId id, CancellationToken cancellationToken)
        {
            return ValueTask.FromResult<string?>("Idle");
        }

        public ValueTask<string?> ReadAsync(SubsystemId id, uint variableId, CancellationToken cancellationToken)
        {
            return ValueTask.FromResult<string?>("12");
        }

        public ValueTask<SubsystemAcknowledgement> WriteAsync(SubsystemVariable variable, CancellationToken cancellationToken)
        {
            return ValueTask.FromResult(SubsystemAcknowledgement.Accepted);
        }

        public ValueTask<IReadOnlyList<Subsystem>> ListAsync(CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<Subsystem>>([]);

        public ValueTask<SubsystemCodeCondition?> ReadCodeAsync(string targetId, CancellationToken cancellationToken)
        {
            Targets.Add(targetId);
            return ValueTask.FromResult<SubsystemCodeCondition?>(null);
        }
    }
}
