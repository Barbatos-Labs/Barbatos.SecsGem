// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain.Production;
using Barbatos.SecsGemStudio.Presentation.Texts;
using Barbatos.SecsGemStudio.Simulation;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Barbatos.SecsGemStudio.Presentation.Production;

/// <summary>A lot of the line in the list.</summary>
public sealed partial class LotRow : ObservableObject
{
    private readonly LotsViewModel _lots;

    internal LotRow(LotsViewModel lots, LotInfo info) => (_lots, Info) = (lots, info);

    /// <summary>Gets it as the run has it.</summary>
    public LotInfo Info { get; private set; }

    /// <summary>Gets what is written on its papers.</summary>
    public string Id => Info.Id;

    /// <summary>Gets what it is a lot of.</summary>
    public string Product => Info.Product.Name;

    /// <summary>Gets a value indicating whether it is in a hurry.</summary>
    public bool IsHot => Info.IsHot;

    /// <summary>Gets how it is.</summary>
    public LotState State => Info.State;

    /// <summary>Gets that in words.</summary>
    public string StateText => _lots.Texts[$"lots.state.{State}"];

    /// <summary>Gets the step of its route, and how many there are.</summary>
    public string Step
    {
        get
        {
            var route = Info.Product.Route;
            return Info.Step < route.Count ? $"{Info.Step + 1}/{route.Count} {route[Info.Step].Name}" : string.Empty;
        }
    }

    /// <summary>Gets the machine that has it, or to which it goes.</summary>
    public string Machine => Info.Machine is { } machine ? _lots.NameOf(machine) : string.Empty;

    /// <summary>Gets how many of its units are good, and how many there are.</summary>
    public string Good => $"{Info.Good}/{Info.Size}";

    /// <summary>Gets a value indicating whether some of them are not.</summary>
    public bool HasBad => Info.Good < Info.Size;

    /// <summary>Gets when it was let into the line, as the clock on the wall had it.</summary>
    public string Released => _lots.ClockOf(Info.ReleasedAt);

    /// <summary>Gets for how long the machine still has it, or for how long it waits.</summary>
    [ObservableProperty]
    public partial string Time { get; private set; } = string.Empty;

    /// <summary>Gets how far the machine is with it, from 0 to 1, or null if nobody knows.</summary>
    [ObservableProperty]
    public partial double? Part { get; private set; }

    /// <summary>Takes over what the run has now.</summary>
    internal void Show(LotInfo info, TimeSpan now)
    {
        if (Info != info)
        {
            Info = info;
            OnPropertyChanged(string.Empty);
        }

        if (info is { State: LotState.Running, Until: { } until } && until > info.Since)
        {
            var left = until > now ? until - now : TimeSpan.Zero;
            (Part, Time) = (1 - Math.Min(1, left / (until - info.Since)), _lots.Texts.Length(left));
        }
        else if (info.State == LotState.Done)
        {
            (Part, Time) = (null, _lots.Texts.Length(info.Since - info.ReleasedAt));
        }
        else
        {
            (Part, Time) = (null, now > info.Since ? _lots.Texts.Length(now - info.Since) : string.Empty);
        }
    }

    /// <summary>Says everything again, in another language.</summary>
    internal void Retell() => OnPropertyChanged(string.Empty);
}

/// <summary>A lot at one of its machines, in the history of it.</summary>
/// <param name="Visit">What the run has of it.</param>
/// <param name="Step">What the step is called.</param>
/// <param name="Machine">What the machine is called.</param>
/// <param name="From">When it began.</param>
/// <param name="Took">How long it took, or nothing as long as it is there.</param>
/// <param name="Bad">How many units came out bad, or nothing if none did.</param>
/// <param name="Materials">The lots of what went into it.</param>
/// <param name="Trouble">Why it did not go on from there, or nothing.</param>
public sealed record VisitRow(LotVisit Visit, string Step, string Machine, string From, string Took, string Bad, string Materials, string Trouble);

/// <summary>One unit of a lot.</summary>
/// <param name="Unit">What the run has of it.</param>
/// <param name="Text">How it is, in words: good, or where it came out bad and why.</param>
public sealed record UnitRow(UnitInfo Unit, string Text)
{
    /// <summary>Gets its place in the lot.</summary>
    public int Number => Unit.Number;

    /// <summary>Gets what is written on it.</summary>
    public string Code => Unit.Code;

    /// <summary>Gets a value indicating whether it came out bad.</summary>
    public bool IsBad => Unit.BadAt is not null;

    /// <summary>Gets all of it, for whoever points at it.</summary>
    public string Tip => $"{Code}\n{Text}";
}
