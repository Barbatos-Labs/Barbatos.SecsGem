// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Customers;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Validation;

namespace Barbatos.SecsGemStudio.Editing;

/// <summary>Makes a change that somebody made in the project of a customer.</summary>
/// <remarks>
/// What was changed there is compared with what was there. Of what is different, that which can be a customer's own
/// goes to the customer, and all the rest to everybody. So whoever only looks at the project of a customer and puts
/// it back changes nothing, and what is put back to what all have is no difference any more.
/// </remarks>
internal static class CustomerEditor
{
    /// <summary>Makes one change.</summary>
    /// <returns>The project after it, or why it cannot be made.</returns>
    public static EditStep Apply(SimulationProject project, Id<CustomerProfile> id, ProjectEdit edit, NodeCatalog catalog)
    {
        if (project.FindCustomer(id) is not { } customer)
        {
            return IssueKinds.NotFound.At(IssueLocation.Project, ("what", $"customer {id}"));
        }

        return edit switch
        {
            ChangeEndpoint change when project.FindEndpoint(change.Endpoint.Id) is { } ours => Change(project, customer, ours, change.Endpoint, catalog),
            ChangeLink change when project.FindLink(change.Link.Id) is { } ours => Change(project, customer, ours, change.Link, catalog),
            ChangeNode change when project.FindScenario(change.Scenario) is { } scenario && scenario.FindNode(change.Node.Id) is { } ours
                => Change(project, customer, scenario, ours, change.Node, catalog),
            AddNode add => Seen(ProjectEditor.Apply(project, add with { Node = Ours(add.Node, add.Node.Endpoint) }, catalog), add.Scenario, add.Node),
            Connect { Edge.To.Port: NodeType.MachinePort } connect => Join(connect),
            _ => ProjectEditor.Apply(project, edit, catalog),
        };

        // Somebody who adds a step writes the numbers that they see.
        Node Ours(Node node, Id<Endpoint>? machine) => machine is { } known ? customer.For(known).Numbers.Back().Apply(node, catalog.Find(node.Type)) : node;

        // Only now it is known which machine the numbers in the step are of.
        EditStep Join(Connect connect)
        {
            var before = project.FindScenario(connect.Scenario) is { } scenario && scenario.FindNode(connect.Edge.To.Node) is { } node ? (scenario, node) : default;
            var step = ProjectEditor.Apply(project, connect, catalog);

            return before.node is { Endpoint: null } alone
                && step.Project?.FindScenario(connect.Scenario) is { } joined
                && joined.MachineOf(alone) is { } machine
                    ? Seen(step.Project.ReplaceScenario(joined.ReplaceNode(Ours(alone, machine), catalog)), connect.Scenario, alone.For(before.scenario, customer, catalog))
                    : step;
        }

        // Whatever everybody has now, the customer has what was written.
        EditStep Seen(EditStep step, Id<Scenario> where, Node written)
            => step.Project?.FindScenario(where) is { } scenario && scenario.FindNode(written.Id) is { } ours
                ? Change(step.Project, customer, scenario, ours, written, catalog)
                : step;
    }

    private static EditStep Change(SimulationProject project, CustomerProfile customer, Endpoint ours, Endpoint after, NodeCatalog catalog)
    {
        after = ProjectEditor.Tidy(after);
        var change = customer.For(ours.Id);
        var before = change.ApplyTo(ours);
        var numbers = after.Definition == before.Definition ? change.Numbers : change.Numbers.Learn(ours.Definition, after.Definition);

        if (numbers is null)
        {
            return Taken();
        }

        change = change with
        {
            Drive = Own(change.Drive, ours.Drive, before.Drive, after.Drive),
            Model = Own(change.Model, ours.Definition.Model, before.Definition.Model, after.Definition.Model),
            Revision = Own(change.Revision, ours.Definition.Revision, before.Definition.Revision, after.Definition.Revision),
            Numbers = numbers,
        };

        if (after.Role == EndpointRole.Host)
        {
            change = change with { Model = null, Revision = null };
        }

        var forAll = after with
        {
            Drive = ours.Drive,
            Definition = after.Definition == before.Definition
                ? ours.Definition
                : numbers.Back().Apply(after.Definition) with { Model = ours.Definition.Model, Revision = ours.Definition.Revision },
        };
        forAll = ProjectEditor.Tidy(forAll);

        // Whatever goes where, the customer has what was written, or it is not done.
        if (change.ApplyTo(forAll) != after)
        {
            return Taken();
        }

        var step = ProjectEditor.Apply(project, new ChangeEndpoint(forAll), catalog);

        // What is gone takes its number with it, unless something still speaks of it: that should not begin to speak
        // of another number.
        return Both(step, customer.With(change)) is { Project: { } kept }
            && Both(step, customer.With(change with { Numbers = numbers.Within(forAll.Definition) })) is { Project: { } tidy }
                ? kept.For(kept.FindCustomer(customer.Id)!, catalog) == tidy.For(tidy.FindCustomer(customer.Id)!, catalog) ? tidy : kept
                : step;

        Issue Taken()
            => IssueKinds.NumberTaken.At(new IssueLocation { Endpoint = ours.Id, Customer = customer.Id }, ("customer", customer.Name), ("machine", ours.Name));
    }

