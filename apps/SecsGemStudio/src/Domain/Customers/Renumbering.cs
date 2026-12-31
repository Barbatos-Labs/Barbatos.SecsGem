// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;

namespace Barbatos.SecsGemStudio.Domain.Customers;

/// <summary>Something that has another number or name.</summary>
/// <typeparam name="T">What the number or name is.</typeparam>
/// <param name="From">What the project has.</param>
/// <param name="To">What the customer has.</param>
public sealed record Renamed<T>(T From, T To)
    where T : IComparable<T>, IEquatable<T>;

/// <summary>The numbers and names that a customer has for the same things.</summary>
/// <remarks>
/// The end of a lot is event 1001 here and 30021 there, and it is the same event. So the number changes wherever
/// the machine is meant: in what it has, and in the fields of the steps that name it. What is inside a text, such
/// as SML, is the business of who wrote it.
/// </remarks>
public sealed record Renumbering
{
    /// <summary>Gets the one that changes nothing.</summary>
    public static Renumbering None { get; } = new();

    /// <summary>Gets the VIDs.</summary>
    public ValueList<Renamed<uint>> Variables { get; init => field = InOrder(value); } = [];

    /// <summary>Gets the ECIDs.</summary>
    public ValueList<Renamed<uint>> Constants { get; init => field = InOrder(value); } = [];

    /// <summary>Gets the CEIDs.</summary>
    public ValueList<Renamed<uint>> Events { get; init => field = InOrder(value); } = [];

    /// <summary>Gets the RPTIDs.</summary>
    public ValueList<Renamed<uint>> Reports { get; init => field = InOrder(value); } = [];

    /// <summary>Gets the ALIDs.</summary>
    public ValueList<Renamed<ulong>> Alarms { get; init => field = InOrder(value); } = [];

    /// <summary>Gets the names of remote commands.</summary>
    public ValueList<Renamed<string>> Commands { get; init => field = InOrder(value); } = [];

    /// <summary>Gets a value indicating whether it changes nothing.</summary>
    public bool IsEmpty => Variables.Count + Constants.Count + Events.Count + Reports.Count + Alarms.Count + Commands.Count == 0;

    /// <summary>Gets the one that takes this one back.</summary>
    public Renumbering Back() => IsEmpty ? this : new()
    {
        Variables = Back(Variables),
        Constants = Back(Constants),
        Events = Back(Events),
        Reports = Back(Reports),
        Alarms = Back(Alarms),
        Commands = Back(Commands),
    };

    /// <summary>Changes the numbers of what a machine has.</summary>
    public EquipmentDefinition Apply(EquipmentDefinition definition) => IsEmpty ? definition : definition with
    {
        Variables = definition.Variables.Map(variable => variable with { Id = Of(Variables, variable.Id) }),
        Constants = definition.Constants.Map(constant => constant with { Id = Of(Constants, constant.Id) }),
        Events = definition.Events.Map(@event => @event with { Id = Of(Events, @event.Id), Variables = @event.Variables.Map(id => Of(Variables, id)) }),
        Reports = definition.Reports.Map(report => report with { Id = Of(Reports, report.Id), Variables = report.Variables.Map(id => Of(Variables, id)) }),
        Alarms = definition.Alarms.Map(alarm => alarm with
        {
            Id = Of(Alarms, alarm.Id),
            SetEvent = alarm.SetEvent is { } set ? Of(Events, set) : null,
            ClearEvent = alarm.ClearEvent is { } clear ? Of(Events, clear) : null,
        }),
        Commands = definition.Commands.Map(command => command with { Name = Of(Commands, command.Name) }),
    };

    /// <summary>Leaves out the numbers of what a machine does not have.</summary>
    public Renumbering Within(EquipmentDefinition definition)
    {
        return new()
        {
            Variables = Of(Variables, definition.Variables.Select(variable => variable.Id)),
            Constants = Of(Constants, definition.Constants.Select(constant => constant.Id)),
            Events = Of(Events, definition.Events.Select(@event => @event.Id)),
            Reports = Of(Reports, definition.Reports.Select(report => report.Id)),
            Alarms = Of(Alarms, definition.Alarms.Select(alarm => alarm.Id)),
            Commands = Of(Commands, definition.Commands.Select(command => command.Name)),
        };

        static ValueList<Renamed<T>> Of<T>(ValueList<Renamed<T>> changes, IEnumerable<T> known)
            where T : IComparable<T>, IEquatable<T>
            => known.ToHashSet() is var ids ? changes.RemoveAll(change => !ids.Contains(change.From)) : changes;
    }

    /// <summary>Changes the numbers in the fields of a step that is about the machine.</summary>
    /// <param name="node">The step.</param>
    /// <param name="type">Its type, which says what a field is. Of one that is not known nothing is changed.</param>
    public Node Apply(Node node, NodeType? type)
    {
        if (IsEmpty || type is null)
        {
            return node;
        }

        var fields = node.Parameters.Map(field => type.Parameters.Find(parameter => parameter.Name == field.Name) is { } parameter
            ? field with { Value = Apply(parameter.Kind, field.Value) }
            : field);

        return ReferenceEquals(fields, node.Parameters) ? node : node with { Parameters = fields };
    }

