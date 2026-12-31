// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Presentation;
using Microsoft.Extensions.DependencyInjection;

namespace Barbatos.SecsGemStudio.Updates;

/// <summary>Adds what knows the versions of Studio.</summary>
public static class UpdatesServiceCollectionExtensions
{
    /// <summary>Adds what knows the versions of Studio.</summary>
    /// <param name="services">The services.</param>
    /// <param name="folder">Where an installer that was fetched is left. Nothing else may be in it.</param>
    public static IServiceCollection AddStudioUpdates(this IServiceCollection services, string folder)
        => services.AddSingleton<IStudioReleases>(_ => new StudioReleases(
            new HttpClient { Timeout = Timeout.InfiniteTimeSpan },
            ReleaseSource.From(Environment.GetEnvironmentVariable(ReleaseSource.Variable)),
            folder));
}
