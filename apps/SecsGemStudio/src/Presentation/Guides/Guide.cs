// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Presentation.Guides;

/// <summary>A page of the window that a guide speaks of.</summary>
public enum GuidePage
{
    /// <summary>The project, with its machines and scenarios.</summary>
    Project,

    /// <summary>The kinds of steps there are.</summary>
    Steps,

    /// <summary>The drawing.</summary>
    Scenario,

    /// <summary>What happened.</summary>
    Trace,
}

/// <summary>Something that a guide asks somebody to do, or to look at.</summary>
/// <param name="Key">What it is called in the keys of its texts.</param>
public sealed record GuideStep(string Key)
{
    /// <summary>Gets what says that it is done, or null if there is only something to read.</summary>
    public Func<GuideFacts, bool>? IsDone { get; init; }

    /// <summary>Gets the page that it is about, or null.</summary>
    public GuidePage? Page { get; init; }

    /// <summary>Gets what it is about, or null.</summary>
    public Selected? Shows { get; init; }
}

/// <summary>What somebody does with a sample to learn Studio, one thing after the other.</summary>
/// <param name="Key">What it is called in the keys of its texts. The sample has the same.</param>
/// <param name="Steps">What to do.</param>
public sealed record Guide(string Key, params ValueList<GuideStep> Steps);

/// <summary>What Studio knows about what somebody has done.</summary>
/// <param name="State">The project as it is shown.</param>
/// <param name="Run">The last run, or null.</param>
/// <param name="HasPassed">Whether it passed, or null while it goes on.</param>
/// <param name="IsPaused">Whether it stands still.</param>
/// <param name="Line">The line of the trace that is selected, or null.</param>
public sealed record GuideFacts(ProjectState State, ISimulationRun? Run, bool? HasPassed, bool IsPaused, TraceEvent? Line)
{
    /// <summary>Gets a value indicating whether what was run is what is shown, with nothing changed since.</summary>
    public bool IsOfNow => Run is not null && Run.Request.Project.Equals(State.Project);

    /// <summary>Asks whether a scenario was the last to run, and passed.</summary>
    public bool Passed(string scenario) => HasPassed == true && Run?.Request.Scenario.Value == scenario;

    /// <summary>Asks whether a scenario was the last to run, and failed.</summary>
    public bool Failed(string scenario) => HasPassed == false && Run?.Request.Scenario.Value == scenario;

    /// <summary>Finds a step, as it is shown now.</summary>
    public Node? Node(string scenario, string node) => State.Project.FindScenario(new(scenario))?.FindNode(new(node));
}
