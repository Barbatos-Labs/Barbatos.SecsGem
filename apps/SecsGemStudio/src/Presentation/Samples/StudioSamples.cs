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
    /// <summary>Gets them.</summary>
    public static IReadOnlyList<StudioSample> All { get; } =
    [
        new(StudioGuides.LotStart, LotStartSample.Make),
        new(StudioGuides.TwoMachines, TwoMachinesSample.Make),
        new(StudioGuides.Trouble, TroubleSample.Make),
    ];
}
