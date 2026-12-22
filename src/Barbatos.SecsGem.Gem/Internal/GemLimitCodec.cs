// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;

namespace Barbatos.SecsGem.Gem;

/// <summary>The four bodies of limits monitoring, in one place, because both ends use each of them.</summary>
/// <remarks>
/// <code>
/// S2F45  L,2 { DATAID, L,m { L,2 { VID, L,n { L,2 { LIMITID, L,0|2 { UPPERDB, LOWERDB } } } } } }
/// S2F46  L,2 { VLAACK, L,m { L,3 { VID, LVACK, L,0|2 { LIMITID, LIMITACK } } } }
/// S2F47  L,m { VID }
/// S2F48  L,m { L,2 { VID, L,0|4 { UNITS, LIMITMIN, LIMITMAX, L,n { L,3 { LIMITID, UPPERDB, LOWERDB } } } } }
/// </code>
/// </remarks>
internal static class GemLimitCodec
{
    /// <summary>One variable of an S2F45, as it arrived.</summary>
    /// <param name="VariableId">VID, or <see langword="null"/> when it was not one.</param>
    /// <param name="Limits">The limits it names, or <see langword="null"/> when there was no list of them.</param>
    internal sealed record Request(ulong? VariableId, IReadOnlyList<Change>? Limits);

    /// <summary>One limit of an S2F45, as it arrived.</summary>
    /// <param name="LimitId">LIMITID, or <see langword="null"/> when it was not one.</param>
    /// <param name="Fault">What is wrong with it on its own, before anything is known of the variable.</param>
    /// <param name="Limit">The limit to define, or <see langword="null"/> to remove it.</param>
    internal readonly record struct Change(
        byte? LimitId,
        GemVariableLimitAcknowledgement Fault,
        GemVariableLimit? Limit);

    /// <summary>Reads S2F45's variable list, each fault kept in its place for S2F46 to name.</summary>
    /// <param name="body">The inbound body.</param>
    /// <param name="requests">What the host asked for.</param>
    /// <returns><see langword="false"/> when the body is not a DATAID and a list at all.</returns>
    internal static bool TryReadDefinitions(SecsItem? body, out List<Request> requests)
    {
        requests = [];

        if (body is not { IsList: true, Count: 2 } || !body[1].IsList)
        {
            return false;
        }

        foreach (var entry in body[1].Items)
        {
            var named = entry.IsList ? entry.Count > 0 ? entry[0] : null : entry;
            ulong? variableId = named is not null && GemItems.TryReadId(named, out var read) ? read : null;

            requests.Add(new Request(
                variableId,
                entry is { IsList: true, Count: 2 } && entry[1].IsList
                    ? [.. entry[1].Items.ToArray().Select(ReadChange)]
                    : null));
        }

        return true;
    }

    private static Change ReadChange(SecsItem entry)
    {
        if (entry is not { IsList: true, Count: 2 })
        {
            return new Change(null, GemVariableLimitAcknowledgement.IllegalFormat, null);
        }

        if (!GemItems.TryReadCode(entry[0], out var id))
        {
            return new Change(null, GemVariableLimitAcknowledgement.NoSuchLimit, null);
        }

        if (entry[1] is { IsList: true, Count: 0 })
        {
            return new Change(id, GemVariableLimitAcknowledgement.Accepted, null);
        }

        if (entry[1] is not { IsList: true, Count: 2 } bounds)
        {
            return new Change(id, GemVariableLimitAcknowledgement.IllegalFormat, null);
        }

        var upper = ReadNumber(bounds[0]);
        var lower = ReadNumber(bounds[1]);

        if (double.IsNaN(upper) || double.IsNaN(lower))
        {
            // Text that is no number has a code of its own, apart from a format that can never be one.
            var text = (double.IsNaN(upper) ? bounds[0] : bounds[1]).Format.IsText();

            return new Change(
                id,
                text ? GemVariableLimitAcknowledgement.UntranslatableText : GemVariableLimitAcknowledgement.IllegalFormat,
                null);
        }

        return upper < lower
            ? new Change(id, GemVariableLimitAcknowledgement.UpperBelowLower, null)
            : new Change(id, GemVariableLimitAcknowledgement.Accepted, new GemVariableLimit(id, lower, upper));
    }

