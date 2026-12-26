// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Diagnostics.CodeAnalysis;
using Barbatos.SecsGem.ControlPrograms;
using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Adds control program transfer - SECS-II stream 8 - to a connection built by <c>AddSecsGem</c>.</summary>
/// <remarks>
/// One registration for both ends, because the stream has one kind of end. No other package here answers
/// stream 8, so it goes beside any of them.
/// </remarks>
public static class ControlProgramServiceCollectionExtensions
{
    /// <summary>Adds an end that gives what a <see cref="ControlProgramSource"/> holds, which is nothing until it is told.</summary>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// Enough for an end that only asks. One with a program to give resolves the
    /// <see cref="IControlProgramSource"/> and sets it, or registers a source of its own.
    /// </remarks>
    public static ISecsGemBuilder AddControlPrograms(this ISecsGemBuilder builder)
        => builder.AddControlPrograms<ControlProgramSource>();

    /// <summary>Adds an end over a source you have already built.</summary>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <param name="source">What this end has to give.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> or <paramref name="source"/> is <see langword="null"/>.</exception>
    public static ISecsGemBuilder AddControlPrograms(this ISecsGemBuilder builder, IControlProgramSource source)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(source);

        builder.Services.TryAddSingleton(source);

        return builder.Declare();
    }

    /// <summary>Adds an end over a source the container builds.</summary>
    /// <typeparam name="TSource">The source.</typeparam>
    /// <param name="builder">The builder <c>AddSecsGem</c> returned.</param>
    /// <returns>The builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// Registered with <c>TryAdd</c>, so an <see cref="IControlProgramSource"/> that is already in the
    /// container is the one that is used.
    /// </remarks>
    public static ISecsGemBuilder AddControlPrograms<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TSource>(
        this ISecsGemBuilder builder)
        where TSource : class, IControlProgramSource
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAddSingleton<IControlProgramSource, TSource>();

        return builder.Declare();
    }

    private static ISecsGemBuilder Declare(this ISecsGemBuilder builder)
    {
        // Built by hand because the logger is optional: an application that never called AddLogging
        // still gets a working end.
        builder.Services.TryAddSingleton(provider => new ControlProgramPeer(
            provider.GetRequiredService<HsmsConnection>(),
            provider.GetRequiredService<IControlProgramSource>(),
            provider.GetService<ILogger<ControlProgramPeer>>()));

        // Resolved inside the handler, because the end needs the connection, the connection needs the
        // router, and the router is what this is being registered into.
        builder.DeclareOnce(ControlProgramPeer.HandledMessages, static provider =>
            (transaction, token) => provider.GetRequiredService<ControlProgramPeer>().HandleAsync(transaction, token));

        return builder;
    }
}
