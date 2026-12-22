// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Diagnostics.CodeAnalysis;
using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.Material;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Adds what a machine and a host say about material - SECS-II streams 3 and 4 - to a connection built by <c>AddSecsGem</c>.</summary>
/// <remarks>
/// Four things that go together or alone: material status, which has an equipment side and a host side;
/// the handshake at a port, which is the same at both ends; transfer jobs, with a side each; and what two
/// machines say to each other while they carry one out.
/// </remarks>
public static class MaterialServiceCollectionExtensions
{
    /// <summary>Adds the equipment side of material status, over an inventory in memory.</summary>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <remarks>An <see cref="IMaterialSource"/> already in the container is used instead.</remarks>
    public static ISecsGemBuilder AddMaterialEquipment(this ISecsGemBuilder builder)
        => builder.AddMaterialEquipment<MaterialInMemorySource>();

    /// <summary>Adds the equipment side of material status, over an inventory of your own.</summary>
    /// <typeparam name="TSource">What knows about the machine's material.</typeparam>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <remarks>
    /// Registers <see cref="MaterialEquipment"/>, the source as a singleton unless there is one, and a
    /// handler for each of <see cref="MaterialEquipment.HandledMessages"/>.
    /// </remarks>
    public static ISecsGemBuilder AddMaterialEquipment<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TSource>(
        this ISecsGemBuilder builder)
        where TSource : class, IMaterialSource
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAddSingleton<IMaterialSource, TSource>();

        // By hand, because the logger is optional: an application that never called AddLogging still
        // gets a working end.
        builder.Services.TryAddSingleton(provider => new MaterialEquipment(
            provider.GetRequiredService<IMaterialSource>(),
            provider.GetRequiredService<HsmsConnection>(),
            provider.GetService<ILogger<MaterialEquipment>>()));

        // Resolved inside the handler and not here: the end needs the connection, the connection needs
        // the router, and the router is what this is registered into.
        builder.DeclareOnce(MaterialEquipment.HandledMessages, static provider =>
            (transaction, token) => provider.GetRequiredService<MaterialEquipment>().HandleAsync(transaction, token));

        return builder;
    }

    /// <summary>Adds the host side of material status.</summary>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <remarks>Registers <see cref="MaterialHost"/> and a handler for each of <see cref="MaterialHost.HandledMessages"/>.</remarks>
    public static ISecsGemBuilder AddMaterialHost(this ISecsGemBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAddSingleton(provider => new MaterialHost(
            provider.GetRequiredService<HsmsConnection>(),
            provider.GetService<ILogger<MaterialHost>>()));

        builder.DeclareOnce(MaterialHost.HandledMessages, static provider =>
            (transaction, token) => provider.GetRequiredService<MaterialHost>().HandleAsync(transaction, token));

        return builder;
    }

    /// <summary>Adds the handshake at a port - S4F1 to S4F18 - for either end of it.</summary>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <remarks>
    /// Registers <see cref="MaterialHandoff"/> and a handler for each of
    /// <see cref="MaterialHandoff.HandledMessages"/>. It refuses material until
    /// <see cref="MaterialHandoff.AnswerOffer"/> and <see cref="MaterialHandoff.AnswerRequest"/> are set.
    /// </remarks>
    public static ISecsGemBuilder AddMaterialHandoff(this ISecsGemBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAddSingleton(provider => new MaterialHandoff(
            provider.GetRequiredService<HsmsConnection>(),
            provider.GetService<ILogger<MaterialHandoff>>()));

        builder.DeclareOnce(MaterialHandoff.HandledMessages, static provider =>
            (transaction, token) => provider.GetRequiredService<MaterialHandoff>().HandleAsync(transaction, token));

        return builder;
    }

    /// <summary>Adds transfer jobs for a machine that is given them.</summary>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <remarks>
    /// Registers <see cref="MaterialTransferJobs"/> and a handler for each of
    /// <see cref="MaterialTransferJobs.EquipmentMessages"/>. It refuses every job until
    /// <see cref="MaterialTransferJobs.AnswerCreate"/> is set.
    /// </remarks>
    public static ISecsGemBuilder AddMaterialTransferJobs(this ISecsGemBuilder builder)
        => AddTransferJobs(builder, MaterialTransferJobs.EquipmentMessages);

    /// <summary>Adds transfer jobs for a host that gives them.</summary>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <remarks>
    /// Registers <see cref="MaterialTransferJobs"/> and a handler for
    /// <see cref="MaterialTransferJobs.HostMessages"/>.
    /// </remarks>
    public static ISecsGemBuilder AddMaterialTransferJobHost(this ISecsGemBuilder builder)
        => AddTransferJobs(builder, MaterialTransferJobs.HostMessages);

    /// <summary>Adds what two machines say to each other during a transfer - S4F27 to S4F41 - for either of them.</summary>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <remarks>
    /// Registers <see cref="MaterialTransferPartner"/> and a handler for each of
    /// <see cref="MaterialTransferPartner.HandledMessages"/>. It goes on the link to the other machine,
    /// which is seldom the link to the host.
    /// </remarks>
    public static ISecsGemBuilder AddMaterialTransferPartner(this ISecsGemBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAddSingleton(provider => new MaterialTransferPartner(
            provider.GetRequiredService<HsmsConnection>(),
            provider.GetService<ILogger<MaterialTransferPartner>>()));

        builder.DeclareOnce(MaterialTransferPartner.HandledMessages, static provider =>
            (transaction, token) => provider.GetRequiredService<MaterialTransferPartner>().HandleAsync(transaction, token));

        return builder;
    }

    private static ISecsGemBuilder AddTransferJobs(
        ISecsGemBuilder builder,
        IReadOnlyList<(byte Stream, byte Function)> messages)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAddSingleton(provider => new MaterialTransferJobs(
            provider.GetRequiredService<HsmsConnection>(),
            provider.GetService<ILogger<MaterialTransferJobs>>()));

        builder.DeclareOnce(messages, static provider =>
            (transaction, token) => provider.GetRequiredService<MaterialTransferJobs>().HandleAsync(transaction, token));

        return builder;
    }
}
