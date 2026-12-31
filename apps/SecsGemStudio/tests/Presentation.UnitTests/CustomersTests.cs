// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Specialized;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Customers;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Inspector;
using Barbatos.SecsGemStudio.Presentation.Machines;
using Barbatos.SecsGemStudio.Presentation.Running;
using Barbatos.SecsGemStudio.Tests;

namespace Barbatos.SecsGemStudio.Presentation.UnitTests;

/// <summary>One project for several customers: as whom it is shown, what is changed for whom, and what is given away.</summary>
public sealed class CustomersTests
{
    private const string A = "customer-a";
    private const string B = "customer-b";

    [Fact(Timeout = 15_000)]
    public Task AllOfTheWindowShowsWhatTheCustomerHas() => Desk.SampleAsync(desk =>
    {
        Assert.Equal(["For all customers", "Customer A", "Customer B"], desk.Customers.Choices.Select(choice => choice.Name));
        Assert.Equal((true, false, ""), (desk.Customers.HasCustomers, desk.Customers.IsForOne, desk.Customers.Banner));
        desk.Selection.Select(new SelectedLink(new("mes-etch-01")));

        Show(desk, B);
        Assert.Contains("Customer B", desk.Customers.Banner, StringComparison.Ordinal);
        Assert.Equal(["30021", "102"], Events(desk));
        Assert.Equal("120", Assert.IsType<LinkPage>(desk.Inspector.Page).Timers[0].Text);
        Assert.Contains(desk.Node("send").Details, detail => detail.Value == "PP-START");
        Assert.Equal(["warm-up"], desk.Graph.Nodes.Where(node => node.IsTheirs).Select(node => node.Id.Value));
        Assert.True(desk.Node("warm-up").IsDisabled);

        desk.Customers.Shown = desk.Customers.Choices[0];
        Assert.Equal(["101", "102"], Events(desk));
        Assert.Equal("45", Assert.IsType<LinkPage>(desk.Inspector.Page).Timers[0].Text);
        Assert.DoesNotContain(desk.Graph.Nodes, node => node.IsTheirs || node.IsDisabled);
    });

    [Fact(Timeout = 15_000)]
    public Task AValueIsChangedForOneAndAStepForAll() => Desk.SampleAsync(desk =>
    {
        Show(desk, A);
        var field = Etching();
        Assert.Equal((false, false), (field.IsTheirs, desk.Inspector.HasTheirs));

        field.Text = "5";
        Assert.Equal((true, true, "Different for Customer A: 1"), (field.IsTheirs, desk.Inspector.HasTheirs, desk.Inspector.Theirs));
        Assert.True(desk.Node("etch").IsTheirs);
        Assert.Equal((3, 5, 3), (Seconds(null), Seconds(A), Seconds(B)));

        var row = desk.Customers.Differences.Single(row => row.Target == new SelectedNodes(desk.Scenario.Id, [new("etch")]));
        Assert.Equal(("Lot Start › Delay", "Seconds", "3 s", "5 s"), (row.Where, row.What, row.Ours, row.Theirs));

        // Of a step with several fields only the one that is another has the mark.
        desk.Selection.Select(new SelectedNodes(desk.Scenario.Id, [new("send")]));
        var fields = Assert.IsType<NodePage>(desk.Inspector.Page).Parameters;
        Assert.True(fields.Count > 1);
        Assert.Equal(["parameters"], fields.Where(parameter => parameter.IsTheirs).Select(parameter => parameter.Definition.Name));

        // A step that is there for one customer only would be another scenario.
        var steps = desk.Scenario.Nodes.Count;
        desk.Graph.Add(desk.Type("check.log"), new(0, 2000));
        Assert.All((string?[])[null, A, B], customer => Assert.Equal(steps + 1, Project(desk, customer).Scenarios[0].Nodes.Count));

        field = Etching();
        desk.Inspector.AsAllCommand.Execute(null);
        Assert.Equal(("3", false, false), (field.Text, field.IsTheirs, desk.Inspector.HasTheirs));
        Assert.Equal("Undo: as all have it", desk.Shell.UndoText);
        Assert.Equal((3, 3, 3), (Seconds(null), Seconds(A), Seconds(B)));

        desk.Shell.UndoCommand.Execute(null);
        Assert.Equal(("5", true), (field.Text, field.IsTheirs));

        TextParameterViewModel Etching()
        {
            desk.Selection.Select(new SelectedNodes(desk.Scenario.Id, [new("etch")]));
            return Assert.IsType<TextParameterViewModel>(Assert.IsType<NodePage>(desk.Inspector.Page).Parameters.Single(parameter => parameter.Definition.Name == "seconds"));
        }

        int Seconds(string? customer) => (int)((NumberValue)Project(desk, customer).Scenarios[0].FindNode(new("etch"))!["seconds"]!).Number;
    });

