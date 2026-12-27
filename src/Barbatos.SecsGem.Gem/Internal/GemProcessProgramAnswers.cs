// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Gem.Internal;

/// <summary>
/// Answers the questions of stream 7 that either end may ask, out of whatever stores that end has.
/// </summary>
/// <remarks>
/// One class for both ends, so that a machine asking its host is answered as a host asking a machine
/// is. What only a host asks, S7F11 to S7F22 and S7F31, is in <see cref="GemEquipment"/>, and so is
/// the S7F23 a machine receives, because a check may follow that one.
/// </remarks>
/// <param name="programs">The unformatted programs, or <see langword="null"/>.</param>
/// <param name="formatted">The formatted ones, or <see langword="null"/>.</param>
/// <param name="matrix">Which program is for which material, or <see langword="null"/>.</param>
/// <param name="logger">The log.</param>
internal sealed class GemProcessProgramAnswers(
    IGemProcessProgramStore? programs,
    IGemFormattedProcessProgramStore? formatted,
    IGemProcessMatrix? matrix,
    ILogger logger)
{
    /// <summary>Answers a primary, or gives <see langword="null"/> for one that nothing here is for.</summary>
    internal async ValueTask<SecsMessage?> AnswerAsync(SecsMessage request, CancellationToken cancellationToken)
        => request.F switch
        {
            1 => await OnProgramInquireAsync(request, cancellationToken).ConfigureAwait(false),
            3 => await OnProgramSendAsync(request, cancellationToken).ConfigureAwait(false),
            5 => await OnProgramRequestAsync(request, cancellationToken).ConfigureAwait(false),
            7 => await OnProgramIdRequestAsync(request, cancellationToken).ConfigureAwait(false),
            9 => await OnMatrixRequestAsync(cancellationToken).ConfigureAwait(false),
            23 => await OnFormattedProgramSendAsync(request, cancellationToken).ConfigureAwait(false),
            25 => await OnFormattedProgramRequestAsync(request, cancellationToken).ConfigureAwait(false),
            33 => await OnProgramAvailableAsync(request, cancellationToken).ConfigureAwait(false),
            35 => await OnProgramForMaterialAsync(request, cancellationToken).ConfigureAwait(false),
            _ => null,
        };

    private async ValueTask<SecsMessage?> OnProgramInquireAsync(SecsMessage request, CancellationToken cancellationToken)
    {
        if (programs is null)
        {
            return null;
        }

        var grant = GemProcessProgramGrant.InvalidId;

        if (request.Item is { IsList: true, Count: 2 } body
            && body[0].Format.IsText()
            && GemItems.TryReadId(body[1], out var length))
        {
            // A length no int holds is NoSpace without asking the store, whose limit is an int:
            // clamped, it was a smaller length, and a store whose limit is int.MaxValue granted it.
            grant = length > int.MaxValue
                ? GemProcessProgramGrant.NoSpace
                : await programs
                    .InquireAsync(body[0].GetString().TrimEnd(), (int)length, cancellationToken)
                    .ConfigureAwait(false);
        }

        return new SecsMessage(7, 2, replyExpected: false)
        {
            Name = "ProcessProgramLoadGrant",
            Item = SecsItem.B((byte)grant).Named("PPGNT"),
        };
    }

    private async ValueTask<SecsMessage?> OnProgramSendAsync(SecsMessage request, CancellationToken cancellationToken)
    {
        if (programs is null)
        {
            return null;
        }

        // ACKC7 has no "the body made no sense" code, and LengthError is the closest honest answer
        // for one this stack could not read at all.
        var acknowledgement = GemProcessProgramAcknowledgement.LengthError;

        // The binary check is part of the guard, not a fallback to an empty body. Handing the store
        // `default` for a PPBODY that arrived as text would save a program of zero bytes and answer
        // ACKC7 0 - telling the host its recipe landed when what landed was nothing.
        if (request.Item is { IsList: true, Count: 2 } body
            && body[0].Format.IsText()
            && body[1].Format == SecsFormat.Binary)
        {
            // GetMemory rather than a copy: the store decides what to keep, and most of them will
            // write straight to disk. The memory is only valid for the length of this call, which
            // is why IGemProcessProgramStore says so.
            acknowledgement = await programs
                .SaveAsync(body[0].GetString().TrimEnd(), body[1].GetMemory<byte>(), cancellationToken)
                .ConfigureAwait(false);
        }

        return new SecsMessage(7, 4, replyExpected: false)
        {
            Name = "ProcessProgramAcknowledge",
            Item = SecsItem.B((byte)acknowledgement).Named("ACKC7"),
        };
    }

    private async ValueTask<SecsMessage?> OnProgramRequestAsync(SecsMessage request, CancellationToken cancellationToken)
    {
        if (programs is null)
        {
            return null;
        }

        var id = request.Item is { } item && item.Format.IsText() ? item.GetString().TrimEnd() : string.Empty;
        var body = id.Length == 0
            ? null
            : await programs.LoadAsync(id, cancellationToken).ConfigureAwait(false);

        return new SecsMessage(7, 6, replyExpected: false)
        {
            Name = "ProcessProgramData",

            // A zero-length list for "no such program". E5 has no acknowledgement code in S7F6 to
            // carry a refusal, so the empty body is the refusal.
            Item = body is null
                ? SecsItem.L()
                : SecsItem.L(
                    SecsItem.A(id).Named("PPID"),
                    SecsItem.B(body.Value.ToArray()).Named("PPBODY")),
        };
    }

    /// <summary>Answers S7F33: in which forms is this program here, and how long is each?</summary>
    /// <remarks>
    /// A program that is not here is answered with its own name and two noughts. S7F34 has no code
    /// for a <c>PPID</c> nobody could read, so that is answered with a zero-length list.
    /// </remarks>
    private async ValueTask<SecsMessage?> OnProgramAvailableAsync(SecsMessage request, CancellationToken cancellationToken)
    {
        if (programs is null && formatted is null)
        {
            return null;
        }

        var body = SecsItem.L();

        if (request.Item is { } item && GemItems.TryReadText(item, out var id))
        {
            var unformatted = programs is null
                ? null
                : await programs.LoadAsync(id, cancellationToken).ConfigureAwait(false);

            var structure = formatted is null
                ? null
                : await formatted.LoadAsync(id, cancellationToken).ConfigureAwait(false);

            body = SecsItem.L(
                SecsItem.A(id).Named("PPID"),
                SecsItem.U4((uint)(unformatted?.Length ?? 0)).Named("UNFLEN"),
                SecsItem.U4(structure is null ? 0u : (uint)GemFormattedProcessProgramCodec.LengthOf(structure))
                    .Named("FRMLEN"));
        }
        else
        {
            logger.LogWarning("S7F33 did not carry a PPID this end can read, so it is answered with nothing.");
        }

        return new SecsMessage(7, 34, replyExpected: false)
        {
            Name = "ProcessProgramAvailabilityData",
            Item = body,
        };
    }

    private async ValueTask<SecsMessage?> OnFormattedProgramSendAsync(SecsMessage request, CancellationToken cancellationToken)
    {
        if (formatted is null)
        {
            return null;
        }

        var acknowledgement = GemFormattedProcessProgramCodec.TryRead(request.Item, out var program);

        if (program is not null)
        {
            acknowledgement = await formatted.SaveAsync(program, cancellationToken).ConfigureAwait(false);
        }

        return new SecsMessage(7, 24, replyExpected: false)
        {
            Name = "FormattedProcessProgramAcknowledge",
            Item = SecsItem.B((byte)acknowledgement).Named("ACKC7"),
        };
    }

    private async ValueTask<SecsMessage?> OnFormattedProgramRequestAsync(SecsMessage request, CancellationToken cancellationToken)
    {
        if (formatted is null)
        {
            return null;
        }

        var id = request.Item is { } item && item.Format.IsText() ? item.GetString().TrimEnd() : string.Empty;
        var program = id.Length == 0
            ? null
            : await formatted.LoadAsync(id, cancellationToken).ConfigureAwait(false);

        return new SecsMessage(7, 26, replyExpected: false)
        {
            Name = "FormattedProcessProgramData",

            // A zero-length list for "no such program", the refusal S7F6 uses for the same reason:
            // S7F26 has no acknowledgement code either, so the empty body is the refusal.
            Item = program is null ? SecsItem.L() : GemFormattedProcessProgramCodec.Write(program),
        };
    }

    /// <summary>Answers S7F7: which program is for this material?</summary>
    /// <remarks>
    /// S7F8 has no code to refuse with, so material with no program is a zero-length list, which is
    /// what S7F6 and S7F26 answer for a program that is not there.
    /// </remarks>
    private async ValueTask<SecsMessage?> OnProgramIdRequestAsync(SecsMessage request, CancellationToken cancellationToken)
    {
        if (matrix is null)
        {
            return null;
        }

        var (material, program) = await FindProgramForAsync(request, cancellationToken).ConfigureAwait(false);

        return new SecsMessage(7, 8, replyExpected: false)
        {
            Name = "ProcessProgramIdData",
            Item = program is null
                ? SecsItem.L()
                : SecsItem.L(SecsItem.A(program).Named("PPID"), SecsItem.A(material).Named("MID")),
        };
    }

    private async ValueTask<SecsMessage?> OnMatrixRequestAsync(CancellationToken cancellationToken) => matrix is null
        ? null
        : new SecsMessage(7, 10, replyExpected: false)
        {
            Name = "MatrixData",
            Item = GemProcessMatrixCodec.Write(await matrix.ListAsync(cancellationToken).ConfigureAwait(false)),
        };

    /// <summary>Answers S7F35: send the program for this material.</summary>
    /// <remarks>
    /// S7F7 and S7F5 in one. A zero-length list covers material with no program and a program this
    /// end does not have as bytes; S7F7 tells the two apart.
    /// </remarks>
    private async ValueTask<SecsMessage?> OnProgramForMaterialAsync(SecsMessage request, CancellationToken cancellationToken)
    {
        if (matrix is null)
        {
            return null;
        }

        var (material, program) = await FindProgramForAsync(request, cancellationToken).ConfigureAwait(false);
        var body = program is null || programs is null
            ? null
            : await programs.LoadAsync(program, cancellationToken).ConfigureAwait(false);

        if (program is not null && body is null)
        {
            logger.LogInformation(
                "S7F35 asked for the program for material '{Material}', which is '{Id}', and there is no such program to send.",
                material,
                program);
        }

        return new SecsMessage(7, 36, replyExpected: false)
        {
            Name = "ProcessProgramForMidData",
            Item = body is null
                ? SecsItem.L()
                : SecsItem.L(
                    SecsItem.A(material).Named("MID"),
                    SecsItem.A(program!).Named("PPID"),
                    SecsItem.B(body.Value.ToArray()).Named("PPBODY")),
        };
    }

    private async ValueTask<(string Material, string? Program)> FindProgramForAsync(
        SecsMessage request,
        CancellationToken cancellationToken)
    {
        if (request.Item is { } item && GemItems.TryReadText(item, out var material))
        {
            return (material, await matrix!.FindProgramAsync(material, cancellationToken).ConfigureAwait(false));
        }

        logger.LogWarning("S7F{F} did not carry a MID this end can read, so it is answered with nothing.", request.F);
        return (string.Empty, null);
    }
}
