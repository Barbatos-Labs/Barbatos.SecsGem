// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.Simulation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Barbatos.SecsGemStudio.SecsGem;

/// <summary>Registers what speaks SECS/GEM.</summary>
public static class SecsGemServiceCollectionExtensions
{
    /// <summary>Adds the nodes about links, hosts, machines and messages, what reads a frame, what reads SML, and the catalogue.</summary>
    /// <param name="services">The application's services.</param>
    /// <returns><paramref name="services"/>, for chaining.</returns>
    public static IServiceCollection AddStudioSecsGem(this IServiceCollection services)
    {
        services.TryAddEnumerable(ServiceDescriptor.Singleton<INodeKit, SecsGemKit>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IProjectCheck, MessageCheck>());
        services.TryAddSingleton<IFrameReader, FrameReader>();
        services.TryAddSingleton<IMessageCatalogue, MessageCatalogue>();
        return services;
    }
}