    [Fact(Timeout = 15_000)]
    public Task ACustomerComesIsRenamedAndGoes() => Desk.SampleAsync(desk =>
    {
        desk.Customers.AddCommand.Execute(null);
        Assert.Equal(("Customer 3", true, true), (desk.Customers.Name, desk.Customers.IsForOne, desk.Customers.IsSame));
        Assert.Equal("Customer 3", desk.Customers.Shown?.Name);

        desk.Customers.Name = "  Fab in the north ";
        Assert.Equal("Fab in the north", desk.Customers.Shown?.Name);
        Assert.Equal("Fab in the north", desk.Customers.Name);

        // Without a name nobody finds them again.
        desk.Customers.Name = " ";
        Assert.Equal("Fab in the north", desk.Customers.Name);
        Assert.NotNull(desk.Notice.Text);

        desk.Customers.RemoveCommand.Execute(null);
        Assert.Equal((false, "For all customers"), (desk.Customers.IsForOne, desk.Customers.Shown?.Name));
        Assert.Equal(3, desk.Customers.Choices.Count);
        Assert.False(desk.Customers.RemoveCommand.CanExecute(null));
    });

    /// <summary>Somebody who believes that they change it for one customer must not change it for all.</summary>
    [Fact(Timeout = 15_000)]
    public Task WhoIsShownIsForgottenOnlyWithTheProject() => Desk.SampleAsync(desk =>
    {
        desk.Customers.AddCommand.Execute(null);
        desk.Shell.UndoCommand.Execute(null);
        Assert.False(desk.Customers.IsForOne);

        // A list that is filled again tells of nobody, because whoever was chosen is not in it for a moment.
        Show(desk, B);
        desk.Customers.Choices.CollectionChanged += (_, change) =>
        {
            if (change.Action == NotifyCollectionChangedAction.Reset)
            {
                desk.Customers.Shown = null;
            }
        };
        desk.Texts.Culture = new("vi-VN");
        desk.Graph.Add(desk.Type("check.log"), new(0, 2000));
        desk.Shell.UndoCommand.Execute(null);
        Assert.Equal("Customer B", desk.Project.Customer?.Name);

        // The next project has a customer with the same id.
        desk.Session.New(desk.Project.State!.OfAll.Project with { Id = Guid.NewGuid() });
        Assert.Null(desk.Project.Customer);
        Assert.False(desk.Customers.IsForOne);
    });

    [Theory(Timeout = 30_000)]
    [InlineData(A, "OP-7", "'START'")]
    [InlineData(B, "'PP-START'", "LOT-001")]
    public Task TheSampleRunsForEachCustomer(string customer, params string[] said) => Desk.SampleAsync(async desk =>
    {
        Show(desk, customer);
        Assert.Empty(desk.Project.State!.Issues);
        desk.Run.StartCommand.Execute(null);
        Assert.True(desk.Run.IsRunning, desk.Notice.Text);
        await desk.FinishAsync();
        Assert.True(desk.Run.HasPassed, string.Join('\n', desk.Trace.Rows.Select(row => $"{row.Time} {row.From} {row.Name} {row.Text}")));

        desk.Trace.Selected = desk.Trace.Rows.Single(row => row.Name == "S2F41");
        Assert.All(said, words => Assert.Contains(words, desk.Trace.Detail, StringComparison.Ordinal));
    });

    [Fact(Timeout = 15_000)]
    public Task ADifferenceLeadsToWhereItIs() => Desk.SampleAsync(desk =>
    {
        Show(desk, B);
        Assert.Equal(
            [
                ("ETCH-01", "Model (MDLN)", "ETCH-3000", "ETCH-3000B"), ("ETCH-01", "VID · LotId", "2001", "7001"), ("ETCH-01", "CEID · ProcessStart", "101", "30021"),
                ("ETCH-01", "Command", "START", "PP-START"), ("MES – ETCH-01", "T3", "45 s", "120 s"), ("Lot Start › Delay", "Pass this step over", "no", "yes"),
            ],
            desk.Customers.Differences.Select(row => (row.Where, row.What, row.Ours, row.Theirs)));

        desk.Customers.GoToCommand.Execute(desk.Customers.Differences[4]);
        Assert.Equal(new SelectedLink(new("mes-etch-01")), desk.Selection.Current);
        desk.Customers.GoToCommand.Execute(desk.Customers.Differences[5]);
        Assert.Equal(new SelectedNodes(desk.Scenario.Id, [new("warm-up")]), desk.Selection.Current);

        desk.Customers.ResetCommand.Execute(desk.Customers.Differences[2]);
        Assert.Equal(5, desk.Customers.Differences.Count);
        Assert.Equal(["101", "102"], Events(desk));
    });

