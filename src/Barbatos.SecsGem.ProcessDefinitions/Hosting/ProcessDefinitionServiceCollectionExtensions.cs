// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.ProcessDefinitions;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Adds recipe and parameter management - SECS-II stream 19 - to a connection built by <c>AddSecsGem</c>.</summary>
/// <remarks>
/// Each of these adds the one <see cref="PdePeer"/> of the connection, so a machine, which both has elements and
/// uses them, calls two of them. The containers go by stream 13: add <c>AddDataSets</c> of
/// <c>Barbatos.SecsGem.DataSets</c> too.
/// </remarks>
public static class ProcessDefinitionServiceCollectionExtensions
{
    /// <summary>Adds stream 19 to an end that only asks: a host without elements of its own.</summary>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> is <see langword="null"/>.</exception>
    /// <remarks>It answers <see cref="PdePeer.HandledMessages"/>, which are what the other end reports and inquires.</remarks>
    public static ISecsGemBuilder AddProcessDefinitions(this ISecsGemBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // Built by hand because all but the connection is optional: an application that never called AddLogging
        // still gets a working end.
        builder.Services.TryAddSingleton(static provider => new PdePeer(
            provider.GetRequiredService<HsmsConnection>(),
            provider.GetService<IPdeLibrary>(),
            provider.GetService<IPdeExecutor>(),
            provider.GetService<ILogger<PdePeer>>()));

        return builder.Declare(PdePeer.HandledMessages);
    }

    /// <summary>Adds stream 19 to an end that has elements.</summary>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <param name="library">Makes the library, which the container disposes. It is called once, and not if there is an <see cref="IPdeLibrary"/> in the container already.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> or <paramref name="library"/> is <see langword="null"/>.</exception>
    public static ISecsGemBuilder AddPdeLibrary(this ISecsGemBuilder builder, Func<IServiceProvider, IPdeLibrary> library)
    {
        ArgumentNullException.ThrowIfNull(library);

        return builder.Add(ServiceDescriptor.Singleton(library), PdePeer.LibraryMessages);
    }

    /// <summary>Adds stream 19 to a machine that uses elements.</summary>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <param name="executor">Makes the executor, which the container disposes. It is called once, and not if there is an <see cref="IPdeExecutor"/> in the container already.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> or <paramref name="executor"/> is <see langword="null"/>.</exception>
    public static ISecsGemBuilder AddPdeExecutor(this ISecsGemBuilder builder, Func<IServiceProvider, IPdeExecutor> executor)
    {
        ArgumentNullException.ThrowIfNull(executor);

        return builder.Add(ServiceDescriptor.Singleton(executor), PdePeer.ExecutorMessages);
    }

    private static ISecsGemBuilder Add(
        this ISecsGemBuilder builder,
        ServiceDescriptor service,
        IReadOnlyList<(byte Stream, byte Function)> messages)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAdd(service);

        return builder.AddProcessDefinitions().Declare(messages);
    }

    private static ISecsGemBuilder Declare(this ISecsGemBuilder builder, IReadOnlyList<(byte Stream, byte Function)> messages)
        => builder.DeclareOnce(messages, static provider =>
            (transaction, token) => provider.GetRequiredService<PdePeer>().HandleAsync(transaction, token));
}
