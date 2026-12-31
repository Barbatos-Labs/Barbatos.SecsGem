// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.ObjectModel;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.Presentation.Texts;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>What a step is doing in the run that is shown.</summary>
public enum NodeActivity
{
    /// <summary>It has not run.</summary>
    None,

    /// <summary>It is running.</summary>
    Running,

    /// <summary>It is waiting for something.</summary>
    Waiting,

    /// <summary>It has run.</summary>
    Done,

    /// <summary>It is where the run failed.</summary>
    Failed,
}

/// <summary>A field of a step, as it is written on the step.</summary>
public sealed record NodeDetail(string Name, string Value);

/// <summary>A step on the canvas.</summary>
public sealed partial class NodeViewModel : CanvasItemViewModel
{
    private readonly NodeType? _type;
    private readonly IStudioTexts _texts;
    private SimulationProject _project;

    internal NodeViewModel(Node model, Scenario scenario, SimulationProject project, NodeCatalog catalog, IStudioTexts texts)
    {
        (_texts, _project) = (texts, project);
        _type = catalog.Find(model.Type);
        Model = model;
        Location = model.Position;
        Update(model, scenario, project);
    }

    /// <summary>Gets the step.</summary>
    public Node Model { get; private set; }

    /// <summary>Gets its identifier.</summary>
    public Id<Node> Id => Model.Id;

    /// <summary>Gets what it does.</summary>
    public string Title => _texts.TitleOf(Model);

    /// <summary>Gets the group of kinds that it belongs to, for its colour.</summary>
    public string Category => _type?.Category ?? "unknown";

    /// <summary>Gets the message that it is about, such as "S2F41", or nothing.</summary>
    public string Messages => _type?.Messages ?? string.Empty;

    /// <summary>Gets its explanation.</summary>
    public string Summary => _texts.Find(TextExtensions.NodeSummary(Model.Type)) ?? string.Empty;

    /// <summary>Gets what goes in.</summary>
    public ObservableCollection<PortViewModel> Inputs { get; } = [];

    /// <summary>Gets what comes out.</summary>
    public ObservableCollection<PortViewModel> Outputs { get; } = [];

    /// <summary>Gets the name of the machine it is about, or null.</summary>
    [ObservableProperty]
    public partial string? Machine { get; private set; }

    /// <summary>Gets what its fields hold.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<NodeDetail> Details { get; private set; } = [];

    /// <summary>Gets the frame that it is in, or null.</summary>
    public GroupViewModel? Frame { get; internal set; }

    /// <summary>Gets or sets what it is doing.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Layer))]
    public partial NodeActivity Activity { get; set; }

    /// <summary>Gets a value indicating whether a run comes by it, and can stand still there.</summary>
    public bool IsOnAWay => _type?.IsOnAWay ?? false;

    /// <summary>Gets a value indicating whether every run stands still before it.</summary>
    [ObservableProperty]
    public partial bool HasBreakpoint { get; internal set; }

    /// <summary>Gets a value indicating whether the run stands still before it now.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Layer))]
    public partial bool IsNext { get; internal set; }

    /// <summary>Gets how long it still waits, or how long it has waited if nobody knows the end, or null.</summary>
    [ObservableProperty]
    public partial string? Countdown { get; private set; }

    /// <summary>Gets how much of the wait is over, from 0 to 1. It is 0 if nobody knows the end.</summary>
    [ObservableProperty]
    public partial double WaitPart { get; private set; }

    /// <summary>Gets a value indicating whether somebody knows when the wait is over.</summary>
    [ObservableProperty]
    public partial bool HasEnd { get; private set; }

    /// <summary>Gets a value indicating whether the customer as whom the project is shown has something of it in another way.</summary>
    [ObservableProperty]
    public partial bool IsTheirs { get; internal set; }

    /// <summary>Gets what is wrong with it, a line for each, or null.</summary>
    [ObservableProperty]
    public partial string? Problems { get; private set; }

    /// <summary>Gets a value indicating whether one of the problems keeps it from running.</summary>
    [ObservableProperty]
    public partial bool HasError { get; private set; }

    /// <inheritdoc/>
    /// <remarks>What somebody looks at is not to be under something else.</remarks>
    public override int Layer => Activity == NodeActivity.Waiting || IsNext ? 4 : IsSelected ? 2 : 0;

    /// <summary>Gets a value indicating whether it is passed over.</summary>
    public bool IsDisabled => Model.IsDisabled;

