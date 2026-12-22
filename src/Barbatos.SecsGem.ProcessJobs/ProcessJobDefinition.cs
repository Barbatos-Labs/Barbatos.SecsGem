// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ProcessJobs;

/// <summary>What a process job is to be: everything a create says about it.</summary>
public sealed class ProcessJobDefinition
{
    /// <summary>
    /// What to call it - <c>PRJOBID</c>. <see langword="null"/> leaves the name to the machine, which is
    /// what S16F3 does.
    /// </summary>
    public string? ProcessJobId { get; init; }

    /// <summary>The recipe it runs - <c>RCPSPEC</c>.</summary>
    public required string RecipeId { get; init; }

    /// <summary>The material it is for.</summary>
    public ProcessJobMaterial Material { get; init; } = ProcessJobMaterial.None;

    /// <summary>Whether the recipe runs with variable tuning - <c>PRRECIPEMETHOD</c>.</summary>
    public ProcessJobRecipeMethod RecipeMethod { get; init; } = ProcessJobRecipeMethod.RecipeOnly;

    /// <summary>The recipe variables it sets - <c>RCPPARNM</c> and <c>RCPPARVAL</c>.</summary>
    /// <remarks>Only for <see cref="ProcessJobRecipeMethod.WithVariableTuning"/>. The machine refuses a job that says both.</remarks>
    public IReadOnlyList<ProcessJobParameter> Parameters { get; init; } = [];

    /// <summary>Whether the machine starts it once it is set up - <c>PRPROCESSSTART</c>.</summary>
    public bool StartsAutomatically { get; init; } = true;

    /// <summary>The collection events that pause it - <c>PRPAUSEEVENT</c>.</summary>
    public IReadOnlyList<uint> PauseEventIds { get; init; } = [];
}

/// <summary>A name and a value: a recipe variable, or a parameter of a command.</summary>
/// <remarks>
/// <para>
/// The value keeps the format it was given in - a number stays the number it was, and in the same size -
/// because the item allows every format but a list and a recipe is entitled to care which.
/// </para>
/// <para>
/// It is kept as bytes and not as the item: an item belongs to the message it arrived in and goes with
/// it. <see cref="CreateValue"/> makes a new one each time.
/// </para>
/// </remarks>
public sealed class ProcessJobParameter
{
    private readonly byte[] _value;

    /// <summary>Names a parameter and copies its value.</summary>
    /// <param name="name"><c>RCPPARNM</c>, or <c>CPNAME</c>.</param>
    /// <param name="value"><c>RCPPARVAL</c>, or <c>CPVAL</c>. Copied: it stays the caller's.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="value"/> is a list.</exception>
    public ProcessJobParameter(string name, SecsItem value)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(value);

        if (value.IsList)
        {
            throw new ArgumentException("the value of a parameter is not a list.", nameof(value));
        }

        Name = name;
        _value = value.ToByteArray();
    }

    /// <summary>Names a parameter whose value is text.</summary>
    /// <param name="name"><c>RCPPARNM</c>, or <c>CPNAME</c>.</param>
    /// <param name="value">The text.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public ProcessJobParameter(string name, string value)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(value);

        Name = name;

        using var item = SecsItem.A(value);
        _value = item.ToByteArray();
    }

    /// <summary>Reads one back from what <see cref="ToByteArray"/> wrote.</summary>
    internal static ProcessJobParameter FromBytes(string name, ReadOnlyMemory<byte> encoded)
    {
        using var item = SecsItem.Decode(encoded);

        return new ProcessJobParameter(name, item);
    }

    /// <summary>Gets the name - <c>RCPPARNM</c>, or <c>CPNAME</c>.</summary>
    public string Name { get; }

    /// <summary>Makes an item of the value.</summary>
    /// <returns>A new item, which the caller disposes.</returns>
    public SecsItem CreateValue() => SecsItem.Decode(_value);

    /// <summary>Copies the value out as one encoded item, for a snapshot.</summary>
    internal byte[] ToByteArray() => [.. _value];
}
