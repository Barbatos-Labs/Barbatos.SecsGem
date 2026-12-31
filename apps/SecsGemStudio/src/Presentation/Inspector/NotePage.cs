// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Editing;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Presentation.Texts;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Barbatos.SecsGemStudio.Presentation.Inspector;

/// <summary>A step in a list to choose from.</summary>
/// <param name="Node">The step, or null for none.</param>
/// <param name="Name">What the list calls it.</param>
public sealed record StepChoice(Id<Node>? Node, string Name)
{
    /// <inheritdoc/>
    public override string ToString() => Name;

    /// <summary>Gives the steps of a scenario. Two with the same title are told apart by what the file calls them.</summary>
    internal static IEnumerable<StepChoice> Of(Scenario scenario, IStudioTexts texts)
    {
        var titles = scenario.Nodes.CountBy(texts.TitleOf).ToDictionary();

        return scenario.Nodes
            .Select(node => (node.Id, Title: texts.TitleOf(node)))
            .Select(node => new StepChoice(node.Id, titles[node.Title] > 1 ? $"{node.Title} ({node.Id})" : node.Title));
    }
}

/// <summary>A note: what is on it, its colour, and the step that it is about.</summary>
public sealed partial class NotePage(Id<Scenario> scenario, Id<Note> id, ProjectDesk desk, IStudioTexts texts) : InspectorPage
{
    private Note? _note;
    private Scenario? _home;
    private bool _isShowing;

    /// <summary>Gets or sets what is on it.</summary>
    [ObservableProperty]
    public partial string Text { get; set; } = string.Empty;

    /// <summary>Gets or sets its colour.</summary>
    [ObservableProperty]
    public partial CanvasColour Colour { get; set; }

    /// <summary>Gets the steps that it can be about.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<StepChoice> Steps { get; private set; } = [];

    /// <summary>Gets or sets the step that it is about.</summary>
    [ObservableProperty]
    public partial StepChoice? Step { get; set; }

    internal override bool Refresh(SimulationProject project)
    {
        _home = project.FindScenario(scenario);
        _note = _home?.Notes.Find(note => note.Id == id);

        if (_home is null || _note is null)
        {
            return false;
        }

        _isShowing = true;
        (Text, Colour) = (_note.Text, _note.Colour);
        List<StepChoice> steps = [new StepChoice(null, texts["inspector.note-free"]), .. StepChoice.Of(_home, texts)];

        // A list that is given anew closes, also if it is the same.
        if (!steps.SequenceEqual(Steps))
        {
            Steps = steps;
        }

        Step = Steps.FirstOrDefault(step => step.Node == _note.Node);
        _isShowing = false;
        return true;
    }

    internal override void Retell()
    {
        if (desk.Project is { } project)
        {
            Refresh(project);
        }
    }

    partial void OnTextChanged(string value) => Put("edit.note", note => note with { Text = NoteViewModel.Written(value) });

    partial void OnColourChanged(CanvasColour value) => Put("edit.colour", note => note with { Colour = value });

    partial void OnStepChanged(StepChoice? value)
    {
        if (value is not null)
        {
            Put(value.Node is null ? "edit.untie" : "edit.tie", note => note with { Node = value.Node });
        }
    }

    [RelayCommand]
    private void Remove() => desk.Apply("edit.remove-notes", new RemoveNote(scenario, id));

    private void Put(string label, Func<Note, Note> change)
    {
        if (!_isShowing && _note is { } note && change(note) is var changed && changed != note && !desk.Apply(label, new PutNote(scenario, changed)))
        {
            Retell();
        }
    }
}
