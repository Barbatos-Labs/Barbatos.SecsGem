// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;

namespace Barbatos.SecsGem.Gem;

/// <summary>Which message an event is reported with - <see cref="GemOptions.EventReportForm"/>.</summary>
/// <remarks>
/// All three carry the reports a host linked with S2F35. They differ in what stands beside a value,
/// and each value here is the function that is sent.
/// </remarks>
public enum GemEventReportForm : byte
{
    /// <summary>S6F3: each value with the variable's name.</summary>
    DiscreteVariables = 3,

    /// <summary>S6F11: values alone, in the order the report was defined.</summary>
    EventReport = 11,

    /// <summary>S6F13: each value with its VID.</summary>
    AnnotatedEventReport = 13,
}

/// <summary>One value of a data set - <c>DVNAME</c> and <c>DVVAL</c>.</summary>
/// <remarks>
/// <strong>A machine's value is consumed</strong> with the message it is sent in, so build a fresh
/// item for each. A host's is a view into the message that arrived, and lives as long as it does.
/// </remarks>
public sealed class GemDiscreteValue
{
    /// <summary>Initialises a value.</summary>
    /// <param name="name">DVNAME.</param>
    /// <param name="value">DVVAL.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public GemDiscreteValue(string name, SecsItem value)
        : this(value)
    {
        ArgumentNullException.ThrowIfNull(name);
        Name = name;
    }

    internal GemDiscreteValue(SecsItem value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Value = value;
    }

    /// <summary>Gets DVNAME, or <see langword="null"/> in an S6F9, which leaves the names out.</summary>
    /// <remarks>A name that arrived as a number is its digits.</remarks>
    public string? Name { get; }

    /// <summary>Gets DVVAL.</summary>
    public SecsItem Value { get; }

    /// <summary>Returns the name and the value.</summary>
    /// <returns>For example <c>Pressure = 1013.25</c>.</returns>
    public override string ToString() => Name is null ? $"{Value}" : $"{Name} = {Value}";
}

/// <summary>One group of values - <c>DSID</c> and what is in it.</summary>
public sealed class GemDiscreteDataSet
{
    private readonly uint? _number;

    /// <summary>Initialises a data set that is named by text.</summary>
    /// <param name="id">DSID.</param>
    /// <param name="values">The values, in the order they are sent.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public GemDiscreteDataSet(string id, IReadOnlyList<GemDiscreteValue> values)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(values);

        Id = id;
        Values = values;
    }

    /// <summary>Initialises a data set that is named by a number.</summary>
    /// <param name="id">DSID.</param>
    /// <param name="values">The values, in the order they are sent.</param>
    /// <exception cref="ArgumentNullException"><paramref name="values"/> is <see langword="null"/>.</exception>
    public GemDiscreteDataSet(uint id, IReadOnlyList<GemDiscreteValue> values)
        : this(id.ToString(CultureInfo.InvariantCulture), values)
        => _number = id;

    /// <summary>Gets DSID. One that is a number is its digits.</summary>
    public string Id { get; }

    /// <summary>Gets the values, in the order they are sent.</summary>
    public IReadOnlyList<GemDiscreteValue> Values { get; }

    /// <summary>Returns the identifier and how many values it has.</summary>
    /// <returns>For example <c>5000 (2 values)</c>.</returns>
    public override string ToString() => $"{Id} ({Values.Count} values)";

    internal SecsItem ToItem(bool named) => SecsItem.L(
        (_number is { } number ? SecsItem.U4(number) : SecsItem.A(Id)).Named("DSID"),
        SecsItem.L([.. Values.Select(value => named
            ? SecsItem.L(SecsItem.A(value.Name ?? string.Empty).Named("DVNAME"), value.Value.Named("DVVAL"))
            : value.Value.Named("DVVAL"))]));
}

/// <summary>What S6F3, S6F8 and S6F9 carry: an event, and groups of named values.</summary>
/// <remarks>
/// An event report whose groups the machine makes up. S6F11 carries reports a host defined by number
/// and has to know the order of; these name themselves.
/// </remarks>
public sealed class GemDiscreteData
{
    /// <summary>Initialises the data for a machine to send.</summary>
    /// <param name="eventId">CEID: the event this is about.</param>
    /// <param name="dataSets">The groups. An empty list says the event has none.</param>
    /// <exception cref="ArgumentNullException"><paramref name="dataSets"/> is <see langword="null"/>.</exception>
    public GemDiscreteData(ulong eventId, IReadOnlyList<GemDiscreteDataSet> dataSets)
        : this(null, eventId, dataSets)
    {
    }

