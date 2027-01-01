// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.IO.Pipes;
using System.Text.Json;
using Barbatos.SecsGemStudio.Codes;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Persistence;
using Barbatos.SecsGemStudio.Running;
using Barbatos.SecsGemStudio.SecsGem;
using Barbatos.SecsGemStudio.Simulation;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Barbatos.SecsGemStudio.Mcp.UnitTests;

/// <summary>Studio without its window, with a door for agents that nobody else has.</summary>
internal sealed class Studio : IAsyncDisposable
{
    private readonly ServiceProvider _services;

    public Studio(SimulationProject? project = null, string? pipe = null, IPackageExport? export = null, TimeProvider? time = null)
    {
        Pipe = pipe ?? $"studio-{Guid.NewGuid():N}"[..20];
        var services = new ServiceCollection()
            .AddSingleton(time ?? TimeProvider.System)
            .AddStudioPersistence()
            .AddSimulation()
            .AddStudioCodes()
            .AddStudioSecsGem()
            .AddStudioRunning()
            .AddStudioMcp(Pipe);

        if (export is not null)
        {
            services.AddSingleton(export);
        }

        _services = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        if (project is not null)
        {
            Session.New(project);
        }

        Host.Start();
    }

    public string Pipe { get; }

    public IAgentHost Host => _services.GetRequiredService<IAgentHost>();

    public IProjectSession Session => _services.GetRequiredService<IProjectSession>();

    public IProjectCommandBus Bus => _services.GetRequiredService<IProjectCommandBus>();

    public IRunControl Runs => _services.GetRequiredService<IRunControl>();

    public IBreakpoints Breakpoints => _services.GetRequiredService<IBreakpoints>();

    public IOutsideAccess Outside => _services.GetRequiredService<IOutsideAccess>();

    public SimulationProject Project => Session.Current!.Project;

    public async Task<Agent> EnterAsync(string name, CancellationToken cancellationToken)
    {
        var pipe = new NamedPipeClientStream(".", Pipe, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        await pipe.ConnectAsync(cancellationToken);

        return new Agent(await McpClient.CreateAsync(
            new StreamClientTransport(pipe, pipe),
            new McpClientOptions { ClientInfo = new Implementation { Name = name, Version = "1" } },
            cancellationToken: cancellationToken));
    }

    public static async Task UntilAsync(Func<bool> condition)
    {
        while (!condition())
        {
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }
    }

    public ValueTask DisposeAsync() => _services.DisposeAsync();
}

/// <summary>A person who is asked where a package goes, and answers when the test does.</summary>
internal sealed class TestExport : IPackageExport
{
    public List<(ProjectState State, string? Agent)> Asked { get; } = [];

    public TaskCompletionSource<string?> Answer { get; set; } = new();

    public Task<string?> ExportAsync(ProjectState state, string? agent = null)
    {
        Asked.Add((state, agent));
        return Answer.Task;
    }
}

/// <summary>Somebody who knows only what the tools say, and writes only JSON.</summary>
internal sealed class Agent(McpClient client) : IAsyncDisposable
{
    public McpClient Client => client;

    /// <summary>Uses a tool that does what it is asked.</summary>
    public async Task<JsonElement> AskAsync(string tool, string arguments = "{}")
    {
        var (answer, isError) = await CallAsync(tool, arguments);
        Assert.False(isError, answer.ToString());
        return answer;
    }

    /// <summary>Uses a tool that does not, and gives what it says about it.</summary>
    public async Task<JsonElement> RefusedAsync(string tool, string arguments = "{}")
    {
        var (answer, isError) = await CallAsync(tool, arguments);
        Assert.True(isError, answer.ToString());
        return answer;
    }

    public ValueTask DisposeAsync() => client.DisposeAsync();

    private async Task<(JsonElement Answer, bool IsError)> CallAsync(string tool, string arguments)
    {
        var result = await client.CallToolAsync(
            new CallToolRequestParams { Name = tool, Arguments = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(arguments) },
            TestContext.Current.CancellationToken);

        return (JsonElement.Parse(Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text), result.IsError == true);
    }
}
