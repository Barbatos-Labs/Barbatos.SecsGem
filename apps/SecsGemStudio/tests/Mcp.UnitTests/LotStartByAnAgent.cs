// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text.Json;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.Editing;

namespace Barbatos.SecsGemStudio.Mcp.UnitTests;

/// <summary>
/// "Dựng cho tôi một MES và một máy etch. MES gửi START với tên lot, chờ máy báo xong, rồi kiểm tra đúng lot đó." An
/// agent does it as it is told to: it looks, tries, puts right what was wrong, runs it and reads the trace.
/// </summary>
public sealed class LotStartByAnAgent
{
    private const string Factory = """
        { "kind": "putEndpoint", "id": "mes", "name": "MES", "role": "host" },
        { "kind": "putEndpoint", "id": "etch-01", "name": "ETCH-01", "role": "equipment", "archetype": "etch",
          "definition": {
            "model": "ETCH-3000", "revision": "1.0",
            "variables": [ { "id": 2001, "name": "LotId", "kind": "data", "format": "ascii" } ],
            "events": [ { "id": 102, "name": "ProcessEnd", "variables": [ 2001 ], "isEnabledByDefault": false } ],
            "commands": [ { "name": "START", "parameters": [ { "name": "LOTID", "format": "ascii" } ] } ] } },
        { "kind": "putLink", "link": { "id": "mes-etch-01",
          "host": { "endpoint": "mes", "deviceId": 1, "mode": "active" },
          "equipment": { "endpoint": "etch-01", "deviceId": 1, "mode": "passive" } } }
        """;

    private const string Nodes = """
        { "kind": "putScenario", "id": "lot-start", "name": "Lot Start" },
        { "kind": "setVariables", "scenario": "lot-start", "variables": [ { "name": "lot", "value": "LOT-007" } ] },
        { "kind": "putNodes", "scenario": "lot-start", "nodes": [
          { "id": "start", "type": "flow.start" },
          { "id": "connect", "type": "link.connect", "endpoint": "etch-01" },
          { "id": "hello", "type": "host.establish-communications", "endpoint": "etch-01" },
          { "id": "online", "type": "host.request-online", "endpoint": "etch-01" },
          { "id": "report", "type": "host.define-reports", "endpoint": "etch-01", "parameters": { "reports": [ { "id": 10, "variables": [ 2001 ] } ] } },
          { "id": "link-events", "type": "host.link-events", "endpoint": "etch-01", "parameters": { "events": [ { "event": 102, "reports": [ 10 ] } ] } },
          { "id": "enable", "type": "host.enable-events", "endpoint": "etch-01", "parameters": { "events": [ 102 ] } },
          { "id": "send", "type": "host.send-command", "endpoint": "etch-01",
            "parameters": { "command": "START", "parameters": [ { "name": "LOTID", "value": { "$variable": "lot" } } ] } },
          { "id": "ended", "type": "host.wait-for-event", "endpoint": "etch-01", "parameters": { "event": 102, "seconds": 30 } },
          { "id": "body", "type": "data.body" },
          { "id": "reported", "type": "data.item-at", "parameters": { "path": "PATH" } },
          { "id": "same", "type": "check.assert", "parameters": { "operator": "=", "right": { "$variable": "lot" } } },
          { "id": "passed", "type": "check.pass" },
          { "id": "refused", "type": "check.fail", "parameters": { "reason": "Máy từ chối START" } },
          { "id": "too-late", "type": "check.fail", "parameters": { "reason": "Máy không báo xong" } },
          { "id": "commanded", "type": "equipment.on-command", "endpoint": "etch-01", "parameters": { "command": "START", "hcack": 4 } },
          { "id": "etch", "type": "flow.delay", "parameters": { "seconds": 1 } },
          { "id": "say-ended", "type": "equipment.trigger-event", "endpoint": "etch-01",
            "parameters": { "event": 102, "values": [ { "name": "LotId", "value": { "$variable": "lot" } } ] } } ] }
        """;

    private const string Edges = """
        { "kind": "connect", "scenario": "lot-start", "edges": [
          { "from": "start.next", "to": "connect.in" }, { "from": "connect.selected", "to": "hello.in" },
          { "from": "hello.done", "to": "online.in" }, { "from": "online.done", "to": "report.in" },
          { "from": "report.done", "to": "link-events.in" }, { "from": "link-events.done", "to": "enable.in" },
          { "from": "enable.done", "to": "send.in" }, { "from": "send.done", "to": "ended.in" },
          { "from": "send.refused", "to": "refused.in" }, { "from": "ended.received", "to": "same.in" },
          { "from": "ended.timeout", "to": "too-late.in" }, { "from": "ended.message", "to": "body.message" },
          { "from": "body.item", "to": "reported.item" }, { "from": "reported.value", "to": "same.left" },
          { "from": "same.next", "to": "passed.in" }, { "from": "commanded.next", "to": "etch.in" },
          { "from": "etch.next", "to": "say-ended.in" } ] },
        { "kind": "putGroup", "scenario": "lot-start", "group": { "id": "machine", "title": "Máy", "nodes": [ "commanded", "etch", "say-ended" ] } }
        """;

