// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

// See StudioSkill.
#pragma warning disable MCPEXP005

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Validation;
using ModelContextProtocol.Extensions.Skills;
using ModelContextProtocol.Protocol;

namespace Barbatos.SecsGemStudio.Mcp.UnitTests;

/// <summary>The skill for agents, which an agent follows as surely when it is wrong.</summary>
public sealed partial class SkillTests
{
    private static readonly string _folder = Find();
    private static readonly string _skill = File.ReadAllText(Path.Combine(_folder, "SKILL.md")).ReplaceLineEndings("\n");

    /// <summary>
    /// Whoever comes in has it, whole and unchanged, and nobody has fetched or copied anything. An agent that knows
    /// nothing of skills is told where it is and reads it like any other resource.
    /// </summary>
    [Theory(Timeout = 30_000)]
    [InlineData(AgentAccess.Edit)]
    [InlineData(AgentAccess.Off)]
    public async Task ItComesWithTheConnection(AgentAccess access)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var studio = new Studio();
        studio.Host.Access = access;
        await using var agent = await studio.EnterAsync("Claude Code", cancellationToken);

        Assert.True(agent.Client.ServerCapabilities.SupportsSkills());
        var skill = Assert.Single(await agent.Client.ListSkillsAsync(cancellationToken: cancellationToken));
        Assert.Equal(["name", "description"], skill.Frontmatter.Select(line => line.Key));
        Assert.All(skill.Frontmatter, line => Assert.Contains($"\n{line.Key}: {line.Value}\n", _skill, StringComparison.Ordinal));

        // The folder in the repository is what is written, and what an agent gets is all of it. The client holds the
        // size and the digest of each file against the list.
        var root = skill.Uri[..^"SKILL.md".Length];
        Assert.Equal(
            Directory.EnumerateFiles(_folder, "*", SearchOption.AllDirectories).Select(file => root + Path.GetRelativePath(_folder, file).Replace('\\', '/')).Order(StringComparer.Ordinal),
            skill.Resources.Entries!.Select(file => file.Uri).Order(StringComparer.Ordinal));

        foreach (var file in skill.Resources.Entries!)
        {
            Assert.NotNull(await agent.Client.ReadSkillResourceAsync(skill, file.Uri, cancellationToken: cancellationToken));
        }

        Assert.Contains($" {skill.Uri}. ", agent.Client.ServerInstructions, StringComparison.Ordinal);
        Assert.Contains(skill.Uri, (await agent.Client.ListResourcesAsync(cancellationToken: cancellationToken)).Select(resource => resource.Uri));
        var read = await agent.Client.ReadResourceAsync(skill.Uri, cancellationToken: cancellationToken);
        Assert.Equal(_skill, Assert.IsType<TextResourceContents>(Assert.Single(read.Contents)).Text.ReplaceLineEndings("\n"));

