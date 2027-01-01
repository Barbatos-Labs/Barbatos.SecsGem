// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Presentation.Dragging;
using Barbatos.SecsGemStudio.Presentation.Editing;
using Barbatos.SecsGemStudio.Presentation.Texts;
using Barbatos.SecsGemStudio.Running;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Presentation.Menus;

/// <summary>Gives the lines with which somebody has a hand in a run: an event that happens now, an alarm, a command, a cable that is cut.</summary>
/// <remarks>
/// What a machine has is read from the project as it was when the run began. An event that somebody has added since then
/// is not in the machine that runs.
/// </remarks>
public sealed class Deeds(IRunControl runs, NodeCatalog catalog, IStudioTexts texts, IUiThread ui, Notice notice)
{
    /// <summary>Gives all that somebody can do with a machine, or one line that says why it is nothing now.</summary>
    public IReadOnlyList<MenuEntry> With(Id<Endpoint> machine)
    {
        if (LinkIn(machine, out var why) is not { } place)
        {
            return [new MenuEntry(texts["menu.by-hand"]) { Detail = texts[why] }];
        }

        var has = place.Machine.Definition;
        List<MenuEntry> all = [];

        if (IsPlayed(place.Machine))
        {
            var set = AlarmsOf(place.Run, machine);
            Add("menu.trigger-event", has.Events.Select(item => Line(place, "equipment.trigger-event", MachinePart.Event, item.Id, $"{item.Id}", item.Name)));
            Add("menu.alarms", has.Alarms.Select(item => Line(place, set.Contains(item.Id) ? "equipment.clear-alarm" : "equipment.set-alarm", MachinePart.Alarm, (decimal)item.Id, $"{item.Id}", item.Text) with
            {
                IsChecked = set.Contains(item.Id),
            }));
        }

        if (IsPlayed(place.Host))
        {
            Add("menu.send-command", has.Commands.Select(item => Line(place, "host.send-command", MachinePart.Command, item.Name, string.Empty, item.Name)));
        }

        all.Add(new MenuEntry(texts["menu.fault"]) { Category = "fault", Children = Faults(place) });
        return all;

        void Add(string title, IEnumerable<MenuEntry> lines)
        {
            if (lines.ToList() is { Count: > 0 } some)
            {
                all.Add(new MenuEntry(texts[title]) { Children = some });
            }
        }
    }

    /// <summary>Gives what somebody can make go wrong at a machine, or one line that says why it is nothing now.</summary>
    public IReadOnlyList<MenuEntry> FaultsAt(Id<Endpoint> machine)
        => LinkIn(machine, out var why) is { } place ? Faults(place) : [new MenuEntry(texts["menu.fault"]) { Category = "fault", Detail = texts[why] }];

    /// <summary>Gives what somebody can do with one of the things that a machine has: an event, an alarm or a command.</summary>
    internal IReadOnlyList<MenuEntry> With(DraggedPart part)
    {
        ArgumentNullException.ThrowIfNull(part);

        var title = part.Part switch
        {
            MachinePart.Event => "menu.trigger-now",
            MachinePart.Alarm => "menu.set-now",
            MachinePart.Command => "menu.send-now",
            _ => null,
        };

        if (title is null)
        {
            return [];
        }

        if (LinkIn(part.Machine, out var why) is not { } place)
        {
            return [new MenuEntry(texts[title]) { Detail = texts[why] }];
        }

        // Somebody has changed it since the run began.
        if (!Has(place.Machine.Definition, part))
        {
            return [new MenuEntry(texts[title]) { Detail = texts["menu.next-run"] }];
        }

        if (!IsPlayed(part.Part == MachinePart.Command ? place.Host : place.Machine))
        {
            return [new MenuEntry(texts[title]) { Detail = texts["menu.outside"] }];
        }

        var isSet = part.Part == MachinePart.Alarm && part.Id is NumberValue alarm && AlarmsOf(place.Run, part.Machine).Contains((ulong)alarm.Number);
        var kind = part.Part switch { MachinePart.Event => "equipment.trigger-event", MachinePart.Command => "host.send-command", _ => isSet ? "equipment.clear-alarm" : "equipment.set-alarm" };
        return [Line(place, kind, part.Part, part.Id, string.Empty, texts[isSet ? "menu.clear-now" : title])];
    }

