// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text.Json;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Customers;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Simulation;
using Barbatos.SecsGemStudio.Tests;
using Microsoft.Extensions.Time.Testing;

namespace Barbatos.SecsGemStudio.Mcp.UnitTests;

/// <summary>What the tools do, and what they do not.</summary>
public sealed class AgentToolTests
{
    private const string Rename = """{ "label": "x", "edits": [ { "kind": "renameProject", "name": "Another" } ] }""";

    [Fact(Timeout = 30_000)]
    public async Task EveryToolSaysWhatItTakes()
    {
        await using var studio = new Studio(LotStart.Project);
        await using var agent = await studio.EnterAsync("Tester", TestContext.Current.CancellationToken);
        var tools = await agent.Client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(
            ["customer_export", "customer_get", "equipment_get", "line_get", "lot_release", "message_search", "node_catalog", "product_get", "project_apply_edits", "project_get", "project_validate", "run_breakpoints", "run_continue", "run_do", "run_pause", "run_start", "run_stop", "run_wait", "scenario_get", "trace_query"],
            tools.Select(tool => tool.Name).Order(StringComparer.Ordinal));
        Assert.All(tools, tool => Assert.Equal("object", tool.JsonSchema.GetProperty("type").GetString()));
        Assert.Equal(
            ["customer_export", "lot_release", "project_apply_edits", "run_breakpoints", "run_continue", "run_do", "run_pause", "run_start", "run_stop"],
            tools.Where(tool => tool.ProtocolTool.Annotations?.ReadOnlyHint != true).Select(tool => tool.Name).Order(StringComparer.Ordinal));

        // Every kind of edit is in it by its name, and a value says what it can be.
        var edits = tools.Single(tool => tool.Name == "project_apply_edits").JsonSchema.ToString();
        Assert.All(["putEndpoint", "putLink", "putNodes", "connect", "removeNodes", "$variable"], word => Assert.Contains(word, edits, StringComparison.Ordinal));
    }

    [Fact(Timeout = 30_000)]
    public async Task OnlyAPersonSaysWhatTheyMayDo()
    {
        await using var studio = new Studio(LotStart.Project);
        await using var agent = await studio.EnterAsync("Tester", TestContext.Current.CancellationToken);

        studio.Host.Access = AgentAccess.Read;
        await agent.AskAsync("project_get");
        Assert.Contains("change nothing", ErrorOf(await agent.RefusedAsync("project_apply_edits", Rename)), StringComparison.Ordinal);
        await agent.RefusedAsync("run_start", """{ "scenario": "lot-start" }""");
        Assert.Null(studio.Runs.Current);

        studio.Host.Access = AgentAccess.Off;
        await agent.RefusedAsync("project_get");
        Assert.Equal(LotStart.Project.Name, studio.Project.Name);

        // The person sees all of it, what was refused as well.
        Assert.Equal(["project_get", "run_start", "project_apply_edits", "project_get"], studio.Host.Calls.Select(call => call.Tool));
        Assert.Equal([true, true, true, false], studio.Host.Calls.Select(call => call.IsRefused));
        Assert.Equal(["Tester"], studio.Host.Agents);
    }

    [Fact(Timeout = 30_000)]
    public async Task AnAgentStartsNothingThatReachesARealMachine()
    {
        var place = new TcpTransport { Address = "127.0.0.1", Port = 5000 };
        await using var studio = new Studio(LotStart.With((Link link) => link with { Delay = TimeSpan.Zero, Transport = place }));
        await using var agent = await studio.EnterAsync("Tester", TestContext.Current.CancellationToken);

        Assert.Contains("only a person", ErrorOf(await agent.RefusedAsync("run_start", """{ "scenario": "lot-start", "speed": 1 }""")), StringComparison.Ordinal);
        Assert.Null(studio.Runs.Current);

        // And in one that a person has started it sends nothing there either.
        studio.Outside.Allowed = [place];
        var run = studio.Runs.Start(LotStart.Scenario, isPaused: true).Run!;
        Assert.Contains("only a person", ErrorOf(await agent.RefusedAsync("run_do", """{ "type": "host.send-command", "endpoint": "etch-01", "parameters": { "command": "START" } }""")), StringComparison.Ordinal);
        Assert.Empty(run.Trace.Read());

        // Nor does it have it stand still in front of the machine. It can read where it does.
        Assert.Contains("only a person", ErrorOf(await agent.RefusedAsync("run_breakpoints", """{ "nodes": [ "lot-start/send" ] }""")), StringComparison.Ordinal);
        Assert.Empty((await agent.AskAsync("run_breakpoints")).GetProperty("breakpoints").EnumerateArray());
        run.Stop();
        await run.Completion.WaitAsync(TestContext.Current.CancellationToken);
    }

    [Fact(Timeout = 30_000)]
    public async Task WhatSomebodyElseHasChangedIsNotOverwritten()
    {
        await using var studio = new Studio(LotStart.Project);
        await using var agent = await studio.EnterAsync("Tester", TestContext.Current.CancellationToken);
        var revision = (await agent.AskAsync("project_get")).GetProperty("revision").GetInt64();
        studio.Bus.Apply(new EditRequest([new RenameProject("Mine")]));

        var refused = await agent.RefusedAsync("project_apply_edits", Rename.Replace("\"label\"", $"\"baseRevision\": {revision}, \"label\"", StringComparison.Ordinal));

        Assert.Equal(IssueKinds.Stale.Code, refused.GetProperty("refusal").GetProperty("code").GetString());
        Assert.Equal("Mine", studio.Project.Name);
    }