    [Fact(Timeout = 60_000)]
    public async Task FromNothingToAScenarioThatPasses()
    {
        await using var studio = new Studio();
        studio.Session.New("Dây chuyền etch");
        await using var agent = await studio.EnterAsync("Claude Code", TestContext.Current.CancellationToken);

        var revision = (await agent.AskAsync("project_get")).GetProperty("revision").GetInt64();
        Assert.Contains("host.send-command", Keys(await agent.AskAsync("node_catalog")));

        // One edge leads to a port that there is not. It is said which edit that was, and nothing has happened.
        var refusal = await agent.RefusedAsync("project_apply_edits", Batch(revision, dryRun: true, Edges.Replace("connect.selected", "connect.connected", StringComparison.Ordinal)));
        Assert.Equal(IssueKinds.NoSuchPort.Code, Code(refusal.GetProperty("refusal")));
        Assert.Equal(6, refusal.GetProperty("edit").GetInt32());
        Assert.Empty(studio.Project.Endpoints);

        var trial = await agent.AskAsync("project_apply_edits", Batch(revision, dryRun: true, Edges));
        Assert.Equal("wouldApply", trial.GetProperty("outcome").GetString());
        Assert.Empty(trial.GetProperty("issues").EnumerateArray());
        Assert.Empty(studio.Project.Endpoints);

        // It guessed where the lot stands in the report. That is no mistake that a validator can see.
        var applied = await agent.AskAsync("project_apply_edits", Batch(revision, dryRun: false, Edges));
        Assert.Equal("applied", applied.GetProperty("outcome").GetString());
        Assert.Equal("failed", RunOutcomeOf(await RunAsync(agent)));

        // The trace says what the machine sent, and that is where the answer is.
        var trace = await agent.AskAsync("trace_query", """{ "message": "S6F11", "sml": true }""");
        Assert.Contains("LOT-007", Assert.Single(trace.GetProperty("events").EnumerateArray()).GetProperty("sml").GetString());

        await agent.AskAsync("project_apply_edits", """
            { "label": "Sửa đường dẫn tới LotId", "edits": [ { "kind": "putNodes", "scenario": "lot-start", "nodes": [
              { "id": "reported", "type": "data.item-at", "parameters": { "path": "2.0.1.0" } } ] } ] }
            """);
        Assert.Equal("passed", RunOutcomeOf(await RunAsync(agent)));

        // Who looks on can tell what was only tried.
        Assert.Equal([false, false, true, true], studio.Host.Calls.Where(call => call.Tool == "project_apply_edits").Select(call => call.IsTrial));
        Assert.Equal([false, false, false, true], studio.Host.Calls.Where(call => call.Tool == "project_apply_edits").Select(call => call.IsRefused));

        // Two changes, two steps, and each says whose it was.
        Assert.Equal(["Sửa đường dẫn tới LotId", "Dựng Lot Start"], studio.Session.Current!.Undo.Select(step => step.Label));
        Assert.All(studio.Session.Current!.Undo, step => Assert.Equal(EditOrigin.Agent("Claude Code"), step.Origin));
        studio.Bus.Undo();
        studio.Bus.Undo();
        Assert.Empty(studio.Project.Endpoints);
        Assert.Empty(studio.Project.Scenarios);
    }

    private static string Batch(long revision, bool dryRun, string edges) => $$"""
        { "label": "Dựng Lot Start", "baseRevision": {{revision}}, "dryRun": {{(dryRun ? "true" : "false")}}, "edits": [
        {{Factory}}, {{Nodes.Replace("PATH", "2.0.0", StringComparison.Ordinal)}}, {{edges}} ] }
        """;

    private static async Task<JsonElement> RunAsync(Agent agent)
    {
        await agent.AskAsync("run_start", """{ "scenario": "lot-start" }""");
        return await agent.AskAsync("run_wait");
    }

    private static string? RunOutcomeOf(JsonElement ended) => ended.GetProperty("outcome").GetString();

    private static IEnumerable<string?> Keys(JsonElement types) => types.EnumerateArray().Select(type => type.GetProperty("key").GetString());

    private static string Code(JsonElement issue) => issue.GetProperty("code").GetString()!;
}
