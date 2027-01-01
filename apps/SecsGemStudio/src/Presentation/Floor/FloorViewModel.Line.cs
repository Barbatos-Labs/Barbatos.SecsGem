// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Immutable;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Presentation.Texts;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Presentation.Floor;

/// <summary>What the box of a lot looks like.</summary>
public enum LotLook
{
    /// <summary>One like the others.</summary>
    Usual,

    /// <summary>It is in a hurry.</summary>
    Hot,

    /// <summary>It is on hold.</summary>
    Held,

    /// <summary>It is the one that somebody follows.</summary>
    Followed,
}

/// <summary>A lot on the floor.</summary>
/// <param name="Lot">What is written on its papers.</param>
/// <param name="Look">What it looks like.</param>
/// <param name="From">Where it was.</param>
/// <param name="To">Where it is, or where it goes.</param>
/// <param name="Left">When it has gone away from there, on the clock of the run.</param>
/// <param name="Arrives">When it is there.</param>
public sealed record LotBox(string Lot, LotLook Look, LotSpot From, LotSpot To, TimeSpan Left, TimeSpan Arrives)
{
    /// <summary>Gets a value indicating whether it is on its way.</summary>
    public bool IsMoving => From != To;

    /// <summary>Gets a value indicating whether a machine is at work on it.</summary>
    public bool IsAtWork { get; init; }
}

/// <summary>A place for a lot: where on the floor, and how high.</summary>
/// <param name="X">To the right.</param>
/// <param name="Height">Up.</param>
/// <param name="Z">Towards who is looking.</param>
public readonly record struct LotSpot(double X, double Height, double Z);

/// <content>The lots of a line that runs: on the machines, beside them, and between them.</content>
public sealed partial class FloorViewModel
{
    /// <summary>More than this at once are nothing that anybody could tell apart.</summary>
    public const int MostLots = 150;

    /// <summary>How long and how wide the box of a lot is, in metres.</summary>
    public const double LotSize = 0.34;

    /// <summary>How high it is.</summary>
    public const double LotHeight = 0.28;

    /// <summary>How long a message of a line may be late.</summary>
    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(1);

    private const int MostBehind = 400;
    private const double Beside = (FloorPlan.MachineSize / 2) + 0.45;
    private const double Pitch = 0.42;
    private const int InARow = 5;
    private const int Rows = 2;

    private IReadOnlyList<LotBox> _lots = [];
    private IReadOnlyDictionary<string, LotSpot> _stood = ImmutableDictionary<string, LotSpot>.Empty;

    /// <summary>Gets the lots that are in the line, each where it is.</summary>
    public IReadOnlyList<LotBox> Lots => _lots;

    /// <summary>Gets the lot that somebody has opened a menu over, or null.</summary>
    public string? PickedLot { get; private set; }

    /// <summary>Gets a value indicating whether it is a line that runs, or has run last.</summary>
    public bool IsLine => _feed.Run?.Line is not null;

    private bool IsAnyLotMoving => !_isOver && _feed.Run?.State == RunState.Running && _lots.Any(lot => lot.IsMoving);

    /// <summary>Gives where a lot is at this moment.</summary>
    public LotSpot PlaceOf(LotBox lot)
    {
        ArgumentNullException.ThrowIfNull(lot);

        if (!lot.IsMoving || _feed.Run is not { } run)
        {
            return lot.To;
        }

        var whole = lot.Arrives - lot.Left;
        var part = whole > TimeSpan.Zero ? Math.Clamp((run.Elapsed - lot.Left) / whole, 0, 1) : 1;

        // It is lifted on the way, over whatever stands there.
        return new LotSpot(
            lot.From.X + ((lot.To.X - lot.From.X) * part),
            lot.From.Height + ((lot.To.Height - lot.From.Height) * part) + (Math.Sin(part * Math.PI) * 1.2),
            lot.From.Z + ((lot.To.Z - lot.From.Z) * part));
    }

    /// <summary>Finds the lot at a point of the screen. One that a machine is at work on is a part of the machine: whoever clicks there wants that.</summary>
    private LotBox? LotAt(ScreenPoint at)
    {
        const double Near = 9;

        return _lots
            .Where(lot => !lot.IsAtWork)
            .Select(lot => (Lot: lot, Place: PlaceOf(lot)))
            .Select(one => (one.Lot, Away: Away(Camera.Project(one.Place.X, one.Place.Height + (LotHeight / 2), one.Place.Z), at)))
            .Where(one => one.Away <= Near)
            .OrderBy(one => one.Away)
            .Select(one => one.Lot)
            .FirstOrDefault();
    }

    private void OnFollowedChanged(object? sender, EventArgs e)
    {
        if (IsLine)
        {
            LookAtLine();
            IsMoving = true;
        }
    }

    private void ForgetLots()
    {
        (_lots, _stood) = ([], ImmutableDictionary<string, LotSpot>.Empty);

        foreach (var station in Stations)
        {
            (station.LotText, station.LineText) = (string.Empty, string.Empty);
        }

        PickedLot = null;
    }

