// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Recipes.UnitTests;

/// <summary>
/// A declared <c>LENGTH</c> is matched against the body that arrives, so one that is there is read
/// as itself or refuses the grant - where it used to be clamped onto 4294967295 or, when it was
/// not a number at all, read as nought.
/// </summary>
public sealed class RecipeLengthTests
{
    private const ulong PastAnyU4 = 0x1_0000_0000ul;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static async Task<byte?> AskAsync(RecipePair pair, byte stream, byte function, SecsItem body)
    {
        using var primary = new SecsMessage(stream, function, replyExpected: true) { Item = body };
        using var reply = await pair.HostLink.SendAsync(primary, Token);

        Assert.Equal(function + 1, reply.F);

        return reply.Item?.FirstValueOrDefault<byte>();
    }

    private static SecsItem[] Unreadable() => [SecsItem.U8(PastAnyU4), SecsItem.A("forty"), SecsItem.U4()];

    [Fact(Timeout = 15_000)]
    public async Task A_download_request_whose_length_is_there_and_unreadable_is_refused()
    {
        await using var pair = RecipePair.Start();
        pair.Store.AddNamespace("PROD");

        // So that the boundary below is refused for nothing but its reading.
        pair.Store.MaximumLength = uint.MaxValue;

        await pair.OpenAsync();

        // Clamped, the first granted a download of 4294967295 bytes - a body no host described and
        // the store then reserved. Read as nought, the other two granted an empty recipe, so the
        // real body would have been refused at S15F7 for a length nobody declared.
        foreach (var length in Unreadable())
        {
            Assert.Equal<byte?>(
                (byte)RecipeAcknowledgement.Rejected,
                await AskAsync(pair, 15, 5, SecsItem.L(SecsItem.A("PROD"), SecsItem.A("ETCH-7"), length)));
        }

        Assert.Equal(0, pair.Store.GrantedCount);

        await RecipePair.WaitUntilAsync(() => pair.EquipmentLog.From(LogLevel.Warning).Count >= 3, "the three refusals' warnings");
        Assert.All(
            pair.EquipmentLog.From(LogLevel.Warning),
            line => Assert.Contains("S15F5 arrived with a body this end could not read", line));

        // The largest U4, in a wider format, is a length like any other.
        Assert.Equal<byte?>(
            (byte)RecipeAcknowledgement.Accepted,
            await AskAsync(pair, 15, 5, SecsItem.L(SecsItem.A("PROD"), SecsItem.A("ETCH-7"), SecsItem.U8(uint.MaxValue))));

        Assert.Equal(1, pair.Store.GrantedCount);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_versioned_download_request_whose_length_is_unreadable_is_refused()
    {
        await using var pair = RecipePair.Start();
        pair.Store.AddNamespace("PROD");

        // So that the boundary below is refused for nothing but its reading.
        pair.Store.MaximumLength = uint.MaxValue;

        await pair.OpenAsync();

        // S20F9 always carries its length, so there is no short body to read as nought - every
        // reading that is not a U4 refuses, the same as S15F5's present one, which is what keeps
        // the two grants from disagreeing about one body.
        foreach (var length in Unreadable())
        {
            Assert.Equal<byte?>(
                (byte)RecipeAcknowledgement.Rejected,
                await AskAsync(pair, 20, 9, SecsItem.L(SecsItem.A("PROD"), SecsItem.A("ETCH-7"), SecsItem.A("v2"), length)));
        }

        Assert.Equal(0, pair.Store.GrantedCount);

        Assert.Equal<byte?>(
            (byte)RecipeAcknowledgement.Accepted,
            await AskAsync(pair, 20, 9, SecsItem.L(SecsItem.A("PROD"), SecsItem.A("ETCH-7"), SecsItem.A("v2"), SecsItem.U8(uint.MaxValue))));

        Assert.Equal(1, pair.Store.GrantedCount);
    }
}
