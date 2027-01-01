// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Production;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Dragging;
using Barbatos.SecsGemStudio.Presentation.Editing;
using Barbatos.SecsGemStudio.Presentation.Finding;
using Barbatos.SecsGemStudio.Presentation.Inspector;
using Barbatos.SecsGemStudio.Presentation.Issues;
using Barbatos.SecsGemStudio.Presentation.Menus;
using Barbatos.SecsGemStudio.Presentation.Production;
using Barbatos.SecsGemStudio.Tests;

namespace Barbatos.SecsGemStudio.Presentation.UnitTests;

/// <summary>The page on which somebody says what the factory makes, and how.</summary>
public sealed class ProductionPageTests
{
    [Fact(Timeout = 15_000)]
    public Task ThePageShowsWhatIsMade() => FabAsync((desk, page) =>
    {
        Assert.Equal(["Motor driver", "Pressure sensor"], page.Products.Select(product => product.Name));
        Assert.Equal((true, "Motor driver", 2), (page.HasProducts, page.Selected?.Name, page.Route.Rows.Count));

        page.Selected = page.Products[1];
        Assert.Equal(("Pressure sensor", "6", "3"), (page.Product!.Name, page.Product.LotSize, page.Product.Share));
        Assert.Equal(["Saw", "Bond", "Store", "Test"], Steps(page).Select(step => step.Name));

        var bond = Steps(page)[1];
        Assert.Equal(("Bonder 01, Bonder 02", "process", "make-ready", "BOND-7", "90", "10", "5"), (bond.MachineNames, bond.Scenario?.Name, bond.Preparation?.Name, bond.Recipe, bond.Seconds, bond.Spread, bond.FailRate));
        Assert.Equal(["Saw 01", "Bonder 01", "Bonder 02", "Tester 01"], bond.Machines.Select(machine => machine.Name));
        Assert.Equal([false, true, true, false], bond.Machines.Select(machine => machine.IsTaken));
        Assert.Equal("—", Steps(page)[2].Scenario?.Name);
        Assert.Equal(("60", "8", string.Empty, "10", "5", "7"), (page.Plan.ReleaseSeconds, page.Plan.MostLots, page.Plan.Lots, page.Plan.HotRate, page.Plan.MoveSeconds, page.Plan.Seed));

        // Two bonders do it in turns, so that the slowest of them all is another.
        Assert.Equal("A lot is at work for at least 3:20. The slowest step is “Bond”: one lot every 47.5 s at best.", page.Pace);
        return Task.CompletedTask;
    });

    [Fact(Timeout = 15_000)]
    public Task WhatSomebodyWritesIsInTheProject() => FabAsync((desk, page) =>
    {
        page.Show(SmallFab.Sensor, 1);
        var (product, bond) = (page.Product!, page.Step!);
        product.LotSize = "24";
        bond.Seconds = "75.5";
        bond.Recipe = "BOND-8";
        bond.Scenario = bond.Scenarios[0];
        page.Plan.Lots = "50";

        var made = Sensor(desk);
        Assert.Equal((24, 75.5m, "BOND-8", null, 50), (made.LotSize, made.Route[1].Seconds, made.Route[1].Recipe, made.Route[1].Scenario, desk.Project.Project!.Plan.Lots));

        // Whoever writes stays in the field.
        Assert.Same(product, page.Product);
        Assert.Same(bond, page.Step);

        // Each of them is taken back by itself.
        desk.Project.Undo();
        Assert.Equal((string.Empty, null), (page.Plan.Lots, desk.Project.Project!.Plan.Lots));
        desk.Project.Undo();
        Assert.Equal("process", page.Step?.Scenario?.Name);

        // What makes no sense stays red, and the project stays as it was.
        var before = desk.Project.Project;
        page.Product!.LotSize = "many";
        page.Step!.FailRate = "101";
        page.Plan.MoveSeconds = "-1";
        Assert.Equal((true, true, true), (page.Product.IsWrong, page.Step.IsWrong, page.Plan.IsWrong));
        Assert.Same(before, desk.Project.Project);
        page.Step.FailRate = "2";
        Assert.Equal((false, 2m), (page.Step.IsWrong, Sensor(desk).Route[1].FailRate));
        page.Product.LotSize = "25";
        Assert.Equal((false, 25), (page.Product.IsWrong, Sensor(desk).LotSize));
        return Task.CompletedTask;
    });

