// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Gem;

namespace Barbatos.SecsGem.Catalog.UnitTests;

/// <summary>
/// The catalogue: that it loads, that it is internally consistent, and that it does not contradict
/// the stack it ships beside.
/// </summary>
/// <remarks>
/// The counts are pinned on purpose. This is compiled from public material, and the point of
/// pinning is that refreshing it has to be a decision somebody makes rather than a diff nobody reads.
/// </remarks>
public class SecsCatalogTests
{
    // ----------------------------------------------------------------- loading

    [Fact]
    public void The_catalogue_loads_everything_the_data_file_holds()
    {
        Assert.Equal(20, SecsCatalog.Streams.Count);
        Assert.Equal(512, SecsCatalog.Messages.Count);
        Assert.Equal(373, SecsCatalog.DataItems.Count);
        Assert.Equal(102, SecsCatalog.DataItems.Count(item => item.IsCoded));
        Assert.Equal(49, SecsCatalog.DataItems.Count(item => item.AreCodesConfirmed));
    }

    [Fact]
    public void Stream_eleven_is_absent_because_E5_does_not_define_one()
    {
        Assert.False(SecsCatalog.TryGetStream(11, out _));

        // The ones around it are there, so this is a gap in the standard and not in the parser.
        Assert.True(SecsCatalog.TryGetStream(10, out _));
        Assert.True(SecsCatalog.TryGetStream(12, out _));
    }

    [Fact]
    public void A_stream_carries_its_own_messages_in_function_order()
    {
        Assert.True(SecsCatalog.TryGetStream(6, out var six));

        Assert.Equal("Data Collection", six!.Name);
        Assert.Equal("S6 Data Collection", six.ToString());
        Assert.All(six.Messages, m => Assert.Equal(6, m.Stream));

        var functions = six.Messages.Select(m => m.Function).ToArray();
        Assert.Equal(functions.Order(), functions);

        Assert.Equal(SecsCatalog.Messages.Count, SecsCatalog.Streams.Sum(stream => stream.Messages.Count));
    }

    // ----------------------------------------------------------------- lookup

    [Fact]
    public void A_message_is_found_by_its_stream_and_function()
    {
        Assert.True(SecsCatalog.TryGetMessage(1, 1, out var areYouThere));

        Assert.Equal("Are You There Request", areYouThere!.Name);
        Assert.True(areYouThere.IsPrimary);
        Assert.Equal(SecsMessageDirection.Either, areYouThere.Direction);
        Assert.Equal<byte?>(2, areYouThere.ReplyFunction);
        Assert.Empty(areYouThere.DataItems);
        Assert.Equal(SecsBodyNodeKind.HeaderOnly, areYouThere.Body.Kind);
    }

    [Fact]
    public void A_pair_nobody_defined_is_simply_not_there()
    {
        Assert.False(SecsCatalog.TryGetMessage(99, 99, out var missing));
        Assert.Null(missing);
        Assert.Null(SecsCatalog.NameOf(99, 99));

        // Describe still answers, because a log line should not need a null check.
        Assert.Equal("S99F99", SecsCatalog.Describe(99, 99));
    }

    [Fact]
    public void Describe_turns_a_designator_into_something_readable()
    {
        Assert.Equal("S6F11 Event Report Send", SecsCatalog.Describe(6, 11));
        Assert.Equal("Event Report Send", SecsCatalog.NameOf(6, 11));
    }

    [Fact]
    public void A_message_describes_itself_including_the_W_bit()
    {
        using var primary = new SecsMessage(6, 11, replyExpected: true);
        using var secondary = new SecsMessage(6, 12, replyExpected: false);
        using var unknown = new SecsMessage(99, 1, replyExpected: false);

        Assert.Equal("S6F11 W Event Report Send", primary.Describe());
        Assert.Equal("S6F12 Event Report Acknowledge", secondary.Describe());
        Assert.Equal("S99F1", unknown.Describe());

        Assert.Equal("Event Report Send", primary.Catalogued()!.Name);
        Assert.Null(unknown.Catalogued());
    }

    // ----------------------------------------------------------------- data items