    /// <summary>What a customer can have in another way is in the list, all of it, and each line takes away what it says and no more.</summary>
    [Fact(Timeout = 15_000)]
    public Task EveryDifferenceHasALine() => Desk.SampleAsync(desk =>
    {
        var time = TimeSpan.FromSeconds(7);
        var customer = new CustomerProfile
        {
            Id = new("all"),
            Name = "All of it",
            Endpoints =
            [
                new()
                {
                    Endpoint = new("etch-01"), Drive = EndpointDrive.External, Model = "M", Revision = "R",
                    Numbers = new()
                    {
                        Variables = [new(1001, 1), new(2001, 2)], Constants = [new(3001, 3)], Events = [new(101, 4)], Reports = [new(10, 5)], Alarms = [new(9000, 6)], Commands = [new("STOP", "HALT")],
                    },
                },
            ],
            Links =
            [
                new()
                {
                    Link = new("mes-etch-01"), HostMode = ConnectionMode.Passive, EquipmentMode = ConnectionMode.Active, HostDeviceId = 8, EquipmentDeviceId = 8,
                    Transport = new TcpTransport { Address = "10.0.0.7", Port = 5001 }, T3 = time, T5 = time, T6 = time, T7 = time, T8 = time, LinkTest = time, Delay = time,
                },
            ],
            Nodes = [new() { Scenario = new("lot-start"), Node = new("etch"), IsDisabled = true, Fields = [new("seconds", 9)] }],
        };
        Assert.True(desk.Project.Apply("edit.add-customer", new AddCustomer(customer)));
        desk.Project.ShowAs(customer.Id);

        // One for each property that is no name. A new one that has no line is found here.
        var rows = desk.Customers.Differences;
        Assert.Equal(3 + 7 + Properties<LinkOverride>() + 2, rows.Count);
        Assert.Equal(3 + 1, Properties<EndpointOverride>());
        Assert.Equal(6, Properties<Renumbering>());
        Assert.Equal(1 + 1, Properties<NodeOverride>());
        Assert.All(rows, row => Assert.NotEqual(row.Ours, row.Theirs));
        Assert.Equal(rows.Count, rows.Select(row => (row.Where, row.What)).Distinct().Count());

        for (var left = rows.Count - 1; left >= 0; left--)
        {
            desk.Customers.ResetCommand.Execute(desk.Customers.Differences[0]);
            Assert.Equal(left, desk.Customers.Differences.Count);
        }

        Assert.True(desk.Project.Customer!.IsEmpty);
        Assert.True(desk.Customers.IsSame);

        static int Properties<T>() => typeof(T).GetProperties().Count(property => property.CanWrite && property.Name is not ("Endpoint" or "Link" or "Scenario" or "Node"));
    });

