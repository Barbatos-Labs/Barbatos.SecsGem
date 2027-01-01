// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Presentation.Texts;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <content>Which lot it is that the canvas shows, while many of them go through the line.</content>
public sealed partial class ScenarioGraphViewModel
{
    private static readonly ActivityBoard Nobody = new();

    private readonly ActivityBoards _boards = new();
    private ActivityBoards.Visit? _visit;

    /// <summary>Gets the lot whose steps the canvas shows, with the machine that it is at, or null if it is no lot.</summary>
    [ObservableProperty]
    public partial string? LotNote { get; private set; }

    /// <summary>Gets a value indicating whether somebody has chosen that lot. Otherwise it is whichever came last.</summary>
    [ObservableProperty]
    public partial bool IsLotFollowed { get; private set; }

    private bool IsLine => _feed.Run?.Line is not null;

    private ActivityBoard Board => !IsLine ? _board : _visit?.Board ?? Nobody;

    /// <summary>Stays with the lot that is shown, or goes on to whichever comes next.</summary>
    [RelayCommand]
    private void FollowLot() => _lot.Lot = _lot.Lot is null ? _visit?.Lot : null;

    private void OnLotChanged(object? sender, EventArgs e) => ShowActivity();

    /// <summary>Finds the lot to show.</summary>
    private void FindLot()
    {
        _visit = IsLine && Scenario is { } scenario ? _boards.Of(scenario.Id, _lot.Lot) : null;
        IsLotFollowed = IsLine && _lot.Lot is not null;
        var machine = _visit?.Machine is { } id ? _feed.Run?.Request.Project.FindEndpoint(id)?.Name ?? id.Value : string.Empty;

        LotNote = _visit switch
        {
            { Lot: { } lot } => $"{lot} · {machine}",
            { } => _texts.Fill("graph.lot-before", ("machine", machine)),
            null => IsLotFollowed ? _texts.Fill("graph.lot-not-here", ("lot", _lot.Lot!)) : null,
        };
    }

    /// <summary>Asks whether something has to do with the lot that is shown.</summary>
    private bool IsShown(Simulation.TraceEvent happened) => !IsLine || (_visit is not null && happened.Lot == _visit.Lot && happened.Stamp.Machine == _visit.Machine);
}
