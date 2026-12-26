// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Barbatos.SecsGem.Internal;

namespace Barbatos.SecsGem.Objects;

/// <summary>The parts that the bodies of stream 14, S1F19 and S2F49 are made of.</summary>
/// <remarks>
/// A reader answers <see langword="false"/> for a part that does not have its shape, and never leaves an
/// element out: in this stream an empty list is <em>every</em>, so a shorter one asks for more.
/// </remarks>
internal static class ObjectCodec
{
    // ---------------------------------------------------------------- writing

    /// <summary>Writes <c>{*NAME}</c>.</summary>
    internal static SecsItem Names(IEnumerable<string> names, string item)
        => SecsItem.L([.. names.Select(name => SecsItem.A(name).Named(item))]);

    /// <summary>Writes <c>{*{ATTRID,ATTRDATA}}</c>. The values go into the tree as they are.</summary>
    internal static SecsItem Attributes(IEnumerable<ObjectAttribute> attributes)
        => SecsItem.L([.. attributes.Select(static one => SecsItem.L(SecsItem.A(one.Name).Named("ATTRID"), one.Value))]);

    /// <summary>Writes <c>{*{ATTRID,ATTRDATA,ATTRRELN}}</c>.</summary>
    internal static SecsItem Qualifiers(IEnumerable<ObjectQualifier> qualifiers)
        => SecsItem.L([.. qualifiers.Select(static one => SecsItem.L(
            SecsItem.A(one.Name).Named("ATTRID"),
            one.Value,
            SecsItem.U1((byte)one.Relation).Named("ATTRRELN")))]);

    /// <summary>Writes <c>{*{OBJID,{*{ATTRID,ATTRDATA}}}}</c>.</summary>
    internal static SecsItem Values(IEnumerable<ObjectAttributeValues> values)
        => SecsItem.L([.. values.Select(static one => SecsItem.L(SecsItem.A(one.ObjectId).Named("OBJID"), Attributes(one.Attributes)))]);

    /// <summary>Writes <c>{*{OWNER,{*NAME}}}</c>.</summary>
    internal static SecsItem NameLists(IEnumerable<ObjectNameList> lists, string owner, string name)
        => SecsItem.L([.. lists.Select(one => SecsItem.L(SecsItem.A(one.Owner).Named(owner), Names(one.Names, name)))]);

    /// <summary>Writes a parameter list: <c>{*{SPNAME,SPVAL}}</c> or <c>{*{CPNAME,CEPVAL}}</c>.</summary>
    internal static SecsItem Parameters(IEnumerable<ObjectParameter> parameters, string name)
        => SecsItem.L([.. parameters.Select(one => SecsItem.L(SecsItem.A(one.Name).Named(name), one.Value))]);

    /// <summary>Writes <c>{OBJACK,{*{ERRCODE,ERRTEXT}}}</c>: a yes when there is no error.</summary>
    internal static SecsItem Status(IReadOnlyList<ServiceError> errors)
        => SecsItem.L(
            SecsItem.U1((byte)(errors.Count == 0 ? ObjectAcknowledgement.Successful : ObjectAcknowledgement.Error)).Named("OBJACK"),
            ServiceReplyItems.Errors(errors));

    /// <summary>Writes an operation's number: <c>U4</c>, and <c>U8</c> for one that needs it.</summary>
    internal static SecsItem Number(ulong value)
        => value <= uint.MaxValue ? SecsItem.U4((uint)value) : SecsItem.U8(value);

    // ---------------------------------------------------------------- reading

    /// <summary>Reads text, or nothing at all as empty text.</summary>
    internal static bool TryReadText(SecsItem? item, out string text)
    {
        text = item is { Count: > 0 } && item.Format.IsText() ? item.GetString().TrimEnd() : string.Empty;

        return item is { IsList: false } && (item.Count == 0 || item.Format.IsText());
    }

    /// <summary>Reads a name: text, or a number's digits. <c>OBJID</c>, <c>OBJTYPE</c> and <c>ATTRID</c> may be either.</summary>
    internal static bool TryReadName(SecsItem? item, out string name)
    {
        if (TryReadText(item, out name))
        {
            return true;
        }

        if (item is null || item.Format.IsText() || !ServiceReplyItems.TryReadUnsigned(item, ulong.MaxValue, out var number))
        {
            return false;
        }

        name = number.ToString(CultureInfo.InvariantCulture);
        return true;
    }

    /// <summary>Reads <c>{*NAME}</c>.</summary>
    internal static bool TryReadNames(SecsItem? item, out List<string> names)
        => TryReadAll(item, out names, static (SecsItem entry, [NotNullWhen(true)] out string? name) => TryReadName(entry, out name));

    /// <summary>Reads <c>{*{ATTRID,ATTRDATA}}</c>.</summary>
    internal static bool TryReadAttributes(SecsItem? item, out List<ObjectAttribute> attributes)
        => TryReadAll(item, out attributes, static (SecsItem entry, [NotNullWhen(true)] out ObjectAttribute? attribute) =>
        {
            attribute = entry is { IsList: true, Count: 2 } && TryReadName(entry.Items[0], out var name)
                ? new ObjectAttribute { Name = name, Value = entry.Items[1] }
                : null;

            return attribute is not null;
        });

