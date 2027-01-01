// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Production;
using Barbatos.SecsGemStudio.Domain.Validation;

namespace Barbatos.SecsGemStudio.Simulation.Production;

/// <summary>A lot on its way through the line.</summary>
internal sealed class LotWork
{
    private readonly Lock _gate = new();
    private readonly DateTimeOffset _day;
    private readonly List<LotVisit> _visits = [];

    // The step at which each unit came out bad and why, by the place of the unit. A good one has none.
    private readonly (int Step, string Reason)?[] _bad;

    // Those that will be bad after this step. A scenario may ask for them before the step is over.
    private readonly List<BadUnit> _badHere = [];
    private LotInfo? _seen;

    public LotWork(long number, Product product, bool isHot, DateTimeOffset day, TimeSpan now, int step = 0)
    {
        (Number, Product, IsHot, _day, ReleasedAt, Since, Step) = (number, product, isHot, day, now, now, step);
        Id = CodePattern.Fill(product.LotCode, number, day, product.Id);
        _bad = new (int, string)?[product.LotSize];
    }

    public string Id { get; }

    public long Number { get; }

    public Product Product { get; }

    public bool IsHot { get; }

    public TimeSpan ReleasedAt { get; }

    public TimeSpan Since { get; private set; }

    public TimeSpan? Until { get; private set; }

    public LotState State { get; private set; }

    /// <summary>Gets the step it is at, from nought.</summary>
    public int Step { get; private set; }

    public Id<Endpoint>? Machine { get; private set; }

    public Issue? Trouble { get; private set; }

    public Operation Operation => Product.Route[Step];

    /// <summary>Gets how many units are good, or will be after the step it is at.</summary>
    public int Good
    {
        get
        {
            lock (_gate)
            {
                return _bad.Count(bad => bad is null);
            }
        }
    }

    /// <summary>Gets how many machines have had it for the step it is at.</summary>
    public int Attempts
    {
        get
        {
            lock (_gate)
            {
                return _visits.Count(visit => visit.Step == Step);
            }
        }
    }

    /// <summary>Gets how many units come out bad at the step it is at.</summary>
    public int BadHere
    {
        get
        {
            lock (_gate)
            {
                return _badHere.Count;
            }
        }
    }

    /// <summary>Gets the lot as it is now, for whoever wants to show it.</summary>
    public LotInfo Info
    {
        get
        {
            lock (_gate)
            {
                return _seen ??= new LotInfo
                {
                    Id = Id,
                    Number = Number,
                    Product = Product,
                    IsHot = IsHot,
                    State = State,
                    Step = Step,
                    Machine = Machine,
                    Since = Since,
                    Until = Until,
                    ReleasedAt = ReleasedAt,
                    Visits = [.. _visits],
                    Good = _bad.Count(bad => !IsKnown(bad)),
                    Trouble = Trouble,
                };
            }
        }
    }

    public string CodeOf(int unit) => CodePattern.Fill(Product.UnitCode, unit, _day, Product.Id, Id);

    public bool IsGood(int unit)
    {
        lock (_gate)
        {
            return _bad[unit - 1] is null;
        }
    }

    /// <summary>Gets the units that a machine gets, by their places. Those that were bad before stay out of it.</summary>
    /// <param name="all">Whether the bad ones are meant too.</param>
    public int[] UnitsHere(bool all)
    {
        lock (_gate)
        {
            return [.. Enumerable.Range(1, _bad.Length).Where(unit => all || _bad[unit - 1] is not { } bad || bad.Step == Step)];
        }
    }

    public UnitInfo[] Units()
    {
        lock (_gate)
        {
            return [.. _bad.Select((bad, index) => IsKnown(bad) ? new UnitInfo(index + 1, CodeOf(index + 1), bad!.Value.Step, bad.Value.Reason) : new UnitInfo(index + 1, CodeOf(index + 1)))];
        }
    }

    /// <summary>Settles what comes of it at a machine.</summary>
    public void Begin(Visit visit, Func<int, bool> isBad)
    {
        lock (_gate)
        {
            // A lot that goes through a step again begins it as it was before.
            for (var index = 0; index < _bad.Length; index++)
            {
                if (_bad[index] is { } before && before.Step == visit.Index)
                {
                    _bad[index] = null;
                }
            }

            _badHere.Clear();

            for (var unit = 1; unit <= _bad.Length; unit++)
            {
                if (_bad[unit - 1] is null && isBad(unit))
                {
                    MarkBad(unit, visit.Index, string.Empty);
                }
            }
        }
    }

    /// <summary>Takes a unit out because a scenario says so.</summary>
    public void Reject(int unit, string reason)
    {
        lock (_gate)
        {
            // What was bad already has a better reason now, and is not counted twice.
            _badHere.RemoveAll(bad => bad.Unit == unit);

            if (_bad[unit - 1] is not { } before || before.Step == Step)
            {
                MarkBad(unit, Step, reason);
            }

            _seen = null;
        }
    }

    /// <summary>Is somewhere else from now on.</summary>
    public void Go(LotState state, TimeSpan now, Visit? visit = null, Issue? trouble = null)
    {
        lock (_gate)
        {
            if (state == LotState.Running)
            {
                _visits.Add(new LotVisit(Step, visit!.Machine.Id, now, null, [], visit.Materials));
            }
            else if (State == LotState.Running)
            {
                _visits[^1] = _visits[^1] with { To = now, Bad = [.. _badHere.OrderBy(bad => bad.Unit)], Trouble = trouble };

                if (trouble is null)
                {
                    Step++;
                    state = Step < Product.Route.Count ? LotState.Waiting : LotState.Done;
                }
            }

            (State, Since, Machine, Trouble) = (state, now, state is LotState.Moving or LotState.Running or LotState.Held ? visit?.Machine.Id ?? Machine : null, trouble);
            Until = state == LotState.Running ? now + TimeSpan.FromSeconds((double)visit!.Seconds) : null;
            _seen = null;
        }
    }

    /// <summary>Asks whether a unit is bad already. What will be after the step that the lot is at is not yet so.</summary>
    private bool IsKnown((int Step, string Reason)? bad) => bad is { } known && !(State is LotState.Moving or LotState.Running && known.Step == Step);

    private void MarkBad(int unit, int step, string reason)
    {
        _bad[unit - 1] = (step, reason);
        _badHere.Add(new BadUnit(unit, reason));
    }
}
