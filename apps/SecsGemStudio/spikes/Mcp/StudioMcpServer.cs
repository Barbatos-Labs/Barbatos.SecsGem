// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.IO.Pipes;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Barbatos.SecsGemStudio.Spikes.Mcp;

/// <summary>What an agent is told about the open project.</summary>
/// <param name="Revision">Goes up with every edit, whoever made it.</param>
/// <param name="Name">The project's name.</param>
/// <param name="Stations">The machines in it.</param>
/// <param name="Nodes">How many nodes its scenarios have.</param>
public sealed record ProjectState(long Revision, string Name, IReadOnlyList<string> Stations, int Nodes);

/// <summary>An MCP server inside a running application, on a pipe that only its own user can open.</summary>
/// <param name="pipeName">The name the bridge connects to.</param>
/// <param name="readState">Reads the project. An application with a user interface reads it on that thread.</param>
public sealed class StudioMcpServer(string pipeName, Func<CancellationToken, Task<ProjectState>> readState)
{
    /// <summary>The pipe that is used when nobody names another.</summary>
    public const string DefaultPipeName = "Barbatos.SecsGemStudio";

    private int _clients;

    /// <summary>Gets how many agents are connected.</summary>
    public int Clients => Volatile.Read(ref _clients);

    /// <summary>Serves whoever connects, each with a server of its own, until it is cancelled.</summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var serving = new List<Task>();

        try
        {
            while (true)
            {
                var pipe = new NamedPipeServerStream(
                    pipeName,
                    PipeDirection.InOut,
                    NamedPipeServerStream.MaxAllowedServerInstances,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

                try
                {
                    await pipe.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);
                }
                catch
                {
                    await pipe.DisposeAsync().ConfigureAwait(false);
                    throw;
                }

                serving.RemoveAll(static task => task.IsCompleted);
                serving.Add(ServeAsync(pipe, cancellationToken));
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // What was asked for.
        }
        finally
        {
            await Task.WhenAll(serving).ConfigureAwait(false);
        }
    }

    private async Task ServeAsync(NamedPipeServerStream pipe, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _clients);

        try
        {
            await using (pipe.ConfigureAwait(false))
            {
                var transport = new StreamServerTransport(pipe, pipe, "SecsGemStudio");
                await using var server = McpServer.Create(transport, Options());
                await server.RunAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException)
        {
            // An agent that went away takes nobody else with it.
        }
        finally
        {
            Interlocked.Decrement(ref _clients);
        }
    }

    private McpServerOptions Options() => new()
    {
        ServerInfo = new Implementation { Name = "SecsGemStudio", Version = "0.0.0-spike" },
        ServerInstructions = "The project that is open in SecsGemStudio. Read its state before anything else.",
        ToolCollection =
        [
            McpServerTool.Create(
                (CancellationToken token) => readState(token),
                new McpServerToolCreateOptions
                {
                    Name = "project_get_state",
                    Description = "Says which project is open: its revision, its machines and how many nodes its scenarios have.",
                    ReadOnly = true,
                    UseStructuredContent = true,
                }),
        ],
    };
}