    [Fact(Timeout = 15_000)]
    public Task ACodeShowsWhatItBecomes() => FabAsync((desk, page) =>
    {
        page.Show(SmallFab.Sensor);
        var (product, day) = (page.Product!, desk.Time.GetLocalNow());
        product.LotCode = "{product}-{date:yyMMdd}-{number:000}";
        product.UnitCode = "{lot.id}/{number:00}";
        Assert.Equal(($"SENSOR-{day:yyMMdd}-003", $"SENSOR-{day:yyMMdd}-003/07"), (product.LotSample, product.UnitSample));
        Assert.Equal("{product}-{date:yyMMdd}-{number:000}", Sensor(desk).LotCode);

        // A lot without a number would be called like the one before it.
        product.LotCode = "LOT";
        Assert.Equal((string.Empty, true), (product.LotSample, product.IsWrong));
        return Task.CompletedTask;
    });

    [Fact(Timeout = 15_000)]
    public Task TheStepsHaveAnOrder() => FabAsync((desk, page) =>
    {
        page.Show(SmallFab.Sensor, 3);
        var test = page.Step!;
        Assert.False(page.Route.MoveDownCommand.CanExecute(null));
        page.Route.MoveUpCommand.Execute(null);
        Assert.Equal(["Saw", "Bond", "Test", "Store"], Sensor(desk).Route.Select(step => step.Name));
        Assert.Same(test, page.Step);
        page.Route.MoveUpCommand.Execute(null);
        page.Route.MoveUpCommand.Execute(null);
        Assert.Equal((false, true), (page.Route.MoveUpCommand.CanExecute(null), page.Route.MoveDownCommand.CanExecute(null)));
        Assert.Equal(["Test", "Saw", "Bond", "Store"], Steps(page).Select(step => step.Name));

        desk.Project.Undo();
        Assert.Equal(["Saw", "Test", "Bond", "Store"], Steps(page).Select(step => step.Name));

        // In the place of what is gone nothing else is selected by chance.
        page.Show(SmallFab.Sensor, 3);
        page.Route.RemoveCommand.Execute(null);
        Assert.Equal((3, null), (Sensor(desk).Route.Count, page.Step));

        // Another product, and nothing of it is selected.
        page.Route.Selected = page.Route.Rows[0];
        page.Selected = page.Products[0];
        Assert.Null(page.Step);
        return Task.CompletedTask;
    });

    [Fact(Timeout = 15_000)]
    public Task AMachineIsTakenOrLeft() => FabAsync(async (desk, page) =>
    {
        page.Show(SmallFab.Sensor, 1);
        var bond = page.Step!;
        bond.Machines[1].IsTaken = false;
        Assert.Equal([SmallFab.SecondBonder], Sensor(desk).Route[1].Machines);
        bond.Machines[3].IsTaken = true;
        Assert.Equal([SmallFab.SecondBonder, SmallFab.Tester], Sensor(desk).Route[1].Machines);
        Assert.Equal("Bonder 02, Tester 01", bond.MachineNames);
        Assert.Same(bond, page.Step);

        // A lot goes to the first that has time, so the order in which they were chosen is kept.
        bond.Machines[3].IsTaken = false;
        bond.Machines[1].IsTaken = true;
        Assert.Equal("Bonder 02, Bonder 01", bond.MachineNames);

        // A list that is filled again says that nothing is chosen, and nobody has said that.
        var scenario = bond.Scenario;
        (bond.Scenario, bond.Preparation) = (null, null);
        Assert.Equal((SmallFab.Process, SmallFab.MakeReady), (bond.Scenario?.Id, bond.Preparation?.Id));
        Assert.Equal(scenario, bond.Scenario);

        bond.Machines[1].IsTaken = false;
        bond.Machines[2].IsTaken = false;
        Assert.Equal((true, string.Empty, string.Empty), (bond.HasNoMachine, bond.MachineNames, page.Pace));
        await Desk.UntilAsync(() => desk.Get<IssuesViewModel>().Rows.Any(row => row.Code == "SGS6001"));

        // A machine with another name has it here as well.
        desk.Project.Apply("edit.undo", new ChangeEndpoint(desk.Project.Project!.FindEndpoint(SmallFab.Saw)! with { Name = "Dicing saw" }));
        Assert.Equal("Dicing saw", Steps(page)[0].MachineNames);
        Assert.Equal("Dicing saw", bond.Machines[0].Name);
    });

