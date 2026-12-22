// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Subsystems.UnitTests;

/// <summary>A code read under a name nobody can read is not a reader that found no code.</summary>
public sealed class SubsystemReplyNameTests
{
    private static async Task<SubsystemPair> AnsweringAsync(Func<SecsItem> target, Func<SecsItem> material, Func<SecsItem> condition)
    {
        var pair = SubsystemPair.Start(answerEquipment: _ => new SecsMessage(18, 16, replyExpected: false)
        {
            Item = SecsItem.L(target(), SecsItem.B(0), material(), SecsItem.U1(3), condition()),
        });

        await pair.OpenAsync();
        return pair;
    }

    [Theory(Timeout = 15_000)]
    [InlineData(0)]
    [InlineData(2)]
    public async Task A_target_or_a_code_that_is_not_a_word_is_no_answer(int broken)
    {
        var token = TestContext.Current.CancellationToken;

        foreach (var shape in new Func<SecsItem>[]
        {
            () => SecsItem.L(SecsItem.A("LOT-7")), () => SecsItem.F4(1.5f), () => SecsItem.U4(7, 8),
        })
        {
            await using var pair = await AnsweringAsync(
                broken == 0 ? shape : () => SecsItem.A("READER-1"),
                broken == 2 ? shape : () => SecsItem.A("LOT-7"),
                () => SecsItem.A("GOOD"));

            await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.ReadCodeAsync("READER-1", token));
        }
    }

    [Theory(Timeout = 15_000)]
    [InlineData("9", 9u, "as text", 1)]
    [InlineData("9", 9u, "as a number", 0)]
    [InlineData("9", 9u, "nothing", 1)]
    public async Task A_subsystem_spelled_another_way_or_not_at_all_is_still_the_one_asked_about(
        string name,
        uint number,
        string echo,
        int warnings)
    {
        var token = TestContext.Current.CancellationToken;
        SecsItem Echo() => echo switch
        {
            "as text" => SecsItem.A(name),
            "as a number" => SecsItem.U4(number),
            _ => SecsItem.A(string.Empty),
        };

        await using var pair = SubsystemPair.Start(answerEquipment: request => request.F == 3
            ? new SecsMessage(18, 4, replyExpected: false) { Item = SecsItem.L(Echo(), SecsItem.A("Idle")) }
            : new SecsMessage(18, 6, replyExpected: false)
            {
                Item = SecsItem.L(Echo(), SecsItem.U4(100), SecsItem.A("22.5")),
            });
        await pair.OpenAsync();

        Assert.Equal("Idle", await pair.Host.StatusAsync(SubsystemId.Numbered(number), token));
        Assert.Equal(warnings, pair.HostLog.From(LogLevel.Warning).Count);

        Assert.Equal("22.5", await pair.Host.ReadAsync(SubsystemId.Numbered(number), 100, token));
        Assert.Equal(2 * warnings, pair.HostLog.From(LogLevel.Warning).Count);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("CHAMBER-B", 100u)]
    [InlineData("CHAMBER-A", 101u)]
    public async Task Another_subsystems_variable_or_another_variable_is_no_answer(string subsystem, uint variable)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = SubsystemPair.Start(answerEquipment: _ => new SecsMessage(18, 6, replyExpected: false)
        {
            Item = SecsItem.L(SecsItem.A(subsystem), SecsItem.U4(variable), SecsItem.A("22.5")),
        });
        await pair.OpenAsync();

        var thrown = await Assert.ThrowsAsync<SecsException>(
            async () => await pair.Host.ReadAsync(SubsystemId.Named("CHAMBER-A"), 100, token));

        Assert.Contains(subsystem, thrown.Message, StringComparison.Ordinal);
        Assert.Contains("VID 100", thrown.Message, StringComparison.Ordinal);
    }

    [Fact(Timeout = 15_000)]
    public async Task No_code_found_is_still_an_answer_and_a_condition_nobody_can_read_costs_itself()
    {
        var token = TestContext.Current.CancellationToken;

        await using var none = await AnsweringAsync(
            () => SecsItem.A("READER-1"), () => SecsItem.A(string.Empty), () => SecsItem.A("NO CODE"));
        await using var numbered = await AnsweringAsync(
            () => SecsItem.A("READER-1"), () => SecsItem.U4(7), () => SecsItem.F4(1.5f));

        var absent = await none.Host.ReadCodeAsync("READER-1", token);
        var read = await numbered.Host.ReadCodeAsync("READER-1", token);

        Assert.Equal((string.Empty, (byte)3, "NO CODE"), (absent.MaterialId, absent.Status, absent.Condition));
        Assert.Equal(("7", (byte)3, string.Empty), (read.MaterialId, read.Status, read.Condition));
    }
}
