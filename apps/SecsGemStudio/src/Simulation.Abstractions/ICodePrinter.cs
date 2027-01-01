// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;

namespace Barbatos.SecsGemStudio.Simulation;

/// <summary>What a 2D code looks like.</summary>
public enum CodeSymbol
{
    /// <summary>Data Matrix, which is on chips, on boards and on whatever else has little room.</summary>
    DataMatrix,

    /// <summary>QR.</summary>
    Qr,
}

/// <summary>A 2D code as it is printed: its cells, with the empty border that it needs around it.</summary>
/// <param name="Width">How many cells it has from left to right.</param>
/// <param name="Height">How many from top to bottom.</param>
/// <param name="Cells">Whether each of them is dark, one row after the other.</param>
public sealed record PrintedCode(int Width, int Height, ValueList<bool> Cells)
{
    /// <summary>Asks whether a cell is dark.</summary>
    public bool IsDark(int x, int y) => Cells[(y * Width) + x];
}

/// <summary>Prints a 2D code and reads one.</summary>
public interface ICodePrinter
{
    /// <summary>Draws a text.</summary>
    /// <returns>The code, or null for a text that does not go into one.</returns>
    PrintedCode? Print(string text, CodeSymbol symbol);

    /// <summary>Reads one, as a camera does that looks at it.</summary>
    /// <returns>What is written in it, or null if it cannot be read.</returns>
    string? Read(PrintedCode code);
}