    [Theory(Timeout = 30_000)]
    [InlineData("""{ "kind": "putLink", "link": { "id": "mes-etch-01", "host": { "endpoint": "mes", "mode": "active" }, "equipment": { "endpoint": "etch-01", "mode": "passive" }, "tcp": { "address": "192.0.2.1", "port": 5000 } } }""", "person")]
    [InlineData("""{ "kind": "teleport" }""", "teleport")]
    [InlineData("""{ "kind": "renameProject", "title": "Another" }""", "title")]
    [InlineData("""{ "kind": "removeEndpoint", "id": "Not an id" }""", "edits[0]")]
    [InlineData("""{ "kind": "putNote", "scenario": "lot-start", "note": { "id": "n", "text": "\u0007" } }""", "no letter")]
    [InlineData("""{ "kind": "putNote", "scenario": "lot-start", "note": { "id": "n", "text": "x", "colour": "beige" } }""", "note.colour")]
    [InlineData("""{ "kind": "putNodes", "scenario": "lot-start", "nodes": [ { "id": "a", "type": "flow.start", "parameters": 5 } ] }""", "edits[0]")]
    public async Task WhatCannotBeIsSaidInWords(string edit, string expected)
    {
        await using var studio = new Studio(LotStart.Project);
        await using var agent = await studio.EnterAsync("Tester", TestContext.Current.CancellationToken);

        var refused = await agent.RefusedAsync("project_apply_edits", $$"""{ "label": "x", "edits": [ {{edit}} ] }""");

        Assert.Contains(expected, ErrorOf(refused), StringComparison.Ordinal);
        Assert.Empty(studio.Session.Current!.Undo);
    }

    [Fact(Timeout = 30_000)]
    public async Task ANoteFindsAPlaceWhereItCoversNothing()
    {
        await using var studio = new Studio(LotStart.WithNotes);
        await using var agent = await studio.EnterAsync("Tester", TestContext.Current.CancellationToken);
        var before = studio.Project.FindScenario(LotStart.Scenario)!;

        await agent.AskAsync("project_apply_edits", """
            { "label": "x", "edits": [
              { "kind": "putNodes", "scenario": "lot-start", "nodes": [ { "id": "new", "type": "flow.delay", "parameters": { "seconds": 1 } } ] },
              { "kind": "putNote", "scenario": "lot-start", "note": { "id": "note-1", "text": "Shorter", "colour": "green", "node": "send" } },
              { "kind": "putNote", "scenario": "lot-start", "note": { "id": "about-new", "text": "New", "node": "new" } },
              { "kind": "putNote", "scenario": "lot-start", "note": { "id": "about-send", "text": "Also", "node": "send" } },
              { "kind": "putNote", "scenario": "lot-start", "note": { "id": "first", "text": "One" } },
              { "kind": "putNote", "scenario": "lot-start", "note": { "id": "second", "text": "Two" } },
              { "kind": "removeNote", "scenario": "lot-start", "id": "note-2" } ] }
            """);

        var after = studio.Project.FindScenario(LotStart.Scenario)!;
        Assert.Equal(before.Notes[0] with { Text = "Shorter", Colour = CanvasColour.Green }, after.Notes[0]);
        Assert.Equal(["note-1", "about-new", "about-send", "first", "second"], after.Notes.Select(note => note.Id.Value));

        var (made, about) = (after.FindNode(new("new"))!, after.Notes[1]);
        Assert.Equal(made.Position.X, about.Position.X);
        Assert.InRange(about.Position.Y + about.Height, made.Position.Y - 50, made.Position.Y);
        Assert.All(after.Notes.Skip(3), note => Assert.True(note.Position.Y + note.Height < after.Nodes.Min(node => node.Position.Y)));

        foreach (var (one, other) in after.Notes.SelectMany(one => after.Notes.Where(other => other != one).Select(other => (one, other))))
        {
            Assert.False(
                one.Position.X < other.Position.X + other.Width && other.Position.X < one.Position.X + one.Width
                && one.Position.Y < other.Position.Y + other.Height && other.Position.Y < one.Position.Y + one.Height,
                $"{one.Id} covers {other.Id}");
        }

        // As it reads it, so it can write it.
        var read = (await agent.AskAsync("scenario_get", """{ "scenario": "lot-start" }""")).GetProperty("scenario").GetProperty("notes");
        Assert.Equal("""{"id":"note-1","text":"Shorter","colour":"green","node":"send"}""", read[0].ToString().ReplaceLineEndings(string.Empty).Replace(" ", string.Empty, StringComparison.Ordinal));
        Assert.Single(studio.Session.Current!.Undo);
    }