    /// <summary>Windows starts Studio with the path of what somebody has double-clicked.</summary>
    [Fact(Timeout = 15_000)]
    public Task WhatIsDoubleClickedOpens() => Desk.SampleAsync(async desk =>
    {
        using var folder = new TemporaryFolder();
        var saved = Path.Combine(folder.Path, "Fab12.sgs");
        (desk.Dialogs.Save, desk.Dialogs.Export) = (saved, Path.Combine(folder.Path, "ALL.SGSPKG"));
        await desk.Shell.SaveCommand.ExecuteAsync(null);
        await desk.Customers.ExportCommand.ExecuteAsync(null);
        var project = desk.Project.Project!;
        desk.Dialogs.Asked.Clear();

        // A project is where it was, by its folder and by the file in it, and from wherever Studio is started.
        foreach (var path in new[] { saved, saved + Path.DirectorySeparatorChar, Path.Combine(saved, "project.json"), Path.GetRelativePath(Environment.CurrentDirectory, saved) })
        {
            await desk.Shell.NewCommand.ExecuteAsync(null);
            await desk.Shell.OpenAtAsync(path);
            Assert.Equal((project.Id, saved), (desk.Project.Project!.Id, desk.Project.State!.Location));
            Assert.Equal([saved], desk.Shell.Recent);
        }

        // A package is a project of its own, whatever its letters.
        await desk.Shell.OpenAtAsync(desk.Dialogs.Export);
        Assert.Equal(project.Name, desk.Project.Project!.Name);
        Assert.NotEqual(project.Id, desk.Project.Project.Id);
        Assert.Null(desk.Project.State!.Location);
        Assert.Empty(desk.Dialogs.Asked);

        // One that is not there is said, and what is open stays.
        var open = desk.Project.Project;
        await desk.Shell.OpenAtAsync(Path.Combine(folder.Path, "gone.sgspkg"));
        await desk.Shell.OpenAtAsync(Path.Combine(folder.Path, "gone.sgs"));
        Assert.Equal(2, desk.Dialogs.Asked.Count);
        Assert.Same(open, desk.Project.Project);
        Assert.Equal([saved], desk.Shell.Recent);

        // And what is not saved is asked for first.
        desk.Shell.NewCommand.Execute(null);
        desk.Project.Apply("edit.rename", new RenameProject("Mine"));
        desk.Dialogs.Answer = SaveAnswer.Cancel;
        await desk.Shell.OpenAtAsync(saved);
        Assert.Equal("Mine", desk.Project.Project!.Name);
    });

    [Fact(Timeout = 15_000)]
    public Task APackageHasTheProjectAsItIsShown() => Desk.SampleAsync(async desk =>
    {
        using var folder = new TemporaryFolder();
        Show(desk, B);
        await desk.Customers.ExportCommand.ExecuteAsync(null);
        Assert.Equal(["Sample: Lot Start - Customer B"], desk.Dialogs.Asked);
        Assert.Equal("", desk.Customers.Exported);

        desk.Dialogs.Export = Path.Combine(folder.Path, "b.sgspkg");
        await desk.Customers.ExportCommand.ExecuteAsync(null);
        Assert.Contains(desk.Dialogs.Export, desk.Customers.Exported, StringComparison.Ordinal);
        var theirs = desk.Project.Project! with { Customers = [] };

        // Whoever opens it has a project of their own, that is nowhere yet and has no customer.
        desk.Dialogs.Answer = SaveAnswer.Discard;
        desk.Dialogs.Package = desk.Dialogs.Export;
        await desk.Shell.OpenPackageCommand.ExecuteAsync(null);
        Assert.Equal(theirs with { Id = desk.Project.Project!.Id }, desk.Project.Project);
        Assert.Equal((false, true, true), (desk.Customers.HasCustomers, desk.Shell.IsDirty, desk.Shell.HasProject));
        Assert.NotEqual(theirs.Id, desk.Project.Project.Id);
        Assert.Null(desk.Project.State!.Location);
        Assert.Empty(desk.Shell.Recent);

        desk.Dialogs.Asked.Clear();
        await File.WriteAllTextAsync(desk.Dialogs.Package, "no package", TestContext.Current.CancellationToken);
        await desk.Shell.OpenPackageCommand.ExecuteAsync(null);
        Assert.Contains(desk.Dialogs.Asked, said => said.Contains(desk.Dialogs.Package, StringComparison.Ordinal));
        Assert.Equal(theirs with { Id = desk.Project.Project!.Id }, desk.Project.Project);

        // An agent asks for the same, and whoever is asked reads who it is.
        desk.Dialogs.Asked.Clear();
        Assert.Equal(desk.Dialogs.Export, await desk.Get<IPackageExport>().ExportAsync(desk.Project.State, "claude"));
        Assert.Equal(["claude: Sample: Lot Start"], desk.Dialogs.Asked);

        desk.Dialogs.Export = folder.Path;
        await desk.Customers.ExportCommand.ExecuteAsync(null);
        Assert.Contains(folder.Path, desk.Dialogs.Asked[^1], StringComparison.Ordinal);
        Assert.Equal("", desk.Customers.Exported);
    });

