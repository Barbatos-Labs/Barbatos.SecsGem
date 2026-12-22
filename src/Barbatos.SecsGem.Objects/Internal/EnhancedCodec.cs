// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Objects;

/// <summary>
/// Every enhanced stream 2 body this package sends or reads, in one place.
/// </summary>
/// <remarks>
/// <para>
/// <strong>Provenance, and it is better here than in most of this repository.</strong> Of the
/// sixteen catalogue rows S2F49 to S2F64, two - S2F49 and S2F50 - are marked as definitions rather
/// than as part of a representative subset. The other fourteen are representative, so the bodies
/// below are read off the item lists and the formats of the items.
/// </para>
/// <para>
/// What makes that reading a check rather than a guess is the pattern it has to fit: <strong>every
/// one of these is the GEM message it scopes, with <c>OBJSPEC</c> in front.</strong> That can be
/// verified against this repository's own GEM package rather than against prose, and it was -
/// S2F14 answers <c>L,n { ECV }</c> positionally with a zero-length item for an unknown
/// identifier, S2F42 answers <c>L,2 { HCACK, L,n { ... } }</c>, S5F1 reports an alarm as
/// <c>L,3 { ALCD, ALID, ALTX }</c>. Where a reading here disagreed with GEM's, GEM's won.
/// </para>
/// <para>
/// Three item names in this range are missing from the dictionary altogether - <c>RPACK</c>,
/// <c>URACK</c> and <c>DGDATA</c> - and each is inferred from a defined item doing the same job:
/// the two acknowledgements from <c>DRACK</c>, <c>LRACK</c> and <c>ERACK</c>, which are
/// <c>B[1]</c> with nought meaning accepted, and the diagnostic payload from <c>ATTRDATA</c>,
/// which is the other item in this package with no format of its own.
/// </para>
/// <para>
/// This is what the item lists say, and what that reads as:
/// </para>
/// <code>
/// S2F49  DATAID OBJSPEC RCMD CPNAME CPVAL   L,4 { DATAID, OBJSPEC, RCMD, L,n { L,2 { CPNAME, CPVAL } } }
/// S2F50  HCACK CPNAME CPACK                 L,2 { HCACK, L,n { L,2 { CPNAME, CPACK } } }
/// S2F51  RPTID OBJSPEC                      L,2 { RPTID, OBJSPEC }
/// S2F52  RPACK                              RPACK
/// S2F53  RPTID OBJSPEC                      L,2 { RPTID, OBJSPEC }
/// S2F54  URACK                              URACK
/// S2F55  OBJSPEC ECID                       L,2 { OBJSPEC, L,n { ECID } }
/// S2F56  ECV                                L,n { ECV }
/// S2F57  OBJSPEC SVID                       L,2 { OBJSPEC, L,n { SVID } }
/// S2F58  SV                                 L,n { SV }
/// S2F59  OBJSPEC VID                        L,2 { OBJSPEC, L,n { VID } }
/// S2F60  SV                                 L,n { SV }
/// S2F61  OBJSPEC ALID                       L,2 { OBJSPEC, L,n { ALID } }
/// S2F62  ALCD ALID ALTX                     L,n { L,3 { ALCD, ALID, ALTX } }
/// S2F63  OBJSPEC DATAID                     L,2 { OBJSPEC, DATAID }
/// S2F64  DATAID DGDATA                      L,2 { DATAID, DGDATA }
/// </code>
/// <para>
/// Tolerant read, exact write, as everywhere else: a request is written with the formats the
/// catalogue gives and read in the shapes a machine might actually send - a bare item where a list
/// of one was expected, an identifier of any unsigned width, a flat pair list as well as a nested
/// one.
/// </para>
/// </remarks>
internal static class EnhancedCodec
{
    /// <summary>S2F49 - a command addressed to an object.</summary>
    internal static SecsItem CommandBody(EnhancedCommandRequest request)
        => SecsItem.L(
            SecsItem.U4(request.DataId).Named("DATAID"),
            SecsItem.A(request.ObjectSpecification).Named("OBJSPEC"),
            SecsItem.A(request.Command).Named("RCMD"),
            ObjectCodec.ParameterListBody(request.Parameters));

