// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.


using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Presentation.Running;
using Barbatos.SecsGemStudio.Presentation.Texts;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Presentation.Floor;

/// <content>The machines that are at work while a scenario runs. What those of a line do, the line says itself.</content>
public sealed partial class FloorViewModel
{
    /// <summary>How long a machine is seen at work at the least, unless it works for less.</summary>
    public static readonly TimeSpan ShortestWork = TimeSpan.FromMilliseconds(1500);

    // Nobody sees what is over after this.
    private static readonly TimeSpan Unseen = TimeSpan.FromMilliseconds(100);

    private readonly Dictionary<Id<Endpoint>, LateWork> _late = [];

    /// <summary>Takes note of who works, when its turn has come on the floor.</summary>
    /// <remarks>
    /// The messages need their time here, and a machine begins when it has been told. By then it may be done already.
    /// So it is shown at work for a while anyhow, and what comes after that waits for it.
    /// </remarks>
    private void NoteWork(TraceEvent happened)
    {
        if (_feed.Run is not { } run)
        {
            return;
        }

        var project = run.Request.Project;

        if (happened is NodeWaiting { Until: { } until, Node: { } node } && _work.WhoWorksAt(node, project) is { } machine && _linkOf.TryGetValue(machine, out var link))
        {
            var whole = until - happened.At;
            var shown = whole / run.Speed;
            shown = shown < ShortestWork ? shown : ShortestWork;

            if (_isOver || _player.TakesItsTime || (until - run.Elapsed) / run.Speed < shown)
            {
                if (shown >= Unseen)
                {
                    _late[machine] = new LateWork(whole, shown);
                    _player.Hold(link, shown);
                    ShowWork();
                }

                return;
            }
        }

        if (!_isOver && _work.Note(happened, project))
        {
            ShowWork();
        }
    }

    private void MoveLateWork(TimeSpan by)
    {
        if (_late.Count == 0)
        {
            return;
        }

        foreach (var (machine, work) in _late.ToList())
        {
            work.Age += by;

            if (work.Age >= work.Shown)
            {
                _late.Remove(machine);
            }
        }

        ShowWork();
    }

    private void ForgetWork()
    {
        _work.Clear();
        _late.Clear();
        ShowWork();
    }

    /// <summary>Shows how far the machines are with what they do.</summary>
    private void ShowWork()
    {
        var now = _feed.Run?.Elapsed ?? TimeSpan.Zero;

        foreach (var station in Stations)
        {
            if (_late.TryGetValue(station.Id, out var late))
            {
                station.WorkPart = late.Age / late.Shown;
                station.WorkText = _texts.Length(late.Whole * (1 - station.WorkPart.Value));
            }
            else if (_work.Of(station.Id) is { Until: { } until } wait)
            {
                var left = until > now ? until - now : TimeSpan.Zero;
                var whole = until - wait.Since;
                station.WorkPart = whole > TimeSpan.Zero ? 1 - Math.Min(1, left / whole) : 1;
                station.WorkText = _texts.Length(left);
            }
            else
            {
                (station.WorkPart, station.WorkText) = (null, string.Empty);
            }
        }
    }

    /// <summary>Work that is over, or nearly, when the floor comes to it.</summary>
    /// <param name="whole">How long it was.</param>
    /// <param name="shown">How long it is shown.</param>
    private sealed class LateWork(TimeSpan whole, TimeSpan shown)
    {
        public TimeSpan Whole { get; } = whole;

        public TimeSpan Shown { get; } = shown;

        public TimeSpan Age { get; set; }
    }
}
