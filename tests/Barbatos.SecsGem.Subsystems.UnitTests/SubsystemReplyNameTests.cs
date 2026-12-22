// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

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
