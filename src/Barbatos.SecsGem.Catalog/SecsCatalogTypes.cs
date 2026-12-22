// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Catalog;

/// <summary>Which way a message travels.</summary>
public enum SecsMessageDirection
{
    /// <summary>Host to equipment.</summary>
    HostToEquipment,

    /// <summary>Equipment to host.</summary>
    EquipmentToHost,

    /// <summary>Either end may send it.</summary>
    Either,
}

/// <summary>One stream: its number, its name and the messages in it.</summary>
public sealed class SecsStreamInfo
{
    internal SecsStreamInfo(byte number, string name, IReadOnlyList<SecsMessageInfo> messages)
    {
        Number = number;
        Name = name;
        Messages = messages;
    }

    /// <summary>Gets the stream number.</summary>
    public byte Number { get; }

    /// <summary>Gets the stream's name, for example <c>Data Collection</c>.</summary>
    public string Name { get; }

    /// <summary>Gets the stream's messages, ordered by function.</summary>
    public IReadOnlyList<SecsMessageInfo> Messages { get; }

    /// <summary>Gets how many of the stream's messages a second source prints the same way.</summary>
    /// <remarks>
    /// Ask this before implementing against a stream. Where it is short of the number of messages,
    /// <see cref="SecsMessageInfo.IsConfirmed"/> says which ones the sources do not agree on, and a
    /// person with the standard should look at those first.
    /// </remarks>
    public int ConfirmedCount => Messages.Count(message => message.IsConfirmed);

    /// <summary>Returns the stream number and name.</summary>
    /// <returns>For example <c>S6 Data Collection</c>.</returns>
    public override string ToString() => $"S{Number} {Name}";
}

/// <summary>One stream and function: what it is called, which way it goes, and how its body is built.</summary>
public sealed class SecsMessageInfo
{
    internal SecsMessageInfo(
        byte stream,
        byte function,
        string name,
        SecsMessageDirection direction,
        bool isPrimary,
        byte? replyFunction,
        bool isConfirmed,
        SecsBodyStructure body)
    {
        Stream = stream;
        Function = function;
        Name = name;
        Direction = direction;
        IsPrimary = isPrimary;
        ReplyFunction = replyFunction;
        IsConfirmed = isConfirmed;
        Body = body;

        List<string> names = [];
        body.CollectItems(names);
        DataItems = names;
    }

    /// <summary>Gets the stream.</summary>
    public byte Stream { get; }

    /// <summary>Gets the function.</summary>
    public byte Function { get; }

    /// <summary>Gets the message's name, for example <c>Event Report Send</c>.</summary>
    public string Name { get; }

    /// <summary>Gets which way the message travels.</summary>
    public SecsMessageDirection Direction { get; }

    /// <summary>Gets a value indicating whether this is a primary - an odd function.</summary>
    public bool IsPrimary { get; }

    /// <summary>Gets the function that answers this one, when there is one.</summary>
    /// <remarks>
    /// Present on a primary that has a defined reply and on a secondary pointing back at its
    /// primary. A Stream 9 report has none, which is why it is posted rather than sent.
    /// </remarks>
    public byte? ReplyFunction { get; }

    /// <summary>Gets how the body is nested.</summary>
    public SecsBodyStructure Body { get; }

    /// <summary>Gets the data item names the body uses, each once, in the order they first appear.</summary>
    /// <remarks>What appears in the body; <see cref="Body"/> says where.</remarks>
    public IReadOnlyList<string> DataItems { get; }

    /// <summary>Gets a value indicating whether a second, independent source prints this body the same way.</summary>
    /// <remarks>
    /// The catalogue is compiled from one public source and compared with three that were written
    /// separately: one has nearly every message, and two have the ones GEM needs.
    /// <see langword="true"/> means the same items in the same layers. The package README names the
    /// sources and gives the reason for every row that is not confirmed.
    /// </remarks>
    public bool IsConfirmed { get; }