    /// <summary>Gets what somebody has written about it.</summary>
    public string Comment => Model.Comment;

    internal IEnumerable<PortViewModel> Ports => Inputs.Concat(Outputs);

    internal override CanvasPoint Kept => Model.Position;

    /// <summary>Takes what the project has now.</summary>
    internal void Update(Node model, Scenario scenario, SimulationProject project)
    {
        var before = Model;
        (Model, _project) = (model, project);
        Location = model.Position;

        var ports = _type?.PortsOf(model) ?? PortsInUse(model, scenario);
        Match(Inputs, ports.Where(port => port.Direction == PortDirection.Input));
        Match(Outputs, ports.Where(port => port.Direction == PortDirection.Output));

        var machine = scenario.MachineOf(model) is { } id ? project.FindEndpoint(id) : null;
        Machine = machine?.Name;
        Details = Describe(machine);

        if (before != model)
        {
            OnPropertyChanged(nameof(IsDisabled));
            OnPropertyChanged(nameof(Comment));
        }
    }

    /// <summary>Shows how long it still waits.</summary>
    /// <param name="wait">The wait, or null if it does not wait.</param>
    /// <param name="now">The time on the clock of the run.</param>
    internal void Show(Wait? wait, TimeSpan now)
    {
        if (wait is not { } shown)
        {
            (Countdown, WaitPart, HasEnd) = (null, 0, false);
            return;
        }

        var gone = Positive(now - shown.Since);
        HasEnd = shown.Until is not null;

        if (shown.Until is { } until)
        {
            var whole = until - shown.Since;
            WaitPart = whole > TimeSpan.Zero ? Math.Min(1, gone / whole) : 1;
            Countdown = _texts.Fill("graph.left", ("time", _texts.Length(Positive(until - now))));
        }
        else
        {
            WaitPart = 0;
            Countdown = _texts.Fill("graph.waited", ("time", _texts.Length(gone)));
        }

        static TimeSpan Positive(TimeSpan time) => time > TimeSpan.Zero ? time : TimeSpan.Zero;
    }

    /// <summary>Takes what was found wrong with it.</summary>
    internal void Mark(IReadOnlyCollection<Issue> issues)
    {
        Problems = issues.Count == 0 ? null : string.Join('\n', issues.Select(_texts.Of));
        HasError = issues.Any(issue => issue.Severity == IssueSeverity.Error);
    }

    /// <summary>Says everything again, in another language.</summary>
    internal void Retell(Scenario scenario)
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Summary));
        Details = Describe(scenario.MachineOf(Model) is { } id ? _project.FindEndpoint(id) : null);

        foreach (var port in Ports)
        {
            port.Retell();
        }
    }

    /// <summary>A step from a newer Studio has the ports that its edges say, so that nothing of it is lost.</summary>
    private static IEnumerable<PortDefinition> PortsInUse(Node node, Scenario scenario) => scenario.Edges
        .SelectMany(edge => new[]
        {
            edge.From.Node == node.Id ? new PortDefinition(edge.From.Port, PortKind.Flow, PortDirection.Output) : null,
            edge.To.Node == node.Id ? new PortDefinition(edge.To.Port, PortKind.Flow, PortDirection.Input) : null,
        })
        .OfType<PortDefinition>()
        .Distinct();

    /// <summary>Makes the ports what they should be and leaves alone what stays, because edges end there.</summary>
    private void Match(ObservableCollection<PortViewModel> shown, IEnumerable<PortDefinition> wanted)
    {
        var place = 0;

        foreach (var definition in wanted.ToList())
        {
            var at = shown.TakeWhile(port => port.Definition != definition).Count();

            if (at == shown.Count)
            {
                shown.Insert(place, new PortViewModel(this, definition, _texts));
            }
            else if (at != place)
            {
                shown.Move(at, place);
            }

            place++;
        }

        while (shown.Count > place)
        {
            shown.RemoveAt(shown.Count - 1);
        }
    }

    private List<NodeDetail> Describe(Endpoint? machine)
    {
        var values = new ValueTexts(_texts, _project, machine);

        return
        [
            .. Model.Parameters.Select(field =>
            {
                var definition = _type?.Parameters.Find(parameter => parameter.Name == field.Name);
                return new NodeDetail(_texts.Find(TextExtensions.ParameterName(field.Name)) ?? field.Name, values.Of(definition, field.Value));
            }).Where(detail => detail.Value.Length > 0),
        ];
    }
}
