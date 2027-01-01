// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Simulation.Production;

/// <summary>Chance that is the same again for the same seed.</summary>
/// <remarks>
/// Each number comes from what it is for: the seed, the lot, the step, the unit. A generator that everybody takes the
/// next number of would give another one to a lot because another machine was a moment faster.
/// </remarks>
internal static class Dice
{
    /// <summary>Gives a number from nought to one, less than one.</summary>
    public static double Roll(params ReadOnlySpan<long> what)
    {
        ulong state = 0;

        foreach (var part in what)
        {
            state = Mixed(state + 0x9E3779B97F4A7C15 + (ulong)part);
        }

        return (state >> 11) / (double)(1UL << 53);
    }

    /// <summary>Makes a number of a text, the same on every computer and each time.</summary>
    public static long Of(string text)
    {
        var state = 0xCBF29CE484222325;

        foreach (var letter in text)
        {
            state = (state ^ letter) * 0x100000001B3;
        }

        return (long)state;
    }

    // SplitMix64, as its author gave it to everybody.
    private static ulong Mixed(ulong state)
    {
        state = (state ^ (state >> 30)) * 0xBF58476D1CE4E5B9;
        state = (state ^ (state >> 27)) * 0x94D049BB133111EB;
        return state ^ (state >> 31);
    }
}
