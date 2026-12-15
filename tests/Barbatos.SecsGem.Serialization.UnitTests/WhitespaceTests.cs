// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text;

namespace Barbatos.SecsGem.Serialization.UnitTests;

/// <summary>
/// The whitespace a text format writes is the whitespace it was asked for, on every runtime and
/// every operating system.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="SecsWriteOptions.NewLine"/> defaults to CRLF rather than
/// <see cref="Environment.NewLine"/> so that a fixture written on Windows and on Linux is the same
/// bytes. Three spokes honoured it and the JSON spoke did not: <c>Utf8JsonWriter</c> on .NET 8 has
/// no newline setting and writes the host's, and the writer passed it straight through. The
/// committed fixtures were written on Windows, so the suite was green there and red on Linux, where
/// CI runs a leg too - and nothing said why, because the fixture test reports that the document
/// changed and not that the platform did.
/// </para>
/// <para>
/// These tests say it directly and do not depend on where they run: each newline asked for is the
/// only line break in the document, and each indent size is the only indentation. CR alone is in
/// the list because it is the one newline no runtime's JSON writer can produce, so it drives the
/// rewrite on all three rather than only on .NET 8.
/// </para>
/// </remarks>
public sealed class WhitespaceTests
{
    private static readonly string[] TextFormats =
    [
        SecsFormatIds.Sml,
        SecsFormatIds.Json,
        SecsFormatIds.Xml,
        SecsFormatIds.Ini,
    ];

