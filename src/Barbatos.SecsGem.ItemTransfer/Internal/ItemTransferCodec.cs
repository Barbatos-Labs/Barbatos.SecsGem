// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Barbatos.SecsGem.Internal;

namespace Barbatos.SecsGem.ItemTransfer;

/// <summary>Reads and writes the bodies of stream 21.</summary>
/// <remarks>
/// A list is read whole or not at all. In S21F11 an empty list of identifiers means every item there is, so
/// one that lost an entry nobody could read would delete the wrong things.
/// </remarks>
internal static class ItemTransferCodec
{
    /// <summary>The longest <c>ITEMERROR</c>.</summary>
    internal const int MaximumError = 1024;

    // ------------------------------------------------------------------ writing

    internal static SecsItem Type(string type) => SecsItem.A(type).Named("ITEMTYPE");

    internal static SecsItem Id(string id) => SecsItem.A(id).Named("ITEMID");

    internal static SecsItem Acknowledgement(ItemAcknowledgement code) => SecsItem.B((byte)code).Named("ITEMACK");

    internal static SecsItem Error(string error)
        => SecsItem.A(error.Length > MaximumError ? error[..MaximumError] : error).Named("ITEMERROR");

    /// <summary>Writes a length in four bytes, or in eight when it needs them.</summary>
    internal static SecsItem Length(ulong length)
        => (length <= uint.MaxValue ? SecsItem.U4((uint)length) : SecsItem.U8(length)).Named("ITEMLENGTH");

    internal static SecsItem Version(string version) => SecsItem.A(version).Named("ITEMVERSION");

    internal static SecsItem PartCount(uint count) => SecsItem.U4(count).Named("ITEMPARTCOUNT");

    /// <summary>Writes one part. The item is only read and does not own what it is given, so nothing is copied.</summary>
    internal static SecsItem Part(ReadOnlyMemory<byte> bytes) => SecsItem.B(MemoryMarshal.AsMemory(bytes)).Named("ITEMPART");

    internal static SecsItem Parts(ItemContent? content) => SecsItem.L([.. (content?.Chunks ?? []).Select(Part)]);

    internal static SecsItem[] Describe(ItemDescription item) => [Type(item.Type), Id(item.Id), Length(item.Length), Version(item.Version)];

    // ------------------------------------------------------------------ reading

    internal static bool TryReadText(SecsItem item, out string text)
    {
        text = item.Format.IsText() ? item.GetString() : string.Empty;

        return item.Format.IsText();
    }

    /// <summary>Reads text or a whole number, which is what <c>ITEMID</c> and <c>ITEMERROR</c> can be. A number is its digits.</summary>
    internal static bool TryReadTextOrNumber(SecsItem item, out string text)
    {
        if (TryReadText(item, out text))
        {
            return true;
        }

        if (ReadNumber(item) is not { } number)
        {
            return false;
        }

        text = number.ToString(CultureInfo.InvariantCulture);

        return true;
    }

    /// <summary>Reads <c>ITEMACK</c> as the byte it is, whether or not it is a code there is a name for.</summary>
    internal static bool TryReadCode(SecsItem item, out byte code)
    {
        var isRead = item is { Format: SecsFormat.Binary or SecsFormat.U1, Count: 1 };

        code = isRead ? item.FirstValueOrDefault<byte>() : (byte)0;

        return isRead;
    }

    internal static bool TryReadLength(SecsItem item, out ulong length)
    {
        var number = ReadNumber(item);

        length = number is >= 0 ? (ulong)number.Value : 0;

        return number is >= 0;
    }

    internal static bool TryReadCount(SecsItem item, out uint count)
    {
        var isRead = TryReadLength(item, out var number) && number <= uint.MaxValue;

        count = isRead ? (uint)number : 0;

        return isRead;
    }

