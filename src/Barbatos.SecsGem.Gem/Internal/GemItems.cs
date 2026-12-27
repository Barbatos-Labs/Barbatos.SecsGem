// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;

namespace Barbatos.SecsGem.Gem;

/// <summary>
/// Reading and writing the few item shapes both ends of a GEM conversation need.
/// </summary>
/// <remarks>
/// These were private to <see cref="GemEquipment"/> until there was a host in this assembly to
/// read the same fields from the other direction. Tolerating whatever numeric format the other
/// side chose is a decision worth making once: a host that only understood <c>U4</c> SVIDs would
/// fail against a machine that answers in <c>U1</c>, and the failure would look like a missing
/// variable rather than like a parsing bug.
/// </remarks>
internal static class GemItems
{
    /// <summary>Reads every identifier in one item - the vector S5F5 sends, or a single value.</summary>
    /// <returns>One entry a value, <see langword="null"/> for one that is not an identifier.</returns>
    /// <remarks>
    /// SECS-II lets several identifiers of one format travel as one item. Read as a single value it
    /// is the first of them, and the rest go missing with nothing said.
    /// </remarks>
    internal static List<ulong?> ReadIds(SecsItem item)
    {
        List<ulong?> ids = [];

        switch (item.Format)
        {
            case SecsFormat.U1: Add<byte>(static value => value); break;
            case SecsFormat.U2: Add<ushort>(static value => value); break;
            case SecsFormat.U4: Add<uint>(static value => value); break;
            case SecsFormat.U8: Add<ulong>(static value => value); break;
            case SecsFormat.I1: Add<sbyte>(static value => NonNegative(value)); break;
            case SecsFormat.I2: Add<short>(static value => NonNegative(value)); break;
            case SecsFormat.I4: Add<int>(static value => NonNegative(value)); break;
            case SecsFormat.I8: Add<long>(static value => NonNegative(value)); break;
            default: ids.Add(TryReadId(item, out var single) ? single : null); break;
        }

        return ids;

        void Add<T>(Func<T, ulong?> read)
            where T : unmanaged, IEquatable<T>
        {
            if (item.TryGetSpan<T>(out var values))
            {
                foreach (var value in values)
                {
                    ids.Add(read(value));
                }
            }

            if (ids.Count == 0)
            {
                // Nothing in it is still one position, and it names nothing.
                ids.Add(null);
            }
        }

        static ulong? NonNegative(long value) => value < 0 ? null : (ulong)value;
    }

    /// <summary>Writes several identifiers as one item - S5F5's body.</summary>
    internal static SecsItem IdVector(IReadOnlyList<ulong> ids)
        => ids.All(static id => id <= uint.MaxValue)
            ? SecsItem.U4([.. ids.Select(static id => (uint)id)])
            : SecsItem.U8([.. ids]);

    /// <summary>Reads text, telling an empty one from something that is not text.</summary>
    internal static bool TryReadText(SecsItem item, out string text)
    {
        text = ReadText(item);
        return item.Count == 0 || item.Format.IsText();
    }

    /// <summary>Reads a name that may be text or a number, a number as its digits.</summary>
    /// <param name="item">The item.</param>
    /// <param name="name">The name.</param>
    /// <returns><see langword="false"/> when the item is neither.</returns>
    internal static bool TryReadName(SecsItem item, out string name)
    {
        if (item.Format.IsText())
        {
            name = ReadText(item);
            return true;
        }

        name = !item.IsList && TryReadId(item, out var number)
            ? number.ToString(CultureInfo.InvariantCulture)
            : string.Empty;
        return name.Length > 0;
    }

