// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.DependencyInjection;

namespace Barbatos.SecsGem.ItemTransfer.UnitTests;

/// <summary>The container wiring of the two ends.</summary>
public sealed class ItemTransferHostingTests
{
    [Fact]
    public async Task Each_end_answers_what_it_should()
    {
        await using var host = Build(static builder => builder.AddItemTransferHost(Items.Store()));
        await using var machine = Build(static builder => builder.AddItemTransferEquipment(Items.Store()));

        Assert.Equal(ItemTransferRole.Host, host.GetRequiredService<ItemTransferPeer>().Role);
        Assert.Equal(ItemTransferRole.Equipment, machine.GetRequiredService<ItemTransferPeer>().Role);

        for (byte function = 1; function <= 20; function++)
        {
            Assert.Equal(function % 2 == 1, machine.GetRequiredService<ISecsMessageRouter>().TryGetHandler(21, function, out _));
            Assert.Equal(function % 2 == 1 && function != 11, host.GetRequiredService<ISecsMessageRouter>().TryGetHandler(21, function, out _));
        }
    }

    [Fact]
    public async Task A_store_somebody_registered_first_is_the_one_that_is_used()
    {
        var mine = Items.Store();
        var made = 0;

        await using var given = Build(builder => builder.AddItemTransferHost(mine));
        await using var first = Build(
            builder => builder.AddItemTransferEquipment(_ =>
            {
                made++;
                return Items.Store();
            }),
            services => services.AddSingleton<IItemStore>(mine));
        await using var built = Build(builder => builder.AddItemTransferEquipment(_ =>
        {
            made++;
            return Items.Store();
        }));

        Assert.Same(mine, given.GetRequiredService<IItemStore>());
        Assert.Same(mine, first.GetRequiredService<IItemStore>());
        Assert.NotNull(first.GetRequiredService<ItemTransferPeer>());
        Assert.Equal(0, made);
        Assert.NotNull(built.GetRequiredService<ItemTransferPeer>());
        Assert.Same(built.GetRequiredService<IItemStore>(), built.GetRequiredService<IItemStore>());
        Assert.Equal(1, made);
    }

    [Fact]
    public async Task A_store_that_was_handed_over_is_not_the_containers_to_dispose()
    {
        using var directory = new TemporaryDirectory();
        using var mine = new ItemFileStore(directory.Path, Items.Types);
        ItemFileStore? theirs = null;

        await using (var provider = Build(builder => builder.AddItemTransferHost(mine)))
        {
            Assert.Same(mine, provider.GetRequiredService<IItemStore>());
        }

        await using (var provider = Build(builder => builder.AddItemTransferHost(_ => theirs = new ItemFileStore(directory.Path, Items.Types))))
        {
            var made = provider.GetRequiredService<IItemStore>();

            Assert.Same(theirs, made);
        }

        Assert.True((await mine.PutAsync(Items.Of("A", "1"), TestContext.Current.CancellationToken)).IsAccepted);
        await Assert.ThrowsAsync<ObjectDisposedException>(async () => await theirs!.PutAsync(Items.Of("A", "1"), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task One_end_twice_is_one_end_and_both_ends_are_a_mistake()
    {
        await using var provider = Build(static builder => builder.AddItemTransferHost(Items.Store()).AddItemTransferHost(Items.Store()));

        Assert.NotNull(provider.GetRequiredService<ItemTransferPeer>());
        Assert.NotNull(provider.GetRequiredService<ISecsMessageRouter>());

        var builder = new ServiceCollection().AddSecsGem().UseInMemoryTransport().AddItemTransferHost(Items.Store());

        Assert.Throws<InvalidOperationException>(() => builder.AddItemTransferEquipment(Items.Store()));
    }

    [Fact(Timeout = 15_000)]
    public async Task What_is_configured_is_what_is_used()
    {
        var token = TestContext.Current.CancellationToken;
        var (active, passive) = InMemorySecsTransport.CreatePair();
        var kept = Items.Store();

        await using var host = Build(
            static builder => builder.AddItemTransferHost(Items.Store(), static options =>
            {
                options.PartSize = 2;
                options.SendsMarkers = false;
            }),
            transport: active);
        await using var machine = Build(
            builder => builder.AddItemTransferEquipment(kept),
            transport: passive);

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(token);
        var hostLink = host.GetRequiredService<HsmsConnection>();
        var machineLink = machine.GetRequiredService<HsmsConnection>();
        var running = Task.WhenAll(hostLink.RunAsync(stop.Token), machineLink.RunAsync(stop.Token));

        await ItemPair.WaitUntilAsync(() => hostLink.IsSelected && machineLink.IsSelected, "both ends to be selected");

        var before = hostLink.FastPathFrames + hostLink.SlowPathFrames;

        Assert.True((await host.GetRequiredService<ItemTransferPeer>().SendInPartsAsync(Items.Of("A", "abcde"), token)).IsAccepted);
        Assert.Equal("abcde", (await kept.GetAsync(Items.Program, "A", token)).Item!.Content.Text());

        // One answer to the question and one to each of three parts, with nothing after.
        Assert.Equal(4, hostLink.FastPathFrames + hostLink.SlowPathFrames - before);

        await stop.CancelAsync();
        await running;
    }

    [Fact]
    public void Null_arguments_throw()
    {
        var builder = new ServiceCollection().AddSecsGem().UseInMemoryTransport();

        Assert.Throws<ArgumentNullException>("builder", static () => ItemTransferServiceCollectionExtensions.AddItemTransferHost(null!, Items.Store()));
        Assert.Throws<ArgumentNullException>("builder", static () => ItemTransferServiceCollectionExtensions.AddItemTransferEquipment(null!, Items.Store()));
        Assert.Throws<ArgumentNullException>("store", () => builder.AddItemTransferHost((IItemStore)null!));
        Assert.Throws<ArgumentNullException>("store", () => builder.AddItemTransferEquipment((IItemStore)null!));
        Assert.Throws<ArgumentNullException>("store", () => builder.AddItemTransferHost((Func<IServiceProvider, IItemStore>)null!));
    }

    private static ServiceProvider Build(Action<ISecsGemBuilder> configure, Action<IServiceCollection>? before = null, ISecsTransport? transport = null)
    {
        var services = new ServiceCollection();

        before?.Invoke(services);

        configure(services.AddSecsGem().UseInMemoryTransport());

        if (transport is not null)
        {
            services.AddSingleton(transport);
        }

        return services.BuildServiceProvider();
    }
}
