// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Domain.Graph;
using CommunityToolkit.Mvvm.Input;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <content>What somebody does without the mouse, and with one move of it for several things at once.</content>
public sealed partial class ScenarioGraphViewModel
{
    // How far a key has moved what is selected, or null while none does.
    private CanvasPoint? _nudged;

    // The lines that somebody goes over with a knife, or null while nobody does.
    private List<EdgeViewModel>? _cut;

    /// <summary>Gets a value indicating whether the project has another scenario than the one that is shown.</summary>
    public bool HasSeveral => _desk.Project is { Scenarios.Count: > 1 };

    /// <summary>Gets a value indicating whether what is selected has something to write on.</summary>
    public bool CanWrite => SelectedFrame is not null || Items.Where(item => item.IsSelected).Take(2).ToList() is [NoteViewModel];

    /// <summary>Moves what is selected a little.</summary>
    /// <remarks>The project hears of it from <see cref="EndNudge"/>, so that a key which somebody holds down is one change and one Undo.</remarks>
    /// <returns>Whether there was anything to move.</returns>
    public bool Nudge(double x, double y)
    {
        if (_nudged is null)
        {
            if (SelectedFrame is { } frame)
            {
                BeginCarry(frame);
            }
            else if (!Items.Any(item => item.IsSelected))
            {
                return false;
            }
        }

        var by = new CanvasPoint((_nudged?.X ?? 0) + x, (_nudged?.Y ?? 0) + y);
        _nudged = by;

        if (_carriedFrame is not null)
        {
            Carry(by.X, by.Y);
        }
        else
        {
            foreach (var item in Items.Where(item => item.IsSelected))
            {
                item.Location = new CanvasPoint(item.Kept.X + by.X, item.Kept.Y + by.Y);
            }
        }

        return true;
    }

    /// <summary>Tells the project where everything is that a key has moved.</summary>
    public void EndNudge()
    {
        if (_nudged is null)
        {
            return;
        }

        _nudged = null;

        if (_carriedFrame is not null)
        {
            EndCarry();
        }
        else
        {
            KeepPlaces();
        }
    }

    /// <summary>Selects the step that is nearest on one side of the one that is selected, or the first if none is.</summary>
    /// <param name="x">1 for the right, -1 for the left, or 0.</param>
    /// <param name="y">1 for below, -1 for above, or 0.</param>
    public void Go(int x, int y)
    {
        if (Scenario is not { } scenario)
        {
            return;
        }

        var steps = Nodes.Where(node => !node.IsHidden).ToList();

        // What is beside counts twice: the step in the same row is meant, and not one that is nearer but in another.
        var next = SelectedNodes.FirstOrDefault() is { } from
            ? steps
                .Select(node => (Node: node, Way: (node.Area.Middle.X - from.Area.Middle.X, node.Area.Middle.Y - from.Area.Middle.Y)))
                .Select(pair => (pair.Node, Along: (pair.Way.Item1 * x) + (pair.Way.Item2 * y), Aside: Math.Abs((pair.Way.Item1 * y) + (pair.Way.Item2 * x))))
                .Where(pair => pair.Node != from && pair.Along > pair.Aside / 2)
                .OrderBy(pair => pair.Along + (2 * pair.Aside))
                .Select(pair => pair.Node)
                .FirstOrDefault()
            : steps.OrderBy(node => node.Location.X).ThenBy(node => node.Location.Y).FirstOrDefault();

        if (next is not null)
        {
            Show(scenario.Id, next.Id);
        }
    }

    /// <summary>Shows what is selected, if it is out of sight.</summary>
    public void ShowSelected()
    {
        if ((SelectedFrame is { } frame ? frame.Nodes.FirstOrDefault() : Items.FirstOrDefault(item => item.IsSelected)) is { } item)
        {
            ShowPlace?.Invoke(this, new ShowPlaceEventArgs(item));
        }
    }

    /// <summary>Tells the project where everything is that was pushed aside.</summary>
    public void EndPush()
    {
        // Of what is folded up nobody sees where it is. It goes as a whole or not at all.
        foreach (var node in Groups.Where(frame => frame.IsCollapsed && !frame.Nodes.All(IsElsewhere)).SelectMany(frame => frame.Nodes))
        {
            node.Location = node.Kept;
        }

        KeepPlaces("edit.push");

        static bool IsElsewhere(NodeViewModel node) => node.Location != node.Kept;
    }

    /// <summary>Asks which step comes after the one that is selected, or which one goes into the free room.</summary>
    [RelayCommand]
    private void AskNext()
    {
        if (SelectedNodes.Take(2).ToList() is [var step] && PastOf(step) is not null)
        {
            AskBehind(step);
        }
        else
        {
            Ask(FreeRoom);
        }
    }

    /// <summary>Puts a note at the step that is selected, or into the free room.</summary>
    [RelayCommand]
    private void NoteNext() => AddNote(FreeRoom, SelectedNodes.Take(2).ToList() is [var step] ? step : null);

    [RelayCommand]
    private void NextScenario() => Turn(1);

    [RelayCommand]
    private void ScenarioBefore() => Turn(-1);

    /// <summary>Begins to take lines away, all with one move of the mouse.</summary>
    [RelayCommand]
    private void BeginCut() => _cut = [];

    /// <summary>Takes away the lines that were cut meanwhile. It is one change, and one Undo.</summary>
    [RelayCommand]
    private void EndCut()
    {
        var lines = _cut ?? [];
        _cut = null;
        Remove(lines);
    }

    private void Remove(IReadOnlyCollection<EdgeViewModel> lines)
    {
        if (Scenario is { } scenario && lines.Count > 0)
        {
            _desk.Apply("edit.disconnect", [.. lines.Select(line => new Disconnect(scenario.Id, line.Model))]);
        }
    }

    private void Turn(int by)
    {
        if (HasSeveral && _desk.Project is { Scenarios: var all } && Scenario is { } scenario)
        {
            var at = all.TakeWhile(other => other.Id != scenario.Id).Count();
            _selection.Select(new SelectedScenario(all[(at + by + all.Count) % all.Count].Id));
        }
    }
}