    /// <summary>A new project has the plan that all have at first. What somebody writes there counts as well.</summary>
    [Fact(Timeout = 15_000)]
    public Task ThePlanOfANewProjectIsWritten() => Desk.EmptyAsync(desk =>
    {
        var page = desk.Get<ProductionViewModel>();
        desk.Session.New(SmallFab.Project with { Products = [], Plan = new ProductionPlan() });
        page.AddCommand.Execute(null);
        page.Plan.Lots = "4";
        Assert.Equal(new ProductionPlan { Lots = 4 }, desk.Project.Project!.Plan);
        desk.Project.Undo();
        Assert.Equal((new ProductionPlan(), string.Empty), (desk.Project.Project.Plan, page.Plan.Lots));
        page.Plan.Seed = "3";
        Assert.Equal(3, desk.Project.Project.Plan.Seed);
        return Task.CompletedTask;
    });

    [Fact(Timeout = 15_000)]
    public Task ProductsAreMadeCopiedAndRemoved() => Desk.EmptyAsync(desk =>
    {
        var page = desk.Get<ProductionViewModel>();
        Assert.Equal((false, false), (page.HasProject, page.HasProducts));
        desk.Session.New(SmallFab.Project with { Products = [] });
        Assert.Equal((true, false, null), (page.HasProject, page.HasProducts, page.Product));
        Assert.False(page.RemoveCommand.CanExecute(null));

        page.AddCommand.Execute(null);
        Assert.Equal(("Product 1", "Step 1", "Saw 01"), (page.Selected?.Name, Steps(page)[0].Name, Steps(page)[0].MachineNames));
        page.Product!.Name = "Camera";
        Assert.Equal("Camera", page.Selected?.Name);
        page.DuplicateCommand.Execute(null);
        Assert.Equal((2, "Camera (copy)", "Step 1"), (page.Products.Count, page.Selected?.Name, Steps(page)[0].Name));

        page.RemoveCommand.Execute(null);
        Assert.Equal("Camera", page.Selected?.Name);
        desk.Project.Undo();
        Assert.Equal(2, page.Products.Count);
        page.Selected = page.Products[1];
        desk.Project.Undo();
        Assert.Equal("Camera", Assert.Single(page.Products).Name);

        // New material for a step, and it is a line of its own under the step.
        page.Show(desk.Project.Project!.Products[0].Id, 0);
        Assert.Equal("What goes into the units at “Step 1”", page.Step!.MaterialsTitle);
        page.Step.Name = "Glue";
        Assert.Equal("What goes into the units at “Glue”", page.Step.MaterialsTitle);
        page.Step.Materials.AddCommand.Execute(null);
        var wire = (MaterialRow)page.Step.Materials.Rows[0];
        wire.Lasts = "20";
        Assert.Equal(new Material("Material 1", "M{number:000}", 20), desk.Project.Project.Products[0].Route[0].Materials.Single());
        wire.Code = "no number";
        Assert.True(wire.IsWrong);
        desk.Project.Undo();
        Assert.Equal("1000", ((MaterialRow)page.Step.Materials.Rows[0]).Lasts);
        return Task.CompletedTask;
    });

