// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Diagnostics;
using Barbatos.SecsGemStudio.Tests;
using ModelContextProtocol.Client;

namespace Barbatos.SecsGemStudio.Mcp.UnitTests;

/// <summary>The way in: the pipe, and the program that a client starts to reach it.</summary>
public sealed class DoorTests
{
    private static readonly string Bridge = Path.Combine(AppContext.BaseDirectory, "SecsGemStudio.Bridge.dll");

    [Fact(Timeout = 30_000)]
    public async Task AnAgentComesInThroughTheBridge()
    {
        await using var studio = new Studio(LotStart.Project);
        await using var other = await studio.EnterAsync("Other", TestContext.Current.CancellationToken);

        await using (var agent = new Agent(await McpClient.CreateAsync(
            new StdioClientTransport(new StdioClientTransportOptions { Command = "dotnet", Arguments = [Bridge, "--pipe", studio.Pipe] }),
            cancellationToken: TestContext.Current.CancellationToken)))
        {
            Assert.Equal(LotStart.Project.Name, (await agent.AskAsync("project_get")).GetProperty("name").GetString());
            Assert.Contains("simulates", agent.Client.ServerInstructions, StringComparison.Ordinal);
            Assert.Equal(2, studio.Host.Agents.Count);
        }

        // One that leaves takes nobody with it.
        await Studio.UntilAsync(() => studio.Host.Agents is ["Other"]);
        await other.AskAsync("project_get");
    }

    [Fact(Timeout = 30_000)]
    public async Task WithoutStudioTheBridgeSaysSo()
    {
        using var bridge = Process.Start(new ProcessStartInfo("dotnet", [Bridge, "--pipe", $"nobody-{Guid.NewGuid():N}"[..20]])
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        var (output, error) = (bridge.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken), bridge.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken));
        await bridge.WaitForExitAsync(TestContext.Current.CancellationToken);

        // What goes to stdout is the protocol, and a sentence is none.
        Assert.Equal((2, string.Empty), (bridge.ExitCode, await output));
        Assert.Contains("not running", await error, StringComparison.Ordinal);
    }

    [Fact(Timeout = 30_000)]
    public async Task ASecondStudioDoesNotTakeTheDoor()
    {
        await using var first = new Studio(LotStart.Project);
        await Studio.UntilAsync(() => first.Host.IsListening);
        await using var second = new Studio(pipe: first.Pipe);

        await using var agent = await first.EnterAsync("Tester", TestContext.Current.CancellationToken);
        Assert.Equal(LotStart.Project.Name, (await agent.AskAsync("project_get")).GetProperty("name").GetString());
        Assert.False(second.Host.IsListening);
    }

    [Fact(Timeout = 30_000)]
    public async Task WithoutAProjectThereIsNothingToRead()
    {
        await using var studio = new Studio();
        await using var agent = await studio.EnterAsync("Tester", TestContext.Current.CancellationToken);

        // Studio is there and no project is open. That is said, and is no failure of Studio.
        Assert.Contains("No project is open", (await agent.RefusedAsync("project_get")).GetProperty("error").GetString(), StringComparison.Ordinal);
    }
}
