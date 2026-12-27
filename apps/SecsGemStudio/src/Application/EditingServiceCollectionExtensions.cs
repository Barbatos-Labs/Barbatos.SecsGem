// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Validation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Barbatos.SecsGemStudio.Editing;

/// <summary>Registers the open project.</summary>
public static class EditingServiceCollectionExtensions
{
    /// <summary>Adds the open project and the one way to change it. It needs an <see cref="IProjectStore"/>.</summary>
    public static IServiceCollection AddStudioEditing(this IServiceCollection services)
    {
        services.TryAddSingleton(StandardNodes.Catalog);
        services.TryAddSingleton<ProjectValidator>();
        services.TryAddSingleton<ProjectSession>();
        services.TryAddSingleton<IProjectSession>(provider => provider.GetRequiredService<ProjectSession>());
        services.TryAddSingleton<IProjectCommandBus>(provider => provider.GetRequiredService<ProjectSession>());
        return services;
    }
}