    /// <summary>Reads S2F49.</summary>
    /// <param name="body">The request.</param>
    /// <param name="request">The command, when every part of it was read.</param>
    /// <param name="faults">The parameters that could not be read and can be named, for S2F50's list.</param>
    /// <remarks>
    /// <c>DATAID</c> is a <c>U4</c>, and one this end cannot read refuses the command as surely as a
    /// parameter does: it used to arrive at the handler as nought, and a number wider than a
    /// <c>U4</c> as 4294967295 - two correlation numbers the host never chose, handed to the only
    /// code that reads one. GEM's S6F7 refused its own unreadable <c>DATAID</c> in chapter 98.
    /// </remarks>
    internal static bool TryReadCommand(
        SecsItem? body,
        out EnhancedCommandRequest? request,
        out List<EnhancedParameterResult> faults)
    {
        request = null;
        faults = [];

        if (body is not { IsList: true } list || list.Count < 3)
        {
            return false;
        }

        if (!list.Items[1].Format.IsText() || !list.Items[2].Format.IsText())
        {
            return false;
        }

        if (!ObjectCodec.TryReadParameterList(list.Count > 3 ? list.Items[3] : null, out var parameters, out faults))
        {
            return false;
        }

        if (Identifier(list.Items[0]) is not { } id || id > uint.MaxValue)
        {
            return false;
        }

        request = new EnhancedCommandRequest
        {
            DataId = (uint)id,
            ObjectSpecification = ObjectCodec.Text(list.Items[1]),
            Command = ObjectCodec.Text(list.Items[2]),
            Parameters = parameters,
        };

        return true;
    }

    /// <summary>S2F50 - the answer, and anything wrong with a parameter.</summary>
    internal static SecsItem CommandResultBody(EnhancedCommandResult result)
    {
        var entries = new SecsItem[result.Parameters.Count];

        for (var i = 0; i < result.Parameters.Count; i++)
        {
            entries[i] = SecsItem.L(
                SecsItem.A(result.Parameters[i].Name).Named("CPNAME"),
                SecsItem.B((byte)result.Parameters[i].Acknowledgement).Named("CPACK"));
        }

        return SecsItem.L(
            SecsItem.B((byte)result.Acknowledgement).Named("HCACK"),
            SecsItem.L(entries));
    }

    /// <summary>Reads S2F50.</summary>
    /// <param name="body">The reply.</param>
    /// <param name="logger">Where a code E5 reserves is reported.</param>
    /// <returns>The result, or <see langword="null"/> for a reply with no <c>HCACK</c> this end can read.</returns>
    /// <remarks>
    /// <para>
    /// The code is inside the list, which is the trap GEM's own host side documents for S2F42: a
    /// reader that takes the body as a bare <c>HCACK</c> reads the length of a list as an
    /// acknowledgement. A bare code is accepted too, because a machine that sends one has still
    /// said what it meant.
    /// </para>
    /// <para>
    /// <strong>A reply's list of n is n at the end that reads it.</strong> This kept only the
    /// entries with a text name and two items, so a machine that refused a parameter without a code
    /// beside it, or echoed a numeric name, was reported as having refused the others alone - and
    /// it read a zero-length <c>HCACK</c> or <c>CPACK</c> as nought, which is success. Every entry
    /// is kept now, in order: a name that is a number reads as its digits, one that is neither as
    /// the empty string, and a code it cannot read, or one E5 reserves, as
    /// <see cref="EnhancedParameterAcknowledgement.Error"/>. An <c>HCACK</c> it cannot read is no
    /// answer at all, and a reserved one is <see cref="EnhancedCommandAcknowledgement.Other"/>.
    /// </para>
    /// </remarks>
    internal static EnhancedCommandResult? TryReadCommandResult(SecsItem? body, ILogger logger)
    {
        if (body is null)
        {
            return null;
        }

        if (!body.IsList)
        {
            return ReadCode(body) is { } bare ? EnhancedCommandResult.From(CommandAcknowledgement(bare, logger)) : null;
        }

        if (body.Count == 0 || ReadCode(body.Items[0]) is not { } code)
        {
            return null;
        }

        List<EnhancedParameterResult> parameters = [];

        if (body.Count > 1 && body.Items[1] is { IsList: true } list)
        {
            foreach (var entry in list.Items)
            {
                // An entry that is not a list is a name with no code beside it.
                var pair = entry.IsList ? entry : null;
                var nameItem = pair is null ? entry : pair.Count > 0 ? pair.Items[0] : null;
                var name = nameItem is null ? string.Empty : FaultName(nameItem);

                parameters.Add(new EnhancedParameterResult
                {
                    Name = name,
                    Acknowledgement = ParameterAcknowledgement(
                        pair is { Count: > 1 } ? ReadCode(pair.Items[1]) : null,
                        name,
                        logger),
                });
            }
        }

        return new EnhancedCommandResult { Acknowledgement = CommandAcknowledgement(code, logger), Parameters = parameters };
    }