    /// <summary>A lot that has arrived since the last picture stands still from now on.</summary>
    private void MoveLots()
    {
        if (_feed.Run is { } run && _lots.Any(lot => lot.IsMoving && run.Elapsed >= lot.Arrives))
        {
            _lots = [.. _lots.Select(lot => lot.IsMoving && run.Elapsed >= lot.Arrives ? lot with { From = lot.To } : lot)];
        }
    }

    /// <summary>Takes over what the machines of the line do and where its lots are. That is asked for, and is always what is so now.</summary>
    private void LookAtLine()
    {
        if (_feed.Run is not { Line: { } line } run)
        {
            return;
        }

        var now = run.Elapsed;

        foreach (var machine in line.Machines)
        {
            if (Stations.FirstOrDefault(station => station.Id == machine.Machine) is not { } station)
            {
                continue;
            }

            station.LotText = _isOver ? string.Empty : machine.Work == MachineWork.Busy ? machine.Lot ?? string.Empty : _texts[$"floor.work.{machine.Work}"];
            station.LineText = _texts.Fill("floor.line", ("waiting", $"{machine.Waiting}"), ("done", $"{machine.Lots}"));

            if (!_isOver && machine is { Work: MachineWork.Busy, Until: { } until } && until > machine.Since)
            {
                var left = until > now ? until - now : TimeSpan.Zero;
                (station.WorkPart, station.WorkText) = (1 - Math.Min(1, left / (until - machine.Since)), _texts.Length(left));
            }
            else
            {
                (station.WorkPart, station.WorkText) = (null, string.Empty);
            }
        }

        PlaceLots(line, TimeSpan.FromSeconds((double)run.Request.Project.Plan.MoveSeconds));
        IsMoving |= _lots.Count > 0;
    }

    private void PlaceLots(ILine line, TimeSpan move)
    {
        List<LotBox> boxes = [];
        Dictionary<string, LotSpot> stands = [];
        Dictionary<(Id<Endpoint>? Machine, bool IsBefore), int> full = [];

        foreach (var lot in line.Lots.Where(lot => lot.State != LotState.Done).Take(MostLots))
        {
            var look = lot.Id == _followed.Lot ? LotLook.Followed : lot.State == LotState.Held ? LotLook.Held : lot.IsHot ? LotLook.Hot : LotLook.Usual;

            switch (lot.State)
            {
                case LotState.Running when On(lot.Machine) is { } top:
                    boxes.Add(new LotBox(lot.Id, look, top, top, lot.Since, lot.Since) { IsAtWork = true });
                    break;

                // From where it has stood until now. One that had to wait for nobody comes from its last machine, or from before the first.
                case LotState.Moving when On(lot.Machine) is { } top:
                    boxes.Add(new LotBox(lot.Id, look, _stood.TryGetValue(lot.Id, out var left) ? left : (lot.Visits is [.., var last] ? On(last.Machine) : BesideOf(lot, 0)) ?? top, top, lot.Since, lot.Since + move));

                    // The next time somebody looks it is still from there that it goes.
                    stands[lot.Id] = boxes[^1].From;
                    break;

                case LotState.Waiting or LotState.Held:
                    var (machine, isBefore) = WhereOf(lot);
                    var number = full.GetValueOrDefault((machine, isBefore));
                    full[(machine, isBefore)] = number + 1;

                    if (BesideOf(lot, number) is { } spot)
                    {
                        boxes.Add(new LotBox(lot.Id, look, spot, spot, lot.Since, lot.Since));
                        stands[lot.Id] = spot;
                    }

                    break;
            }
        }

        (_lots, _stood) = (boxes, stands);

        LotSpot? On(Id<Endpoint>? machine)
            => Stations.FirstOrDefault(station => station.Id == machine) is { Placement: var place } ? new LotSpot(place.X, FloorPlan.Height, place.Z) : null;
    }

    /// <summary>It waits where it came out last, and before its first step where that is done.</summary>
    private static (Id<Endpoint>? Machine, bool IsBefore) WhereOf(LotInfo lot)
        => lot.Visits is [.., var last] ? (last.Machine, false) : (lot.Product.Route is [{ Machines: [var first, ..] }, ..] ? first : null, true);

    private LotSpot? BesideOf(LotInfo lot, int number)
    {
        var (machine, isBefore) = WhereOf(lot);

        if (Stations.FirstOrDefault(station => station.Id == machine) is not { Placement: var place })
        {
            return null;
        }

        // On the left is what has still to begin, and on the right what has come out. Five in a row, two rows, and then up.
        var (row, height) = (number / InARow % Rows, number / (InARow * Rows));
        var away = Beside + (row * Pitch);
        return new LotSpot(place.X + (isBefore ? -away : away), height * (LotHeight + 0.04), place.Z + (((number % InARow) - ((InARow - 1) / 2.0)) * Pitch));
    }
}