    [Fact]
    public void A_coded_data_item_carries_its_standard_values()
    {
        Assert.True(SecsCatalog.TryGetDataItem("COMMACK", out var commack));

        Assert.True(commack!.IsCoded);
        Assert.True(commack.AreCodesConfirmed);
        Assert.Equal([SecsFormat.Binary], commack.Formats);
        Assert.Equal([(byte)1], commack.Streams);
        Assert.Equal("Accepted", commack.MeaningOf("0"));
        Assert.Equal("Denied, try again", commack.MeaningOf("1"));

        // Exact match: a value inside a documented range has no meaning of its own.
        Assert.Null(commack.MeaningOf("2"));
        Assert.Equal("Reserved", commack.MeaningOf("2-63"));
        Assert.Equal("0 = Accepted", commack.Codes[0].ToString());
    }

    [Fact]
    public void An_identifier_may_be_carried_in_more_than_one_format()
    {
        // The reader that only takes a U4 refuses equipment that is entirely within the standard.
        Assert.True(SecsCatalog.TryGetDataItem("SVID", out var svid));

        Assert.Contains(SecsFormat.ASCII, svid!.Formats);
        Assert.Contains(SecsFormat.U1, svid.Formats);
        Assert.Contains(SecsFormat.U4, svid.Formats);
        Assert.False(svid.IsCoded);
        Assert.False(svid.AreCodesConfirmed);
        Assert.Contains("A", svid.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Nothing_in_the_catalogue_loses_its_name_or_its_format()
    {
        Assert.All(SecsCatalog.Messages, m => Assert.False(string.IsNullOrWhiteSpace(m.Name)));
        Assert.All(SecsCatalog.Streams, s => Assert.False(string.IsNullOrWhiteSpace(s.Name)));
        Assert.All(SecsCatalog.DataItems, i => Assert.False(string.IsNullOrWhiteSpace(i.Name)));
        Assert.All(SecsCatalog.DataItems, i => Assert.NotEmpty(i.Formats));
        Assert.All(
            SecsCatalog.DataItems.SelectMany(i => i.Codes),
            code => Assert.False(string.IsNullOrWhiteSpace(code.Meaning)));
    }

    [Fact]
    public void The_item_dictionary_is_looked_up_the_way_E5_writes_the_names()
    {
        Assert.True(SecsCatalog.TryGetDataItem("HCACK", out _));

        // Ordinal, case-sensitive. E5 writes data item names in upper case and a lookup that
        // folded case would make ALID and alid the same name.
        Assert.False(SecsCatalog.TryGetDataItem("hcack", out _));
    }

    // ----------------------------------------------------------------- internal consistency

    [Fact]
    public void An_odd_function_is_always_a_primary_and_an_even_one_never_is()
        => Assert.All(SecsCatalog.Messages, m => Assert.Equal(m.Function % 2 == 1, m.IsPrimary));

    [Fact]
    public void Both_halves_of_a_pair_name_each_other_and_travel_in_opposite_directions()
    {
        // Direction is what an end's routing table is built from: a reversed reply is a machine
        // answering into its own inbox. A hand edit to one half of a pair has to fail here.
        List<string> wrong = [];
        var pairs = 0;

        foreach (var primary in SecsCatalog.Messages.Where(m => m.IsPrimary && m.ReplyFunction is not null))
        {
            Assert.Equal((byte)(primary.Function + 1), primary.ReplyFunction);
            Assert.True(
                SecsCatalog.TryGetMessage(primary.Stream, primary.ReplyFunction!.Value, out var reply),
                $"{primary} names a reply that is not in the catalogue.");
            Assert.Equal(primary.Function, reply!.ReplyFunction);

            pairs++;

            var expected = primary.Direction switch
            {
                SecsMessageDirection.HostToEquipment => SecsMessageDirection.EquipmentToHost,
                SecsMessageDirection.EquipmentToHost => SecsMessageDirection.HostToEquipment,
                _ => SecsMessageDirection.Either,
            };

            if (reply.Direction != expected)
            {
                wrong.Add($"{primary} travels {primary.Direction} and {reply} answers {reply.Direction}");
            }
        }

        Assert.Empty(wrong);
        Assert.Equal(244, pairs);
    }

    [Fact]
    public void Twenty_four_primaries_are_answered_by_nothing()
    {
        var lone = SecsCatalog.Messages.Where(m => m.ReplyFunction is null).ToArray();

        Assert.All(lone, message => Assert.True(message.IsPrimary, $"{message} answers nothing and is not a primary."));
        Assert.Equal(24, lone.Length);
        Assert.Equal<byte[]>([4, 9, 10, 12], [.. lone.Select(m => m.Stream).Distinct()]);
        Assert.All(SecsCatalog.Messages.Where(m => m.Stream == 9), m => Assert.Contains(m, lone));
    }

    [Fact]
    public void No_two_messages_in_one_stream_share_a_name()
    {
        var duplicates = SecsCatalog.Streams
            .SelectMany(stream => stream.Messages
                .GroupBy(message => message.Name, StringComparer.Ordinal)
                .Where(group => group.Count() > 1)
                .Select(group => string.Join(" / ", group)));

        Assert.Empty(duplicates);
    }

    [Fact]
    public void Twelve_names_appear_in_bodies_without_a_dictionary_entry()
    {
        // The source's own gaps. A body carrying one of them is still checked for its nesting; what
        // cannot be checked is the format of that one position.
        var undefined = SecsCatalog.Messages
            .SelectMany(message => message.DataItems)
            .Distinct(StringComparer.Ordinal)
            .Where(name => !SecsCatalog.TryGetDataItem(name, out _))
            .Order(StringComparer.Ordinal);

        Assert.Equal(
            [
                "ASSGNID", "COPYID", "EQID", "GRXLACK", "PECEACK", "PECRSLT",
                "QRXLEACK", "RCPBODYA", "RECID", "REVID", "TYPEID", "VERID",
            ],
            undefined);
    }

    [Fact]
    public void An_item_knows_the_streams_that_carry_it()
    {
        Assert.True(SecsCatalog.TryGetDataItem("DATAID", out var dataId));

        var expected = SecsCatalog.Messages
            .Where(message => message.DataItems.Contains("DATAID", StringComparer.Ordinal))
            .Select(message => message.Stream)
            .Distinct();

        Assert.Equal(expected, dataId!.Streams);
        Assert.Contains((byte)6, dataId.Streams);

        // And sixteen are defined and carried by nothing, which is not an error in either half.
        Assert.Equal(16, SecsCatalog.DataItems.Count(item => item.Streams.Count == 0));
    }

    // ----------------------------------------------------------------- agreement with the implementation

    [Fact]
    public void Every_message_the_GEM_layer_answers_is_catalogued_as_a_primary_with_a_reply()
    {
        foreach (var (stream, function) in GemEquipment.HandledMessages)
        {
            Assert.True(
                SecsCatalog.TryGetMessage(stream, function, out var info),
                $"The GEM layer answers S{stream}F{function}, which is not in the catalogue.");

            Assert.True(info!.IsPrimary, $"{info} is handled as a primary but catalogued as a secondary.");
            Assert.Equal((byte)(function + 1), info.ReplyFunction);
        }
    }

    [Theory]
    [InlineData(1, 2, SecsMessageDirection.Either)]
    [InlineData(1, 4, SecsMessageDirection.EquipmentToHost)]
    [InlineData(1, 13, SecsMessageDirection.Either)]
    [InlineData(2, 17, SecsMessageDirection.Either)]
    [InlineData(2, 41, SecsMessageDirection.HostToEquipment)]
    [InlineData(5, 1, SecsMessageDirection.EquipmentToHost)]
    [InlineData(5, 3, SecsMessageDirection.HostToEquipment)]
    [InlineData(6, 11, SecsMessageDirection.EquipmentToHost)]
    [InlineData(6, 12, SecsMessageDirection.HostToEquipment)]
    [InlineData(7, 3, SecsMessageDirection.Either)]
    [InlineData(10, 1, SecsMessageDirection.EquipmentToHost)]
    [InlineData(10, 3, SecsMessageDirection.HostToEquipment)]
    [InlineData(16, 7, SecsMessageDirection.EquipmentToHost)]
    public void The_messages_travel_the_way_an_end_has_to_assume(
        byte stream,
        byte function,
        SecsMessageDirection expected)
    {
        Assert.True(SecsCatalog.TryGetMessage(stream, function, out var info));
        Assert.Equal(expected, info!.Direction);
    }
}
