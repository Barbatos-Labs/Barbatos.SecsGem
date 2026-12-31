// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Presentation.Dragging;

/// <summary>A line of a list that somebody can take and drag.</summary>
public interface IDraggable
{
    /// <summary>Gets what somebody has in the hand then, or null if it is nothing for now.</summary>
    Dragged? Dragged { get; }
}

/// <summary>What somebody drags. Wherever it is let go, that place decides what becomes of it.</summary>
/// <param name="Title">What the label beside the pointer calls it.</param>
public abstract record Dragged(string Title);

/// <summary>A kind of step.</summary>
/// <param name="Title">What the label beside the pointer calls it.</param>
/// <param name="Type">The kind.</param>
public sealed record DraggedType(string Title, NodeType Type) : Dragged(Title);

/// <summary>A message: one that a standard has, or one that has gone over a link.</summary>
/// <param name="Title">What the label beside the pointer calls it.</param>
/// <param name="Stream">Its stream.</param>
/// <param name="Function">Its function.</param>
/// <param name="Sender">Who sends it.</param>
/// <param name="Sml">What is in it, or null for the example that there is for each.</param>
public sealed record DraggedMessage(string Title, byte Stream, byte Function, MessageSender Sender, string? Sml = null) : Dragged(Title)
{
    /// <summary>Gets the short name, such as "S2F41".</summary>
    public string Key => $"S{Stream}F{Function}";

    /// <summary>Gets a value indicating whether it begins an exchange and does not answer one.</summary>
    public bool IsPrimary => Function % 2 == 1;

    /// <summary>Gets the machine at the link that it went over, or null.</summary>
    public Id<Endpoint>? Machine { get; init; }

    /// <summary>Gets the event, the alarm or the command that it was about, or null.</summary>
    public ParameterValue? Subject { get; init; }
}

/// <summary>A message that the project keeps.</summary>
/// <param name="Title">What the label beside the pointer calls it.</param>
/// <param name="Template">Its name.</param>
public sealed record DraggedTemplate(string Title, Id<MessageTemplate> Template) : Dragged(Title);

/// <summary>A scenario.</summary>
/// <param name="Title">What the label beside the pointer calls it.</param>
/// <param name="Scenario">Which one.</param>
public sealed record DraggedScenario(string Title, Id<Scenario> Scenario) : Dragged(Title);

/// <summary>A machine.</summary>
/// <param name="Title">What the label beside the pointer calls it.</param>
/// <param name="Machine">Which one.</param>
public sealed record DraggedMachine(string Title, Id<Endpoint> Machine) : Dragged(Title);

/// <summary>A link between a host and a machine.</summary>
/// <param name="Title">What the label beside the pointer calls it.</param>
/// <param name="Link">Which one.</param>
public sealed record DraggedLink(string Title, Id<Link> Link) : Dragged(Title);

/// <summary>What a machine can have several of.</summary>
public enum MachinePart
{
    /// <summary>A variable, by its VID.</summary>
    Variable,

    /// <summary>A constant, by its ECID.</summary>
    Constant,

    /// <summary>An event, by its CEID.</summary>
    Event,

    /// <summary>A report, by its RPTID.</summary>
    Report,

    /// <summary>An alarm, by its ALID.</summary>
    Alarm,

    /// <summary>A command, by its name.</summary>
    Command,
}

/// <summary>Something that a machine has: an event, a command and so on.</summary>
/// <param name="Title">What the label beside the pointer calls it.</param>
/// <param name="Machine">The machine.</param>
/// <param name="Part">What it is.</param>
/// <param name="Id">The number of it, or the name of a command.</param>
public sealed record DraggedPart(string Title, Id<Endpoint> Machine, MachinePart Part, ParameterValue Id) : Dragged(Title);

/// <summary>A note that nobody has written yet.</summary>
/// <param name="Title">What the label beside the pointer calls it.</param>
public sealed record DraggedNote(string Title) : Dragged(Title);
