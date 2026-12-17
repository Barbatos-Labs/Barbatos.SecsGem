// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Subsystems.UnitTests;

/// <summary>
/// S18F1's parameter list of n is n: an entry this end cannot read refuses the command, where it
/// used to be dropped or read as the empty string and the store ran the command without it.
/// </summary>
public sealed class SubsystemParameterTests
{
    private static readonly SubsystemId Chamber = SubsystemId.Named("CHAMBER-A");

    [Theory(Timeout = 15_000)]
    [InlineData("a name with no value", "SPEED", (byte)3)]
    [InlineData("a value that is a number", "SPEED", (byte)3)]
    [InlineData("a value that is a list", "SPEED", (byte)3)]
    [InlineData("a name that is a number", "7", (byte)1)]
    [InlineData("a flat run one short", "SPEED", (byte)3)]
    public async Task A_parameter_this_end_cannot_read_refuses_the_command_by_name(string shape, string name, byte cpack)
    {
        var (store, heard) = Recording();

        await using var pair = SubsystemPair.Start(store);
        await pair.OpenAsync();

        using var reply = await pair.HostLink.SendAsync(Command(shape), TestContext.Current.CancellationToken);

        // HCACK 3 with the parameter named. It used to be the store's own answer, Accepted, for a
        // command run with TARGET alone - or with SPEED as the empty string.
        Assert.Equal((byte)SubsystemCommandAcknowledgement.InvalidParameter, reply.Item![1].FirstValueOrDefault<byte>());
        Assert.Equal("CHAMBER-A", reply.Item[0].GetString());
        Assert.Equal(1, reply.Item[2].Count);
        Assert.Equal(name, reply.Item[2][0][0].GetString());
        Assert.Equal(cpack, reply.Item[2][0][1].FirstValueOrDefault<byte>());
        Assert.Empty(heard);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_entry_with_nothing_to_name_refuses_the_command_with_an_empty_list()
    {
        var (store, heard) = Recording();

        await using var pair = SubsystemPair.Start(store);
        await pair.OpenAsync();

        using var reply = await pair.HostLink.SendAsync(Command("an empty entry"), TestContext.Current.CancellationToken);

        Assert.Equal((byte)SubsystemCommandAcknowledgement.InvalidParameter, reply.Item![1].FirstValueOrDefault<byte>());
        Assert.Equal(0, reply.Item[2].Count);
        Assert.Empty(heard);
    }

    [Fact(Timeout = 15_000)]
    public async Task Readable_parameters_still_reach_the_store_and_a_repeated_name_twice()
    {
        var (store, heard) = Recording();

        await using var pair = SubsystemPair.Start(store);
        await pair.OpenAsync();

        // The control, and the one shape kept rather than refused: the parameters are a list, so a
        // name given twice reaches the store twice instead of one value overruling the other.
        using var reply = await pair.HostLink.SendAsync(Command("a name given twice"), TestContext.Current.CancellationToken);

        Assert.Equal((byte)SubsystemCommandAcknowledgement.Accepted, reply.Item![1].FirstValueOrDefault<byte>());
        var command = Assert.Single(heard);
        Assert.Equal(
            [new SubsystemParameter("TARGET", "4.0"), new SubsystemParameter("TARGET", "5.0")],
            command.Parameters);
    }

    private static SecsMessage Command(string shape) => new(18, 1, replyExpected: true)
    {
        Name = "SubsystemCommand",
        Item = SecsItem.L(
            SecsItem.A("CHAMBER-A"),
            SecsItem.A("PUMP"),
            shape switch
            {
                "a name with no value" => Entries(SecsItem.L(SecsItem.A("SPEED"))),
                "a value that is a number" => Entries(SecsItem.L(SecsItem.A("SPEED"), SecsItem.U4(3u))),
                "a value that is a list" => Entries(SecsItem.L(SecsItem.A("SPEED"), SecsItem.L())),
                "a name that is a number" => Entries(SecsItem.L(SecsItem.U4(7u), SecsItem.A("x"))),
                "a flat run one short" => SecsItem.L(SecsItem.A("TARGET"), SecsItem.A("4.0"), SecsItem.A("SPEED")),
                "an empty entry" => Entries(SecsItem.L()),
                "a name given twice" => Entries(SecsItem.L(SecsItem.A("TARGET"), SecsItem.A("5.0"))),
                _ => throw new ArgumentOutOfRangeException(nameof(shape), shape, null),
            }),
    };

    [Theory(Timeout = 15_000)]
    [InlineData("nested")]
    [InlineData("a flat run")]
    public async Task The_host_keeps_every_fault_the_machine_named(string shape)
    {
        await using var pair = SubsystemPair.Start(answerEquipment: _ => new SecsMessage(18, 2, replyExpected: false)
        {
            Item = SecsItem.L(
                SecsItem.A("CHAMBER-A").Named("SSID"),
                SecsItem.B(3).Named("HCACK"),
                shape == "nested"
                    ? SecsItem.L(
                        SecsItem.L(SecsItem.U4(7u), SecsItem.B(1)),
                        SecsItem.L(SecsItem.A("PRESSURE"), SecsItem.B(3)),
                        SecsItem.L(SecsItem.A("TEMP")))
                    : SecsItem.L(SecsItem.U4(7u), SecsItem.B(1), SecsItem.A("PRESSURE"), SecsItem.B(3), SecsItem.A("TEMP"))),
        });

        await pair.OpenAsync();

        var result = await pair.Host.CommandAsync(
            new SubsystemCommand { Subsystem = Chamber, Command = "PUMP" },
            TestContext.Current.CancellationToken);

        // Three named, three read. The reader used to keep only entries of two with a readable
        // code, and read a name echoed as a number as the empty string - so a machine that refused
        // TEMP without saying why was reported as having refused PRESSURE alone.
        Assert.Equal(SubsystemCommandAcknowledgement.InvalidParameter, result.Acknowledgement);
        Assert.Equal(
            [
                new SubsystemParameterFault("7", SubsystemParameterAcknowledgement.UnknownName),
                new SubsystemParameterFault("PRESSURE", SubsystemParameterAcknowledgement.IllegalFormat),
                new SubsystemParameterFault("TEMP", SubsystemParameterAcknowledgement.Other),
            ],
            result.Faults);
    }

    private static SecsItem Entries(SecsItem second)
        => SecsItem.L(SecsItem.L(SecsItem.A("TARGET"), SecsItem.A("4.0")), second);

    private static (SubsystemInMemoryStore Store, List<SubsystemCommand> Heard) Recording()
    {
        var store = new SubsystemInMemoryStore();
        List<SubsystemCommand> heard = [];

        store.Add(Chamber, "Process chamber A", "Idle");
        store.AnswerCommand = command =>
        {
            heard.Add(command);

            return new SubsystemCommandResult
            {
                Subsystem = command.Subsystem,
                Acknowledgement = SubsystemCommandAcknowledgement.Accepted,
            };
        };

        return (store, heard);
    }
}
