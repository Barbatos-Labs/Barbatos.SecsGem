// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Production;
using Barbatos.SecsGemStudio.Domain.Validation;

namespace Barbatos.SecsGemStudio.Simulation.Production;

/// <summary>Lets lots into the line and gives each machine the next one when it has time.</summary>
/// <remarks>
/// A machine that is free takes a lot that is in a hurry before any other, and then the one that has waited longest. A lot
/// that several free machines could take goes to the one that has stood still longest, so that all of them have to do.
/// What goes wrong with one lot puts that lot on hold. The line goes on.
/// </remarks>
internal sealed class Line : ILine
{
    private readonly SimulationRun _run;
    private readonly ProductionPlan _plan;
    private readonly Product[] _products;
    private readonly Station[] _stations;
    private readonly DateTimeOffset _day;
    private readonly Lock _gate = new();
    private readonly List<LotWork> _lots = [];
    private readonly List<LotWork> _waiting = [];
    private readonly List<Task> _going = [];
    private readonly Dictionary<(string Name, string Code), int> _reels = [];
    private readonly TaskCompletionSource _over = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private TaskCompletionSource _left = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private CancellationToken _stop;
    private int _inLine;
    private bool _isAllReleased;
    private long _released;
    private long _done;
    private long _good;
    private long _bad;
    private TimeSpan _through;

    public Line(SimulationRun run)
    {
        var project = run.Request.Project;
        (_run, _plan) = (run, project.Plan);
        _products = [.. project.Products.Where(product => product is { Share: > 0, Route.Count: > 0 })];
        _day = DayOf(run);
        _stations =
        [
            .. _products.SelectMany(product => product.Route).SelectMany(step => step.Machines).Distinct()
                .Select(project.FindEndpoint).OfType<Endpoint>()
                .Select(machine => new Station(machine)),
        ];
    }

    /// <inheritdoc/>
    public IReadOnlyList<LotInfo> Lots
    {
        get
        {
            lock (_gate)
            {
                return [.. _lots.Select(lot => lot.Info)];
            }
        }
    }

    /// <inheritdoc/>
    public IReadOnlyList<MachineInfo> Machines
    {
        get
        {
            lock (_gate)
            {
                return
                [
                    .. _stations.Select(station => new MachineInfo(
                        station.Machine.Id,
                        station.Work,
                        station.Visit?.Lot?.Id,
                        station.Since,
                        station.Visit?.Lot?.Until,
                        _waiting.Count(lot => lot.Operation.Machines.Contains(station.Machine.Id)),
                        station.Lots,
                        station.Busy + (station.Began is { } began ? _run.Elapsed - began : TimeSpan.Zero),
                        station.Trouble)),
                ];
            }
        }
    }

    /// <inheritdoc/>
    public LineCount Count
    {
        get
        {
            lock (_gate)
            {
                return new LineCount(
                    _released,
                    _waiting.Count,
                    _inLine - _waiting.Count,
                    _lots.Count(lot => lot.State == LotState.Held),
                    _done,
                    _good,
                    _bad,
                    _done == 0 ? TimeSpan.Zero : _through / _done);
            }
        }
    }

    /// <summary>Tries a scenario that a step of a route has, with the first lot on the first machine of that step.</summary>
    /// <returns>What the machine is made ready with and in what, and what goes through the scenario then. Nothing, if no step has it.</returns>
    public static (IReadOnlyList<(Id<Scenario> Scenario, Visit Visit)> Before, Visit Visit)? Trial(SimulationRun run, Id<Scenario> scenario, CancellationToken cancellationToken)
    {
        var project = run.Request.Project;

        foreach (var product in project.Products)
        {
            for (var index = 0; index < product.Route.Count; index++)
            {
                var step = product.Route[index];
                var isForLots = project.Leads(step.Scenario, scenario);

                if ((!isForLots && !project.Leads(step.Preparation, scenario)) || step.Machines.Select(project.FindEndpoint).FirstOrDefault(machine => machine is not null) is not { } machine)
                {
                    continue;
                }

                // It is at the step from the first. How it would have come there does not matter here.
                var lot = isForLots ? new LotWork(1, product, isHot: false, DayOf(run), run.Elapsed, index) : null;
                var visit = new Visit(project.Plan.Seed, product, index, machine, lot, cancellationToken, isForLots ? step.Materials.Map(material => material with { Code = CodePattern.Fill(material.Code, 1, DayOf(run), product.Id) }).Select(material => material.Code).ToValueList() : [])
                {
                    EndsRun = true,
                };

                return (step.Preparation is { } first && isForLots ? [(first, new Visit(project.Plan.Seed, product, index, machine, null, cancellationToken) { EndsRun = true })] : [], visit);
            }
        }

        return null;
    }

