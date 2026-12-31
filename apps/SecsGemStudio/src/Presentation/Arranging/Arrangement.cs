// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;

namespace Barbatos.SecsGemStudio.Presentation.Arranging;

/// <summary>Where all panels of the window are.</summary>
/// <remarks>
/// It says nothing of whatever draws them, so it can be kept, compared and mended where there is no window, and what
/// somebody has kept outlives a change of the library that they are drawn with.
/// </remarks>
public sealed record Arrangement
{
    /// <summary>Gets what is in the window itself.</summary>
    public required ArrangedPart Inside { get; init; }

    /// <summary>Gets the panels that have windows of their own.</summary>
    public ValueList<ArrangedWindow> Outside { get; init; } = [];

    /// <summary>Gets where the window itself is, or null if that is no part of it.</summary>
    public WindowPlace? Window { get; init; }
}

/// <summary>Where a window is on the screens.</summary>
/// <param name="Left">How far from the left, in units that do not depend on the screen.</param>
/// <param name="Top">How far from the top.</param>
/// <param name="Width">How wide it is while it does not fill its screen.</param>
/// <param name="Height">How high it is then.</param>
/// <param name="IsMaximized">Whether it fills its screen.</param>
public sealed record WindowPlace(double Left, double Top, double Width, double Height, bool IsMaximized = false);

/// <summary>Panels in a window of their own, to be put on another screen.</summary>
/// <param name="Place">Where it is.</param>
/// <param name="Inside">What is in it.</param>
public sealed record ArrangedWindow(WindowPlace Place, ArrangedPart Inside);

/// <summary>A part of a window: panels behind one another, or more parts beside one another.</summary>
public abstract record ArrangedPart
{
    /// <summary>Gets how large it is in the direction in which its neighbours are: units of the screen if it is fixed, and otherwise its share of what the others leave.</summary>
    /// <remarks>
    /// Where some of the parts have the work in them, these share what the others leave: with a larger window it is the
    /// drawing that gets larger, and not the lists beside it. Where none has, all of them share.
    /// </remarks>
    public double Size { get; init; } = 1;

    /// <summary>Gets a value indicating whether it keeps its size when the window gets another one.</summary>
    public bool IsFixed { get; init; }
}

/// <summary>Parts beside one another, or above one another.</summary>
public sealed record ArrangedSplit : ArrangedPart
{
    /// <summary>Gets a value indicating whether they are above one another.</summary>
    public bool IsRows { get; init; }

    /// <summary>Gets the parts, from the left or from the top.</summary>
    public required ValueList<ArrangedPart> Parts { get; init; }
}

/// <summary>Panels in one place, of which one is seen.</summary>
public sealed record ArrangedTabs : ArrangedPart
{
    /// <summary>Gets the panels in their order. Those that are closed are among them, so that they come back to where they were.</summary>
    public required ValueList<StudioPage> Pages { get; init; }

    /// <summary>Gets those of them that are closed.</summary>
    public ValueList<StudioPage> Closed { get; init; } = [];

    /// <summary>Gets the one that is seen, or null if all of them are closed.</summary>
    public StudioPage? Front { get; init; }

    /// <summary>Gets a value indicating whether the work is here. There is always such a place, also with nothing in it, and there can be more of them.</summary>
    public bool IsMiddle { get; init; }

    /// <summary>Gets a value indicating whether only their names are seen, at the edge of the window, until somebody points at one.</summary>
    public bool IsTucked { get; init; }
}