    /// <summary>Writes S2F45's body.</summary>
    /// <param name="dataId">DATAID.</param>
    /// <param name="definitions">The limits to ask for.</param>
    /// <returns>The body item.</returns>
    internal static SecsItem WriteDefinitions(SecsItem dataId, IReadOnlyList<GemVariableLimitDefinition> definitions)
        => SecsItem.L(
            dataId,
            SecsItem.L([.. definitions.Select(static definition => SecsItem.L(
                GemItems.IdItem(definition.VariableId).Named("VID"),
                SecsItem.L(
                [
                    .. definition.Limits.Select(static limit => SecsItem.L(
                        SecsItem.B(limit.Id).Named("LIMITID"),
                        SecsItem.L(
                            SecsItem.F8(limit.Upper).Named("UPPERDB"),
                            SecsItem.F8(limit.Lower).Named("LOWERDB")))),
                    .. definition.Removed.Select(static id => SecsItem.L(
                        SecsItem.B(id).Named("LIMITID"),
                        SecsItem.L())),
                ])))]));

    /// <summary>Writes S2F46's body.</summary>
    /// <param name="reply">What to say.</param>
    /// <returns>The body item.</returns>
    internal static SecsItem WriteReply(GemVariableLimitReply reply) => SecsItem.L(
        SecsItem.B((byte)reply.Acknowledgement).Named("VLAACK"),
        SecsItem.L([.. reply.Errors.Select(static error => SecsItem.L(
            (error.VariableId is { } variable ? GemItems.IdItem(variable) : SecsItem.U4()).Named("VID"),
            SecsItem.B((byte)error.Acknowledgement).Named("LVACK"),
            error.LimitAcknowledgement is { } reason
                ? SecsItem.L(
                    (error.LimitId is { } limit ? SecsItem.B(limit) : SecsItem.B()).Named("LIMITID"),
                    SecsItem.B((byte)reason).Named("LIMITACK"))
                : SecsItem.L()))]));

    /// <summary>Reads S2F46's body.</summary>
    /// <param name="body">The reply body.</param>
    /// <returns>What it says, or <see langword="null"/> when it is not a code and a list.</returns>
    internal static GemVariableLimitReply? TryReadReply(SecsItem? body)
    {
        if (body is not { IsList: true, Count: 2 }
            || !GemItems.TryReadCode(body[0], out var vlaack)
            || !body[1].IsList)
        {
            return null;
        }

        List<GemVariableLimitError> errors = [];

        foreach (var entry in body[1].Items)
        {
            // Every entry keeps its place, whatever of it can be read.
            var fields = entry.IsList ? entry.Items : [entry];
            var limit = fields.Length > 2 ? fields[2] : null;
            var named = limit is { IsList: true, Count: 0 } ? null : limit;

            errors.Add(new GemVariableLimitError(
                fields.Length > 0 && GemItems.TryReadId(fields[0], out var variable) ? variable : null,
                (GemLimitVariableAcknowledgement)Fold(
                    fields.Length > 1 ? fields[1] : null,
                    (byte)GemLimitVariableAcknowledgement.Other),
                named is { IsList: true } && GemItems.TryReadCode(named[0], out var id) ? id : null,
                named is null
                    ? null
                    : (GemVariableLimitAcknowledgement)Fold(
                        named is { IsList: true, Count: > 1 } ? named[1] : null,
                        (byte)GemVariableLimitAcknowledgement.Other)));
        }

        return new GemVariableLimitReply(
            (GemLimitDefinitionAcknowledgement)Math.Min(vlaack, (byte)GemLimitDefinitionAcknowledgement.Other),
            errors);
    }

    private static byte Fold(SecsItem? item, byte other)
        => GemItems.TryReadCode(item, out var code) && code < other ? code : other;

    /// <summary>Writes one S2F48 entry.</summary>
    /// <param name="variableId">VID, or <see langword="null"/> when the host sent none that was one.</param>
    /// <param name="variable">The variable, or <see langword="null"/> when it cannot have limits.</param>
    /// <param name="limits">The limits in force.</param>
    /// <returns>The entry item.</returns>
    internal static SecsItem WriteAttributes(
        ulong? variableId,
        GemVariable? variable,
        IReadOnlyList<GemVariableLimit> limits)
        => SecsItem.L(
            (variableId is { } id ? GemItems.IdItem(id) : SecsItem.U4()).Named("VID"),
            variable is null
                ? SecsItem.L()
                : SecsItem.L(
                    SecsItem.A(variable.Units).Named("UNITS"),
                    Bound(variable.LimitMinimum).Named("LIMITMIN"),
                    Bound(variable.LimitMaximum).Named("LIMITMAX"),
                    SecsItem.L([.. limits.Select(static limit => SecsItem.L(
                        SecsItem.B(limit.Id).Named("LIMITID"),
                        SecsItem.F8(limit.Upper).Named("UPPERDB"),
                        SecsItem.F8(limit.Lower).Named("LOWERDB")))])));