    /// <inheritdoc/>
    public LotInfo? Find(string lot) => WorkOf(lot)?.Info;

    /// <inheritdoc/>
    public IReadOnlyList<UnitInfo> UnitsOf(string lot) => WorkOf(lot)?.Units() ?? [];

    /// <inheritdoc/>
    public bool Release(string lot)
    {
        lock (_gate)
        {
            if (_stop.IsCancellationRequested || _over.Task.IsCompleted || _lots.Find(known => known.Id == lot && known.State == LotState.Held) is not { } held)
            {
                return false;
            }

            _inLine++;
            Wait(held);

            // Whoever lets it go on has seen to what was wrong, so the machines that it can go to are asked again.
            foreach (var station in _stations.Where(station => station.Work == MachineWork.Down && held.Operation.Machines.Contains(station.Machine.Id)))
            {
                PrepareAgain(station);
            }

            Dispatch();
            return true;
        }
    }

    /// <summary>Runs until all lots have gone through, or for ever.</summary>
    public async Task<RunResult> RunAsync(CancellationToken cancellationToken)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        lock (_gate)
        {
            _stop = stop.Token;
            _going.AddRange(_stations.Select(station => Task.Run(() => PrepareAsync(station), CancellationToken.None)));
            _going.Add(Task.Run(ReleaseAsync, CancellationToken.None));
            _run.Opened();
        }

        await _over.Task.WaitAsync(cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        await stop.CancelAsync().ConfigureAwait(false);
        Task[] going;

        lock (_gate)
        {
            going = [.. _going];
        }

        await Task.WhenAll(going).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        return Result();
    }

    private static DateTimeOffset DayOf(SimulationRun run) => TimeZoneInfo.ConvertTime(run.StartedAt, run.Clock.LocalTimeZone);

    private LotWork? WorkOf(string lot)
    {
        lock (_gate)
        {
            return _lots.Find(known => known.Id == lot);
        }
    }

    private RunResult Result()
    {
        lock (_gate)
        {
            if (_lots.Find(lot => lot.State != LotState.Done) is { } left)
            {
                var why = left.Trouble ?? _stations.FirstOrDefault(station => station.Work == MachineWork.Down && left.Operation.Machines.Contains(station.Machine.Id))?.Trouble;

                return new RunResult(RunOutcome.Failed, IssueKinds.LotsLeft.At(
                    why?.Where ?? IssueLocation.Project,
                    ("count", _lots.Count(lot => lot.State != LotState.Done).Invariant()),
                    ("lot", left.Id),
                    ("code", (why?.Kind ?? IssueKinds.NoMachine).Code)));
            }

            return _stations.FirstOrDefault(station => station.Work == MachineWork.Down) is { } down && _done == 0
                ? new RunResult(RunOutcome.Failed, down.Trouble)
                : new RunResult(RunOutcome.Completed);
        }
    }

    /// <summary>Has a machine go through what it is made ready with, for each step that wants something else of it.</summary>
    private async Task PrepareAsync(Station station)
    {
        Issue? trouble = null;

        // It is for no lot, even if it was one that found out that it has to be done again.
        RunningNode.Go(null, null);

        try
        {
            var done = new HashSet<Id<Scenario>>();

            foreach (var product in _products)
            {
                for (var index = 0; index < product.Route.Count && trouble is null; index++)
                {
                    if (product.Route[index] is { Preparation: { } first } step && step.Machines.Contains(station.Machine.Id) && done.Add(first))
                    {
                        using var visit = new Visit(_plan.Seed, product, index, station.Machine, null, _stop);
                        trouble = await GoThroughAsync(first, visit).ConfigureAwait(false);
                    }
                }
            }
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested)
        {
            return;
        }

        lock (_gate)
        {
            (station.Work, station.Trouble, station.Since) = (trouble is null ? MachineWork.Idle : MachineWork.Down, trouble, _run.Elapsed);
            station.Connection = _run.ConnectionOf(station.Machine.Id);

            if (trouble is not null)
            {
                // First why, and then what comes of it.
                _run.Trace.Add(stamp => new IssueNoted(stamp with { Machine = station.Machine.Id }, trouble));
                _run.Trace.Add(stamp => new IssueNoted(
                    stamp with { Machine = station.Machine.Id },
                    IssueKinds.MachineDown.At(trouble.Where with { Endpoint = station.Machine.Id }, ("machine", station.Machine.Name))));
            }

            Dispatch();
            CheckOver();
        }
    }

    /// <summary>Makes a machine ready as it was before its first lot. Until then it takes none.</summary>
    private void PrepareAgain(Station station)
    {
        (station.Work, station.Visit, station.Since, station.Trouble) = (MachineWork.Preparing, null, _run.Elapsed, null);
        _going.RemoveAll(task => task.IsCompleted);
        _going.Add(Task.Run(() => PrepareAsync(station), CancellationToken.None));
    }

