// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Gem.UnitTests;

/// <summary>S1F4 and S2F14 carry values and no identifiers, so a list of another length is nobody's.</summary>
public sealed class GemPositionalReplyTests
{
    private static async Task<int> AskAsync(byte stream, ulong[] ids, SecsItem body)
    {
        var token = TestContext.Current.CancellationToken;

        await using var pair = GemPair.Start(answerEquipment: transaction =>
            transaction.S == stream && transaction.F == (stream == 1 ? 3 : 13)
                ? new SecsMessage(stream, (byte)(transaction.F + 1), replyExpected: false) { Item = body }
                : null);
        await pair.OpenAsync();

        using var reply = await GemPair.SentAsync(stream == 1
            ? pair.Host.ReadStatusAsync(ids, token)
            : pair.Host.ReadConstantsAsync(ids, token));

        return reply.Item!.Count;
    }

    [Theory(Timeout = 15_000)]
    [InlineData(1, "S1F4")]
    [InlineData(2, "S2F14")]
    public async Task One_value_too_few_or_too_many_is_no_answer(byte stream, string row)
    {
        _ = TestContext.Current.CancellationToken;

        var few = await Assert.ThrowsAsync<SecsException>(
            () => AskAsync(stream, [1, 2, 3], SecsItem.L(SecsItem.U4(10), SecsItem.U4(30))));
        var many = await Assert.ThrowsAsync<SecsException>(
            () => AskAsync(stream, [1], SecsItem.L(SecsItem.U4(10), SecsItem.U4(20))));

        Assert.Contains($"{row} carried 2 value(s) for 3 identifier(s)", few.Message, StringComparison.Ordinal);
        Assert.Contains("carried 2 value(s) for 1 identifier(s)", many.Message, StringComparison.Ordinal);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task As_many_as_were_asked_for_none_at_all_and_every_one_there_is_are_handed_over(byte stream)
    {
        _ = TestContext.Current.CancellationToken;

        // A variable the machine lacks keeps its place, so it is one of the two.
        Assert.Equal(2, await AskAsync(stream, [1, 2], SecsItem.L(SecsItem.U4(10), SecsItem.L())));
        Assert.Equal(0, await AskAsync(stream, [1, 2], SecsItem.L()));
        Assert.Equal(3, await AskAsync(stream, [], SecsItem.L(SecsItem.U4(1), SecsItem.U4(2), SecsItem.U4(3))));

        // One value that is itself a list is one value.
        Assert.Equal(1, await AskAsync(stream, [1], SecsItem.L(SecsItem.L(SecsItem.U4(1), SecsItem.U4(2)))));
    }
}
