// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Internal;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Objects;

/// <summary>The bodies of S2F49 and S2F50.</summary>
/// <remarks>
/// <code>
/// S2F49  {DATAID,OBJSPEC,RCMD,{*{CPNAME,CEPVAL}}}
/// S2F50  {HCACK,{*{CPNAME,CEPACK}}}
/// </code>
/// A <c>CEPVAL</c> may be a list, of values or of further <c>{CPNAME,CEPVAL}</c>, and then its
/// <c>CEPACK</c> is a list of the same shape.
/// </remarks>
internal static class EnhancedCodec
{
    /// <summary>Writes S2F49.</summary>
    internal static SecsItem CommandBody(EnhancedCommandRequest request)
        => SecsItem.L(
            SecsItem.U4(request.DataId).Named("DATAID"),
            SecsItem.A(request.ObjectSpecification).Named("OBJSPEC"),
            SecsItem.A(request.Command).Named("RCMD"),
            ObjectCodec.Parameters(request.Parameters, "CPNAME"));

    /// <summary>Reads S2F49.</summary>
    /// <param name="body">The request.</param>
    /// <param name="faults">The parameters that could not be read and can be named, for S2F50's list.</param>
    /// <returns>The command, or <see langword="null"/> when any part of it could not be read.</returns>
    internal static EnhancedCommandRequest? ReadCommand(SecsItem? body, out List<EnhancedParameterResult> faults)
    {
        faults = [];

        if (body is not { IsList: true, Count: 4 } || !body.Items[3].IsList)
        {
            return null;
        }

        List<ObjectParameter> parameters = [];
        var unnamed = false;

        // Every one is looked at, so that the reply names each that is wrong and not only the first.
        foreach (var entry in body.Items[3].Items)
        {
            var hasName = ObjectCodec.TryReadName(entry.IsList ? First(entry) : entry, out var name);

            if (hasName && entry is { IsList: true, Count: 2 })
            {
                parameters.Add(new ObjectParameter { Name = name, Value = entry.Items[1] });
            }
            else if (hasName)
            {
                faults.Add(new EnhancedParameterResult
                {
                    Name = name,
                    Acknowledgement = EnhancedParameterAcknowledgement.IllegalFormat,
                });
            }
            else
            {
                unnamed = true;
            }
        }

        return !unnamed
            && faults.Count == 0
            && ServiceReplyItems.TryReadUnsigned(body.Items[0], uint.MaxValue, out var dataId)
            && ObjectCodec.TryReadText(body.Items[1], out var specification)
            && ObjectCodec.TryReadName(body.Items[2], out var command)
                ? new EnhancedCommandRequest
                {
                    DataId = (uint)dataId,
                    ObjectSpecification = specification,
                    Command = command,
                    Parameters = parameters,
                }
                : null;
    }

    /// <summary>Writes S2F50.</summary>
    internal static SecsItem CommandResultBody(EnhancedCommandResult result)
        => SecsItem.L(
            SecsItem.B((byte)result.Acknowledgement).Named("HCACK"),
            SecsItem.L([.. result.Parameters.Select(static one => Pair(one))]));

    /// <summary>Reads S2F50, or answers <see langword="null"/> for a body that is not one.</summary>
    /// <remarks>
    /// Every parameter keeps its place. A code that is reserved or cannot be read is
    /// <see cref="EnhancedParameterAcknowledgement.Error"/>: that the machine complained is the point.
    /// </remarks>
    internal static EnhancedCommandResult? ReadCommandResult(SecsItem? body, ILogger logger)
    {
        if (body is not { IsList: true, Count: 2 }
            || !ServiceReplyItems.TryReadUnsigned(body.Items[0], byte.MaxValue, out var code)
            || !body.Items[1].IsList)
        {
            return null;
        }

        if (code >= (byte)EnhancedCommandAcknowledgement.Other)
        {
            logger.LogWarning("S2F50 carried HCACK {Code}, which is reserved and has no meaning here.", code);
        }

        return new EnhancedCommandResult
        {
            Acknowledgement = (EnhancedCommandAcknowledgement)Math.Min((byte)code, (byte)EnhancedCommandAcknowledgement.Other),
            Parameters = [.. body.Items[1].Items.ToArray().Select(entry => ReadPair(entry, logger))],
        };
    }

    private static SecsItem Pair(EnhancedParameterResult result)
        => SecsItem.L(SecsItem.A(result.Name ?? string.Empty).Named("CPNAME"), Code(result));

    private static SecsItem Code(EnhancedParameterResult result)
        => (result.Parts.Count == 0
            ? SecsItem.U1((byte)result.Acknowledgement)
            : SecsItem.L([.. result.Parts.Select(static part => part.Name is null ? Code(part) : Pair(part))])).Named("CEPACK");

    private static EnhancedParameterResult ReadPair(SecsItem entry, ILogger logger)
    {
        var name = ObjectCodec.TryReadName(entry.IsList ? First(entry) : entry, out var read) ? read : string.Empty;

        return entry is { IsList: true, Count: 2 }
            ? ReadCode(entry.Items[1], name, logger)
            : new EnhancedParameterResult { Name = name, Acknowledgement = EnhancedParameterAcknowledgement.Error };
    }

    private static EnhancedParameterResult ReadCode(SecsItem item, string? name, ILogger logger)
    {
        if (item.IsList)
        {
            // A part is a code of its own, or a name with one.
            List<EnhancedParameterResult> parts =
                [.. item.Items.ToArray().Select(part => part.IsList ? ReadPair(part, logger) : ReadCode(part, null, logger))];

            return new EnhancedParameterResult
            {
                Name = name,
                Acknowledgement = parts.Find(static part => part.Acknowledgement is not EnhancedParameterAcknowledgement.Accepted)
                    ?.Acknowledgement ?? EnhancedParameterAcknowledgement.Accepted,
                Parts = parts,
            };
        }

        var isRead = ServiceReplyItems.TryReadUnsigned(item, byte.MaxValue, out var code);

        if (isRead && code >= (byte)EnhancedParameterAcknowledgement.Error)
        {
            logger.LogWarning("S2F50 carried CEPACK {Code} for {Name}, which is reserved and has no meaning here.", code, name);
        }

        return new EnhancedParameterResult
        {
            Name = name,
            Acknowledgement = isRead
                ? (EnhancedParameterAcknowledgement)Math.Min((byte)code, (byte)EnhancedParameterAcknowledgement.Error)
                : EnhancedParameterAcknowledgement.Error,
        };
    }

    private static SecsItem? First(SecsItem list) => list.Count > 0 ? list.Items[0] : null;
}
