// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.ComponentModel;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Editing;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>The thread from a note to the step that it is about, from the corner of the note.</summary>
/// <param name="From">Where it begins, at the side of the note.</param>
/// <param name="To">Where it ends, at the side of the step.</param>
public sealed record NoteThread(CanvasPoint From, CanvasPoint To);

/// <summary>A note on the canvas.</summary>
public sealed partial class NoteViewModel : CanvasItemViewModel, IWrittenInPlace
{
    private readonly ProjectDesk _desk;
    private readonly Id<Scenario> _scenario;

    internal NoteViewModel(Note model, Id<Scenario> scenario, ProjectDesk desk)
    {
        (_desk, _scenario) = (desk, scenario);
        Model = model;
        Extent = new CanvasPoint(model.Width, model.Height);
        Update(model, null);
    }

    /// <summary>Gets the note.</summary>
    public Note Model { get; private set; }

    /// <summary>Gets its identifier.</summary>
    public Id<Note> Id => Model.Id;

    /// <summary>Gets what is on it.</summary>
    public string Text => Model.Text;

    /// <summary>Gets a value indicating whether nothing is on it yet.</summary>
    public bool IsBlank => Model.Text.Length == 0;

    /// <summary>Gets or sets its colour.</summary>
    public CanvasColour Colour
    {
        get => Model.Colour;
        set
        {
            if (value != Model.Colour)
            {
                _desk.Apply("edit.colour", new PutNote(_scenario, Model with { Colour = value }));
            }
        }
    }

    /// <summary>Gets how wide it is.</summary>
    [ObservableProperty]
    public partial double Width { get; private set; }

    /// <summary>Gets how high it is at least. It is higher if there is more on it.</summary>
    [ObservableProperty]
    public partial double Height { get; private set; }

    /// <summary>Gets the step that it is about, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTied))]
    public partial NodeViewModel? Step { get; private set; }

    /// <summary>Gets a value indicating whether it is about a step.</summary>
    public bool IsTied => Step is not null;

    /// <summary>Gets the thread to that step, or null if there is none or if both lie on each other.</summary>
    [ObservableProperty]
    public partial NoteThread? Thread { get; private set; }

    /// <summary>Gets a value indicating whether nothing else is selected.</summary>
    [ObservableProperty]
    public partial bool IsAlone { get; internal set; }

    /// <inheritdoc/>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Layer))]
    public partial bool IsWriting { get; private set; }

    /// <summary>Gets or sets what somebody is writing on it.</summary>
    [ObservableProperty]
    public partial string Draft { get; set; } = string.Empty;

    /// <inheritdoc/>
    public override int Layer => IsWriting || IsSelected ? 3 : 1;

    internal override CanvasPoint Kept => Model.Position;

    /// <inheritdoc/>
    public void BeginWriting()
    {
        Draft = Model.Text;
        IsWriting = true;
    }

    /// <inheritdoc/>
    public void EndWriting(bool isKept)
    {
        if (!IsWriting)
        {
            return;
        }

        IsWriting = false;

        var text = Written(Draft);

        if (isKept && text != Model.Text)
        {
            _desk.Apply("edit.note", new PutNote(_scenario, Model with { Text = text }));
        }
    }

    /// <summary>Shows it in another size, while somebody drags its corner.</summary>
    public void Resize(double width, double height)
    {
        (Width, Height) = (Side(width), Side(height));
        static double Side(double wanted) => Math.Clamp(Math.Round(wanted / 10) * 10, Note.SmallestSide, Note.LargestSide);
    }

    /// <summary>Tells the project how large it is now.</summary>
    public void EndResize()
    {
        if (Width != Model.Width || Height != Model.Height)
        {
            _desk.Apply("edit.note-size", new PutNote(_scenario, Model with { Width = Width, Height = Height }));
        }
    }

    /// <summary>Gives what a note can have of a text: one from another program may have signs in it that are no letters.</summary>
    internal static string Written(string? text)
    {
        var letters = (text ?? string.Empty).ReplaceLineEndings("\n").Where(letter => !char.IsControl(letter) || letter is '\n' or '\t');
        return new string([.. letters.Take(Note.MostLetters)]);
    }

    internal void Update(Note model, NodeViewModel? step)
    {
        var before = Model;
        Model = model;
        Tie(step);
        Location = model.Position;
        (Width, Height) = (model.Width, model.Height);

        if (before != model)
        {
            OnPropertyChanged(nameof(Text));
            OnPropertyChanged(nameof(IsBlank));
            OnPropertyChanged(nameof(Colour));
        }

        Draw();
    }

    internal void Release()
    {
        // It is gone, and what somebody was writing on it with it. The field that is taken away would write it anew.
        IsWriting = false;
        Tie(null);
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);

        if (e.PropertyName is nameof(Location) or nameof(Extent))
        {
            Draw();
        }
    }

    private void Tie(NodeViewModel? step)
    {
        if (Step != step)
        {
            Step?.PropertyChanged -= OnStepChanged;
            Step = step;
            Step?.PropertyChanged += OnStepChanged;
        }
    }

    private void OnStepChanged(object? sender, PropertyChangedEventArgs e)
    {
        // It goes where its step goes. If it is selected as well, the hand that drags the one drags the other.
        if (e.PropertyName == nameof(Location) && Step is { } step && !IsSelected)
        {
            Location = Model.Position.Moved(step.Kept, step.Location);
        }

        if (e.PropertyName is nameof(Location) or nameof(Extent))
        {
            Draw();
        }
    }

    private void Draw()
    {
        if (Step is not { } step)
        {
            Thread = null;
            return;
        }

        var there = step.Area.NearestTo(Area.Middle);
        var here = Area.NearestTo(there);
        Thread = here == there ? null : new NoteThread(new CanvasPoint(here.X - Location.X, here.Y - Location.Y), new CanvasPoint(there.X - Location.X, there.Y - Location.Y));
    }
}
