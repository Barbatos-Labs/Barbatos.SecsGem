// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text;

namespace Barbatos.SecsGem.Catalog;

/// <summary>What one node of a <see cref="SecsBodyStructure"/> stands for.</summary>
public enum SecsBodyNodeKind : byte
{
    /// <summary>The message has no body: a header-only message.</summary>
    HeaderOnly,

    /// <summary>One data item, named by <see cref="SecsBodyStructure.ItemName"/>.</summary>
    Item,

    /// <summary>A list of a fixed layout: one child per position.</summary>
    List,

    /// <summary>A list of any number of elements, all built like the single child.</summary>
    Repeat,

    /// <summary>One position with two permitted layouts; each child is one of them.</summary>
    Choice,

    /// <summary>The layout is agreed outside the standard, so nothing can be said about it.</summary>
    Open,
}

/// <summary>How a message's body is nested, and whether a real body is nested that way.</summary>
/// <remarks>
/// <para>
/// A SECS-II body is positional: item names never travel, so two ends that disagree about the
/// nesting read each other's fields into the wrong places and nothing on the wire says so. Two ends
/// of <em>one</em> library cannot find that out from each other, because they agree whatever they
/// write - which is why this exists as something a test can hold a message against.
/// </para>
/// <para>
/// <see cref="ToString"/> writes the notation the data file uses: <c>{A,B}</c> is a list of two,
/// <c>{*A}</c> a list of any number of A, <c>A/B</c> one or the other, <c>[A]</c> a trailing entry
/// that may be left out, and <c>?</c> a layout the standard leaves to the two ends.
/// </para>
/// </remarks>
public sealed class SecsBodyStructure
{
    private static readonly SecsBodyStructure None = new(SecsBodyNodeKind.HeaderOnly, null, [], 0);
    private static readonly SecsBodyStructure Unspecified = new(SecsBodyNodeKind.Open, null, [], 0);

    private SecsBodyStructure(
        SecsBodyNodeKind kind,
        string? itemName,
        IReadOnlyList<SecsBodyStructure> children,
        int requiredCount)
    {
        Kind = kind;
        ItemName = itemName;
        Children = children;
        RequiredCount = requiredCount;
    }

    /// <summary>Gets what this node stands for.</summary>
    public SecsBodyNodeKind Kind { get; }

    /// <summary>Gets the data item's name, when <see cref="Kind"/> is <see cref="SecsBodyNodeKind.Item"/>.</summary>
    public string? ItemName { get; }

    /// <summary>Gets the nodes below this one: positions, the repeated element, or the choices.</summary>
    public IReadOnlyList<SecsBodyStructure> Children { get; }

    /// <summary>Gets how many leading children a list has to carry; the rest may be left off the end.</summary>
    public int RequiredCount { get; }

    /// <summary>Holds a body against this structure.</summary>
    /// <param name="body">The body, or <see langword="null"/> for a header-only message.</param>
    /// <returns>
    /// What is wrong, naming the position, or <see langword="null"/> when the body is built this way.
    /// </returns>
    /// <remarks>
    /// <para>
    /// A zero-length item or list is accepted in any position. That is E5's own way of saying
    /// "nothing here", and it is used throughout: the identifier the machine does not have, the
    /// host's S1F13, the request that means every one of them. So a field that is empty in the message
    /// has not been checked, not even its format: fill every field of the message you hold against this.
    /// </para>
    /// <para>
    /// Formats are checked where the dictionary gives them, and JIS-8 is accepted wherever ASCII
    /// is. The older array form that E5 keeps for a few requests - one <c>U4</c> of four values
    /// where a list of four belongs - is reported as a mismatch: this describes what to write.
    /// </para>
    /// </remarks>
    public string? FindMismatch(SecsItem? body)
    {
        if (Kind is SecsBodyNodeKind.Open)
        {
            return null;
        }

        if (Kind is SecsBodyNodeKind.HeaderOnly)
        {
            return body is null ? null : "the message is header-only and carries a body";
        }

        return body is null ? $"the message has no body where {this} belongs" : Check(body, string.Empty);
    }

    /// <summary>Returns the structure in the notation the data file uses.</summary>
    /// <returns>For example <c>{RCMD,{*{CPNAME,CPVAL}}}</c>, or an empty string for a header-only message.</returns>
    public override string ToString()
    {
        var text = new StringBuilder();
        Write(text);
        return text.ToString();
    }

    internal static SecsBodyStructure Parse(string notation)
    {
        if (notation.Length == 0)
        {
            return None;
        }

        var position = 0;
        var structure = ParseNode(notation, ref position);

        return position == notation.Length
            ? structure
            : throw new InvalidOperationException($"'{notation}' does not end where its structure does.");
    }

    internal void CollectItems(List<string> names)
    {
        if (ItemName is not null && !names.Contains(ItemName))
        {
            names.Add(ItemName);
        }

        foreach (var child in Children)
        {
            child.CollectItems(names);
        }
    }

