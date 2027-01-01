// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Presentation.Editing;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Presentation.Guides;
using Barbatos.SecsGemStudio.Presentation.Messages;
using Barbatos.SecsGemStudio.Presentation.Running;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Presentation.Menus;

/// <summary>Knows what somebody can do with a line of the trace, or with the head of one of its columns.</summary>
public sealed class TraceMenu(
    TraceViewModel trace,
    ScenarioGraphViewModel graph,
    MessagesViewModel messages,
    IFrameReader reader,
    ManualReader manual,
    StudioPages pages,
    IStudioClipboard clipboard,
    Notice notice,
    IStudioTexts texts) : IMenuSource
{
    /// <inheritdoc/>
    public IReadOnlyList<MenuEntry> MenuFor(object? about) => about switch
    {
        TraceRow row => OfRow(row),
        TraceColumn column => OfColumn(column),
        _ => OfAll(),
    };

    private IReadOnlyList<MenuEntry> OfRow(TraceRow row)
    {
        var frame = row.Event as FrameSent is { Kind: FrameKind.Data } data ? data : null;
        var steps = row.Dragged is { } what ? graph.StepsOf(what) : [];

        return MenuEntry.Groups(
            [
                .. GoTo(row),
                .. steps.Count > 0 ? [new MenuEntry(texts["menu.make-step"]) { Children = steps }] : Array.Empty<MenuEntry>(),
                .. CodeOf(row.Event) is { } code ? [new MenuEntry(texts.Fill("menu.explain", ("code", code)), () => manual.Show($"codes/{code}"))] : Array.Empty<MenuEntry>(),
            ],
            frame is null ? [] :
            [
                new MenuEntry(texts["menu.keep"], () =>
                {
                    messages.Keep(frame.Name, reader.ToSml(frame));
                    pages.Show(StudioPage.Messages);
                }),
                new MenuEntry(texts["menu.look-up"], () =>
                {
                    messages.LookUp(frame.Stream, frame.Function);
                    pages.Show(StudioPage.Messages);
                }),
            ],
            [
                frame is null
                    ? new MenuEntry(texts["menu.copy-line"], () => Copy(LineOf(row)))
                    : new MenuEntry(texts["menu.copy"])
                    {
                        Children =
                        [
                            new MenuEntry(texts["menu.as-sml"], () => Copy(reader.ToSml(frame))),

                            // What cannot be read has no other form than the one that says so.
                            new MenuEntry(texts["menu.as-json"], reader.ToJson(frame) is { Length: > 0 } json ? () => Copy(json) : null),
                            new MenuEntry(texts["menu.as-line"], () => Copy(LineOf(row))),
                        ],
                    },
            ],
            [
                .. row.Lot.Length == 0 || trace.OnlyLot == row.Lot ? Array.Empty<MenuEntry>() : [new MenuEntry(texts.Fill("menu.only-lot", ("lot", row.Lot)), () => trace.OnlyLot = row.Lot)],
                .. Only(row.Name),
                .. Only(row.From),
                .. ShowAll(),
            ]);
    }

    /// <summary>The time has three ways to be written, and the others only an order.</summary>
    private IReadOnlyList<MenuEntry> OfColumn(TraceColumn column)
    {
        return MenuEntry.Groups(
            [
                Order(column == TraceColumn.Time ? "menu.oldest-first" : "menu.a-first", isDescending: false),
                Order(column == TraceColumn.Time ? "menu.newest-first" : "menu.z-first", isDescending: true),
            ],
            column != TraceColumn.Time ? [] : [Time("column.time-clock", TraceTime.Clock), Time("column.time-short", TraceTime.Short), Time("column.time-elapsed", TraceTime.Elapsed)]);

        MenuEntry Order(string title, bool isDescending) => new(texts[title], () => trace.SortBy(column, isDescending)) { IsChecked = trace.SortedBy == column && trace.IsDescending == isDescending };

        MenuEntry Time(string title, TraceTime time) => new(texts[title], () => trace.ShownTime = time) { IsChecked = trace.ShownTime == time };
    }

    private IReadOnlyList<MenuEntry> OfAll() => MenuEntry.Groups(
        [
            new MenuEntry(texts["column.steps"], () => trace.ShowsSteps = !trace.ShowsSteps) { IsChecked = trace.ShowsSteps },
            new MenuEntry(texts["column.control"], () => trace.ShowsControl = !trace.ShowsControl) { IsChecked = trace.ShowsControl },
            new MenuEntry(texts["column.follow"], () => trace.IsFollowing = !trace.IsFollowing) { IsChecked = trace.IsFollowing },
        ],
        [
            new MenuEntry(texts["menu.copy-all"], trace.IsEmpty ? null : () => Copy(string.Join(Environment.NewLine, trace.Rows.Select(LineOf)))),
            .. ShowAll(),
        ]);

    private static string LineOf(TraceRow row) => string.Join('\t', row.Time, row.From, row.To, row.Name, row.Text, row.Step).TrimEnd('\t');

    private static string? CodeOf(TraceEvent happened) => happened switch
    {
        IssueNoted noted => noted.Issue.Code,
        RunEnded { Result.Reason: { } reason } => reason.Code,
        _ => null,
    };

    private IEnumerable<MenuEntry> GoTo(TraceRow row) => row.Event.Node is not { } place || row.Step.Length == 0 ? [] :
    [
        new MenuEntry(texts.Fill("menu.go-to", ("what", row.Step)), () =>
        {
            graph.Show(place.Scenario, place.Node);
            pages.Show(StudioPage.Scenario);
        }),
    ];

    private IEnumerable<MenuEntry> Only(string what)
        => what.Length == 0 || trace.Search == what ? [] : [new MenuEntry(texts.Fill("menu.only", ("what", what)), () => trace.Search = what)];

    private IEnumerable<MenuEntry> ShowAll() =>
    [
        .. trace.Search.Length == 0 ? Array.Empty<MenuEntry>() : [new MenuEntry(texts["menu.all-again"], () => trace.Search = string.Empty)],
        .. trace.OnlyLot is null ? Array.Empty<MenuEntry>() : [new MenuEntry(texts["menu.all-lots"], () => trace.OnlyLot = null)],
    ];

    private void Copy(string text)
    {
        if (!clipboard.Put(text))
        {
            notice.Say("menu.no-clipboard");
        }
    }
}
