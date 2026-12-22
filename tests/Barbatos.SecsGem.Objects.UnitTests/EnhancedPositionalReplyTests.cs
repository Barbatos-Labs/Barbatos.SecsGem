// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Objects.UnitTests;

/// <summary>Values with no identifiers beside them are the ones asked for, or they are nobody's.</summary>
public sealed class EnhancedPositionalReplyTests
{
    private static async Task<(int Returned, int Read)> AskAsync(byte function, uint[] ids, params uint[] values)
    {
        var token = TestContext.Current.CancellationToken;

        await using var pair = EnhancedPair.Start(answer: _ => new SecsMessage(2, (byte)(function + 1), replyExpected: false)
        {
            Item = SecsItem.L([.. values.Select(value => SecsItem.U4(value))]),
        });
        await pair.OpenAsync();

        var read = -1;
        var returned = await (function switch
        {
            55 => pair.Host.GetEquipmentConstantsAsync("CHAMBER-A", ids, got => read = got.Count, token),
            57 => pair.Host.GetStatusVariablesAsync("CHAMBER-A", ids, got => read = got.Count, token),
            _ => pair.Host.GetDataVariablesAsync("CHAMBER-A", ids, got => read = got.Count, token),
        });

        return (returned, read);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(55)]
    [InlineData(57)]
    [InlineData(59)]
    public async Task One_value_too_few_or_too_many_is_no_answer(byte function)
    {
        _ = TestContext.Current.CancellationToken;

        // Two values for three variables: the second was read as variable 2's whichever was missing.
        var few = await Assert.ThrowsAsync<SecsException>(() => AskAsync(function, [1, 2, 3], 10, 30));
        var many = await Assert.ThrowsAsync<SecsException>(() => AskAsync(function, [1], 10, 20));

        Assert.Contains($"S2F{function + 1} carried 2 value(s) for 3 identifier(s)", few.Message, StringComparison.Ordinal);
        Assert.Contains("carried 2 value(s) for 1 identifier(s)", many.Message, StringComparison.Ordinal);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(55)]
    [InlineData(57)]
    [InlineData(59)]
    public async Task As_many_as_were_asked_for_none_at_all_and_every_one_there_is_are_answers(byte function)
    {
        _ = TestContext.Current.CancellationToken;

        Assert.Equal((2, 2), await AskAsync(function, [1, 2], 10, 20));
        Assert.Equal((0, 0), await AskAsync(function, [1, 2]));
        Assert.Equal((3, 3), await AskAsync(function, [], 10, 20, 30));
    }
}
