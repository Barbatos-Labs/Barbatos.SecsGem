// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Production;
using Barbatos.SecsGemStudio.Domain.Validation;

namespace Barbatos.SecsGemStudio.Simulation.Production;

/// <summary>A machine that goes through a scenario because of a route: with a lot, or before its first one.</summary>
/// <remarks>What the scenario has in braces is asked for here, and what is up to chance is settled when it begins.</remarks>
internal sealed class Visit : IDisposable
{
    private readonly CancellationTokenSource _ending;
    private readonly long[] _whose;
    private readonly ConcurrentDictionary<NodeRef, int> _rolls = [];

    private Issue? _trouble;

    /// <summary>Begins one.</summary>
    /// <param name="seed">What chance goes by.</param>
    /// <param name="product">What is made.</param>
    /// <param name="index">Which step of its route, from nought.</param>
    /// <param name="machine">The machine.</param>
    /// <param name="lot">The lot, or nothing before the first.</param>
    /// <param name="cancellationToken">Ends it from outside.</param>
    /// <param name="materials">The lots of what goes into it here.</param>
    public Visit(int seed, Product product, int index, Endpoint machine, LotWork? lot, CancellationToken cancellationToken, ValueList<string>? materials = null)
    {
        _ending = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Token = _ending.Token;
        (Product, Index, Machine, Lot, Materials) = (product, index, machine, lot, materials ?? []);

        // A lot that somebody lets go on has another chance, and not the same one again.
        _whose = [seed, lot?.Number ?? 0, index, lot?.Attempts ?? 0];
        var off = (decimal)((Dice.Roll([.. _whose, -1]) * 2) - 1) * Step.Spread;
        Seconds = decimal.Round(Math.Max(0.1m, Step.Seconds + off), 1);
        lot?.Begin(this, unit => (decimal)Dice.Roll([.. _whose, unit]) * 100 < Step.FailRate);
    }

    public Product Product { get; }

    /// <summary>Gets which step of the route it is for, from nought.</summary>
    public int Index { get; }

    public Operation Step => Product.Route[Index];

    public Endpoint Machine { get; }

    /// <summary>Gets the lot, or nothing before the first one.</summary>
    public LotWork? Lot { get; }

    /// <summary>Gets the lots of what goes into it here.</summary>
    public ValueList<string> Materials { get; }

    /// <summary>Gets how long the machine takes this time.</summary>
    public decimal Seconds { get; }

    /// <summary>Gets a value indicating whether the run is over when something goes wrong here, and not this alone.</summary>
    public bool EndsRun { get; init; }

    /// <summary>Gets what ends it.</summary>
    public CancellationToken Token { get; }

    /// <summary>Gets what went wrong, or nothing.</summary>
    public Issue? Trouble => Volatile.Read(ref _trouble);

    /// <summary>Ends it because something went wrong. The first to say what is the one who is believed.</summary>
    public void Stop(Issue trouble)
    {
        if (Interlocked.CompareExchange(ref _trouble, trouble, null) is null)
        {
            _ending.Cancel();
        }
    }

    /// <inheritdoc/>
    public void Dispose() => _ending.Dispose();

    /// <summary>Gives the next number that a node asks for, from nought to one.</summary>
    /// <remarks>
    /// The machine has no part in it while there is a lot. Which of three that are free a lot gets is up to which was
    /// free a moment earlier, and a second run would have other wires break.
    /// </remarks>
    public double Roll(NodeRef node) => Dice.Roll([.. _whose, Lot is null ? Dice.Of(Machine.Id.Value) : 0, Dice.Of(node.ToString()), _rolls.AddOrUpdate(node, 1, (_, count) => count + 1)]);

    /// <summary>Gives what one of the <see cref="Blanks"/> stands for, or nothing if there is no such thing now.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="unit">The unit that a step is at, if it is at one.</param>
    public ParameterValue? Value(string name, int? unit) => name switch
    {
        "machine.id" => Machine.Id.Value,
        "machine.name" => Machine.Name,
        "step.name" => Step.Name,
        "step.number" => Index + 1,
        "step.recipe" => Step.Recipe,
        _ when Lot is null => null,
        "step.seconds" => Seconds,
        "step.material" => string.Join(", ", Materials),
        "step.good" => Lot.Good,
        "step.bad" => Lot.BadHere,
        "lot.id" => Lot.Id,
        "lot.product" => Product.Name,
        "lot.size" => Product.LotSize,
        "lot.hot" => Lot.IsHot,
        _ when unit is null => null,
        "unit.code" => Lot.CodeOf(unit.Value),
        "unit.number" => unit.Value,
        "unit.good" => Lot.IsGood(unit.Value),
        _ => null,
    };
}
