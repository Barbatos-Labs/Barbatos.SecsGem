// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.ObjectModel;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Dragging;
using Barbatos.SecsGemStudio.Presentation.Editing;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Presentation.Texts;
using Barbatos.SecsGemStudio.Simulation;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Barbatos.SecsGemStudio.Presentation.Messages;

/// <summary>A message of the standards, and who sends it.</summary>
public sealed record MessageRow(MessageInfo Message, string Sender) : IDraggable
{
    /// <inheritdoc/>
    public Dragged Dragged => new DraggedMessage($"{Key} {Name}", Message.Stream, Message.Function, Message.Sender);

    /// <summary>Gets the short name, such as "S2F41".</summary>
    public string Key => Message.Key;

    /// <summary>Gets what the standard calls it.</summary>
    public string Name => Message.Name;
}

/// <summary>A message that the project keeps.</summary>
/// <param name="Name">What the project calls it.</param>
public sealed record KeptRow(string Name) : IDraggable
{
    /// <inheritdoc/>
    public Dragged Dragged => new DraggedTemplate(Name, new Id<MessageTemplate>(Name));
}

/// <summary>The messages of the standards, and those that the project keeps.</summary>
public sealed partial class MessagesViewModel : ObservableObject, IDisposable
{
    private readonly IMessageCatalogue _catalogue;
    private readonly NodeCatalog _nodes;
    private readonly ProjectDesk _desk;
    private readonly ScenarioGraphViewModel _graph;
    private readonly IStudioTexts _texts;
    private bool _isShowing;

    /// <summary>Makes it.</summary>
    public MessagesViewModel(IMessageCatalogue catalogue, NodeCatalog nodes, ProjectDesk desk, ScenarioGraphViewModel graph, IStudioTexts texts)
    {
        (_catalogue, _nodes, _desk, _graph, _texts) = (catalogue, nodes, desk, graph, texts);
        _texts.Changed += OnLanguageChanged;
        _desk.Changed += OnDeskChanged;
        Fill();
        FillKept();
    }

    /// <summary>Gets what fits the search.</summary>
    public ObservableCollection<MessageRow> Rows { get; } = [];

    /// <summary>Gets the messages that the project keeps.</summary>
    public ObservableCollection<KeptRow> Kept { get; } = [];

    /// <summary>Gets or sets what somebody looks for: "S6F11", "s6", or a part of the name.</summary>
    [ObservableProperty]
    public partial string Search { get; set; } = string.Empty;

    /// <summary>Gets or sets the message that is selected.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddToScenarioCommand), nameof(KeepCommand))]
    public partial MessageRow? Selected { get; set; }

    /// <summary>Gets or sets the name of the message of the project that is selected.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveKeptCommand))]
    public partial string? SelectedKept { get; set; }

    /// <summary>Gets or sets the message in SML: a sample of the standard's, or what the project keeps.</summary>
    [ObservableProperty]
    public partial string Sml { get; set; } = string.Empty;

    /// <summary>Gets a value indicating whether the text is one that the project keeps, and can be changed.</summary>
    [ObservableProperty]
    public partial bool IsKept { get; private set; }

    private bool HasSelected => Selected is not null;

    private bool HasKept => SelectedKept is not null;

    /// <inheritdoc/>
    public void Dispose()
    {
        _texts.Changed -= OnLanguageChanged;
        _desk.Changed -= OnDeskChanged;
    }

    /// <summary>Adds a step that sends it, or that answers with it.</summary>
    [RelayCommand(CanExecute = nameof(HasSelected))]
    private void AddToScenario()
    {
        if (Selected is not { Message: var message })
        {
            return;
        }

        var from = message.Sender == MessageSender.Equipment ? "equipment" : "host";
        var type = _nodes.Find(message.IsPrimary ? "message.send" : "message.reply")!;
        ValueList<Field> fields = message.IsPrimary ? [new Field("from", from), new Field("sml", Sml)] : [new Field("sml", Sml)];
        _graph.AddNext(type, fields);
    }

    /// <summary>Keeps it in the project under a name.</summary>
    [RelayCommand(CanExecute = nameof(HasSelected))]
    private void Keep()
    {
        if (Selected is { } row && _desk.Project is { } project)
        {
            var id = ProjectDesk.NextId<MessageTemplate>(row.Key, id => project.FindMessage(id) is not null);

            if (_desk.Apply("edit.keep-message", new PutMessage(new MessageTemplate { Id = id, Sml = Sml })))
            {
                SelectedKept = id.Value;
            }
        }
    }

    [RelayCommand(CanExecute = nameof(HasKept))]
    private void RemoveKept()
    {
        if (Id<MessageTemplate>.TryParse(SelectedKept, out var id))
        {
            _desk.Apply("edit.remove-message", new RemoveMessage(id));
        }
    }

    partial void OnSearchChanged(string value) => Fill();

    partial void OnSelectedChanged(MessageRow? value)
    {
        if (value is not null)
        {
            SelectedKept = null;
            Show(_catalogue.Sample(value.Message), isKept: false);
        }
    }

    partial void OnSelectedKeptChanged(string? value)
    {
        if (value is not null)
        {
            Selected = null;
            ShowKept();
        }
    }

    partial void OnSmlChanged(string value)
    {
        if (!_isShowing && IsKept && Id<MessageTemplate>.TryParse(SelectedKept, out var id))
        {
            _desk.Apply("edit.message", new PutMessage(new MessageTemplate { Id = id, Sml = value }));
        }
    }

    private void OnLanguageChanged(object? sender, EventArgs e) => Fill();

    private void OnDeskChanged(object? sender, EventArgs e) => FillKept();

    private void Fill()
    {
        var selected = Selected?.Message;
        Rows.Clear();

        foreach (var message in _catalogue.Messages)
        {
            var row = new MessageRow(message, _texts[$"sender.{message.Sender}"]);

            if (Folding.Matches(Search, row.Key, row.Name))
            {
                Rows.Add(row);
            }
        }

        Selected = Rows.FirstOrDefault(row => row.Message == selected);
    }

    private void FillKept()
    {
        var names = _desk.Project?.Messages.Select(message => message.Id.Value).ToList() ?? [];

        if (!names.SequenceEqual(Kept.Select(row => row.Name)))
        {
            var selected = SelectedKept;
            Kept.Clear();
            names.ForEach(name => Kept.Add(new KeptRow(name)));
            SelectedKept = names.Contains(selected!) ? selected : null;
        }

        ShowKept();
    }

    private void ShowKept()
    {
        if (Id<MessageTemplate>.TryParse(SelectedKept, out var id) && _desk.Project?.FindMessage(id) is { } message)
        {
            Show(message.Sml, isKept: true);
        }
        else if (IsKept)
        {
            Show(string.Empty, isKept: false);
        }
    }

    private void Show(string sml, bool isKept)
    {
        _isShowing = true;
        (Sml, IsKept) = (sml, isKept);
        _isShowing = false;
    }
}
