// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Simulation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Barbatos.SecsGemStudio.Codes;

/// <summary>Registers what prints and reads 2D codes.</summary>
public static class CodesServiceCollectionExtensions
{
    /// <summary>Adds the printer, and the node with which a machine scans a unit.</summary>
    /// <param name="services">The application's services.</param>
    /// <returns><paramref name="services"/>, for chaining.</returns>
    public static IServiceCollection AddStudioCodes(this IServiceCollection services)
    {
        services.TryAddSingleton<ICodePrinter, CodePrinter>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<INodeKit, CodeKit>());
        return services;
    }
}
