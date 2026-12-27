// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Editing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Barbatos.SecsGemStudio.Persistence;

/// <summary>Registers the files.</summary>
public static class PersistenceServiceCollectionExtensions
{
    /// <summary>Keeps projects as folders of text files.</summary>
    public static IServiceCollection AddStudioPersistence(this IServiceCollection services)
    {
        services.TryAddSingleton<IProjectStore, FolderProjectStore>();
        return services;
    }
}
