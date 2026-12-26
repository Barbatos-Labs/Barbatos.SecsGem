// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Diagnostics.CodeAnalysis;
using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.Subsystems;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Adds subsystem control and data - SECS-II stream 18 - to a connection built by <c>AddSecsGem</c>.</summary>
/// <remarks>
/// The two ends are not alike: the host asks all eight questions and the subsystem answers them. No other
/// package here answers stream 18.
/// </remarks>
public static class SubsystemServiceCollectionExtensions
{
    /// <summary>Adds the subsystem's end over a service you have already built.</summary>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <param name="service">What answers.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> or <paramref name="service"/> is <see langword="null"/>.</exception>
    public static ISecsGemBuilder AddSubsystemEquipment(this ISecsGemBuilder builder, ISubsystemService service)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(service);

        builder.Services.TryAddSingleton(service);

        return builder.Declare();
    }

    /// <summary>Adds the subsystem's end over a service the container builds.</summary>
    /// <typeparam name="TService">The service.</typeparam>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// Registered with <c>TryAdd</c>, so an <see cref="ISubsystemService"/> that is already in the container
    /// is the one that is used.
    /// </remarks>
    public static ISecsGemBuilder AddSubsystemEquipment<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TService>(
        this ISecsGemBuilder builder)
        where TService : class, ISubsystemService
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAddSingleton<ISubsystemService, TService>();

        return builder.Declare();
    }

    /// <summary>Adds the host's end, which has nothing to answer and so declares no message.</summary>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> is <see langword="null"/>.</exception>
    public static ISecsGemBuilder AddSubsystemHost(this ISecsGemBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAddSingleton(provider => new SubsystemHost(provider.GetRequiredService<HsmsConnection>()));

        return builder;
    }

    private static ISecsGemBuilder Declare(this ISecsGemBuilder builder)
    {
        // Built by hand because the logger is optional: an application that never called AddLogging still
        // gets a working end.
        builder.Services.TryAddSingleton(provider => new SubsystemEquipment(
            provider.GetRequiredService<ISubsystemService>(),
            provider.GetService<ILogger<SubsystemEquipment>>()));

        builder.DeclareOnce(SubsystemEquipment.HandledMessages, static provider =>
            (transaction, token) => provider.GetRequiredService<SubsystemEquipment>().HandleAsync(transaction, token));

        return builder;
    }
}
