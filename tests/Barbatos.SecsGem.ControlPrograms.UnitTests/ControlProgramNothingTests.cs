// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ControlPrograms.UnitTests;

/// <summary>
/// Null is the machine saying it does not have the program, and it is told from the reply's second
/// item being empty. One that is there and that this end cannot read is not empty.
/// </summary>
public sealed class ControlProgramNothingTests
{
    private static async Task<object?> FetchAsync(byte function, SecsItem second)
    {
        var token = TestContext.Current.CancellationToken;

        await using var pair = ControlProgramPair.Start(answer: _ => new SecsMessage(8, function, replyExpected: false)
        {
            Item = SecsItem.L(SecsItem.A("BOOT-A"), second),
        });

        await pair.OpenAsync();

        return function == 6
            ? await pair.Host.RequestAsync("BOOT-A", token)
            : await pair.Host.RevisionAsync("BOOT-A", token);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(6)]
    [InlineData(16)]
    public async Task A_program_this_host_cannot_read_is_not_one_the_machine_does_not_have(byte function)
    {
        _ = TestContext.Current.CancellationToken;

        foreach (var second in new[] { SecsItem.F4(1.5f), SecsItem.L(SecsItem.A("A"), SecsItem.A("B")) })
        {
            var thrown = await Assert.ThrowsAsync<SecsException>(() => FetchAsync(function, second));

            Assert.Contains($"S8F{function}", thrown.Message, StringComparison.Ordinal);
        }
    }

    [Theory(Timeout = 15_000)]
    [InlineData(6)]
    [InlineData(16)]
    public async Task An_empty_item_in_any_format_is_one_the_machine_does_not_have(byte function)
    {
        _ = TestContext.Current.CancellationToken;

        Assert.Null(await FetchAsync(function, SecsItem.L()));
        Assert.Null(await FetchAsync(function, SecsItem.U4()));
        Assert.Null(await FetchAsync(function, SecsItem.A(string.Empty)));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_revision_sent_as_spaces_is_still_no_revision_and_one_sent_as_a_number_is_its_digits()
    {
        _ = TestContext.Current.CancellationToken;

        Assert.Null(await FetchAsync(16, SecsItem.A("    ")));
        Assert.Equal("42", await FetchAsync(16, SecsItem.U4(42)));
    }

    [Theory(Timeout = 15_000)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_block_this_host_cannot_read_is_not_an_empty_one(bool readable)
    {
        var token = TestContext.Current.CancellationToken;

        await using var pair = ControlProgramPair.Start(answer: _ => new SecsMessage(8, 10, replyExpected: false)
        {
            Item = SecsItem.L(
                SecsItem.A("BOOT-A"),
                SecsItem.U4(1),
                SecsItem.Boolean(false),
                readable ? SecsItem.B() : SecsItem.U4(7)),
        });

        await pair.OpenAsync();

        if (readable)
        {
            Assert.True((await pair.Host.RequestBlockAsync("BOOT-A", 1, token))!.Body.IsEmpty);
            return;
        }

        // Appended as nothing, it was a program with a hole in it.
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.RequestBlockAsync("BOOT-A", 1, token));
    }
}