    /// <summary>Names an <c>HCACK</c>, folding the codes E5 reserves onto the member it gave them.</summary>
    private static EnhancedCommandAcknowledgement CommandAcknowledgement(byte code, ILogger logger)
    {
        if (code < (byte)EnhancedCommandAcknowledgement.Other)
        {
            return (EnhancedCommandAcknowledgement)code;
        }

        logger.LogWarning("S2F50 carried HCACK {Code}, which E5 reserves for the equipment and does not name.", code);

        return EnhancedCommandAcknowledgement.Other;
    }

    /// <summary>Names a <c>CPACK</c>, folding a reserved or unreadable one onto the first reserved code.</summary>
    private static EnhancedParameterAcknowledgement ParameterAcknowledgement(byte? code, string name, ILogger logger)
    {
        switch (code)
        {
            case null:
                return EnhancedParameterAcknowledgement.Error;

            case <= (byte)EnhancedParameterAcknowledgement.Error:
                return (EnhancedParameterAcknowledgement)code.Value;

            default:
                logger.LogWarning(
                    "S2F50 carried CPACK {Code} for '{Name}', which E5 reserves for the equipment and does not name.",
                    code,
                    name);

                return EnhancedParameterAcknowledgement.Error;
        }
    }

    /// <summary>Reads a parameter's name as the machine echoed it: text, or a number's digits.</summary>
    private static string FaultName(SecsItem item)
    {
        if (item.Format.IsText())
        {
            return ObjectCodec.Text(item);
        }

        return item.IsList || item.Count != 1 ? string.Empty : ObjectCodec.Value(item);
    }

    /// <summary>Reads an acknowledgement byte, or <see langword="null"/> for an item that carries none.</summary>
    /// <remarks>
    /// Stream 14's reader for the number itself, because a code is a code in either half of this
    /// standard, and not for the shape: a list or a word is no code here. This one had its own,
    /// which took the first byte of whatever arrived - so a <c>U2</c> of 256 was nought, and nought
    /// is a command that was performed.
    /// </remarks>
    private static byte? ReadCode(SecsItem item)
        => item.IsList || item.Format.IsText() ? null : ObjectCodec.ReadCode(item);

    /// <summary>S2F51 and S2F53 - a report and the object it is about.</summary>
    internal static SecsItem BindingBody(EnhancedReportBinding binding)
        => SecsItem.L(
            SecsItem.U4(binding.ReportId).Named("RPTID"),
            SecsItem.A(binding.ObjectSpecification).Named("OBJSPEC"));

    /// <summary>Reads S2F51 and S2F53.</summary>
    internal static bool TryReadBinding(SecsItem? body, out EnhancedReportBinding? binding)
    {
        binding = null;

        if (body is not { IsList: true } list || list.Count < 2 || !list.Items[1].Format.IsText())
        {
            return false;
        }

        // A number no U4 holds is not a report this end could bind: it used to be clamped onto
        // 4294967295, which is a report the host never named.
        if (Identifier(list.Items[0]) is not { } id || id > uint.MaxValue)
        {
            return false;
        }

        binding = new EnhancedReportBinding
        {
            ReportId = (uint)id,
            ObjectSpecification = ObjectCodec.Text(list.Items[1]),
        };

        return true;
    }

    /// <summary>S2F52 and S2F54 - a bare acknowledgement.</summary>
    internal static SecsItem BindResultBody(EnhancedReportAcknowledgement acknowledgement, string item)
        => SecsItem.B((byte)acknowledgement).Named(item);

