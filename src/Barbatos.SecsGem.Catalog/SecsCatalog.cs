// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Frozen;
using System.Globalization;

namespace Barbatos.SecsGem.Catalog;

/// <summary>
/// The SECS-II message set as reference data: 512 stream/function pairs with their body structures,
/// and 373 data items.
/// </summary>
/// <remarks>
/// <para>
/// This is a lookup table, not a protocol. It answers "what is S6F11 called", "which way does it
/// go", "how is its body nested", "what does COMMACK 1 mean" - and, through
/// <see cref="SecsMessageInfo.FindMismatch"/>, "is this message built that way".
/// </para>
/// <para>
/// Everything is loaded from one embedded resource the first time any member is touched, into
/// frozen dictionaries. Referencing the package costs nothing until you ask it something.
/// </para>
/// <para>
/// <strong>This is not SEMI E5.</strong> It is compiled from public material, and
/// <see cref="SecsMessageInfo.IsConfirmed"/> says which rows a second, independent source prints
/// the same way. The package README names the sources and what comparing them found. Use it to find
/// your way into the standard, not instead of it.
/// </para>
/// </remarks>
public static class SecsCatalog
{
    private const string ResourceName = "Barbatos.SecsGem.Catalog.secs2-catalog.txt";

    private static readonly Loaded Data = Load();

    /// <summary>Gets every stream, ordered by number.</summary>
    public static IReadOnlyList<SecsStreamInfo> Streams => Data.Streams;

    /// <summary>Gets every message, ordered by stream and then function.</summary>
    public static IReadOnlyList<SecsMessageInfo> Messages => Data.Messages;

    /// <summary>Gets every data item, ordered by name.</summary>
    public static IReadOnlyList<SecsDataItemInfo> DataItems => Data.Items;

    /// <summary>Finds a stream.</summary>
    /// <param name="stream">S.</param>
    /// <param name="info">The stream, when it is in the catalogue.</param>
    /// <returns><see langword="true"/> when found.</returns>
    public static bool TryGetStream(byte stream, out SecsStreamInfo? info)
        => Data.ByStream.TryGetValue(stream, out info);

    /// <summary>Finds a message.</summary>
    /// <param name="stream">S.</param>
    /// <param name="function">F.</param>
    /// <param name="info">The message, when it is in the catalogue.</param>
    /// <returns><see langword="true"/> when found.</returns>
    public static bool TryGetMessage(byte stream, byte function, out SecsMessageInfo? info)
        => Data.ByMessage.TryGetValue(Key(stream, function), out info);

    /// <summary>Finds a data item by name.</summary>
    /// <param name="name">The item's name, for example <c>COMMACK</c>. Case-sensitive, as E5 writes them.</param>
    /// <param name="info">The item, when it is in the catalogue.</param>
    /// <returns><see langword="true"/> when found.</returns>
    public static bool TryGetDataItem(string name, out SecsDataItemInfo? info)
    {
        ArgumentNullException.ThrowIfNull(name);
        return Data.ByItem.TryGetValue(name, out info);
    }

    /// <summary>Gets a message's standard name.</summary>
    /// <param name="stream">S.</param>
    /// <param name="function">F.</param>
    /// <returns>The name, or <see langword="null"/> when the pair is not in the catalogue.</returns>
    /// <remarks>
    /// Handy for filling in <see cref="SecsMessage.Name"/>, which SML, JSON and XML all carry:
    /// <c>new SecsMessage(6, 11) { Name = SecsCatalog.NameOf(6, 11) }</c>.
    /// </remarks>
    public static string? NameOf(byte stream, byte function)
        => TryGetMessage(stream, function, out var info) ? info!.Name : null;

    /// <summary>Describes a stream and function in one line.</summary>
    /// <param name="stream">S.</param>
    /// <param name="function">F.</param>
    /// <returns>For example <c>S6F11 Event Report Send</c>, or just <c>S6F11</c> when unknown.</returns>
    public static string Describe(byte stream, byte function)
        => TryGetMessage(stream, function, out var info)
            ? info!.ToString()
            : $"S{stream}F{function}";

    private static ushort Key(byte stream, byte function) => (ushort)((stream << 8) | function);

    private static byte Number(string text) => byte.Parse(text, CultureInfo.InvariantCulture);