    /// <summary>Every text format with each of the two newlines every reader accepts.</summary>
    public static TheoryData<string, string> FormatsAndNewLines
    {
        get
        {
            var data = new TheoryData<string, string>();
            foreach (var id in TextFormats)
            {
                data.Add(id, "\r\n");
                data.Add(id, "\n");
            }

            return data;
        }
    }

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(FormatsAndNewLines))]
    public async Task A_text_format_breaks_lines_with_the_newline_it_was_asked_for(string format, string newLine)
    {
        var messages = Formats.CreateDocument();
        try
        {
            var text = Encoding.UTF8.GetString(
                await Formats.WriteAsync(format, messages, new SecsWriteOptions { NewLine = newLine }));

            var lines = text.Split(newLine);
            Assert.True(lines.Length > 3, $"{format} wrote {lines.Length} line(s) for an indented document");

            // The newline asked for is the only line break: no CR and no LF survive splitting on it.
            Assert.All(lines, line => Assert.DoesNotContain('\r', line));
            Assert.All(lines, line => Assert.DoesNotContain('\n', line));

            using var read = new DisposableList(await Formats.ReadAsync(format, Encoding.UTF8.GetBytes(text)));
            Assert.Equal(messages.Count, read.Items.Count);
        }
        finally
        {
            messages.ForEach(message => message.Dispose());
        }
    }

    [Theory(Timeout = 15_000)]
    [InlineData("\r\n")]
    [InlineData("\n")]
    [InlineData("\r")]
    public async Task Json_breaks_lines_with_the_newline_it_was_asked_for_whatever_the_host_writes(string newLine)
    {
        using var message = Nested(depth: 6);

        var text = await WriteJsonAsync(message, new SecsWriteOptions { NewLine = newLine });

        AssertIndentedBy(text, newLine, SecsWriteOptions.Default.IndentSize);
        await AssertReadsBackAsync(message, text);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(8)]
    public async Task Json_indents_by_the_size_it_was_asked_for(int indentSize)
    {
        using var message = Nested(depth: 6);

        foreach (var newLine in (string[])["\r\n", "\n", "\r"])
        {
            var text = await WriteJsonAsync(
                message,
                new SecsWriteOptions { NewLine = newLine, IndentSize = indentSize });

            AssertIndentedBy(text, newLine, indentSize);
            await AssertReadsBackAsync(message, text);
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task Json_leaves_a_line_break_inside_a_string_alone_because_it_was_never_whitespace()
    {
        // The rewrite turns raw CR and LF bytes into the newline asked for and rescales the spaces
        // after them. That is only safe because a string's own line breaks are escaped before the
        // rewrite sees them - so a value made of exactly those bytes has to come back untouched.
        const string Value = "first\r\n  second\n    third\r";

        using var message = new SecsMessage(99, 15)
        {
            Item = SecsItem.L(SecsItem.A(Value).Named("line one\r\n  line two")),
        };

        foreach (var options in (SecsWriteOptions[])
        [
            SecsWriteOptions.Default,
            new SecsWriteOptions { NewLine = "\r", IndentSize = 5 },
            new SecsWriteOptions { NewLine = "\n", IndentSize = 0 },
        ])
        {
            var text = await WriteJsonAsync(message, options);

            Assert.Contains(@"first\r\n  second\n    third\r", text, StringComparison.Ordinal);
            AssertIndentedBy(text, options.NewLine, options.IndentSize);

            using var read = new DisposableList(await Formats.ReadAsync(SecsFormatIds.Json, Encoding.UTF8.GetBytes(text)));
            var list = Assert.Single(read.Items).Item!.Items;
            Assert.Equal(1, list.Length);
            var item = list[0];
            Assert.Equal(Value, item.GetString());
            Assert.Equal("line one\r\n  line two", item.Label);
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task Json_rewrites_a_document_many_times_larger_than_its_buffer_without_losing_its_place()
    {
        // Two thousand values, nested, so the writer fills and hands over its buffer many times
        // over - each hand-over is a fresh Advance, and the depth has to survive every one of them.
        // And one string longer than the buffer the rewrite starts with, which the writer can only
        // be given by renting a larger one.
        using var message = new SecsMessage(99, 17)
        {
            Item = SecsItem.L(
                Enumerable.Range(0, 200)
                    .Select(group => SecsItem.L(
                        Enumerable.Range(0, 10).Select(value => SecsItem.U4((uint)(group * 10 + value)).Named($"V{value}"))))
                    .Append(SecsItem.A(new string('x', 3 * 4096)).Named("Long"))),
        };

        var options = new SecsWriteOptions { NewLine = "\r", IndentSize = 3 };
        var text = await WriteJsonAsync(message, options);

        Assert.True(Encoding.UTF8.GetByteCount(text) > 20 * 4096, $"only {text.Length} characters");
        AssertIndentedBy(text, options.NewLine, options.IndentSize);
        await AssertReadsBackAsync(message, text);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("\r\n")]
    [InlineData("\r")]
    public async Task Json_written_compact_has_no_line_break_whatever_newline_was_asked_for(string newLine)
    {
        using var message = Nested(depth: 4);

        var text = await WriteJsonAsync(message, new SecsWriteOptions { Indent = false, NewLine = newLine, IndentSize = 7 });

        Assert.DoesNotContain('\r', text);
        Assert.DoesNotContain('\n', text);
        await AssertReadsBackAsync(message, text);
    }

    /// <summary>A message whose lists nest <paramref name="depth"/> deep, with a value and a label at each level.</summary>
    private static SecsMessage Nested(int depth)
    {
        var item = SecsItem.A("bottom").Named("Leaf");
        for (var level = depth; level > 0; level--)
        {
            item = SecsItem.L(SecsItem.U2((ushort)level), item, SecsItem.L()).Named($"Level{level}");
        }

        return new SecsMessage(99, 19) { Name = "Nested", Item = item };
    }

    private static async Task<string> WriteJsonAsync(SecsMessage message, SecsWriteOptions options)
        => Encoding.UTF8.GetString(await Formats.WriteAsync(SecsFormatIds.Json, [message], options));

    private static async Task AssertReadsBackAsync(SecsMessage expected, string text)
    {
        using var read = new DisposableList(await Formats.ReadAsync(SecsFormatIds.Json, Encoding.UTF8.GetBytes(text)));
        Formats.AssertSameTree(expected, Assert.Single(read.Items), "the JSON it was written as");
    }

    /// <summary>
    /// Asserts that every line break is <paramref name="newLine"/> and every line is indented by
    /// exactly <paramref name="indentSize"/> spaces per level of the brackets around it.
    /// </summary>
    /// <remarks>
    /// The depth is counted off the text itself rather than off a second rendering of the same
    /// message, so a writer that got the depth wrong cannot also get the expectation wrong.
    /// </remarks>
    private static void AssertIndentedBy(string text, string newLine, int indentSize)
    {
        var depth = 0;
        var lines = text.Split(newLine);
        Assert.True(lines.Length > 3, $"{lines.Length} line(s)");

        foreach (var line in lines)
        {
            Assert.DoesNotContain('\r', line);
            Assert.DoesNotContain('\n', line);

            var body = line.TrimStart(' ');
            Assert.NotEqual(0, body.Length);

            if (body[0] is '}' or ']')
            {
                depth--;
            }

            Assert.True(
                line.Length - body.Length == depth * indentSize,
                $"expected {depth * indentSize} spaces before \"{body}\", found {line.Length - body.Length}");

            if (body[^1] is '{' or '[')
            {
                depth++;
            }
        }

        Assert.Equal(0, depth);
    }

    /// <summary>Owns what a reader returned, so a failed assertion does not leak it.</summary>
    private sealed class DisposableList(List<SecsMessage> items) : IDisposable
    {
        public List<SecsMessage> Items { get; } = items;

        public void Dispose() => Items.ForEach(message => message.Dispose());
    }
}
