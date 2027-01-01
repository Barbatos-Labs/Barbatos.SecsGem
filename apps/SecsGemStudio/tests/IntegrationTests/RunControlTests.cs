// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Barbatos.SecsGemStudio.Codes;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Customers;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Persistence;
using Barbatos.SecsGemStudio.Running;
using Barbatos.SecsGemStudio.SecsGem;
using Barbatos.SecsGemStudio.Simulation;
using Barbatos.SecsGemStudio.Tests;
using Microsoft.Extensions.DependencyInjection;

namespace Barbatos.SecsGemStudio.IntegrationTests;

/// <summary>From an edit to a run, with everything that the application has.</summary>
public sealed class RunControlTests : IAsyncLifetime
{
    private readonly TemporaryFolder _folder = new();

    private readonly ServiceProvider _services = new ServiceCollection()
        .AddStudioPersistence()
        .AddSimulation()
        .AddStudioCodes()
        .AddStudioSecsGem()
        .AddStudioRunning()
        .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

    private IProjectSession Session => _services.GetRequiredService<IProjectSession>();

    private IRunControl Control => _services.GetRequiredService<IRunControl>();

    public async ValueTask InitializeAsync()
    {
        await _services.GetRequiredService<IProjectStore>().SaveAsync(LotStart.Project, _folder.Path, stamp: null);
        await Session.OpenAsync(_folder.Path);
    }

    public async ValueTask DisposeAsync()
    {
        await _services.DisposeAsync();
        _folder.Dispose();
    }

    [Fact(Timeout = 30_000)]
    public async Task TheSampleRunsAsItIsOpened()
    {
        var told = 0;
        Control.Changed += (_, _) => told++;

        // On the clock of this machine, which is why it is short: 1.5 s at twenty times as fast.
        var start = Control.Start(LotStart.Scenario, RunRequest.FastestSpeed);

        Assert.True(start.IsStarted, string.Join('\n', start.Refusals));
        Assert.Equal(new RunResult(RunOutcome.Passed), await start.Run.Completion.WaitAsync(TestContext.Current.CancellationToken));
        Assert.Same(start.Run, Control.Current);
        Assert.Equal(1, told);
    }