    /// <summary>Reads S2F52 and S2F54, descending into a list of one if that is what arrived.</summary>
    internal static EnhancedReportBindResult? TryReadBindResult(SecsItem? body)
    {
        if (body is null)
        {
            return null;
        }

        if (body.IsList)
        {
            return body.Count == 1 ? TryReadBindResult(body.Items[0]) : null;
        }

        // Nought is the one code of these two that is an acceptance, and it is what a wide number,
        // a boolean or a word used to be read as. What is not a code is no answer.
        return ReadCode(body) is { } code ? new EnhancedReportBindResult { Code = code } : null;
    }

    /// <summary>S2F55, S2F57, S2F59 and S2F61 - an object and a list of identifiers.</summary>
    internal static SecsItem ValueRequestBody(string objectSpecification, IReadOnlyList<uint> ids, string item)
    {
        var entries = new SecsItem[ids.Count];

        for (var i = 0; i < ids.Count; i++)
        {
            entries[i] = SecsItem.U4(ids[i]).Named(item);
        }

        return SecsItem.L(
            SecsItem.A(objectSpecification).Named("OBJSPEC"),
            SecsItem.L(entries));
    }

    /// <summary>Reads S2F55, S2F57, S2F59 and S2F61.</summary>
    /// <param name="body">The request.</param>
    /// <param name="objectSpecification">The object - <c>OBJSPEC</c>.</param>
    /// <param name="ids">
    /// One entry per element the host sent, in its order: the identifier, or <see langword="null"/>
    /// for an element that is not one - including a number no <c>U4</c> holds.
    /// </param>
    /// <remarks>
    /// <strong>A list of n is n.</strong> An element this end could not read keeps its position
    /// rather than being dropped, because dropping it made a list of one unreadable identifier the
    /// list of none, and that is "everything" here as it is at GEM's S1F3 - a host asking about one
    /// variable got all of them, with nothing to say which was which. A number wider than a U4 was
    /// clamped onto 4294967295, an identifier the host never named; it is unreadable now too.
    /// </remarks>
    internal static bool TryReadValueRequest(SecsItem? body, out string objectSpecification, out List<uint?> ids)
    {
        objectSpecification = string.Empty;
        ids = [];

        if (body is not { IsList: true } list || list.Count < 1 || !list.Items[0].Format.IsText())
        {
            return false;
        }

        objectSpecification = ObjectCodec.Text(list.Items[0]);

        if (list.Count < 2)
        {
            // No identifier list at all reads the same as an empty one, which is a request for
            // everything - the rule GEM's S1F3 and S2F13 follow.
            return true;
        }

        var requested = list.Items[1];

        if (!requested.IsList)
        {
            // A bare identifier where a list of one was expected - one position, read or not.
            ids.Add(Narrow(Identifier(requested)));

            return true;
        }

        foreach (var entry in requested.Items)
        {
            ids.Add(Narrow(Identifier(entry)));
        }

        return true;

        static uint? Narrow(ulong? id) => id is { } value && value <= uint.MaxValue ? (uint)value : null;
    }

    /// <summary>The identifiers a provider can be asked about, in the order the host sent them.</summary>
    internal static List<uint> Readable(List<uint?> ids)
    {
        List<uint> readable = new(ids.Count);

        foreach (var id in ids)
        {
            if (id is { } value)
            {
                readable.Add(value);
            }
        }

        return readable;
    }

    /// <summary>S2F56, S2F58 and S2F60 - the values, positionally.</summary>
    /// <remarks>
    /// The values go into the tree as they are rather than being copied, which is what makes a
    /// provider returning a fresh item the right contract - the same arrangement stream 14 has for
    /// <c>ATTRDATA</c>.
    /// </remarks>
    internal static SecsItem ValueDataBody(IReadOnlyList<SecsItem> values) => SecsItem.L([.. values]);

    /// <summary>Reads S2F56, S2F58 and S2F60 as views into the reply.</summary>
    /// <remarks>
    /// The array is new and the items in it are not: <c>SecsItem.Items</c> is a span, which cannot
    /// leave the method, so the references are copied into a list the caller can hold. Each one
    /// still points into the reply and dies with it, which is why these come back through a
    /// callback rather than as a return value.
    /// </remarks>
    internal static bool TryReadValueData(SecsItem? body, out IReadOnlyList<SecsItem> values)
    {
        values = [];

        if (body is null || !body.IsList)
        {
            return false;
        }

        values = [.. body.Items];
        return true;
    }

