// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Presentation.Finding;

/// <summary>Something that somebody can look for, and what happens if that is it.</summary>
/// <param name="What">What it is: a step, a machine, something to do.</param>
/// <param name="Title">What it is called.</param>
/// <param name="Do">Goes there, or does it.</param>
public sealed record Found(string What, string Title, Action Do)
{
    /// <summary>Gets what tells it from others of that name: the scenario of a step, the machine and the number of an event.</summary>
    public string Detail { get; init; } = string.Empty;

    /// <summary>Gets the number that is as good as its name, such as "CEID 102", or nothing.</summary>
    public string Number { get; init; } = string.Empty;

    /// <summary>Gets the key that does the same, or nothing.</summary>
    public string Keys { get; init; } = string.Empty;

    /// <summary>Gets the group of kinds of steps that it has the colour of, or null.</summary>
    public string? Category { get; init; }

    /// <summary>Gets words by which somebody finds it, though the line does not show them.</summary>
    public string Also { get; init; } = string.Empty;

    /// <summary>Gets what it is in the project, or null. It is the same after a change.</summary>
    public object? Target { get; init; }
}

/// <summary>Knows a part of what somebody can look for.</summary>
public interface IFindSource
{
    /// <summary>Gives all of it, as it is now, in the order in which somebody reads it.</summary>
    IEnumerable<Found> All();
}
