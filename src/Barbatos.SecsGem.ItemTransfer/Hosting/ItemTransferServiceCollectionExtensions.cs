// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.ItemTransfer;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Adds item transfer - SECS-II stream 21 - to a connection built by <c>AddSecsGem</c>.</summary>
/// <remarks>
/// Both ends get an <see cref="ItemTransferPeer"/>. The machine's answers S21F11 as well, which deletes, and
/// the host's is the one that may send it.
/// </remarks>
public static class ItemTransferServiceCollectionExtensions
{
    /// <summary>Adds the host's end.</summary>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <param name="store">The items this end has. Whoever made it disposes it.</param>
    /// <param name="configure">Sets how items go in parts.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> or <paramref name="store"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The machine's end has been added to the same connection.</exception>
    public static ISecsGemBuilder AddItemTransferHost(
        this ISecsGemBuilder builder,
        IItemStore store,
        Action<ItemTransferOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(store);

        return builder.Add(ItemTransferRole.Host, ServiceDescriptor.Singleton(store), configure);
    }

    /// <summary>Adds the host's end over a store the container builds.</summary>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <param name="store">Makes the store, which the container disposes. It is called once, and not if there is an <see cref="IItemStore"/> in the container already.</param>
    /// <param name="configure">Sets how items go in parts.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> or <paramref name="store"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The machine's end has been added to the same connection.</exception>
    public static ISecsGemBuilder AddItemTransferHost(
        this ISecsGemBuilder builder,
        Func<IServiceProvider, IItemStore> store,
        Action<ItemTransferOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(store);

        return builder.Add(ItemTransferRole.Host, ServiceDescriptor.Singleton(store), configure);
    }

    /// <summary>Adds the machine's end.</summary>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <param name="store">The items this end has. Whoever made it disposes it.</param>
    /// <param name="configure">Sets how items go in parts.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> or <paramref name="store"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The host's end has been added to the same connection.</exception>
    public static ISecsGemBuilder AddItemTransferEquipment(
        this ISecsGemBuilder builder,
        IItemStore store,
        Action<ItemTransferOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(store);

        return builder.Add(ItemTransferRole.Equipment, ServiceDescriptor.Singleton(store), configure);
    }

    /// <summary>Adds the machine's end over a store the container builds.</summary>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <param name="store">Makes the store, which the container disposes. It is called once, and not if there is an <see cref="IItemStore"/> in the container already.</param>
    /// <param name="configure">Sets how items go in parts.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> or <paramref name="store"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The host's end has been added to the same connection.</exception>
    public static ISecsGemBuilder AddItemTransferEquipment(
        this ISecsGemBuilder builder,
        Func<IServiceProvider, IItemStore> store,
        Action<ItemTransferOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(store);

        return builder.Add(ItemTransferRole.Equipment, ServiceDescriptor.Singleton(store), configure);
    }

    private static ISecsGemBuilder Add(
        this ISecsGemBuilder builder,
        ItemTransferRole role,
        ServiceDescriptor store,
        Action<ItemTransferOptions>? configure)
    {
        ArgumentNullException.ThrowIfNull(builder);

        if (builder.Services.Any(service => service.ImplementationInstance is Added added && added.Role != role))
        {
            throw new InvalidOperationException("A connection has one end here. It cannot be the host's and the machine's.");
        }

        var options = new ItemTransferOptions();
        configure?.Invoke(options);

        builder.Services.TryAddSingleton(new Added(role));
        builder.Services.TryAdd(store);

        // Built by hand because the logger is optional: an application that never called AddLogging still
        // gets a working end.
        builder.Services.TryAddSingleton(provider => new ItemTransferPeer(
            role,
            provider.GetRequiredService<HsmsConnection>(),
            provider.GetRequiredService<IItemStore>(),
            options,
            provider.GetService<TimeProvider>(),
            provider.GetService<ILogger<ItemTransferPeer>>()));

        builder.DeclareOnce(ItemTransferPeer.HandledMessages(role), static provider =>
            (transaction, token) => provider.GetRequiredService<ItemTransferPeer>().HandleAsync(transaction, token));

        return builder;
    }

    /// <summary>Remembers which end was added.</summary>
    private sealed record Added(ItemTransferRole Role);
}
