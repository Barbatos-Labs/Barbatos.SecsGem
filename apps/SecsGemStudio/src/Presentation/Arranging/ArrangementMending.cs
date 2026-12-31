// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;

namespace Barbatos.SecsGemStudio.Presentation.Arranging;

/// <summary>Makes an arrangement one that a window can have, whatever it was.</summary>
/// <remarks>
/// Somebody may have written in the file, and another Studio may have kept it: one that did not have a panel yet, or that
/// has one which this one does not know. Each panel is in it once afterwards, and there is a place for the work.
/// </remarks>
public static class ArrangementMending
{
    private const double Smallest = 60;
    private const double Largest = 10_000;

    /// <summary>How large a part is of which nobody has said it, in units of the screen.</summary>
    private const double Usual = 300;

    /// <summary>Gives every panel one place.</summary>
    /// <param name="arrangement">Where they are.</param>
    /// <param name="closed">Those that are closed and have no place.</param>
    /// <returns>The same arrangement, if there was nothing to mend.</returns>
    public static Arrangement Mend(this Arrangement arrangement, params IEnumerable<StudioPage> closed)
    {
        ArgumentNullException.ThrowIfNull(arrangement);
        ArgumentNullException.ThrowIfNull(closed);
        var (seen, shut) = (new HashSet<StudioPage>(), closed.ToHashSet());
        var inside = Mend(arrangement.Inside, seen, isInside: true);
        List<ArrangedWindow> outside = [];

        foreach (var window in arrangement.Outside)
        {
            var before = seen.ToHashSet();

            if (Mend(window.Inside, seen, isInside: false) is { } part && TabsOf(part).Any(tabs => tabs.Front is not null))
            {
                outside.Add(new ArrangedWindow(Mend(window.Place), part));
                continue;
            }

            // A window in which everything is closed is none. What was in it goes back to where it belongs.
            shut.UnionWith(seen.Except(before));
            seen = before;
        }

        if (inside is null || !TabsOf(inside).Any(tabs => tabs.IsMiddle))
        {
            var middle = new ArrangedTabs { Pages = [], IsMiddle = true };
            inside = inside is null ? middle : new ArrangedSplit { Parts = [Fixed(inside), middle] };
        }

        foreach (var page in StudioPageNames.All.Where(page => !seen.Contains(page)))
        {
            // Beside whatever it is beside in the arrangement that comes with Studio, and otherwise where the work is.
            var home = TabsOf(StandardArrangements.Default.Inside).First(tabs => tabs.Pages.Contains(page));
            var beside = home.Pages.Where(seen.Contains).Select(neighbour => (StudioPage?)neighbour).FirstOrDefault();
            var isClosed = shut.Contains(page);
            var isPlaced = false;

            inside = Change(inside, tabs => beside is { } neighbour ? tabs.Pages.Contains(neighbour) : tabs.IsMiddle, Add);
            outside = [.. outside.Select(window => window with { Inside = Change(window.Inside, tabs => beside is { } neighbour && tabs.Pages.Contains(neighbour), Add) })];
            seen.Add(page);

            ArrangedTabs Add(ArrangedTabs tabs)
            {
                if (isPlaced)
                {
                    return tabs;
                }

                isPlaced = true;
                return tabs with
                {
                    Pages = tabs.Pages.Add(page),
                    Closed = isClosed ? tabs.Closed.Add(page) : tabs.Closed,
                    Front = tabs.Front ?? (isClosed ? null : page),
                };
            }
        }

        var mended = new Arrangement { Inside = inside, Outside = outside.ToValueList(), Window = arrangement.Window is { } place ? Mend(place) : null };
        return mended == arrangement ? arrangement : mended;
    }

    /// <summary>Gives the places of a part in which panels are.</summary>
    public static IEnumerable<ArrangedTabs> TabsOf(ArrangedPart part) => part switch
    {
        ArrangedTabs tabs => [tabs],
        ArrangedSplit split => split.Parts.SelectMany(TabsOf),
        _ => [],
    };

    private static ArrangedPart? Mend(ArrangedPart part, HashSet<StudioPage> seen, bool isInside)
    {
        var size = part switch
        {
            _ when !double.IsFinite(part.Size) || part.Size <= 0 => part.IsFixed ? Usual : 1,
            { IsFixed: true } => Math.Clamp(part.Size, Smallest, Largest),
            _ => Math.Clamp(part.Size, 0.001, Largest),
        };

        switch (part)
        {
            case ArrangedTabs tabs:
                var pages = tabs.Pages.Where(page => Enum.IsDefined(page) && seen.Add(page)).ToValueList();
                var isMiddle = tabs.IsMiddle && isInside;

                if (pages.Count == 0 && !isMiddle)
                {
                    return null;
                }

                var closed = pages.Where(tabs.Closed.Contains).ToValueList();
                var open = pages.Where(page => !closed.Contains(page)).ToList();
                return tabs with
                {
                    Size = size,
                    Pages = pages,
                    Closed = closed,
                    Front = tabs.Front is { } front && open.Contains(front) ? front : open.Count > 0 ? open[0] : null,
                    IsMiddle = isMiddle,
                    IsTucked = tabs.IsTucked && isInside && !isMiddle && open.Count > 0,
                };

            case ArrangedSplit split:
                var parts = split.Parts.Select(inner => Mend(inner, seen, isInside)).OfType<ArrangedPart>().ToValueList();

                switch (parts.Count)
                {
                    case 0:
                        return null;

                    case 1:
                        return parts[0] with { Size = size, IsFixed = split.IsFixed };
                }

                // What has the work in it takes what the others leave, or there is a hole.
                var hasWork = parts.Any(HasWork);
                return split with { Size = size, Parts = parts.Map(inner => hasWork && !HasWork(inner) ? Fixed(inner) : Shared(inner)) };

            default:
                return null;
        }
    }

    private static bool HasWork(ArrangedPart part) => TabsOf(part).Any(tabs => tabs.IsMiddle);

    private static ArrangedPart Fixed(ArrangedPart part) => part.IsFixed ? part : part with { Size = Usual, IsFixed = true };

    private static ArrangedPart Shared(ArrangedPart part) => part.IsFixed ? part with { Size = part.Size / Usual, IsFixed = false } : part;

    private static WindowPlace Mend(WindowPlace place) => new(
        double.IsFinite(place.Left) ? Math.Clamp(place.Left, -100_000, 100_000) : 0,
        double.IsFinite(place.Top) ? Math.Clamp(place.Top, -100_000, 100_000) : 0,
        double.IsFinite(place.Width) ? Math.Clamp(place.Width, 200, Largest) : 800,
        double.IsFinite(place.Height) ? Math.Clamp(place.Height, 120, Largest) : 500,
        place.IsMaximized);

    private static ArrangedPart Change(ArrangedPart part, Func<ArrangedTabs, bool> isIt, Func<ArrangedTabs, ArrangedTabs> change) => part switch
    {
        ArrangedTabs tabs => isIt(tabs) ? change(tabs) : tabs,
        ArrangedSplit split => split with { Parts = split.Parts.Map(inner => Change(inner, isIt, change)) },
        _ => part,
    };
}
