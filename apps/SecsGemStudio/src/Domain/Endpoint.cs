// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain.Equipment;

namespace Barbatos.SecsGemStudio.Domain;

/// <summary>Which side of the conversation somebody is on.</summary>
public enum EndpointRole
{
    /// <summary>The factory's side: a MES, a station controller.</summary>
    Host,

    /// <summary>The machine.</summary>
    Equipment,
}

/// <summary>Who does the talking for it.</summary>
public enum EndpointDrive
{
    /// <summary>Studio does.</summary>
    Simulated,

    /// <summary>A real system outside does, and Studio talks with it.</summary>
    External,
}

/// <summary>What it looks like in the scene. It says nothing about what it can do.</summary>
public enum EndpointArchetype
{
    /// <summary>A plain block.</summary>
    Generic,

    /// <summary>An etcher.</summary>
    Etch,

    /// <summary>A deposition tool.</summary>
    Deposition,

    /// <summary>A scanner or a stepper.</summary>
    Lithography,

    /// <summary>A measuring tool.</summary>
    Metrology,

    /// <summary>A stocker.</summary>
    Stocker,

    /// <summary>A saw or a grinder.</summary>
    Saw,

    /// <summary>A machine that bonds dies or wires.</summary>
    Bonder,

    /// <summary>A molding press.</summary>
    Press,

    /// <summary>A laser that marks units.</summary>
    Marker,

    /// <summary>A tester.</summary>
    Tester,

    /// <summary>A stencil printer.</summary>
    Printer,

    /// <summary>A machine that places parts.</summary>
    Placer,

    /// <summary>An oven that things go through.</summary>
    Oven,

    /// <summary>A wet bench.</summary>
    WetBench,

    /// <summary>An implanter.</summary>
    Implanter,
}

/// <summary>Where something stands on the floor.</summary>
public readonly record struct Placement
{
    /// <summary>Makes one.</summary>
    /// <param name="x">Metres to the right.</param>
    /// <param name="z">Metres towards who is looking.</param>
    /// <param name="rotation">Degrees, seen from above.</param>
    /// <exception cref="ArgumentOutOfRangeException">One of them is not a number that can be drawn or saved.</exception>
    public Placement(double x, double z, double rotation = 0)
    {
        X = Finite.Checked(x);
        Z = Finite.Checked(z);
        Rotation = Finite.Checked(rotation);
    }

    /// <summary>Gets the metres to the right.</summary>
    public double X { get; }

    /// <summary>Gets the metres towards who is looking.</summary>
    public double Z { get; }

    /// <summary>Gets the degrees, seen from above.</summary>
    public double Rotation { get; }
}

/// <summary>A host or a machine.</summary>
public sealed record Endpoint
{
    /// <summary>Gets what names it.</summary>
    public required Id<Endpoint> Id { get; init; }

    /// <summary>Gets what people call it.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the side it is on.</summary>
    public required EndpointRole Role { get; init; }

    /// <summary>Gets who does the talking for it.</summary>
    public EndpointDrive Drive { get; init; }

    /// <summary>Gets what it looks like.</summary>
    public EndpointArchetype Archetype { get; init; }

    /// <summary>Gets where it stands.</summary>
    public Placement Placement { get; init; }

    /// <summary>Gets what the machine has: its variables, events, alarms and commands. A host has none of it.</summary>
    /// <remarks>
    /// An external machine has a definition as well. Studio does not answer from it, but it is where a
    /// scenario finds the numbers of the real one.
    /// </remarks>
    public EquipmentDefinition Definition { get; init; } = EquipmentDefinition.Empty;
}

/// <summary>Numbers that can be drawn and saved.</summary>
internal static class Finite
{
    /// <summary>Gives the number back, if it is one.</summary>
    public static double Checked(double value, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(value))] string? name = null)
        => double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(name, value, "A place needs a number that is finite.");
}