    /// <summary>Reads <c>{*{ATTRID,ATTRDATA,ATTRRELN}}</c>. A relation with no name is one this end cannot perform.</summary>
    internal static bool TryReadQualifiers(SecsItem? item, out List<ObjectQualifier> qualifiers)
        => TryReadAll(item, out qualifiers, static (SecsItem entry, [NotNullWhen(true)] out ObjectQualifier? qualifier) =>
        {
            qualifier = entry is { IsList: true, Count: 3 }
                && TryReadName(entry.Items[0], out var name)
                && ServiceReplyItems.TryReadUnsigned(entry.Items[2], (byte)ObjectAttributeRelation.ValueIsNotInSet, out var relation)
                    ? new ObjectQualifier { Name = name, Value = entry.Items[1], Relation = (ObjectAttributeRelation)relation }
                    : null;

            return qualifier is not null;
        });

    /// <summary>Reads <c>{*{OBJID,{*{ATTRID,ATTRDATA}}}}</c>.</summary>
    internal static bool TryReadValues(SecsItem? item, out List<ObjectAttributeValues> values)
        => TryReadAll(item, out values, static (SecsItem entry, [NotNullWhen(true)] out ObjectAttributeValues? value) =>
        {
            value = entry is { IsList: true, Count: 2 }
                && TryReadName(entry.Items[0], out var objectId)
                && TryReadAttributes(entry.Items[1], out var attributes)
                    ? new ObjectAttributeValues { ObjectId = objectId, Attributes = attributes }
                    : null;

            return value is not null;
        });

    /// <summary>Reads <c>{*{OWNER,{*NAME}}}</c>.</summary>
    internal static bool TryReadNameLists(SecsItem? item, out List<ObjectNameList> lists)
        => TryReadAll(item, out lists, static (SecsItem entry, [NotNullWhen(true)] out ObjectNameList? list) =>
        {
            list = entry is { IsList: true, Count: 2 }
                && TryReadName(entry.Items[0], out var owner)
                && TryReadNames(entry.Items[1], out var names)
                    ? new ObjectNameList { Owner = owner, Names = names }
                    : null;

            return list is not null;
        });

    /// <summary>Reads <c>{*{SPNAME,SPVAL}}</c>.</summary>
    internal static bool TryReadParameters(SecsItem? item, out List<ObjectParameter> parameters)
        => TryReadAll(item, out parameters, static (SecsItem entry, [NotNullWhen(true)] out ObjectParameter? parameter) =>
        {
            parameter = entry is { IsList: true, Count: 2 } && TryReadName(entry.Items[0], out var name)
                ? new ObjectParameter { Name = name, Value = entry.Items[1] }
                : null;

            return parameter is not null;
        });

    /// <summary>Reads <c>{OBJACK,{*{ERRCODE,ERRTEXT}}}</c>, or <see langword="null"/> when that is not what it is.</summary>
    internal static ObjectStatus? ReadStatus(SecsItem? item)
        => item is { IsList: true, Count: 2 }
            && ServiceReplyItems.TryReadUnsigned(item.Items[0], byte.MaxValue, out var code)
            && ServiceReplyItems.ReadErrors(item.Items[1]) is { } errors
                ? new ObjectStatus
                {
                    Acknowledgement = (ObjectAcknowledgement)Math.Min((byte)code, (byte)ObjectAcknowledgement.Other),
                    Errors = errors,
                }
                : null;

    /// <summary>Reads one value as text: itself, or one number's digits.</summary>
    internal static bool TryReadValue(SecsItem item, out string value)
    {
        value = string.Empty;

        if (item.Format.IsText())
        {
            value = item.Count == 0 ? string.Empty : item.GetString().TrimEnd();
            return true;
        }

        if (item.IsList || item.Count != 1)
        {
            return false;
        }

        value = item.Format switch
        {
            SecsFormat.Binary or SecsFormat.U1 => Digits(item.FirstValueOrDefault<byte>()),
            SecsFormat.U2 => Digits(item.FirstValueOrDefault<ushort>()),
            SecsFormat.U4 => Digits(item.FirstValueOrDefault<uint>()),
            SecsFormat.U8 => Digits(item.FirstValueOrDefault<ulong>()),
            SecsFormat.I1 => Digits(item.FirstValueOrDefault<sbyte>()),
            SecsFormat.I2 => Digits(item.FirstValueOrDefault<short>()),
            SecsFormat.I4 => Digits(item.FirstValueOrDefault<int>()),
            SecsFormat.I8 => Digits(item.FirstValueOrDefault<long>()),
            SecsFormat.F4 => Digits(item.FirstValueOrDefault<float>()),
            SecsFormat.F8 => Digits(item.FirstValueOrDefault<double>()),
            SecsFormat.Boolean => item.FirstValueOrDefault<bool>() ? "True" : "False",
            _ => string.Empty,
        };

        return value.Length > 0;
    }

    private static string Digits(IFormattable number) => number.ToString(null, CultureInfo.InvariantCulture);

    private delegate bool Reader<T>(SecsItem item, [NotNullWhen(true)] out T? value);

    /// <summary>Reads a list whole: one entry that cannot be read is a list that cannot.</summary>
    private static bool TryReadAll<T>(SecsItem? item, out List<T> all, Reader<T> read)
    {
        all = [];

        if (item is not { IsList: true })
        {
            return false;
        }

        foreach (var entry in item.Items)
        {
            if (!read(entry, out var value))
            {
                return false;
            }

            all.Add(value);
        }

        return true;
    }
}
