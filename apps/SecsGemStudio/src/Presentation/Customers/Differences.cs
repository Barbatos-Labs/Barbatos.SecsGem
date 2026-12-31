// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Customers;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Presentation.Texts;

namespace Barbatos.SecsGemStudio.Presentation.Customers;

/// <summary>One thing that a customer has in another way.</summary>
/// <param name="target">What selects it.</param>
/// <param name="where">What it is about.</param>
/// <param name="what">What of that.</param>
/// <param name="ours">What all have.</param>
/// <param name="theirs">What the customer has.</param>
/// <param name="without">Takes it out of what is different.</param>
public sealed class DifferenceRow(Selected target, string where, string what, string ours, string theirs, Func<CustomerProfile, CustomerProfile> without)
{
    /// <summary>Gets what selects it.</summary>
    public Selected Target => target;

    /// <summary>Gets what it is about: a machine, a link or a step.</summary>
    public string Where => where;

    /// <summary>Gets what of that.</summary>
    public string What => what;

    /// <summary>Gets what all have.</summary>
    public string Ours => ours;

    /// <summary>Gets what the customer has.</summary>
    public string Theirs => theirs;

    internal CustomerProfile Without(CustomerProfile customer) => without(customer);
}

/// <summary>Says all that is different for a customer, one line for each.</summary>
internal sealed class Differences
{
    private readonly SimulationProject _ours;
    private readonly SimulationProject _theirs;
    private readonly NodeCatalog _catalog;
    private readonly IStudioTexts _texts;
    private readonly List<DifferenceRow> _rows = [];

    private Differences(SimulationProject ours, SimulationProject theirs, NodeCatalog catalog, IStudioTexts texts)
        => (_ours, _theirs, _catalog, _texts) = (ours, theirs, catalog, texts);

    private string Nothing => _texts["difference.nothing"];

    /// <summary>Says it.</summary>
    /// <param name="ours">The project as all have it, with its customers.</param>
    /// <param name="theirs">The project as the customer has it.</param>
    /// <param name="customer">The customer.</param>
    /// <param name="catalog">The kinds of step.</param>
    /// <param name="texts">The words.</param>
    public static IReadOnlyList<DifferenceRow> Of(SimulationProject ours, SimulationProject theirs, CustomerProfile customer, NodeCatalog catalog, IStudioTexts texts)
    {
        var differences = new Differences(ours, theirs, catalog, texts);
        customer.Endpoints.ToList().ForEach(differences.Add);
        customer.Links.ToList().ForEach(differences.Add);
        customer.Nodes.ToList().ForEach(differences.Add);
        return differences._rows;
    }

    private void Add(EndpointOverride change)
    {
        // What it is about may be gone, after a merge. Then it is still here to be taken away.
        var ours = _ours.FindEndpoint(change.Endpoint);
        var definition = ours?.Definition ?? EquipmentDefinition.Empty;

        void Put(string what, string? own, string theirs, Func<EndpointOverride, EndpointOverride> without) => _rows.Add(new DifferenceRow(
            new SelectedEndpoint(change.Endpoint), ours?.Name ?? change.Endpoint.Value, what, own ?? Nothing, theirs, customer => customer.With(without(customer.For(change.Endpoint)))));

        if (change.Drive is { } drive)
        {
            Put(_texts["difference.who"], ours is null ? null : _texts[$"difference.drive.{ours.Drive}"], _texts[$"difference.drive.{drive}"], own => own with { Drive = null });
        }

        if (change.Model is { } model)
        {
            Put(_texts["inspector.model"], ours?.Definition.Model, model, own => own with { Model = null });
        }

        if (change.Revision is { } revision)
        {
            Put(_texts["inspector.revision"], ours?.Definition.Revision, revision, own => own with { Revision = null });
        }

        void Numbers<T>(ValueList<Renamed<T>> changes, string kind, Func<T, string?> nameOf, Func<Renumbering, ValueList<Renamed<T>>, Renumbering> with, Func<Renumbering, ValueList<Renamed<T>>> of)
            where T : IComparable<T>, IEquatable<T>
        {
            foreach (var number in changes)
            {
                Put(
                    nameOf(number.From) is { Length: > 0 } name ? $"{kind} · {name}" : kind,
                    $"{number.From}",
                    $"{number.To}",
                    own => own with { Numbers = with(own.Numbers, of(own.Numbers).RemoveAll(other => other.From.Equals(number.From))) });
            }
        }

        Numbers(change.Numbers.Variables, "VID", id => definition.Variables.Find(one => one.Id == id)?.Name, (numbers, left) => numbers with { Variables = left }, numbers => numbers.Variables);
        Numbers(change.Numbers.Constants, "ECID", id => definition.Constants.Find(one => one.Id == id)?.Name, (numbers, left) => numbers with { Constants = left }, numbers => numbers.Constants);
        Numbers(change.Numbers.Events, "CEID", id => definition.Events.Find(one => one.Id == id)?.Name, (numbers, left) => numbers with { Events = left }, numbers => numbers.Events);
        Numbers(change.Numbers.Reports, "RPTID", _ => null, (numbers, left) => numbers with { Reports = left }, numbers => numbers.Reports);
        Numbers(change.Numbers.Alarms, "ALID", id => definition.Alarms.Find(one => one.Id == id)?.Text, (numbers, left) => numbers with { Alarms = left }, numbers => numbers.Alarms);
        Numbers(change.Numbers.Commands, _texts["difference.command"], _ => null, (numbers, left) => numbers with { Commands = left }, numbers => numbers.Commands);
    }

