// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;

namespace Barbatos.SecsGemStudio.Domain;

/// <summary>What somebody wrote into a field: a text, a number, yes or no, or several of them.</summary>
/// <remarks>
/// It has the shapes that JSON has, so that a file and an agent can write it as it is. What a field means is
/// not in the value: the type of the node says that.
/// </remarks>
public abstract record ParameterValue
{
    private protected ParameterValue()
    {
    }

    /// <summary>Makes a text.</summary>
    public static implicit operator ParameterValue(string text) => new TextValue(text);

    /// <summary>Makes a number.</summary>
    public static implicit operator ParameterValue(decimal number) => new NumberValue(number);

    /// <summary>Makes a number.</summary>
    public static implicit operator ParameterValue(int number) => new NumberValue(number);

    /// <summary>Makes yes or no.</summary>
    public static implicit operator ParameterValue(bool flag) => new FlagValue(flag);
}

/// <summary>A text.</summary>
public sealed record TextValue(string Text) : ParameterValue
{
    /// <inheritdoc/>
    public override string ToString() => Text;
}

/// <summary>A number.</summary>
/// <remarks>A decimal, because it has room for each number of eight bytes, where a double has not.</remarks>
public sealed record NumberValue(decimal Number) : ParameterValue
{
    /// <inheritdoc/>
    public override string ToString() => Number.ToString(CultureInfo.InvariantCulture);
}

/// <summary>Yes or no.</summary>
public sealed record FlagValue(bool Flag) : ParameterValue
{
    /// <inheritdoc/>
    public override string ToString() => Flag ? "true" : "false";
}

/// <summary>What a variable of the scenario holds when the node runs.</summary>
public sealed record VariableValue(string Name) : ParameterValue
{
    /// <inheritdoc/>
    public override string ToString() => $"${Name}";
}

/// <summary>Several values, one after the other.</summary>
public sealed record ListValue(ValueList<ParameterValue> Items) : ParameterValue
{
    /// <inheritdoc/>
    public override string ToString() => Items.ToString();
}

/// <summary>Several values with a name each.</summary>
/// <exception cref="ArgumentException">Two of them have one name.</exception>
public sealed record GroupValue(ValueList<Field> Fields) : ParameterValue
{
    /// <summary>Gets the values.</summary>
    public ValueList<Field> Fields { get; init => field = Named(value); } = Named(Fields);

    /// <summary>Gets the value with a name.</summary>
    public ParameterValue? this[string name] => Fields.Find(field => field.Name == name)?.Value;

    /// <inheritdoc/>
    public override string ToString() => $"{{{string.Join(", ", Fields)}}}";

    /// <summary>Sees to it that a name says which one is meant.</summary>
    internal static ValueList<Field> Named(ValueList<Field> fields)
    {
        for (var index = 1; index < fields.Count; index++)
        {
            for (var before = 0; before < index; before++)
            {
                if (fields[before].Name == fields[index].Name)
                {
                    throw new ArgumentException($"There are two fields with the name '{fields[index].Name}'.", nameof(fields));
                }
            }
        }

        return fields;
    }
}

/// <summary>A value and its name.</summary>
public sealed record Field(string Name, ParameterValue Value)
{
    /// <inheritdoc/>
    public override string ToString() => $"{Name}: {Value}";
}