    private static Loaded Load()
    {
        using var input = typeof(SecsCatalog).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException(
                $"The catalogue resource '{ResourceName}' is missing from the assembly.");

        using var reader = new StreamReader(input);

        var streamNames = new SortedDictionary<byte, string>();
        var messages = new List<SecsMessageInfo>();
        var itemRows = new List<string[]>();
        var section = string.Empty;

        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0)
            {
                continue;
            }

            if (line[0] == '#')
            {
                section = line;
                continue;
            }

            var fields = line.Split('|');

            switch (section)
            {
                case "#streams":
                    streamNames.Add(Number(fields[0]), fields[1]);
                    break;

                case "#messages":
                    messages.Add(ReadMessage(fields));
                    break;

                case "#items":
                    itemRows.Add(fields);
                    break;

                default:
                    throw new InvalidOperationException($"The catalogue has a line outside any section: '{line}'.");
            }
        }

        var carriedBy = messages
            .SelectMany(message => message.DataItems, (message, item) => (item, message.Stream))
            .Distinct()
            .ToLookup(pair => pair.item, pair => pair.Stream, StringComparer.Ordinal);

        var items = itemRows
            .Select(fields => ReadItem(fields, [.. carriedBy[fields[0]].Order()]))
            .ToList();

        var streams = streamNames
            .Select(pair => new SecsStreamInfo(
                pair.Key,
                pair.Value,
                [.. messages.Where(message => message.Stream == pair.Key)]))
            .ToList();

        return new Loaded(
            streams,
            messages,
            items,
            streams.ToFrozenDictionary(stream => stream.Number),
            messages.ToFrozenDictionary(message => Key(message.Stream, message.Function)),
            items.ToFrozenDictionary(item => item.Name, StringComparer.Ordinal));
    }

    private static SecsMessageInfo ReadMessage(string[] fields)
    {
        var reply = Number(fields[5]);

        return new SecsMessageInfo(
            Number(fields[0]),
            Number(fields[1]),
            fields[2],
            fields[3] switch
            {
                "H" => SecsMessageDirection.HostToEquipment,
                "E" => SecsMessageDirection.EquipmentToHost,
                _ => SecsMessageDirection.Either,
            },
            fields[4] == "P",
            reply == 0 ? null : reply,
            fields[6] == "1",
            SecsBodyStructure.Parse(fields[7]));
    }

    private static SecsDataItemInfo ReadItem(string[] fields, IReadOnlyList<byte> streams)
    {
        var formats = fields[1]
            .Split(',')
            .Select(token => SecsFormatExtensions.TryParse(token, out var format)
                ? format
                : throw new InvalidOperationException($"{fields[0]} has a format that is not one: '{token}'."))
            .ToArray();

        var codes = fields
            .Skip(3)
            .Select(code => code.Split('\t'))
            .Select(pair => new SecsDataItemCode(pair[0], pair[1]))
            .ToArray();

        return new SecsDataItemInfo(fields[0], formats, codes, fields[2] == "c", streams);
    }

    private sealed record Loaded(
        IReadOnlyList<SecsStreamInfo> Streams,
        IReadOnlyList<SecsMessageInfo> Messages,
        IReadOnlyList<SecsDataItemInfo> Items,
        FrozenDictionary<byte, SecsStreamInfo> ByStream,
        FrozenDictionary<ushort, SecsMessageInfo> ByMessage,
        FrozenDictionary<string, SecsDataItemInfo> ByItem);
}

/// <summary>Reads a message's catalogue entry straight off the message.</summary>
public static class SecsCatalogExtensions
{
    /// <summary>Describes a message in one line, with its standard name and the W bit.</summary>
    /// <param name="message">The message.</param>
    /// <returns>For example <c>S6F11 W Event Report Send</c>.</returns>
    /// <remarks>
    /// What a log line wants. <see cref="SecsMessage.ToString"/> gives <c>S6F11 W</c>, which is
    /// correct and says nothing about what happened.
    /// </remarks>
    public static string Describe(this SecsMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        var name = SecsCatalog.NameOf(message.S, message.F);
        var w = message.ReplyExpected ? " W" : string.Empty;

        return name is null
            ? $"S{message.S}F{message.F}{w}"
            : $"S{message.S}F{message.F}{w} {name}";
    }

    /// <summary>Finds a message's catalogue entry.</summary>
    /// <param name="message">The message.</param>
    /// <returns>The entry, or <see langword="null"/> when the pair is not in the catalogue.</returns>
    public static SecsMessageInfo? Catalogued(this SecsMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        return SecsCatalog.TryGetMessage(message.S, message.F, out var info) ? info : null;
    }
}
