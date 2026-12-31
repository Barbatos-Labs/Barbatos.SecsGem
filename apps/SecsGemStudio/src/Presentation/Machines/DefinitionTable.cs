// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.ObjectModel;
using System.ComponentModel;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Presentation.Dragging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Barbatos.SecsGemStudio.Presentation.Machines;

/// <summary>A row of what a machine has.</summary>
public abstract partial class DefinitionRow : ObservableObject, IDraggable
{
    /// <summary>Gets or sets a value indicating whether somebody holds something over it that it would take.</summary>
    [ObservableProperty]
    public partial bool IsAimedAt { get; set; }

    /// <inheritdoc/>
    public Dragged? Dragged => Source?.Invoke(this);

    /// <summary>Gets or sets what says whose it is, and with that what somebody has in the hand who drags it.</summary>
    internal Func<DefinitionRow, Dragged?>? Source { get; set; }

    /// <summary>Gets a value indicating whether the row does not say what it has to yet.</summary>
    [ObservableProperty]
    public partial bool IsWrong { get; internal set; }

    /// <summary>Reads a list of numbers with commas between them.</summary>
    private protected static bool TryNumbers(string text, out ValueList<uint> numbers)
    {
        List<uint> read = [];
        numbers = [];

        foreach (var part in text.Split([',', ' ', ';'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (!uint.TryParse(part, out var number))
            {
                return false;
            }

            read.Add(number);
        }

        numbers = [.. read];
        return true;
    }
}

/// <summary>A row that reads what it says as something of the domain.</summary>
/// <typeparam name="TModel">What that is.</typeparam>
public abstract class DefinitionRow<TModel> : DefinitionRow
    where TModel : class
{
    /// <summary>Reads the row, or gives null if it does not say enough.</summary>
    internal abstract TModel? Read();
}

/// <summary>A table of what a machine has.</summary>
public abstract partial class DefinitionTable : ObservableObject
{
    private protected DefinitionTable()
    {
    }

    /// <summary>Gets the rows.</summary>
    public ObservableCollection<DefinitionRow> Rows { get; } = [];

    /// <summary>Gets or sets the row that is selected.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveCommand))]
    public partial DefinitionRow? Selected { get; set; }

    private bool CanRemove => Selected is not null;

    /// <summary>Says what happens if somebody lets go of something over a row, or beside all of them.</summary>
    /// <param name="what">What is dragged.</param>
    /// <param name="row">The row, or null.</param>
    public abstract DropAim Aim(Dragged what, DefinitionRow? row);

    private protected abstract void OnAdd();

    private protected abstract void OnRemove(DefinitionRow row);

    /// <summary>Puts one more behind the others that is like a row, but for its number.</summary>
    public abstract void Duplicate(DefinitionRow row);

    [RelayCommand]
    private void Add() => OnAdd();

    [RelayCommand(CanExecute = nameof(CanRemove))]
    private void Remove()
    {
        if (Selected is { } row)
        {
            OnRemove(row);
        }
    }

    /// <summary>Takes a row away.</summary>
    public void Remove(DefinitionRow row) => OnRemove(row);
}

/// <summary>A table of one kind of thing that a machine has.</summary>
/// <typeparam name="TModel">What that is.</typeparam>
/// <param name="make">Makes a row of it, or a new one that comes after the others.</param>
/// <param name="put">Puts all of them into the project.</param>
/// <param name="drag">Gives what somebody has in the hand who drags one of them.</param>
/// <param name="aim">Says what happens if something is let go over one of them, or beside all.</param>
/// <param name="number">Gives one of them the number that another has.</param>
internal sealed class DefinitionTable<TModel>(
    Func<TModel?, IReadOnlyList<TModel>, DefinitionRow<TModel>> make,
    Action<ValueList<TModel>> put,
    Func<TModel, Dragged?> drag,
    Func<Dragged, DefinitionRow?, DropAim> aim,
    Func<TModel, TModel, TModel> number) : DefinitionTable
    where TModel : class
{
    private bool _isShowing;

    /// <summary>Shows what the project has. Rows that say the same stay, and with them the place where somebody types.</summary>
    public void Show(ValueList<TModel> items)
    {
        if (Read(out var read) && read == items)
        {
            return;
        }

        _isShowing = true;

        foreach (var row in Rows)
        {
            row.PropertyChanged -= OnRowChanged;
        }

        Rows.Clear();

        foreach (var item in items)
        {
            Append(make(item, items));
        }

        _isShowing = false;
    }

    /// <inheritdoc/>
    public override DropAim Aim(Dragged what, DefinitionRow? row) => aim(what, row);

    /// <inheritdoc/>
    public override void Duplicate(DefinitionRow row)
    {
        if ((row as DefinitionRow<TModel>)?.Read() is { } model)
        {
            Add(empty => number(model, empty));
        }
    }

    /// <summary>Puts one more behind the others.</summary>
    /// <param name="change">Says what is different from an empty one, or null for nothing.</param>
    public void Add(Func<TModel, TModel>? change)
    {
        Read(out var read);
        var row = make(null, read);

        if (change is not null && row.Read() is { } empty)
        {
            row = make(change(empty), read);
        }

        Append(row);
        Selected = row;
        Put();
    }

    private protected override void OnAdd() => Add(null);

    private protected override void OnRemove(DefinitionRow row)
    {
        row.PropertyChanged -= OnRowChanged;
        Rows.Remove(row);
        Put();
    }

    private void Append(DefinitionRow row)
    {
        row.PropertyChanged += OnRowChanged;
        row.Source = own => (own as DefinitionRow<TModel>)?.Read() is { } model ? drag(model) : null;
        Rows.Add(row);
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(DefinitionRow.IsWrong) or nameof(DefinitionRow.IsAimedAt)))
        {
            Put();
        }
    }

    private bool Read(out ValueList<TModel> items)
    {
        List<TModel> read = [];

        foreach (var row in Rows.Cast<DefinitionRow<TModel>>())
        {
            var item = row.Read();
            row.IsWrong = item is null;

            if (item is not null)
            {
                read.Add(item);
            }
        }

        items = [.. read];
        return read.Count == Rows.Count;
    }

    private void Put()
    {
        if (!_isShowing && Read(out var items))
        {
            put(items);
        }
    }
}
