// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Immutable;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Validation;

namespace Barbatos.SecsGemStudio.Simulation;

/// <summary>What to run, and how.</summary>
/// <param name="Project">The project as it is now. Changing it afterwards has no effect on the run.</param>
/// <param name="Scenario">The scenario, or nothing for the line: all its machines, and the lots that go through them.</param>
/// <remarks>
/// A scenario that a step of a route has runs with the first lot, on the first machine of that step, after what that
/// machine is made ready with. So somebody who draws one can try it by itself.
/// </remarks>
public sealed record RunRequest(SimulationProject Project, Id<Scenario>? Scenario)
{
    /// <summary>The fastest that a clock goes.</summary>
    /// <remarks>Above <see cref="CarefulSpeed"/> it goes like this only while everybody waits for the time to pass.</remarks>
    public const double FastestSpeed = 1000;

    /// <summary>The fastest that a clock goes while messages are on their way.</summary>
    /// <remarks>
    /// The timers of HSMS go by the simulated clock and the work of the machine Studio is on does not. At
    /// twenty times T6 is a quarter of a second, which is still a hundred times what an answer takes.
    /// </remarks>
    public const double CarefulSpeed = 20;

    /// <summary>The slowest that a clock goes.</summary>
    public const double SlowestSpeed = 0.1;

    /// <summary>Gets how many simulated seconds one real second is.</summary>
    public double Speed { get; init; } = 1;

    /// <summary>Gets a value indicating whether it stops before its first node, to go on step by step.</summary>
    public bool IsPaused { get; init; }

    /// <summary>Gets the nodes before which it stands still. <see cref="ISimulationRun.Breakpoints"/> are those from then on.</summary>
    public ImmutableHashSet<NodeRef> Breakpoints { get; init; } = [];

    /// <summary>Gets the node before which it stands still once, or nothing. It is forgotten when it stands still before that.</summary>
    public NodeRef? Until { get; init; }

    /// <summary>Gets a value indicating whether somebody said that it may reach real systems.</summary>
    public bool MayLeaveStudio { get; init; }

    /// <summary>Gets a value indicating whether it does. Then its clock is a real one, and never stands still.</summary>
    public bool LeavesStudio => Project.LeadsOutside(Scenario);

    /// <summary>Asks whether a clock can go at a speed.</summary>
    public static bool IsSpeed(double speed) => speed is >= SlowestSpeed and <= FastestSpeed;
}

/// <summary>How a run ended.</summary>
public enum RunOutcome
{
    /// <summary>It came to its end, and nothing in it says what that means.</summary>
    Completed,

    /// <summary>It says that it passed.</summary>
    Passed,

    /// <summary>Something was not as it should be.</summary>
    Failed,

    /// <summary>Somebody stopped it.</summary>
    Stopped,
}

/// <summary>How a run ended, and why.</summary>
/// <param name="Outcome">How.</param>
/// <param name="Reason">What was wrong and where, for one that failed.</param>
public sealed record RunResult(RunOutcome Outcome, Issue? Reason = null)
{
    /// <inheritdoc/>
    public override string ToString() => Reason is null ? Outcome.ToString() : $"{Outcome}: {Reason}";
}

/// <summary>What became of something that somebody did in a run by hand.</summary>
/// <remarks>With neither it was done, and the run ended before anybody could say what came of it. It may have ended by that.</remarks>
/// <param name="Port">Where a scenario would go on from there: done, refused, timeout.</param>
/// <param name="Reason">Why it was not done.</param>
public sealed record DeedResult(string? Port, Issue? Reason = null);

/// <summary>What a run is doing.</summary>
public enum RunState
{
    /// <summary>It goes on.</summary>
    Running,

    /// <summary>It stands still, and its clock does too.</summary>
    Paused,

    /// <summary>It is over.</summary>
    Ended,
}

/// <summary>A scenario that is running, or was.</summary>
public interface ISimulationRun : IAsyncDisposable
{
    /// <summary>Comes when <see cref="State"/> or <see cref="StandsAt"/> is another. On whatever thread that happened.</summary>
    event EventHandler? StateChanged;

    /// <summary>Gets what it was asked to run.</summary>
    RunRequest Request { get; }

    /// <summary>Gets what it is doing.</summary>
    RunState State { get; }

    /// <summary>Gets the nodes that begin when it goes on, the one first that <see cref="Step"/> lets begin.</summary>
    /// <remarks>
    /// There are none unless it is paused, nor while a step is on its way. A run that is paused while its nodes wait
    /// for something has none either: they have begun.
    /// </remarks>
    IReadOnlyList<NodeRef> StandsAt { get; }

    /// <summary>Gets or sets the nodes before which it stands still each time that one of them is about to begin.</summary>
    /// <remarks>A listening node is about to begin when it has heard something.</remarks>
    ImmutableHashSet<NodeRef> Breakpoints { get; set; }

    /// <summary>Gets or sets how many simulated seconds one real second is.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The clock cannot go at that speed.</exception>
    /// <exception cref="InvalidOperationException">The run leaves Studio, where a second is a second.</exception>
    double Speed { get; set; }

    /// <summary>Gets when it began, as the wall clock had it.</summary>
    /// <remarks>
    /// What happened in the run was at this time and as much later as its stamp says. A run that goes at another speed,
    /// or was paused, is on its own clock from there on, and that is what the messages have in them as well.
    /// </remarks>
    DateTimeOffset StartedAt { get; }

    /// <summary>Gets how much simulated time has gone by.</summary>
    TimeSpan Elapsed { get; }

    /// <summary>Gets what happened so far.</summary>
    ITraceLog Trace { get; }

    /// <summary>Gets the line, if it is that which runs.</summary>
    ILine? Line { get; }

    /// <summary>Gets what completes when it is over and has put everything away. It never fails.</summary>
    Task<RunResult> Completion { get; }

    /// <summary>Has it stand still before the next node, and its clock at once.</summary>
    /// <remarks>If it leaves Studio its clock goes on: the timers at the other end do as well.</remarks>
    void Pause();

    /// <summary>Has it go on.</summary>
    /// <param name="until">The node before which it stands still once, or nothing. A breakpoint before that ends this.</param>
    void Resume(NodeRef? until = null);

    /// <summary>Has it run one node, and the clock until that one is done or another is about to begin.</summary>
    void Step();

    /// <summary>Does something in it at once, beside what the scenario does. The run goes on whatever comes of it.</summary>
    /// <param name="deed">What to do, written as a node of the scenario is. A variable in it is the scenario's.</param>
    /// <returns>What became of it. In a run that stands still that may take until it goes on.</returns>
    /// <exception cref="ArgumentException">It is of a type that is no <see cref="NodeType.IsDeed"/>.</exception>
    Task<DeedResult> DoAsync(Node deed);

    /// <summary>Ends it.</summary>
    void Stop();
}

/// <summary>Runs scenarios.</summary>
public interface ISimulationEngine
{
    /// <summary>Says why a request cannot be run, if it cannot.</summary>
    /// <remarks>It does not look at the project itself. That is the validator's.</remarks>
    ValueList<Issue> WhyNot(RunRequest request);

    /// <summary>Begins to run a scenario.</summary>
    /// <exception cref="ArgumentException">It cannot be run, for the reason that <see cref="WhyNot"/> gives.</exception>
    ISimulationRun Start(RunRequest request);
}