    [Fact(Timeout = 15_000)]
    public Task AMachineAndAScenarioAreDropped() => FabAsync((desk, page) =>
    {
        page.Show(SmallFab.Sensor);
        var (saw, route) = (Steps(page)[0], page.Route);

        var aim = route.Aim(new DraggedMachine("Tester 01", SmallFab.Tester), saw);
        Assert.Equal("Tester 01 can do “Saw” as well", aim.Text);
        aim.Ways.Single().Do!();
        Assert.Equal([SmallFab.Saw, SmallFab.Tester], Sensor(desk).Route[0].Machines);
        Assert.Empty(route.Aim(new DraggedMachine("Tester 01", SmallFab.Tester), saw).Ways);
        Assert.Empty(route.Aim(new DraggedMachine("MES", LotStart.Mes), saw).Ways);
        Assert.Empty(route.Aim(new DraggedMachine("MES", LotStart.Mes), null).Ways);

        aim = route.Aim(new DraggedScenario("inspect", SmallFab.Inspect), saw);
        Assert.Equal(["With each lot", "Once, before the first lot"], aim.Ways.Select(choice => choice.Title));
        aim.Ways[0].Do!();
        aim.Ways[1].Do!();
        Assert.Equal((SmallFab.Inspect, SmallFab.Inspect), (Sensor(desk).Route[0].Scenario, Sensor(desk).Route[0].Preparation));
        Assert.Equal(("inspect", "inspect"), (saw.Scenario?.Name, saw.Preparation?.Name));

        route.Aim(new DraggedMachine("Bonder 02", SmallFab.SecondBonder), null).Ways.Single().Do!();
        Assert.Equal(("Step 5", "Bonder 02"), (page.Step?.Name, page.Step?.MachineNames));
        route.Aim(new DraggedScenario("process", SmallFab.Process), null).Ways.Single().Do!();
        Assert.Equal(("process", "process", true), (page.Step?.Name, page.Step?.Scenario?.Name, page.Step?.HasNoMachine));
        Assert.Equal(6, Sensor(desk).Route.Count);
        return Task.CompletedTask;
    });

    [Fact(Timeout = 15_000)]
    public Task WhatSomebodyCanDoWithAStep() => FabAsync((desk, page) =>
    {
        page.Show(SmallFab.Sensor);
        StudioPage? shown = null;
        desk.Get<StudioPages>().Wanted += (_, e) => shown = e.Page;
        var bond = Steps(page)[1];

        MenuTests.Do(desk.Menu<ProductionMenu>(bond), "Open the scenario “process”");
        Assert.Equal((StudioPage.Scenario, SmallFab.Process), (shown, desk.Scenario.Id));
        Assert.Same(bond, page.Step);
        MenuTests.Do(desk.Menu<ProductionMenu>(bond), "Move it down");
        Assert.Equal(["Saw", "Store", "Bond", "Test"], Sensor(desk).Route.Select(step => step.Name));
        MenuTests.Do(desk.Menu<ProductionMenu>(bond), "Duplicate");
        Assert.Equal(("Step 5", "BOND-7"), (Sensor(desk).Route[^1].Name, Sensor(desk).Route[^1].Recipe));
        MenuTests.Do(desk.Menu<ProductionMenu>(bond), "Delete");
        Assert.Equal(["Saw", "Store", "Test", "Step 5"], Sensor(desk).Route.Select(step => step.Name));
        Assert.False(desk.Menu<ProductionMenu>(Steps(page)[0]).Single(entry => entry.Title == "Move it up").IsEnabled);

        // What goes into the units has the same.
        page.Show(SmallFab.Sensor, 3);
        MenuTests.Do(desk.Menu<ProductionMenu>(page.Step!.Materials.Rows[0]), "Duplicate");
        Assert.Equal(["Gold wire", "Material 2"], Sensor(desk).Route[3].Materials.Select(material => material.Name));
        MenuTests.Do(desk.Menu<ProductionMenu>(page.Step.Materials), "Add a row");
        Assert.Equal(3, Sensor(desk).Route[3].Materials.Count);
        return Task.CompletedTask;
    });

    /// <summary>From what is wrong to the place where it is put right.</summary>
    [Fact(Timeout = 15_000)]
    public Task AnIssueLeadsToItsStep() => FabAsync(async (desk, page) =>
    {
        StudioPage? shown = null;
        desk.Get<StudioPages>().Wanted += (_, e) => shown = e.Page;
        desk.Project.Apply("edit.product", new PutProduct(SmallFab.Project.FindProduct(SmallFab.Sensor)! with { Route = [.. SmallFab.Project.FindProduct(SmallFab.Sensor)!.Route.Select((step, number) => number == 2 ? step with { Machines = [] } : step)] }));
        Assert.Equal("Motor driver", page.Selected?.Name);

        await Desk.UntilAsync(() => desk.Get<IssuesViewModel>().Rows.Count > 0);
        var issue = desk.Get<IssuesViewModel>().Rows.Single(row => row.Code == "SGS6001");
        Assert.Equal("Pressure sensor › Store", issue.Where);
        desk.Get<IssuesViewModel>().GoToCommand.Execute(issue);
        Assert.Equal((StudioPage.Production, "Pressure sensor", "Store"), (shown, page.Selected?.Name, page.Step?.Name));
    });

