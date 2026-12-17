// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Gem.UnitTests;

/// <summary>
/// A command's parameter list of n is n: a pair this end cannot read refuses the command rather
/// than being dropped, which used to run it with fewer parameters than the host sent.
/// </summary>
public class GemCommandParameterTests
{
    private int _runs;
    private IReadOnlyDictionary<string, SecsItem>? _seen;

    [Theory(Timeout = 15_000)]
    [InlineData("a name with no value")]
    [InlineData("a name with two values")]
    [InlineData("a name that is a number")]
    [InlineData("a name given twice")]
    [InlineData("an empty pair")]
    [InlineData("a bare value for a pair")]
    public async Task A_parameter_this_end_cannot_read_refuses_the_command_and_runs_nothing(string shape)
    {
        await using var link = Started();
        await link.OpenAsync();

        using var reply = await link.RequestAsync(new SecsMessage(2, 41, replyExpected: true)
        {
            Item = SecsItem.L(
                SecsItem.A("START"),
                SecsItem.L(SecsItem.L(SecsItem.A("LOTID"), SecsItem.A("LOT-42")), Malformed(shape))),
        });

        // HCACK 3, the row's own code. It used to be 0, with the handler run on LOTID alone - or,
        // for a name given twice, on whichever value came last.
        Assert.Equal((byte)GemHostCommandAcknowledgement.InvalidParameter, reply.Item![0].FirstValueOrDefault<byte>());
        Assert.Equal(0, _runs);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("a name with no value", "SLOT", 3)]
    [InlineData("a name with two values", "SLOT", 3)]
    [InlineData("a name given twice", "LOTID", 2)]
    public async Task The_reply_names_the_parameter_it_refused(string shape, string name, byte cpack)
    {
        await using var link = Started();
        await link.OpenAsync();

        using var reply = await link.RequestAsync(new SecsMessage(2, 41, replyExpected: true)
        {
            Item = SecsItem.L(
                SecsItem.A("START"),
                SecsItem.L(SecsItem.L(SecsItem.A("LOTID"), SecsItem.A("LOT-42")), Malformed(shape))),
        });

        var faults = reply.Item![1];

        Assert.Equal(1, faults.Count);
        Assert.Equal(name, faults[0][0].GetString());
        Assert.Equal(cpack, faults[0][1].FirstValueOrDefault<byte>());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_name_that_is_not_text_is_echoed_as_it_arrived_and_called_unrecognised()
    {
        await using var link = Started();
        await link.OpenAsync();

        using var reply = await link.RequestAsync(new SecsMessage(2, 41, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.A("START"), SecsItem.L(Malformed("a name that is a number"))),
        });

        var fault = reply.Item![1][0];

        Assert.Equal(SecsFormat.U4, fault[0].Format);
        Assert.Equal(7u, fault[0].FirstValueOrDefault<uint>());
        Assert.Equal(1, fault[1].FirstValueOrDefault<byte>());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_parameter_list_that_is_not_a_list_runs_nothing()
    {
        await using var link = Started();
        await link.OpenAsync();

        // A bare value where the pairs belong. It used to be read as no parameters at all.
        using var reply = await link.RequestAsync(new SecsMessage(2, 41, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.A("START"), SecsItem.A("LOTID")),
        });

        Assert.Equal((byte)GemHostCommandAcknowledgement.InvalidParameter, reply.Item![0].FirstValueOrDefault<byte>());
        Assert.Equal(0, _runs);
    }

    [Fact(Timeout = 15_000)]
    public async Task Every_readable_pair_still_reaches_the_handler_and_the_reply_lists_nothing()
    {
        await using var link = Started();
        await link.OpenAsync();

        // The control: a blank name is a name, so this is two parameters and the command runs.
        using var reply = await link.RequestAsync(new SecsMessage(2, 41, replyExpected: true)
        {
            Item = SecsItem.L(
                SecsItem.A("START"),
                SecsItem.L(
                    SecsItem.L(SecsItem.A("LOTID"), SecsItem.A("LOT-42")),
                    SecsItem.L(SecsItem.A(string.Empty), SecsItem.U4(13u)))),
        });

        Assert.Equal((byte)GemHostCommandAcknowledgement.Accepted, reply.Item![0].FirstValueOrDefault<byte>());
        Assert.Equal(0, reply.Item[1].Count);
        Assert.Equal(1, _runs);
        Assert.Equal(["", "LOTID"], _seen!.Keys.Order(StringComparer.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_program_related_command_with_a_parameter_it_cannot_read_runs_nothing()
    {
        var programs = new GemInMemoryProcessProgramStore();
        await programs.SaveAsync("RECIPE-7", new byte[] { 1, 2, 3 }, GemLink.Token);

        await using var link = Started(programs);
        await link.OpenAsync();

        using var reply = await link.RequestAsync(new SecsMessage(7, 41, replyExpected: true)
        {
            Item = SecsItem.L(
                SecsItem.A("RECIPE-7"),
                SecsItem.A("START"),
                SecsItem.L(SecsItem.L(SecsItem.A("LOTID"), SecsItem.A("LOT-42")), Malformed("a name with no value"))),
        });

        // CMDA has no code for a bad parameter, so the one for a command not being performed.
        Assert.Equal((byte)GemRemoteCommandAcknowledgement.CannotPerformNow, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Equal(0, _runs);

        using var control = await link.RequestAsync(new SecsMessage(7, 41, replyExpected: true)
        {
            Item = SecsItem.L(
                SecsItem.A("RECIPE-7"),
                SecsItem.A("START"),
                SecsItem.L(SecsItem.L(SecsItem.A("LOTID"), SecsItem.A("LOT-42")))),
        });

        Assert.Equal((byte)GemRemoteCommandAcknowledgement.Performed, control.Item!.FirstValueOrDefault<byte>());
        Assert.Equal(1, _runs);
    }

    private static SecsItem Malformed(string shape) => shape switch
    {
        "a name with no value" => SecsItem.L(SecsItem.A("SLOT")),
        "a name with two values" => SecsItem.L(SecsItem.A("SLOT"), SecsItem.U4(13u), SecsItem.U4(14u)),
        "a name that is a number" => SecsItem.L(SecsItem.U4(7u), SecsItem.A("x")),
        "a name given twice" => SecsItem.L(SecsItem.A("LOTID"), SecsItem.A("LOT-43")),
        "an empty pair" => SecsItem.L(),
        "a bare value for a pair" => SecsItem.A("SLOT"),
        _ => throw new ArgumentOutOfRangeException(nameof(shape), shape, null),
    };

    private GemLink Started(IGemProcessProgramStore? programs = null)
        => GemLink.Start(
            model: builder =>
            {
                GemLink.DefaultModel(builder);
                builder.AddRemoteCommand("START", (context, _) =>
                {
                    _runs++;
                    _seen = new Dictionary<string, SecsItem>(context.Parameters, StringComparer.Ordinal);
                    return ValueTask.FromResult(GemHostCommandAcknowledgement.Accepted);
                });
            },
            programs: programs);
}
