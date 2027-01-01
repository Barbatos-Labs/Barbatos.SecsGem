// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Production;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.Tests;
using static Barbatos.SecsGemStudio.Tests.LotStart;

namespace Barbatos.SecsGemStudio.Editing.UnitTests;

/// <summary>What each change does, and what each refuses.</summary>
public sealed class EditTests
{
    private static readonly Endpoint Second = new() { Id = new("etch-02"), Name = "Etcher 2", Role = EndpointRole.Equipment };
    private static readonly Node Alone = Step("alone", "check.log");
    private static readonly Product Chip = new() { Id = new("chip"), Name = "Chip" };

    /// <summary>A change, and why it is refused.</summary>
    private static readonly (string Name, ProjectEdit Edit, string Code)[] Refusals =
    [
        ("a project with no name", new RenameProject(" "), "SGS0004"),
        ("a name of two lines", new RenameProject("a\nb"), "SGS0004"),
        ("a name of 121 letters", new RenameProject(new string('a', 121)), "SGS0004"),
        ("an endpoint that is there", new AddEndpoint(Second with { Id = Etcher }), "SGS0002"),
        ("an endpoint that nothing names", new AddEndpoint(Second with { Id = default }), "SGS0014"),
        ("an endpoint with no name", new AddEndpoint(Second with { Name = string.Empty }), "SGS0004"),
        ("no endpoint to copy", new CopyEndpoint(new("gone"), new("new"), "New", default), "SGS0003"),
        ("a copy with the name of another endpoint", new CopyEndpoint(Etcher, LotStart.Mes, "New", default), "SGS0002"),
        ("a copy of an endpoint that nothing names", new CopyEndpoint(Etcher, default, "New", default), "SGS0014"),
        ("a copy of an endpoint with no name", new CopyEndpoint(Etcher, new("new"), string.Empty, default), "SGS0004"),
        ("a change to no endpoint", new ChangeEndpoint(Second), "SGS0003"),
        ("a change that takes the name", new ChangeEndpoint(LotStart.Project.Endpoints[1] with { Name = string.Empty }), "SGS0004"),
        ("no endpoint to remove", new RemoveEndpoint(Second.Id), "SGS0003"),
        ("a link that is there", new AddLink(LotStart.Project.Links[0]), "SGS0002"),
        ("a link that nothing names", new AddLink(LotStart.Project.Links[0] with { Id = default }), "SGS0014"),
        ("a link to nobody", new AddLink(LinkTo(Second.Id)), "SGS0003"),
        ("a change to no link", new ChangeLink(LinkTo(Etcher)), "SGS0003"),
        ("a link changed to nobody", new ChangeLink(LinkTo(Second.Id) with { Id = Cable }), "SGS0003"),
        ("no link to remove", new RemoveLink(new("gone")), "SGS0003"),
        ("a scenario that is there", new AddScenario(LotStart.Scenario, "Again"), "SGS0002"),
        ("a scenario that nothing names", new AddScenario(default, "Again"), "SGS0014"),
        ("a scenario with no name", new AddScenario(new("new"), string.Empty), "SGS0004"),
        ("no scenario to copy", new CopyScenario(new("gone"), new("new"), "New"), "SGS0003"),
        ("a copy with the name of another scenario", new CopyScenario(LotStart.Scenario, LotStart.Scenario, "New"), "SGS0002"),
        ("a copy of a scenario that nothing names", new CopyScenario(LotStart.Scenario, default, "New"), "SGS0014"),
        ("a copy of a scenario with no name", new CopyScenario(LotStart.Scenario, new("new"), string.Empty), "SGS0004"),
        ("no scenario to rename", new RenameScenario(new("gone"), "Gone"), "SGS0003"),
        ("a scenario renamed to nothing", new RenameScenario(LotStart.Scenario, string.Empty), "SGS0004"),
        ("no scenario to remove", new RemoveScenario(new("gone")), "SGS0003"),
        ("a variable twice", new SetVariables(LotStart.Scenario, [new("a", 1), new("a", 2)]), "SGS0015"),
        ("a variable with no name", new SetVariables(LotStart.Scenario, [new(string.Empty, 1)]), "SGS0004"),
        ("a node in no scenario", new AddNode(new("gone"), Alone), "SGS0003"),
        ("a node that is there", new AddNode(LotStart.Scenario, Alone with { Id = new("send") }), "SGS0002"),
        ("a node that nothing names", new AddNode(LotStart.Scenario, Alone with { Id = default }), "SGS0014"),
        ("a node of no type", new AddNode(LotStart.Scenario, Alone with { Type = "flow.from-the-future" }), "SGS0010"),
        ("a node about nobody", new AddNode(LotStart.Scenario, Alone with { Endpoint = Second.Id }), "SGS0003"),
        ("a change to no node", new ChangeNode(LotStart.Scenario, Alone), "SGS0003"),
        ("a node that becomes another", new ChangeNode(LotStart.Scenario, Alone with { Id = new("send") }), "SGS0011"),
        ("a node changed to be about nobody", new ChangeNode(LotStart.Scenario, Step("etcher", "data.endpoint") with { Endpoint = Second.Id }), "SGS0003"),
        ("a move of no node", new MoveNodes(LotStart.Scenario, [new(new("send"), new(1, 1)), new(new("gone"), new(1, 1))]), "SGS0003"),
        ("no node to remove", new RemoveNodes(LotStart.Scenario, [new("send"), new("gone")]), "SGS0003"),
        ("an edge into a port that is taken", new Connect(LotStart.Scenario, Join("start.next", "late.in")), "SGS0006"),
        ("no edge to remove", new Disconnect(LotStart.Scenario, Join("start.next", "late.in")), "SGS0003"),
        ("a group that nothing names", new PutGroup(LotStart.Scenario, new() { Id = default, Title = "Group" }), "SGS0014"),
        ("a group with no title", new PutGroup(LotStart.Scenario, new() { Id = new("group"), Title = string.Empty }), "SGS0004"),
        ("a group with no node", new PutGroup(LotStart.Scenario, new() { Id = new("group"), Title = "Group", Nodes = [new("gone")] }), "SGS0003"),
        ("no group to remove", new RemoveGroup(LotStart.Scenario, new("gone")), "SGS0003"),
        ("a note in no scenario", new PutNote(new("gone"), new() { Id = new("note") }), "SGS0003"),
        ("a note that nothing names", new PutNote(LotStart.Scenario, new() { Id = default }), "SGS0014"),
        ("a note about no node", new PutNote(LotStart.Scenario, new() { Id = new("note"), Node = new("gone") }), "SGS0003"),
        ("no note to throw away", new RemoveNote(LotStart.Scenario, new("gone")), "SGS0003"),
        ("a message that nothing names", new PutMessage(new() { Id = default, Sml = "S1F1 W ." }), "SGS0014"),
        ("no message to rename", new RenameMessage(new("gone"), new("new")), "SGS0003"),
        ("no message to remove", new RemoveMessage(new("gone")), "SGS0003"),
        ("a product that nothing names", new PutProduct(Chip with { Id = default }), "SGS0014"),
        ("a product with no name", new PutProduct(Chip with { Name = string.Empty }), "SGS0004"),
        ("a product with a step without a name", new PutProduct(Chip with { Route = [new() { Name = " " }] }), "SGS0004"),
        ("a product with something in it without a name", new PutProduct(Chip with { Route = [new() { Name = "Bond", Materials = [new(string.Empty, "W{number}", 1)] }] }), "SGS0004"),
        ("a product for a machine that is gone", new PutProduct(Chip with { Route = [new() { Name = "Bond", Machines = [new("gone")] }] }), "SGS0003"),
        ("a product for a host", new PutProduct(Chip with { Route = [new() { Name = "Bond", Machines = [LotStart.Mes] }] }), "SGS0003"),
        ("a product with a scenario that is gone", new PutProduct(Chip with { Route = [new() { Name = "Bond", Preparation = new("gone") }] }), "SGS0003"),
        ("no product to remove", new RemoveProduct(new("gone")), "SGS0003"),
        ("a customer that is there", new AddCustomer(Acme with { Name = "Again" }), "SGS0002"),
        ("a customer that nothing names", new AddCustomer(Acme with { Id = default }), "SGS0014"),
        ("a customer with no name", new AddCustomer(Acme with { Id = new("new"), Name = string.Empty }), "SGS0004"),
        ("no customer to rename", new RenameCustomer(new("gone"), "Gone"), "SGS0003"),
        ("a customer renamed to nothing", new RenameCustomer(Acme.Id, string.Empty), "SGS0004"),
        ("a change to no customer", new ChangeCustomer(Acme with { Id = new("gone") }), "SGS0003"),
        ("a change that takes the name of a customer", new ChangeCustomer(Acme with { Name = string.Empty }), "SGS0004"),
        ("no customer to remove", new RemoveCustomer(new("gone")), "SGS0003"),
    ];

