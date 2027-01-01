// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using System.Diagnostics;
using Barbatos.SecsGemStudio.Codes;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Customers;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Persistence;
using Barbatos.SecsGemStudio.Running;
using Barbatos.SecsGemStudio.SecsGem;
using Barbatos.SecsGemStudio.Simulation;
using Microsoft.Extensions.DependencyInjection;

namespace Barbatos.SecsGemStudio.Headless;

/// <summary>How a scenario went.</summary>
internal enum CaseOutcome
{
    Passed,
    Failed,

    /// <summary>It was not run, and nobody asked for it by its name.</summary>
    Skipped,
}

/// <summary>One scenario or the line, for one customer or for all.</summary>
/// <param name="Name">What people call it.</param>
/// <param name="Customer">The customer, or nothing for what all have.</param>
/// <param name="Outcome">How it went.</param>
/// <param name="Took">How long, in the time of this computer.</param>
/// <param name="Why">What was wrong, or why it was not run.</param>
/// <param name="Trace">What happened, if it is worth reading.</param>
/// <param name="Made">What the line has made, if it was the line.</param>
internal sealed record CaseResult(string Name, CustomerProfile? Customer, CaseOutcome Outcome, TimeSpan Took, ValueList<Reason> Why, string Trace, string Made = "");

/// <summary>Why something is as it is.</summary>
/// <param name="Code">What names it for good.</param>
/// <param name="Text">What it says.</param>
internal sealed record Reason(string Code, string Text)
{
    public static Reason Of(Issue issue)
    {
        string?[] where = [issue.Where.Scenario?.Value, issue.Where.Node?.Value, issue.Where.Member, issue.Where.Link?.Value, issue.Where.Endpoint?.Value];
        var place = string.Join("/", where.OfType<string>());
        return new Reason(issue.Code, place.Length == 0 ? issue.Message : $"{place}: {issue.Message}");
    }

    public override string ToString() => $"{Code} {Text}";
}

/// <summary>Studio without its window: it opens a project, runs what it is told to, and says how that went.</summary>
/// <remarks>
/// It never reaches a real machine. What may do so is for a person to say who sits in front of Studio, and a build
/// server is none.
/// </remarks>
internal static class HeadlessRun
{
    private const int NoneFailed = 0;
    private const int OneFailed = 1;
    private const int NothingToRun = 2;

    /// <summary>What the line is called where a scenario has its name.</summary>
    private const string TheLine = "Line";

    /// <summary>How many lots are enough to see whether a line works that never stops.</summary>
    private const int EnoughLots = 20;

    private const int MostLotsNamed = 10;

    // Half of what the clock can do while everybody is busy, because a build server may be busy with something else.
    private const double SpeedOfAScenario = 10;

    private const double SpeedOfTheLine = 200;