    [Fact(Timeout = 30_000)]
    public async Task AKeptMessageHasAnotherNameInEveryStep()
    {
        await using var studio = new Studio(LotStart.Project);
        await using var agent = await studio.EnterAsync("Tester", TestContext.Current.CancellationToken);

        await agent.AskAsync("project_apply_edits", """
            { "label": "x", "edits": [
              { "kind": "putMessage", "id": "s1f1", "sml": "S1F1 W ." },
              { "kind": "putNodes", "scenario": "lot-start", "nodes": [ { "id": "ask", "type": "message.send", "endpoint": "etch-01", "parameters": { "template": "s1f1" } } ] },
              { "kind": "renameMessage", "id": "s1f1", "newId": "who-is-there" } ] }
            """);

        Assert.Equal("who-is-there", studio.Project.Messages.Single().Id.Value);
        Assert.Equal((ParameterValue)"who-is-there", studio.Project.FindScenario(LotStart.Scenario)!.FindNode(new("ask"))!["template"]);

        // A name that is taken stays with who has it.
        var refused = await agent.RefusedAsync("project_apply_edits", """
            { "label": "x", "edits": [
              { "kind": "putMessage", "id": "other", "sml": "S1F1 W ." },
              { "kind": "renameMessage", "id": "other", "newId": "who-is-there" } ] }
            """);
        Assert.Equal(IssueKinds.Exists.Code, refused.GetProperty("refusal").GetProperty("code").GetString());
        Assert.Single(studio.Project.Messages);
    }

    [Fact(Timeout = 30_000)]
    public async Task ACopyIsAlreadyThereForWhatComesAfterIt()
    {
        await using var studio = new Studio(LotStart.ForTwo);
        await using var agent = await studio.EnterAsync("Tester", TestContext.Current.CancellationToken);

        await agent.AskAsync("project_apply_edits", """
            { "label": "x", "customer": "borealis", "edits": [
              { "kind": "copyEndpoint", "id": "etch-01", "newId": "etch-02", "name": "ETCH-02" },
              { "kind": "putLink", "link": { "id": "mes-etch-02", "host": { "endpoint": "mes", "deviceId": 7, "mode": "active" }, "equipment": { "endpoint": "etch-02", "deviceId": 7, "mode": "passive" } } },
              { "kind": "copyScenario", "id": "lot-start", "newId": "again", "name": "Again" },
              { "kind": "putNodes", "scenario": "again", "nodes": [ { "id": "warm-up", "type": "flow.delay", "parameters": { "seconds": 9 } } ] },
              { "kind": "connect", "scenario": "again", "edges": [ { "from": "report.next", "to": "late.in" } ] } ] }
            """);

        var (first, copy) = (studio.Project.FindScenario(LotStart.Scenario)!, studio.Project.FindScenario(new("again"))!);
        Assert.Equal((first.Nodes.Count, first.Edges.Count + 1), (copy.Nodes.Count, copy.Edges.Count));
        Assert.Equal(first.Nodes.Select(node => node.Position), copy.Nodes.Select(node => node.Position));

        // What comes after the copy is theirs alone, and the copy is everybody's.
        Assert.Equal(1, studio.Project.FindLink(new("mes-etch-02"))!.Equipment.DeviceId);
        Assert.Equal(7, studio.Session.Current!.For(LotStart.Borealis.Id)!.Project.FindLink(new("mes-etch-02"))!.Equipment.DeviceId);

        // The first place in the first row, beside the host and in front of the machine that is there.
        Assert.Equal(new Placement(-0.5, 0), studio.Project.FindEndpoint(new("etch-02"))!.Placement);
        Assert.Equal(studio.Project.FindEndpoint(LotStart.Etcher)!.Definition, studio.Project.FindEndpoint(new("etch-02"))!.Definition);
    }

