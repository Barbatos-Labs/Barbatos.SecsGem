// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.Recipes;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Adds recipes - SECS-II stream 15 - to a connection built by <c>AddSecsGem</c>.</summary>
/// <remarks>
/// Each of these adds the one <see cref="RecipePeer"/> of the connection, so an end that both has namespaces and
/// uses recipes calls two of them.
/// </remarks>
public static class RecipeServiceCollectionExtensions
{
    /// <summary>Adds recipes to an end that only asks: a host without recipe namespaces of its own.</summary>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> is <see langword="null"/>.</exception>
    /// <remarks>It answers <see cref="RecipePeer.HandledMessages"/>, which are what the other end reports.</remarks>
    public static ISecsGemBuilder AddRecipes(this ISecsGemBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // Built by hand because all but the connection is optional: an application that never called AddLogging
        // still gets a working end.
        builder.Services.TryAddSingleton(static provider => new RecipePeer(
            provider.GetRequiredService<HsmsConnection>(),
            provider.GetService<IRecipeNamespaceService>(),
            provider.GetService<IRecipeExecutor>(),
            provider.GetService<ILargeRecipeService>(),
            provider.GetService<ILogger<RecipePeer>>()));

        return builder.Declare(RecipePeer.HandledMessages);
    }

    /// <summary>Adds recipes to an end that has recipe namespaces.</summary>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <param name="namespaces">The namespaces. Whoever made it disposes it.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> or <paramref name="namespaces"/> is <see langword="null"/>.</exception>
    public static ISecsGemBuilder AddRecipeNamespaces(this ISecsGemBuilder builder, IRecipeNamespaceService namespaces)
    {
        ArgumentNullException.ThrowIfNull(namespaces);

        return builder.Add(ServiceDescriptor.Singleton(namespaces), RecipePeer.NamespaceMessages);
    }

    /// <summary>Adds recipes to an end that has recipe namespaces, over a service the container builds.</summary>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <param name="namespaces">Makes the service, which the container disposes. It is called once, and not if there is an <see cref="IRecipeNamespaceService"/> in the container already.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> or <paramref name="namespaces"/> is <see langword="null"/>.</exception>
    public static ISecsGemBuilder AddRecipeNamespaces(this ISecsGemBuilder builder, Func<IServiceProvider, IRecipeNamespaceService> namespaces)
    {
        ArgumentNullException.ThrowIfNull(namespaces);

        return builder.Add(ServiceDescriptor.Singleton(namespaces), RecipePeer.NamespaceMessages);
    }

    /// <summary>Adds recipes to a machine that uses them.</summary>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <param name="executor">What uses them: a <see cref="RecipeStore"/>, for one. Whoever made it disposes it.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> or <paramref name="executor"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// An <see cref="ILargeRecipeService"/> in the container answers S15F49 and F51. Without one they are refused.
    /// </remarks>
    public static ISecsGemBuilder AddRecipeExecutor(this ISecsGemBuilder builder, IRecipeExecutor executor)
    {
        ArgumentNullException.ThrowIfNull(executor);

        return builder.Add(ServiceDescriptor.Singleton(executor), RecipePeer.ExecutorMessages);
    }

    /// <summary>Adds recipes to a machine that uses them, over an executor the container builds.</summary>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <param name="executor">Makes the executor, which the container disposes. It is called once, and not if there is an <see cref="IRecipeExecutor"/> in the container already.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> or <paramref name="executor"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// An <see cref="ILargeRecipeService"/> in the container answers S15F49 and F51. Without one they are refused.
    /// </remarks>
    public static ISecsGemBuilder AddRecipeExecutor(this ISecsGemBuilder builder, Func<IServiceProvider, IRecipeExecutor> executor)
    {
        ArgumentNullException.ThrowIfNull(executor);

        return builder.Add(ServiceDescriptor.Singleton(executor), RecipePeer.ExecutorMessages);
    }

    private static ISecsGemBuilder Add(
        this ISecsGemBuilder builder,
        ServiceDescriptor service,
        IReadOnlyList<(byte Stream, byte Function)> messages)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAdd(service);

        return builder.AddRecipes().Declare(messages);
    }

    private static ISecsGemBuilder Declare(this ISecsGemBuilder builder, IReadOnlyList<(byte Stream, byte Function)> messages)
        => builder.DeclareOnce(messages, static provider =>
            (transaction, token) => provider.GetRequiredService<RecipePeer>().HandleAsync(transaction, token));
}
