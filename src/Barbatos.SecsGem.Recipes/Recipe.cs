// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.Recipes;

/// <summary>A recipe: what it is called, what is said about it, and what is in it.</summary>
/// <remarks>It owns everything in it, so it can be kept, and sent more than once.</remarks>
public sealed class Recipe
{
    /// <summary>What it is called, with where it is - <c>RCPSPEC</c>.</summary>
    /// <remarks>
    /// An object specifier, like those of <see cref="ObjectName"/>: <c>namespace&gt;recipe&gt;</c>, or the
    /// recipe's identifier by itself.
    /// </remarks>
    public required string Specification { get; init; }

    /// <summary>What is said about it - <c>RCPATTRID</c> and <c>RCPATTRDATA</c>.</summary>
    public IReadOnlyList<RecipeAttribute> Attributes { get; init; } = [];

    /// <summary>What is in it - <c>RCPBODY</c>.</summary>
    public required RecipeBody Body { get; init; }

    /// <summary>Gets the recipe's own identifier, without where it is - <c>RCPID</c>.</summary>
    /// <remarks>
    /// The last object of <see cref="Specification"/>, or all of it when there is no <c>&gt;</c> in it. A
    /// machine may give a recipe another identifier, and says so when it takes it.
    /// </remarks>
    public string Id => GetId(Specification);

    /// <summary>Returns the specification and the length.</summary>
    /// <returns>For example <c>PROD&gt;ETCH-7&gt; (18 byte(s))</c>.</returns>
    public override string ToString() => $"{Specification} ({Body})";

    internal static string GetId(string specification)
        => specification.Contains('>', StringComparison.Ordinal)
            && ObjectName.TryParse(specification.TrimEnd(), out var path)
            && path.Count > 0
                ? path[^1].ObjectId
                : specification.TrimEnd();
}

/// <summary>One thing that is said about a recipe - <c>RCPATTRID</c> and <c>RCPATTRDATA</c>.</summary>
/// <remarks>
/// The value can be anything, a list too, and keeps the format it was given in. It is kept as bytes and not as
/// the item, because an item belongs to the message it arrived in and goes with it.
/// </remarks>
public sealed class RecipeAttribute
{
    private readonly byte[] _value;

    /// <summary>Names an attribute and copies its value.</summary>
    /// <param name="name"><c>RCPATTRID</c>.</param>
    /// <param name="value"><c>RCPATTRDATA</c>. Copied: it stays the caller's.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public RecipeAttribute(string name, SecsItem value)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(value);

        Name = name;
        _value = value.ToByteArray();
    }

    /// <summary>Names an attribute whose value is text.</summary>
    /// <param name="name"><c>RCPATTRID</c>.</param>
    /// <param name="value">The text.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public RecipeAttribute(string name, string value)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(value);

        Name = name;

        using var item = SecsItem.A(value);
        _value = item.ToByteArray();
    }

    internal RecipeAttribute(string name, byte[] value)
    {
        Name = name;
        _value = value;
    }

    /// <summary>Gets the name.</summary>
    public string Name { get; }

    internal ReadOnlyMemory<byte> Bytes => _value;

    /// <summary>Makes an item of the value.</summary>
    /// <returns>A new item, which the caller disposes.</returns>
    public SecsItem CreateValue() => SecsItem.Decode(_value);
}

/// <summary>A value for one of a recipe's variables - <c>RCPPARNM</c> and <c>RCPPARVAL</c>.</summary>
/// <remarks>The value keeps the format it was given in, which can be any but a list.</remarks>
public sealed class RecipeParameter
{
    private readonly byte[] _value;

    /// <summary>Names a variable and copies its value.</summary>
    /// <param name="name"><c>RCPPARNM</c>.</param>
    /// <param name="value"><c>RCPPARVAL</c>. Copied: it stays the caller's.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="value"/> is a list.</exception>
    public RecipeParameter(string name, SecsItem value)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(value);

        if (value.IsList)
        {
            throw new ArgumentException("The value of a recipe's variable is not a list.", nameof(value));
        }

        Name = name;
        _value = value.ToByteArray();
    }

    /// <summary>Names a variable whose value is text.</summary>
    /// <param name="name"><c>RCPPARNM</c>.</param>
    /// <param name="value">The text.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public RecipeParameter(string name, string value)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(value);

        Name = name;

        using var item = SecsItem.A(value);
        _value = item.ToByteArray();
    }

    internal RecipeParameter(string name, byte[] value)
    {
        Name = name;
        _value = value;
    }

    /// <summary>Gets the name.</summary>
    public string Name { get; }

    /// <summary>Gets what the value may be - <c>RCPPARRULE</c>. Goes with S15F25 and with no other message.</summary>
    /// <remarks>How a rule is written is not in E5. It goes as it is.</remarks>
    public string Rule { get; init; } = string.Empty;

    internal ReadOnlyMemory<byte> Bytes => _value;

    /// <summary>Makes an item of the value.</summary>
    /// <returns>A new item, which the caller disposes.</returns>
    public SecsItem CreateValue() => SecsItem.Decode(_value);
}

/// <summary>A recipe to be used, and what its variables are to be.</summary>
public sealed class RecipeSelection
{
    /// <summary>Which recipe - <c>RCPID</c>.</summary>
    public required string RecipeId { get; init; }

    /// <summary>The variables it sets. A variable that is not here keeps the value the recipe gives it.</summary>
    public IReadOnlyList<RecipeParameter> Parameters { get; init; } = [];
}

/// <summary>A named part of a managed recipe that is made of attributes.</summary>
public sealed class RecipeSection
{
    /// <summary>What the part is called - <c>RCPSECNM</c>.</summary>
    /// <remarks>One of the two sources gives <c>Generic</c> and <c>ASDS</c> as the names. The other gives none.</remarks>
    public required string Name { get; init; }

    /// <summary>What it says.</summary>
    public IReadOnlyList<RecipeAttribute> Attributes { get; init; } = [];
}

/// <summary>The parts of a managed recipe, or some of them: what S15F15 and F18 carry.</summary>
public sealed class RecipeContents
{
    /// <summary>The attributes that are the same for every agent. <see langword="null"/> when they are not part of it.</summary>
    public RecipeSection? Generic { get; init; }

    /// <summary>The body. <see langword="null"/> when it is not part of it.</summary>
    public RecipeBody? Body { get; init; }

    /// <summary>What is said for one agent, or for each. <see langword="null"/> when that is not part of it.</summary>
    public IReadOnlyList<RecipeSection>? AgentSpecific { get; init; }

    /// <summary>Gets the item that is there and should not be, or the other way round. Null when all is well.</summary>
    internal string? FindMismatch(RecipeSectionCode sections)
        => (Generic is not null) != sections.HasGeneric() ? "RCPSECNM"
            : (Body is not null) != sections.HasBody() ? "RCPBODY"
            : (AgentSpecific is not null) != sections.HasAgents() ? "RCPSECNM"
            : (sections.HasOneAgent() && AgentSpecific!.Count != 1) ? "RCPSECNM"
            : null;
}
