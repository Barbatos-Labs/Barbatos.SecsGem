// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGem.Internal;
using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.ControlJobs.Internal;

/// <summary>The bodies of S16F27 and S16F28.</summary>
/// <remarks>
/// <c>{CTLJOBID,CTLJOBCMD,{CPNAME,CPVAL}}</c> and <c>{ACKA,{ERRCODE,ERRTEXT}}</c>, each with one pair and
/// no word on what stands there when there is nothing to say. This end writes the pair with both of its
/// items empty, which keeps the shape that is printed, and reads an empty list as the same thing.
/// </remarks>
internal static class ControlJobCodec
{
    internal static SecsItem CommandBody(string controlJobId, ControlJobCommand command, ControlJobCommandParameter? parameter)
        => SecsItem.L(
            SecsItem.A(controlJobId).Named("CTLJOBID"),
            SecsItem.U1((byte)command).Named("CTLJOBCMD"),
            SecsItem.L(
                SecsItem.A(parameter?.Name ?? string.Empty).Named("CPNAME"),
                (parameter?.CreateValue() ?? SecsItem.A(string.Empty)).Named("CPVAL")));

    /// <summary>Reads S16F27, or says it could not be read.</summary>
    /// <remarks>
    /// The command is handed on as the number that arrived when it is one byte's worth, because a number
    /// with no name is a command this machine does not have and not a message it could not read.
    /// </remarks>
    internal static bool TryReadCommand(
        SecsItem? body,
        out string controlJobId,
        out ControlJobCommand command,
        out ControlJobCommandParameter? parameter)
    {
        controlJobId = string.Empty;
        command = default;
        parameter = null;

        if (body is not { IsList: true, Count: 3 }
            || !body.Items[0].Format.IsText()
            || !ServiceReplyItems.TryReadUnsigned(body.Items[1], byte.MaxValue, out var code)
            || body.Items[2] is not { IsList: true, Count: 0 or 2 } pair)
        {
            return false;
        }

        controlJobId = body.Items[0].Count > 0 ? body.Items[0].GetString().TrimEnd() : string.Empty;
        command = (ControlJobCommand)code;

        return pair.Count == 0 || TryReadParameter(pair.Items[0], pair.Items[1], out parameter);
    }

    /// <summary>Reads an action, which is a number, or its name from some older hosts.</summary>
    internal static ControlJobAction? ReadAction(ControlJobCommandParameter parameter)
    {
        using var value = parameter.CreateValue();

        if (value.Format.IsText())
        {
            var text = value.Count > 0 ? value.GetString().AsSpan().Trim() : [];

            return text.Equals(nameof(ControlJobAction.SaveJobs), StringComparison.OrdinalIgnoreCase) ? ControlJobAction.SaveJobs
                : text.Equals(nameof(ControlJobAction.RemoveJobs), StringComparison.OrdinalIgnoreCase) ? ControlJobAction.RemoveJobs
                : null;
        }

        return ServiceReplyItems.TryReadUnsigned(value, (ulong)ControlJobAction.RemoveJobs, out var code) ? (ControlJobAction)code : null;
    }

    internal static SecsItem AcknowledgeBody(ServiceError? error)
        => SecsItem.L(SecsItem.Boolean(error is null).Named("ACKA"), ServiceReplyItems.Error(error));

    /// <summary>Reads S16F28.</summary>
    /// <exception cref="SecsException">It is not a yes or a no with at most one error beside it.</exception>
    internal static ControlJobResult ReadAcknowledge(SecsItem? body)
    {
        if (body is not { IsList: true, Count: 2 }
            || !ServiceReplyItems.TryReadFlag(body.Items[0], out var isAccepted)
            || body.Items[1] is not { IsList: true, Count: 0 or 2 } pair)
        {
            throw new SecsException("S16F28 is not ACKA with one ERRCODE and ERRTEXT, so whether the command was obeyed is unknown.");
        }

        // The pair is printed whether or not there is an error, so beside a yes it says nothing.
        var error = isAccepted ? null : ServiceReplyItems.ReadError(pair);

        return new ControlJobResult
        {
            IsAccepted = isAccepted,
            Error = error is { Code: null, Text.Length: 0 } ? null : error,
        };
    }

    private static bool TryReadParameter(SecsItem name, SecsItem value, out ControlJobCommandParameter? parameter)
    {
        parameter = null;

        if (name.IsList || value.IsList)
        {
            return false;
        }

        string text;

        if (name.Format.IsText())
        {
            text = name.Count > 0 ? name.GetString().TrimEnd() : string.Empty;
        }
        else if (ServiceReplyItems.TryReadUnsigned(name, ulong.MaxValue, out var number))
        {
            text = number.ToString(CultureInfo.InvariantCulture);
        }
        else
        {
            return false;
        }

        if (text.Length == 0)
        {
            // No name and no value is no parameter. A value with no name is one nobody could act on.
            return value.Count == 0;
        }

        parameter = new ControlJobCommandParameter(text, value);
        return true;
    }
}
