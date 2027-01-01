// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Customers;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Production;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Headless;

/// <summary>What somebody wrote on the command line.</summary>
internal sealed record RunOptions
{
    public const string Usage = """
        Runs the scenarios of a project and its line without a window, for a build server.

          SecsGemStudio.Bridge run <project> [options]

          <project>            The folder of a project, or a package (.sgspkg).
          --scenario <id>      Which one. It can be there more than once. Without it and without --line, all that no
                               other one calls and no lot needs, and then the line if the project makes something.
          --line               The line: lots of all products, each through the machines of its route.
          --lots <number>      How many lots the line makes. Without it what the plan says, or 20 if that never stops.
          --customer <id>      As this customer has it. It can be there more than once.
          --all-customers      As all have it, and then as each customer has it.
          --speed <number>     How many simulated seconds one second is, from 0.1 to 1000. Without it, 10, or 200
                               for the line.
          --timeout <seconds>  How long each of them may take, in seconds of this computer. Without it, 300.
          --report <file>      Where to write how it went, as JUnit XML.

        It ends with 0 if none failed, with 1 if one did, and with 2 if there was nothing that could be run.
        """;

    public required string Project { get; init; }

    public IReadOnlyList<Id<Scenario>> Scenarios { get; init; } = [];

    /// <summary>Gets a value indicating whether somebody asked for the line by itself.</summary>
    public bool IsLineWanted { get; init; }

    /// <summary>Gets how many lots the line makes, or nothing for what the plan says.</summary>
    public int? Lots { get; init; }

    /// <summary>Gets for whom to run them. Nothing stands for what all have.</summary>
    public IReadOnlyList<Id<CustomerProfile>?> Customers { get; init; } = [null];

    public bool IsForAllCustomers { get; init; }

    /// <summary>Gets the speed, or nothing for the usual one.</summary>
    public double? Speed { get; init; }

    public TimeSpan Timeout { get; init; } = TimeSpan.FromMinutes(5);

    public string? Report { get; init; }

    /// <summary>Reads what is there.</summary>
    /// <exception cref="FormatException">It is not to be understood. The message says what.</exception>
    public static RunOptions Parse(IReadOnlyList<string> args)
    {
        string? project = null;
        var (scenarios, customers) = (new List<Id<Scenario>>(), new List<Id<CustomerProfile>?>());
        var options = new RunOptions { Project = string.Empty };

        for (var i = 0; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "--scenario":
                    scenarios.Add(Id<Scenario>(Next(ref i)));
                    break;
                case "--line":
                    options = options with { IsLineWanted = true };
                    break;
                case "--lots":
                    options = options with { Lots = (int)Number(ref i, number => double.IsInteger(number) && number >= (double)ProductionRange.All["lots"].Least && number <= (double)ProductionRange.All["lots"].Most) };
                    break;
                case "--customer":
                    customers.Add(Id<CustomerProfile>(Next(ref i)));
                    break;
                case "--all-customers":
                    options = options with { IsForAllCustomers = true };
                    break;
                case "--speed":
                    options = options with { Speed = Number(ref i, RunRequest.IsSpeed) };
                    break;
                case "--timeout":
                    options = options with { Timeout = TimeSpan.FromSeconds(Number(ref i, seconds => seconds is > 0 and <= 86_400)) };
                    break;
                case "--report":
                    options = options with { Report = Next(ref i) };
                    break;
                case var other when other.StartsWith('-'):
                    throw new FormatException($"There is no option {other}.");
                case var place when project is null:
                    project = place;
                    break;
                case var more:
                    throw new FormatException($"One project at a time: {project} and {more}.");
            }
        }

        if (options.IsForAllCustomers && customers.Count > 0)
        {
            throw new FormatException("Either --customer or --all-customers.");
        }

        return options with
        {
            Project = project ?? throw new FormatException("It does not say which project."),
            Scenarios = [.. scenarios.Distinct()],
            Customers = customers.Count == 0 ? options.Customers : [.. customers.Distinct()],
        };

        string Next(ref int i) => i + 1 < args.Count && !args[i + 1].StartsWith("--", StringComparison.Ordinal)
            ? args[++i]
            : throw new FormatException($"Something is missing after {args[i]}.");

        double Number(ref int i, Func<double, bool> isOne)
        {
            var (option, text) = (args[i], Next(ref i));
            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && isOne(number)
                ? number
                : throw new FormatException($"{option} cannot be {text}.");
        }

        static Id<T> Id<T>(string text)
            => Domain.Id<T>.TryParse(text, out var id) ? id : throw new FormatException($"'{text}' is no identifier.");
    }
}
