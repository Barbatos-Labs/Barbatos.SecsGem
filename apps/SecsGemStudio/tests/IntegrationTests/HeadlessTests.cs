// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Customers;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Persistence;
using Barbatos.SecsGemStudio.Tests;
using Microsoft.Extensions.DependencyInjection;

namespace Barbatos.SecsGemStudio.IntegrationTests;

/// <summary>Studio without its window, as a build server starts it: a program with a command line, a report and a number at the end.</summary>
public sealed class HeadlessTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly ServiceProvider _services = new ServiceCollection().AddStudioPersistence().BuildServiceProvider();

    private string Report => _folder["out/junit.xml"];

    public void Dispose()
    {
        _services.Dispose();
        _folder.Dispose();
    }

    /// <summary>With one of each kind of end, for everybody and for each customer.</summary>
    [Fact(Timeout = 60_000)]
    public async Task ItRunsWhatThereIsAndSaysHowItWent()
    {
        // Borealis goes past the step at which one of them fails.
        await SaveAsync(LotStart.ForTwo with
        {
            Customers = [LotStart.Acme, LotStart.Borealis.With(new NodeOverride { Scenario = new("wrong"), Node = new("no"), IsDisabled = true })],
            Scenarios = LotStart.ForTwo.Scenarios.AddRange(
            [
                LotStart.Draw(
                    "wrong",
                    [LotStart.Step("start", "flow.start"), LotStart.Step("say", "check.log", new Field("text", "a bell \a & <more>")), LotStart.Step("no", "check.fail", new Field("reason", "it is wrong"))],
                    "start.next > say.in",
                    "say.next > no.in"),
                LotStart.Draw("part", [LotStart.Step("start", "flow.start"), LotStart.Step("no", "check.fail")], "start.next > no.in"),
                LotStart.Draw("broken", [LotStart.Step("start", "flow.start"), LotStart.Step("in", "flow.scenario", new Field("scenario", "part")), LotStart.Step("odd", "flow.nobody-knows")], "start.next > in.in"),
            ]),
        });

        var (code, output, error) = await RunAsync(TestContext.Current.CancellationToken, _folder.Path, "--all-customers", "--speed", "20", "--report", Report);
        Assert.Equal((1, string.Empty), (code, error));
        Assert.StartsWith(LotStart.Project.Name, output, StringComparison.Ordinal);
        Assert.Contains("4 passed, 5 failed, 0 skipped.", output, StringComparison.Ordinal);

        var suites = (await ReportAsync()).Root!.Elements("testsuite").ToArray();
        var name = LotStart.Project.Name;
        Assert.Equal([name, $"{name} (Acme Fab 3)", $"{name} (Borealis)"], suites.Select(suite => (string)suite.Attribute("name")!));
        Assert.Equal([("3", "2", "0"), ("3", "2", "0"), ("3", "1", "0")], suites.Select(suite => ((string)suite.Attribute("tests")!, (string)suite.Attribute("failures")!, (string)suite.Attribute("skipped")!)));

        // What another one calls is not run by itself.
        Assert.All(suites, suite => Assert.Equal([LotStart.Project.Scenarios[0].Name, "broken", "wrong"], suite.Elements("testcase").Select(one => (string)one.Attribute("name")!).Order(StringComparer.Ordinal)));

        var cases = suites[0].Elements("testcase").ToDictionary(one => (string)one.Attribute("name")!);
        Assert.Empty(cases[LotStart.Project.Scenarios[0].Name].Elements());
        Assert.StartsWith("SGS", (string)cases["broken"].Element("failure")!.Attribute("type")!, StringComparison.Ordinal);
        Assert.Contains("broken/odd", cases["broken"].Element("failure")!.Value, StringComparison.Ordinal);
        Assert.Contains("it is wrong", (string)cases["wrong"].Element("failure")!.Attribute("message")!, StringComparison.Ordinal);

        // A bell is nothing that XML can hold, and the report is to be read all the same.
        Assert.Contains("a bell \uFFFD & <more>", cases["wrong"].Element("system-out")!.Value, StringComparison.Ordinal);
    }

    /// <summary>What a build server sees of a scenario that fails has to be enough to know why.</summary>
    [Fact(Timeout = 60_000)]
    public async Task WhatWentOverTheLinksIsInTheReport()
    {
        await SaveAsync(LotStart.With(scenario => scenario with
        {
            Nodes = scenario.Nodes.Map(node => node.Type == "check.pass" ? node with { Type = "check.fail" } : node),
        }));

        var (code, _, _) = await RunAsync(TestContext.Current.CancellationToken, _folder.Path, "--scenario", "lot-start", "--speed", "20", "--report", Report);
        Assert.Equal(1, code);

        var trace = (await ReportAsync()).Descendants("system-out").Single().Value;
        Assert.Contains("mes-etch-01 host -> S2F41 W", trace, StringComparison.Ordinal);
        Assert.Contains("<A [5] 'START'>", trace, StringComparison.Ordinal);
        Assert.Contains("etch-01: OnlineRemote", trace, StringComparison.Ordinal);
    }

    /// <summary>It is what somebody gets who is a customer, so it is what they can run.</summary>
    [Fact(Timeout = 60_000)]
    public async Task ItRunsAPackageAsWell()
    {
        var package = _folder["etch-bay.sgspkg"];
        var session = new ServiceCollection().AddStudioPersistence().AddStudioEditing().BuildServiceProvider().GetRequiredService<IProjectSession>();
        var acme = session.New(LotStart.ForTwo).For(LotStart.Acme.Id)!;
        await _services.GetRequiredService<IProjectPackages>().WriteAsync(acme.Project, package, TestContext.Current.CancellationToken);

        var (code, output, _) = await RunAsync(TestContext.Current.CancellationToken, package, "--speed", "20");
        Assert.Equal(0, code);
        Assert.Contains("1 passed, 0 failed", output, StringComparison.Ordinal);

        // The other one is not in it.
        Assert.Contains("There is none at all", (await RunAsync(TestContext.Current.CancellationToken, package, "--customer", "borealis")).Error, StringComparison.Ordinal);
    }

    /// <summary>A project that makes something is not only its scenarios, and those of a route mean nothing without a lot.</summary>
    [Fact(Timeout = 120_000)]
    public async Task ItRunsTheLineOfAProjectThatMakesSomething()
    {
        await SaveAsync(SmallFab.Project with { Scenarios = [.. SmallFab.Project.Scenarios, LotStart.Draw("alone", [LotStart.Step("start", "flow.start"), LotStart.Step("pass", "check.pass")], "start.next > pass.in")] });

        var (code, output, error) = await RunAsync(TestContext.Current.CancellationToken, _folder.Path, "--lots", "4", "--report", Report);
        Assert.Equal((0, string.Empty), (code, error));
        Assert.Contains("2 passed, 0 failed, 0 skipped.", output, StringComparison.Ordinal);
        Assert.Contains("4 lots done, 0 on hold, ", output, StringComparison.Ordinal);
        Assert.Equal(["alone", "Line"], (await ReportAsync()).Descendants("testcase").Select(one => (string)one.Attribute("name")!));

        // One of them by its name is that one, and the line by itself is the line.
        Assert.Contains("1 passed", (await RunAsync(TestContext.Current.CancellationToken, _folder.Path, "--scenario", "alone")).Output, StringComparison.Ordinal);
        Assert.DoesNotContain("alone", (await RunAsync(TestContext.Current.CancellationToken, _folder.Path, "--line", "--lots", "1")).Output, StringComparison.Ordinal);
    }

    /// <summary>A factory never stops, and a build server waits for an end.</summary>
    [Fact(Timeout = 120_000)]
    public async Task ALineThatNeverStopsIsRunForAWhile()
    {
        await SaveAsync(SmallFab.Project with { Plan = SmallFab.Project.Plan with { ReleaseSeconds = 30 } });

        var (code, output, _) = await RunAsync(TestContext.Current.CancellationToken, _folder.Path, "--line", "--speed", "1000");
        Assert.Equal(0, code);
        Assert.Contains("20 lots done, 0 on hold, ", output, StringComparison.Ordinal);
    }

    [Fact(Timeout = 120_000)]
    public async Task ItSaysWhichLotsDidNotComeThrough()
    {
        await SaveAsync(SmallFab.Project.ReplaceScenario(LotStart.Draw(
            SmallFab.Inspect.Value,
            [LotStart.Step("start", "flow.start"), LotStart.Step("no", "check.fail", new Field("reason", "the lid of {machine.name} is open"))],
            "start.next > no.in")));

        var (code, output, _) = await RunAsync(TestContext.Current.CancellationToken, _folder.Path, "--line", "--lots", "3", "--report", Report);
        Assert.Equal(1, code);
        Assert.Contains("0 lots done, 3 on hold", output, StringComparison.Ordinal);
        Assert.Contains("SGS3019", output, StringComparison.Ordinal);
        Assert.Equal(3, output.Split("the lid of Tester 01 is open").Length - 1);

        var one = (await ReportAsync()).Descendants("testcase").Single();
        Assert.Equal("SGS3019", (string)one.Element("failure")!.Attribute("type")!);
        Assert.Contains("Held at step", one.Element("system-out")!.Value, StringComparison.Ordinal);
    }

    [Fact(Timeout = 60_000)]
    public async Task AProjectThatMakesNothingHasNoLine()
    {
        await SaveAsync(LotStart.Project);

        var (code, _, error) = await RunAsync(TestContext.Current.CancellationToken, _folder.Path, "--line");
        Assert.Equal(2, code);
        Assert.Contains("makes nothing", error, StringComparison.Ordinal);
    }

    [Fact(Timeout = 60_000)]
    public async Task WhatDoesNotEndIsStopped()
    {
        await SaveAsync(LotStart.Project with
        {
            Scenarios = [LotStart.Draw("long", [LotStart.Step("start", "flow.start"), LotStart.Step("rest", "flow.delay", new Field("seconds", 3600))], "start.next > rest.in")],
        });

        var (code, output, _) = await RunAsync(TestContext.Current.CancellationToken, _folder.Path, "--timeout", "0.5", "--report", Report);
        Assert.Equal(1, code);
        Assert.Contains("timeout It was not over after 0.5 s", output, StringComparison.Ordinal);
        var one = (await ReportAsync()).Descendants("testcase").Single();
        Assert.Equal("timeout", (string)one.Element("failure")!.Attribute("type")!);
        Assert.InRange((double)one.Attribute("time")!, 0.5, 20);
    }

    /// <summary>Whoever says that it may is a person in front of Studio, and a build server is none.</summary>
    [Fact(Timeout = 60_000)]
    public async Task ItReachesNoRealMachine()
    {
        await SaveAsync(LotStart.With((Link link) => link with { Transport = new TcpTransport { Address = "127.0.0.1", Port = 5000 } }));

        // Asked for by its name it fails, and among all of them it is left out. Then nothing was run, and that is no success.
        var (named, output, _) = await RunAsync(TestContext.Current.CancellationToken, _folder.Path, "--scenario", "lot-start", "--speed", "1");
        Assert.Equal(1, named);
        Assert.Contains("SGS3002", output, StringComparison.Ordinal);

        var (all, _, _) = await RunAsync(TestContext.Current.CancellationToken, _folder.Path, "--report", Report);
        Assert.Equal(2, all);
        Assert.Single((await ReportAsync()).Descendants("skipped"));
    }

    [Theory(Timeout = 60_000)]
    [InlineData("It does not say which project")]
    [InlineData("Something is missing after --scenario", ".", "--scenario")]
    [InlineData("Something is missing after --report", ".", "--report", "--speed", "2")]
    [InlineData("--speed cannot be 1001", ".", "--speed", "1001")]
    [InlineData("--lots cannot be 1.5", ".", "--line", "--lots", "1.5")]
    [InlineData("--lots cannot be 0", ".", "--lots", "0")]
    [InlineData("--speed cannot be 1,5", ".", "--speed", "1,5")]
    [InlineData("--timeout cannot be 0", ".", "--timeout", "0")]
    [InlineData("There is no option --quick", ".", "--quick")]
    [InlineData("One project at a time", ".", "..")]
    [InlineData("Either --customer or --all-customers", ".", "--customer", "acme", "--all-customers")]
    [InlineData("'Lot Start' is no identifier", ".", "--scenario", "Lot Start")]
    [InlineData("There is no scenario 'lot-end'. There is: lot-start.", ".", "--scenario", "lot-end")]
    [InlineData("There is no customer 'zephyr'. There is: acme, borealis.", ".", "--customer", "zephyr")]
    [InlineData("There is nothing at ", "nowhere")]
    public async Task ItSaysWhatItDoesNotUnderstand(string why, params string[] args)
    {
        await SaveAsync(LotStart.ForTwo);
        var (code, output, error) = await RunAsync(TestContext.Current.CancellationToken, args);
        Assert.Equal((2, string.Empty), (code, output));
        Assert.Contains(why, error, StringComparison.Ordinal);
    }

    /// <summary>The manual has every option that there is, no other, and the same numbers.</summary>
    [Theory(Timeout = 30_000)]
    [InlineData("en-US")]
    [InlineData("vi-VN")]
    public async Task TheManualHasWhatItTakes(string culture)
    {
        var (code, output, _) = await RunAsync(TestContext.Current.CancellationToken, "--help");
        var page = await File.ReadAllTextAsync(Path.Combine(ArchitectureTests.Studio, "docs", culture, "build-server.md"), TestContext.Current.CancellationToken);

        Assert.Equal(0, code);
        var takes = Options(output, @"^  (--.*)$");
        Assert.Equal(8, takes.Length);
        Assert.Equal(takes, Options(page, @"^\| `(--.*)$"));

        // An option, what it takes, and the numbers that are said about it.
        static string[] Options(string text, string line) => [.. Regex.Matches(text.ReplaceLineEndings("\n"), line, RegexOptions.Multiline)
            .Select(match => string.Join(' ', Regex.Matches(match.Groups[1].Value, @"^--[\w-]+(?: <\w+>)?|\d+(?:\.\d+)?").Select(part => part.Value)))
            .Order(StringComparer.Ordinal)];
    }

    private Task SaveAsync(SimulationProject project)
        => _services.GetRequiredService<IProjectStore>().SaveAsync(project, _folder.Path, stamp: null, cancellationToken: TestContext.Current.CancellationToken);

    private async Task<XDocument> ReportAsync()
    {
        await using var file = File.OpenRead(Report);
        return await XDocument.LoadAsync(file, LoadOptions.PreserveWhitespace, TestContext.Current.CancellationToken);
    }

    private async Task<(int Code, string Output, string Error)> RunAsync(CancellationToken cancellationToken, params string[] args)
    {
        using var program = Process.Start(new ProcessStartInfo("dotnet", [Path.Combine(AppContext.BaseDirectory, "SecsGemStudio.Bridge.dll"), "run", .. args])
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            WorkingDirectory = _folder.Path,
        })!;

        var (output, error) = (program.StandardOutput.ReadToEndAsync(cancellationToken), program.StandardError.ReadToEndAsync(cancellationToken));
        await program.WaitForExitAsync(cancellationToken);
        return (program.ExitCode, await output, await error);
    }
}
