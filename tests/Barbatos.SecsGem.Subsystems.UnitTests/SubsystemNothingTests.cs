// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Subsystems.UnitTests;

/// <summary>
/// S18F4 and S18F6 say "no such thing" with an empty item, so an item that is there and that this
/// end cannot read is not that - and S18F7 clears a variable with one, which is worse.
/// </summary>
public sealed class SubsystemNothingTests
{
    private static async Task<string?> FetchAsync(byte function, SecsItem last)
    {
        var token = TestContext.Current.CancellationToken;

        await using var pair = SubsystemPair.Start(answerEquipment: _ => new SecsMessage(18, function, replyExpected: false)
        {
            Item = function == 4
                ? SecsItem.L(SecsItem.A("CHAMBER-A"), last)
                : SecsItem.L(SecsItem.A("CHAMBER-A"), SecsItem.U4(12), last),
        });

        await pair.OpenAsync();

        var id = SubsystemId.Named("CHAMBER-A");

        return function == 4
            ? await pair.Host.StatusAsync(id, token)
            : await pair.Host.ReadAsync(id, 12, token);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(4)]
    [InlineData(6)]
    public async Task A_value_this_host_cannot_read_is_not_one_the_machine_does_not_have(byte function)
    {
        _ = TestContext.Current.CancellationToken;

        foreach (var last in new[] { SecsItem.F4(1.5f), SecsItem.L(SecsItem.A("A"), SecsItem.A("B")) })
        {
            var thrown = await Assert.ThrowsAsync<SecsException>(() => FetchAsync(function, last));

            Assert.Contains($"S18F{function}", thrown.Message, StringComparison.Ordinal);
        }
    }

    [Theory(Timeout = 15_000)]
    [InlineData(4)]
    [InlineData(6)]
    public async Task An_empty_value_in_any_format_is_one_the_machine_does_not_have(byte function)
    {
        _ = TestContext.Current.CancellationToken;

        Assert.Null(await FetchAsync(function, SecsItem.L()));
        Assert.Null(await FetchAsync(function, SecsItem.U4()));
        Assert.Null(await FetchAsync(function, SecsItem.A("   ")));
        Assert.Equal("42", await FetchAsync(function, SecsItem.U4(42)));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_write_whose_value_cannot_be_read_does_not_clear_the_variable()
    {
        var token = TestContext.Current.CancellationToken;
        var chamber = SubsystemId.Named("CHAMBER-A");

        var store = new SubsystemInMemoryStore();
        store.Add(chamber, "Chamber A", "Idle");
        store.Set(chamber, 12, "300");

        await using var pair = SubsystemPair.Start(store);
        await pair.OpenAsync();

        using var refused = await pair.HostLink.SendAsync(Write(SecsItem.F4(1.5f)), token);

        Assert.Equal((byte)SubsystemAcknowledgement.ValueOutOfRange, refused.Item!.Items[^1].FirstValueOrDefault<byte>());

        // Named, because the subsystem was read: which write was refused is not a guess.
        Assert.Equal("CHAMBER-A", refused.Item.Items[0].GetString());
        Assert.Equal("300", await pair.Host.ReadAsync(chamber, 12, token));

        // An empty value is a value, and clearing a variable is what a host sends one for.
        using var cleared = await pair.HostLink.SendAsync(Write(SecsItem.A(string.Empty)), token);

        Assert.Equal((byte)SubsystemAcknowledgement.Accepted, cleared.Item!.Items[^1].FirstValueOrDefault<byte>());
    }

    private static SecsMessage Write(SecsItem value) => new(18, 7, replyExpected: true)
    {
        Item = SecsItem.L(SecsItem.A("CHAMBER-A"), SecsItem.U4(12), value),
    };
}
