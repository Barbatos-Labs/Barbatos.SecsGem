// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using System.Text.RegularExpressions;
using Barbatos.SecsGemStudio.Domain;
using Markdig;
using Markdig.Extensions.Tables;
using Markdig.Extensions.TaskLists;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Barbatos.SecsGemStudio.Presentation.Updating;

/// <summary>What a piece of the notes is.</summary>
public enum NoteKind
{
    /// <summary>A paragraph.</summary>
    Text,

    /// <summary>A heading. Its level is 1 for the largest.</summary>
    Heading,

    /// <summary>A line of a list. Its level is 1 for the outermost.</summary>
    Item,

    /// <summary>Something to be read as it stands.</summary>
    Code,

    /// <summary>What somebody else has said.</summary>
    Quote,

    /// <summary>A line between two parts.</summary>
    Rule,
}

/// <summary>A piece of the notes.</summary>
/// <param name="Kind">What it is.</param>
/// <param name="Level">How far in, or how large.</param>
/// <param name="Mark">What is in front of it, such as "•" or "2.".</param>
/// <param name="Parts">What it says.</param>
public sealed record NoteBlock(NoteKind Kind, int Level, string Mark, ValueList<NotePart> Parts);

/// <summary>Some words of the notes.</summary>
/// <param name="Text">The words.</param>
public sealed record NotePart(string Text)
{
    /// <summary>Gets a value indicating whether they stand out.</summary>
    public bool IsBold { get; init; }

    /// <summary>Gets a value indicating whether they lean.</summary>
    public bool IsItalic { get; init; }

    /// <summary>Gets a value indicating whether they are something to type.</summary>
    public bool IsCode { get; init; }

    /// <summary>Gets where they lead, or null.</summary>
    public Uri? Link { get; init; }
}

