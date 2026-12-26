// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using System.Text;

namespace Barbatos.SecsGem.Subsystems;

/// <summary>The sixteen bodies of stream 18, each as the catalogue's row has it.</summary>
/// <remarks>
/// A list of n is n: an entry that cannot be read refuses the body it is in, because a shorter list of
/// attributes would be another question and a shorter list of values would answer the wrong ones.
/// </remarks>
internal static class SubsystemCodec
{
    internal static SecsException Unreadable(int function)
        => new($"S18F{function} arrived with a body this end could not read.");

    // ------------------------------------------------------------------ writing

    internal static SecsItem Target(string targetId) => SecsItem.A(targetId).Named("TARGETID");

    internal static SecsItem Result(SubsystemResult result)
        => SecsItem.A(result switch
        {
            SubsystemResult.Normal => "NO",
            SubsystemResult.ExecutionError => "EE",
            SubsystemResult.CommunicationError => "CE",
            SubsystemResult.HardwareError => "HE",
            SubsystemResult.TagError => "TE",
            _ => throw new ArgumentOutOfRangeException(nameof(result), result, "SSACK has no such code."),
        }).Named("SSACK");

    internal static SecsItem Status(SubsystemStatus status) => Texts(status.Values, "STATUS");

    internal static SecsItem Texts(IEnumerable<string> values, string name)
        => SecsItem.L([.. values.Select(value => SecsItem.A(value).Named(name))]);

    internal static SecsItem Id(string id) => SecsItem.A(id).Named("MID");

    /// <summary>Writes a length in the two bytes a carrier ID reader takes, or in four when it needs them.</summary>
    internal static SecsItem Length(uint? length)
        => length switch
        {
            null => SecsItem.U2(),
            <= ushort.MaxValue => SecsItem.U2((ushort)length.Value),
            _ => SecsItem.U4(length.Value),
        };

    /// <summary>Writes bytes as the text item <c>DATA</c> is, one character to a byte.</summary>
    internal static SecsItem Data(ReadOnlyMemory<byte> data) => SecsItem.A(Encoding.Latin1.GetString(data.Span)).Named("DATA");

    // ------------------------------------------------------------------ reading

    internal static bool TryReadText(SecsItem item, out string text)
    {
        text = item.Format.IsText() ? item.GetString().TrimEnd() : string.Empty;

        return item.Format.IsText();
    }

    internal static bool TryReadTexts(SecsItem item, out IReadOnlyList<string> texts)
    {
        texts = [];

        if (!item.IsList)
        {
            return false;
        }

        List<string> read = new(item.Count);

        foreach (var entry in item.Items)
        {
            if (!TryReadText(entry, out var text))
            {
                return false;
            }

            read.Add(text);
        }

        texts = read;

        return true;
    }

    internal static bool TryReadResult(SecsItem item, out SubsystemResult result)
    {
        SubsystemResult? read = TryReadText(item, out var code)
            ? code switch
            {
                "NO" => SubsystemResult.Normal,
                "EE" => SubsystemResult.ExecutionError,
                "CE" => SubsystemResult.CommunicationError,
                "HE" => SubsystemResult.HardwareError,
                "TE" => SubsystemResult.TagError,
                _ => null,
            }
            : null;

        result = read ?? default;

        return read is not null;
    }

    internal static bool TryReadStatus(SecsItem item, out SubsystemStatus status)
    {
        var isRead = TryReadTexts(item, out var values);

        status = isRead && values.Count > 0 ? new SubsystemStatus(values) : SubsystemStatus.None;

        return isRead;
    }

    /// <summary>Reads <c>ATTRID</c>, which is text or an unsigned number. A number is its digits.</summary>
    internal static bool TryReadAttributeId(SecsItem item, out string name)
    {
        if (TryReadText(item, out name))
        {
            return true;
        }

        ulong? number = item.Count != 1
            ? null
            : item.Format switch
            {
                SecsFormat.U1 => item.FirstValueOrDefault<byte>(),
                SecsFormat.U2 => item.FirstValueOrDefault<ushort>(),
                SecsFormat.U4 => item.FirstValueOrDefault<uint>(),
                SecsFormat.U8 => item.FirstValueOrDefault<ulong>(),
                _ => null,
            };

        name = number?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;

        return number is not null;
    }

    /// <summary>Reads <c>DATALENGTH</c>. An item with nothing in it is a length nobody gave, which is not nought.</summary>
    internal static bool TryReadLength(SecsItem item, out uint? length)
    {
        length = null;

        if (item.Count == 0 && item.Format is not SecsFormat.List)
        {
            return true;
        }

        if (item.Count != 1)
        {
            return false;
        }

        decimal? number = item.Format switch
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

        if (number is null or < 0 or > uint.MaxValue)
        {
            return false;
        }

        length = (uint)number.Value;

        return true;
    }

    /// <summary>Reads <c>DATA</c>: text, one character to a byte.</summary>
    /// <remarks>A character that is not one byte came through another text encoding, so the bytes it was are gone.</remarks>
    internal static bool TryReadData(SecsItem item, out ReadOnlyMemory<byte> data)
    {
        data = default;

        if (!item.Format.IsText())
        {
            return false;
        }

        var text = item.GetString();

        foreach (var character in text)
        {
            if (character > byte.MaxValue)
            {
                return false;
            }
        }

        data = Encoding.Latin1.GetBytes(text);

        return true;
    }

    /// <summary>Reads <c>MID</c>, which is text or bytes. Spaces at the end are part of it.</summary>
    internal static bool TryReadId(SecsItem item, out string id)
    {
        id = item.Format switch
        {
            SecsFormat.Binary => Encoding.Latin1.GetString(item.GetMemory<byte>().Span),
            _ when item.Format.IsText() => item.GetString(),
            _ => string.Empty,
        };

        return item.Format is SecsFormat.Binary || item.Format.IsText();
    }
}
