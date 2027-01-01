// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Production;
using Barbatos.SecsGemStudio.Domain.Validation;

namespace Barbatos.SecsGemStudio.Simulation;

/// <summary>Where a lot is in the line.</summary>
public enum LotState
{
    /// <summary>It waits for a machine.</summary>
    Waiting,

    /// <summary>It is on its way to one.</summary>
    Moving,

    /// <summary>A machine has it.</summary>
    Running,

    /// <summary>Something was wrong with it, and somebody has to say how it goes on.</summary>
    Held,

    /// <summary>It has left the line.</summary>
    Done,
}

/// <summary>What a machine of the line does.</summary>
public enum MachineWork
{
    /// <summary>It is made ready for its first lot, or for the next one after its link was gone.</summary>
    Preparing,

    /// <summary>It has nothing to do.</summary>
    Idle,

    /// <summary>It has a lot, or one is on its way to it.</summary>
    Busy,

    /// <summary>It could not be made ready, and takes no lots.</summary>
    Down,
}

/// <summary>A unit that came out bad, and why.</summary>
/// <param name="Unit">Its place in the lot, from one.</param>
/// <param name="Reason">What a scenario said about it, or an empty text if it was chance.</param>
public readonly record struct BadUnit(int Unit, string Reason);

/// <summary>A lot at one of its machines.</summary>
/// <param name="Step">Which step of the route it was for, from nought.</param>
/// <param name="Machine">The machine.</param>
/// <param name="From">When the machine began with it.</param>
/// <param name="To">When it was done, or nothing.</param>
/// <param name="Bad">The units that came out bad here.</param>
/// <param name="Materials">The lots of what went into it here.</param>
/// <param name="Trouble">Why it did not go on from here, if it did not.</param>
public sealed record LotVisit(int Step, Id<Endpoint> Machine, TimeSpan From, TimeSpan? To, ValueList<BadUnit> Bad, ValueList<string> Materials, Issue? Trouble = null);

/// <summary>A lot as it is at a moment.</summary>
public sealed record LotInfo
{
    /// <summary>Gets what is written on its papers.</summary>
    public required string Id { get; init; }

    /// <summary>Gets which one it is, from one.</summary>
    public required long Number { get; init; }

    /// <summary>Gets what it is a lot of.</summary>
    public required Product Product { get; init; }

    /// <summary>Gets a value indicating whether it is in a hurry.</summary>
    public required bool IsHot { get; init; }

    /// <summary>Gets where it is.</summary>
    public required LotState State { get; init; }

    /// <summary>Gets the step of the route it is at, from nought. A lot that is done is behind the last one.</summary>
    public required int Step { get; init; }

    /// <summary>Gets the machine that has it, or to which it goes.</summary>
    public Id<Endpoint>? Machine { get; init; }

    /// <summary>Gets since when it is as it is.</summary>
    public required TimeSpan Since { get; init; }

    /// <summary>Gets when the machine should be done with it.</summary>
    public TimeSpan? Until { get; init; }

    /// <summary>Gets when it was let into the line.</summary>
    public required TimeSpan ReleasedAt { get; init; }

    /// <summary>Gets where it has been, in order.</summary>
    public ValueList<LotVisit> Visits { get; init; } = [];

    /// <summary>Gets how many of its units are good.</summary>
    public required int Good { get; init; }

    /// <summary>Gets why it is on hold, if it is.</summary>
    public Issue? Trouble { get; init; }

    /// <summary>Gets how many units it has.</summary>
    public int Size => Product.LotSize;
}

/// <summary>One unit of a lot.</summary>
/// <param name="Number">Its place in the lot, from one.</param>
/// <param name="Code">What is written on it.</param>
/// <param name="BadAt">The step at which it came out bad, from nought, or nothing.</param>
/// <param name="Reason">Why, if a scenario said it.</param>
public sealed record UnitInfo(int Number, string Code, int? BadAt = null, string Reason = "");

/// <summary>A machine of the line as it is at a moment.</summary>
/// <param name="Machine">The machine.</param>
/// <param name="Work">What it does.</param>
/// <param name="Lot">The lot that it has or that is on its way to it.</param>
/// <param name="Since">Since when.</param>
/// <param name="Until">When it should be done, if somebody knows.</param>
/// <param name="Waiting">How many lots wait that could go to it.</param>
/// <param name="Lots">How many lots it is done with.</param>
/// <param name="Busy">For how long it has worked on lots.</param>
/// <param name="Trouble">Why it takes none, if it does not.</param>
public sealed record MachineInfo(Id<Endpoint> Machine, MachineWork Work, string? Lot, TimeSpan Since, TimeSpan? Until, int Waiting, int Lots, TimeSpan Busy, Issue? Trouble = null);

/// <summary>How much the line has done.</summary>
/// <param name="Released">How many lots were let in.</param>
/// <param name="Waiting">How many wait for a machine.</param>
/// <param name="Running">How many are at a machine or on their way to one.</param>
/// <param name="Held">How many are on hold.</param>
/// <param name="Done">How many have left it.</param>
/// <param name="Good">How many units of those were good.</param>
/// <param name="Bad">How many were not.</param>
/// <param name="Through">How long a lot took on average.</param>
public sealed record LineCount(long Released, int Waiting, int Running, int Held, long Done, long Good, long Bad, TimeSpan Through);

/// <summary>The line during a run: its lots, and the machines they go through.</summary>
/// <remarks>It is asked and not listened to, as a trace is. What happened is in the trace as well.</remarks>
public interface ILine
{
    /// <summary>How many lots are kept after they have left. A line that runs for days has more.</summary>
    public const int MostKept = 2000;

    /// <summary>Gets the lots, the first one that was let in first. One that has not changed is the same object as before.</summary>
    IReadOnlyList<LotInfo> Lots { get; }

    /// <summary>Gets the machines, in the order of the routes.</summary>
    IReadOnlyList<MachineInfo> Machines { get; }

    /// <summary>Gets how much it has done.</summary>
    LineCount Count { get; }

    /// <summary>Looks for a lot.</summary>
    LotInfo? Find(string lot);

    /// <summary>Gets the units of a lot, or none if there is no such lot.</summary>
    IReadOnlyList<UnitInfo> UnitsOf(string lot);

    /// <summary>Lets a lot go on that is on hold. It goes through the same step again, and a machine for it that is down is made ready again.</summary>
    /// <returns>Whether there was one.</returns>
    bool Release(string lot);
}

/// <summary>Keeps a clock that goes fast from running ahead of work that is not over.</summary>
public interface IRunPace
{
    /// <summary>Says that something is on its way that the clock has to wait for.</summary>
    /// <param name="atMost">How much simulated time that can take at the most. After it, nobody waits for it any more.</param>
    /// <returns>What says that it is over.</returns>
    IDisposable Careful(TimeSpan atMost);
}

/// <summary>A lot of the line is somewhere else. Which one is in the stamp.</summary>
/// <param name="Stamp">Where and when.</param>
/// <param name="State">Where it is.</param>
/// <param name="Step">The step of the route, from nought.</param>
/// <param name="Machine">The machine, if there is one.</param>
/// <param name="Reason">Why it is on hold, if it is.</param>
public sealed record LotChanged(TraceStamp Stamp, LotState State, int Step, Id<Endpoint>? Machine, Issue? Reason = null) : TraceEvent(Stamp);
