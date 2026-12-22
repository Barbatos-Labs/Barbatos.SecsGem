// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Gem;

/// <summary>S7F27's body: a program and what a check found in it.</summary>
internal static class GemProcessProgramVerificationCodec
{
    /// <summary>Writes the body.</summary>
    internal static SecsItem Write(GemProcessProgramVerification verification)
        => SecsItem.L(
            SecsItem.A(verification.ProgramId).Named("PPID"),
            SecsItem.L([.. verification.Errors.Select(static one => SecsItem.L(
                SecsItem.U1((byte)one.Code).Named("ACKC7A"),
                GemItems.IdItem(one.CommandNumber).Named("SEQNUM"),
                SecsItem.A(one.Text).Named("ERRW7")))]));

    /// <summary>Reads the body.</summary>
    /// <param name="body">The inbound body.</param>
    /// <param name="reserved">Any ACKC7A the table reserves, as it arrived.</param>
    /// <returns>The result, or <see langword="null"/> when any entry cannot be read.</returns>
    /// <remarks>
    /// An entry left out would be an error the host never hears about, and a list left with none
    /// would say the program is good.
    /// </remarks>
    internal static GemProcessProgramVerification? Read(SecsItem? body, out byte? reserved)
    {
        reserved = null;

        if (body is not { IsList: true, Count: 2 }
            || !GemItems.TryReadText(body[0], out var id)
            || !body[1].IsList)
        {
            return null;
        }

        List<GemProcessProgramError> errors = [];

        foreach (var entry in body[1].Items)
        {
            if (entry is not { IsList: true, Count: 3 }
                || !GemItems.TryReadCode(entry[0], out var code)
                || !GemItems.TryReadId(entry[1], out var number)
                || !GemItems.TryReadText(entry[2], out var text))
            {
                return null;
            }

            if (code >= (byte)GemProcessProgramErrorCode.Other)
            {
                reserved ??= code;
                code = (byte)GemProcessProgramErrorCode.Other;
            }

            errors.Add(new GemProcessProgramError((GemProcessProgramErrorCode)code, number, text));
        }

        return new GemProcessProgramVerification(id, errors);
    }
}
