// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ProcessDefinitions;

/// <summary>Reads and writes the items of stream 19. What cannot be read is null, and never something else.</summary>
internal static class PdeCodec
{
    /// <summary>How long a <c>STATUSTXT</c> may be. Both sources say so.</summary>
    private const int LongestStatusText = 80;

    // ------------------------------------------------------------------ writing

    internal static SecsItem Text(string value, string name) => SecsItem.A(value).Named(name);

    internal static SecsItem Code<TStatus>(TStatus code, string name)
        where TStatus : struct, Enum
        => SecsItem.U1((byte)(object)code).Named(name);

    internal static SecsItem StatusText(string text)
        => Text(text.Length > LongestStatusText ? text[..LongestStatusText] : text, "STATUSTXT");

    internal static SecsItem Uids(IReadOnlyList<string> uids) => SecsItem.L([.. uids.Select(static uid => Text(uid, "UID"))]);

    internal static SecsItem Query(PdeQuery query)
        => SecsItem.L(
            SecsItem.L([.. query.Conditions.Select(static condition => SecsItem.L(
                Code(condition.Attribute, "PDEATTRIBUTENAME"),
                Code(condition.Comparison, "COMPARISONOPERATOR"),
                condition.Value.CreateItem().Named("PDEATTRIBUTEVALUE")))]),
            SecsItem.L([.. query.Attributes.Select(static attribute => Code(attribute, "PDEATTRIBUTE"))]));

    internal static SecsItem Listing(PdeListing listing)
        => SecsItem.L(
            Code(listing.Status, "DIRRSPSTAT"),
            StatusText(listing.Text),
            SecsItem.L([.. listing.Elements.Select(static element => SecsItem.L(
                Text(element.Uid, "UID"),
                SecsItem.L([.. element.Attributes.Select(static one => SecsItem.L(
                    Code(one.Attribute, "PDEATTRIBUTE"),
                    one.Value.CreateItem().Named("PDEATTRIBUTEVALUE")))])))]));

    internal static SecsItem Outcomes<TStatus>(IReadOnlyList<PdeOutcome<TStatus>> outcomes, string name)
        where TStatus : struct, Enum
        => SecsItem.L([.. outcomes.Select(one => SecsItem.L(Text(one.Uid, "UID"), Code(one.Status, name), StatusText(one.Text)))]);

    internal static SecsItem Container(PdeContainer container)
        => SecsItem.L(Text(container.ContainerId ?? string.Empty, "TCID"), Outcomes(container.Outcomes, "GETRSPSTAT"));

    internal static SecsItem Report(PdeContainerReport report)
        => SecsItem.L(
            Text(report.ContainerId ?? string.Empty, "TCID"),
            (report.Result is { } result ? SecsItem.U1(result) : SecsItem.U1()).Named("SENDRESULT"),
            SecsItem.L([.. report.Elements.Select(static one => SecsItem.L(
                Text(one.Uid, "UID"),
                Code(one.Status, "SENDRSPSTAT"),
                Code(one.Verification, "VERIFYRSPSTAT"),
                StatusText(one.Text)))]));

    internal static SecsItem Map(IReadOnlyList<PdeReference> map)
        => SecsItem.L([.. map.Select(static one => SecsItem.L(Text(one.Reference, "PDEREF"), Text(one.Resolution, "RESOLUTION")))]);

    // ------------------------------------------------------------------ reading

    internal static string? ReadText(SecsItem? item) => item is not null && item.Format.IsText() ? item.GetString() : null;

    /// <summary>Reads a name that has to be one. Every name here is a GUID, and an empty text is no GUID.</summary>
    internal static string? ReadName(SecsItem? item) => ReadText(item) is { Length: > 0 } name ? name : null;

    internal static byte? ReadByte(SecsItem? item)
        => item is { Format: SecsFormat.U1 or SecsFormat.Binary, Count: 1 } ? item.FirstValueOrDefault<byte>() : null;

    /// <summary>Reads a code, whether or not there is a name for it.</summary>
    internal static TStatus? ReadCode<TStatus>(SecsItem item)
        where TStatus : struct, Enum
        => ReadByte(item) is { } code ? (TStatus)(object)code : null;

    /// <summary>Reads a code that has to have a name, because it says what to do.</summary>
    internal static TStatus? ReadCommand<TStatus>(SecsItem item)
        where TStatus : struct, Enum
        => ReadCode<TStatus>(item) is { } code && Enum.IsDefined(code) ? code : null;

    /// <summary>Reads a list, or gives null when an entry of it cannot be read. A shorter list says something else.</summary>
    internal static List<T>? ReadList<T>(SecsItem? item, Func<SecsItem, T?> read)
        where T : class
    {
        if (item is not { IsList: true })
        {
            return null;
        }

        List<T> values = new(item.Count);

        foreach (var entry in item.Items)
        {
            if (read(entry) is not { } value)
            {
                return null;
            }

            values.Add(value);
        }

        return values;
    }