    /// <summary>S2F62 - one entry per alarm.</summary>
    internal static SecsItem AlarmDataBody(IReadOnlyList<EnhancedAlarm> alarms)
    {
        var entries = new SecsItem[alarms.Count];

        for (var i = 0; i < alarms.Count; i++)
        {
            entries[i] = SecsItem.L(
                SecsItem.B(alarms[i].Code).Named("ALCD"),
                // ALID is a U4, and an application's alarm wider than one is written as the U8
                // it is rather than clamped onto 4294967295 - an alarm it does not have.
                (alarms[i].Id <= uint.MaxValue ? SecsItem.U4((uint)alarms[i].Id) : SecsItem.U8(alarms[i].Id)).Named("ALID"),
                SecsItem.A(alarms[i].Text).Named("ALTX"));
        }

        return SecsItem.L(entries);
    }

    /// <summary>Reads S2F62.</summary>
    internal static bool TryReadAlarmData(SecsItem? body, out List<EnhancedAlarm> alarms)
    {
        alarms = [];

        if (body is null || !body.IsList)
        {
            return false;
        }

        foreach (var entry in body.Items)
        {
            // An entry this end cannot read fails the reply, as one that is not a list already
            // did: an unreadable ALID used to be alarm nought and an unreadable ALCD a cleared
            // alarm, both of them things the machine never said.
            if (entry is not { IsList: true } triple
                || triple.Count < 2
                || ReadCode(triple.Items[0]) is not { } alarmCode
                || Identifier(triple.Items[1]) is not { } alarmId)
            {
                return false;
            }

            alarms.Add(new EnhancedAlarm
            {
                Code = alarmCode,
                Id = alarmId,
                Text = triple.Count > 2 && triple.Items[2].Format.IsText()
                    ? ObjectCodec.Text(triple.Items[2])
                    : string.Empty,
            });
        }

        return true;
    }

    /// <summary>S2F63 - an object and a diagnostic.</summary>
    internal static SecsItem DiagnosticRequestBody(EnhancedDiagnosticRequest request)
        => SecsItem.L(
            SecsItem.A(request.ObjectSpecification).Named("OBJSPEC"),
            SecsItem.U4(request.DataId).Named("DATAID"));

    /// <summary>Reads S2F63.</summary>
    internal static bool TryReadDiagnosticRequest(SecsItem? body, out EnhancedDiagnosticRequest? request)
    {
        request = null;

        if (body is not { IsList: true } list || list.Count < 2 || !list.Items[0].Format.IsText())
        {
            return false;
        }

        if (Identifier(list.Items[1]) is not { } id || id > uint.MaxValue)
        {
            return false;
        }

        request = new EnhancedDiagnosticRequest
        {
            ObjectSpecification = ObjectCodec.Text(list.Items[0]),
            DataId = (uint)id,
        };

        return true;
    }

    /// <summary>S2F64 - the diagnostic echoed back with its data.</summary>
    /// <param name="dataId">
    /// The request's <c>DATAID</c>, or <see langword="null"/> for one this end could not read -
    /// written as a zero-length item, E5's answer for an identifier a machine does not have, where it
    /// used to be nought, a number the host may well have used.
    /// </param>
    /// <param name="data">The diagnostic, or <see langword="null"/> for none.</param>
    internal static SecsItem DiagnosticDataBody(uint? dataId, SecsItem? data)
        => SecsItem.L(
            (dataId is { } id ? SecsItem.U4(id) : SecsItem.U4(Array.Empty<uint>())).Named("DATAID"),
            data ?? SecsItem.L());

    /// <summary>Reads S2F64 as a view into the reply.</summary>
    /// <param name="body">The reply.</param>
    /// <param name="dataId">
    /// The <c>DATAID</c> echoed, or <see langword="null"/> for one this end could not read - a
    /// zero-length item, or a number no <c>U4</c> holds. It used to read as nought, or clamped,
    /// either of which can match the request and hide a reply to a question nobody asked.
    /// </param>
    /// <param name="data">The diagnostic, or <see langword="null"/> for none.</param>
    internal static bool TryReadDiagnosticData(SecsItem? body, out uint? dataId, out SecsItem? data)
    {
        dataId = null;
        data = null;

        if (body is not { IsList: true } list || list.Count < 2)
        {
            return false;
        }

        dataId = Identifier(list.Items[0]) is { } id && id <= uint.MaxValue ? (uint)id : null;

        // A zero-length item is how this library says absent, here as everywhere: a diagnostic
        // the machine does not have comes back as an empty list rather than as a missing item.
        data = list.Items[1].IsList && list.Items[1].Count == 0 ? null : list.Items[1];

        return true;
    }