    /// <summary>Runs, and gives what the program ends with.</summary>
    public static async Task<int> RunAsync(string[] args, TextWriter output, TextWriter error)
    {
        if (args is ["--help" or "-h", ..])
        {
            await output.WriteLineAsync(RunOptions.Usage);
            return NoneFailed;
        }

        try
        {
            return await RunAsync(RunOptions.Parse(args), output);
        }
        catch (FormatException exception)
        {
            await error.WriteLineAsync(exception.Message);
            await error.WriteLineAsync();
            await error.WriteLineAsync(RunOptions.Usage);
        }
        catch (ProjectFormatException exception)
        {
            foreach (var problem in exception.Problems)
            {
                await error.WriteLineAsync(problem.ToString());
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            await error.WriteLineAsync(exception.Message);
        }

        return NothingToRun;
    }

    private static async Task<int> RunAsync(RunOptions options, TextWriter output)
    {
        await using var services = new ServiceCollection()
            .AddStudioPersistence().AddSimulation().AddStudioSecsGem().AddStudioCodes().AddStudioRunning()
            .BuildServiceProvider();

        var session = services.GetRequiredService<IProjectSession>();

        if (!Path.Exists(options.Project))
        {
            throw new IOException($"There is nothing at {Path.GetFullPath(options.Project)}");
        }

        var all = File.Exists(options.Project)
            ? session.New(await services.GetRequiredService<IProjectPackages>().ReadAsync(options.Project))
            : await session.OpenAsync(options.Project);

        // A build server waits for an end, whatever the plan says. Nothing of this is saved.
        if (all.Project is { Products.Count: > 0, Plan: var plan } && (options.Lots ?? plan.Lots ?? EnoughLots) is var lots && lots != plan.Lots)
        {
            all = session.New(all.Project with { Plan = plan with { Lots = lots } });
        }

        var cases = Choose(all, options);
        var results = new List<CaseResult>();
        await output.WriteLineAsync(all.Project.Name);

        foreach (var (state, scenario) in cases)
        {
            // Whoever asked for it by name is told that it cannot be. Whoever asked for all of them is not to fail for it.
            var result = options.Scenarios.Count == 0 && !options.IsLineWanted && state.Project.LeadsOutside(scenario?.Id)
                ? new CaseResult(scenario?.Name ?? TheLine, state.Customer, CaseOutcome.Skipped, TimeSpan.Zero, [Reason.Of(IssueKinds.OutsideNotAllowed.At(new IssueLocation { Scenario = scenario?.Id }))], string.Empty)
                : await RunAsync(services, state, scenario, options);

            results.Add(result);
            await output.WriteLineAsync($"  {result.Outcome,-7}  {RunReport.NameOf(result)}  ({result.Took.TotalSeconds:0.0} s)");

            if (result.Made.Length > 0)
            {
                await output.WriteLineAsync($"           {result.Made}");
            }

            foreach (var reason in result.Why)
            {
                await output.WriteLineAsync($"           {reason}");
            }
        }

        int Count(CaseOutcome outcome) => results.Count(result => result.Outcome == outcome);
        await output.WriteLineAsync($"{Count(CaseOutcome.Passed)} passed, {Count(CaseOutcome.Failed)} failed, {Count(CaseOutcome.Skipped)} skipped.");

        if (options.Report is { } report)
        {
            await RunReport.WriteAsync(report, all.Project, results);
        }

        return Count(CaseOutcome.Failed) > 0 ? OneFailed : Count(CaseOutcome.Passed) > 0 ? NoneFailed : NothingToRun;
    }

    private static async Task<CaseResult> RunAsync(IServiceProvider services, ProjectState state, Scenario? scenario, RunOptions options)
    {
        var begun = Stopwatch.GetTimestamp();
        var speed = options.Speed ?? (scenario is null ? SpeedOfTheLine : SpeedOfAScenario);
        var start = services.GetRequiredService<IRunControl>().Start(scenario?.Id, speed, customer: state.Customer?.Id);

        if (!start.IsStarted)
        {
            return Failed(start.Refusals.Select(Reason.Of));
        }

        ValueList<Reason> late = [];
        await using var run = start.Run;

        try
        {
            await run.Completion.WaitAsync(options.Timeout, TimeProvider.System);
        }
        catch (TimeoutException)
        {
            late = [new Reason("timeout", $"It was not over after {options.Timeout.TotalSeconds:0.###} s, and was stopped.")];
            run.Stop();
        }

        var result = await run.Completion;

        // The result names the first of them, and whoever reads it wants to know it of all.
        var stuck = (run.Line?.Lots ?? [])
            .Where(lot => lot.Trouble is not null)
            .Take(MostLotsNamed)
            .Select(lot => Reason.Of(lot.Trouble!) is var why ? why with { Text = $"{lot.Id}: {why.Text}" } : null)
            .OfType<Reason>();

        return late.Count > 0 || result.Outcome is RunOutcome.Failed or RunOutcome.Stopped
            ? Failed([.. late, .. result.Reason is { } reason ? [Reason.Of(reason)] : Array.Empty<Reason>(), .. stuck], TraceText.Of(run.Trace, services.GetRequiredService<IFrameReader>()), MadeBy(run))
            : new CaseResult(Name(), state.Customer, CaseOutcome.Passed, Stopwatch.GetElapsedTime(begun), [], string.Empty, MadeBy(run));

        string Name() => scenario?.Name ?? TheLine;

        CaseResult Failed(IEnumerable<Reason> why, string trace = "", string made = "")
            => new(Name(), state.Customer, CaseOutcome.Failed, Stopwatch.GetElapsedTime(begun), why.ToValueList(), trace, made);

        static string MadeBy(ISimulationRun run) => run.Line?.Count is { } count
            ? string.Create(CultureInfo.InvariantCulture, $"{count.Done} lots done, {count.Held} on hold, {count.Good} units good and {count.Bad} bad, in {run.Elapsed.TotalHours:0.0} simulated hours")
            : string.Empty;
    }

    /// <summary>Finds what is to be run, and for whom.</summary>
    /// <exception cref="FormatException">Something is asked for that is not there.</exception>
    /// <returns>What is to be run. Without a scenario it is the line.</returns>
    private static List<(ProjectState State, Scenario? Scenario)> Choose(ProjectState all, RunOptions options)
    {
        var customers = options.IsForAllCustomers ? [null, .. all.Project.Customers.Select(customer => (Id<CustomerProfile>?)customer.Id)] : options.Customers;
        var cases = new List<(ProjectState, Scenario?)>();

        if (options.IsLineWanted && all.Project.Products.Count == 0)
        {
            throw new FormatException("The project makes nothing, so it has no line.");
        }

        foreach (var customer in customers)
        {
            var state = customer is not { } id ? all
                : all.For(id) ?? throw new FormatException($"There is no customer '{id}'. {Those(all.Project.Customers.Select(known => known.Id.Value))}");

            // One that another one calls is a part of that, and may mean nothing by itself. Nor does one without a lot that needs one.
            var parts = state.Project.Scenarios
                .SelectMany(scenario => state.Project.ScenariosFrom(scenario.Id).Skip(1))
                .Concat(state.Project.ScenariosOfLine())
                .Select(scenario => scenario.Id)
                .ToHashSet();

            var isAll = options.Scenarios.Count == 0 && !options.IsLineWanted;
            var scenarios = isAll
                ? state.Project.Scenarios.Where(scenario => !parts.Contains(scenario.Id))
                : options.Scenarios.Select(wanted => state.Project.FindScenario(wanted)
                    ?? throw new FormatException($"There is no scenario '{wanted}'. {Those(state.Project.Scenarios.Select(known => known.Id.Value))}"));

            cases.AddRange(scenarios.Select(scenario => (state, (Scenario?)scenario)));

            if (options.IsLineWanted || isAll && state.Project.Products.Count > 0)
            {
                cases.Add((state, null));
            }
        }

        return cases;

        static string Those(IEnumerable<string> known) => string.Join(", ", known) is { Length: > 0 } names ? $"There is: {names}." : "There is none at all.";
    }
}
