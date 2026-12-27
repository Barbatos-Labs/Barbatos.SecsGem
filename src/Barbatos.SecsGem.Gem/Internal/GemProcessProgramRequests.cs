// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Gem.Internal;

/// <summary>The questions of stream 7 that either end may ask, and how their answers are read.</summary>
/// <param name="request">Sends a primary, which it disposes, and gives the reply to the caller.</param>
/// <param name="logger">The log.</param>
internal sealed class GemProcessProgramRequests(
    Func<SecsMessage, CancellationToken, ValueTask<SecsMessage>> request,
    ILogger logger)
{
    internal async ValueTask<GemProcessProgramGrant> InquireAsync(
        string id,
        int length,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentOutOfRangeException.ThrowIfNegative(length);

        using var reply = await request(
            new SecsMessage(7, 1, replyExpected: true)
            {
                Name = "ProcessProgramLoadInquire",
                Item = SecsItem.L(SecsItem.A(id).Named("PPID"), SecsItem.U4((uint)length).Named("LENGTH")),
            },
            cancellationToken).ConfigureAwait(false);

        return (GemProcessProgramGrant)GemReplies.ReadNamedCode(reply, 6, "PPGNT", logger);
    }

    internal async ValueTask<GemProcessProgramAcknowledgement> SendAsync(
        string id,
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(id);

        using var reply = await request(
            new SecsMessage(7, 3, replyExpected: true)
            {
                Name = "ProcessProgramSend",
                Item = SecsItem.L(
                    SecsItem.A(id).Named("PPID"),
                    SecsItem.B(body.ToArray()).Named("PPBODY")),
            },
            cancellationToken).ConfigureAwait(false);

        return (GemProcessProgramAcknowledgement)GemReplies.ReadNamedCode(reply, 7, "ACKC7", logger);
    }

    internal async ValueTask<ReadOnlyMemory<byte>?> RequestAsync(
        string id,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(id);

        using var reply = await request(
            new SecsMessage(7, 5, replyExpected: true)
            {
                Name = "ProcessProgramRequest",
                Item = SecsItem.A(id).Named("PPID"),
            },
            cancellationToken).ConfigureAwait(false);

        if (GemReplies.IsNothing(reply))
        {
            return null;
        }

        if (reply.Item is not { IsList: true, Count: 2 } body
            || (body[1].Format != SecsFormat.Binary && body[1].Count > 0))
        {
            throw GemReplies.Unlisted(reply, "a PPID and a PPBODY of bytes");
        }

        // The bytes come back alone, so nothing but this can tell the caller whose recipe they are.
        if (!GemItems.IsNamed(body[0], id))
        {
            throw new SecsException($"S7F6 carried a process program other than the '{id}' it was asked for.");
        }

        if (body[1].Format != SecsFormat.Binary)
        {
            // Zero-length and in no format this row uses, which is E5's own way of saying no data.
            return null;
        }

        // Copied, because the reply is disposed on the way out of this method.
        return body[1].GetSpan<byte>().ToArray();
    }

    internal async ValueTask<string?> FindForMaterialAsync(
        string material,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(material);

        using var reply = await request(
            new SecsMessage(7, 7, replyExpected: true)
            {
                Name = "ProcessProgramIdRequest",
                Item = SecsItem.A(material).Named("MID"),
            },
            cancellationToken).ConfigureAwait(false);

        if (GemReplies.IsNothing(reply))
        {
            return null;
        }

        if (reply.Item is not { IsList: true, Count: 2 } body || !GemItems.TryReadText(body[0], out var program))
        {
            throw GemReplies.Unlisted(reply, "a PPID and a MID");
        }

        return GemItems.IsNamed(body[1], material) ? program : throw OtherMaterial(reply, material);
    }

    internal async ValueTask<GemMaterialProcessProgram?> RequestForMaterialAsync(
        string material,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(material);

        using var reply = await request(
            new SecsMessage(7, 35, replyExpected: true)
            {
                Name = "ProcessProgramForMidRequest",
                Item = SecsItem.A(material).Named("MID"),
            },
            cancellationToken).ConfigureAwait(false);

        if (GemReplies.IsNothing(reply))
        {
            return null;
        }

        if (reply.Item is not { IsList: true, Count: 3 } body
            || !GemItems.TryReadText(body[1], out var program)
            || (body[2].Format != SecsFormat.Binary && body[2].Count > 0))
        {
            throw GemReplies.Unlisted(reply, "a MID, a PPID and a PPBODY of bytes");
        }

        if (!GemItems.IsNamed(body[0], material))
        {
            throw OtherMaterial(reply, material);
        }

        // Copied, because the reply is disposed on the way out of this method.
        return new GemMaterialProcessProgram(
            material,
            program,
            body[2].Format == SecsFormat.Binary ? body[2].GetSpan<byte>().ToArray() : default);
    }

    internal async ValueTask<IReadOnlyList<GemProcessMatrixEntry>> ReadMatrixAsync(
        CancellationToken cancellationToken)
    {
        using var reply = await request(
            new SecsMessage(7, 9, replyExpected: true) { Name = "MatrixRequest" },
            cancellationToken).ConfigureAwait(false);

        return GemProcessMatrixCodec.Read(reply.Item)
            ?? throw GemReplies.Unlisted(reply, "a list of a PPID and its MIDs for each program");
    }

    internal async ValueTask<GemProcessProgramAvailability> ReadAvailabilityAsync(
        string id,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(id);

        using var reply = await request(
            new SecsMessage(7, 33, replyExpected: true)
            {
                Name = "ProcessProgramAvailableRequest",
                Item = SecsItem.A(id).Named("PPID"),
            },
            cancellationToken).ConfigureAwait(false);

        if (reply.Item is not { IsList: true, Count: 3 } body
            || !GemItems.TryReadText(body[0], out var named)
            || !GemItems.TryReadId(body[1], out var unformatted)
            || !GemItems.TryReadId(body[2], out var formatted))
        {
            throw GemReplies.Unlisted(reply, "a PPID, an UNFLEN and a FRMLEN");
        }

        return GemItems.IsNamed(body[0], id)
            ? new GemProcessProgramAvailability(named, unformatted, formatted)
            : throw new SecsException($"S7F34 answered for process program '{named}' and not for '{id}'.");
    }

    internal async ValueTask<GemProcessProgramAcknowledgement> SendFormattedAsync(
        GemFormattedProcessProgram program,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(program);

        using var reply = await request(
            new SecsMessage(7, 23, replyExpected: true)
            {
                Name = "FormattedProcessProgramSend",
                Item = GemFormattedProcessProgramCodec.Write(program),
            },
            cancellationToken).ConfigureAwait(false);

        return (GemProcessProgramAcknowledgement)GemReplies.ReadNamedCode(reply, 7, "ACKC7", logger);
    }

    internal async ValueTask<GemFormattedProcessProgram?> RequestFormattedAsync(
        string id,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(id);

        using var reply = await request(
            new SecsMessage(7, 25, replyExpected: true)
            {
                Name = "FormattedProcessProgramRequest",
                Item = SecsItem.A(id).Named("PPID"),
            },
            cancellationToken).ConfigureAwait(false);

        // A zero-length body is the refusal. The codec the equipment reads S7F23 with reads
        // everything else.
        if (GemReplies.IsNothing(reply))
        {
            return null;
        }

        GemFormattedProcessProgramCodec.TryRead(reply.Item, out var program);

        return program ?? throw GemReplies.Unlisted(reply, "a formatted process program");
    }

    private static SecsException OtherMaterial(SecsMessage reply, string material)
        => new($"S{reply.S}F{reply.F} answered for other material than the '{material}' it was asked about.");
}