    /// <summary>Reads a list of texts, or nothing if there is one it cannot read.</summary>
    internal static bool TryReadList(SecsItem item, bool isIds, out IReadOnlyList<string> texts)
    {
        texts = [];

        if (!item.IsList)
        {
            return false;
        }

        List<string> read = new(item.Count);

        foreach (var entry in item.Items)
        {
            if (!(isIds ? TryReadTextOrNumber(entry, out var text) : TryReadText(entry, out text)))
            {
                return false;
            }

            read.Add(text);
        }

        texts = read;

        return true;
    }

    /// <summary>Reads the four fields that say what an item is, wherever they begin.</summary>
    /// <returns>Null when they were read, and otherwise the refusal that names the field that was not.</returns>
    internal static ItemReply? ReadDescription(SecsItem body, int at, out ItemDescription item)
    {
        item = new ItemDescription { Type = string.Empty, Id = string.Empty };

        if (ReadName(body, at, out var type, out var id) is { } refusal)
        {
            return refusal;
        }

        item = item with { Type = type, Id = id };

        if (!TryReadLength(body[at + 2], out var length))
        {
            return ItemReply.Refused(ItemAcknowledgement.Unspecified, "ITEMLENGTH could not be read.");
        }

        if (!TryReadText(body[at + 3], out var version))
        {
            return ItemReply.Refused(ItemAcknowledgement.InvalidVersion, "ITEMVERSION could not be read.");
        }

        item = item with { Length = length, Version = version };

        return null;
    }

    /// <summary>Reads the type and the identifier that are next to each other.</summary>
    internal static ItemReply? ReadName(SecsItem body, int at, out string type, out string id)
    {
        id = string.Empty;

        return !TryReadText(body[at], out type)
            ? ItemReply.Refused(ItemAcknowledgement.InvalidType, "ITEMTYPE could not be read.")
            : !TryReadTextOrNumber(body[at + 1], out id)
                ? ItemReply.Refused(ItemAcknowledgement.InvalidId, "ITEMID could not be read.")
                : null;
    }

    /// <summary>Copies the parts of a whole item out of the message they came in.</summary>
    internal static bool TryReadParts(SecsItem item, out ItemContent content)
    {
        content = ItemContent.Empty;

        if (!item.IsList)
        {
            return false;
        }

        var builder = new ChunkedBytesBuilder();

        foreach (var part in item.Items)
        {
            if (!TryReadPart(part, out var bytes))
            {
                return false;
            }

            builder.Append(bytes.Span);
        }

        content = new ItemContent(builder.Build());

        return true;
    }

    /// <summary>Reads one part, which is bytes, or text with one character to a byte.</summary>
    /// <remarks>
    /// The bytes belong to the message. A character that is not one byte came through another text encoding,
    /// so the bytes it was are gone and the part cannot be read.
    /// </remarks>
    internal static bool TryReadPart(SecsItem item, out ReadOnlyMemory<byte> bytes)
    {
        bytes = default;

        if (item.Format is SecsFormat.Binary)
        {
            bytes = item.Count == 0 ? default : item.GetMemory<byte>();

            return true;
        }

        if (item.Format is not SecsFormat.ASCII)
        {
            return false;
        }

        var text = item.GetString();

        if (text.AsSpan().ContainsAnyExceptInRange('\0', '\u00FF'))
        {
            return false;
        }

        bytes = Encoding.Latin1.GetBytes(text);

        return true;
    }

    private static decimal? ReadNumber(SecsItem item)
        => item.Count != 1
            ? null
            : item.Format switch
            {
                SecsFormat.U1 => item.FirstValueOrDefault<byte>(),
                SecsFormat.U2 => item.FirstValueOrDefault<ushort>(),
                SecsFormat.U4 => item.FirstValueOrDefault<uint>(),
                SecsFormat.U8 => item.FirstValueOrDefault<ulong>(),
                SecsFormat.I1 => item.FirstValueOrDefault<sbyte>(),
                SecsFormat.I2 => item.FirstValueOrDefault<short>(),
                SecsFormat.I4 => item.FirstValueOrDefault<int>(),
                SecsFormat.I8 => item.FirstValueOrDefault<long>(),
                _ => null,
            };
}
