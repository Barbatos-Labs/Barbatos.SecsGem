// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.DataSets;
using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Adds data sets and tables - SECS-II stream 13 - to a connection built by <c>AddSecsGem</c>.</summary>
/// <remarks>A host and a machine add the same thing, because every message goes either way.</remarks>
public static class DataSetServiceCollectionExtensions
{
    /// <summary>Adds data sets, and the large process programs of S7F37 to F44.</summary>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <param name="store">The data sets this end has. Whoever made it disposes it.</param>
    /// <param name="configure">Sets how data sets are read, and how many may be open.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> or <paramref name="store"/> is <see langword="null"/>.</exception>
    public static ISecsGemBuilder AddDataSets(
        this ISecsGemBuilder builder,
        IDataSetStore store,
        Action<DataSetOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(store);

        return builder.Add(ServiceDescriptor.Singleton(store), configure);
    }

    /// <summary>Adds data sets over a store the container builds.</summary>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <param name="store">Makes the store, which the container disposes. It is called once, and not if there is an <see cref="IDataSetStore"/> in the container already.</param>
    /// <param name="configure">Sets how data sets are read, and how many may be open.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> or <paramref name="store"/> is <see langword="null"/>.</exception>
    public static ISecsGemBuilder AddDataSets(
        this ISecsGemBuilder builder,
        Func<IServiceProvider, IDataSetStore> store,
        Action<DataSetOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(store);

        return builder.Add(ServiceDescriptor.Singleton(store), configure);
    }

    /// <summary>Adds tables to an end that only asks for them and sends them.</summary>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> is <see langword="null"/>.</exception>
    /// <remarks>S13F11, F13 and F15 are answered S9F5 at this end.</remarks>
    public static ISecsGemBuilder AddDataTables(this ISecsGemBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // Built by hand because the logger is optional: an application that never called AddLogging still
        // gets a working end.
        builder.Services.TryAddSingleton(static provider => new DataTablePeer(
            provider.GetRequiredService<HsmsConnection>(),
            provider.GetService<IDataTableService>(),
            provider.GetService<ILogger<DataTablePeer>>()));

        return builder;
    }

    /// <summary>Adds tables to an end that has some.</summary>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <param name="tables">The tables this end has. Whoever made it disposes it.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> or <paramref name="tables"/> is <see langword="null"/>.</exception>
    public static ISecsGemBuilder AddDataTables(this ISecsGemBuilder builder, IDataTableService tables)
    {
        ArgumentNullException.ThrowIfNull(tables);

        return builder.AddTables(ServiceDescriptor.Singleton(tables));
    }

    /// <summary>Adds tables to an end that has some, over a service the container builds.</summary>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <param name="tables">Makes the service, which the container disposes. It is called once, and not if there is an <see cref="IDataTableService"/> in the container already.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> or <paramref name="tables"/> is <see langword="null"/>.</exception>
    public static ISecsGemBuilder AddDataTables(this ISecsGemBuilder builder, Func<IServiceProvider, IDataTableService> tables)
    {
        ArgumentNullException.ThrowIfNull(tables);

        return builder.AddTables(ServiceDescriptor.Singleton(tables));
    }

    private static ISecsGemBuilder Add(this ISecsGemBuilder builder, ServiceDescriptor store, Action<DataSetOptions>? configure)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var options = new DataSetOptions();
        configure?.Invoke(options);

        builder.Services.TryAdd(store);
        builder.Services.TryAddSingleton(provider => new DataSetPeer(
            provider.GetRequiredService<HsmsConnection>(),
            provider.GetRequiredService<IDataSetStore>(),
            options,
            provider.GetService<TimeProvider>(),
            provider.GetService<ILogger<DataSetPeer>>()));

        builder.DeclareOnce(DataSetPeer.HandledMessages, static provider =>
            (transaction, token) => provider.GetRequiredService<DataSetPeer>().HandleAsync(transaction, token));

        return builder;
    }

    private static ISecsGemBuilder AddTables(this ISecsGemBuilder builder, ServiceDescriptor tables)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAdd(tables);
        builder.AddDataTables();

        builder.DeclareOnce(DataTablePeer.HandledMessages, static provider =>
            (transaction, token) => provider.GetRequiredService<DataTablePeer>().HandleAsync(transaction, token));

        return builder;
    }
}
