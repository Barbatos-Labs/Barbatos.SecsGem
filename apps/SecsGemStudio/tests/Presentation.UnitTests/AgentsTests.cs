// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Mcp;
using Barbatos.SecsGemStudio.Presentation.Agents;

namespace Barbatos.SecsGemStudio.Presentation.UnitTests;

/// <summary>What a person sees of the agents.</summary>
public sealed class AgentsTests
{
    [Fact(Timeout = 15_000)]
    public Task ThePageSaysWhoIsThereAndWhatTheyDid() => Desk.SampleAsync(async desk =>
    {
        var page = desk.Get<AgentsViewModel>();
        Assert.False(page.IsListening);
        Assert.StartsWith("No agent can come in", page.Status, StringComparison.Ordinal);

        page.Start();
        desk.Agents.Tell();
        await Desk.UntilAsync(() => page.IsListening);
        Assert.True(page.IsQuiet);

        desk.Agents.Names.Add("Claude Code");
        desk.Agents.Done.Insert(0, new AgentCall(1, desk.Time.GetUtcNow(), "Claude Code", "project_get", "Etch line", false));
        desk.Agents.Done.Insert(0, new AgentCall(2, desk.Time.GetUtcNow(), "Claude Code", "run_start", "Nothing runs.", true));
        desk.Agents.Tell();
        await Desk.UntilAsync(() => page.Calls.Count == 2);
        Assert.Equal("Connected: Claude Code", page.Status);
        Assert.Equal([("run_start", true), ("project_get", false)], page.Calls.Select(call => (call.Tool, call.IsRefused)));

        // What was there stays, and nothing comes twice.
        var before = page.Calls[0];
        desk.Agents.Done.Insert(0, new AgentCall(3, desk.Time.GetUtcNow(), "Claude Code", "project_apply_edits", "Lot Start", false, IsTrial: true));
        desk.Agents.Tell();
        await Desk.UntilAsync(() => page.Calls.Count == 3);
        Assert.Same(before, page.Calls[1]);
        Assert.Equal("Only tried: Lot Start", page.Calls[0].Detail);
    });

    [Fact(Timeout = 15_000)]
    public Task WhatTheyMayDoIsKept() => Desk.SampleAsync(desk =>
    {
        desk.Settings.AgentAccess = "Read";
        var page = desk.Get<AgentsViewModel>();
        Assert.Equal((AgentAccess.Read, AgentAccess.Read), (desk.Agents.Access, page.Choice!.Access));

        page.Choice = page.Choices.Single(choice => choice.Access == AgentAccess.Off);
        Assert.Equal((AgentAccess.Off, "Off"), (desk.Agents.Access, desk.Settings.AgentAccess));

        // Another language says the same in other words, and allows nothing by it.
        desk.Texts.Culture = desk.Texts.Cultures.Single(culture => culture.Name == "vi-VN");
        Assert.Equal((AgentAccess.Off, "không làm gì"), (page.Choice!.Access, page.Choice.Text));
        Assert.Equal((AgentAccess.Off, "Off"), (desk.Agents.Access, desk.Settings.AgentAccess));
    });

    [Fact(Timeout = 15_000)]
    public Task WhatAnAgentChangedIsLitForAWhile() => Desk.SampleAsync(async desk =>
    {
        var scenario = desk.Scenario.Id;
        var bus = desk.Get<IProjectCommandBus>();
        var node = desk.Scenario.FindNode(new Id<Node>("warm-up"))!;

        // A person who does the same sees it under their own hand.
        bus.Apply(new EditRequest([new ChangeNode(scenario, node with { Comment = "mine" })]) { Label = "edit.node" });
        await Desk.UntilAsync(() => Shown("warm-up").Comment == "mine");
        Assert.DoesNotContain(desk.Graph.Nodes, shown => shown.IsTouched);

        bus.Apply(new EditRequest([new ChangeNode(scenario, node with { Comment = "its" })]) { Label = "Chậm lại", Origin = EditOrigin.Agent("Claude Code") });
        await Desk.UntilAsync(() => Shown("warm-up").Comment == "its");
        Assert.Equal(["warm-up"], desk.Graph.Nodes.Where(shown => shown.IsTouched).Select(shown => shown.Id.Value));
        Assert.Contains("Claude Code: Chậm lại", desk.Shell.UndoText, StringComparison.Ordinal);

        desk.Time.Advance(TimeSpan.FromSeconds(5));
        await Desk.UntilAsync(() => !Shown("warm-up").IsTouched);

        // Taken back by a person, it is not lit again.
        desk.Project.Undo();
        await Desk.UntilAsync(() => Shown("warm-up").Comment == "mine");
        Assert.DoesNotContain(desk.Graph.Nodes, shown => shown.IsTouched);

        Graph.NodeViewModel Shown(string id) => desk.Graph.Nodes.Single(shown => shown.Id.Value == id);
    });
}
