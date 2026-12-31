// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Domain.Graph;

/// <summary>Where something is on the canvas of a graph.</summary>
public readonly record struct CanvasPoint
{
    /// <summary>Makes one.</summary>
    /// <exception cref="ArgumentOutOfRangeException">One of them is not a number that can be drawn or saved.</exception>
    public CanvasPoint(double x, double y)
    {
        X = Finite.Checked(x);
        Y = Finite.Checked(y);
    }

    /// <summary>Gets how far to the right.</summary>
    public double X { get; }

    /// <summary>Gets how far down.</summary>
    public double Y { get; }
}

/// <summary>One step of a scenario, or one value that a step uses.</summary>
public sealed record Node
{
    /// <summary>Gets what names it in its scenario.</summary>
    public required Id<Node> Id { get; init; }

    /// <summary>Gets what it does, as the catalogue of nodes calls it.</summary>
    /// <remarks>
    /// A text and not a type: a project may have been made by a Studio that knows more kinds than this one,
    /// and it has to open, be shown and be saved with that node in it.
    /// </remarks>
    public required string Type { get; init; }

    /// <summary>Gets which version of that type it was made with.</summary>
    public int TypeVersion { get; init; } = 1;

    /// <summary>Gets the machine it is about, if it was set here and not through a port.</summary>
    /// <remarks>
    /// Always the machine, for what a host does as well. A machine has one link, so it says which link is
    /// meant, where a host may have fifty.
    /// </remarks>
    public Id<Endpoint>? Endpoint { get; init; }

    /// <summary>Gets what somebody wrote into its fields. Each field is there once at the most.</summary>
    public ValueList<Field> Parameters { get; init => field = GroupValue.Named(value); } = [];

    /// <summary>Gets a value indicating whether the scenario goes past it as if it were not there.</summary>
    public bool IsDisabled { get; init; }

    /// <summary>Gets what somebody wrote beside it.</summary>
    public string Comment { get; init; } = string.Empty;

    /// <summary>Gets where it is on the canvas.</summary>
    public CanvasPoint Position { get; init; }

    /// <summary>Gets what is in a field, or nothing.</summary>
    public ParameterValue? this[string parameter] => Parameters.Find(field => field.Name == parameter)?.Value;

    /// <summary>Gives the node with something else in a field, or with nothing in it.</summary>
    /// <param name="parameter">The name of the field.</param>
    /// <param name="value">What is in it then, or null for nothing.</param>
    public Node With(string parameter, ParameterValue? value) => this with
    {
        Parameters = value is null ? Parameters.RemoveAll(field => field.Name == parameter)
            : this[parameter] is null ? Parameters.Add(new Field(parameter, value))
            : Parameters.Map(field => field.Name == parameter ? new Field(parameter, value) : field),
    };
}

/// <summary>A port of a node.</summary>
/// <param name="Node">The node.</param>
/// <param name="Port">The name of the port on it.</param>
public readonly record struct PortRef(Id<Node> Node, string Port)
{
    /// <inheritdoc/>
    public override string ToString() => $"{Node}.{Port}";
}

/// <summary>What joins an output to an input.</summary>
/// <param name="From">The output.</param>
/// <param name="To">The input.</param>
public sealed record Edge(PortRef From, PortRef To)
{
    /// <summary>Asks whether a node is at one of its ends.</summary>
    public bool Touches(Id<Node> node) => From.Node == node || To.Node == node;

    /// <inheritdoc/>
    public override string ToString() => $"{From} > {To}";
}

/// <summary>Some nodes that belong together, with a title over them.</summary>
public sealed record NodeGroup
{
    /// <summary>Gets what names it in its scenario.</summary>
    public required Id<NodeGroup> Id { get; init; }

    /// <summary>Gets its title.</summary>
    public required string Title { get; init; }

    /// <summary>Gets the nodes in it.</summary>
    public ValueList<Id<Node>> Nodes { get; init; } = [];

    /// <summary>Gets its colour.</summary>
    public CanvasColour Colour { get; init; }

    /// <summary>Gets a value indicating whether only its title is shown, in the place of all that is in it.</summary>
    public bool IsCollapsed { get; init; }
}

/// <summary>A value that a scenario keeps under a name while it runs.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Value">What it is at the beginning.</param>
public sealed record ScenarioVariable(string Name, ParameterValue Value);