    /// <summary>A yes is for the places that somebody has read, and for no other.</summary>
    [Fact(Timeout = 15_000)]
    public Task TheWayOutIsOpenOnlyWhereSomebodySaidYes() => Desk.ScriptedAsync((desk, runs) =>
    {
        Assert.Equal((false, false), (desk.Outside.IsNeeded, desk.Outside.IsAllowed));
        SelectMachine(desk).IsOutside = true;
        Assert.Equal((true, false), (desk.Outside.IsNeeded, desk.Outside.IsAllowed));

        desk.Outside.IsAllowed = true;
        Assert.Equal(["127.0.0.1:5000"], desk.Dialogs.Asked);
        Assert.False(desk.Outside.IsAllowed);

        desk.Dialogs.GoOutside = true;
        desk.Outside.IsAllowed = true;
        Assert.True(desk.Outside.IsAllowed);

        // The machine of customer B stands somewhere else.
        Show(desk, B);
        Assert.True(desk.Outside.IsAllowed);
        SelectLink(desk).Address = "10.0.0.7";
        Assert.False(desk.Outside.IsAllowed);
        Show(desk, null);
        Assert.True(desk.Outside.IsAllowed);

        desk.Outside.IsAllowed = false;
        Assert.Equal((false, 2), (desk.Outside.IsAllowed, desk.Dialogs.Asked.Count));
        return Task.CompletedTask;
    });

    [Fact(Timeout = 15_000)]
    public Task AMachineOutsideIsReachedOverTcp() => Desk.SampleAsync(desk =>
    {
        var page = SelectMachine(desk);
        page.IsOutside = true;
        var project = desk.Project.Project!;
        Assert.Equal((EndpointDrive.External, new TcpTransport { Address = "127.0.0.1", Port = 5000 }), (project.Endpoints[1].Drive, project.Links[0].Transport));
        Assert.DoesNotContain(desk.Project.State!.Issues, issue => issue.Where.Link is not null);
        Assert.True(desk.Run.IsInRealTime);
        Assert.Equal("outside, not connected", desk.Floor.Stations[1].LampText);

        var link = SelectLink(desk);
        Assert.Equal((true, "127.0.0.1", "5000"), (link.IsTcp, link.Address, link.Port?.Text));
        link.Address = " 192.168.1.20 ";
        link.Port!.Text = "5010";
        Assert.Equal(new TcpTransport { Address = "192.168.1.20", Port = 5010 }, desk.Project.Project!.Links[0].Transport);
        Assert.Equal("192.168.1.20", link.Address);

        // Both go back in one step, and one step back brings both again.
        page = SelectMachine(desk);
        page.IsOutside = false;
        project = desk.Project.Project!;
        Assert.Equal((EndpointDrive.Simulated, new InMemoryTransport()), (project.Endpoints[1].Drive, (InMemoryTransport)project.Links[0].Transport));
        Assert.False(desk.Run.IsInRealTime);
        desk.Shell.UndoCommand.Execute(null);
        Assert.True(page.IsOutside);
        Assert.Equal(new TcpTransport { Address = "192.168.1.20", Port = 5010 }, desk.Project.Project!.Links[0].Transport);

        link = SelectLink(desk);
        link.IsTcp = false;
        Assert.False(link.IsTcp);
        Assert.IsType<InMemoryTransport>(desk.Project.Project!.Links[0].Transport);

        // With the other end outside as well, the way to it is not for this one to take away.
        desk.Selection.Select(new SelectedEndpoint(project.Endpoints[0].Id));
        Assert.IsType<EndpointPage>(desk.Inspector.Page).IsOutside = true;
        SelectMachine(desk).IsOutside = true;
        SelectMachine(desk).IsOutside = false;
        Assert.IsType<TcpTransport>(desk.Project.Project!.Links[0].Transport);
    });

    private static void Show(Desk desk, string? customer) => desk.Customers.Shown = desk.Customers.Choices.Single(choice => (choice.Id is { } id ? id.Value : null) == customer);

    private static EndpointPage SelectMachine(Desk desk)
    {
        desk.Selection.Select(new SelectedEndpoint(new("etch-01")));
        return Assert.IsType<EndpointPage>(desk.Inspector.Page);
    }

    private static LinkPage SelectLink(Desk desk)
    {
        desk.Selection.Select(new SelectedLink(new("mes-etch-01")));
        return Assert.IsType<LinkPage>(desk.Inspector.Page);
    }

    private static IEnumerable<string> Events(Desk desk) => desk.Machine.Events.Rows.Cast<EventRow>().Select(row => row.Id);

    private static SimulationProject Project(Desk desk, string? customer)
        => customer is null ? desk.Project.State!.OfAll.Project : desk.Project.State!.OfAll.For(new Id<CustomerProfile>(customer))!.Project;
}
