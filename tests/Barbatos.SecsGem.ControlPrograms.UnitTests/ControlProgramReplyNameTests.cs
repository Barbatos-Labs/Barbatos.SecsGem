// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.ControlPrograms.UnitTests;

/// <summary>A <c>CPID</c> in a reply that is there and is not a word is no answer about any program.</summary>
public sealed class ControlProgramReplyNameTests
{
    private static async Task<ControlProgramPair> AnsweringAsync(Func<SecsItem> name)
    {
        var pair = ControlProgramPair.Start(answer: transaction => transaction.F switch
        {
            5 => new SecsMessage(8, 6, replyExpected: false) { Item = SecsItem.L(name(), SecsItem.B(1, 2, 3)) },
            9 => new SecsMessage(8, 10, replyExpected: false)
            {
                Item = SecsItem.L(name(), SecsItem.U4(1u), SecsItem.Boolean(true), SecsItem.B(1, 2, 3)),
            },
            15 => new SecsMessage(8, 16, replyExpected: false) { Item = SecsItem.L(name(), SecsItem.A("1.4")) },
            _ => null,
        });

        await pair.OpenAsync();
        return pair;
    }

    private static SecsItem Name(string shape) => shape switch
    {
        "a list" => SecsItem.L(SecsItem.A("BOOT")),
        "a float" => SecsItem.F4(1.5f),
        "several numbers" => SecsItem.U4(7, 8),
        "a number" => SecsItem.U4(7),
        "nothing" => SecsItem.L(),
        _ => SecsItem.A(shape),
    };

    [Theory(Timeout = 15_000)]
    [InlineData("a list")]
    [InlineData("a float")]
    [InlineData("several numbers")]
    public async Task A_program_a_block_or_a_revision_under_a_name_nobody_can_read_is_no_answer(string shape)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await AnsweringAsync(() => Name(shape));

        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.RequestAsync("7", token));
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.RequestBlockAsync("7", 1, token));
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.RevisionAsync("7", token));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("a number", "7", 0)]
    [InlineData("nothing", "", 3)]
    [InlineData("OTHER", "OTHER", 3)]
    public async Task A_name_that_can_be_read_is_handed_over_as_the_machine_wrote_it(string shape, string expected, int warnings)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await AnsweringAsync(() => Name(shape));

        var program = await pair.Host.RequestAsync("7", token);
        var block = await pair.Host.RequestBlockAsync("7", 1, token);
        var revision = await pair.Host.RevisionAsync("7", token);

        Assert.Equal(expected, program!.Id);
        Assert.Equal(expected, block!.ControlProgramId);
        Assert.Equal("1.4", revision);

        // A name that is not the one asked for is said each time.
        Assert.Equal(warnings, pair.HostLog.From(LogLevel.Warning).Count);
    }
}