    /// <summary>Reads the question of S19F1, or says which half of it cannot be read.</summary>
    internal static (PdeQuery? Query, PdeListStatus Wrong) ReadQuery(SecsItem? body)
    {
        if (body is not { IsList: true, Count: 2 })
        {
            return (null, PdeListStatus.OtherError);
        }

        if (ReadList(body[0], ReadCondition) is not { } conditions)
        {
            return (null, PdeListStatus.BadFilter);
        }

        if (!body[1].IsList)
        {
            return (null, PdeListStatus.BadAttribute);
        }

        List<PdeAttribute> attributes = new(body[1].Count);

        foreach (var entry in body[1].Items)
        {
            if (ReadCommand<PdeAttribute>(entry) is not { } attribute)
            {
                return (null, PdeListStatus.BadAttribute);
            }

            attributes.Add(attribute);
        }

        return (new PdeQuery { Conditions = conditions, Attributes = attributes }, PdeListStatus.Listed);

        static PdeCondition? ReadCondition(SecsItem entry)
            => entry is { IsList: true, Count: 3 }
                && ReadCommand<PdeAttribute>(entry[0]) is { } attribute
                && PdeCondition.CanBeCompared(attribute)
                && ReadCommand<PdeComparison>(entry[1]) is { } comparison
                    ? new PdeCondition(attribute, comparison, new PdeValue(entry[2]))
                    : null;
    }

    internal static PdeListing? ReadListing(SecsItem? body)
        => body is { IsList: true, Count: 3 }
            && ReadCode<PdeListStatus>(body[0]) is { } status
            && ReadText(body[1]) is { } text
            && ReadList(body[2], ReadDescription) is { } elements
                ? new PdeListing { Status = status, Text = text, Elements = elements }
                : null;

    internal static List<PdeOutcome<TStatus>>? ReadOutcomes<TStatus>(SecsItem? item)
        where TStatus : struct, Enum
        => ReadList(item, static entry => entry is { IsList: true, Count: 3 }
            && ReadText(entry[0]) is { } uid
            && ReadCode<TStatus>(entry[1]) is { } status
            && ReadText(entry[2]) is { } text
                ? new PdeOutcome<TStatus>(uid, status, text)
                : null);

    internal static PdeContainer? ReadContainer(SecsItem? body)
        => body is { IsList: true, Count: 2 }
            && ReadText(body[0]) is { } containerId
            && ReadOutcomes<PdeGetStatus>(body[1]) is { } outcomes
                ? new PdeContainer { ContainerId = containerId.Length == 0 ? null : containerId, Outcomes = outcomes }
                : null;

    /// <summary>Reads the report of S19F13 in either of the two forms it is printed in.</summary>
    /// <remarks>
    /// One has the container and the result in front of the list, and one is the list alone. They cannot be
    /// taken for each other: an entry of the list is a list itself, and a name is not.
    /// </remarks>
    internal static PdeContainerReport? ReadReport(SecsItem? body)
    {
        if (body is { IsList: true, Count: 3 } && !body[0].IsList)
        {
            // An empty number is one that nobody gave.
            var isGiven = body[1] is not { IsList: false, Count: 0 };

            return ReadText(body[0]) is { } containerId
                && (!isGiven || ReadByte(body[1]) is not null)
                && ReadList(body[2], ReadReceived) is { } elements
                    ? new PdeContainerReport { ContainerId = containerId.Length == 0 ? null : containerId, Result = ReadByte(body[1]), Elements = elements }
                    : null;
        }

        return ReadList(body, ReadReceived) is { } alone ? new PdeContainerReport { Elements = alone } : null;

        static PdeReceived? ReadReceived(SecsItem entry)
            => entry is { IsList: true, Count: 4 }
                && ReadText(entry[0]) is { } uid
                && ReadCode<PdeSendStatus>(entry[1]) is { } status
                && ReadCode<PdeVerifyStatus>(entry[2]) is { } verification
                && ReadText(entry[3]) is { } text
                    ? new PdeReceived(uid, status, verification, text)
                    : null;
    }

    internal static List<PdeReference>? ReadMap(SecsItem? item)
        => ReadList(item, static entry => entry is { IsList: true, Count: 2 }
            && ReadName(entry[0]) is { } reference
            && ReadName(entry[1]) is { } resolution
                ? new PdeReference(reference, resolution)
                : null);

    private static PdeDescription? ReadDescription(SecsItem entry)
        => entry is { IsList: true, Count: 2 }
            && ReadName(entry[0]) is { } uid
            && ReadList(entry[1], static one => one is { IsList: true, Count: 2 } && ReadCode<PdeAttribute>(one[0]) is { } attribute
                ? new PdeAttributeValue(attribute, new PdeValue(one[1]))
                : null) is { } attributes
                    ? new PdeDescription(uid, attributes)
                    : null;
}
