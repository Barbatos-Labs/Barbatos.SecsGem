// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGemStudio.Presentation.Updating;

namespace Barbatos.SecsGemStudio.Presentation.UnitTests;

public sealed class ReleaseNotesTests
{
    [Fact]
    public void EverythingThatNotesHaveIsRead()
    {
        const string Notes = """
            # Lots that never end

            A machine works **on and on**, with *one* lot after the `next`.
            This is the same paragraph.

            - [x] first
              - inside
            - second, see [the manual](https://example.org/manual)

              still second
            3. three
            4. four

            > It works.

            ```json
            { "lot": 1 }
            ```

            ---

            | Line | Machines |
            | --- | --- |
            | SMT | 9 |

            ![A picture](https://example.org/a.png) &amp; https://example.org/b
            """;

        Assert.Equal(
            [
                "Heading 1: Lots that never end",
                "Text 0: A machine works |b:on and on|, with |i:one| lot after the |c:next|. This is the same paragraph.",
                "Item 1 •: ☑ first",
                "Item 2 •: inside",
                "Item 1 •: second, see |the manual>https://example.org/manual",
                "Item 1: still second",
                "Item 1 3.: three",
                "Item 1 4.: four",
                "Quote 0: It works.",
                "Code 0: c:{ \"lot\": 1 }",
                "Rule 0: ",
                "Item 1: b:Line| – |b:Machines",
                "Item 1: SMT| – |9",
                "Text 0: A picture>https://example.org/a.png| & |https://example.org/b>https://example.org/b",
            ],
            ReleaseNotes.Read(Notes, new CultureInfo("en-US")).Select(Say));
    }

    /// <summary>A page on GitHub is written by whoever may write there, and a link in it is followed with a browser.</summary>
    [Theory]
    [InlineData("[here](file:///c:/windows/system32/calc.exe)", "here")]
    [InlineData("[here](javascript:alert(1))", "here")]
    [InlineData("[here](../docs/x.md)", "here")]
    [InlineData("<script>alert(1)</script>", "")]
    [InlineData("a <b>c</b>", "a c")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void NothingButAPageIsLinked(string? notes, string text)
    {
        var blocks = ReleaseNotes.Read(notes, new CultureInfo("en-US"));

        Assert.Equal(text, string.Concat(blocks.SelectMany(block => block.Parts).Select(part => part.Text)));
        Assert.All(blocks.SelectMany(block => block.Parts), part => Assert.Null(part.Link));
    }

    [Theory]
    [InlineData("vi-VN", "All.|Tiếng Việt.|Hết.")]
    [InlineData("en-US", "All.|English.")]
    [InlineData("ko-KR", "All.|English.")]
    public void EveryReaderHasTheirLanguage(string culture, string text)
    {
        const string Notes = "All.\r\n\r\n<!-- en-US -->\r\n\r\nEnglish.\r\n\r\n  <!--vi-VN-->\r\nTiếng Việt.\r\n<!-- vi-VN -->\r\nHết.\r\n";

        Assert.Equal(text, string.Join('|', ReleaseNotes.Read(Notes, new CultureInfo(culture)).SelectMany(block => block.Parts).Select(part => part.Text)));
    }

    [Fact]
    public void NotesInOneLanguageAreForEverybody()
        => Assert.Equal("Only this.", Assert.Single(ReleaseNotes.Read("Only this.\n\n<!-- a remark -->", new CultureInfo("vi-VN"))).Parts[0].Text);

    /// <summary>Every version has something to say, and says the same in both languages.</summary>
    [Fact]
    public void WhatStudioSaysOfItselfIsInBothLanguages()
    {
        // The file where the manual is has the way to the rest of Studio.
        var studio = Directory.GetParent(ManualTests.Docs)!.FullName;
        var version = System.Xml.Linq.XDocument.Load(Path.Combine(studio, "Directory.Build.props")).Descendants("Version").Single().Value;
        Assert.True(File.Exists(Path.Combine(studio, "release-notes", $"{version}.md")), $"Nobody has written what is new in {version}.");

        foreach (var file in Directory.EnumerateFiles(Path.Combine(studio, "release-notes")))
        {
            var notes = File.ReadAllText(file);
            var (english, vietnamese) = (ReleaseNotes.Read(notes, new CultureInfo("en-US")), ReleaseNotes.Read(notes, new CultureInfo("vi-VN")));

            Assert.True(english.Count > 0, file);
            Assert.NotEqual(english, vietnamese);
            Assert.Equal(english.Select(Shape), vietnamese.Select(Shape));
        }

        static string Shape(NoteBlock block) => $"{block.Kind} {block.Level} {string.Join('|', block.Parts.Where(part => part.IsCode || part.Link is not null).Select(part => $"{(part.IsCode ? part.Text : "")}{part.Link}"))}";
    }

    private static string Say(NoteBlock block)
        => $"{block.Kind} {block.Level}{(block.Mark.Length > 0 ? $" {block.Mark}" : "")}: {string.Join('|', block.Parts.Select(part => $"{(part.IsBold ? "b:" : "")}{(part.IsItalic ? "i:" : "")}{(part.IsCode ? "c:" : "")}{part.Text}{(part.Link is { } link ? $">{link}" : "")}"))}";
}