    /// <summary>Reads an identifier in whatever numeric format the other side chose.</summary>
    /// <param name="item">The item.</param>
    /// <param name="value">The identifier.</param>
    /// <returns>
    /// <see langword="false"/> when the item is empty, negative, or not a number at all, and when it is
    /// several: the first of them would stand for the rest, and nobody would hear that they were lost.
    /// </returns>
    internal static bool TryReadId(SecsItem item, out ulong value)
    {
        value = 0;

        if (item.Count == 0 || (item.Count > 1 && !item.Format.IsText()))
        {
            return false;
        }

        switch (item.Format)
        {
            case SecsFormat.U1:
                value = item.FirstValueOrDefault<byte>();
                return true;
            case SecsFormat.U2:
                value = item.FirstValueOrDefault<ushort>();
                return true;
            case SecsFormat.U4:
                value = item.FirstValueOrDefault<uint>();
                return true;
            case SecsFormat.U8:
                value = item.FirstValueOrDefault<ulong>();
                return true;
            case SecsFormat.I1:
                return NonNegative(item.FirstValueOrDefault<sbyte>(), out value);
            case SecsFormat.I2:
                return NonNegative(item.FirstValueOrDefault<short>(), out value);
            case SecsFormat.I4:
                return NonNegative(item.FirstValueOrDefault<int>(), out value);
            case SecsFormat.I8:
                return NonNegative(item.FirstValueOrDefault<long>(), out value);
            case SecsFormat.ASCII:
            case SecsFormat.JIS8:
                return ulong.TryParse(item.GetString().Trim(), CultureInfo.InvariantCulture, out value);
            default:
                return false;
        }

        static bool NonNegative(long candidate, out ulong value)
        {
            value = candidate < 0 ? 0 : (ulong)candidate;
            return candidate >= 0;
        }
    }

    /// <summary>Reads an identifier this end matches, which no <c>U4</c> may fail to hold.</summary>
    /// <param name="item">The item.</param>
    /// <param name="value">The identifier.</param>
    /// <returns>
    /// <see langword="false"/> when <see cref="TryReadId"/> would, and when the number is larger
    /// than any <c>U4</c>.
    /// </returns>
    /// <remarks>
    /// The reader for a number this end <em>matches</em> - a <c>SPID</c>, a correlation
    /// <c>DATAID</c>, a trace's <c>TRID</c> - where the reader it replaces clamped onto
    /// 4294967295. A clamp keeps order and loses identity: a number clamped is another number, so
    /// filing it names something the far end never sent. A row that cannot read one answers with
    /// the code it already has for a body it cannot read, which leaves the sender's own number in
    /// the trace.
    /// </remarks>
    internal static bool TryReadU4(SecsItem item, out uint value)
    {
        value = 0;

        if (!TryReadId(item, out var wide) || wide > uint.MaxValue)
        {
            return false;
        }

        value = (uint)wide;
        return true;
    }

    /// <summary>Reads a switch a host sends, such as <c>CEED</c> or <c>ALED</c>.</summary>
    /// <param name="item">The item.</param>
    /// <param name="mask">Which bits of a byte say yes. It says nothing about a BOOLEAN.</param>
    /// <param name="value">What it says.</param>
    /// <returns><see langword="false"/> when it is not one BOOLEAN or one byte. Read as <em>off</em> it would switch something off.</returns>
    internal static bool TryReadSwitch(SecsItem item, byte mask, out bool value)
    {
        value = item switch
        {
            { Format: SecsFormat.Boolean, Count: 1 } => item.FirstValue<bool>(),
            { Format: SecsFormat.Binary or SecsFormat.U1, Count: 1 } => (item.FirstValue<byte>() & mask) != 0,
            _ => false,
        };

        return item is { Format: SecsFormat.Boolean or SecsFormat.Binary or SecsFormat.U1, Count: 1 };
    }

    /// <summary>Reads an acknowledgement code.</summary>
    /// <param name="item">The item, which may be <see langword="null"/>.</param>
    /// <param name="code">The code.</param>
    /// <returns><see langword="false"/> when there is no code to read, or more than one.</returns>
    /// <remarks>
    /// Separate from <see cref="TryReadId"/> because an acknowledgement code is a <c>B[1]</c> and a
    /// binary item is not a number as far as that method is concerned - deliberately, since
    /// reinterpreting a four-byte binary payload as an identifier would be a guess. Here the
    /// binary case is the normal one, and a numeric format is tolerated for a sender that sent
    /// <c>U1</c> instead.
    /// </remarks>
    internal static bool TryReadCode(SecsItem? item, out byte code)
    {
        code = 0;

        if (item is null || item.Count == 0)
        {
            return false;
        }

        if (item.Format == SecsFormat.Binary)
        {
            code = item.FirstValueOrDefault<byte>();
            return item.Count == 1;
        }

        if (TryReadId(item, out var value) && value <= byte.MaxValue)
        {
            code = (byte)value;
            return true;
        }

        return false;
    }

