// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain.Graph;

namespace Barbatos.SecsGemStudio.Domain.Production;

/// <summary>Something that the factory makes, in lots, and the way that a lot of it goes through the machines.</summary>
public sealed record Product
{
    /// <summary>Gets what names it in the project.</summary>
    public required Id<Product> Id { get; init; }

    /// <summary>Gets what people call it. It is what <c>{lot.product}</c> stands for.</summary>
    public required string Name { get; init; }

    /// <summary>Gets how its lots are numbered.</summary>
    /// <remarks>The number goes up over all products, so that two of them can have the same pattern.</remarks>
    public string LotCode { get; init; } = "L{date:yyMMdd}-{number:0000}";

    /// <summary>Gets how many units there are in a lot.</summary>
    public int LotSize { get; init; } = 25;

    /// <summary>Gets what is written on each unit.</summary>
    public string UnitCode { get; init; } = "{lot.id}-{number:000}";

    /// <summary>Gets how many of the lots are of this product, against the shares of the others.</summary>
    public int Share { get; init; } = 1;

    /// <summary>Gets the steps that its lots go through, one after the other.</summary>
    public ValueList<Operation> Route { get; init; } = [];
}

/// <summary>One step of a route: what is done, on one of which machines, and how long that takes.</summary>
public sealed record Operation
{
    /// <summary>Gets what people call it.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the machines that can do it. A lot goes to the first of them that has time.</summary>
    public ValueList<Id<Endpoint>> Machines { get; init; } = [];

    /// <summary>Gets the scenario that each of these machines goes through once, before its first lot.</summary>
    public Id<Scenario>? Preparation { get; init; }

    /// <summary>Gets the scenario that a machine goes through with each lot. Without one the lot only takes its time.</summary>
    public Id<Scenario>? Scenario { get; init; }

    /// <summary>Gets what the machine is told to do with the lot.</summary>
    public string Recipe { get; init; } = string.Empty;

    /// <summary>Gets how many seconds it takes for a lot.</summary>
    public decimal Seconds { get; init; } = 60;

    /// <summary>Gets how many seconds it can take less, or more.</summary>
    public decimal Spread { get; init; }

    /// <summary>Gets how many of a hundred units come out bad.</summary>
    public decimal FailRate { get; init; }

    /// <summary>Gets what goes into the units here.</summary>
    public ValueList<Material> Materials { get; init; } = [];
}

/// <summary>Something that a machine uses up: a spool of wire, a reel of parts, a jar of paste.</summary>
/// <param name="Name">What people call it.</param>
/// <param name="Code">How the lots of it are numbered. Each machine has one of its own, and takes the next when it is empty.</param>
/// <param name="Lasts">For how many units one is enough.</param>
public sealed record Material(string Name, string Code, int Lasts);

/// <summary>From where to where the numbers of a product, a step and the plan go.</summary>
public static class ProductionRange
{
    /// <summary>Gets them, by what the number is called in the files.</summary>
    public static IReadOnlyDictionary<string, (decimal Least, decimal Most)> All { get; } = new Dictionary<string, (decimal, decimal)>
    {
        ["lotSize"] = (1, 1000),
        ["share"] = (0, 1000),
        ["seconds"] = (0.1m, 86400),
        ["spread"] = (0, 86400),
        ["failRate"] = (0, 100),
        ["lasts"] = (1, 1_000_000),
        ["releaseSeconds"] = (0.1m, 86400),
        ["mostLots"] = (1, 500),
        ["lots"] = (1, 1_000_000),
        ["hotRate"] = (0, 100),
        ["moveSeconds"] = (0, 3600),
    };
}

/// <summary>How the factory is kept busy.</summary>
public sealed record ProductionPlan
{
    /// <summary>Gets how many seconds after a lot the next one is let into the line.</summary>
    public decimal ReleaseSeconds { get; init; } = 60;

    /// <summary>Gets how many lots are in the line at the most. The next one waits until one has left.</summary>
    public int MostLots { get; init; } = 12;

    /// <summary>Gets how many lots there are in all, or nothing for a factory that never stops.</summary>
    public int? Lots { get; init; }

    /// <summary>Gets how many of a hundred lots are in a hurry and go before all others.</summary>
    public decimal HotRate { get; init; }

    /// <summary>Gets how many seconds a lot is on its way to a machine.</summary>
    public decimal MoveSeconds { get; init; } = 5;

    /// <summary>Gets the number that everything goes by that is up to chance. With the same one the same happens again.</summary>
    public int Seed { get; init; } = 1;
}