    /// <summary>Learns from a change that somebody made in what the customer has.</summary>
    /// <remarks>
    /// As many of a kind as before are the same ones in the same order, and one with another number has got that.
    /// Where one was added or taken away, or where only their order is another, the numbers stay.
    /// </remarks>
    /// <param name="ours">What all have.</param>
    /// <param name="after">What the customer is to have.</param>
    /// <returns>
    /// The numbers, or nothing if two things would have the same one. It could not be said any more which of them
    /// all the others know under which number.
    /// </returns>
    public Renumbering? Learn(EquipmentDefinition ours, EquipmentDefinition after)
        => Learn(Variables, ours.Variables, after.Variables, variable => variable.Id) is { } variables
            && Learn(Constants, ours.Constants, after.Constants, constant => constant.Id) is { } constants
            && Learn(Events, ours.Events, after.Events, @event => @event.Id) is { } events
            && Learn(Reports, ours.Reports, after.Reports, report => report.Id) is { } reports
            && Learn(Alarms, ours.Alarms, after.Alarms, alarm => alarm.Id) is { } alarms
            && Learn(Commands, ours.Commands, after.Commands, command => command.Name) is { } commands
                ? new() { Variables = variables, Constants = constants, Events = events, Reports = reports, Alarms = alarms, Commands = commands }
                : null;

    private ParameterValue Apply(ParameterKind kind, ParameterValue value) => kind switch
    {
        ParameterKind.Event => Number(Events, value),
        ParameterKind.Events => Each(value, id => Number(Events, id)),
        ParameterKind.Alarm => value is NumberValue { Number: >= 0 and <= ulong.MaxValue } id && decimal.IsInteger(id.Number) ? new NumberValue(Of(Alarms, (ulong)id.Number)) : value,
        ParameterKind.Command => value is TextValue name ? new TextValue(Of(Commands, name.Text)) : value,
        ParameterKind.Variables => Each(value, id => Number(Variables, id)),
        ParameterKind.Constants => Each(value, id => Number(Constants, id)),
        ParameterKind.Reports => Each(value, group => Members(group, ("id", id => Number(Reports, id)), ("variables", ids => Each(ids, id => Number(Variables, id))))),
        ParameterKind.EventReports => Each(value, group => Members(group, ("event", id => Number(Events, id)), ("reports", ids => Each(ids, id => Number(Reports, id))))),
        _ => value,
    };

    private static ParameterValue Number(ValueList<Renamed<uint>> changes, ParameterValue value)
        => value is NumberValue { Number: >= 0 and <= uint.MaxValue } id && decimal.IsInteger(id.Number) ? new NumberValue(Of(changes, (uint)id.Number)) : value;

    private static ParameterValue Each(ParameterValue value, Func<ParameterValue, ParameterValue> change)
        => value is ListValue list ? new ListValue(list.Items.Map(change)) : value;

    private static ParameterValue Members(ParameterValue value, params (string Name, Func<ParameterValue, ParameterValue> Change)[] changes)
        => value is not GroupValue group ? value : new GroupValue(group.Fields.Map(field
            => Array.Find(changes, change => change.Name == field.Name).Change is { } change ? field with { Value = change(field.Value) } : field));

    private static T Of<T>(ValueList<Renamed<T>> changes, T id)
        where T : IComparable<T>, IEquatable<T>
        => changes.Find(change => change.From.Equals(id)) is { } change ? change.To : id;

    private static ValueList<Renamed<T>> Back<T>(ValueList<Renamed<T>> changes)
        where T : IComparable<T>, IEquatable<T>
        => changes.Map(change => new Renamed<T>(change.To, change.From));

    private static ValueList<Renamed<T>>? Learn<TItem, T>(ValueList<Renamed<T>> changes, ValueList<TItem> allHave, ValueList<TItem> theyHave, Func<TItem, T> id)
        where T : IComparable<T>, IEquatable<T>
    {
        var ours = allHave.Select(id).ToArray();
        var after = theyHave.Select(id).ToArray();
        var before = ours.Select(number => Of(changes, number)).ToArray();
        var isRenumbered = before.Length == after.Length && !before.Order().SequenceEqual(after.Order());

        if (ours.Distinct().Count() != (isRenumbered ? after : before).Distinct().Count())
        {
            return null;
        }

        if (isRenumbered)
        {
            return ours.Zip(after, (from, to) => new Renamed<T>(from, to)).Where(change => !change.From.Equals(change.To)).ToValueList();
        }

        foreach (var number in after.Except(before))
        {
            // A new one may have the number that something else has for all others. Then it gets one that is free for
            // them, so that nobody has one number twice: the first from there on that is not another again.
            if (changes.Find(change => change.From.Equals(number)) is { } taken)
            {
                // Not for ever: a file that somebody wrote may go in a circle.
                for (var step = 0; step < changes.Count && changes.Find(change => change.From.Equals(taken.To)) is { } next; step++)
                {
                    taken = next;
                }

                changes = changes.Add(new Renamed<T>(taken.To, number));
            }
        }

        return changes;
    }

    /// <summary>Has each once, by what the project has. Nothing has two numbers for one customer.</summary>
    private static ValueList<Renamed<T>> InOrder<T>(ValueList<Renamed<T>> changes)
        where T : IComparable<T>, IEquatable<T>
        => changes.OrderBy(change => change.From, Comparer<T>.Create((one, other) => one is string text ? string.CompareOrdinal(text, other as string) : one.CompareTo(other)))
            .DistinctBy(change => change.From)
            .ToValueList();
}
