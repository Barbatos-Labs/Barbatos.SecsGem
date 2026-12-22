// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ControlPrograms.UnitTests;

/// <summary>
/// A directory of n is n, or no answer. What a host does with one is compare it with its own, and
/// a program missing from it is one the machine does not have - so an entry this end could not read,
/// left out, was a claim the machine never made.
/// </summary>
public sealed class ControlProgramListingTests
{
    [Theory(Timeout = 15_000)]
    [InlineData("a blank name")]
    [InlineData("an empty name")]
    [InlineData("a wrapped blank")]
    [InlineData("a list of two")]
    [InlineData("an empty list")]
    [InlineData("a number of three values")]
    [InlineData("a negative number")]
    public async Task An_entry_with_no_name_is_no_answer(string shape)
    {
        var token = TestContext.Current.CancellationToken;

        SecsItem Entry() => shape switch
        {
            "a blank name" => SecsItem.A("   "),
            "an empty name" => SecsItem.A(string.Empty),
            "a wrapped blank" => SecsItem.L(SecsItem.A("   ")),
            "a list of two" => SecsItem.L(SecsItem.A("B"), SecsItem.A("C")),
            "an empty list" => SecsItem.L(),
            "a number of three values" => SecsItem.U4(7, 8, 9),
            _ => SecsItem.I4(-7),
        };

        var alone = false;

        await using var pair = ControlProgramPair.Start(answer: _ => new SecsMessage(8, 12, replyExpected: false)
        {
            Item = alone ? Entry() : SecsItem.L(SecsItem.A("A"), Entry(), SecsItem.A("D")),
        });

        await pair.OpenAsync();

        var thrown = await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.ListAsync(token));

        Assert.Contains("S8F12", thrown.Message, StringComparison.Ordinal);

        // On its own as well as in a list, where there is something in it to misread: a U4 of three
        // values read as the one program "7".
        if (shape is "a blank name" or "a number of three values" or "a negative number")
        {
            alone = true;
            await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.ListAsync(token));
        }
    }

    [Theory(Timeout = 15_000)]
    [InlineData("none")]
    [InlineData("an empty list")]
    [InlineData("an empty name")]
    public async Task A_reply_with_nothing_in_it_is_a_machine_with_none(string shape)
    {
        await using var pair = ControlProgramPair.Start(answer: _ => new SecsMessage(8, 12, replyExpected: false)
        {
            Item = shape switch { "none" => null, "an empty list" => SecsItem.L(), _ => SecsItem.A(string.Empty) },
        });

        await pair.OpenAsync();

        Assert.Empty(await pair.Host.ListAsync(TestContext.Current.CancellationToken));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_name_sent_as_a_number_is_still_its_digits()
    {
        await using var pair = ControlProgramPair.Start(answer: _ => new SecsMessage(8, 12, replyExpected: false)
        {
            Item = SecsItem.L(SecsItem.U4(7), SecsItem.L(SecsItem.U1(8)), SecsItem.A("BOOT-2  ")),
        });

        await pair.OpenAsync();

        Assert.Equal<string>(["7", "8", "BOOT-2"], await pair.Host.ListAsync(TestContext.Current.CancellationToken));
    }
}
