// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Gem.Internal;

/// <summary>Reads what came back, for whichever end asked.</summary>
internal static class GemReplies
{
    /// <summary>Whether a reply is E5's own "no such thing": no body, or a zero-length one.</summary>
    /// <remarks>
    /// The only body that means it. A caller told a machine does not have a thing acts on that, so
    /// a body that says something this end cannot read is an exception and never the same answer.
    /// </remarks>
    internal static bool IsNothing(SecsMessage reply) => reply.Item is null or { Count: 0 };

    internal static SecsException Unlisted(SecsMessage reply, string expected)
        => new($"S{reply.S}F{reply.F} did not carry {expected} where this end looked for one, so it was not an answer.");

    /// <summary>
    /// Reads an acknowledgement code and folds the reserved range onto one member.
    /// </summary>
    /// <param name="reply">The reply.</param>
    /// <param name="reserved">The first code E5 reserves - which is where the enum's catch-all member sits.</param>
    /// <param name="item">The item's name, for the log.</param>
    /// <param name="logger">The log.</param>
    /// <param name="index">Which item of a list body, or -1 for the whole body.</param>
    /// <returns>The code, or <paramref name="reserved"/> when the arriving one is in the reserved range.</returns>
    /// <remarks>
    /// Every acknowledgement either end reads goes through here. A cast alone gives an equipment that
    /// answers S1F18 with 40 an <c>ONLACK</c> with no name, and a caller switching on it falls through
    /// every case. One test drives each reader with a reserved code and another holds each enum's
    /// boundary against its item's table.
    /// </remarks>
    internal static byte ReadNamedCode(SecsMessage reply, byte reserved, string item, ILogger logger, int index = -1)
    {
        var code = ReadCode(reply, index);

        if (code < reserved)
        {
            return code;
        }

        logger.LogInformation(
            "S{S}F{F} carried {Item} {Code}, which E5 reserves for the equipment and does not name.",
            reply.S,
            reply.F,
            item,
            code);

        return reserved;
    }

    /// <summary>Reads an acknowledgement code, or says why the reply was not one.</summary>
    /// <param name="reply">The secondary.</param>
    /// <param name="index">Where in a list body the code is, or -1 when the body <em>is</em> the code.</param>
    /// <returns>The code.</returns>
    /// <exception cref="SecsException">The reply did not carry a code at all.</exception>
    /// <remarks>
    /// Throwing rather than returning a refusal. Every one of these enums has zero meaning accepted,
    /// so a missing body read as zero would turn a broken machine into a silent success - and a
    /// reply that is not the shape E5 defines is a protocol fault the operator wants to see, not
    /// something for a host to paper over.
    /// </remarks>
    internal static byte ReadCode(SecsMessage reply, int index = -1)
    {
        var item = index < 0
            ? reply.Item
            : reply.Item is { IsList: true } list && list.Count > index ? list[index] : null;

        if (!GemItems.TryReadCode(item, out var code))
        {
            throw new SecsException(
                $"S{reply.S}F{reply.F} did not carry the acknowledgement code E5 defines for it.");
        }

        return code;
    }
}
