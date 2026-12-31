// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Domain.Graph;

/// <summary>The colours that a person can give to what is drawn beside the steps.</summary>
/// <remarks>What they mean is for that person to say. The colours of the steps themselves say what a step does.</remarks>
public enum CanvasColour
{
    /// <summary>What a frame has as long as nobody chose.</summary>
    Grey,

    /// <summary>What a note has as long as nobody chose.</summary>
    Yellow,

    /// <summary>Orange.</summary>
    Orange,

    /// <summary>Pink.</summary>
    Pink,

    /// <summary>Green.</summary>
    Green,

    /// <summary>Blue.</summary>
    Blue,
}

/// <summary>A piece of paper on the canvas, with what somebody wrote for whoever reads the scenario.</summary>
/// <remarks>It is no node. Nothing of a run knows of it, so it can be put, moved and thrown away while one goes on.</remarks>
public sealed record Note
{
    /// <summary>How many letters there may be on one.</summary>
    public const int MostLetters = 4000;

    /// <summary>How narrow and how low one can be.</summary>
    public const double SmallestSide = 80;

    /// <summary>How wide and how high one can be.</summary>
    public const double LargestSide = 2000;

    /// <summary>Gets what names it in its scenario.</summary>
    public required Id<Note> Id { get; init; }

    /// <summary>Gets what is on it. Lines are apart by one line feed, whatever they came with.</summary>
    /// <exception cref="ArgumentException">It cannot be shown or saved as it is.</exception>
    public string Text { get; init => field = Checked(value); } = string.Empty;

    /// <summary>Gets its colour.</summary>
    public CanvasColour Colour { get; init; } = CanvasColour.Yellow;

    /// <summary>Gets the node that it is about. It goes where that node goes.</summary>
    public Id<Node>? Node { get; init; }

    /// <summary>Gets where its corner is, at the top on the left.</summary>
    public CanvasPoint Position { get; init; }

    /// <summary>Gets how wide it is.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Nobody could read it, or see anything else.</exception>
    public double Width { get; init => field = Checked(value); } = 220;

    /// <summary>Gets how high it is.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Nobody could read it, or see anything else.</exception>
    public double Height { get; init => field = Checked(value); } = 120;

    private static string Checked(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        text = text.ReplaceLineEndings("\n");

        return text.Length > MostLetters ? throw new ArgumentException($"A note has room for {MostLetters} letters, and this has {text.Length}.")
            : text.Any(letter => char.IsControl(letter) && letter is not ('\n' or '\t')) ? throw new ArgumentException("There is something on the note that is no letter.")
            : text;
    }

    private static double Checked(double side)
        => side is >= SmallestSide and <= LargestSide
            ? side
            : throw new ArgumentOutOfRangeException(nameof(side), side, $"A side of a note is {SmallestSide} to {LargestSide} long.");
}