    private void Add(LinkOverride change)
    {
        var ours = _ours.FindLink(change.Link);
        var where = ours is null ? change.Link.Value : $"{NameOf(ours.Host)} – {NameOf(ours.Equipment)}";
        string NameOf(LinkEnd end) => _ours.FindEndpoint(end.Endpoint)?.Name ?? end.Endpoint.Value;

        void Put<T>(string what, T? theirs, Func<Link, T> of, Func<T, string> text, Func<LinkOverride, LinkOverride> without)
        {
            if (theirs is not null)
            {
                _rows.Add(new DifferenceRow(
                    new SelectedLink(change.Link), where, what, ours is null ? Nothing : text(of(ours)), text(theirs), customer => customer.With(without(customer.For(change.Link)))));
            }
        }

        void Time(string what, TimeSpan? theirs, Func<Link, TimeSpan> of, Func<LinkOverride, LinkOverride> without)
            => Put(what, theirs, link => (TimeSpan?)of(link), time => $"{(decimal)time!.Value.Ticks / TimeSpan.TicksPerSecond:0.###} s", without);

        string Mode(ConnectionMode? mode) => _texts[$"mode.{mode}"];
        var machine = _texts["link.machine"];

        Put($"HOST · {_texts["difference.mode"]}", change.HostMode, link => (ConnectionMode?)link.Host.Mode, Mode, own => own with { HostMode = null });
        Put($"{machine} · {_texts["difference.mode"]}", change.EquipmentMode, link => (ConnectionMode?)link.Equipment.Mode, Mode, own => own with { EquipmentMode = null });
        Put("HOST · device id", change.HostDeviceId, link => (ushort?)link.Host.DeviceId, id => $"{id}", own => own with { HostDeviceId = null });
        Put($"{machine} · device id", change.EquipmentDeviceId, link => (ushort?)link.Equipment.DeviceId, id => $"{id}", own => own with { EquipmentDeviceId = null });
        Put(_texts["difference.transport"], change.Transport, link => link.Transport, way => way is TcpTransport tcp ? $"{tcp.Address}:{tcp.Port}" : _texts["difference.in-memory"], own => own with { Transport = null });
        Time("T3", change.T3, link => link.Timers.T3, own => own with { T3 = null });
        Time("T5", change.T5, link => link.Timers.T5, own => own with { T5 = null });
        Time("T6", change.T6, link => link.Timers.T6, own => own with { T6 = null });
        Time("T7", change.T7, link => link.Timers.T7, own => own with { T7 = null });
        Time("T8", change.T8, link => link.Timers.T8, own => own with { T8 = null });
        Time("Linktest", change.LinkTest, link => link.Timers.LinkTest, own => own with { LinkTest = null });
        Time(_texts["link.delay"], change.Delay, link => link.Delay, own => own with { Delay = null });
    }

    private void Add(NodeOverride change)
    {
        var (scenario, seen) = (_ours.FindScenario(change.Scenario), _theirs.FindScenario(change.Scenario));
        var (ours, theirs) = (scenario?.FindNode(change.Node), seen?.FindNode(change.Node));
        var where = $"{scenario?.Name ?? change.Scenario.Value} › {(ours is null ? change.Node.Value : _texts.TitleOf(ours))}";
        var type = ours is null ? null : _catalog.Find(ours.Type);

        void Put(string what, string own, string other, Func<NodeOverride, NodeOverride> without) => _rows.Add(new DifferenceRow(
            new SelectedNodes(change.Scenario, [change.Node]), where, what, own, other, customer => customer.With(without(customer.For(change.Scenario, change.Node)))));

        if (change.IsDisabled is { } isDisabled)
        {
            Put(_texts["inspector.disabled"], YesOrNo(ours?.IsDisabled), YesOrNo(isDisabled), own => own with { IsDisabled = null });
        }

        foreach (var field in change.Fields)
        {
            var parameter = type?.Parameters.Find(known => known.Name == field.Name);
            Put(
                _texts.Find(TextExtensions.ParameterName(field.Name)) ?? field.Name,
                Text(_ours, scenario, ours, ours?[field.Name]),
                Text(_theirs, seen, theirs, field.Value),
                own => own.With(field.Name, null));

            string Text(SimulationProject project, Scenario? place, Node? step, ParameterValue? value)
            {
                var machine = step is not null && place?.MachineOf(step) is { } id ? project.FindEndpoint(id) : null;
                return value is not null && new ValueTexts(_texts, project, machine).Of(parameter, value) is { Length: > 0 } text ? text : Nothing;
            }
        }

        string YesOrNo(bool? value) => value is { } known ? _texts[known ? "value.yes" : "value.no"] : Nothing;
    }
}