    private static SecsBodyStructure ParseNode(string text, ref int position)
    {
        var first = ParseSingle(text, ref position);

        if (position >= text.Length || text[position] != '/')
        {
            return first;
        }

        List<SecsBodyStructure> choices = [first];

        while (position < text.Length && text[position] == '/')
        {
            position++;
            choices.Add(ParseSingle(text, ref position));
        }

        return new SecsBodyStructure(SecsBodyNodeKind.Choice, null, choices, 0);
    }

    private static SecsBodyStructure ParseSingle(string text, ref int position)
    {
        if (text[position] == '?')
        {
            position++;
            return Unspecified;
        }

        if (text[position] != '{')
        {
            var start = position;

            while (position < text.Length && (char.IsAsciiLetterOrDigit(text[position]) || text[position] == '_'))
            {
                position++;
            }

            return new SecsBodyStructure(SecsBodyNodeKind.Item, text[start..position], [], 0);
        }

        position++;

        if (text[position] == '*')
        {
            position++;
            var element = ParseNode(text, ref position);
            position++;
            return new SecsBodyStructure(SecsBodyNodeKind.Repeat, null, [element], 0);
        }

        List<SecsBodyStructure> children = [];
        var required = 0;

        while (true)
        {
            var optional = text[position] == '[';

            if (optional)
            {
                position++;
            }

            children.Add(ParseNode(text, ref position));

            if (optional)
            {
                position++;
            }
            else
            {
                required = children.Count;
            }

            if (text[position++] == '}')
            {
                return new SecsBodyStructure(SecsBodyNodeKind.List, null, children, required);
            }
        }
    }

    private static string At(string path) => path.Length == 0 ? "the body" : $"item {path}";

    private static string Below(string path, int index)
        => path.Length == 0 ? $"{index + 1}" : $"{path}.{index + 1}";

    private static bool Permits(IReadOnlyList<SecsFormat> formats, SecsFormat format)
    {
        // JIS-8 is text on a wire that is not ASCII; E5 allows it wherever a name is written.
        var plain = format is SecsFormat.JIS8 ? SecsFormat.ASCII : format;

        foreach (var permitted in formats)
        {
            if (permitted == format || permitted == plain)
            {
                return true;
            }
        }

        return false;
    }

    private string? Check(SecsItem item, string path)
    {
        // Zero length is E5's "nothing here", whatever the position calls for.
        if (item.Count == 0 || Kind is SecsBodyNodeKind.Open)
        {
            return null;
        }

        switch (Kind)
        {
            case SecsBodyNodeKind.Item:
                return SecsCatalog.TryGetDataItem(ItemName!, out var defined)
                    && !Permits(defined!.Formats, item.Format)
                        ? $"{At(path)} is {ItemName}, which no {item.Format.ToSmlToken()} can carry"
                        : null;

            case SecsBodyNodeKind.Choice:
                string? reason = null;

                foreach (var choice in Children)
                {
                    var mismatch = choice.Check(item, path);

                    if (mismatch is null)
                    {
                        return null;
                    }

                    reason ??= mismatch;
                }

                return reason;

            case SecsBodyNodeKind.Repeat:
                if (!item.IsList)
                {
                    return $"{At(path)} is a {item.Format.ToSmlToken()} where the list {this} belongs";
                }

                for (var i = 0; i < item.Count; i++)
                {
                    if (Children[0].Check(item[i], Below(path, i)) is { } mismatch)
                    {
                        return mismatch;
                    }
                }

                return null;

            default:
                if (!item.IsList)
                {
                    return $"{At(path)} is a {item.Format.ToSmlToken()} where the list {this} belongs";
                }

                if (item.Count < RequiredCount || item.Count > Children.Count)
                {
                    return $"{At(path)} is a list of {item.Count} where {this} belongs";
                }

                for (var i = 0; i < item.Count; i++)
                {
                    if (Children[i].Check(item[i], Below(path, i)) is { } mismatch)
                    {
                        return mismatch;
                    }
                }

                return null;
        }
    }

    private void Write(StringBuilder text)
    {
        switch (Kind)
        {
            case SecsBodyNodeKind.HeaderOnly:
                return;

            case SecsBodyNodeKind.Open:
                text.Append('?');
                return;

            case SecsBodyNodeKind.Item:
                text.Append(ItemName);
                return;

            case SecsBodyNodeKind.Repeat:
                text.Append("{*");
                Children[0].Write(text);
                text.Append('}');
                return;

            case SecsBodyNodeKind.Choice:
                for (var i = 0; i < Children.Count; i++)
                {
                    if (i > 0)
                    {
                        text.Append('/');
                    }

                    Children[i].Write(text);
                }

                return;

            default:
                text.Append('{');

                for (var i = 0; i < Children.Count; i++)
                {
                    if (i > 0)
                    {
                        text.Append(',');
                    }

                    var optional = i >= RequiredCount;

                    if (optional)
                    {
                        text.Append('[');
                    }

                    Children[i].Write(text);

                    if (optional)
                    {
                        text.Append(']');
                    }
                }

                text.Append('}');
                return;
        }
    }
}