    /// <summary>Writes TIME in the sixteen-character form, which carries hundredths.</summary>
    /// <param name="instant">The instant, in UTC.</param>
    internal static SecsItem Time(DateTime instant)
        => SecsItem.A(instant.ToString("yyyyMMddHHmmssff", CultureInfo.InvariantCulture)).Named("TIME");

    /// <summary>Reads TIME, which is a text in one of the formats E5 allows.</summary>
    /// <param name="item">The item, or <see langword="null"/> for a message that was a header.</param>
    /// <param name="value">The instant, in UTC.</param>
    /// <returns><see langword="false"/> when it is not a time.</returns>
    internal static bool TryReadTime(SecsItem? item, out DateTime value)
    {
        value = default;

        return item is not null && item.Format.IsText() && TryParseTimestamp(item.GetString(), out value);
    }

    /// <summary>Reads one of the timestamp formats E5 allows.</summary>
    /// <param name="text">TIME.</param>
    /// <param name="value">The instant, in UTC.</param>
    /// <returns><see langword="false"/> when the text is none of the three formats.</returns>
    internal static bool TryParseTimestamp(string text, out DateTime value)
    {
        var trimmed = text.Trim();
        string[] patterns = ["yyyyMMddHHmmssff", "yyyyMMddHHmmss", "yyMMddHHmmss"];

        foreach (var pattern in patterns)
        {
            if (DateTime.TryParseExact(
                trimmed,
                pattern,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out value))
            {
                return true;
            }
        }

        value = default;
        return false;
    }

    /// <summary>Writes a DSPER in its longer form, <c>hhmmsscc</c>.</summary>
    internal static string WritePeriod(TimeSpan period) => string.Create(
        CultureInfo.InvariantCulture,
        $"{(int)period.TotalHours:D2}{period.Minutes:D2}{period.Seconds:D2}{period.Milliseconds / 10:D2}");

    /// <summary>Reads a DSPER: <c>hhmmss</c> or <c>hhmmsscc</c>, digits only.</summary>
    /// <returns><see langword="false"/> for a period of nothing, and for one no DSPER can be written for.</returns>
    /// <remarks>
    /// Ninety seconds sent as <c>000090</c> is read as ninety seconds. Ninety-nine hours and ninety
    /// minutes is over what the hours can count, so S2F64 could not give it back.
    /// </remarks>
    internal static bool TryReadPeriod(string text, out TimeSpan period)
    {
        period = TimeSpan.Zero;

        var trimmed = text.AsSpan().Trim();

        if (trimmed.Length is not (6 or 8) || trimmed.ContainsAnyExceptInRange('0', '9'))
        {
            return false;
        }

        var hundredths = trimmed.Length == 8 ? Pair(trimmed[6..]) : 0;

        period = new TimeSpan(0, Pair(trimmed), Pair(trimmed[2..]), Pair(trimmed[4..]), hundredths * 10);

        return period > TimeSpan.Zero && period < TimeSpan.FromHours(100);

        static int Pair(ReadOnlySpan<char> digits) => ((digits[0] - '0') * 10) + digits[1] - '0';
    }

    /// <summary>Writes an identifier in the narrowest unsigned format that holds it.</summary>
    /// <param name="id">The identifier.</param>
    /// <returns>A <c>U4</c>, or a <c>U8</c> when the value needs one.</returns>
    /// <remarks>
    /// <c>U4</c> rather than <c>U1</c> for small values on purpose. Every machine understands a
    /// <c>U4</c> identifier and it is what E30's examples use, so the narrowest format that *fits*
    /// would be trading interoperability for three bytes.
    /// </remarks>
    internal static SecsItem IdItem(ulong id)
        => id <= uint.MaxValue ? SecsItem.U4((uint)id) : SecsItem.U8(id);

