// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGemStudio.Domain.Production;

namespace Barbatos.SecsGemStudio.Domain.Validation;

/// <summary>What there is to say about what the factory makes, and about how it is kept busy.</summary>
internal sealed class ProductionCheck(SimulationProject project, List<Issue> found)
{
    /// <summary>What a place in the plan begins with.</summary>
    public const string Plan = "plan.";

    public void Run()
    {
        foreach (var product in project.Products)
        {
            var where = new IssueLocation { Product = product.Id };
            Coded(where, "lotCode", product.LotCode, hasLot: false);
            Coded(where, "unitCode", product.UnitCode, hasLot: true);
            InRange(where, "lotSize", product.LotSize);
            InRange(where, "share", product.Share);

            if (product.Route.Count == 0)
            {
                found.Add(IssueKinds.NoRoute.At(where, ("product", product.Name)));
            }

            for (var index = 0; index < product.Route.Count; index++)
            {
                CheckStep(where with { Step = index }, product.Route[index]);
            }
        }

        if (project.Products.Count > 0)
        {
            var plan = project.Plan;
            InRange(IssueLocation.Project, "releaseSeconds", plan.ReleaseSeconds, Plan);
            InRange(IssueLocation.Project, "mostLots", plan.MostLots, Plan);
            InRange(IssueLocation.Project, "hotRate", plan.HotRate, Plan);
            InRange(IssueLocation.Project, "moveSeconds", plan.MoveSeconds, Plan);

            if (plan.Lots is { } lots)
            {
                InRange(IssueLocation.Project, "lots", lots, Plan);
            }
        }
    }

    private void CheckStep(IssueLocation where, Operation step)
    {
        InRange(where, "seconds", step.Seconds);
        InRange(where, "spread", step.Spread);
        InRange(where, "failRate", step.FailRate);

        if (step.Machines.Count == 0)
        {
            found.Add(IssueKinds.NoMachine.At(where with { Member = "machines" }, ("step", step.Name)));
        }

        foreach (var machine in step.Machines.Where(machine => project.FindEndpoint(machine) is not { Role: EndpointRole.Equipment }))
        {
            found.Add(IssueKinds.NotInProject.At(where with { Member = "machines" }, ("what", "machine"), ("id", machine.Value)));
        }

        foreach (var (member, scenario) in new[] { ("preparation", step.Preparation), ("scenario", step.Scenario) })
        {
            if (scenario is { } id && project.FindScenario(id) is null)
            {
                found.Add(IssueKinds.NotInProject.At(where with { Member = member }, ("what", "scenario"), ("id", id.Value)));
            }
        }

        foreach (var material in step.Materials)
        {
            Coded(where, "materials", material.Code, hasLot: false);
            InRange(where, "lasts", material.Lasts);
        }
    }

    private void Coded(IssueLocation where, string member, string code, bool hasLot)
    {
        if (!CodePattern.IsValid(code, hasLot))
        {
            found.Add(IssueKinds.BadCode.At(where with { Member = member }, ("code", code), ("rule", CodePattern.Rule(hasLot))));
        }
    }

    private void InRange(IssueLocation where, string parameter, decimal value, string place = "")
    {
        var (least, most) = ProductionRange.All[parameter];

        if (value < least || value > most)
        {
            found.Add(IssueKinds.OutOfRange.At(
                where with { Member = place + parameter },
                ("parameter", parameter),
                ("value", value.ToString(CultureInfo.InvariantCulture)),
                ("least", least.ToString(CultureInfo.InvariantCulture)),
                ("most", most.ToString(CultureInfo.InvariantCulture))));
        }
    }
}
