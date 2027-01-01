// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Codes;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.Simulation;
using Barbatos.SecsGemStudio.Tests;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Barbatos.SecsGemStudio.SecsGem.UnitTests;

/// <summary>The MES and the etcher of the sample, on a clock that a test moves.</summary>
internal sealed class Floor
{
    private readonly ServiceProvider _services;

    /// <summary>Makes one.</summary>
    /// <param name="isOnRealTime">Whether its clock goes by itself, for a run that is too long to be moved on by hand.</param>
    /// <param name="pace">What the links tell that a fast clock has to wait, or nothing for the clock of the run.</param>
    public Floor(bool isOnRealTime = false, IRunPace? pace = null)
    {
        var services = new ServiceCollection()
            .AddStudioSecsGem()
            .AddSimulation()
            .AddStudioCodes()
            .AddSingleton(isOnRealTime ? TimeProvider.System : Time);

        if (pace is not null)
        {
            var links = services.First(service => service.ServiceType == typeof(INodeKit) && service.ImplementationType?.Assembly == typeof(SecsGemServiceCollectionExtensions).Assembly);
            services.Remove(links);
            services.AddSingleton<INodeKit>(provider => new Paced((INodeKit)ActivatorUtilities.CreateInstance(provider, links.ImplementationType!), pace));
        }

        _services = services.BuildServiceProvider();
    }

    public FakeTimeProvider Time { get; } = new();

    public IFrameReader Reader => _services.GetRequiredService<IFrameReader>();

    public ISimulationEngine Engine => _services.GetRequiredService<ISimulationEngine>();

    /// <summary>Gets or sets the link. A frame takes no time on it unless a test is about that.</summary>
    public Func<Link, Link> Link { get; set; } = link => link;

    /// <summary>Makes a link whose timers do not run out, for a test that lets time pass while things go on.</summary>
    /// <remarks>How much passes until a step is done is up to the threads of the machine it runs on.</remarks>
    public static Link Patient(Link link)
        => link with { Timers = link.Timers with { T3 = TimeSpan.FromHours(2), T6 = TimeSpan.FromHours(1), T7 = TimeSpan.FromHours(1), LinkTest = TimeSpan.Zero } };

    public Func<EquipmentDefinition, EquipmentDefinition> Machine { get; set; } = definition => definition;

    /// <summary>Makes a scenario that connects first, and goes on at "selected".</summary>
    public static Scenario Connected(string id, ValueList<Node> nodes, params string[] edges) => LotStart.Draw(
        id,
        [LotStart.Step("start", "flow.start"), About("connect", "link.connect"), LotStart.Step("done", "check.pass"), .. nodes],
        ["start.next > connect.in", .. edges]);

    /// <summary>Makes a node that is about the etcher.</summary>
    public static Node About(string id, string type, params ValueList<Field> parameters)
        => LotStart.Step(id, type, parameters) with { Endpoint = LotStart.Etcher };

    public static Node Log(string id, string text = "") => LotStart.Step(id, "check.log", new Field("text", text));

    public static Field Many(string name, params ParameterValue[] values) => new(name, new ListValue([.. values]));

    public static GroupValue Group(params ValueList<Field> fields) => new(fields);

    public ISimulationRun Start(Scenario scenario, params Scenario[] others) => Engine.Start(new RunRequest(Project(scenario, others), scenario.Id));

    /// <summary>Runs one to its end, which it has to come to without the clock.</summary>
    public async Task<(RunResult Result, ISimulationRun Run)> RunAsync(Scenario scenario, CancellationToken cancellationToken)
    {
        var run = Start(scenario);
        return (await run.Completion.WaitAsync(cancellationToken), run);
    }

    public SimulationProject Project(params ReadOnlySpan<Scenario> scenarios) => LotStart.With(Machine) with
    {
        Links = [Link(LotStart.Project.Links[0] with { Delay = TimeSpan.Zero })],
        Scenarios = [.. scenarios],
    };

    private SimulationProject Project(Scenario first, Scenario[] others) => Project([first, .. others]);

    private sealed class Paced(INodeKit kit, IRunPace pace) : INodeKit
    {
        public INodeSet Open(RunSetup setup) => kit.Open(setup with { Pace = pace });
    }
}

internal static class FloorTraces
{
    /// <summary>Gets the messages that went over the link, in order: "> S1F1 W" from the host, and "&lt; S1F2".</summary>
    public static string[] Messages(this ISimulationRun run) =>
    [
        .. run.Trace.Read().OfType<FrameSent>().Where(frame => frame.Kind == FrameKind.Data)
            .Select(frame => $"{(frame.From == EndpointRole.Host ? ">" : "<")} {frame.Name}{(frame.ReplyExpected ? " W" : "")}"),
    ];

    /// <summary>Gets what the run says is not as it should be.</summary>
    public static string[] Issues(this ISimulationRun run) => [.. run.Trace.Read().OfType<IssueNoted>().Select(noted => noted.Issue.ToString())];

    public static void Passed((RunResult Result, ISimulationRun Run) run)
        => Assert.True(run.Result.Outcome == RunOutcome.Passed, $"{run.Result}\n{string.Join('\n', run.Run.Trace.Read())}");
}
