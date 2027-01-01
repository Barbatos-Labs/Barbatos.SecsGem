// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Presentation.Guides;

namespace Barbatos.SecsGemStudio.Presentation.Samples;

/// <summary>A project to begin with, and what to do with it.</summary>
/// <param name="Guide">What to do with it.</param>
/// <param name="Make">Makes it, in the language of whoever opens it.</param>
public sealed record StudioSample(Guide Guide, Func<IStudioTexts, SimulationProject> Make)
{
    /// <summary>Gets what it is called where one is chosen.</summary>
    public string Key => Guide.Key;

    /// <summary>Gets the key of its name.</summary>
    public string Title => $"guide.{Key}.title";

    /// <summary>Gets the key of what it shows.</summary>
    public string About => $"guide.{Key}.about";
}

/// <summary>The samples, in the order in which somebody learns from them.</summary>
public static class StudioSamples
{
    /// <summary>Gets the short ones, each with one scenario at a time to learn from.</summary>
    public static IReadOnlyList<StudioSample> Lessons { get; } =
    [
        new(StudioGuides.LotStart, LotStartSample.Make),
        new(StudioGuides.TwoMachines, TwoMachinesSample.Make),
        new(StudioGuides.Trouble, TroubleSample.Make),
    ];

    /// <summary>Gets the factories, where lot after lot goes from machine to machine.</summary>
    public static IReadOnlyList<StudioSample> Factories { get; } =
    [
        new(StudioGuides.Packaging, PackagingSample.Make),
        new(StudioGuides.Wafers, WafersSample.Make),
        new(StudioGuides.Boards, BoardsSample.Make),
    ];

    /// <summary>Gets all of them.</summary>
    public static IReadOnlyList<StudioSample> All { get; } = [.. Lessons, .. Factories];
}
