// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain.Graph;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGemStudio.Simulation;

/// <summary>Registers what runs scenarios.</summary>
public static class SimulationServiceCollectionExtensions
{
    /// <summary>Adds the engine and the nodes that need no link.</summary>
    public static IServiceCollection AddSimulation(this IServiceCollection services)
    {
        services.TryAddSingleton(StandardNodes.Catalog);
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddEnumerable(ServiceDescriptor.Singleton<INodeKit, StandardKit>());
        services.TryAddSingleton<ISimulationEngine>(provider => new SimulationEngine(
            provider.GetRequiredService<NodeCatalog>(),
            provider.GetServices<INodeKit>(),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetService<ILogger<SimulationEngine>>() ?? NullLogger<SimulationEngine>.Instance));

        return services;
    }
}
