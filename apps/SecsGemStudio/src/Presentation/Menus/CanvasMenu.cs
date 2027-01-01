// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Presentation.Editing;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Presentation.Running;

namespace Barbatos.SecsGemStudio.Presentation.Menus;

/// <summary>Knows what somebody can do with what is on the canvas.</summary>
/// <remarks>What has a key says so. The menu is where somebody learns the keys.</remarks>
public sealed class CanvasMenu(ScenarioGraphViewModel graph, ProjectDesk desk, NodeCatalog catalog, ISelection selection, RunViewModel run, Deeds deeds, TraceViewModel trace, StudioPages pages, IStudioTexts texts)
{
    // As in the page about a note: the yellow that a note has if nobody chooses is first.
    private static readonly CanvasColour[] Palette = [CanvasColour.Yellow, CanvasColour.Orange, CanvasColour.Pink, CanvasColour.Green, CanvasColour.Blue, CanvasColour.Grey];

    /// <summary>Gives the lines of the menu, and selects what it is about, so that somebody sees that.</summary>
    /// <param name="about">A step, a note, a frame, a line or a port, or null for the canvas itself.</param>
    /// <param name="at">Where on the canvas it was asked for.</param>
    public IReadOnlyList<MenuEntry> MenuAt(object? about, CanvasPoint at)
    {
        if (graph.Scenario is not { } scenario)
        {
            return [];
        }

        // Something that is selected with others stays so, because the menu is about all of them.
        switch (about)
        {
            case NodeViewModel { IsSelected: false } step:
                selection.Select(new SelectedNodes(scenario.Id, [step.Id]));
                break;

            case NoteViewModel { IsSelected: false } note:
                selection.Select(new SelectedNodes(scenario.Id, []) { Notes = [note.Id] });
                break;

            case GroupViewModel frame:
                graph.Select(frame);
                break;

            case EdgeViewModel line:
                graph.SelectedLine = line;
                break;
        }

        return about switch
        {
            CanvasItemViewModel when graph.Items.Where(item => item.IsSelected).Take(2).Count() == 2 => OfSeveral(),
            NodeViewModel step => OfStep(scenario, step, at),
            NoteViewModel note => OfNote(note),
            GroupViewModel frame => OfFrame(frame),
            EdgeViewModel line => OfLine(scenario, line),
            PortViewModel port => OfPort(port),
            _ => OfCanvas(at),
        };
    }

    private IReadOnlyList<MenuEntry> OfStep(Scenario scenario, NodeViewModel step, CanvasPoint at) => MenuEntry.Groups(
        deeds.Of(step.Model, scenario.MachineOf(step.Model)),
        [
            .. When(graph.PastOf(step) is not null, new MenuEntry(texts["menu.add-after"], () => graph.AskBehind(step))),
            new MenuEntry(texts["menu.note-about"], () => graph.AddNote(at, step)) { Detail = "N" },
        ],
        When(
            step.IsOnAWay,
            new MenuEntry(texts["menu.run-to"], () => run.RunToHereCommand.Execute(null)) { Detail = "Ctrl+F10", Tip = texts["menu.run-to-tip"] },
            Breakpoint()),
        [.. Machines(), .. PassOver()],
        [
            .. Copies(),
            step.Frame is null
                ? new MenuEntry(texts["menu.frame"], () => graph.GroupCommand.Execute(null)) { Detail = "Ctrl+G" }
                : new MenuEntry(texts["menu.take-out"], () => graph.TakeOutCommand.Execute(null)),
            .. When(step.Outputs.Any(port => port.IsConnected), new MenuEntry(texts["menu.select-after"], () => graph.SelectFrom(step))),
            .. When(trace.HasLines, new MenuEntry(texts["menu.in-trace"], () => InTrace(step))),
        ],
        Deletes());