    /// <summary>Holds a message's body against <see cref="Body"/>.</summary>
    /// <param name="message">A message of this stream and function.</param>
    /// <returns>What is wrong, or <see langword="null"/> when the body is built as the catalogue says.</returns>
    /// <exception cref="ArgumentException"><paramref name="message"/> is another stream or function.</exception>
    public string? FindMismatch(SecsMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        return message.S == Stream && message.F == Function
            ? Body.FindMismatch(message.Item)
            : throw new ArgumentException(
                $"S{message.S}F{message.F} cannot be held against S{Stream}F{Function}.",
                nameof(message));
    }

    /// <summary>Returns the designator and the name.</summary>
    /// <returns>For example <c>S6F11 Event Report Send</c>.</returns>
    public override string ToString() => $"S{Stream}F{Function} {Name}";
}

/// <summary>One standard value a coded data item may carry.</summary>
public sealed class SecsDataItemCode
{
    internal SecsDataItemCode(string value, string meaning)
    {
        Value = value;
        Meaning = meaning;
    }

    /// <summary>Gets the value, as text - sometimes a range such as <c>7-63</c>.</summary>
    public string Value { get; }

    /// <summary>Gets what the value means.</summary>
    public string Meaning { get; }

    /// <summary>Returns the value and its meaning.</summary>
    /// <returns>For example <c>0 = Accepted</c>.</returns>
    public override string ToString() => $"{Value} = {Meaning}";
}

/// <summary>One data item: its name, the formats it may be carried in, and any standard code values.</summary>
public sealed class SecsDataItemInfo
{
    internal SecsDataItemInfo(
        string name,
        IReadOnlyList<SecsFormat> formats,
        IReadOnlyList<SecsDataItemCode> codes,
        bool areCodesConfirmed,
        IReadOnlyList<byte> streams)
    {
        Name = name;
        Formats = formats;
        Codes = codes;
        AreCodesConfirmed = areCodesConfirmed;
        Streams = streams;
    }

    /// <summary>Gets the item's name, for example <c>COMMACK</c>.</summary>
    public string Name { get; }

    /// <summary>Gets the formats the item may be carried in.</summary>
    /// <remarks>
    /// Most identifiers may be text or any integer, which is why a reader that only takes a
    /// <c>U4</c> refuses equipment that is entirely within the standard.
    /// </remarks>
    public IReadOnlyList<SecsFormat> Formats { get; }

    /// <summary>Gets the streams whose messages carry this item, ordered.</summary>
    public IReadOnlyList<byte> Streams { get; }

    /// <summary>Gets the standard values this item may carry, or an empty list when none are recorded.</summary>
    public IReadOnlyList<SecsDataItemCode> Codes { get; }

    /// <summary>Gets a value indicating whether an independent source gives the same values.</summary>
    /// <remarks>
    /// <see langword="false"/> with values present means the table is this library's reading and
    /// nothing public was found to hold it against: check it with the standard before relying on it.
    /// </remarks>
    public bool AreCodesConfirmed { get; }

    /// <summary>Gets a value indicating whether this item has a table of standard values.</summary>
    public bool IsCoded => Codes.Count > 0;

    /// <summary>Finds the meaning of a value.</summary>
    /// <param name="value">The value, as text.</param>
    /// <returns>The meaning, or <see langword="null"/> when the item is not coded or the value is not listed.</returns>
    /// <remarks>Exact match only: a value inside a documented range such as <c>7-63</c> is not found.</remarks>
    public string? MeaningOf(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        foreach (var code in Codes)
        {
            if (string.Equals(code.Value, value, StringComparison.Ordinal))
            {
                return code.Meaning;
            }
        }

        return null;
    }

    /// <summary>Returns the name and formats.</summary>
    /// <returns>For example <c>MID B or A</c>.</returns>
    public override string ToString()
        => $"{Name} {string.Join(" or ", Formats.Select(format => format.ToSmlToken()))}";
}