    /// <summary>Gives the line that does what a step does, or none if a step of its kind does nothing by itself.</summary>
    /// <param name="step">The step.</param>
    /// <param name="machine">The machine that it is about, or null.</param>
    internal IReadOnlyList<MenuEntry> Of(Node step, Id<Endpoint>? machine)
    {
        ArgumentNullException.ThrowIfNull(step);

        return catalog.Find(step.Type) is not { IsDeed: true } type ? []
            : machine is null ? [new MenuEntry(texts["menu.do-now"]) { Detail = texts["menu.no-machine"] }]
            : LinkIn(machine.Value, out var why) is not { } place ? [new MenuEntry(texts["menu.do-now"]) { Detail = texts[why] }]
            : [new MenuEntry(texts["menu.do-now"], () => Do(place.Run, step with { Endpoint = machine, IsDisabled = false })) { Tip = texts["menu.do-now-tip"], Category = type.Category }];
    }

    private static bool IsPlayed(Endpoint endpoint) => endpoint.Drive == EndpointDrive.Simulated;

    private static bool Has(EquipmentDefinition machine, DraggedPart part) => (part.Part, part.Id) switch
    {
        (MachinePart.Event, NumberValue id) => machine.Events.Any(item => item.Id == id.Number),
        (MachinePart.Alarm, NumberValue id) => machine.Alarms.Any(item => item.Id == id.Number),
        _ => machine.Commands.Any(item => item.Name == $"{part.Id}"),
    };

    /// <summary>Gives the alarms that are set at a machine by now.</summary>
    private static HashSet<ulong> AlarmsOf(ISimulationRun run, Id<Endpoint> machine)
    {
        HashSet<ulong> set = [];

        foreach (var change in run.Trace.Read().OfType<AlarmChanged>().Where(change => change.Machine == machine))
        {
            _ = change.IsSet ? set.Add(change.Alarm) : set.Remove(change.Alarm);
        }

        return set;
    }

    private IReadOnlyList<MenuEntry> Faults(Place place) =>
    [
        .. catalog.Types.Where(type => type is { IsDeed: true, Category: "fault" }).Select(type => new MenuEntry(
            texts[TextExtensions.NodeName(type.Key)],
            () => Do(place.Run, new Node { Id = new("by-hand"), Type = type.Key, Endpoint = place.Machine.Id }))
        {
            Detail = type.Messages,
            Tip = texts[TextExtensions.NodeSummary(type.Key)],
        }),
    ];

    private MenuEntry Line(Place place, string kind, MachinePart part, ParameterValue id, string detail, string title) => new(title, () =>
    {
        if (place.Run.Request is var request
            && ((request.Scenario is { } ran ? request.Project.FindScenario(ran) : null) ?? new Scenario { Id = new("by-hand"), Name = string.Empty }) is var scenario
            && StepOffers.DeedOf(kind, new DraggedPart(title, place.Machine.Id, part, id), request.Project, scenario) is { } deed)
        {
            Do(place.Run, deed);
        }
    })
    {
        Detail = detail,
    };

    /// <summary>Finds a machine in the run that goes on.</summary>
    private Place? LinkIn(Id<Endpoint> machine, out string why)
    {
        why = "menu.only-running";

        if (runs.Current is not { State: not RunState.Ended } run)
        {
            return null;
        }

        why = "menu.not-in-run";
        var project = run.Request.Project;

        return project.LinksFrom(run.Request.Scenario).FirstOrDefault(link => link.Equipment.Endpoint == machine) is { } link
            && project.FindEndpoint(machine) is { } found
            && project.FindEndpoint(link.Host.Endpoint) is { } host ? new Place(run, found, host) : null;
    }

    /// <summary>What goes well is in the trace and on the floor. Only what does not has to be said.</summary>
    private void Do(ISimulationRun run, Node deed)
    {
        // Between the click on the right and the one on the line another run may have begun.
        if (runs.Current == run)
        {
            _ = DoAsync();
        }

        async Task DoAsync()
        {
            if (await runs.DoAsync(deed).ConfigureAwait(false) is { Reason: { } reason })
            {
                await ui.InvokeAsync(() => notice.Say("menu.refused", ("what", texts.Deed(deed, run.Request.Project)), ("reason", texts.Of(reason)))).ConfigureAwait(false);
            }
        }
    }

    /// <summary>A machine in a run, with the host at the other end of its link.</summary>
    private sealed record Place(ISimulationRun Run, Endpoint Machine, Endpoint Host);
}