    private IReadOnlyList<MenuEntry> OfSeveral()
    {
        var steps = graph.Nodes.Where(node => node.IsSelected).ToList();

        return MenuEntry.Groups(
            [
                new MenuEntry(texts["menu.align"])
                {
                    Children = MenuEntry.Groups(
                        [Tidy("menu.align-left", Tidying.Left), Tidy("menu.align-top", Tidying.Top)],
                        [Tidy("menu.spread-across", Tidying.Across), Tidy("menu.spread-down", Tidying.Down)]),
                },
            ],
            [
                .. When(steps.Count > 0, new MenuEntry(texts["menu.frame"], () => graph.GroupCommand.Execute(null)) { Detail = "Ctrl+G" }),
                .. When(steps.Exists(step => step.Frame is not null), new MenuEntry(texts["menu.take-out"], () => graph.TakeOutCommand.Execute(null))),
            ],
            When(steps.Exists(step => step.IsOnAWay), Breakpoint()),
            steps.Count > 0 ? [.. Machines(), .. PassOver()] : [],
            graph.Notes.FirstOrDefault(note => note.IsSelected) is { } note ? [Colours(note.Colour)] : [],
            Copies(),
            Deletes());

        MenuEntry Tidy(string title, Tidying how) => new(texts[title], () => graph.Tidy(how));
    }

    private IReadOnlyList<MenuEntry> OfNote(NoteViewModel note) => MenuEntry.Groups(
        [
            new MenuEntry(texts["menu.write"], () => graph.WriteOn(note)) { Detail = "F2" },
            Colours(note.Colour),
            new MenuEntry(texts[note.IsTied ? "menu.untie" : "menu.tie"], () => graph.TieCommand.Execute(null)),
        ],
        Copies(),
        [Delete()]);

    private IReadOnlyList<MenuEntry> OfFrame(GroupViewModel frame) => MenuEntry.Groups(
        [
            new MenuEntry(texts["menu.rename"], frame.BeginWriting) { Detail = "F2" },
            Colours(frame.Colour),
            new MenuEntry(texts[frame.IsCollapsed ? "menu.unfold" : "menu.fold"], () => frame.IsCollapsed = !frame.IsCollapsed),
        ],
        [new MenuEntry(texts["menu.select-in"], () => graph.SelectIn(frame)), .. Copies()],
        [
            new MenuEntry(texts["menu.ungroup"], () => graph.UngroupCommand.Execute(null)) { Detail = "Ctrl+Shift+G" },
            new MenuEntry(texts["menu.delete-with-steps"], () => graph.RemoveWithSteps(frame)),
        ]);

    private IReadOnlyList<MenuEntry> OfLine(Scenario scenario, EdgeViewModel line) => MenuEntry.Groups(
        When(line.Source.Kind == PortKind.Flow, new MenuEntry(texts["menu.add-into"], () => graph.AskInto(line))),
        [GoTo(line.Source.Node), GoTo(line.Target.Node)],
        [Delete()]);

    private IReadOnlyList<MenuEntry> OfPort(PortViewModel port) => MenuEntry.Groups(
        [new MenuEntry(texts["menu.add-at-port"], () => graph.AskAt(port))],
        When(port.IsConnected, new MenuEntry(texts["menu.remove-lines"], () => graph.ReleaseCommand.Execute(port))));

    private IReadOnlyList<MenuEntry> OfCanvas(CanvasPoint at) => MenuEntry.Groups(
        [
            new MenuEntry(texts["menu.add-step"], () => graph.Ask(at)) { Detail = "Space" },
            new MenuEntry(texts["menu.note"], () => graph.AddNote(at)) { Detail = "N" },
        ],
        [
            new MenuEntry(texts["menu.paste-here"], graph.CanPaste ? () => graph.PasteAt(at) : null) { Detail = "Ctrl+V" },
            new MenuEntry(texts["menu.select-all"], () => graph.SelectAllCommand.Execute(null)) { Detail = "Ctrl+A" },
            new MenuEntry(texts["menu.show-all"], () => graph.ShowAllCommand.Execute(null)) { Detail = "F" },
        ],
        [Run(run, texts), .. When(graph.HasBreakpoints, new MenuEntry(texts["menu.no-breakpoints"], () => graph.ClearBreakpointsCommand.Execute(null)))]);