    /// <summary>Writes a list of identifiers.</summary>
    /// <param name="ids">The identifiers. An empty list gives an empty list, which several GEM messages read as "all of them".</param>
    /// <returns>The list item.</returns>
    internal static SecsItem IdList(IReadOnlyList<ulong> ids)
    {
        var items = new SecsItem[ids.Count];

        for (var i = 0; i < ids.Count; i++)
        {
            items[i] = IdItem(ids[i]);
        }

        return SecsItem.L(items);
    }

    /// <summary>Reads blocks of free text, every one of them or none.</summary>
    /// <param name="item">A text item, or a list of them.</param>
    /// <returns>
    /// The blocks, in order, or <see langword="null"/> when a block is there and is not text. No
    /// item at all is no blocks.
    /// </returns>
    /// <remarks>
    /// <para>
    /// Neither trimmed nor filtered, which is what separates this from the identifier readers. A
    /// PPID is a fixed-width field whose padding is framing, and an empty one is not an
    /// identifier - so that reader trims and drops. A line of terminal text is what somebody typed
    /// for an operator to read: its trailing spaces are theirs, and a blank line between two
    /// paragraphs is the layout.
    /// </para>
    /// <para>
    /// A block that is not text used to be left out. An operator then read the rest of the message
    /// with nothing to show that a line was missing, and the host was told it had been displayed.
    /// </para>
    /// </remarks>
    internal static List<string>? ReadTextBlocks(SecsItem? item)
    {
        List<string> blocks = [];

        if (item is null)
        {
            return blocks;
        }

        foreach (var element in item.IsList ? item.Items : [item])
        {
            if (element.Count > 0 && !element.Format.IsText())
            {
                return null;
            }

            blocks.Add(element.Count == 0 ? string.Empty : element.GetString());
        }

        return blocks;
    }

    /// <summary>Copies an item's bytes out, whatever format carried them.</summary>
    /// <param name="item">The item, or null.</param>
    /// <returns>The bytes. Empty when there is nothing to read.</returns>
    /// <remarks>
    /// Copied, because an item borrows pooled memory and is released with its message - so a span
    /// handed to a caller would be memory that had gone back to the pool. Text is read as its
    /// characters, which is what the loopback diagnostic needs: <c>ABS</c> is defined as a binary
    /// and a machine echoing text has still echoed something.
    /// </remarks>
    internal static ReadOnlyMemory<byte> ReadBytes(SecsItem? item)
    {
        if (item is null || item.IsList || item.Count == 0)
        {
            return default;
        }

        if (item.Format is SecsFormat.Binary && item.TryGetSpan<byte>(out var bytes))
        {
            return bytes.ToArray();
        }

        return item.Format.IsText()
            ? System.Text.Encoding.Latin1.GetBytes(item.GetString())
            : default;
    }

    /// <summary>Whether a reply filed under this identifier is about the one that was asked for.</summary>
    /// <param name="echoed">The identifier the reply carries.</param>
    /// <param name="asked">The one the request carried.</param>
    /// <returns>
    /// Whether they are one name - padding aside, and a number being the digits it is written with -
    /// or the machine named nothing.
    /// </returns>
    internal static bool IsNamed(SecsItem echoed, string asked)
    {
        if (echoed.Count == 0)
        {
            return true;
        }

        if (echoed.Format.IsText())
        {
            var name = ReadText(echoed);

            return name.Length == 0 || string.Equals(name, asked.TrimEnd(), StringComparison.Ordinal);
        }

        return echoed.Count == 1 && TryReadId(echoed, out var number)
            && string.Equals(number.ToString(System.Globalization.CultureInfo.InvariantCulture), asked.TrimEnd(), StringComparison.Ordinal);
    }

    /// <summary>Reads a text item, or an empty string when the item is not text.</summary>
    /// <param name="item">The item.</param>
    /// <returns>The text, trimmed of the padding a fixed-width field carries.</returns>
    internal static string ReadText(SecsItem item)
        => item.Format.IsText() && item.Count > 0 ? item.GetString().TrimEnd() : string.Empty;
}
