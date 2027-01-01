// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Validation;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGemStudio.Simulation;

/// <summary>Runs scenarios, with whatever kits there are to do the work of their nodes.</summary>
internal sealed class SimulationEngine(NodeCatalog catalog, IEnumerable<INodeKit> kits, TimeProvider time, ILogger<SimulationEngine> logger) : ISimulationEngine
{
    private readonly INodeKit[] _kits = [.. kits];

    /// <inheritdoc/>
    public ValueList<Issue> WhyNot(RunRequest request)
    {
        var found = new List<Issue>();

        if (request.Scenario is { } scenario)
        {
            if (request.Project.FindScenario(scenario) is null)
            {
                found.Add(IssueKinds.NotInProject.At(IssueLocation.Project, ("what", "scenario"), ("id", scenario.Value)));
            }
        }
        else if (!request.Project.Products.Any(product => product is { Share: > 0, Route.Count: > 0 }))
        {
            found.Add(IssueKinds.NothingToMake.At(IssueLocation.Project));
        }

        found.AddRange(_kits.SelectMany(kit => kit.WhyNot(request)));
        return found.ToValueList();
    }

    /// <inheritdoc/>
    public ISimulationRun Start(RunRequest request)
        => WhyNot(request) is [var first, ..]
            ? throw new ArgumentException(first.ToString(), nameof(request))
            : new SimulationRun(request, catalog, _kits, time, logger);
}
