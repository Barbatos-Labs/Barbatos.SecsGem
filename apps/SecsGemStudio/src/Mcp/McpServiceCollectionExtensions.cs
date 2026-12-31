// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

// See StudioSkill.
#pragma warning disable MCPEXP005

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ModelContextProtocol.Extensions.Skills;

namespace Barbatos.SecsGemStudio.Mcp;

/// <summary>Registers the door for agents.</summary>
public static class McpServiceCollectionExtensions
{
    /// <summary>The pipe that Studio and the bridge use when nobody names another.</summary>
    public const string DefaultPipeName = "Barbatos.SecsGemStudio";

    /// <summary>Lets agents ask and work here, once somebody calls <see cref="IAgentHost.Start"/>.</summary>
    /// <param name="services">Where.</param>
    /// <param name="pipeName">The pipe.</param>
    public static IServiceCollection AddStudioMcp(this IServiceCollection services, string pipeName = DefaultPipeName)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<AgentJournal>();
        services.TryAddSingleton<AgentTools>();
        services.AddMcpServer().WithSkillPackages([StudioSkill.Read()]);
        services.TryAddSingleton<IAgentHost>(provider => ActivatorUtilities.CreateInstance<StudioMcpServer>(provider, pipeName));
        return services;
    }
}
