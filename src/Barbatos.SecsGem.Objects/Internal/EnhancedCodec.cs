// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Objects;

/// <summary>
/// The bodies of S2F49 and S2F50, in one place.
/// </summary>
/// <remarks>
/// <code>
/// S2F49  { DATAID, OBJSPEC, RCMD, { { CPNAME, CEPVAL } } }
/// S2F50  { HCACK, { { CPNAME, CEPACK } } }
/// </code>
/// Tolerant read, exact write: a flat pair list is read as well as a nested one, and an identifier
/// of any unsigned width.
/// </remarks>
internal static class EnhancedCodec
{
    /// <summary>S2F49 - a command addressed to an object.</summary>
    internal static SecsItem CommandBody(EnhancedCommandRequest request)
        => SecsItem.L(
            SecsItem.U4(request.DataId).Named("DATAID"),
            SecsItem.A(request.ObjectSpecification).Named("OBJSPEC"),
            SecsItem.A(request.Command).Named("RCMD"),
            ObjectCodec.ParameterListBody(request.Parameters, "CEPVAL"));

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
                SecsItem.U1((byte)result.Parameters[i].Acknowledgement).Named("CEPACK"));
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
    /// it read a zero-length <c>HCACK</c> or <c>CEPACK</c> as nought, which is success. Every entry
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

    /// <summary>Names a <c>CEPACK</c>, folding a reserved or unreadable one onto the first reserved code.</summary>
    private static EnhancedParameterAcknowledgement ParameterAcknowledgement(byte? code, string name, ILogger logger)
    {
        switch (code)
        {
            case null:
                return EnhancedParameterAcknowledgement.Error;

            case < (byte)EnhancedParameterAcknowledgement.Error:
                return (EnhancedParameterAcknowledgement)code.Value;

            default:
                logger.LogWarning(
                    "S2F50 carried CEPACK {Code} for '{Name}', which E5 reserves for the equipment and does not name.",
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