    /// <summary>Gives the line that runs the scenario that is shown, or stops what runs.</summary>
    internal static MenuEntry Run(RunViewModel run, IStudioTexts texts) => run.IsRunning
        ? new MenuEntry(texts["menu.stop"], () => run.StopCommand.Execute(null)) { Detail = "Shift+F5" }
        : new MenuEntry(texts["menu.run"], () => run.StartCommand.Execute(null)) { Detail = "F5" };

    private void InTrace(NodeViewModel step)
    {
        trace.LookFor(step.Title);
        pages.Show(StudioPage.Trace);
    }

    private static IEnumerable<MenuEntry> When(bool isSo, params MenuEntry[] entries) => isSo ? entries : [];

    private MenuEntry Breakpoint() => new(texts["menu.breakpoint"], () => graph.ToggleBreakpointCommand.Execute(null)) { Detail = "F9", IsChecked = graph.IsSelectionBroken, Tip = texts["menu.breakpoint-tip"] };

    private MenuEntry GoTo(NodeViewModel step) => new(texts.Fill("menu.go-to", ("what", step.Title)), () =>
    {
        if (graph.Scenario is { } scenario)
        {
            graph.Show(scenario.Id, step.Id);
        }
    })
    {
        Category = step.Category,
    };

    /// <summary>Gives the machines that the selected steps can be about. A step that a line says it to has nothing to choose.</summary>
    private IEnumerable<MenuEntry> Machines()
    {
        if (graph.Scenario is not { } scenario || desk.Project is not { } project)
        {
            return [];
        }

        var about = graph.Nodes
            .Where(node => node.IsSelected && catalog.Find(node.Model.Type) is { NeedsEndpoint: true } && !scenario.Edges.Any(edge => edge.To == new PortRef(node.Id, NodeType.MachinePort)))
            .Select(node => node.Model.Endpoint)
            .Distinct()
            .ToList();

        var machines = project.Endpoints.Where(endpoint => endpoint.Role == EndpointRole.Equipment).ToList();

        return about.Count == 0 || machines.Count == 0 ? []
            :
            [
                new MenuEntry(texts["menu.machine"])
                {
                    Children =
                    [
                        .. When(project.MachinesOf(scenario.Id).Any(), new MenuEntry(texts["graph.route-machine"], () => graph.SetMachine(null)) { IsChecked = about is [null] }),
                        .. machines.Select(machine => new MenuEntry(machine.Name, () => graph.SetMachine(machine.Id)) { IsChecked = about is [var only] && only == machine.Id }),
                    ],
                },
            ];
    }

    private IEnumerable<MenuEntry> PassOver()
        => [new MenuEntry(texts["menu.pass-over"], () => graph.PassOverCommand.Execute(null)) { IsChecked = graph.Nodes.Where(node => node.IsSelected).All(node => node.IsDisabled), Tip = texts["menu.pass-over-tip"] }];

    private MenuEntry Colours(CanvasColour now) => new(texts["menu.colour"])
    {
        Children = [.. Palette.Select(colour => new MenuEntry(texts[$"colour.{colour.ToString().ToLowerInvariant()}"], () => graph.SetColour(colour)) { Colour = colour, IsChecked = colour == now })],
    };

    private IEnumerable<MenuEntry> Copies() =>
    [
        new MenuEntry(texts["menu.duplicate"], () => graph.DuplicateCommand.Execute(null)) { Detail = "Ctrl+D" },
        new MenuEntry(texts["menu.copy"], () => graph.CopyCommand.Execute(null)) { Detail = "Ctrl+C" },
    ];

    private MenuEntry Delete() => new(texts["menu.delete"], () => graph.DeleteCommand.Execute(null)) { Detail = "Del" };

    private IEnumerable<MenuEntry> Deletes() =>
    [
        .. When(graph.IsInALine, new MenuEntry(texts["menu.delete-and-join"], () => graph.RemoveAndJoinCommand.Execute(null))),
        Delete(),
    ];
}
