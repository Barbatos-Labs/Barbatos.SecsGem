// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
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
        // These four say where a run goes next, or that it is over, and the engine does that itself.
        List<string> kinds = ["check.pass", "flow.fork", "flow.loop", "flow.scenario"];

        foreach (var kit in _services.GetServices<INodeKit>())
        {
            await using var set = kit.Open(new RunSetup(LotStart.Project, TimeProvider.System, new Nowhere()));
            kinds.AddRange(set.Executors.Keys);
        }

        Assert.Equal(StandardNodes.Catalog.Types.Select(type => type.Key).Order(), kinds.Order());
    }

    private EditOutcome Edit(params ValueList<ProjectEdit> edits) => _services.GetRequiredService<IProjectCommandBus>().Apply(new EditRequest(edits)).Outcome;

    private sealed class Nowhere : ITraceSink
    {
        public long Next => 1;

        public T Add<T>(Func<TraceStamp, T> make)
            where T : TraceEvent
            => make(new TraceStamp(1, TimeSpan.Zero, null));
    }
}
