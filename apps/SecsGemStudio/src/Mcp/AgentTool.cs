// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text.Json;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Barbatos.SecsGemStudio.Mcp;

/// <summary>What comes of a tool.</summary>
/// <param name="Content">What the agent reads.</param>
/// <param name="Detail">What it was about, for the person who looks on.</param>
/// <param name="IsRefused">Whether nothing came of it.</param>
/// <param name="IsTrial">Whether it was only tried.</param>
internal sealed record AgentAnswer(object Content, string Detail = "", bool IsRefused = false, bool IsTrial = false);

/// <summary>A tool: what it takes is a record, and the same record is what the agent is told about it.</summary>
/// <remarks>
/// Made by hand and not from a method. A method that is given something it does not take tells an agent only that it
/// failed, and an agent that is not told why tries the same again.
/// </remarks>
/// <typeparam name="TArguments">What it takes.</typeparam>
internal sealed partial class AgentTool<TArguments>(
    string name,
    string description,
    AgentAccess needs,
    AgentJournal journal,
    ILogger logger,
    Func<TArguments, string, CancellationToken, Task<AgentAnswer>> run) : McpServerTool
    where TArguments : notnull
{
    /// <inheritdoc/>
    public override Tool ProtocolTool { get; } = new()
    {
        Name = name,
        Description = description,
        InputSchema = AgentJson.SchemaOf(typeof(TArguments)),
        Annotations = new ToolAnnotations { ReadOnlyHint = needs == AgentAccess.Read, DestructiveHint = false, OpenWorldHint = false },
    };

    /// <inheritdoc/>
    public override IReadOnlyList<object> Metadata => [];

    /// <inheritdoc/>
    public override async ValueTask<CallToolResult> InvokeAsync(RequestContext<CallToolRequestParams> request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var agent = request.Server.ClientInfo?.Name ?? "agent";
        AgentAnswer answer;

        try
        {
            answer = journal.Access < needs
                ? throw new AgentRefusal(journal.Access == AgentAccess.Off
                    ? "The user has switched agents off in Studio. Ask them to allow it on the page 'AI agent'."
                    : "The user lets agents read here and change nothing. Ask them to allow it on the page 'AI agent' of Studio.")
                : await run(Read(request.Params.Arguments), agent, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is AgentRefusal or FormatException or JsonException)
        {
            answer = new AgentAnswer(new { error = exception.Message }, exception.Message, IsRefused: true);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogFailed(logger, name, exception);
            answer = new AgentAnswer(new { error = "Something in Studio went wrong. It is in its log, and is not the agent's to put right." }, exception.GetType().Name, IsRefused: true);
        }

        journal.Add(agent, name, answer);

        return new CallToolResult
        {
            Content = [new TextContentBlock { Text = JsonSerializer.Serialize(answer.Content, AgentJson.Options) }],
            IsError = answer.IsRefused,
        };
    }

    private static TArguments Read(IDictionary<string, JsonElement>? arguments)
        => JsonSerializer.SerializeToElement(arguments ?? new Dictionary<string, JsonElement>()).Deserialize<TArguments>(AgentJson.Options)!;

    [LoggerMessage(LogLevel.Error, "The tool {Tool} of an agent went wrong")]
    private static partial void LogFailed(ILogger logger, string tool, Exception exception);
}
