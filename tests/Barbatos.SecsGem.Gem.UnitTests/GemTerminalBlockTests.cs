// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Gem.UnitTests;

/// <summary>A message to a person is shown whole or not at all.</summary>
/// <remarks>
/// A block that was not text used to be left out, so the operator read the rest with nothing to show
/// that a line was missing, and the sender was told it had been displayed.
/// </remarks>
public sealed class GemTerminalBlockTests
{
    private static SecsItem Lines(string shape) => shape switch
    {
        "a number between two lines" => SecsItem.L(SecsItem.A("Do NOT open."), SecsItem.U4(7), SecsItem.A("Call me.")),
        "a list between two lines" => SecsItem.L(SecsItem.A("one"), SecsItem.L(SecsItem.A("x")), SecsItem.A("two")),
        "a bare number" => SecsItem.U4(7),
        _ => throw new ArgumentOutOfRangeException(nameof(shape)),
    };

    [Theory(Timeout = 15_000)]
    [InlineData("a number between two lines")]
    [InlineData("a list between two lines")]
    [InlineData("a bare number")]
    public async Task A_message_with_a_block_that_is_not_text_is_not_displayed(string shape)
    {
        _ = TestContext.Current.CancellationToken;
        var terminal = new GemInMemoryTerminal();
        await using var link = GemLink.Start(terminal: terminal);
        await link.OpenAsync();

        foreach (byte function in (byte[])[3, 5, 9])
        {
            using var reply = await link.RequestAsync(new SecsMessage(10, function, replyExpected: true)
            {
                Item = function == 9 ? Lines(shape) : SecsItem.L(SecsItem.B(0), Lines(shape)),
            });

            Assert.Equal(function + 1, reply.F);
            Assert.Equal((byte)GemTerminalAcknowledgement.WillNotDisplay, reply.Item!.FirstValueOrDefault<byte>());
        }

        Assert.Empty(terminal.Displayed);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_block_of_nothing_is_a_blank_line_whatever_format_it_is_empty_of()
    {
        _ = TestContext.Current.CancellationToken;
        var terminal = new GemInMemoryTerminal();
        await using var link = GemLink.Start(terminal: terminal);
        await link.OpenAsync();

        using var reply = await link.RequestAsync(new SecsMessage(10, 5, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.B(0), SecsItem.L(SecsItem.A("one"), SecsItem.L(), SecsItem.A("two"))),
        });

        Assert.Equal((byte)GemTerminalAcknowledgement.Accepted, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Equal(["one", string.Empty, "two"], Assert.Single(terminal.Displayed).Lines);

        // A broadcast of no lines is still nothing to show.
        using var none = await link.RequestAsync(new SecsMessage(10, 9, replyExpected: true) { Item = SecsItem.L() });

        Assert.Equal((byte)GemTerminalAcknowledgement.WillNotDisplay, none.Item!.FirstValueOrDefault<byte>());
        Assert.Single(terminal.Displayed);
    }

    [Fact(Timeout = 15_000)]
    public async Task What_an_operator_sent_reaches_the_host_whole_or_not_at_all()
    {
        _ = TestContext.Current.CancellationToken;
        await using var pair = GemPair.Start(terminal: new GemInMemoryTerminal());
        await pair.OpenAsync();

        List<string> heard = [];
        pair.Host.TerminalRequestReceived += (_, args) => heard.Add(args.Text);

        async Task<byte> SayAsync(SecsItem text)
        {
            using var primary = new SecsMessage(10, 1, replyExpected: true) { Item = SecsItem.L(SecsItem.B(0), text) };
            using var reply = await pair.AskHostAsync(primary);

            return reply.Item!.FirstValueOrDefault<byte>();
        }

        Assert.Equal((byte)GemTerminalAcknowledgement.WillNotDisplay, await SayAsync(SecsItem.U4(7)));
        Assert.Equal((byte)GemTerminalAcknowledgement.WillNotDisplay, await SayAsync(Lines("a number between two lines")));
        Assert.Empty(heard);

        // S10F1 carries one block. A list of them used to raise the first and accept the rest.
        Assert.Equal(
            (byte)GemTerminalAcknowledgement.Accepted,
            await SayAsync(SecsItem.L(SecsItem.A("jam in port 2"), SecsItem.A("arm is out"))));
        Assert.Equal((byte)GemTerminalAcknowledgement.Accepted, await SayAsync(SecsItem.A("cleared")));
        Assert.Equal((byte)GemTerminalAcknowledgement.Accepted, await SayAsync(SecsItem.A(string.Empty)));

        Assert.Equal(["jam in port 2\narm is out", "cleared", string.Empty], heard);
    }
}
