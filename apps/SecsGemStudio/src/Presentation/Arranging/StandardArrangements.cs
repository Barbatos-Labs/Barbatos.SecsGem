// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;

namespace Barbatos.SecsGemStudio.Presentation.Arranging;

/// <summary>An arrangement that comes with Studio.</summary>
/// <param name="Key">The key of what it is called.</param>
/// <param name="Where">Where the panels are.</param>
public sealed record StandardArrangement(string Key, Arrangement Where);

/// <summary>The arrangements that come with Studio.</summary>
public static class StandardArrangements
{
    /// <summary>Gets the one that Studio has until somebody moves something: a bit of everything.</summary>
    public static Arrangement Default { get; } = new()
    {
        Inside = Columns(
            Rows(
                Share(5, Tabs(StudioPage.Project, StudioPage.Steps, StudioPage.Messages)),
                Share(3, Tabs(StudioPage.Guide))) with
            {
                Size = 300,
                IsFixed = true,
            },
            Rows(
                Columns(
                    Rows(
                        Share(5, Middle(StudioPage.Floor)),
                        Share(6, Middle(StudioPage.Scenario, StudioPage.Machine, StudioPage.Production, StudioPage.Customers))),
                    Fixed(320, Tabs(StudioPage.Details))),
                Fixed(230, Tabs(StudioPage.Trace, StudioPage.Lots, StudioPage.Issues, StudioPage.Agents)))),
    };

    /// <summary>Gets the others, each for one kind of work.</summary>
    public static IReadOnlyList<StandardArrangement> All { get; } =
    [
        // The drawing has all the room there is, and what happens in a run comes up when somebody points at it.
        new("view.drawing", new Arrangement
        {
            Inside = Columns(
                Rows(
                    Share(2, Tabs(StudioPage.Steps, StudioPage.Messages, StudioPage.Project)),
                    Tabs(StudioPage.Guide)) with
                {
                    Size = 300,
                    IsFixed = true,
                },
                Rows(
                    Columns(
                        Middle(StudioPage.Scenario, StudioPage.Floor, StudioPage.Machine, StudioPage.Production, StudioPage.Customers),
                        Fixed(320, Tabs(StudioPage.Details))),
                    Fixed(230, Tabs(StudioPage.Issues, StudioPage.Trace, StudioPage.Lots, StudioPage.Agents)) with { IsTucked = true })),
        }),

        // The machines are large, and below them is what they say.
        new("view.watching", new Arrangement
        {
            Inside = Columns(
                Fixed(300, Tabs(StudioPage.Project, StudioPage.Steps, StudioPage.Messages)) with { IsTucked = true },
                Rows(
                    Middle(StudioPage.Floor, StudioPage.Scenario, StudioPage.Machine, StudioPage.Production, StudioPage.Customers),
                    Fixed(300, Tabs(StudioPage.Lots, StudioPage.Trace, StudioPage.Issues, StudioPage.Agents))),
                Rows(
                    Share(2, Tabs(StudioPage.Details)),
                    Tabs(StudioPage.Guide)) with
                {
                    Size = 320,
                    IsFixed = true,
                }),
        }),

        // The drawing and the trace are side by side, because a line of the one is a step of the other.
        new("view.debugging", new Arrangement
        {
            Inside = Columns(
                Fixed(300, Tabs(StudioPage.Project, StudioPage.Steps, StudioPage.Messages)) with { IsTucked = true },
                Rows(
                    Share(6, Middle(StudioPage.Scenario, StudioPage.Machine, StudioPage.Production, StudioPage.Customers)),
                    Share(4, Middle(StudioPage.Floor, StudioPage.Guide))),
                Rows(
                    Share(6, Tabs(StudioPage.Trace, StudioPage.Lots, StudioPage.Issues, StudioPage.Agents)),
                    Share(4, Tabs(StudioPage.Details))) with
                {
                    Size = 480,
                    IsFixed = true,
                }),
        }),
    ];

    private static ArrangedSplit Columns(params ReadOnlySpan<ArrangedPart> parts) => new() { Parts = ValueList.Create(parts) };

    private static ArrangedSplit Rows(params ReadOnlySpan<ArrangedPart> parts) => new() { Parts = ValueList.Create(parts), IsRows = true };

    private static ArrangedTabs Tabs(params ReadOnlySpan<StudioPage> pages) => new() { Pages = ValueList.Create(pages), Front = pages[0] };

    private static ArrangedTabs Middle(params ReadOnlySpan<StudioPage> pages) => Tabs(pages) with { IsMiddle = true };

    private static ArrangedTabs Share(double size, ArrangedTabs tabs) => tabs with { Size = size };

    private static ArrangedTabs Fixed(double size, ArrangedTabs tabs) => tabs with { Size = size, IsFixed = true };
}
