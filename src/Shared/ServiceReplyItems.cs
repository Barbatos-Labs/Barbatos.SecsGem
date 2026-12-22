// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.Internal;

/// <summary>The two shapes a service reply is made of: a list of errors, and a yes or no beside one.</summary>
/// <remarks>
/// Compile-linked into each package that sends them. They are three lines each, and three packages
/// that wrote them separately would be three chances to read an unreadable code as "no error".
/// </remarks>
internal static class ServiceReplyItems
{
    /// <summary>Writes <c>{*{ERRCODE,ERRTEXT}}</c>.</summary>
    internal static SecsItem Errors(IReadOnlyList<ServiceError> errors)
        => SecsItem.L([.. errors.Select(Error)]);

    /// <summary>Writes <c>{ERRCODE,ERRTEXT}</c>, both empty when there is no error to say.</summary>
    internal static SecsItem Error(ServiceError? error)
        => SecsItem.L(
            (error?.Code is { } code ? SecsItem.U4(code) : SecsItem.U4()).Named("ERRCODE"),
            SecsItem.A(error?.Text ?? string.Empty).Named("ERRTEXT"));

    /// <summary>Reads <c>{*{ERRCODE,ERRTEXT}}</c>, or <see langword="null"/> when that is not what it is.</summary>
    /// <remarks>A code that cannot be read keeps its place with none: that something was wrong is the point.</remarks>
    internal static List<ServiceError>? ReadErrors(SecsItem item)
    {
        if (!item.IsList)
        {
            return null;
        }

        List<ServiceError> errors = new(item.Count);

        foreach (var entry in item.Items)
        {
            if (ReadError(entry) is not { } error)
            {
                return null;
            }

            errors.Add(error);
        }

        return errors;
    }

    /// <summary>Reads <c>{ERRCODE,ERRTEXT}</c>, or <see langword="null"/> when that is not what it is.</summary>
    internal static ServiceError? ReadError(SecsItem item)
        => item is { IsList: true, Count: 2 }
            ? new ServiceError(
                TryReadUnsigned(item.Items[0], uint.MaxValue, out var code) ? (uint)code : null,
                item.Items[1].Format.IsText() && item.Items[1].Count > 0 ? item.Items[1].GetString().TrimEnd() : string.Empty)
            : null;

    /// <summary>Writes <c>{ACKA,{*{ERRCODE,ERRTEXT}}}</c>.</summary>
    internal static SecsItem Result(bool isAccepted, IReadOnlyList<ServiceError> errors)
        => SecsItem.L(SecsItem.Boolean(isAccepted).Named("ACKA"), Errors(errors));

    /// <summary>Reads <c>{ACKA,{*{ERRCODE,ERRTEXT}}}</c>.</summary>
    /// <remarks>
    /// <c>ACKA</c> is a <c>BOOLEAN</c> and nothing else is read as one. In most of the acknowledgements
    /// of this protocol nought is a yes, so a number here could mean either.
    /// </remarks>
    internal static bool TryReadResult(SecsItem? item, out bool isAccepted, out List<ServiceError> errors)
    {
        isAccepted = false;
        errors = [];

        if (item is not { IsList: true, Count: 2 }
            || !TryReadFlag(item.Items[0], out isAccepted)
            || ReadErrors(item.Items[1]) is not { } read)
        {
            return false;
        }

        errors = read;
        return true;
    }

    /// <summary>Reads one <c>BOOLEAN</c>.</summary>
    internal static bool TryReadFlag(SecsItem item, out bool value)
    {
        value = item is { Format: SecsFormat.Boolean, Count: 1 } && item.FirstValueOrDefault<bool>();

        return item is { Format: SecsFormat.Boolean, Count: 1 };
    }

    /// <summary>Reads one unsigned number in any numeric format, as itself or not at all.</summary>
    internal static bool TryReadUnsigned(SecsItem item, ulong limit, out ulong value)
    {
        value = 0;

        if (item.IsList || item.Count != 1)
        {
            return false;
        }

        long signed;

        switch (item.Format)
        {
            case SecsFormat.Binary or SecsFormat.U1:
                value = item.FirstValueOrDefault<byte>();
                return value <= limit;
            case SecsFormat.U2:
                value = item.FirstValueOrDefault<ushort>();
                return value <= limit;
            case SecsFormat.U4:
                value = item.FirstValueOrDefault<uint>();
                return value <= limit;
            case SecsFormat.U8:
                value = item.FirstValueOrDefault<ulong>();
                return value <= limit;
            case SecsFormat.I1:
                signed = item.FirstValueOrDefault<sbyte>();
                break;
            case SecsFormat.I2:
                signed = item.FirstValueOrDefault<short>();
                break;
            case SecsFormat.I4:
                signed = item.FirstValueOrDefault<int>();
                break;
            case SecsFormat.I8:
                signed = item.FirstValueOrDefault<long>();
                break;
            default:
                return false;
        }

        value = signed < 0 ? 0 : (ulong)signed;
        return signed >= 0 && value <= limit;
    }
}
