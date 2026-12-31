// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.IO.Pipes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Barbatos.SecsGemStudio.Mcp;

/// <summary>An MCP server inside Studio, on a pipe that only its own user can open.</summary>
internal sealed partial class StudioMcpServer : IAgentHost, IAsyncDisposable, IDisposable
{
    private static readonly TimeSpan BeforeAnotherTry = TimeSpan.FromSeconds(5);

    private readonly Lock _gate = new();
    private readonly CancellationTokenSource _stop = new();
    private readonly List<McpServer> _servers = [];
    private readonly McpServerPrimitiveCollection<McpServerTool> _tools;
    private readonly IOptionsFactory<McpServerOptions> _options;
    private readonly AgentJournal _journal;
    private readonly TimeProvider _time;
    private readonly ILogger _logger;
    private Task? _serving;
    private volatile bool _isListening;

    /// <summary>Makes it.</summary>
    /// <param name="pipeName">The pipe.</param>
    /// <param name="tools">What an agent can use.</param>
    /// <param name="options">What a server has besides them, which is the skill.</param>
    /// <param name="journal">Where it is written down who asked for what.</param>
    /// <param name="time">The clock.</param>
    /// <param name="logger">The log.</param>
    public StudioMcpServer(string pipeName, AgentTools tools, IOptionsFactory<McpServerOptions> options, AgentJournal journal, TimeProvider time, ILogger<StudioMcpServer>? logger = null)
    {
        _options = options;
        (PipeName, _journal, _time, _logger) = (pipeName, journal, time, logger ?? NullLogger<StudioMcpServer>.Instance);
        _tools = [.. tools.All()];
        _journal.Changed += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <inheritdoc/>
    public event EventHandler? Changed;

    /// <inheritdoc/>
    public string PipeName { get; }

    /// <inheritdoc/>
    public bool IsListening => _isListening;

    /// <inheritdoc/>
    public AgentAccess Access
    {
        get => _journal.Access;
        set => _journal.Access = value;
    }

    /// <inheritdoc/>
    public IReadOnlyList<string> Agents
    {
        get
        {
            lock (_gate)
            {
                return [.. _servers.Select(server => server.ClientInfo?.Name).OfType<string>()];
            }
        }
    }

    /// <inheritdoc/>
    public IReadOnlyList<AgentCall> Calls => _journal.Calls;

    /// <inheritdoc/>
    public void Start()
    {
        lock (_gate)
        {
            _serving ??= Task.Run(() => ListenAsync(_stop.Token));
        }
    }

    /// <summary>Lets nobody in any more, and does not wait for those who are there.</summary>
    public void Dispose()
    {
        // The agents that are there end by themselves with it.
        _stop.Cancel();
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        await (_serving ?? Task.CompletedTask).ConfigureAwait(false);
        _stop.Dispose();
    }

    private async Task ListenAsync(CancellationToken cancellationToken)
    {
        var serving = new List<Task>();
        var isFirst = true;

        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                // Two Studios on one pipe would each have some of the agents, and nobody could tell which. So the first one
                // has it, and the next one waits until that is gone.
                var pipe = new NamedPipeServerStream(
                    PipeName,
                    PipeDirection.InOut,
                    NamedPipeServerStream.MaxAllowedServerInstances,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly | (isFirst ? PipeOptions.FirstPipeInstance : PipeOptions.None));
                isFirst = false;
                SetListening(true);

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
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                SetListening(false);
                isFirst = serving.TrueForAll(static task => task.IsCompleted);
                LogNoPipe(_logger, PipeName, exception.Message);

                try
                {
                    await Task.Delay(BeforeAnotherTry, _time, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }

        SetListening(false);
        await Task.WhenAll(serving).ConfigureAwait(false);
    }

    private async Task ServeAsync(NamedPipeServerStream pipe, CancellationToken cancellationToken)
    {
        try
        {
            await using (pipe.ConfigureAwait(false))
            {
                var transport = new StreamServerTransport(pipe, pipe, "SecsGemStudio");
                await using var server = McpServer.Create(transport, Options());
                Keep(server);

                try
                {
                    await server.RunAsync(cancellationToken).ConfigureAwait(false);
                }
                finally
                {
                    Forget(server);
                }
            }
        }
        catch (Exception exception) when (exception is IOException or OperationCanceledException or ObjectDisposedException)
        {
            // An agent that went away takes nobody else with it.
        }
    }

    private McpServerOptions Options()
    {
        var options = _options.Create(Microsoft.Extensions.Options.Options.DefaultName);
        options.ServerInfo = new Implementation { Name = "SecsGemStudio", Version = "0.1.0" };
        options.ServerInstructions = AgentTools.Instructions;
        options.ToolCollection = _tools;

        // The person sees that an agent has read how to work here. It is the same for all, and says nothing of the
        // project, so what agents may do has no part in it.
        options.Filters.Request.ReadResourceFilters.Add(next => async (request, cancellationToken) =>
        {
            var read = await next(request, cancellationToken).ConfigureAwait(false);
            _journal.Add(request.Server.ClientInfo?.Name ?? "agent", "resources/read", new AgentAnswer(read, request.Params.Uri));
            return read;
        });

        return options;
    }

    private void Keep(McpServer server)
    {
        lock (_gate)
        {
            _servers.Add(server);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Forget(McpServer server)
    {
        lock (_gate)
        {
            _servers.Remove(server);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void SetListening(bool isListening)
    {
        if (_isListening != isListening)
        {
            _isListening = isListening;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    [LoggerMessage(LogLevel.Warning, "Nobody can come in on the pipe {Pipe}: {Why}")]
    private static partial void LogNoPipe(ILogger logger, string pipe, string why);
}