    /// <summary>One link that leads out of Studio is a person's to make, and so is one more of it.</summary>
    [Theory(Timeout = 30_000)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AMachineThatIsReachedFromOutsideIsNotCopied(bool isOnlyForACustomer)
    {
        var place = new TcpTransport { Address = "192.0.2.1", Port = 5000 };
        var cable = LotStart.Project.Links[0];
        await using var studio = new Studio(isOnlyForACustomer
            ? LotStart.Project with { Customers = [LotStart.Acme with { Links = [new() { Link = cable.Id, Transport = place }] }] }
            : LotStart.Project with { Links = [cable with { Transport = place }] });
        await using var agent = await studio.EnterAsync("Tester", TestContext.Current.CancellationToken);

        var refused = await agent.RefusedAsync("project_apply_edits", """{ "label": "x", "edits": [ { "kind": "copyEndpoint", "id": "etch-01", "newId": "etch-02", "name": "ETCH-02" } ] }""");
        Assert.Contains("person", ErrorOf(refused), StringComparison.Ordinal);
        Assert.Single(studio.Project.Links);
    }

    [Fact(Timeout = 30_000)]
    public async Task WhatIsNewFindsAPlaceAndWhatIsThereKeepsIts()
    {
        await using var studio = new Studio(LotStart.Project);
        await using var agent = await studio.EnterAsync("Tester", TestContext.Current.CancellationToken);
        var before = studio.Project;
        var scenario = before.FindScenario(LotStart.Scenario)!;

        await agent.AskAsync("project_apply_edits", """
            { "label": "x", "edits": [
              { "kind": "putEndpoint", "id": "etch-02", "name": "ETCH-02", "role": "equipment" },
              { "kind": "putEndpoint", "id": "etch-03", "name": "ETCH-03", "role": "equipment" },
              { "kind": "putNodes", "scenario": "lot-start", "nodes": [
                { "id": "new-1", "type": "flow.delay", "parameters": { "seconds": 1 } },
                { "id": "new-2", "type": "flow.delay", "parameters": { "seconds": 1 } },
                { "id": "new-3", "type": "flow.delay", "parameters": { "seconds": 1 } },
                { "id": "new-4", "type": "check.log", "parameters": { "text": "x" } } ] },
              { "kind": "connect", "scenario": "lot-start", "edges": [
                { "from": "new-1.next", "to": "new-2.in" }, { "from": "new-2.next", "to": "new-3.in" } ] } ] }
            """);

        var after = studio.Project.FindScenario(LotStart.Scenario)!;
        Assert.All(scenario.Nodes, node => Assert.Equal(node, after.FindNode(node.Id)));
        Assert.Distinct(after.Nodes.Select(node => node.Position));

        // As they follow each other from the left to the right, below what was there.
        var line = Enumerable.Range(1, 3).Select(number => after.FindNode(new Id<Node>($"new-{number}"))!.Position).ToList();
        Assert.True(line[0].X < line[1].X && line[1].X < line[2].X);
        Assert.Single(line.Select(place => place.Y).Distinct());
        Assert.All(line, place => Assert.True(place.Y > scenario.Nodes.Max(node => node.Position.Y)));

        // Nobody stands in anybody.
        var places = studio.Project.Endpoints.Select(endpoint => endpoint.Placement).ToList();
        Assert.All(places, one => Assert.All(places.Where(other => other != one), other => Assert.True(Math.Abs(one.X - other.X) >= 2.5 || Math.Abs(one.Z - other.Z) >= 2.5)));
        Assert.Distinct(places);
    }

    [Fact(Timeout = 30_000)]
    public async Task TheTraceIsReadInParts()
    {
        await using var studio = new Studio(LotStart.Project);
        await using var agent = await studio.EnterAsync("Tester", TestContext.Current.CancellationToken);
        Assert.Contains("run_start", ErrorOf(await agent.RefusedAsync("trace_query")), StringComparison.Ordinal);

        var before = DateTimeOffset.Now;
        await agent.AskAsync("run_start", """{ "scenario": "lot-start" }""");
        var ended = await agent.AskAsync("run_wait");
        Assert.Equal("passed", ended.GetProperty("outcome").GetString());

        // The user reads the time of day in the window. With this an agent can say it as well.
        var startedAt = ended.GetProperty("startedAt").GetDateTimeOffset();
        Assert.InRange(startedAt, before, DateTimeOffset.Now);
        Assert.Equal(TimeZoneInfo.Local.GetUtcOffset(startedAt), startedAt.Offset);

        List<long> parts = [];
        long? next = 0;

        while (next is { } after)
        {
            var part = await agent.AskAsync("trace_query", $$"""{ "after": {{after}}, "most": 4, "kinds": [ "message" ] }""");
            parts.AddRange(part.GetProperty("events").EnumerateArray().Select(happened => happened.GetProperty("seq").GetInt64()));
            next = part.TryGetProperty("next", out var more) ? more.GetInt64() : null;
        }

        var all = await agent.AskAsync("trace_query", """{ "most": 300, "kinds": [ "message" ], "sml": true }""");
        var events = all.GetProperty("events").EnumerateArray().ToList();
        Assert.True(parts.Count > 4);
        Assert.Equal(events.Select(happened => happened.GetProperty("seq").GetInt64()), parts);
        Assert.Contains(events, happened => happened.GetProperty("message").GetString() == "S2F41" && happened.GetProperty("sml").GetString()!.Contains("START", StringComparison.Ordinal));
        Assert.All(events, happened => Assert.Equal("message", happened.GetProperty("kind").GetString()));

        var one = await agent.AskAsync("trace_query", """{ "message": "s2f41" }""");
        Assert.All(one.GetProperty("events").EnumerateArray(), happened => Assert.Equal("S2F41", happened.GetProperty("message").GetString()));
        Assert.NotEmpty(one.GetProperty("events").EnumerateArray());

        // Whoever reads to the end finds there how it ended.
        var end = (await agent.AskAsync("trace_query", """{ "most": 300, "kinds": [ "end" ] }""")).GetProperty("events").EnumerateArray();
        Assert.Equal("passed", Assert.Single(end).GetProperty("outcome").GetString());
    }

    [Fact(Timeout = 30_000)]
    public async Task ARunOfAPersonIsTheirs()
    {
        await using var studio = new Studio(LotStart.Project);
        await using var agent = await studio.EnterAsync("Tester", TestContext.Current.CancellationToken);
        await agent.RefusedAsync("run_stop");

        var run = studio.Runs.Start(LotStart.Scenario, isPaused: true).Run!;
        Assert.Contains("Only they", ErrorOf(await agent.RefusedAsync("run_stop")), StringComparison.Ordinal);
        Assert.Contains("Only they", ErrorOf(await agent.RefusedAsync("run_pause")), StringComparison.Ordinal);
        Assert.Contains("Only they", ErrorOf(await agent.RefusedAsync("run_continue")), StringComparison.Ordinal);
        Assert.Equal(RunState.Paused, run.State);
        await agent.RefusedAsync("run_start", """{ "scenario": "lot-start" }""");
        Assert.False(run.Completion.IsCompleted);

        // And what an agent has started it can stop.
        run.Stop();
        await run.Completion.WaitAsync(TestContext.Current.CancellationToken);
        await agent.AskAsync("run_start", """{ "scenario": "lot-start", "speed": 0.1 }""");
        await agent.AskAsync("run_stop");
        Assert.Equal("stopped", (await agent.AskAsync("run_wait")).GetProperty("outcome").GetString());
    }

    /// <summary>An agent that looks for something has a run stand still where that is, and sees the trace up to there.</summary>
    [Fact(Timeout = 30_000)]
    public async Task AnAgentHasARunStandStill()
    {
        await using var studio = new Studio(LotStart.Project);
        await using var agent = await studio.EnterAsync("Tester", TestContext.Current.CancellationToken);
        studio.Breakpoints.Set([new NodeRef(LotStart.Scenario, new("enable")), new NodeRef(LotStart.Scenario, new("gone"))], isSet: true);

        // The user has put one there, and one at a step that there is no more.
        Assert.Equal(["lot-start/enable"], Names(await agent.AskAsync("run_breakpoints"), "breakpoints"));
        Assert.Equal(["lot-start/enable", "lot-start/hello"], Names(await agent.AskAsync("run_breakpoints", """{ "nodes": [ "lot-start/hello" ] }"""), "breakpoints"));
        Assert.Contains("scenario/node", ErrorOf(await agent.RefusedAsync("run_breakpoints", """{ "nodes": [ "lot-start/send", "hello" ] }""")), StringComparison.Ordinal);
        Assert.Contains("lot-start/nobody", ErrorOf(await agent.RefusedAsync("run_breakpoints", """{ "nodes": [ "lot-start/nobody" ] }""")), StringComparison.Ordinal);
        Assert.Contains("gives a value", ErrorOf(await agent.RefusedAsync("run_breakpoints", """{ "nodes": [ "lot-start/etcher" ] }""")), StringComparison.Ordinal);
        Assert.Equal(3, studio.Breakpoints.All.Count);

        await agent.AskAsync("run_start", """{ "scenario": "lot-start" }""");
        var standing = await agent.AskAsync("run_wait");
        Assert.Equal(("paused", false), (standing.GetProperty("state").GetString(), standing.TryGetProperty("outcome", out _)));
        Assert.Equal(["lot-start/hello"], Names(standing, "pausesBefore"));
        Assert.Equal(["start", "connect"], studio.Runs.Current!.Nodes());

        // One node further, then to the one of the user, and then to one that nobody has put anything at.
        await agent.AskAsync("run_continue", """{ "oneNode": true }""");
        Assert.Equal(["lot-start/reports"], Names(await agent.AskAsync("run_wait"), "pausesBefore"));
        await agent.AskAsync("run_continue");
        Assert.Equal(["lot-start/enable"], Names(await agent.AskAsync("run_wait"), "pausesBefore"));
        Assert.Equal(["lot-start/enable"], Names(await agent.AskAsync("run_breakpoints", """{ "nodes": [ "lot-start/hello" ], "isSet": false }"""), "breakpoints"));
        await agent.RefusedAsync("run_continue", """{ "until": "lot-start/nobody" }""");
        Assert.Equal(RunState.Paused, studio.Runs.Current!.State);
        await agent.AskAsync("run_continue", """{ "until": "lot-start/started" }""");
        Assert.Equal(["lot-start/started"], Names(await agent.AskAsync("run_wait"), "pausesBefore"));
        await agent.AskAsync("run_continue");
        Assert.Equal("passed", (await agent.AskAsync("run_wait")).GetProperty("outcome").GetString());

        // It can begin with that as well.
        studio.Breakpoints.Clear();
        await agent.AskAsync("run_start", """{ "scenario": "lot-start", "until": "lot-start/reports" }""");
        Assert.Equal(["lot-start/reports"], Names(await agent.AskAsync("run_wait"), "pausesBefore"));
        await agent.AskAsync("run_stop");
        await agent.AskAsync("run_wait");
        await agent.RefusedAsync("run_continue");

        // A pause stops the clock at once. Where the nodes have begun already there is none that it stands before.
        await agent.AskAsync("run_start", """{ "scenario": "lot-start", "speed": 0.1 }""");
        await studio.Runs.Current!.SeeWaitingAsync("started", TestContext.Current.CancellationToken);
        await agent.AskAsync("run_pause");
        var paused = await agent.AskAsync("run_wait", """{ "seconds": 0 }""");
        Assert.Equal("paused", paused.GetProperty("state").GetString());
        Assert.Empty(Names(paused, "pausesBefore"));
        await agent.AskAsync("run_stop");

        static string[] Names(JsonElement answer, string list) => [.. answer.GetProperty(list).EnumerateArray().Select(name => name.GetString()!)];
    }

    /// <summary>What somebody can do with the mouse in a run an agent can do too, and the trace says that it was done by hand.</summary>
    [Fact(Timeout = 30_000)]
    public async Task AnAgentDoesSomethingInARun()
    {
        await using var studio = new Studio(LotStart.Project);
        await using var agent = await studio.EnterAsync("Tester", TestContext.Current.CancellationToken);
        const string Ends = """{ "type": "equipment.trigger-event", "endpoint": "etch-01", "parameters": { "event": 102 } }""";

        Assert.Equal("SGS3016", (await agent.RefusedAsync("run_do", Ends)).GetProperty("reason").GetProperty("code").GetString());

        // The machine takes its time here, so there is some for it.
        var run = studio.Runs.Start(LotStart.Scenario, speed: 0.1).Run!;
        await run.SeeAsync<FrameSent>(frame => frame.Name == "S2F42", TestContext.Current.CancellationToken);
        var revision = studio.Session.Current!.Revision;
        var done = await agent.AskAsync("run_do", Ends);
        Assert.True(done.GetProperty("isDone").GetBoolean());
        Assert.Equal("next", done.GetProperty("port").GetString());
        Assert.Equal(revision, studio.Session.Current!.Revision);

        var shown = Assert.Single((await agent.AskAsync("trace_query", """{ "kinds": [ "hand" ] }""")).GetProperty("events").EnumerateArray());
        Assert.Equal(("etch-01", "equipment.trigger-event", 102), (shown.GetProperty("machine").GetString(), shown.GetProperty("what").GetString(), shown.GetProperty("parameters").GetProperty("event").GetInt32()));

        // The same things are wrong with it as with a step, and are said in the same way.
        Assert.Equal("SGS2001", (await agent.RefusedAsync("run_do", Ends.Replace("102", "999", StringComparison.Ordinal))).GetProperty("reason").GetProperty("code").GetString());
        Assert.Equal("SGS2005", (await agent.RefusedAsync("run_do", Ends.Replace("etch-01", "nobody", StringComparison.Ordinal))).GetProperty("reason").GetProperty("code").GetString());
        Assert.Equal("SGS2007", (await agent.RefusedAsync("run_do", Ends.Replace("102", "\"last\"", StringComparison.Ordinal))).GetProperty("reason").GetProperty("code").GetString());
        Assert.Single(run.Trace.Read().OfType<DoneByHand>());
        var refusal = ErrorOf(await agent.RefusedAsync("run_do", """{ "type": "host.wait-for-event", "endpoint": "etch-01", "parameters": { "event": 102 } }"""));
        Assert.Contains("fault.cut-cable", refusal, StringComparison.Ordinal);
        Assert.DoesNotContain("host.on-event", refusal, StringComparison.Ordinal);

        run.Stop();
        await run.Completion.WaitAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>From a project that makes nothing to a line that runs, and a lot that an agent lets go on.</summary>
    [Fact(Timeout = 60_000)]
    public async Task AnAgentBuildsALineAndRunsIt()
    {
        await using var studio = new Studio(SmallFab.Project with { Products = [], Plan = new(), Scenarios = SmallFab.Project.Scenarios.RemoveAll(scenario => scenario.Id == SmallFab.Inspect) });
        await using var agent = await studio.EnterAsync("Tester", TestContext.Current.CancellationToken);
        Assert.Contains("SGS3017", (await agent.RefusedAsync("run_start")).ToString(), StringComparison.Ordinal);
        Assert.Contains("No line has run", ErrorOf(await agent.RefusedAsync("line_get")), StringComparison.Ordinal);

        await agent.AskAsync("project_apply_edits", """
            { "label": "Chips", "edits": [
              { "kind": "putScenario", "id": "look", "name": "Look" },
              { "kind": "putNodes", "scenario": "look", "nodes": [
                { "id": "start", "type": "flow.start" },
                { "id": "units", "type": "lot.units" },
                { "id": "odd", "type": "flow.chance", "parameters": { "percent": 50 } },
                { "id": "take-out", "type": "lot.reject", "parameters": { "reason": "odd" } },
                { "id": "first", "type": "flow.switch", "parameters": { "cases": [ "chip-1" ] } },
                { "id": "lot", "type": "data.variable", "parameters": { "variable": "lot.id" } },
                { "id": "closed", "type": "check.fail", "parameters": { "reason": "{lot.id} has no papers" } } ] },
              { "kind": "connect", "scenario": "look", "edges": [
                { "from": "start.next", "to": "units.in" }, { "from": "units.body", "to": "odd.in" }, { "from": "odd.yes", "to": "take-out.in" },
                { "from": "units.done", "to": "first.in" }, { "from": "lot.value", "to": "first.value" }, { "from": "first.case:chip-1", "to": "closed.in" } ] },
              { "kind": "putProduct", "id": "chip", "product": { "name": "Chip", "lotCode": "chip-{number}", "lotSize": 10, "route": [
                { "name": "Saw", "machines": [ "saw-01" ], "preparation": "make-ready", "scenario": "process", "seconds": 20 },
                { "name": "Look", "machines": [ "test-01" ], "scenario": "look" } ] } },
              { "kind": "setPlan", "plan": { "releaseSeconds": 5, "mostLots": 4 } } ] }
            """);

        var project = await agent.AskAsync("project_get");
        Assert.Equal(2, project.GetProperty("products")[0].GetProperty("steps").GetInt32());
        Assert.Equal(4, project.GetProperty("plan").GetProperty("mostLots").GetInt32());
        Assert.Equal(0, project.GetProperty("errors").GetInt32());
        Assert.Equal("make-ready", (await agent.AskAsync("product_get", """{ "product": "chip" }""")).GetProperty("product").GetProperty("route")[0].GetProperty("preparation").GetString());

        Assert.Contains("from 0.1 to 1000", ErrorOf(await agent.RefusedAsync("run_start", """{ "speed": 2000 }""")), StringComparison.Ordinal);
        await agent.AskAsync("run_start", """{ "speed": 1000 }""");
        var run = studio.Runs.Current!;
        await run.SeeAsync<LotChanged>(changed => changed is { Lot: "chip-1", State: LotState.Held }, TestContext.Current.CancellationToken);
        await run.SeeAsync<LotChanged>(changed => changed is { Lot: "chip-3", State: LotState.Done }, TestContext.Current.CancellationToken);

        // It is held, with what it is held for, and the others have gone by.
        var line = await agent.AskAsync("line_get", """{ "states": [ "held" ] }""");
        var held = Assert.Single(line.GetProperty("lots").EnumerateArray());
        Assert.Equal(("chip-1", "Look"), (held.GetProperty("id").GetString(), held.GetProperty("step").GetString()));
        Assert.Contains("chip-1 has no papers", held.GetProperty("trouble").ToString(), StringComparison.Ordinal);
        Assert.Equal(1, line.GetProperty("count").GetProperty("held").GetInt32());
        Assert.Equal(["saw-01", "test-01"], line.GetProperty("machines").EnumerateArray().Select(machine => machine.GetProperty("machine").GetString()!));

        var one = await agent.AskAsync("line_get", """{ "lot": "chip-1" }""");
        Assert.Equal(["Saw", "Look"], one.GetProperty("lot").GetProperty("visits").EnumerateArray().Select(visit => visit.GetProperty("step").GetString()!));
        Assert.Equal(10, one.GetProperty("units").GetArrayLength());
        Assert.Contains(one.GetProperty("units").EnumerateArray(), unit => unit.TryGetProperty("reason", out var reason) && reason.GetString() == "odd");

        // What happened with a lot, and with a machine.
        var told = await agent.AskAsync("trace_query", """{ "lot": "chip-1", "most": 300 }""");
        Assert.All(told.GetProperty("events").EnumerateArray(), happened => Assert.Equal("chip-1", happened.GetProperty("lot").GetString()));
        Assert.Contains(told.GetProperty("events").EnumerateArray(), happened => happened.GetProperty("kind").GetString() == "lot" && happened.GetProperty("state").GetString() == "held");
        Assert.Contains(told.GetProperty("events").EnumerateArray(), happened => happened.GetProperty("kind").GetString() == "message");
        told = await agent.AskAsync("trace_query", """{ "machine": "test-01", "most": 300 }""");
        Assert.NotEmpty(told.GetProperty("events").EnumerateArray());
        Assert.DoesNotContain("saw-01", told.ToString(), StringComparison.Ordinal);

        await agent.AskAsync("lot_release", """{ "lot": "chip-1" }""");
        await run.SeeAsync<LotChanged>(changed => changed is { Lot: "chip-1", State: LotState.Running, Step: 1 } && changed.At.TotalSeconds > held.GetProperty("since").GetDouble(), TestContext.Current.CancellationToken);
        Assert.Contains("is not on hold", ErrorOf(await agent.RefusedAsync("lot_release", """{ "lot": "chip-3" }""")), StringComparison.Ordinal);

        var wait = await agent.AskAsync("run_wait", """{ "seconds": 0 }""");
        Assert.True(wait.GetProperty("line").GetProperty("done").GetInt64() >= 2);
        await agent.AskAsync("run_stop");
        await run.Completion.WaitAsync(TestContext.Current.CancellationToken);

        // All of it was one step for the user.
        studio.Bus.Undo();
        Assert.Empty(studio.Project.Products);
    }

    [Fact(Timeout = 60_000)]
    public async Task ACustomerIsReadChangedAndRun()
    {
        await using var studio = new Studio(LotStart.ForTwo);
        await using var agent = await studio.EnterAsync("Tester", TestContext.Current.CancellationToken);

        var customers = (await agent.AskAsync("project_get")).GetProperty("customers").EnumerateArray().Select(customer => customer.GetProperty("id").GetString());
        Assert.Equal(["acme", "borealis"], customers);
        var differences = await agent.AskAsync("customer_get", """{ "customer": "borealis" }""");
        Assert.Equal(30021, differences.GetProperty("customer").GetProperty("endpoints").GetProperty("etch-01").GetProperty("events").GetProperty("101").GetInt32());
        Assert.Contains("30021", (await agent.AskAsync("equipment_get", """{ "endpoint": "etch-01", "customer": "borealis" }""")).ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("30021", (await agent.AskAsync("equipment_get", """{ "endpoint": "etch-01" }""")).ToString(), StringComparison.Ordinal);

        // It writes what it read, with another time in it, and only that is different afterwards.
        var node = (await agent.AskAsync("scenario_get", """{ "scenario": "lot-start", "customer": "borealis" }"""))
            .GetProperty("scenario").GetProperty("nodes").EnumerateArray().Single(one => one.GetProperty("id").GetString() == "started").ToString();
        Assert.Contains("30021", node, StringComparison.Ordinal);
        var edit = $$"""{ "customer": "borealis", "label": "Longer", "edits": [{ "kind": "putNodes", "scenario": "lot-start", "nodes": [{{node.Replace("\"seconds\":30", "\"seconds\":60", StringComparison.Ordinal)}}] }] }""";
        await agent.AskAsync("project_apply_edits", edit.Replace("{ \"customer\"", "{ \"dryRun\": true, \"customer\"", StringComparison.Ordinal));
        Assert.Equal(LotStart.ForTwo.Customers, studio.Project.Customers);
        await agent.AskAsync("project_apply_edits", edit);

        Assert.Equal(LotStart.Project.Scenarios, studio.Project.Scenarios);
        Assert.Equal(
            LotStart.Borealis.With(new NodeOverride { Scenario = LotStart.Scenario, Node = new("started"), Fields = [new("seconds", 60)] }),
            studio.Project.FindCustomer(LotStart.Borealis.Id));

        await agent.AskAsync("project_apply_edits", """
            { "label": "People", "edits": [
                { "kind": "putCustomer", "id": "cygnus", "name": "Cygnus" }, { "kind": "putCustomer", "id": "borealis", "name": "Borealis 2" },
                { "kind": "removeCustomer", "id": "acme" } ] }
            """);
        Assert.Equal(["Borealis 2", "Cygnus"], studio.Project.Customers.Select(customer => customer.Name));
        Assert.False(studio.Project.FindCustomer(LotStart.Borealis.Id)!.IsEmpty);

        Assert.Contains("borealis, cygnus", ErrorOf(await agent.RefusedAsync("project_validate", """{ "customer": "acme" }""")), StringComparison.Ordinal);
        await agent.AskAsync("run_start", """{ "scenario": "lot-start", "customer": "borealis" }""");
        await studio.Runs.Current!.Completion.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Contains("30021", (await agent.AskAsync("trace_query", """{ "message": "S6F11", "sml": true }""")).ToString(), StringComparison.Ordinal);
    }

    /// <summary>What a customer has leaves Studio only when a person has said where it goes.</summary>
    [Fact(Timeout = 30_000)]
    public async Task APackageIsForAPersonToWrite()
    {
        var export = new TestExport();
        await using var studio = new Studio(LotStart.ForTwo, export: export);
        await using var agent = await studio.EnterAsync("claude", TestContext.Current.CancellationToken);

        var asked = agent.AskAsync("customer_export", """{ "customer": "borealis" }""");
        await Studio.UntilAsync(() => export.Asked.Count == 1);
        Assert.Equal(("claude", "Borealis", "ETCH-3000B"), (export.Asked[0].Agent, export.Asked[0].State.Customer!.Name, export.Asked[0].State.Project.Endpoints[1].Definition.Model));
        Assert.False(asked.IsCompleted);

        // One question at a time.
        Assert.Contains("still being asked", (await agent.RefusedAsync("customer_export")).GetProperty("error").GetString(), StringComparison.Ordinal);
        Assert.Single(export.Asked);

        export.Answer.SetResult("C:/borealis.sgspkg");
        Assert.Equal("C:/borealis.sgspkg", (await asked).GetProperty("file").GetString());

        export.Answer = new();
        export.Answer.SetResult(null);
        Assert.False((await agent.RefusedAsync("customer_export")).GetProperty("isWritten").GetBoolean());
        Assert.Null(export.Asked[1].State.Customer);

        studio.Host.Access = AgentAccess.Read;
        await agent.RefusedAsync("customer_export");
        Assert.Equal(2, export.Asked.Count);
    }

    [Fact(Timeout = 30_000)]
    public async Task APersonMayTakeTheirTime()
    {
        var (export, time) = (new TestExport(), new FakeTimeProvider());
        await using var studio = new Studio(LotStart.Project, export: export, time: time);
        await using var agent = await studio.EnterAsync("claude", TestContext.Current.CancellationToken);

        var asked = agent.AskAsync("customer_export");
        await Studio.UntilAsync(() =>
        {
            time.Advance(TimeSpan.FromSeconds(1));
            return asked.IsCompleted;
        });
        Assert.Contains("not answered yet", (await asked).GetProperty("reason").GetString(), StringComparison.Ordinal);
        Assert.InRange((time.GetUtcNow() - time.Start).TotalSeconds, 50, double.MaxValue);
    }

    [Fact(Timeout = 30_000)]
    public async Task WithoutAWindowThereIsNobodyToAsk()
    {
        await using var studio = new Studio(LotStart.Project);
        await using var agent = await studio.EnterAsync("claude", TestContext.Current.CancellationToken);
        Assert.Contains("nobody to ask", (await agent.RefusedAsync("customer_export")).GetProperty("error").GetString(), StringComparison.Ordinal);
    }

    [Fact(Timeout = 30_000)]
    public async Task WhatThereIsCanBeLookedUp()
    {
        await using var studio = new Studio(LotStart.Project);
        await using var agent = await studio.EnterAsync("Tester", TestContext.Current.CancellationToken);

        var found = await agent.AskAsync("message_search", """{ "text": "s2f41" }""");
        Assert.Equal("S2F41", Assert.Single(found.GetProperty("messages").EnumerateArray()).GetProperty("key").GetString());
        Assert.Contains("S2F41", found.GetProperty("messages")[0].GetProperty("example").GetString(), StringComparison.Ordinal);

        var type = Assert.Single((await agent.AskAsync("node_catalog", """{ "types": [ "host.send-command" ] }""")).EnumerateArray());
        Assert.Contains("refused", type.GetProperty("outputs").EnumerateArray().Select(port => port.GetProperty("name").GetString()));
        await agent.RefusedAsync("node_catalog", """{ "types": [ "host.fly" ] }""");

        Assert.Equal("START", (await agent.AskAsync("equipment_get", """{ "endpoint": "etch-01" }""")).GetProperty("definition").GetProperty("commands")[0].GetProperty("name").GetString());
        Assert.Contains("etch-01", ErrorOf(await agent.RefusedAsync("equipment_get", """{ "endpoint": "mes" }""")), StringComparison.Ordinal);

        // What a scenario is read as can be written again, and nothing changes by it.
        var scenario = (await agent.AskAsync("scenario_get", """{ "scenario": "lot-start" }""")).GetProperty("scenario");
        var again = await agent.AskAsync("project_apply_edits", $$"""{ "label": "x", "edits": [ { "kind": "putNodes", "scenario": "lot-start", "nodes": {{scenario.GetProperty("nodes")}} } ] }""");
        Assert.Equal("unchanged", again.GetProperty("outcome").GetString());
    }

    private static string ErrorOf(JsonElement answer) => answer.GetProperty("error").GetString()!;
}
