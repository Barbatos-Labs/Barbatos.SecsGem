// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ControlPrograms.UnitTests;

/// <summary>A <c>CPID</c> holding several numbers is not the program the first of them names.</summary>
public sealed class ControlProgramNameFieldTests
{
    [Fact(Timeout = 15_000)]
    public async Task A_request_naming_several_numbers_is_given_no_program()
    {
        var token = TestContext.Current.CancellationToken;
        var store = new ControlProgramInMemoryStore();
        store.Add("7", new byte[] { 1, 2, 3 });

        await using var pair = ControlProgramPair.Start(store);
        await pair.OpenAsync();

        using var several = new SecsMessage(8, 5, replyExpected: true) { Item = SecsItem.U4(7, 8) };
        using var refused = await pair.HostLink.SendAsync(several, token);

        Assert.DoesNotContain(refused.Item!.IsList ? refused.Item.Items.ToArray() : [], item => item.Format is SecsFormat.Binary && item.Count > 0);

        using var one = new SecsMessage(8, 5, replyExpected: true) { Item = SecsItem.U4(7) };
        using var given = await pair.HostLink.SendAsync(one, token);

        Assert.Equal(3, given.Item![1].Count);
    }
}