    public static TheoryData<string> Names => [.. Refusals.Select(refusal => refusal.Name)];

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(Names))]
    public async Task ARefusedChangeSaysWhyAndLeavesEverything(string name)
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken, ForTwo);
        var before = studio.State;
        var (_, edit, code) = Refusals.Single(refusal => refusal.Name == name);

        var result = studio.Apply(new RenameProject("Another"), edit);

        Assert.Equal(EditOutcome.Refused, result.Outcome);
        Assert.Equal(code, result.Refusal!.Code);
        Assert.Equal(1, result.RefusedEdit);
        Assert.Equal(IssueSeverity.Error, result.Refusal.Severity);
        Assert.DoesNotContain("{", result.Refusal.Message, StringComparison.Ordinal);
        Assert.Same(before, studio.State);
        Assert.Same(before.Project, result.Project);
        Assert.Empty(studio.Told);
    }

    [Fact]
    public void EachKindOfChangeIsRefusedInOneOfTheseCases()
    {
        // All but the plan: there is one in every project, and what is wrong with its numbers is an issue.
        var kinds = typeof(ProjectEdit).Assembly.GetTypes().Where(type => type.IsSubclassOf(typeof(ProjectEdit)) && type != typeof(SetPlan));
        Assert.Equal(kinds.Select(type => type.Name).Order(), Refusals.Select(refusal => refusal.Edit.GetType().Name).Distinct().Order());
    }

    [Fact(Timeout = 15_000)]
    public async Task EndpointsAndLinks()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken);
        var link = LinkTo(Second.Id);

        Applied(studio.Apply(new AddEndpoint(Second), new AddLink(link)));
        Assert.Equal(Second, studio.State.Project.FindEndpoint(Second.Id));
        Assert.Equal(link, studio.State.Project.FindLink(link.Id));

        Applied(studio.Apply(new ChangeEndpoint(Second with { Placement = new(1, 2) }), new ChangeLink(link with { Delay = TimeSpan.FromSeconds(1) })));
        Assert.Equal(new Placement(1, 2), studio.State.Project.FindEndpoint(Second.Id)!.Placement);
        Assert.Equal(TimeSpan.FromSeconds(1), studio.State.Project.FindLink(link.Id)!.Delay);

        Applied(studio.Apply(new RemoveLink(link.Id)));
        Assert.Null(studio.State.Project.FindLink(link.Id));

        Applied(studio.Apply(new RemoveEndpoint(Etcher)));
        Assert.Empty(studio.State.Project.Links);
        Assert.Null(studio.Scenario.FindNode(new("etcher"))!.Endpoint);
    }

    [Fact(Timeout = 15_000)]
    public async Task AMachineThatBecomesAHostHasNothingOfAMachine()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken);

        Applied(studio.Apply(new ChangeEndpoint(studio.State.Project.FindEndpoint(Etcher)! with { Role = EndpointRole.Host })));

        Assert.Equal(EquipmentDefinition.Empty, studio.State.Project.FindEndpoint(Etcher)!.Definition);
    }

    [Fact(Timeout = 15_000)]
    public async Task ScenariosAndMessages()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken);
        Id<Scenario> id = new("alarm");

        Applied(studio.Apply(new AddScenario(id, "Alarm"), new RenameScenario(id, "An alarm"), new SetVariables(id, [new("count", 1)])));
        Assert.Equal(new Scenario { Id = id, Name = "An alarm", Variables = [new("count", 1)] }, studio.State.Project.FindScenario(id));
        Applied(studio.Apply(new RemoveScenario(id)));
        Assert.Equal(LotStart.Project, studio.State.Project);

        Applied(studio.Apply(new PutMessage(new() { Id = new("s1f3"), Sml = "S1F3 W <L>." })));
        Applied(studio.Apply(new PutMessage(new() { Id = new("s1f3"), Sml = "S1F3 W ." })));
        Assert.Equal("S1F3 W .", studio.State.Project.FindMessage(new("s1f3"))!.Sml);

        // A name that is taken stays whose it is, and none is no name.
        Assert.Equal("SGS0002", studio.Apply(new RenameMessage(new("s1f3"), new("s1f1"))).Refusal?.Code);
        Assert.Equal("SGS0014", studio.Apply(new RenameMessage(new("s1f3"), default)).Refusal?.Code);
        Applied(studio.Apply(new RemoveMessage(new("s1f3"))));
        Assert.Equal(LotStart.Project, studio.State.Project);
    }

    [Fact(Timeout = 15_000)]
    public async Task ProductsAndThePlan()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken);
        var route = Chip with { Route = [new() { Name = "Etch", Machines = [Etcher, Etcher], Scenario = LotStart.Scenario }, new() { Name = "Rest" }] };

        // A machine is there once, however often somebody writes it.
        Applied(studio.Apply(new PutProduct(Chip), new PutProduct(route), new SetPlan(new() { Lots = 5, Seed = 3 })));
        var product = Assert.Single(studio.State.Project.Products);
        Assert.Equal(route with { Route = [route.Route[0] with { Machines = [Etcher] }, route.Route[1]] }, product);
        Assert.Equal(new ProductionPlan { Lots = 5, Seed = 3 }, studio.State.Project.Plan);

        // Lots go to the copy of a machine as well, and not any more to one that is gone.
        Applied(studio.Apply(new CopyEndpoint(Etcher, new("etch-02"), "Etcher 02", default)));
        Assert.Equal([Etcher, new("etch-02")], studio.State.Project.Products[0].Route[0].Machines);
        Applied(studio.Apply(new RemoveEndpoint(Etcher)));
        Assert.Equal([new("etch-02")], studio.State.Project.Products[0].Route[0].Machines);

        // For a customer they are what they are for everybody.
        Applied(studio.Apply(new AddCustomer(Acme)));
        var result = studio.Bus.Apply(new EditRequest([new PutProduct(product with { Name = "Theirs", Route = [] }), new SetPlan(new())]) { Customer = Acme.Id });
        Assert.Equal(EditOutcome.Applied, result.Outcome);
        Assert.Equal("Theirs", studio.State.Project.Products[0].Name);
        Assert.Equal(Acme, studio.State.Project.FindCustomer(Acme.Id));

        Applied(studio.Apply(new RemoveProduct(Chip.Id)));
        Assert.Empty(studio.State.Project.Products);
    }

    [Fact(Timeout = 15_000)]
    public async Task NodesAndEdges()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken);
        var edge = Join("send.refused", "alone.in");

        Applied(studio.Apply(new AddNode(LotStart.Scenario, Alone), new Connect(LotStart.Scenario, edge)));
        Assert.Contains(edge, studio.Scenario.Edges);

        Applied(studio.Apply(new ChangeNode(LotStart.Scenario, Alone with { Comment = "Here" }), new MoveNodes(LotStart.Scenario, [new(Alone.Id, new(1, 1)), new(Alone.Id, new(5, 6))])));
        Assert.Equal(Alone with { Comment = "Here", Position = new(5, 6) }, studio.Scenario.FindNode(Alone.Id));

        Applied(studio.Apply(new Disconnect(LotStart.Scenario, edge)));
        Assert.DoesNotContain(edge, studio.Scenario.Edges);

        Applied(studio.Apply(new RemoveNodes(LotStart.Scenario, [Alone.Id])));
        Assert.Equal(LotStart.Project, studio.State.Project);
    }

    [Fact(Timeout = 15_000)]
    public async Task ANodeIsInOneGroup()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken);
        Id<NodeGroup> id = new("second");

        Applied(studio.Apply(new PutGroup(LotStart.Scenario, new() { Id = id, Title = "Second", Nodes = [new("enable"), new("send"), new("send")] })));

        Assert.Equal([new("reports"), new("events")], studio.Scenario.Groups[0].Nodes);
        Assert.Equal([new("enable"), new("send")], studio.Scenario.Groups[1].Nodes);

        Applied(studio.Apply(new PutGroup(LotStart.Scenario, new() { Id = id, Title = "Two", Nodes = [new("send")] })));
        Assert.Equal(["Chuẩn bị", "Two"], studio.Scenario.Groups.Select(group => group.Title));

        // The first one has nothing left to be around.
        Applied(studio.Apply(new PutGroup(LotStart.Scenario, new() { Id = id, Title = "Two", Nodes = [new("events"), new("send"), new("reports")] })));
        Assert.Equal(["Two"], studio.Scenario.Groups.Select(group => group.Title));

        Applied(studio.Apply(new RemoveGroup(LotStart.Scenario, id)));
        Assert.Empty(studio.Scenario.Groups);
        Assert.NotNull(studio.Scenario.FindNode(new("send")));
    }

    [Fact(Timeout = 15_000)]
    public async Task ANoteGoesWithItsNode()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken);
        var send = studio.Scenario.FindNode(new("send"))!;
        var about = new Note { Id = new("about"), Text = "START", Node = send.Id, Position = new(send.Position.X + 10, send.Position.Y - 140) };
        var alone = new Note { Id = new("alone"), Position = new(1, 2) };

        Applied(studio.Apply(new PutNote(LotStart.Scenario, about), new PutNote(LotStart.Scenario, alone)));
        Applied(studio.Apply(new MoveNodes(LotStart.Scenario, [new(send.Id, new(0, 0)), new(send.Id, new(500, 600)), new(new("start"), new(9, 9))])));
        Assert.Equal([about with { Position = new(510, 460) }, alone], studio.Scenario.Notes);

        // In its own place it is another one, and where it was among the others it stays.
        Applied(studio.Apply(new PutNote(LotStart.Scenario, about with { Colour = CanvasColour.Green, Node = null, Width = 300 })));
        Applied(studio.Apply(new MoveNodes(LotStart.Scenario, [new(send.Id, send.Position), new(new("start"), new(0, 0))])));
        Assert.Equal([about with { Colour = CanvasColour.Green, Node = null, Width = 300 }, alone], studio.Scenario.Notes);

        Applied(studio.Apply(new RemoveNote(LotStart.Scenario, about.Id), new RemoveNote(LotStart.Scenario, alone.Id)));
        Assert.Equal(LotStart.Project, studio.State.Project);
    }

    private static Link LinkTo(Id<Endpoint> machine) => new()
    {
        Id = new("second"),
        Host = new() { Endpoint = Mes, Mode = ConnectionMode.Active },
        Equipment = new() { Endpoint = machine, Mode = ConnectionMode.Passive },
    };

    private static void Applied(EditResult result) => Assert.True(result.Outcome == EditOutcome.Applied, result.Refusal?.ToString());
}
