// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>What the steps are doing for each lot that is at a machine, and for each machine that is made ready.</summary>
/// <remarks>
/// Ten lots can be in the same scenario at once, each at another step. Drawn over each other nobody could read them, so the
/// canvas shows one of them: the lot that somebody follows, or whichever came last.
/// </remarks>
internal sealed class ActivityBoards
{
    /// <summary>How many are kept. Before the first one is forgotten its lot has left the line long ago.</summary>
    private const int Most = 400;

    private readonly List<Visit> _visits = [];
    private readonly Dictionary<(string? Lot, Id<Endpoint>? Machine), Visit> _now = [];
    private readonly Dictionary<Id<Scenario>, Visit> _shown = [];

    /// <summary>Forgets all of them.</summary>
    public void Clear()
    {
        _visits.Clear();
        _now.Clear();
        _shown.Clear();
    }

    /// <summary>Takes note of something that happened.</summary>
    public void Note(TraceEvent happened)
    {
        switch (happened)
        {
            // It is at a machine, or not any more. The next time it is there is another one.
            case LotChanged change:
                foreach (var left in _now.Where(now => now.Key.Lot == change.Lot).Select(now => now.Key).ToList())
                {
                    _now[left].Board.Note(change);
                    _now[left].IsOver = true;
                    _now.Remove(left);
                }

                break;

            case RunEnded:
                foreach (var visit in _now.Values)
                {
                    visit.Board.Note(happened);
                    visit.IsOver = true;
                }

                break;

            case { Node: { } node }:
                var at = Now((happened.Lot, happened.Stamp.Machine));
                at.Board.Note(happened);

                // It stays with the one that it shows until that is done. To and fro between ten of them nobody sees anything.
                if (at.Scenarios.Add(node.Scenario) && (!_shown.TryGetValue(node.Scenario, out var shown) || shown.IsOver || shown.Lot is null))
                {
                    _shown[node.Scenario] = at;
                }

                break;
        }
    }

    /// <summary>Gives what a scenario does for a lot.</summary>
    /// <param name="scenario">The scenario.</param>
    /// <param name="lot">The lot, or null for the one that came last.</param>
    /// <returns>That, or null if nobody has been there.</returns>
    public Visit? Of(Id<Scenario> scenario, string? lot)
    {
        if (lot is not null)
        {
            return _visits.FindLast(visit => visit.Lot == lot && visit.Scenarios.Contains(scenario));
        }

        // The one that was shown may be done while another one has been under way for a while.
        if (_shown.GetValueOrDefault(scenario) is { IsOver: true } && _visits.FindLast(visit => !visit.IsOver && visit.Scenarios.Contains(scenario)) is { } other)
        {
            _shown[scenario] = other;
        }

        return _shown.GetValueOrDefault(scenario);
    }

    private Visit Now((string? Lot, Id<Endpoint>? Machine) who)
    {
        if (_now.TryGetValue(who, out var visit))
        {
            return visit;
        }

        _now[who] = visit = new Visit(who.Lot, who.Machine);
        _visits.Add(visit);

        if (_visits.Count > Most && _visits.Find(old => old.IsOver || old.Lot is null) is { } gone)
        {
            _visits.Remove(gone);
        }

        return visit;
    }

    /// <summary>A lot at a machine.</summary>
    /// <param name="lot">The lot, or null for a machine that is made ready before the first.</param>
    /// <param name="machine">The machine.</param>
    internal sealed class Visit(string? lot, Id<Endpoint>? machine)
    {
        public string? Lot => lot;

        public Id<Endpoint>? Machine => machine;

        public ActivityBoard Board { get; } = new();

        public HashSet<Id<Scenario>> Scenarios { get; } = [];

        public bool IsOver { get; set; }
    }
}