    internal GemDiscreteData(uint? dataId, ulong eventId, IReadOnlyList<GemDiscreteDataSet> dataSets)
    {
        ArgumentNullException.ThrowIfNull(dataSets);

        DataId = dataId;
        EventId = eventId;
        DataSets = dataSets;
    }

    /// <summary>
    /// Gets the DATAID it arrived under, or <see langword="null"/> for data that has not been sent:
    /// the equipment numbers what it sends.
    /// </summary>
    public uint? DataId { get; }

    /// <summary>Gets CEID.</summary>
    public ulong EventId { get; }

    /// <summary>Gets the groups, in the order they are sent.</summary>
    public IReadOnlyList<GemDiscreteDataSet> DataSets { get; }

    /// <summary>Returns the event and how many groups there are.</summary>
    /// <returns>For example <c>CEID 1000: 2 data set(s)</c>.</returns>
    public override string ToString() => $"CEID {EventId}: {DataSets.Count} data set(s)";

    /// <summary>The body: S6F3's and S6F8's without a form code, and S6F9's with one.</summary>
    internal SecsItem ToItem(uint dataId, byte? formCode)
    {
        var sets = SecsItem.L([.. DataSets.Select(set => set.ToItem(named: formCode is null))]);
        var number = SecsItem.U4(dataId).Named("DATAID");
        var about = GemItems.IdItem(EventId).Named("CEID");

        return formCode is { } code
            ? SecsItem.L(SecsItem.B(code).Named("PFCD"), number, about, sets)
            : SecsItem.L(number, about, sets);
    }

    /// <summary>
    /// Reads the three items that start at an index, or nothing when any part of them cannot be
    /// read: a group or a value left out would be a machine that has fewer.
    /// </summary>
    internal static GemDiscreteData? Read(SecsItem body, int at, bool named)
    {
        if (!GemItems.TryReadU4(body[at], out var dataId)
            || !GemItems.TryReadId(body[at + 1], out var eventId)
            || !body[at + 2].IsList)
        {
            return null;
        }

        List<GemDiscreteDataSet> sets = [];

        foreach (var entry in body[at + 2].Items)
        {
            if (entry is not { IsList: true, Count: 2 }
                || !entry[1].IsList
                || !GemItems.TryReadName(entry[0], out var id))
            {
                return null;
            }

            List<GemDiscreteValue> values = [];

            foreach (var value in entry[1].Items)
            {
                if (!named)
                {
                    values.Add(new GemDiscreteValue(value));
                }
                else if (value is { IsList: true, Count: 2 } && GemItems.TryReadName(value[0], out var name))
                {
                    values.Add(new GemDiscreteValue(name, value[1]));
                }
                else
                {
                    return null;
                }
            }

            sets.Add(new GemDiscreteDataSet(id, values));
        }

        return new GemDiscreteData(dataId, eventId, sets);
    }
}

/// <summary>Data the equipment sent in named groups - S6F3 or S6F9.</summary>
/// <remarks>
/// <strong>The values are alive only while the handler runs.</strong> They are views into the message
/// that arrived, which is disposed as soon as the event returns.
/// </remarks>
public sealed class GemDiscreteDataEventArgs : EventArgs
{
    internal GemDiscreteDataEventArgs(GemDiscreteData data, byte? formCode)
    {
        Data = data;
        FormCode = formCode;
    }

    /// <summary>Gets what arrived. Valid only inside the handler.</summary>
    public GemDiscreteData Data { get; }

    /// <summary>
    /// Gets PFCD for an S6F9, or <see langword="null"/> for an S6F3. The form is what says which
    /// value is which, because an S6F9 has no names.
    /// </summary>
    public byte? FormCode { get; }

    /// <summary>Gets which primary carried this - 3 or 9.</summary>
    public byte Function => FormCode is null ? (byte)3 : (byte)9;

    /// <summary>Gets or sets the ACKC6 to answer with.</summary>
    /// <remarks>Accepted unless a handler says otherwise, as for an event report.</remarks>
    public GemReportAcknowledgement Acknowledgement { get; set; } = GemReportAcknowledgement.Accepted;
}