    // A zero-length number where the machine documents no bound: the field is there and has nothing
    // in it, which is not the same as nought.
    private static SecsItem Bound(double? value) => value is { } bound ? SecsItem.F8(bound) : SecsItem.F8();

    /// <summary>Reads one S2F48 entry.</summary>
    /// <param name="entry">The entry.</param>
    /// <returns>What it says, or <see langword="null"/> when it cannot be read whole.</returns>
    /// <remarks>
    /// <strong>A limit left out is a limit the machine is not watching</strong>, so an entry with one
    /// this end cannot read is not an entry with one fewer.
    /// </remarks>
    internal static GemVariableLimitAttributes? TryReadAttributes(SecsItem entry)
    {
        if (entry is not { IsList: true, Count: 2 }
            || !GemItems.TryReadId(entry[0], out var variableId)
            || !entry[1].IsList)
        {
            return null;
        }

        if (entry[1].Count == 0)
        {
            return new GemVariableLimitAttributes(variableId);
        }

        if (entry[1] is not { Count: 4 } facts
            || !facts[3].IsList
            || !TryReadOptionalNumber(facts[1], out var minimum)
            || !TryReadOptionalNumber(facts[2], out var maximum))
        {
            return null;
        }

        List<GemVariableLimit> limits = [];

        foreach (var limit in facts[3].Items)
        {
            if (limit is not { IsList: true, Count: 3 } || !GemItems.TryReadCode(limit[0], out var limitId))
            {
                return null;
            }

            var upper = ReadNumber(limit[1]);
            var lower = ReadNumber(limit[2]);

            if (double.IsNaN(upper) || double.IsNaN(lower) || upper < lower)
            {
                return null;
            }

            limits.Add(new GemVariableLimit(limitId, lower, upper));
        }

        return new GemVariableLimitAttributes(variableId, GemItems.ReadText(facts[0]), minimum, maximum, limits);
    }

    /// <summary>Reads a value or a boundary in whichever of the formats E5 lists it came in.</summary>
    /// <param name="item">The item.</param>
    /// <returns>The number, or NaN when there is not exactly one of them.</returns>
    /// <remarks>
    /// A boolean is nought or one, so a limit between them is a limit on a switch. Text counts when
    /// it spells a number: <c>LIMITACK</c> has a code for text that does not, which would mean
    /// nothing if no text did. NaN is the one value that cannot be a boundary, so it can mean "there
    /// was not one".
    /// </remarks>
    internal static double ReadNumber(SecsItem item)
    {
        if (item.Format.IsText())
        {
            return double.TryParse(item.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : double.NaN;
        }

        if (item.Count != 1)
        {
            return double.NaN;
        }

        return item.Format switch
        {
            SecsFormat.F8 => item.FirstValueOrDefault<double>(),
            SecsFormat.F4 => item.FirstValueOrDefault<float>(),
            SecsFormat.U1 => item.FirstValueOrDefault<byte>(),
            SecsFormat.U2 => item.FirstValueOrDefault<ushort>(),
            SecsFormat.U4 => item.FirstValueOrDefault<uint>(),
            SecsFormat.U8 => item.FirstValueOrDefault<ulong>(),
            SecsFormat.I1 => item.FirstValueOrDefault<sbyte>(),
            SecsFormat.I2 => item.FirstValueOrDefault<short>(),
            SecsFormat.I4 => item.FirstValueOrDefault<int>(),
            SecsFormat.I8 => item.FirstValueOrDefault<long>(),
            SecsFormat.Boolean => item.FirstValueOrDefault<bool>() ? 1d : 0d,
            _ => double.NaN,
        };
    }

    // Absent and unreadable are different answers: a machine that documents no bound sends a field
    // with nothing in it, and one that sent something this end cannot read has said something else.
    private static bool TryReadOptionalNumber(SecsItem item, out double? value)
    {
        value = null;

        if (item.Count == 0)
        {
            return true;
        }

        var read = ReadNumber(item);

        if (double.IsNaN(read))
        {
            return false;
        }

        value = read;
        return true;
    }
}