    [Fact(Timeout = 30_000)]
    public async Task OnlyWhoIsLetOutGetsOutAndComesBackWhenItIsOver()
    {
        var outside = _services.GetRequiredService<IOutsideAccess>();
        var here = new TcpTransport { Address = "127.0.0.1", Port = FreePort() };
        Session.New(Outside(here.Port, "s", ["connect.selected > done.in"]));
        Assert.Empty(outside.Allowed);
        Assert.Equal([IssueKinds.OutsideNotAllowed], Control.Start(new("s")).Refusals.Select(issue => issue.Kind));

        // Another machine is not this one.
        outside.Allowed = [here with { Port = here.Port + 1 }, here with { Address = "10.0.0.7" }];
        Assert.Equal([IssueKinds.OutsideNotAllowed], Control.Start(new("s")).Refusals.Select(issue => issue.Kind));

        outside.Allowed = [here];
        Assert.Equal([IssueKinds.SpeedWithTcp], Control.Start(new("s"), speed: 2).Refusals.Select(issue => issue.Kind));
        var start = Control.Start(new("s"));
        Assert.True(start.IsStarted, string.Join('\n', start.Refusals));

        // It would knock for 25 seconds. That somebody goes to another place as well is nothing to it.
        outside.Allowed = [here with { Address = "10.0.0.7" }, here];
        Assert.NotEqual(RunState.Ended, start.Run.State);
        outside.Allowed = [here with { Address = "10.0.0.7" }];
        Assert.Equal(RunOutcome.Stopped, (await start.Run.Completion.WaitAsync(TestContext.Current.CancellationToken)).Outcome);

        // Another project has the same address, and nobody has said yes to what it does there.
        outside.Allowed = [here];
        start = Control.Start(new("s"));
        Assert.True(start.IsStarted, string.Join('\n', start.Refusals));
        Session.New(Outside(here.Port, "s", ["connect.selected > done.in"]));
        Assert.Empty(outside.Allowed);
        Assert.Equal(RunOutcome.Stopped, (await start.Run.Completion.WaitAsync(TestContext.Current.CancellationToken)).Outcome);

        // What is changed or saved is still this project. The folder that is opened again may be somebody's copy.
        outside.Allowed = [here];
        var folder = Path.Combine(_folder.Path, "again");
        await Session.SaveAsync(folder, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Single(outside.Allowed);
        await Session.OpenAsync(folder, TestContext.Current.CancellationToken);
        Assert.Empty(outside.Allowed);

        // One that stays inside is nobody's business.
        Session.New(LotStart.Project);
        var inside = Control.Start(LotStart.Scenario, RunRequest.FastestSpeed);
        outside.Allowed = [];
        Assert.Equal(new RunResult(RunOutcome.Passed), await inside.Run!.Completion.WaitAsync(TestContext.Current.CancellationToken));
    }

    /// <summary>The machine of the libraries' own samples, as anybody starts it, and a host of Studio.</summary>
    [Fact(Timeout = 60_000)]
    public async Task AHostOfStudioWorksWithTheSampleMachine()
    {
        // The port is the sample's, and so is what is asked about: its lot, its event and its command.
        Session.New(Outside(
            port: 5000,
            "s",
            [
                "connect.selected > who.in", "who.done > reports.in", "reports.done > events.in", "events.done > enable.in", "enable.done > command.in",
                "command.done > ended.in", "ended.received > done.in",
            ],
            About("who", "host.are-you-there"),
            About("reports", "host.define-reports", new Field("reports", new ListValue([new GroupValue([new("id", 70), new("variables", new ListValue([10]))])]))),
            About("events", "host.link-events", new Field("events", new ListValue([new GroupValue([new("event", 1001), new("reports", new ListValue([70]))])]))),
            About("enable", "host.enable-events", new Field("events", new ListValue([1001])), new Field("enabled", true)),
            About("command", "host.send-command", new Field("command", "START"), new Field("parameters", new ListValue([new GroupValue([new("name", "LOTID"), new("value", "LOT-7")])]))),
            About("ended", "host.wait-for-event", new Field("event", 1001), new Field("seconds", 40))));
        _services.GetRequiredService<IOutsideAccess>().Allowed = [new() { Address = "127.0.0.1", Port = 5000 }];

        // It keeps on its disk what it could not report when it was stopped, and after that no event comes before a
        // host has asked for them. An earlier run of this test is none of this one's business.
        var spool = Path.Combine(AppContext.BaseDirectory, "spool");

        if (Directory.Exists(spool))
        {
            Directory.Delete(spool, recursive: true);
        }

        using var machine = Process.Start(new ProcessStartInfo("dotnet", [Path.Combine(AppContext.BaseDirectory, "Barbatos.SecsGem.Samples.Equipment.dll")]) { RedirectStandardOutput = true })!;

        try
        {
            await SaysAsync("Listening for a SECS connection");
            var hearing = SaysAsync("Separate.req");
            var start = Control.Start(new("s"));
            Assert.True(start.IsStarted, string.Join('\n', start.Refusals));
            var result = await start.Run.Completion.WaitAsync(TestContext.Current.CancellationToken);
            Assert.True(result.Outcome == RunOutcome.Passed, $"{result}\n{string.Join('\n', start.Run.Trace.Read())}");

            var reader = _services.GetRequiredService<IFrameReader>();
            var messages = start.Run.Trace.Read().OfType<FrameSent>().ToLookup(frame => frame.Name, reader.ToSml);
            Assert.Contains("BRBTOS-1", messages["S1F2"].Single(), StringComparison.Ordinal);
            Assert.Contains("LOT-7", messages["S6F11"].Last(), StringComparison.Ordinal);

            // It hears that the run is over, and is given the time to say so before somebody ends it.
            await hearing;
        }
        finally
        {
            machine.Kill();
        }

        async Task SaysAsync(string what)
        {
            while (true)
            {
                var line = await machine.StandardOutput.ReadLineAsync(TestContext.Current.CancellationToken);
                Assert.True(line is not null, $"The machine ended and never said '{what}'.");

                if (line.Contains(what, StringComparison.Ordinal))
                {
                    return;
                }
            }
        }
    }

    [Fact(Timeout = 60_000)]
    public async Task OneProjectRunsForTwoCustomers()
    {
        Session.New(LotStart.ForTwo);

        var acme = await MessagesAsync(LotStart.Acme.Id, TestContext.Current.CancellationToken);
        var borealis = await MessagesAsync(LotStart.Borealis.Id, TestContext.Current.CancellationToken);

        // What the machine of each says and is told, with the sample as it is and with nothing done to it.
        Assert.Contains("OPERATOR", acme["S2F41"], StringComparison.Ordinal);
        Assert.Contains("'START'", acme["S2F41"], StringComparison.Ordinal);
        Assert.Contains("101", acme["S6F11"], StringComparison.Ordinal);
        Assert.Contains("ETCH-3000'", acme["S1F13"], StringComparison.Ordinal);

        Assert.DoesNotContain("OPERATOR", borealis["S2F41"], StringComparison.Ordinal);
        Assert.Contains("'PP-START'", borealis["S2F41"], StringComparison.Ordinal);
        Assert.Contains("30021", borealis["S6F11"], StringComparison.Ordinal);
        Assert.Contains("7001", borealis["S2F33"], StringComparison.Ordinal);
        Assert.Contains("ETCH-3000B'", borealis["S1F13"], StringComparison.Ordinal);
        Assert.Equal([IssueKinds.NotFound], Control.Start(LotStart.Scenario, customer: new("gone")).Refusals.Select(issue => issue.Kind));

        async Task<Dictionary<string, string>> MessagesAsync(Id<CustomerProfile> customer, CancellationToken cancellationToken)
        {
            var start = Control.Start(LotStart.Scenario, RunRequest.FastestSpeed, customer: customer);
            Assert.True(start.IsStarted, string.Join('\n', start.Refusals));
            Assert.Equal(new RunResult(RunOutcome.Passed), await start.Run.Completion.WaitAsync(cancellationToken));
            var reader = _services.GetRequiredService<IFrameReader>();
            return start.Run.Trace.Read().OfType<FrameSent>().Where(frame => frame.Kind == FrameKind.Data)
                .GroupBy(frame => frame.Name).ToDictionary(frames => frames.Key, frames => string.Join('\n', frames.Select(reader.ToSml)));
        }
    }

    /// <summary>They are of whoever looks for something, so every run goes by them, and the one that goes on does so at once.</summary>
    [Fact(Timeout = 30_000)]
    public async Task EveryRunStandsStillAtTheBreakpoints()
    {
        var breakpoints = _services.GetRequiredService<IBreakpoints>();
        var told = 0;
        breakpoints.Changed += (_, _) => told++;
        NodeRef connect = new(LotStart.Scenario, new("connect")), hello = new(LotStart.Scenario, new("hello")), send = new(LotStart.Scenario, new("send"));
        breakpoints.Set([connect, hello], isSet: true);
        breakpoints.Set([hello], isSet: true);
        Assert.Equal(1, told);

        var run = Control.Start(LotStart.Scenario, RunRequest.FastestSpeed).Run!;
        await run.StandAsync(["connect"], TestContext.Current.CancellationToken);
        breakpoints.Set([hello], isSet: false);
        breakpoints.Set([send], isSet: true);
        Assert.Equal(3, told);
        run.Resume();
        await run.StandAsync(["send"], TestContext.Current.CancellationToken);
        run.Stop();
        await run.Completion.WaitAsync(TestContext.Current.CancellationToken);

        run = Control.Start(LotStart.Scenario, RunRequest.FastestSpeed, until: hello).Run!;
        await run.StandAsync(["connect"], TestContext.Current.CancellationToken);
        run.Stop();
        await run.Completion.WaitAsync(TestContext.Current.CancellationToken);

        breakpoints.Clear();
        breakpoints.Clear();
        Assert.Equal(4, told);
        run = Control.Start(LotStart.Scenario, RunRequest.FastestSpeed, until: hello).Run!;
        await run.StandAsync(["hello"], TestContext.Current.CancellationToken);
        run.Stop();

        // They are gone with the project, but not when it is saved.
        breakpoints.Set([connect], isSet: true);
        await Session.SaveAsync(Path.Combine(_folder.Path, "again"), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal([connect], breakpoints.All);
        await Session.OpenAsync(Path.Combine(_folder.Path, "again"), TestContext.Current.CancellationToken);
        Assert.Empty(breakpoints.All);
    }

    [Fact(Timeout = 30_000)]
    public async Task OneRunsAtATime()
    {
        var first = Control.Start(LotStart.Scenario, isPaused: true);

        Assert.Equal([IssueKinds.StillRunning], Control.Start(LotStart.Scenario).Refusals.Select(issue => issue.Kind));
        Assert.Same(first.Run, Control.Current);

        first.Run!.Stop();
        await first.Run.Completion.WaitAsync(TestContext.Current.CancellationToken);
        Assert.True(Control.Start(LotStart.Scenario, isPaused: true).IsStarted);
    }

    [Fact]
    public void WhatIsWrongWithItKeepsItFromRunning()
    {
        // The other one has the same error, and that is no reason.
        var other = new Id<Scenario>("other");
        Assert.Equal(EditOutcome.Applied, Edit(new AddScenario(other, "Khác"), new AddNode(other, LotStart.Step("rest", "flow.delay"))));
        Assert.Contains(Session.Current!.Issues, issue => issue.Severity == IssueSeverity.Error);

        Assert.Equal([IssueKinds.MissingParameter], Control.Start(other).Refusals.Select(issue => issue.Kind));
        Assert.Null(Control.Current);
        Assert.Equal([IssueKinds.NotInProject], Control.Start(new Id<Scenario>("none")).Refusals.Select(issue => issue.Kind));
        Assert.True(Control.Start(LotStart.Scenario, isPaused: true).IsStarted);
    }

    [Fact]
    public void WithoutAProjectThereIsNothingToRun()
    {
        Session.Close();

        Assert.Equal([IssueKinds.NoProject], Control.Start(LotStart.Scenario).Refusals.Select(issue => issue.Kind));
    }

    [Fact(Timeout = 30_000)]
    public async Task AContainerThatIsDisposedAtOnceStopsTheRun()
    {
        // As WPF does it when the window is closed, with a run that would go on for a minute.
        var run = Control.Start(LotStart.Scenario, isPaused: true).Run!;

        _services.Dispose();

        Assert.Equal(RunOutcome.Stopped, (await run.Completion.WaitAsync(TestContext.Current.CancellationToken)).Outcome);
    }

    [Fact]
    public async Task EveryKindOfNodeHasSomebodyWhoDoesItsWork()
    {
        // These five say where a run goes next, or that it is over, and the engine does that itself.
        List<string> kinds = ["check.pass", "flow.fork", "flow.loop", "flow.scenario", "lot.units"];

        foreach (var kit in _services.GetServices<INodeKit>())
        {
            await using var set = kit.Open(new RunSetup(LotStart.Project, TimeProvider.System, new Nowhere()));
            kinds.AddRange(set.Executors.Keys);
        }

        Assert.Equal(StandardNodes.Catalog.Types.Select(type => type.Key).Order(), kinds.Order());
    }

    private EditOutcome Edit(params ValueList<ProjectEdit> edits) => _services.GetRequiredService<IProjectCommandBus>().Apply(new EditRequest(edits)).Outcome;

    /// <summary>Gives the sample with one scenario, in which the machine is somebody else's.</summary>
    private static SimulationProject Outside(int port, string id, string[] edges, params Node[] nodes) => LotStart.Project with
    {
        Endpoints = LotStart.Project.Endpoints.Map(endpoint => endpoint.Id == LotStart.Etcher
            ? endpoint with { Drive = EndpointDrive.External, Definition = EquipmentDefinition.Empty }
            : endpoint),
        Links = LotStart.Project.Links.Map(link => link with
        {
            Delay = TimeSpan.Zero,
            Transport = new TcpTransport { Address = "127.0.0.1", Port = port },
            Host = link.Host with { DeviceId = 7 },
            Equipment = link.Equipment with { DeviceId = 7 },
        }),
        Scenarios =
        [
            LotStart.Draw(
                id,
                [LotStart.Step("start", "flow.start"), About("connect", "link.connect"), LotStart.Step("done", "check.pass"), .. nodes],
                ["start.next > connect.in", .. edges]),
        ],
    };

    private static Node About(string id, string type, params ValueList<Field> parameters) => LotStart.Step(id, type, parameters) with { Endpoint = LotStart.Etcher };

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private sealed class Nowhere : ITraceSink
    {
        public long Next => 1;

        public T Add<T>(Func<TraceStamp, T> make, Id<Endpoint>? machine = null)
            where T : TraceEvent
            => make(new TraceStamp(1, TimeSpan.Zero, null));
    }
}
