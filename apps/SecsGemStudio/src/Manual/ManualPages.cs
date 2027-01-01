// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Net;
using System.Text;
using Markdig;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Barbatos.SecsGemStudio.Manual;

/// <summary>Turns the texts of one language into pages that a browser shows without a network.</summary>
/// <remarks>
/// The pages have no script and refer to nothing outside their folder, so they are the same on a computer
/// in a factory that reaches nothing. The texts are Markdown, so that they can be read on GitHub as well.
/// </remarks>
public static class ManualPages
{
    /// <summary>The page that says what each code means. A code is a heading in it.</summary>
    public const string Codes = "errors";

    private const string Style = "manual.css";

    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UsePipeTables()
        .UseAutoIdentifiers(Markdig.Extensions.AutoIdentifiers.AutoIdentifierOptions.GitHub)
        .Build();

    /// <summary>Gets the pages, in the order in which somebody would read them.</summary>
    public static IReadOnlyList<string> Order { get; } =
    [
        "index", "install", "first-lot", "window", "draw", "machine", "line", "faults", "customers", "real-machines", "build-server", "agent", Codes, "words",
    ];

    /// <summary>Makes all pages of one language.</summary>
    /// <param name="texts">The folder of its texts. What it is called is the language, such as "vi-VN".</param>
    /// <param name="output">Where the pages go.</param>
    public static void Make(string texts, string output)
    {
        var language = Path.GetFileName(Path.TrimEndingDirectorySeparator(texts));
        var pages = Order.Select(name => Read(name, Path.Combine(texts, $"{name}.md"))).ToList();
        Directory.CreateDirectory(output);

        for (var index = 0; index < pages.Count; index++)
        {
            Write(output, pages[index].Name, PageOf(language, pages, index));
        }

        foreach (var code in pages.Single(page => page.Name == Codes).Headings.Where(heading => heading.Id.StartsWith("sgs", StringComparison.Ordinal)))
        {
            // Windows opens a file and forgets which place in it was asked for. So each code has a page that leads there.
            Directory.CreateDirectory(Path.Combine(output, "codes"));
            Write(output, $"codes/{code.Text}", $"""
                <!DOCTYPE html>
                <meta charset="utf-8">
                <title>{code.Text}</title>
                <meta http-equiv="refresh" content="0; url=../{Codes}.html#{code.Id}">
                <a href="../{Codes}.html#{code.Id}">{code.Text}</a>
                """);
        }

        using var style = typeof(ManualPages).Assembly.GetManifestResourceStream(Style)!;
        using var file = File.Create(Path.Combine(output, Style));
        style.CopyTo(file);

        foreach (var picture in Directory.EnumerateFiles(texts, "*.png"))
        {
            File.Copy(picture, Path.Combine(output, Path.GetFileName(picture)), overwrite: true);
        }
    }

    private static Page Read(string name, string file)
    {
        var document = Markdown.Parse(File.ReadAllText(file), Pipeline);

        // A text refers to another text, and a page to another page.
        foreach (var link in document.Descendants<LinkInline>().ToList())
        {
            if (link.IsImage)
            {
                // The page shows it smaller than it is. What it says of itself stays with it, and is no text of the link.
                var large = new LinkInline(link.Url!, string.Empty);
                link.ReplaceBy(large, copyChildren: false);
                large.AppendChild(link);
            }
            else if (link.Url is { } url && !url.Contains(':', StringComparison.Ordinal))
            {
                link.Url = url.Replace(".md", ".html", StringComparison.Ordinal);
            }
        }

        var headings = document.Descendants<HeadingBlock>().Select(heading => new Heading(heading.Level, heading.GetAttributes().Id!, TextOf(heading))).ToList();
        return new Page(name, headings.Single(heading => heading.Level == 1).Text, headings, document.ToHtml(Pipeline));
    }

    private static string TextOf(HeadingBlock heading)
        => string.Concat(heading.Inline!.Descendants<LeafInline>().Select(part => part switch
        {
            LiteralInline text => text.Content.ToString(),
            CodeInline code => code.Content,
            _ => string.Empty,
        }));

    private static string PageOf(string language, List<Page> pages, int index)
    {
        var (page, list) = (pages[index], new StringBuilder());

        foreach (var other in pages)
        {
            list.Append(other == page ? "<li class=\"here\">" : "<li>").Append(Link(other));

            // The codes are many and are looked for by their name.
            if (other == page && page.Headings.Where(heading => heading.Level == 2).ToList() is { Count: > 1 } parts)
            {
                list.Append("<ul>").AppendJoin(string.Empty, parts.Select(part => $"<li><a href=\"#{part.Id}\">{Encode(part.Text)}</a></li>")).Append("</ul>");
            }

            list.Append("</li>\n");
        }

        return $"""
            <!DOCTYPE html>
            <html lang="{language}">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width">
            <meta name="color-scheme" content="light dark">
            <title>{Encode(page.Title)} – SecsGemStudio</title>
            <link rel="stylesheet" href="{Style}">
            </head>
            <body>
            <nav>
            <a class="name" href="index.html">SecsGemStudio</a>
            <ul>
            {list}</ul>
            </nav>
            <main>
            {page.Html}
            <footer>{(index > 0 ? Link(pages[index - 1], "before") : "<span></span>")}{(index < pages.Count - 1 ? Link(pages[index + 1], "after") : string.Empty)}</footer>
            </main>
            </body>
            </html>
            """;

        static string Link(Page page, string? kind = null) => $"<a{(kind is null ? string.Empty : $" class=\"{kind}\"")} href=\"{page.Name}.html\">{Encode(page.Title)}</a>";
    }

    private static string Encode(string text) => WebUtility.HtmlEncode(text);

    private static void Write(string output, string name, string page) => File.WriteAllText(Path.Combine(output, $"{name}.html"), page.ReplaceLineEndings("\n"));

    private sealed record Page(string Name, string Title, List<Heading> Headings, string Html);

    private sealed record Heading(int Level, string Id, string Text);
}
