// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.DependencyInjection;

namespace Barbatos.SecsGem.Recipes.UnitTests;

/// <summary>The container wiring.</summary>
public sealed class RecipeHostingTests
{
    [Fact]
    public async Task Each_registration_answers_what_it_should()
    {
        await using var asking = Build(static builder => builder.AddRecipes());
        await using var namespaces = Build(static builder => builder.AddRecipeNamespaces(new Namespaces()));
        await using var executor = Build(static builder => builder.AddRecipeExecutor(new Machine()));
        await using var both = Build(static builder => builder.AddRecipes().AddRecipeExecutor(static _ => new Machine()).AddRecipeNamespaces(static _ => new Namespaces()));

        for (byte function = 0; function <= 60; function++)
        {
            var isNamespace = function is >= 3 and <= 25 && function % 2 == 1;
            var isExecutor = function is 27 or 29 or 31 or 33 or 35 or 49 or 51;
            var isEither = function is 1 or 53;

            Assert.Equal(isEither, Answers(asking, 15, function));
            Assert.Equal(isEither || isNamespace, Answers(namespaces, 15, function));
            Assert.Equal(isEither || isExecutor, Answers(executor, 15, function));
            Assert.Equal(isEither || isNamespace || isExecutor, Answers(both, 15, function));
            Assert.Equal(function == 25, Answers(asking, 6, function));
        }

        static bool Answers(ServiceProvider provider, byte stream, byte function)
            => provider.GetRequiredService<ISecsMessageRouter>().TryGetHandler(stream, function, out _);
    }

    [Fact]
    public async Task A_store_that_was_handed_over_is_not_the_containers_to_dispose()
    {
        var token = TestContext.Current.CancellationToken;
        using var mine = new RecipeStore();
        RecipeStore? theirs = null;

        await using (var provider = Build(builder => builder.AddRecipeExecutor(mine).AddRecipeExecutor(new Machine())))
        {
            Assert.Same(mine, provider.GetRequiredService<IRecipeExecutor>());
        }

        await using (var provider = Build(builder => builder.AddRecipeExecutor(_ => theirs = new RecipeStore())))
        {
            var made = provider.GetRequiredService<IRecipeExecutor>();

            Assert.Same(theirs, made);
        }

        await mine.DownloadAsync(Make.Recipe("A"), true, token);
        await Assert.ThrowsAsync<ObjectDisposedException>(async () => await theirs!.DownloadAsync(Make.Recipe("A"), true, token));
    }

    [Fact(Timeout = 15_000)]
    public async Task What_is_in_the_container_is_what_is_used()
    {
        var token = TestContext.Current.CancellationToken;
        var (active, passive) = InMemorySecsTransport.CreatePair();
        var large = new Machine();
        var namespaces = new Namespaces();

        await using var host = Build(static builder => builder.AddRecipes(), active);
        await using var machine = Build(
            builder =>
            {
                builder.Services.AddSingleton<ILargeRecipeService>(large);
                builder.AddRecipeExecutor(static _ => new RecipeStore()).AddRecipeNamespaces(namespaces);
            },
            passive);

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(token);
        var hostLink = host.GetRequiredService<HsmsConnection>();
        var machineLink = machine.GetRequiredService<HsmsConnection>();
        var running = Task.WhenAll(hostLink.RunAsync(stop.Token), machineLink.RunAsync(stop.Token));

        await RecipePair.WaitUntilAsync(() => hostLink.IsSelected && machineLink.IsSelected, "both ends to be selected");

        var peer = host.GetRequiredService<RecipePeer>();
        var told = 0;
        peer.Notified += (_, _) => told++;

        Assert.Equal("A", (await peer.DownloadAsync(Make.Recipe("A"), false, token)).RecipeId);
        Assert.Equal(LargeRecipeAcknowledgement.WillBePerformed, await peer.OfferLargeAsync("A", false, token));
        Assert.True((await peer.GetSpaceAsync("N", token)).Reply.IsSuccessful);
        Assert.Equal(["space of N"], namespaces.Seen);

        await machine.GetRequiredService<RecipePeer>().NotifyAsync(new RecipeNotification { Specification = "A", Change = RecipeChange.Stored }, token);
        Assert.Equal(1, told);

        await stop.CancelAsync();
        await running;
    }

    [Fact]
    public void Null_arguments_throw()
    {
        var builder = new ServiceCollection().AddSecsGem().UseInMemoryTransport();

        Assert.Throws<ArgumentNullException>("builder", static () => RecipeServiceCollectionExtensions.AddRecipes(null!));
        Assert.Throws<ArgumentNullException>("builder", static () => RecipeServiceCollectionExtensions.AddRecipeExecutor(null!, new Machine()));
        Assert.Throws<ArgumentNullException>("builder", static () => RecipeServiceCollectionExtensions.AddRecipeNamespaces(null!, new Namespaces()));
        Assert.Throws<ArgumentNullException>("executor", () => builder.AddRecipeExecutor((IRecipeExecutor)null!));
        Assert.Throws<ArgumentNullException>("executor", () => builder.AddRecipeExecutor((Func<IServiceProvider, IRecipeExecutor>)null!));
        Assert.Throws<ArgumentNullException>("namespaces", () => builder.AddRecipeNamespaces((IRecipeNamespaceService)null!));
        Assert.Throws<ArgumentNullException>("namespaces", () => builder.AddRecipeNamespaces((Func<IServiceProvider, IRecipeNamespaceService>)null!));
    }

    private static ServiceProvider Build(Action<ISecsGemBuilder> configure, ISecsTransport? transport = null)
    {
        var services = new ServiceCollection();

        configure(services.AddSecsGem().UseInMemoryTransport());

        if (transport is not null)
        {
            services.AddSingleton(transport);
        }

        return services.BuildServiceProvider();
    }
}
