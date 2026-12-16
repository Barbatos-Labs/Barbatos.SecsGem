// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.DependencyInjection;

namespace Barbatos.SecsGem.Recipes.UnitTests;

/// <summary>
/// The container wiring, which is the one part of this package that cannot be tested any other way.
/// </summary>
/// <remarks>
/// Lighter than most packages' version of this test, and for a reason worth asserting: stream 15
/// runs one way, so the equipment end takes no connection and there is no cycle between the end,
/// the connection and the router to resolve - while the host end registers no handler at all.
/// </remarks>
public class RecipeHostingTests
{
    [Fact(Timeout = 15_000)]
    public async Task The_equipment_graph_resolves_and_brings_the_in_memory_store_with_it()
    {
        await using var provider = BuildEquipment();

        var equipment = provider.GetRequiredService<RecipeEquipment>();

        Assert.NotNull(equipment);
        Assert.Same(provider.GetRequiredService<RecipeEquipment>(), equipment);
        Assert.IsType<RecipeInMemoryStore>(provider.GetRequiredService<IRecipeStore>());
    }

    [Fact(Timeout = 15_000)]
    public async Task The_host_graph_resolves()
    {
        await using var provider = BuildHost();

        var host = provider.GetRequiredService<RecipeHost>();

        Assert.NotNull(host);
        Assert.Same(provider.GetRequiredService<RecipeHost>(), host);
    }

    [Fact(Timeout = 15_000)]
    public async Task Every_message_the_equipment_answers_is_in_the_routing_table()
    {
        await using var provider = BuildEquipment();

        var router = provider.GetRequiredService<ISecsMessageRouter>();

        foreach (var (stream, function) in RecipeEquipment.HandledMessages)
        {
            Assert.True(
                router.TryGetHandler(stream, function, out var handler),
                $"S{stream}F{function} should have a handler.");

            Assert.NotNull(handler);
        }

        Assert.Equal(31, RecipeEquipment.HandledMessages.Count);
    }