    [Fact(Timeout = 15_000)]
    public Task AProductIsFound() => FabAsync((desk, page) =>
    {
        StudioPage? shown = null;
        desk.Get<StudioPages>().Wanted += (_, e) => shown = e.Page;
        var finder = desk.Get<FinderViewModel>();
        finder.OpenCommand.Execute(null);
        finder.Search = "store";
        finder.Items.Single(found => found.Title == "Pressure sensor").Do();
        Assert.Equal((StudioPage.Production, "Pressure sensor"), (shown, page.Selected?.Name));
        return Task.CompletedTask;
    });

    /// <summary>In a scenario that several machines go through a step is for whichever it is, and whoever draws it there has not to say so.</summary>
    [Fact(Timeout = 15_000)]
    public Task AStepIsForTheMachineOfTheRoute() => FabAsync((desk, _) =>
    {
        desk.Graph.Show(SmallFab.Process);
        Assert.Equal(("The machine of the route", true), (desk.Node("say-begun").Machine, desk.Node("say-begun").Details.Any(detail => detail.Value.Contains("101 LotStarted", StringComparison.Ordinal))));
        Assert.Null(desk.Node("start").Machine);

        // Its fields know what such a machine has, although nobody knows yet which one it will be.
        desk.Selection.Select(new SelectedNodes(SmallFab.Process, [new("say-begun")]));
        var page = Assert.IsType<NodePage>(desk.Inspector.Page);
        Assert.Equal(["The machine of the route", "Saw 01", "Bonder 01", "Bonder 02", "Tester 01"], page.Machines.Select(machine => machine.Name));
        Assert.Equal("The machine of the route", page.Machine?.Name);
        page.Machine = page.Machines[2];
        Assert.Equal((SmallFab.FirstBonder, "Bonder 01"), (desk.Node("say-begun").Model.Endpoint, desk.Node("say-begun").Machine));
        page.Machine = page.Machines[0];
        Assert.Null(desk.Node("say-begun").Model.Endpoint);

        // What is dragged from one of them is for all, and what is dragged from another machine is for that one.
        var started = new DraggedPart("101", SmallFab.SecondBonder, MachinePart.Event, 101);
        Assert.Null(Drop(started, new CanvasPoint(0, 2000)).Endpoint);
        var step = desk.Graph.Add(desk.Type("equipment.trigger-event"), new CanvasPoint(0, 2400), null)!;
        Assert.Null(step.Model.Endpoint);
        desk.Graph.Aim(started, step.Area.Middle, null, 1).Ways[0].Do!();
        Assert.Equal((null, (ParameterValue)101), (desk.Scenario.FindNode(step.Id)!.Endpoint, desk.Scenario.FindNode(step.Id)!["event"]));
        Id<Endpoint> oven = new("oven");
        desk.Project.Apply("edit.add-machine", new AddEndpoint(desk.Project.Project!.FindEndpoint(SmallFab.Saw)! with { Id = oven, Name = "Oven" }));
        Assert.Equal(oven, Drop(started with { Machine = oven }, new CanvasPoint(0, 2800)).Endpoint);

        // The menu has it too.
        var menu = desk.On(desk.Node("say-begun")).Single(entry => entry.Title == "About the machine").Children;
        Assert.Equal(("The machine of the route", true), (menu[0].Title, menu[0].IsChecked));
        menu[1].Do!();
        Assert.Equal(SmallFab.Saw, desk.Node("say-begun").Model.Endpoint);
        desk.On(desk.Node("say-begun")).Single(entry => entry.Title == "About the machine").Children[0].Do!();
        Assert.Null(desk.Node("say-begun").Model.Endpoint);
        return Task.CompletedTask;

        Node Drop(Dragged what, CanvasPoint at)
        {
            desk.Graph.Aim(what, at, null, 1).Ways[0].Do!();
            return desk.Scenario.Nodes[^1];
        }
    });

    private static Product Sensor(Desk desk) => desk.Project.Project!.FindProduct(SmallFab.Sensor)!;

    private static List<OperationRow> Steps(ProductionViewModel page) => [.. page.Route.Rows.Cast<OperationRow>()];

    private static Task FabAsync(Func<Desk, ProductionViewModel, Task> test) => Desk.EmptyAsync(desk =>
    {
        desk.Session.New(SmallFab.Project);
        return test(desk, desk.Get<ProductionViewModel>());
    });
}