        // The person sees that it was read.
        var call = studio.Host.Calls[0];
        Assert.Equal(("Claude Code", "resources/read", skill.Uri, false), (call.Agent, call.Tool, call.Detail, call.IsRefused));
    }

    /// <summary>Two agents at once have it, and so has one that comes back.</summary>
    [Fact(Timeout = 30_000)]
    public async Task EachOfThemHasIt()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var studio = new Studio();
        await using var first = await studio.EnterAsync("one", cancellationToken);
        await using var second = await studio.EnterAsync("two", cancellationToken);

        Assert.Single(await second.Client.ListSkillsAsync(cancellationToken: cancellationToken));
        Assert.Single(await first.Client.ListSkillsAsync(cancellationToken: cancellationToken));
        await second.Client.ReadResourceAsync("skill://secsgem-studio/SKILL.md", cancellationToken: cancellationToken);
        Assert.Equal("two", Assert.Single(studio.Host.Calls).Agent);
    }

    /// <summary>Sends what stands in it, block by block, to a Studio with an empty project.</summary>
    [Fact(Timeout = 60_000)]
    public async Task WhatItShowsWorks()
    {
        await using var studio = new Studio();
        studio.Session.New("Fab 12");
        await using var agent = await studio.EnterAsync("Claude Code", TestContext.Current.CancellationToken);
        var (sent, held, last) = (0, 0, default(JsonElement));

        foreach (Match block in Block().Matches(_skill))
        {
            var (tool, text) = (block.Groups[1].Value, block.Groups[2].Value);

            if (tool == "answer")
            {
                foreach (var said in JsonDocument.Parse(text).RootElement.EnumerateObject())
                {
                    Assert.True(JsonElement.DeepEquals(said.Value, last.GetProperty(said.Name)), $"{said} {last}");
                    held++;
                }

                continue;
            }

            last = await agent.AskAsync(tool, text);
            sent++;

            if (tool == "project_apply_edits")
            {
                if (JsonNode.Parse(text)!.AsObject() is var trial && trial.Remove("dryRun"))
                {
                    Assert.Equal("wouldApply", last.GetProperty("outcome").GetString());
                    last = await agent.AskAsync(tool, trial.ToJsonString());
                }

                Assert.Equal("applied", last.GetProperty("outcome").GetString());
                Assert.Empty(last.GetProperty("issues").EnumerateArray());
            }
        }

        Assert.True(sent > 15 && held > 4, $"{sent} {held}");

        // What it says that the user takes back is what there is to take back.
        Assert.Equal(7, studio.Session.Current!.Undo.Count);

        // A customer has other numbers and nobody else has.
        Assert.Contains("PP-START", (await agent.AskAsync("scenario_get", """{ "scenario": "lot-start", "customer": "borealis" }""")).ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("PP-START", (await agent.AskAsync("scenario_get", """{ "scenario": "lot-start" }""")).ToString(), StringComparison.Ordinal);
    }

    /// <summary>What it says of a run that went wrong is what such a run looks like: each row of its table, made to happen.</summary>
    [Theory(Timeout = 60_000)]
    [InlineData(
        "No S6F11, and the wait times out",
        """
        { "kind": "removeNodes", "scenario": "lot-start", "nodes": [ "enable" ] },
        { "kind": "connect", "scenario": "lot-start", "edges": [ { "from": "with-events.done", "to": "send.in" } ] }
        """,
        "S6F11",
        null,
        "ProcessEnd never came")]
    [InlineData(
        "S6F11 with an empty list of reports",
        """
        { "kind": "removeNodes", "scenario": "lot-start", "nodes": [ "reports", "with-events" ] },
        { "kind": "connect", "scenario": "lot-start", "edges": [ { "from": "online.done", "to": "enable.in" } ] }
        """,
        "S6F11",
        "<L [0]",
        "SGS3006")]
    [InlineData(
        "S2F0",
        """
        { "kind": "putNodes", "scenario": "lot-start", "nodes": [ { "id": "offline", "type": "host.request-offline", "endpoint": "etch-01" } ] },
        { "kind": "disconnect", "scenario": "lot-start", "edges": [ { "from": "enable.done", "to": "send.in" } ] },
        { "kind": "connect", "scenario": "lot-start", "edges": [ { "from": "enable.done", "to": "offline.in" }, { "from": "offline.done", "to": "send.in" } ] }
        """,
        "S2F0",
        "S2F0",
        "The machine refused START")]
    [InlineData(
        "S2F42 with an HCACK other than 0 and 4",
        """
        { "kind": "putNodes", "scenario": "lot-start", "nodes": [
          { "id": "on-start", "type": "equipment.on-command", "endpoint": "etch-01", "parameters": { "command": "START", "hcack": 2 } } ] }
        """,
        "S2F42",
        "<B [1] 0x02>",
        "The machine refused START")]
    [InlineData(
        "S2F42 with HCACK 0, and nothing after it",
        """{ "kind": "removeNodes", "scenario": "lot-start", "nodes": [ "on-start" ] }""",
        "S2F42",
        "<B [1] 0x00>",
        "ProcessEnd never came")]
    [InlineData(
        "S9F1",
        """
        { "kind": "putLink", "link": { "id": "mes-etch-01",
          "host": { "endpoint": "mes", "deviceId": 2, "mode": "active" }, "equipment": { "endpoint": "etch-01", "deviceId": 1, "mode": "passive" } } }
        """,
        "S9F1",
        "<B",
        "SGS3005")]
    [InlineData(
        "S2F42 with an HCACK other than 0 and 4",
        """
        { "kind": "removeNodes", "scenario": "lot-start", "nodes": [ "send" ] },
        { "kind": "putNodes", "scenario": "lot-start", "nodes": [
          { "id": "wrong", "type": "message.send", "endpoint": "etch-01", "parameters": { "sml": "'S2F41' W <L [1] <A 'START'>>." } } ] },
        { "kind": "connect", "scenario": "lot-start", "edges": [ { "from": "enable.done", "to": "wrong.in" } ] }
        """,
        "S2F42",
        "<B [1] 0x01>",
        null)]
    [InlineData(
        "S9F7",
        """
        { "kind": "putNodes", "scenario": "lot-start", "nodes": [
          { "id": "spoil", "type": "fault.corrupt", "endpoint": "etch-01", "parameters": { "from": "host", "message": "S2F41" } } ] },
        { "kind": "disconnect", "scenario": "lot-start", "edges": [ { "from": "enable.done", "to": "send.in" } ] },
        { "kind": "connect", "scenario": "lot-start", "edges": [ { "from": "enable.done", "to": "spoil.in" }, { "from": "spoil.next", "to": "send.in" } ] }
        """,
        "S9F7",
        "<B",
        "")]
    public async Task WhatItSaysOfAFailureIsSo(string row, string edits, string message, string? content, string? reason)
    {
        Assert.Contains($"| {row}", _skill, StringComparison.Ordinal);

        await using var studio = new Studio();
        studio.Session.New("Fab 12");
        await using var agent = await studio.EnterAsync("Claude Code", TestContext.Current.CancellationToken);

        // The factory and the first scenario.
        foreach (var batch in Block().Matches(_skill).Where(block => block.Groups[1].Value == "project_apply_edits").Take(2))
        {
            await agent.AskAsync("project_apply_edits", batch.Groups[2].Value.Replace("\"dryRun\": true,", string.Empty, StringComparison.Ordinal));
        }

        await agent.AskAsync("project_apply_edits", $$"""{ "label": "Break it", "edits": [ {{edits}} ] }""");
        await agent.AskAsync("run_start", """{ "scenario": "lot-start" }""");
        var ended = await agent.AskAsync("run_wait");

        // Without a word on how it ended it is neither.
        Assert.Equal(reason is null ? "completed" : "failed", ended.GetProperty("outcome").GetString());
        Assert.True(reason is null || ended.GetProperty("reason").ToString().Contains(reason, StringComparison.Ordinal), $"{ended}");

        var seen = (await agent.AskAsync("trace_query", $$"""{ "message": "{{message}}", "sml": true }""")).GetProperty("events").EnumerateArray().Select(one => one.GetProperty("sml").GetString()).ToList();
        Assert.True(content is null == (seen.Count == 0), $"{await agent.AskAsync("trace_query", """{ "after": 30, "sml": true }""")}");
        Assert.All(seen, sml => Assert.Contains(content!, sml, StringComparison.Ordinal));
    }

    /// <summary>What it names is there: the tools, the kinds of steps, the kinds of changes and the codes.</summary>
    [Fact(Timeout = 30_000)]
    public async Task WhatItNamesIsThere()
    {
        await using var studio = new Studio();
        await using var agent = await studio.EnterAsync("Claude Code", TestContext.Current.CancellationToken);
        var tools = (await agent.Client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken)).Select(tool => tool.Name).ToHashSet(StringComparer.Ordinal);

        Assert.Empty(ToolName().Matches(_skill).Select(match => match.Value).Where(name => !tools.Contains(name)).Distinct());
        Assert.Empty(NodeKind().Matches(_skill).Select(match => match.Groups[1].Value).Where(name => StandardNodes.Catalog.Find(name) is null).Distinct());
        Assert.Empty(Code().Matches(_skill).Select(match => match.Value).Where(code => !IssueKinds.All.Select(kind => kind.Code).Contains(code)).Distinct());
    }

    private static string Find()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var skill = Path.Combine(folder.FullName, ".claude", "skills", "secsgem-studio");

            if (Directory.Exists(skill))
            {
                return skill;
            }
        }

        throw new InvalidOperationException("The skill is not above the tests.");
    }

    [GeneratedRegex(@"^```json (\w+)\n(.*?)^```$", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex Block();

    [GeneratedRegex(@"\b(?:project|equipment|scenario|customer|node|message|run|trace)_[a-z_]+")]
    private static partial Regex ToolName();

    // Not the name of a port, which begins with that of a node.
    [GeneratedRegex(@"[""`]((?:flow|link|host|equipment|fault|check|data|message)\.[a-z]+(?:-[a-z]+)*)[""`]")]
    private static partial Regex NodeKind();

    [GeneratedRegex(@"SGS\d{4}")]
    private static partial Regex Code();
}