/// <summary>Reads the notes of a release, which are written for a page on GitHub, for a window.</summary>
/// <remarks>
/// Notes can be in more than one language. What comes after a line with <c>&lt;!-- vi-VN --&gt;</c> is for whoever reads
/// that one, up to the next line of that kind, and what comes before the first is for everybody. GitHub shows all of
/// it and none of those lines.
/// </remarks>
public static partial class ReleaseNotes
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().UsePipeTables().UseTaskLists().UseAutoLinks().UseEmphasisExtras().Build();

    /// <summary>Reads the notes.</summary>
    /// <param name="markdown">The notes.</param>
    /// <param name="culture">The language of the reader.</param>
    public static ValueList<NoteBlock> Read(string? markdown, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        List<NoteBlock> blocks = [];
        Add(Markdown.Parse(For(markdown ?? string.Empty, culture.Name), Pipeline), blocks, NoteKind.Text, 0);
        return blocks.ToValueList();
    }

    private static string For(string markdown, string culture)
    {
        var parts = Language().Split(markdown.ReplaceLineEndings("\n"));

        // What was between two of them is at every second place, with the language before it.
        var languages = Enumerable.Range(0, parts.Length / 2).Select(index => (Name: parts[(2 * index) + 1], Text: parts[(2 * index) + 2])).ToList();
        var name = languages.Any(language => Is(language.Name, culture)) ? culture : languages.FirstOrDefault().Name;
        return string.Join("\n\n", languages.Where(language => Is(language.Name, name)).Select(language => language.Text).Prepend(parts[0]));

        static bool Is(string one, string? other) => string.Equals(one, other, StringComparison.OrdinalIgnoreCase);
    }

    private static void Add(ContainerBlock from, List<NoteBlock> to, NoteKind kind, int level)
    {
        foreach (var block in from)
        {
            switch (block)
            {
                case HeadingBlock heading:
                    Say(NoteKind.Heading, heading.Level, string.Empty, Parts(heading.Inline));
                    break;

                case ParagraphBlock paragraph:
                    Say(kind, level, string.Empty, Parts(paragraph.Inline));
                    break;

                case ListBlock list:
                    var number = int.TryParse(list.OrderedStart, NumberStyles.None, CultureInfo.InvariantCulture, out var start) ? start : 1;

                    foreach (var item in list.OfType<ListItemBlock>())
                    {
                        var first = to.Count;
                        Add(item, to, NoteKind.Item, level + 1);

                        // Only the first line of an item has the mark. What else is in it stands below that.
                        if (to.Count > first && to[first].Kind == NoteKind.Item && to[first].Level == level + 1)
                        {
                            to[first] = to[first] with { Mark = list.IsOrdered ? string.Create(CultureInfo.InvariantCulture, $"{number}.") : "•" };
                        }

                        number++;
                    }

                    break;

                case QuoteBlock quote:
                    Add(quote, to, NoteKind.Quote, level);
                    break;

                case Table table:
                    foreach (var row in table.OfType<TableRow>())
                    {
                        List<NotePart> cells = [];

                        foreach (var cell in row.OfType<TableCell>())
                        {
                            if (cells.Count > 0)
                            {
                                cells.Add(new NotePart(" – "));
                            }

                            cells.AddRange(cell.OfType<ParagraphBlock>().SelectMany(paragraph => Parts(paragraph.Inline)).Select(part => row.IsHeader ? part with { IsBold = true } : part));
                        }

                        Say(NoteKind.Item, level + 1, string.Empty, cells);
                    }

                    break;

                case ThematicBreakBlock:
                    to.Add(new NoteBlock(NoteKind.Rule, 0, string.Empty, []));
                    break;

                case HtmlBlock:
                    // A remark to whoever writes them, or something that only a browser can show.
                    break;

                case CodeBlock code:
                    Say(NoteKind.Code, level, string.Empty, [new NotePart(code.Lines.ToString()) { IsCode = true }]);
                    break;

                case ContainerBlock container:
                    Add(container, to, kind, level);
                    break;
            }
        }

        void Say(NoteKind what, int far, string mark, IEnumerable<NotePart> parts)
        {
            if (parts.ToValueList() is { Count: > 0 } said && said.Any(part => !string.IsNullOrWhiteSpace(part.Text)))
            {
                to.Add(new NoteBlock(what, far, mark, said));
            }
        }
    }

    private static List<NotePart> Parts(ContainerInline? inlines)
    {
        List<NotePart> parts = [];
        Go(inlines, new NotePart(string.Empty));
        return parts;

        void Go(ContainerInline? container, NotePart like)
        {
            foreach (var inline in container ?? Enumerable.Empty<Inline>())
            {
                switch (inline)
                {
                    case LiteralInline literal:
                        Say(literal.Content.ToString(), like);
                        break;

                    case CodeInline code:
                        Say(code.Content, like with { IsCode = true });
                        break;

                    case HtmlEntityInline entity:
                        Say(entity.Transcoded.ToString(), like);
                        break;

                    case LineBreakInline line:
                        Say(line.IsHard ? "\n" : " ", like);
                        break;

                    case TaskList task:
                        Say(task.Checked ? "☑" : "☐", like);
                        break;

                    case AutolinkInline auto:
                        Say(auto.Url, like with { Link = auto.IsEmail ? null : Where(auto.Url) });
                        break;

                    case LinkInline link:
                        // A picture is on the page. Here there is what it is called, and that leads to it.
                        var before = parts.Count;
                        Go(link, like with { Link = Where(link.Url) });

                        if (parts.Count == before && Where(link.Url) is { } bare)
                        {
                            Say(bare.ToString(), like with { Link = bare });
                        }

                        break;

                    case EmphasisInline emphasis:
                        Go(emphasis, emphasis.DelimiterChar is '*' or '_' ? emphasis.DelimiterCount == 1 ? like with { IsItalic = true } : like with { IsBold = true } : like);
                        break;

                    case ContainerInline other:
                        Go(other, like);
                        break;
                }
            }
        }

        void Say(string text, NotePart like)
        {
            // One run of words is one part, however it was found.
            if (parts.Count > 0 && parts[^1] with { Text = string.Empty } == like)
            {
                parts[^1] = parts[^1] with { Text = parts[^1].Text + text };
            }
            else if (text.Length > 0)
            {
                parts.Add(like with { Text = text });
            }
        }
    }

    /// <summary>Gets where a link leads. A browser is started with it, so it is a page or nothing.</summary>
    private static Uri? Where(string? link)
        => Uri.TryCreate(link, UriKind.Absolute, out var address) && (address.Scheme == Uri.UriSchemeHttps || address.Scheme == Uri.UriSchemeHttp) ? address : null;

    [GeneratedRegex(@"^[ \t]*<!--[ \t]*([a-z]{2}-[A-Z]{2})[ \t]*-->[ \t]*$", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex Language();
}
