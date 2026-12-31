// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Customers;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.Tests;
using static Barbatos.SecsGemStudio.Tests.LotStart;

namespace Barbatos.SecsGemStudio.Editing.UnitTests;

/// <summary>What becomes the customer's own, and what everybody gets.</summary>
public sealed class CustomerEditTests
{
    private static readonly Id<Node> Started = new("started");

    [Fact(Timeout = 15_000)]
    public async Task AFieldIsTheirOwnUntilItIsAsForAllAgain()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken, ForTwo);
        var node = Seen(studio, Started);
        Assert.Equal(30021, node["event"]);

        // Another time and another place: the time is theirs, and the place is where everybody sees it.
        Applied(Apply(studio, new ChangeNode(LotStart.Scenario, Set(node, "seconds", 60) with { Position = new(1, 2), Comment = "Chậm" })));

        Assert.Equal(new NodeOverride { Scenario = LotStart.Scenario, Node = Started, Fields = [new("seconds", 60)] }, Own(studio).For(LotStart.Scenario, Started));
        Assert.Equal(LotStart.Project.Scenarios[0].FindNode(Started)! with { Position = new(1, 2), Comment = "Chậm" }, studio.Scenario.FindNode(Started));
        Assert.Equal((60, 30021), (Seen(studio, Started)["seconds"], Seen(studio, Started)["event"]));
        Assert.Equal(30, studio.State.For(Acme.Id)!.Project.Scenarios[0].FindNode(Started)!["seconds"]);

        // Empty is something of their own too.
        Applied(Apply(studio, new ChangeNode(LotStart.Scenario, Seen(studio, Started) with { Parameters = [new("event", 30021)] })));
        Assert.Equal([new("seconds", null)], Own(studio).For(LotStart.Scenario, Started).Fields);
        Assert.Null(Seen(studio, Started)["seconds"]);

        Applied(Apply(studio, new ChangeNode(LotStart.Scenario, Set(Seen(studio, Started), "seconds", 30))));
        Assert.True(Own(studio).For(LotStart.Scenario, Started).IsEmpty);
        Assert.Equal(Borealis, Own(studio));
    }

    [Fact(Timeout = 15_000)]
    public async Task AStepIsPassedOverForThemAlone()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken, ForTwo);
        var warmUp = Seen(studio, new("warm-up"));
        Assert.True(warmUp.IsDisabled);

        Applied(Apply(studio, new ChangeNode(LotStart.Scenario, warmUp with { IsDisabled = false })));
        Assert.Empty(Own(studio).Nodes);

        Applied(Apply(studio, new ChangeNode(LotStart.Scenario, Seen(studio, Started) with { IsDisabled = true })));
        Assert.False(studio.Scenario.FindNode(Started)!.IsDisabled);
        Assert.True(Own(studio).For(LotStart.Scenario, Started).IsDisabled);

        // For all as well, and then it is no difference to put it back for all and leave it for them.
        Applied(studio.Apply(new ChangeNode(LotStart.Scenario, studio.Scenario.FindNode(Started)! with { IsDisabled = true })));
        Applied(studio.Apply(new ChangeNode(LotStart.Scenario, studio.Scenario.FindNode(Started)! with { IsDisabled = false })));
        Assert.True(Seen(studio, Started).IsDisabled);
    }

    [Fact(Timeout = 15_000)]
    public async Task OfALinkEverythingButItsEndsIsTheirs()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken, ForTwo);
        var link = studio.State.For(Borealis.Id)!.Project.Links[0];

        Applied(Apply(studio, new ChangeLink(link with
        {
            Timers = link.Timers with { T3 = LotStart.Project.Links[0].Timers.T3, T6 = TimeSpan.FromSeconds(6) },
            Host = link.Host with { DeviceId = 7, Mode = ConnectionMode.Passive },
            Equipment = link.Equipment with { DeviceId = 7, Mode = ConnectionMode.Active },
            Transport = new TcpTransport { Address = "10.0.0.7", Port = 5000 },
            Delay = TimeSpan.Zero,
        })));

        Assert.Equal(LotStart.Project.Links, studio.State.Project.Links);
        Assert.Equal(
            new LinkOverride
            {
                Link = Cable,
                T6 = TimeSpan.FromSeconds(6),
                HostDeviceId = 7,
                HostMode = ConnectionMode.Passive,
                EquipmentDeviceId = 7,
                EquipmentMode = ConnectionMode.Active,
                Transport = new TcpTransport { Address = "10.0.0.7", Port = 5000 },
                Delay = TimeSpan.Zero,
            },
            Own(studio).For(Cable));
    }

    [Fact(Timeout = 15_000)]
    public async Task ANumberIsTheirsAndANameIsForAll()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken, ForTwo);
        var machine = SeenMachine(studio);
        var events = machine.Definition.Events.Map(@event => @event.Id == 102 ? @event with { Id = 30022, Name = "LotEnded", Variables = [7001] } : @event);

        Applied(Apply(studio, new ChangeEndpoint(machine with { Name = "Máy khắc", Drive = EndpointDrive.External, Definition = machine.Definition with { Events = events, Revision = "2" } })));

        var forAll = studio.State.Project.FindEndpoint(Etcher)!;
        Assert.Equal(("Máy khắc", EndpointDrive.Simulated, "1.4.2", "ETCH-3000"), (forAll.Name, forAll.Drive, forAll.Definition.Revision, forAll.Definition.Model));
        Assert.Equal([(101, "LotStarted"), (102, "LotEnded")], forAll.Definition.Events.Select(@event => (@event.Id, @event.Name)));
        Assert.Equal([2001], forAll.Definition.Events[1].Variables);

        var own = Own(studio).For(Etcher);
        Assert.Equal((EndpointDrive.External, "ETCH-3000B", "2"), (own.Drive, own.Model, own.Revision));
        Assert.Equal([new(101, 30021), new(102, 30022)], own.Numbers.Events);

        // Back to what all have, and nothing is left of it.
        machine = SeenMachine(studio);
        Applied(Apply(studio, new ChangeEndpoint(machine with
        {
            Drive = EndpointDrive.Simulated,
            Definition = machine.Definition with
            {
                Model = "ETCH-3000",
                Revision = "1.4.2",
                Events = machine.Definition.Events.Map(@event => @event with { Id = @event.Id - 29920 }),
                Variables = machine.Definition.Variables.Map(variable => variable.Id == 7001 ? variable with { Id = 2001 } : variable),
                Commands = machine.Definition.Commands.Map(command => command with { Name = "START" }),
            },
        })));
        Assert.Empty(Own(studio).Endpoints);
    }

    [Fact(Timeout = 15_000)]
    public async Task WhatIsAddedAndTakenAwayIsForAll()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken, ForTwo);

        // 101 is free for them, because their first event has another number. For all it is not.
        Applied(Apply(studio, Events(studio, events => events.Add(new() { Id = 101, Name = "DoorOpened" }))));
        Assert.Equal([(30021, "LotStarted"), (102, "LotCompleted"), (101, "DoorOpened")], NamesOf(SeenMachine(studio)));
        Assert.Equal([(101, "LotStarted"), (102, "LotCompleted"), (30021, "DoorOpened")], NamesOf(studio.State.Project.FindEndpoint(Etcher)!));

        Applied(Apply(studio, Events(studio, events => events.RemoveAll(@event => @event.Id == 30021))));
        Assert.Equal([(102, "LotCompleted"), (101, "DoorOpened")], NamesOf(SeenMachine(studio)));
        Assert.Equal([(102, "LotCompleted"), (30021, "DoorOpened")], NamesOf(studio.State.Project.FindEndpoint(Etcher)!));

        // What still names the one that is gone names no other one now.
        Assert.Equal(30021, Seen(studio, Started)["event"]);
        Assert.Equal(30021u, SeenMachine(studio).Definition.Alarms[0].SetEvent);

        // Another order is no other number.
        Applied(Apply(studio, Events(studio, events => events.Reverse().ToValueList())));
        Assert.Equal([(101, "DoorOpened"), (102, "LotCompleted")], NamesOf(SeenMachine(studio)));
        Assert.Equal([(30021, "DoorOpened"), (102, "LotCompleted")], NamesOf(studio.State.Project.FindEndpoint(Etcher)!));

        static IEnumerable<(int, string)> NamesOf(Endpoint machine) => machine.Definition.Events.Select(@event => ((int)@event.Id, @event.Name));
    }

    [Fact(Timeout = 15_000)]
    public async Task AMachineThatBecomesAHostTeachesNoNumbers()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken, ForTwo);
        var machine = SeenMachine(studio);

        Applied(Apply(studio, new ChangeEndpoint(machine with
        {
            Role = EndpointRole.Host,
            Definition = machine.Definition with { Model = "MES", Events = machine.Definition.Events.Map(@event => @event with { Id = @event.Id + 1 }) },
        })));

        Assert.Equal(EquipmentDefinition.Empty, SeenMachine(studio).Definition);
        Assert.Equal(EquipmentDefinition.Empty, studio.State.Project.FindEndpoint(Etcher)!.Definition);
        Assert.Equal(30021, Seen(studio, Started)["event"]);
        Assert.Null(Own(studio).For(Etcher).Model);
    }

    [Fact(Timeout = 15_000)]
    public async Task TwoThingsDoNotGetOneNumber()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken, ForTwo);
        var before = studio.State;

        var result = Apply(studio, Events(studio, events => events.Map(@event => @event with { Id = 30021 })));

        Assert.Equal((EditOutcome.Refused, IssueKinds.NumberTaken), (result.Outcome, result.Refusal!.Kind));
        Assert.Equal("Borealis would have one number or name for two things of Máy khắc 01.", result.Refusal.Message);
        Assert.Same(before, studio.State);

        // For all it is an error that is shown, and one that the customer can put right for themselves.
        Applied(studio.Apply(new ChangeEndpoint(before.Project.FindEndpoint(Etcher)! with
        {
            Definition = before.Project.FindEndpoint(Etcher)!.Definition with { Events = before.Project.FindEndpoint(Etcher)!.Definition.Events.Map(@event => @event.Id == 102 ? @event with { Id = 30021 } : @event) },
        })));
        Assert.Contains(studio.State.For(Borealis.Id)!.Issues, issue => issue.Kind == IssueKinds.DefinedTwice);
        Assert.DoesNotContain(studio.State.Issues, issue => issue.Kind == IssueKinds.DefinedTwice);

        Applied(Apply(studio, Events(studio, events => [events[0], events[1] with { Id = 30022 }])));
        Assert.DoesNotContain(studio.State.For(Borealis.Id)!.Issues, issue => issue.Kind == IssueKinds.DefinedTwice);
        Assert.Equal([new(101, 30021), new(30021, 30022)], Own(studio).For(Etcher).Numbers.Events);
    }

    [Fact(Timeout = 15_000)]
    public async Task ANewStepIsWrittenWithTheNumbersThatTheySee()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken, ForTwo);
        var there = Step("there", "host.wait-for-event", new Field("event", 30021)) with { Endpoint = Etcher };
        var joined = Step("joined", "host.wait-for-event", new Field("event", 30021));

        Applied(Apply(studio, new AddNode(LotStart.Scenario, there), new AddNode(LotStart.Scenario, joined), new Connect(LotStart.Scenario, Join("etcher.machine", "joined.machine"))));

        Assert.Equal([101, 101], new[] { "there", "joined" }.Select(id => studio.Scenario.FindNode(new(id))!["event"]));
        Assert.Equal([30021, 30021], new[] { "there", "joined" }.Select(id => Seen(studio, new(id))["event"]));
        Assert.Equal(Borealis, Own(studio));

        // A number that is nothing to them is what they wrote all the same.
        Applied(Apply(studio, new AddNode(LotStart.Scenario, there with { Id = new("odd"), Parameters = [new("event", 101)] })));
        Assert.Equal(101, Seen(studio, new("odd"))["event"]);
    }

    [Fact(Timeout = 15_000)]
    public async Task TheWaysOfAStepAreForAll()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken, ForTwo);
        Applied(studio.Apply(new AddNode(LotStart.Scenario, Step("fork", "flow.fork", new Field("branches", 2)))));

        // An edge at the third is for all, so the third is.
        Applied(Apply(
            studio,
            new ChangeNode(LotStart.Scenario, Step("fork", "flow.fork", new Field("branches", 3))),
            new AddNode(LotStart.Scenario, Step("end", "check.pass")),
            new Connect(LotStart.Scenario, Join("fork.branch-3", "end.in"))));

        Assert.Equal(3, studio.Scenario.FindNode(new("fork"))!["branches"]);
        Assert.Equal(Borealis, Own(studio));
    }

    [Fact(Timeout = 15_000)]
    public async Task WhoeverPutsBackWhatTheySeeChangesNothing()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken, ForTwo);
        var before = studio.State;
        var seen = before.For(Borealis.Id)!.Project;

        var result = Apply(
            studio,
            [
                .. seen.Endpoints.Select(endpoint => new ChangeEndpoint(endpoint)),
                .. seen.Links.Select(link => new ChangeLink(link)),
                .. seen.Scenarios[0].Nodes.Select(node => new ChangeNode(LotStart.Scenario, node)),
            ]);

        Assert.Equal(EditOutcome.Unchanged, result.Outcome);
        Assert.Same(before, studio.State);
        Assert.Equal(seen, result.Project);
    }

    [Fact(Timeout = 15_000)]
    public async Task ATrialSaysWhatTheCustomerWouldHave()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken, ForTwo);
        var before = studio.State;
        var change = new ChangeNode(LotStart.Scenario, Set(Seen(studio, Started), "seconds", 60));

        var result = studio.Bus.Apply(new EditRequest([change]) { Customer = Borealis.Id, IsDryRun = true });

        Assert.Equal(EditOutcome.WouldApply, result.Outcome);
        Assert.Equal((60, 30021), (result.Project!.Scenarios[0].FindNode(Started)!["seconds"], result.Project.Scenarios[0].FindNode(Started)!["event"]));
        Assert.Same(before, studio.State);
    }

    [Fact(Timeout = 15_000)]
    public async Task WhoIsNotThereCannotHaveAnything()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken, ForTwo);

        var result = studio.Bus.Apply(new EditRequest([new RenameProject("Another")]) { Customer = new("gone") });

        Assert.Equal((EditOutcome.Refused, IssueKinds.NotFound), (result.Outcome, result.Refusal!.Kind));
        Assert.Null(studio.State.For(new("gone")));
        Assert.Same(studio.State.Project, result.Project);
    }

    [Fact(Timeout = 15_000)]
    public async Task WhatIsGoneIsGoneForEachOfThem()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken, ForTwo);

        Applied(studio.Apply(new RemoveNodes(LotStart.Scenario, [new("send"), new("warm-up")]), new RemoveLink(Cable)));
        Assert.Equal([Acme with { Nodes = [] }, Borealis with { Nodes = [], Links = [] }], studio.State.Project.Customers);
        Applied(studio.Bus.Undo());
        Assert.Equal(ForTwo.Customers, studio.State.Project.Customers);

        Applied(studio.Apply(new RemoveScenario(LotStart.Scenario)));
        Assert.Equal([Acme with { Nodes = [] }, Borealis with { Nodes = [] }], studio.State.Project.Customers);
    }

    [Fact(Timeout = 15_000)]
    public async Task CustomersComeAndGo()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken, ForTwo);
        var created = new CustomerProfile { Id = new("cygnus"), Name = "Cygnus" };

        Applied(studio.Apply(new AddCustomer(created), new RenameCustomer(Acme.Id, "Acme Fab 4"), new RemoveCustomer(Borealis.Id)));
        Assert.Equal([Acme with { Name = "Acme Fab 4" }, created], studio.State.Project.Customers);

        Applied(studio.Apply(new ChangeCustomer(created with { Links = [new() { Link = Cable, T5 = TimeSpan.FromSeconds(1) }] })));
        Assert.Equal(TimeSpan.FromSeconds(1), studio.State.For(created.Id)!.Project.Links[0].Timers.T5);
    }

    [Fact(Timeout = 15_000)]
    public async Task TheStateOfACustomerIsThatMoment()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken, ForTwo);
        Applied(studio.Apply(new ChangeCustomer(Acme with { Links = [new() { Link = new("gone"), T5 = TimeSpan.FromSeconds(1) }] })));
        var all = studio.State;
        var theirs = all.For(Acme.Id)!;

        Assert.Same(theirs, all.For(Acme.Id));
        Assert.Same(all, theirs.OfAll);
        Assert.Same(all.For(Borealis.Id), theirs.For(Borealis.Id));
        Assert.Equal((all.Revision, all.Location, all.IsDirty, all.Undo), (theirs.Revision, theirs.Location, theirs.IsDirty, theirs.Undo));
        Assert.Equal((null, Acme.Id), (all.Customer, theirs.Customer!.Id));

        // What is said about the differences of one is no business of another.
        Assert.Equal([IssueKinds.LostOverride], theirs.Issues.Select(issue => issue.Kind));
        Assert.Empty(all.For(Borealis.Id)!.Issues);
        Assert.Equal([IssueKinds.LostOverride], all.Issues.Select(issue => issue.Kind));
    }

    private static EditResult Apply(Studio studio, params ValueList<ProjectEdit> edits) => studio.Bus.Apply(new EditRequest(edits) { Customer = Borealis.Id });

    private static CustomerProfile Own(Studio studio) => studio.State.Project.FindCustomer(Borealis.Id)!;

    private static Node Seen(Studio studio, Id<Node> node) => studio.State.For(Borealis.Id)!.Project.Scenarios[0].FindNode(node)!;

    private static Endpoint SeenMachine(Studio studio) => studio.State.For(Borealis.Id)!.Project.FindEndpoint(Etcher)!;

    private static ChangeEndpoint Events(Studio studio, Func<ValueList<EventDefinition>, ValueList<EventDefinition>> change)
        => new(SeenMachine(studio) with { Definition = SeenMachine(studio).Definition with { Events = change(SeenMachine(studio).Definition.Events) } });

    private static Node Set(Node node, string field, ParameterValue value)
        => node with { Parameters = node.Parameters.RemoveAll(other => other.Name == field).Add(new(field, value)) };

    private static void Applied(EditResult result) => Assert.True(result.Outcome == EditOutcome.Applied, result.Refusal?.Message ?? result.Outcome.ToString());
}
