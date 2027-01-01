// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Diagnostics.CodeAnalysis;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Customers;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Running;

/// <summary>What became of a wish to run something.</summary>
/// <param name="Run">The run, or nothing.</param>
/// <param name="Refusals">Why there is none.</param>
public sealed record RunStart(ISimulationRun? Run, ValueList<Issue> Refusals)
{
    /// <summary>Gets a value indicating whether it runs.</summary>
    [MemberNotNullWhen(true, nameof(Run))]
    public bool IsStarted => Run is not null;
}

/// <summary>Runs the scenarios of the open project, one at a time.</summary>
/// <remarks>
/// The window and an agent both come here, so neither can start a second one beside the other's. Any thread
/// may call it.
/// </remarks>
public interface IRunControl
{
    /// <summary>Comes when <see cref="Current"/> is another, on the thread of whoever started it.</summary>
    /// <remarks>That a run has ended is the run's to say.</remarks>
    event EventHandler? Changed;

    /// <summary>Gets the run that goes on, or the last one there was. Its trace stays until the next.</summary>
    ISimulationRun? Current { get; }

    /// <summary>Begins to run a scenario of the open project, or its line, as it is at this moment.</summary>
    /// <param name="scenario">The scenario, or nothing for the line.</param>
    /// <param name="speed">How many simulated seconds one real second is.</param>
    /// <param name="isPaused">Whether it stops before its first node.</param>
    /// <param name="customer">Whose it is, or nothing for what all have.</param>
    /// <param name="until">A step before which it stands still once, or nothing. Before those of <see cref="IBreakpoints"/> it does so in any case.</param>
    /// <returns>The run, or why there is none: errors in what it would run, or another that goes on.</returns>
    RunStart Start(Id<Scenario>? scenario, double speed = 1, bool isPaused = false, Id<CustomerProfile>? customer = null, NodeRef? until = null);

    /// <summary>Does something at once in the run that goes on: an event of a machine, a command of a host, a cable that is cut.</summary>
    /// <param name="deed">What to do, written as a node of the scenario is. The identifier does not matter.</param>
    /// <returns>What became of it, or why nothing did: an error in it, or no run.</returns>
    /// <exception cref="ArgumentException">It is of a type that is no <see cref="NodeType.IsDeed"/>.</exception>
    Task<DeedResult> DoAsync(Node deed);
}