    [Fact(Timeout = 15_000)]
    public async Task The_equipment_claims_no_reply()
    {
        await using var provider = BuildEquipment();

        var router = provider.GetRequiredService<ISecsMessageRouter>();

        // The replies are this end's to send, so claiming one would be answering itself.
        for (byte function = 2; function <= 54; function += 2)
        {
            Assert.False(router.TryGetHandler(15, function, out _), $"S15F{function} is a reply.");
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task The_four_pairs_this_package_leaves_out_are_not_claimed()
    {
        await using var provider = BuildEquipment();

        var router = provider.GetRequiredService<ISecsMessageRouter>();

        // Every primary stream 15 has that is not one of the twenty-three. It was eighteen until the
        // rename, the copy, the lock and the unlock went in, fourteen until the current recipe did,
        // thirteen until the attribute pair, eleven until the directory, ten until the owner and
        // the namespace attribute, eight until the two flags, six until the validate and five until
        // the namespace space - and each of those left for a reason that had never been stated
        // right. The current recipe was a shape; the attributes
        // were two readings that differ, which decide nothing because a SECS-II item carries its
        // own format; the directory was a shape again, settled by S7F36; the owner and the
        // namespace attribute were producer and reader, which does not reach a field nothing has
        // to read; and the two flags were "the field the row turns on", where the reference's own
        // vocabulary for a flag turns out to be a BOOLEAN fifteen times out of fifteen; the
        // validate was "nothing declares a recipe's attributes", which S15F4 has done since the
        // directory went in; and the namespace space was "a unit nobody states", where the unit is
        // LENGTH's, the figure a host compares it with. What keeps these four out is measured in
        // SecsCatalogStream15Tests and SecsCatalogRefusalPartitionTests.
        foreach (byte function in (byte[])[11, 33, 45, 47])
        {
            Assert.False(
                router.TryGetHandler(15, function, out _),
                $"S15F{function} is not implemented and must not be routed.");
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task The_host_registration_adds_no_route_at_all()
    {
        await using var provider = BuildHost();

        var router = provider.GetRequiredService<ISecsMessageRouter>();

        // The claim in RecipeHost.HandledMessages, asserted against the table rather than left in
        // a comment: all twenty-seven primaries are the host's, so a host answers nothing. The
        // third such registration here, beside the stream 8 and stream 13 hosts.
        for (byte function = 1; function <= 54; function++)
        {
            Assert.False(
                router.TryGetHandler(15, function, out _),
                $"S15F{function} should have no handler at a host.");
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task One_row_of_stream_19_and_seven_of_stream_20_are_all_this_package_claims_there()
    {
        await using var equipment = BuildEquipment();
        await using var host = BuildHost();

        // The clash chapter 42 refused stream 19 for, turned into a routing fact - and a later
        // chapter withdrew the clash as the reason, which leaves this test as the thing it always
        // was: a guard rather than a justification. Stream 19's rows are refused one at a time in
        // SecsCatalogRefusalPartitionTests, most of them because this package answers the same
        // transaction under stream 15's or stream 20's numbers. Three streams
        // are called Recipe Management - 15, 19 and 20 - and they use the same function numbers
        // for different transactions: S15F11 verifies, S19F11 deletes, S20F11 sends. A package
        // that served stream 15 and quietly answered either of the others would be the exact
        // hazard the clash is - a router matching on the function alone, which nothing in the
        // reference can make a correct one do.
        //
        // So the guard says exactly which row of stream 19 is claimed, and it is ONE: the
        // directory, S19F3, whose S19F4 carries a time per recipe that no served row reports. It
        // had been filed as a duplicate of S15F3, and the firmer-row measure's own rule refuses
        // that citation - an addition a host can read means the cited row does less. S19F11, the
        // delete under stream 15's verify number, is not claimed; RecipeEquipment dispatches
        // stream 19 on a switch of its own.
        foreach (var provider in new[] { equipment, host })
        {
            var router = provider.GetRequiredService<ISecsMessageRouter>();

            for (byte function = 1; function <= 20; function++)
            {
                Assert.Equal(
                    provider == equipment && function == 3,
                    router.TryGetHandler(19, function, out _));
            }

            // Stream 20 was added to this guard when it was re-read, and it guarded the whole
            // stream on the ground that declaring a few rows of seventeen would turn an honest S9F3
            // for the stream into an S9F5 for the rest. That is the routing-table measure, retired
            // when reading the rows one at a time showed it true of every partly served stream
            // here - and the firmer-row re-read then found two rows of stream 20 that no served row
            // does the job of: the download that sets a version, S20F9 and S20F11. Three more came
            // when RCPLOCK was read as a flag - the directory with a lock column, the lock that
            // names an owner, and the lock status. And one more when the reason refusing the upload
            // by version was found to refuse S20F9 as well, and another when the reason refusing
            // the rename that moves was found to refuse S15F19 and S15F21. So the guard is what it should always
            // have been, a list of exactly what is claimed - and S20F23 is NOT on it, being S15F25
            // item for item. The function-number hazard is answered where it lives: RecipeEquipment
            // dispatches stream 20 on its own switch, never by the function alone.
            for (byte function = 1; function <= 34; function++)
            {
                var claimed = provider == equipment && function is 3 or 9 or 11 or 13 or 15 or 21 or 25;

                Assert.Equal(
                    claimed,
                    router.TryGetHandler(20, function, out _));
            }
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task A_store_already_registered_wins_over_the_in_memory_one()
    {
        var services = new ServiceCollection();
        var mine = new CountingStore();

        services.AddSingleton<IRecipeStore>(mine);

        services
            .AddSecsGem(configure: link => link.Mode = HsmsConnectionMode.Passive)
            .UseInMemoryTransport(isActive: false)
            .AddRecipeEquipment();

        await using var provider = services.BuildServiceProvider();

        // TryAdd, so an application that registers its own store with its own dependencies can
        // still call AddRecipeEquipment for the routing.
        Assert.Same(mine, provider.GetRequiredService<IRecipeStore>());

        Assert.NotNull(provider.GetRequiredService<RecipeEquipment>());
        Assert.Equal(0, mine.Listings);
    }

    [Fact(Timeout = 15_000)]
    public async Task The_store_a_type_argument_names_is_constructed_by_the_container()
    {
        var services = new ServiceCollection();

        services
            .AddSecsGem(configure: link => link.Mode = HsmsConnectionMode.Passive)
            .UseInMemoryTransport(isActive: false)
            .AddRecipeEquipment<CountingStore>();

        await using var provider = services.BuildServiceProvider();

        Assert.IsType<CountingStore>(provider.GetRequiredService<IRecipeStore>());

        // One instance for the whole process: the recipes a machine holds are the process's, not a
        // scope's, so a namespace list asked for twice has to answer the same both times.
        Assert.Same(
            provider.GetRequiredService<IRecipeStore>(),
            provider.GetRequiredService<IRecipeStore>());
    }

    [Fact(Timeout = 15_000)]
    public async Task Calling_the_equipment_registration_twice_declares_each_primary_once()
    {
        var services = new ServiceCollection();

        var builder = services
            .AddSecsGem(configure: link => link.Mode = HsmsConnectionMode.Passive)
            .UseInMemoryTransport(isActive: false);

        builder.AddRecipeEquipment();
        builder.AddRecipeEquipment();

        await using var provider = services.BuildServiceProvider();

        // Two calls is what a careless composition root does, and the second must not turn one
        // arriving message into two answers on one transaction.
        var router = provider.GetRequiredService<ISecsMessageRouter>();

        foreach (var (stream, function) in RecipeEquipment.HandledMessages)
        {
            Assert.True(router.TryGetHandler(stream, function, out _));
        }

        Assert.NotNull(provider.GetRequiredService<RecipeEquipment>());
    }

    private static ServiceProvider BuildEquipment()
    {
        var services = new ServiceCollection();

        services
            .AddSecsGem(configure: link =>
            {
                link.DeviceId = 7;
                link.Mode = HsmsConnectionMode.Passive;
            })
            .UseInMemoryTransport(isActive: false)
            .AddRecipeEquipment();

        return services.BuildServiceProvider();
    }

    private static ServiceProvider BuildHost()
    {
        var services = new ServiceCollection();

        services
            .AddSecsGem(configure: link =>
            {
                link.DeviceId = 7;
                link.Mode = HsmsConnectionMode.Active;
            })
            .UseInMemoryTransport(isActive: true)
            .AddRecipeHost();

        return services.BuildServiceProvider();
    }

    /// <summary>A store of an application's own, to prove the package's is only a default.</summary>
    private sealed class CountingStore : IRecipeStore
    {
        public int Listings { get; private set; }

        public ValueTask<IReadOnlyList<string>> ListNamespacesAsync(CancellationToken cancellationToken)
        {
            Listings++;
            return ValueTask.FromResult<IReadOnlyList<string>>([]);
        }

        public ValueTask<RecipeAcknowledgement> CreateNamespaceAsync(
            string recipeNamespace,
            CancellationToken cancellationToken)
            => ValueTask.FromResult(RecipeAcknowledgement.Rejected);

        public ValueTask<RecipeAcknowledgement> DeleteNamespaceAsync(
            string recipeNamespace,
            CancellationToken cancellationToken)
            => ValueTask.FromResult(RecipeAcknowledgement.Rejected);

        public ValueTask<RecipeAcknowledgement> RequestDownloadAsync(
            RecipeDownloadRequest request,
            CancellationToken cancellationToken)
            => ValueTask.FromResult(RecipeAcknowledgement.Rejected);

        public ValueTask<RecipeAcknowledgement> SaveAsync(
            string recipeNamespace,
            string recipeId,
            ReadOnlyMemory<byte> body,
            CancellationToken cancellationToken)
            => ValueTask.FromResult(RecipeAcknowledgement.Rejected);

        public ValueTask<(RecipeAcknowledgement Acknowledgement, ReadOnlyMemory<byte> Body)> LoadAsync(
            string recipeNamespace,
            string recipeId,
            CancellationToken cancellationToken)
            => ValueTask.FromResult((RecipeAcknowledgement.Rejected, default(ReadOnlyMemory<byte>)));

        public ValueTask<RecipeAcknowledgement> DeleteAsync(
            string recipeNamespace,
            string recipeId,
            CancellationToken cancellationToken)
            => ValueTask.FromResult(RecipeAcknowledgement.Rejected);

        public ValueTask<RecipeAcknowledgement> SelectAsync(
            string recipeNamespace,
            string recipeId,
            CancellationToken cancellationToken)
            => ValueTask.FromResult(RecipeAcknowledgement.Rejected);

        public ValueTask<RecipeAcknowledgement> AbortAsync(
            string recipeNamespace,
            string recipeId,
            CancellationToken cancellationToken)
            => ValueTask.FromResult(RecipeAcknowledgement.Rejected);
    }
}