    /// <summary>Makes a machine that has nothing to do ready again if its link is another one than when it was, or gone.</summary>
    /// <remarks>It knows nothing any more of what the host had asked it for. It would take one lot after the other, and hold them all.</remarks>
    private void PrepareIfForgotten(Station station)
    {
        if (station.Connection != _run.ConnectionOf(station.Machine.Id))
        {
            PrepareAgain(station);
        }
    }

    private async Task ReleaseAsync()
    {
        try
        {
            for (long number = 1; ; number++)
            {
                await RoomAsync().ConfigureAwait(false);

                lock (_gate)
                {
                    var lot = new LotWork(number, Next(number), (decimal)Dice.Roll(_plan.Seed, number, -2) * 100 < _plan.HotRate, _day, _run.Elapsed);
                    _lots.Add(lot);
                    _released++;
                    _inLine++;
                    _isAllReleased = number == _plan.Lots;
                    Wait(lot);
                    Dispatch();
                    CheckOver();

                    if (_isAllReleased)
                    {
                        return;
                    }
                }

                await Task.Delay(Seconds(_plan.ReleaseSeconds), _run.Clock, _stop).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested)
        {
            // Nobody wants another one.
        }
    }

    /// <summary>Waits until there are not too many lots in the line.</summary>
    private async Task RoomAsync()
    {
        while (true)
        {
            Task left;

            lock (_gate)
            {
                if (_inLine < _plan.MostLots)
                {
                    return;
                }

                left = _left.Task;
            }

            await left.WaitAsync(_stop).ConfigureAwait(false);
        }
    }

    /// <summary>Says what the next lot is of, by the shares of the products.</summary>
    private Product Next(long number)
    {
        var place = Dice.Roll(_plan.Seed, number, -3) * _products.Sum(product => (double)product.Share);

        foreach (var product in _products)
        {
            place -= product.Share;

            if (place < 0)
            {
                return product;
            }
        }

        return _products[^1];
    }

    // What follows is called with the gate closed.

    private void Wait(LotWork lot)
    {
        lot.Go(LotState.Waiting, _run.Elapsed);
        _waiting.Add(lot);
        Note(lot);
    }

    private void Note(LotWork lot)
    {
        var (state, step, machine, trouble) = (lot.State, lot.Step, lot.Machine, lot.Trouble);
        _run.Trace.Add(stamp => new LotChanged(stamp with { Node = null, Lot = lot.Id, Machine = machine }, state, step, machine, trouble));
    }

    /// <summary>Gives every machine that has nothing to do a lot, as long as there is one for it.</summary>
    private void Dispatch()
    {
        if (_stop.IsCancellationRequested || _waiting.Count == 0)
        {
            return;
        }

        foreach (var station in _stations.Where(station => station.Work == MachineWork.Idle).OrderBy(station => station.Since).ToArray())
        {
            if (_waiting
                .Where(lot => lot.Operation.Machines.Contains(station.Machine.Id))
                .OrderByDescending(lot => lot.IsHot).ThenBy(lot => lot.Since).ThenBy(lot => lot.Number)
                .FirstOrDefault() is not { } lot)
            {
                continue;
            }

            // Its link may have come back by itself while nobody wanted anything of it.
            PrepareIfForgotten(station);

            if (station.Work != MachineWork.Idle)
            {
                continue;
            }

            _waiting.Remove(lot);
            var visit = new Visit(_plan.Seed, lot.Product, lot.Step, station.Machine, lot, _stop, Materials(station, lot));
            (station.Work, station.Visit, station.Since) = (MachineWork.Busy, visit, _run.Elapsed);
            lot.Go(LotState.Moving, _run.Elapsed, visit);
            Note(lot);
            _going.RemoveAll(task => task.IsCompleted);
            _going.Add(Task.Run(() => VisitAsync(station, lot, visit), CancellationToken.None));
        }
    }

    /// <summary>Takes from the reels of a machine what a lot needs there.</summary>
    private ValueList<string> Materials(Station station, LotWork lot)
    {
        var taken = new List<string>();

        foreach (var material in lot.Operation.Materials)
        {
            var key = (material.Name, material.Code);

            for (var need = lot.UnitsHere(all: false).Length; need > 0;)
            {
                if (!station.Reels.TryGetValue(key, out var reel) || reel.Left == 0)
                {
                    _reels[key] = _reels.GetValueOrDefault(key) + 1;
                    reel = (CodePattern.Fill(material.Code, _reels[key], _day, lot.Product.Id), Math.Max(1, material.Lasts));
                }

                var part = Math.Min(need, reel.Left);
                need -= part;
                station.Reels[key] = reel with { Left = reel.Left - part };
                taken.Add(reel.Code);
            }
        }

        return taken.ToValueList();
    }

    /// <summary>Sees whether anything can still happen by itself, and ends the run if not.</summary>
    private void CheckOver()
    {
        // While a lot is on its way or a machine is made ready, something will.
        if (_inLine > _waiting.Count || Array.Exists(_stations, station => station.Work == MachineWork.Preparing))
        {
            return;
        }

        if (_isAllReleased || _inLine >= _plan.MostLots || Array.TrueForAll(_stations, station => station.Work == MachineWork.Down))
        {
            _over.TrySetResult();
        }
    }

    private async Task VisitAsync(Station station, LotWork lot, Visit visit)
    {
        using var ending = visit;
        Issue? trouble;

        try
        {
            RunningNode.Go(null, visit);
            await Task.Delay(Seconds(_plan.MoveSeconds), _run.Clock, _stop).ConfigureAwait(false);

            lock (_gate)
            {
                station.Began = _run.Elapsed;
                lot.Go(LotState.Running, _run.Elapsed, visit);
                Note(lot);
            }

            trouble = await GoThroughAsync(visit.Step.Scenario, visit).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested)
        {
            return;
        }

        lock (_gate)
        {
            var now = _run.Elapsed;
            station.Lots++;
            station.Busy += now - station.Began!.Value;
            station.Began = null;

            (station.Work, station.Visit, station.Since) = (MachineWork.Idle, null, now);
            PrepareIfForgotten(station);
            lot.Go(trouble is null ? LotState.Waiting : LotState.Held, now, visit, trouble);
            Note(lot);

            if (lot.State == LotState.Waiting)
            {
                _waiting.Add(lot);
            }
            else
            {
                Leave(lot, now);
            }

            Dispatch();
            CheckOver();
        }
    }

    private void Leave(LotWork lot, TimeSpan now)
    {
        _inLine--;

        if (lot.State == LotState.Done)
        {
            _done++;
            _good += lot.Good;
            _bad += lot.Product.LotSize - lot.Good;
            _through += now - lot.ReleasedAt;

            // Only the oldest can be one too many: it was looked at the last time as well.
            if (_done > ILine.MostKept && _lots.FindIndex(known => known.State == LotState.Done) is >= 0 and var oldest)
            {
                _lots.RemoveAt(oldest);
            }
        }

        var left = _left;
        _left = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        left.TrySetResult();
    }

    /// <summary>Has a machine go through a scenario, or lets the time pass that it takes.</summary>
    /// <returns>What went wrong, or nothing.</returns>
    private async Task<Issue?> GoThroughAsync(Id<Scenario>? scenario, Visit visit)
    {
        RunningNode.Go(null, visit);

        if (scenario is not { } id)
        {
            await Task.Delay(Seconds(visit.Seconds), _run.Clock, _stop).ConfigureAwait(false);
            return null;
        }

        if (_run.FindMap(id) is not { } map)
        {
            return IssueKinds.NotInProject.At(new IssueLocation { Endpoint = visit.Machine.Id }, ("what", "scenario"), ("id", id.Value));
        }

        _run.Visits[visit.Machine.Id] = visit;

        try
        {
            await ScenarioRun.RunAsync(_run, map, new Dictionary<string, Cell>(), depth: 1, new Way { Since = _run.Trace.Next }, visit.Token, visit).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!_stop.IsCancellationRequested && visit.Trouble is not null)
        {
            // That is what it says.
        }
        finally
        {
            _run.Visits.TryRemove(new KeyValuePair<Id<Endpoint>, Visit>(visit.Machine.Id, visit));
        }

        return visit.Trouble;
    }

    private static TimeSpan Seconds(decimal seconds) => TimeSpan.FromTicks((long)(Math.Max(0, seconds) * TimeSpan.TicksPerSecond));

    /// <summary>A machine of the line.</summary>
    private sealed class Station(Endpoint machine)
    {
        public Endpoint Machine => machine;

        public MachineWork Work { get; set; }

        public Visit? Visit { get; set; }

        public TimeSpan Since { get; set; }

        /// <summary>Gets or sets when it began with the lot it has.</summary>
        public TimeSpan? Began { get; set; }

        public int Lots { get; set; }

        public TimeSpan Busy { get; set; }

        public Issue? Trouble { get; set; }

        /// <summary>Gets or sets which connection it was made ready on, or nothing if there was none.</summary>
        public int? Connection { get; set; }

        /// <summary>Gets what is in it of each material, and for how many units that is enough.</summary>
        public Dictionary<(string Name, string Code), (string Code, int Left)> Reels { get; } = [];
    }
}
