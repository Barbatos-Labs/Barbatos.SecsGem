// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text.Json;
using System.Text.RegularExpressions;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.Presentation.Floor;
using Barbatos.SecsGemStudio.Presentation.Texts;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Presentation.UnitTests;

/// <summary>What the window says, in every language that it speaks.</summary>
public sealed partial class TextTests
{
    public static TheoryData<string> Cultures => [.. PresentationServiceCollectionExtensions.Cultures];

    [Fact]
    public void AllLanguagesSayTheSameThings()
    {
        var english = Read("en-US");
        var vietnamese = Read("vi-VN");

        Assert.Equal(english.Keys.Order(StringComparer.Ordinal), vietnamese.Keys.Order(StringComparer.Ordinal));

        Assert.All(english, pair =>
        {
            Assert.NotEmpty(pair.Value);
            Assert.NotEmpty(vietnamese[pair.Key]);

            // A value that only one of them shows is one that the other hides from its reader.
            Assert.Equal(Braces(pair.Value), Braces(vietnamese[pair.Key]));
        });

        static string[] Braces(string text) => [.. Brace().Matches(text).Select(match => match.Value).Order(StringComparer.Ordinal)];
    }

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(Cultures))]
    public Task EveryStepHasWords(string culture) => Desk.EmptyAsync(
        desk =>
        {
            foreach (var type in desk.Get<NodeCatalog>().Types)
            {
                Has(desk, TextExtensions.NodeName(type.Key));
                Has(desk, TextExtensions.NodeSummary(type.Key));
                Has(desk, $"category.{type.Category}");

                foreach (var parameter in type.Parameters)
                {
                    Has(desk, TextExtensions.ParameterName(parameter.Name));
                    Assert.DoesNotContain('{', desk.Texts.Expected(parameter));
                    Assert.All(parameter.Choices.Where(choice => choice.Any(char.IsAsciiLetter)), choice => Has(desk, $"choice.{choice}"));
                }

                foreach (var port in type.Ports)
                {
                    Assert.NotEqual($"port.{port.Name}", desk.Texts.PortName(port.Name));
                }
            }

            return Task.CompletedTask;
        },
        culture);

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(Cultures))]
    public Task EveryValueOfAnEnumHasWords(string culture) => Desk.EmptyAsync(
        desk =>
        {
            Assert.All(Enum.GetNames<ParameterKind>(), name => Has(desk, $"expected.{name}"));
            Assert.All(Enum.GetNames<PortKind>(), name => Has(desk, $"kind.{name}"));
            Assert.All(Enum.GetNames<ConnectionMode>(), name => Has(desk, $"mode.{name}"));
            Assert.All(Enum.GetNames<EndpointArchetype>(), name => Has(desk, $"archetype.{name}"));
            Assert.All(Enum.GetNames<RunOutcome>(), name => Has(desk, $"run.{name}"));
            Assert.All(Enum.GetNames<LinkState>(), name => Has(desk, $"trace.link.{name}"));
            Assert.All(Enum.GetNames<MachineState>(), name => Has(desk, $"trace.machine.{name}"));
            Assert.All(Enum.GetNames<FaultKind>(), name => Has(desk, $"trace.fault.{name}"));
            Assert.All(Enum.GetNames<FaultKind>(), name => Has(desk, $"floor.fault.{name}"));
            Assert.All(Enum.GetNames<LampState>(), name => Has(desk, $"floor.lamp.{name}"));
            Assert.All([LampState.Off, LampState.Waiting, LampState.Ready], lamp => Has(desk, $"floor.outside.{lamp}"));
            Assert.All(Enum.GetNames<EndpointDrive>(), name => Has(desk, $"difference.drive.{name}"));
            Assert.All(Enum.GetNames<MessageSender>(), name => Has(desk, $"sender.{name}"));
            Assert.All(Enum.GetNames<FrameKind>().Except([nameof(FrameKind.Data)]), name => Has(desk, $"trace.frame.{name}"));
            return Task.CompletedTask;
        },
        culture);

    /// <summary>The words of the engine are English. Each issue says the same in the language of the window, with the same values.</summary>
    [Fact]
    public void EveryIssueIsTranslated()
    {
        var english = Read("en-US");

        Assert.All(IssueKinds.All, kind =>
        {
            var text = Assert.Contains($"issue.{kind.Code.ToLowerInvariant()}", english);
            var values = Brace().Matches(kind.Text).Select(match => match.Value).Order(StringComparer.Ordinal);
            Assert.Equal(values, Brace().Matches(text).Select(match => match.Value).Order(StringComparer.Ordinal));
        });
    }

    /// <summary>Everything that the view models ask for by a key that stands in their code.</summary>
    [Fact]
    public void NoKeyInTheCodeIsMissing()
    {
        var known = Read("en-US");
        var sources = Path.Combine(Folder(), "src");
        var asked = Directory.EnumerateFiles(sources, "*.cs", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(sources, "*.xaml", SearchOption.AllDirectories))
            .Where(file => file.Contains("Presentation", StringComparison.Ordinal) || file.Contains($"{Path.DirectorySeparatorChar}App{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .SelectMany(file => Key().Matches(File.ReadAllText(file)).Select(match => (Key: match.Groups[1].Value, File: Path.GetFileName(file))))
            .Where(use => StandardNodes.Catalog.Find(use.Key) is null)
            .ToList();

        Assert.True(asked.Count > 50, $"{asked.Count}");
        Assert.Empty(asked.Where(use => !known.ContainsKey(use.Key.ToLowerInvariant())).Select(use => $"{use.File}: {use.Key}").Distinct());
    }

    /// <summary>What Windows asks with has buttons in the language of Windows, whatever the one of Studio is.</summary>
    [Fact]
    public void NothingIsAskedInTheLanguageOfWindows()
    {
        var files = Directory.EnumerateFiles(Path.Combine(Folder(), "src", "App"), "*.cs", SearchOption.AllDirectories).ToList();

        Assert.Contains(files, file => Path.GetFileName(file) == "StudioDialogs.cs");
        Assert.Empty(files.Where(file => File.ReadAllText(file).Contains("MessageBox", StringComparison.Ordinal)).Select(Path.GetFileName));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("vi-VN", "GEM Host has no event 7.")]
    [InlineData("en-US", "GEM Host has no event 7.")]
    public Task AnIssueIsToldInTheLanguageOfTheReader(string culture, string english) => Desk.EmptyAsync(
        desk =>
        {
            var issue = IssueKinds.NotDefined.At(new IssueLocation(), ("endpoint", "GEM Host"), ("what", "event"), ("id", "7"));
            Assert.Equal(culture == "vi-VN" ? "GEM Host không có event 7." : english, desk.Texts.Of(issue));
            return Task.CompletedTask;
        },
        culture);

    /// <summary>The issues have words of the engine in them. This finds those that nobody has translated.</summary>
    [Fact(Timeout = 15_000)]
    public Task TheWordsInAnIssueAreTranslatedToo() => Desk.EmptyAsync(
        desk =>
        {
            Assert.Equal("Đã có kịch bản lot-start.", Say(IssueKinds.Exists, ("what", "scenario lot-start")));
            Assert.Equal("Không còn gì để hoàn tác.", Say(IssueKinds.NothingLeft, ("what", "undo")));
            Assert.Equal("Cổng luồng chạy không nối vào cổng giá trị được.", Say(IssueKinds.KindsDiffer, ("from", "Flow"), ("to", "Value")));
            Assert.Equal("T6 đang là 0 giây, cần phải lớn hơn 0 và nhỏ hơn T3.", Say(IssueKinds.BadTimer, ("timer", "T6"), ("value", "0"), ("rule", "more than 0 and less than T3")));
            return Task.CompletedTask;

            string Say(IssueKind kind, params ReadOnlySpan<(string Name, string Value)> values) => desk.Texts.Of(kind.At(new IssueLocation(), values));
        },
        "vi-VN");

    [Fact(Timeout = 15_000)]
    public Task AnotherLanguageIsSeenAtOnce() => Desk.SampleAsync(desk =>
    {
        Assert.Equal("Start", desk.Node("start").Title);
        Assert.Contains(desk.Palette.Items, item => item.Name == "Send remote command");

        desk.Shell.Language = desk.Shell.Languages.Single(choice => choice.Name == "Tiếng Việt");

        Assert.Equal("vi-VN", desk.Settings.Culture);
        Assert.Equal("Bắt đầu", desk.Node("start").Title);
        Assert.Contains(desk.Palette.Items, item => item.Name == "Gửi lệnh từ xa");
        Assert.Contains("Từ chối", desk.Node("send").Outputs.Single(port => port.Definition.Name == "refused").Title, StringComparison.OrdinalIgnoreCase);
    });

    private static void Has(Desk desk, string key) => Assert.True(desk.Texts.Find(key) is not null, key);

    /// <summary>Reads the files as they are in the assembly, with the keys as somebody asks for them.</summary>
    internal static Dictionary<string, string> Read(string culture)
    {
        var assembly = typeof(PresentationServiceCollectionExtensions).Assembly;
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var name in assembly.GetManifestResourceNames().Where(name => name.EndsWith($"-{culture}.json", StringComparison.Ordinal)))
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            using var document = JsonDocument.Parse(stream);

            foreach (var property in document.RootElement.EnumerateObject().Where(property => property.Name != "version"))
            {
                Flatten(property.Name, property.Value);
            }
        }

        Assert.NotEmpty(texts);
        return texts;

        void Flatten(string key, JsonElement value)
        {
            if (value.ValueKind == JsonValueKind.String)
            {
                texts.Add(key.ToLowerInvariant(), value.GetString()!);
                return;
            }

            foreach (var property in value.EnumerateObject())
            {
                Flatten($"{key}.{property.Name}", property.Value);
            }
        }
    }

    /// <summary>Gets the folder of the application.</summary>
    internal static string Folder()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);

        while (!File.Exists(Path.Combine(folder.FullName, "SecsGemStudio.slnx")))
        {
            folder = folder.Parent ?? throw new InvalidOperationException("The solution is not above the tests.");
        }

        return folder.FullName;
    }

    [GeneratedRegex(@"\{\w+\}")]
    private static partial Regex Brace();

    // A key of ours begins with one of the names below, which no other text in the code does.
    [GeneratedRegex(@"[""'](?<!\$[""'])((?:shell|run|dialog|project|sample|edit|messages|machine|link|graph|palette|inspector|trace|column|issues|guide|help)\.[a-z0-9]+(?:-[a-z0-9]+)*)[""']")]
    private static partial Regex Key();
}