    /// <summary>Reads the <c>ERRCODE</c> and <c>ERRTEXT</c> pair S1F20 and S14F26 both carry.</summary>
    /// <param name="code">The code.</param>
    /// <param name="text">The text, or <see langword="null"/> when the body ends before it.</param>
    /// <returns>The error, or <see langword="null"/> for none.</returns>
    /// <remarks>
    /// Nought or nothing at all, with no text, is "no error" - what an answer that worked carries. A
    /// code of nought <em>with</em> text is still reported, because a machine that bothered to write
    /// a reason meant something by it. <strong>And a code that is there and is not one is an
    /// error</strong>, with no code to give: a <c>U8</c>, a signed number and a word all used to read
    /// as nought, so a machine that reported a fault that way was reported as having none.
    /// </remarks>
    internal static ObjectAttributeError? ReadError(SecsItem code, SecsItem? text)
    {
        var reason = text is null ? string.Empty : ObjectCodec.TryReadText(text) ?? string.Empty;
        uint? number = Identifier(code) is { } value && value <= uint.MaxValue ? (uint)value : null;
        var nothingGiven = number is 0 || (number is null && code.Count == 0);

        return nothingGiven && reason.Length == 0 ? null : new ObjectAttributeError(number, reason);
    }

    /// <summary>
    /// Makes a provider's answer line up with what was asked for.
    /// </summary>
    /// <remarks>
    /// The guard that keeps a positional reply positional. S2F56, S2F58 and S2F60 carry values and
    /// no identifiers, so a provider that returns four values for five identifiers puts every
    /// reading after the gap against the wrong variable - and a host has no way to notice. Short
    /// answers are padded with zero-length items, which is E5's own way of saying "not this one",
    /// and long ones are trimmed. An empty request asked for everything, so there is nothing to
    /// line up against and the answer passes through.
    /// </remarks>
    internal static IReadOnlyList<SecsItem> Aligned(IReadOnlyList<SecsItem> values, List<uint?> requested)
    {
        if (requested.Count == 0)
        {
            return values;
        }

        // The provider answered the readable identifiers in order, so its n-th value goes to the
        // n-th readable position and every unreadable one gets the zero-length item an unknown
        // identifier gets. A short answer is padded and a long one trimmed, as before.
        var aligned = new SecsItem[requested.Count];
        var next = 0;

        for (var i = 0; i < requested.Count; i++)
        {
            aligned[i] = requested[i] is not null && next < values.Count ? values[next++] : SecsItem.L();
        }

        return aligned;
    }

    /// <summary>
    /// Reads an identifier of any unsigned width.
    /// </summary>
    /// <remarks>
    /// The catalogue types every identifier in this range as <c>U4</c>, and a machine that sends a
    /// <c>U1</c> for report two has still said two. <see langword="null"/> for an item that is not
    /// a number at all, which is how a malformed body is told from a zero.
    /// </remarks>
    private static ulong? Identifier(SecsItem item)
    {
        if (item.IsList || item.Count == 0)
        {
            return null;
        }

        return item.Format switch
        {
            SecsFormat.Binary or SecsFormat.U1 => item.FirstValueOrDefault<byte>(),
            SecsFormat.U2 => item.FirstValueOrDefault<ushort>(),
            SecsFormat.U4 => item.FirstValueOrDefault<uint>(),
            SecsFormat.U8 => item.FirstValueOrDefault<ulong>(),
            SecsFormat.I1 => Unsigned(item.FirstValueOrDefault<sbyte>()),
            SecsFormat.I2 => Unsigned(item.FirstValueOrDefault<short>()),
            SecsFormat.I4 => Unsigned(item.FirstValueOrDefault<int>()),
            SecsFormat.I8 => Unsigned(item.FirstValueOrDefault<long>()),
            _ => item.Format.IsText() && ulong.TryParse(ObjectCodec.Text(item), out var parsed) ? parsed : null,
        };
    }

    private static ulong? Unsigned(long value) => value < 0 ? null : (ulong)value;
}
