// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ControlJobs;

/// <summary>What comes with a control job's command - <c>CPNAME</c> and <c>CPVAL</c>.</summary>
/// <remarks>
/// One, and not a list of them: that is how <c>S16F27</c> is printed. No public source lists the names a
/// command has, so what one means is between the host and the machine.
/// </remarks>
public sealed class ControlJobCommandParameter
{
    private readonly byte[] _value;

    /// <summary>Initialises a parameter.</summary>
    /// <param name="name">What it is called. A name sent as a number is its digits.</param>
    /// <param name="value">What it is. Copied, so the item is still the caller's.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The name is empty, or the value is a list, which <c>CPVAL</c> never is.</exception>
    public ControlJobCommandParameter(string name, SecsItem value)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(value);

        if (value.IsList)
        {
            throw new ArgumentException("CPVAL is one value and not a list.", nameof(value));
        }

        Name = name;
        _value = value.ToByteArray();
    }

    /// <summary>Gets what it is called - <c>CPNAME</c>.</summary>
    public string Name { get; }

    /// <summary>Creates the value as an item - <c>CPVAL</c>.</summary>
    /// <returns>A new item, which is the caller's to dispose.</returns>
    public SecsItem CreateValue() => SecsItem.Decode(_value);
}