    private static EditStep Change(SimulationProject project, CustomerProfile customer, Link ours, Link after, NodeCatalog catalog)
    {
        var change = customer.For(ours.Id);
        var before = change.ApplyTo(ours);

        // Of a link, only who is at its ends is everybody's.
        var forAll = ours with
        {
            Host = ours.Host with { Endpoint = after.Host.Endpoint },
            Equipment = ours.Equipment with { Endpoint = after.Equipment.Endpoint },
        };

        return Both(ProjectEditor.Apply(project, new ChangeLink(forAll), catalog), customer.With(change with
        {
            HostMode = Own(change.HostMode, ours.Host.Mode, before.Host.Mode, after.Host.Mode),
            EquipmentMode = Own(change.EquipmentMode, ours.Equipment.Mode, before.Equipment.Mode, after.Equipment.Mode),
            HostDeviceId = Own(change.HostDeviceId, ours.Host.DeviceId, before.Host.DeviceId, after.Host.DeviceId),
            EquipmentDeviceId = Own(change.EquipmentDeviceId, ours.Equipment.DeviceId, before.Equipment.DeviceId, after.Equipment.DeviceId),
            Transport = Own(change.Transport, ours.Transport, before.Transport, after.Transport),
            T3 = Own(change.T3, ours.Timers.T3, before.Timers.T3, after.Timers.T3),
            T5 = Own(change.T5, ours.Timers.T5, before.Timers.T5, after.Timers.T5),
            T6 = Own(change.T6, ours.Timers.T6, before.Timers.T6, after.Timers.T6),
            T7 = Own(change.T7, ours.Timers.T7, before.Timers.T7, after.Timers.T7),
            T8 = Own(change.T8, ours.Timers.T8, before.Timers.T8, after.Timers.T8),
            LinkTest = Own(change.LinkTest, ours.Timers.LinkTest, before.Timers.LinkTest, after.Timers.LinkTest),
            Delay = Own(change.Delay, ours.Delay, before.Delay, after.Delay),
        }));
    }

    private static EditStep Change(SimulationProject project, CustomerProfile customer, Scenario scenario, Node ours, Node after, NodeCatalog catalog)
    {
        var change = customer.For(scenario.Id, ours.Id);
        var before = ours.For(scenario, customer, catalog);
        var fields = before.Parameters.Concat(after.Parameters).Select(field => field.Name).Distinct().Where(name => after[name] != before[name]).ToArray();

        // Which ports a step has is everybody's: the edges at them are.
        var isShape = catalog.Find(ours.Type) is { PortsFromFields: not null } type && type.PortsOf(after) != type.PortsOf(before);
        var step = ProjectEditor.Apply(
            project,
            new ChangeNode(scenario.Id, after with
            {
                IsDisabled = ours.IsDisabled,
                Parameters = isShape
                    ? ours.Parameters.RemoveAll(field => fields.Contains(field.Name)).AddRange(after.Parameters.Where(field => fields.Contains(field.Name)))
                    : ours.Parameters,
            }),
            catalog);

        if (step.Project?.FindScenario(scenario.Id) is not { } changed || changed.FindNode(ours.Id) is not { } forAll)
        {
            return step;
        }

        // With the machine that it is about by now, because the numbers are those of that one.
        var plain = forAll.WithNumbers(changed, customer, catalog);

        foreach (var name in fields)
        {
            change = change.With(name, after[name] == plain[name] ? null : new FieldOverride(name, after[name]));
        }

        return Both(step, customer.With(change with { IsDisabled = Own(change.IsDisabled, ours.IsDisabled, before.IsDisabled, after.IsDisabled) }));
    }

    private static EditStep Both(EditStep forAll, CustomerProfile customer) => forAll.Project is { } changed ? changed.ReplaceCustomer(customer) : forAll;

    /// <summary>Says what the customer has of their own after a change: what they had, if nobody touched it.</summary>
    private static T? Own<T>(T? now, T ours, T before, T after)
        where T : struct
        => EqualityComparer<T>.Default.Equals(before, after) ? now : EqualityComparer<T>.Default.Equals(ours, after) ? null : after;

    /// <inheritdoc cref="Own{T}(T?, T, T, T)"/>
    private static T? Own<T>(T? now, T ours, T before, T after)
        where T : class
        => before.Equals(after) ? now : ours.Equals(after) ? null : after;
}
