// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Catalog;

namespace Barbatos.SecsGem.Subsystems.UnitTests;

/// <summary>The eight questions of stream 18, from this library's host to its own subsystem.</summary>
public sealed class SubsystemTests
{
    private static readonly string[] Idle = ["NE", "0", "IDLE", "IDLE"];

    [Fact(Timeout = 15_000)]
    public async Task Every_message_is_the_row_the_catalogue_has()
    {
        var token = TestContext.Current.CancellationToken;
        var reader = Reader();

        reader.SetCodeCondition("01", ["clear"]);
        reader.AnswerCommand = static _ => SubsystemReply.Done();

        await using var pair = await SubsystemPair.OpenAsync(reader);

        Assert.True((await pair.Host.ReadAttributesAsync("01", ["HeadID"], static _ => { }, token)).IsNormal);
        Assert.True((await pair.Host.WriteAttributesAsync("01", [SubsystemAttribute.Of("DateInstalled", "20261226")], token)).IsNormal);
        Assert.Equal(SubsystemResult.Normal, (await pair.Host.ReadDataAsync(new() { TargetId = "01", Segment = "1", Length = 4 }, token)).Result);
        Assert.True((await pair.Host.WriteDataAsync(new() { TargetId = "01", Segment = "1", Length = 4, Data = "WXYZ"u8.ToArray() }, token)).IsNormal);
        Assert.Equal(SubsystemResult.Normal, (await pair.Host.ReadIdAsync("01", token)).Result);
        Assert.True((await pair.Host.WriteIdAsync("01", "FOUP-9", token)).IsNormal);
        Assert.True((await pair.Host.CommandAsync(SubsystemCommand.ChangeState("01", SubsystemCommand.Maintenance), token)).IsNormal);
        Assert.Equal(SubsystemResult.Normal, (await pair.Host.ReadCodeConditionAsync("01", token)).Result);

        Assert.Empty(pair.Witness.Mismatches);
        Assert.Empty(pair.Witness.NeverFilled);
        Assert.Empty(pair.Witness.EmptyInAnotherFormat);
        Assert.Equal(Enumerable.Range(1, 16), pair.Witness.Seen.Select(static sighting => (int)sighting.Function));
    }

    [Fact]
    public void The_subsystem_answers_every_primary_of_the_stream_and_they_are_all_a_hosts()
    {
        var rows = SecsCatalog.Messages.Where(static row => row.Stream == 18 && row.IsPrimary).ToList();

        Assert.Equal(rows.Select(static row => (row.Stream, row.Function)), SubsystemEquipment.HandledMessages);
        Assert.All(rows, static row => Assert.Equal(SecsMessageDirection.HostToEquipment, row.Direction));
    }

    [Fact(Timeout = 15_000)]
    public async Task Attributes_come_back_in_the_order_they_were_asked_for()
    {
        var token = TestContext.Current.CancellationToken;

        await using var pair = await SubsystemPair.OpenAsync(Reader());

        string[] some = [], all = [];

        var answer = await pair.Host.ReadAttributesAsync("01", ["DateInstalled", "HeadID"], values => some = Texts(values), token);
        await pair.Host.ReadAttributesAsync("01", [], values => all = Texts(values), token);

        Assert.Equal(["20250101", "01"], some);
        Assert.Equal(["01", "20250101"], all);
        Assert.Equal(Idle, answer.Status.Values);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("09", "HeadID")]
    [InlineData("01", "Colour")]
    public async Task An_attribute_or_a_target_there_is_none_of_refuses_the_whole_question(string targetId, string attribute)
    {
        var token = TestContext.Current.CancellationToken;

        await using var pair = await SubsystemPair.OpenAsync(Reader());

        var isRead = false;
        var answer = await pair.Host.ReadAttributesAsync(targetId, ["HeadID", attribute], _ => isRead = true, token);

        Assert.Equal(SubsystemResult.CommunicationError, answer.Result);
        Assert.Empty(answer.Status.Values);
        Assert.False(isRead);
    }

    [Fact(Timeout = 15_000)]
    public async Task Attributes_are_written_together_or_not_at_all()
    {
        var token = TestContext.Current.CancellationToken;
        var reader = Reader();

        await using var pair = await SubsystemPair.OpenAsync(reader);

        var readOnly = await pair.Host.WriteAttributesAsync(
            "01", [SubsystemAttribute.Of("DateInstalled", "20261226"), SubsystemAttribute.Of("HeadID", "02")], token);
        var unknown = await pair.Host.WriteAttributesAsync(
            "01", [SubsystemAttribute.Of("DateInstalled", "20261226"), SubsystemAttribute.Of("Colour", "red")], token);
        var number = await pair.Host.WriteAttributesAsync(
            "01", [new() { Name = "DateInstalled", Value = SecsItem.U4(20261226) }], token);

        Assert.All([readOnly, unknown, number], static answer => Assert.Equal(SubsystemResult.CommunicationError, answer.Result));
        Assert.Equal("20250101", reader.Attribute("01", "DateInstalled"));

        Assert.True((await pair.Host.WriteAttributesAsync("01", [SubsystemAttribute.Of("DateInstalled", "20261226")], token)).IsNormal);
        Assert.Equal("20261226", reader.Attribute("01", "DateInstalled"));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("", null, "ABCDEFGHij")]
    [InlineData("1", null, "ABCDEFGH")]
    [InlineData("2", null, "ij")]
    [InlineData("1", 3u, "ABC")]
    [InlineData("1", 8u, "ABCDEFGH")]
    [InlineData("", 9u, "ABCDEFGHi")]
    [InlineData("1", 0u, "ABCDEFGH")]
    [InlineData("1", 9u, null)]
    [InlineData("3", null, null)]
    public async Task Data_is_read_by_segment_and_length(string segment, uint? length, string? expected)
    {
        var token = TestContext.Current.CancellationToken;

        await using var pair = await SubsystemPair.OpenAsync(Reader());

        var answer = await pair.Host.ReadDataAsync(new() { TargetId = "01", Segment = segment, Length = length }, token);

        Assert.Equal(expected is null ? SubsystemResult.CommunicationError : SubsystemResult.Normal, answer.Result);
        Assert.Equal(expected ?? string.Empty, System.Text.Encoding.ASCII.GetString(answer.Data.Span));
        Assert.Equal(expected is null ? [] : Idle, answer.Status.Values);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("", null, "0123456789", "01234567", "89")]
    [InlineData("1", 2u, "01", "01CDEFGH", "ij")]
    [InlineData("", 9u, "012345678", "01234567", "8j")]
    [InlineData("1", null, "0123", null, null)]
    [InlineData("1", 4u, "012", null, null)]
    [InlineData("2", 3u, "012", null, null)]
    public async Task Data_is_written_by_segment_and_length(string segment, uint? length, string data, string? first, string? second)
    {
        var token = TestContext.Current.CancellationToken;
        var reader = Reader();

        await using var pair = await SubsystemPair.OpenAsync(reader);

        var answer = await pair.Host.WriteDataAsync(
            new() { TargetId = "01", Segment = segment, Length = length, Data = System.Text.Encoding.ASCII.GetBytes(data) }, token);

        Assert.Equal(first is null ? SubsystemResult.CommunicationError : SubsystemResult.Normal, answer.Result);
        Assert.Equal(first ?? "ABCDEFGH", System.Text.Encoding.ASCII.GetString(reader.Data("01", "1")!));
        Assert.Equal(second ?? "ij", System.Text.Encoding.ASCII.GetString(reader.Data("01", "2")!));
    }

    [Fact(Timeout = 15_000)]
    public async Task Any_byte_may_be_in_the_data()
    {
        var token = TestContext.Current.CancellationToken;
        var reader = Reader();
        byte[] every = [.. Enumerable.Range(0, 256).Select(static value => (byte)value)];

        reader.SetData("01", "raw", new byte[256]);

        await using var pair = await SubsystemPair.OpenAsync(reader);

        Assert.True((await pair.Host.WriteDataAsync(new() { TargetId = "01", Segment = "raw", Data = every }, token)).IsNormal);
        Assert.Equal(every, reader.Data("01", "raw"));
        Assert.Equal(every, (await pair.Host.ReadDataAsync(new() { TargetId = "01", Segment = "raw" }, token)).Data.ToArray());
    }

    [Fact(Timeout = 15_000)]
    public async Task An_identifier_is_read_and_written_as_it_is()
    {
        var token = TestContext.Current.CancellationToken;
        var reader = Reader();

        await using var pair = await SubsystemPair.OpenAsync(reader);

        Assert.Equal("FOUP-1", (await pair.Host.ReadIdAsync("01", token)).Id);
        Assert.True((await pair.Host.WriteIdAsync("01", "FOUP-2  ", token)).IsNormal);
        Assert.Equal("FOUP-2  ", reader.Id("01"));

        var answer = await pair.Host.ReadIdAsync("01", token);

        Assert.Equal("FOUP-2  ", answer.Id);
        Assert.Equal(Idle, answer.Status.Values);
    }

    [Fact(Timeout = 15_000)]
    public async Task No_tag_is_another_answer_than_no_head()
    {
        var token = TestContext.Current.CancellationToken;
        var reader = Reader();

        reader.SetId("01", null);
        reader.SetCodeCondition("01", ["clear"]);

        await using var pair = await SubsystemPair.OpenAsync(reader);

        Assert.Equal(SubsystemResult.TagError, (await pair.Host.ReadIdAsync("01", token)).Result);
        Assert.Equal(SubsystemResult.TagError, (await pair.Host.WriteIdAsync("01", "FOUP-2", token)).Result);
        Assert.Equal(SubsystemResult.TagError, (await pair.Host.ReadCodeConditionAsync("01", token)).Result);
        Assert.Null(reader.Id("01"));

        Assert.Equal(SubsystemResult.CommunicationError, (await pair.Host.ReadIdAsync("09", token)).Result);
        Assert.Equal(SubsystemResult.CommunicationError, (await pair.Host.WriteIdAsync("09", "FOUP-2", token)).Result);
        Assert.Equal(SubsystemResult.CommunicationError, (await pair.Host.ReadCodeConditionAsync("09", token)).Result);
        Assert.Equal(SubsystemResult.CommunicationError, (await pair.Host.ReadCodeConditionAsync("00", token)).Result);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_command_is_the_applications_and_the_status_is_the_targets()
    {
        var token = TestContext.Current.CancellationToken;
        var reader = Reader();
        List<string> asked = [];

        reader.AnswerCommand = command =>
        {
            asked.Add($"{command.TargetId} {command.Name}({string.Join(",", command.Parameters.Select(static value => value.GetString()))})");

            if (command.Name != SubsystemCommand.ChangeStateName)
            {
                return command.Name == SubsystemCommand.ResetName
                    ? SubsystemReply.Refused(SubsystemResult.HardwareError)
                    : null;
            }

            reader.SetStatus(command.TargetId, new SubsystemStatus("NE", "0", "MANT", "NOOP"));

            return SubsystemReply.Done();
        };

        await using var pair = await SubsystemPair.OpenAsync(reader);

        var changed = await pair.Host.CommandAsync(SubsystemCommand.ChangeState("01", SubsystemCommand.Maintenance), token);
        var status = await pair.Host.CommandAsync(SubsystemCommand.GetStatus("01"), token);
        var reset = await pair.Host.CommandAsync(SubsystemCommand.Reset("01"), token);
        var diagnosed = await pair.Host.CommandAsync(SubsystemCommand.PerformDiagnostics("01"), token);
        var nobody = await pair.Host.CommandAsync(SubsystemCommand.Reset("09"), token);

        Assert.Equal("MANT", changed.Status.Operational);
        Assert.Equal("NE", status.Status.Maintenance);
        Assert.Equal("0", status.Status.Alarm);
        Assert.Equal("MANT", status.Status.Operational);
        Assert.Equal("NOOP", status.Status.Head);
        Assert.Equal(SubsystemResult.HardwareError, reset.Result);
        Assert.Empty(reset.Status.Values);
        Assert.Equal(SubsystemResult.CommunicationError, diagnosed.Result);
        Assert.Equal(SubsystemResult.CommunicationError, nobody.Result);
        Assert.Equal(["01 ChangeState(MT)", "01 Reset()", "01 PerformDiagnostics()"], asked);
    }

    [Fact(Timeout = 15_000)]
    public async Task Without_an_application_only_the_status_can_be_asked_for()
    {
        var token = TestContext.Current.CancellationToken;

        await using var pair = await SubsystemPair.OpenAsync(Reader());

        Assert.Equal(Idle, (await pair.Host.CommandAsync(SubsystemCommand.GetStatus("01"), token)).Status.Values);
        Assert.Equal(SubsystemResult.CommunicationError, (await pair.Host.CommandAsync(SubsystemCommand.Reset("01"), token)).Result);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_codes_condition_comes_with_its_identifier()
    {
        var token = TestContext.Current.CancellationToken;
        var reader = Reader();

        reader.SetCodeCondition("01", ["clear", "2"]);

        await using var pair = await SubsystemPair.OpenAsync(reader);

        var answer = await pair.Host.ReadCodeConditionAsync("01", token);

        Assert.Equal("FOUP-1", answer.Id);
        Assert.Equal(["clear", "2"], answer.Conditions);
        Assert.Equal(Idle, answer.Status.Values);
    }

    [Fact]
    public void A_status_that_was_not_sent_is_not_an_empty_one()
    {
        var status = new SubsystemStatus("NE", "1", string.Empty);

        Assert.Equal("1", status.Alarm);
        Assert.Equal(string.Empty, status.Operational);
        Assert.Null(status.Head);
        Assert.Null(SubsystemStatus.None.Maintenance);
        Assert.Equal("Normal", SubsystemReply.Done().ToString());
        Assert.Equal("Normal (NE, 1, )", SubsystemReply.Done(status).ToString());
    }

    [Fact]
    public void The_memory_says_what_it_does_not_have()
    {
        var reader = Reader();

        Assert.Throws<KeyNotFoundException>(() => reader.SetId("09", "X"));
        Assert.Throws<ArgumentException>(() => reader.AddTarget("01"));
        Assert.Throws<ArgumentException>("segment", () => reader.SetData("01", string.Empty, default));
        Assert.Null(reader.Id("09"));
        Assert.Null(reader.Data("01", "9"));
        Assert.Null(reader.Attribute("01", "Colour"));

        // What is handed out is a copy, so changing it changes nothing.
        reader.Data("01", "2")![0] = 0;
        Assert.Equal("ij"u8.ToArray(), reader.Data("01", "2"));
    }

    private static string[] Texts(IReadOnlyList<SecsItem> values) => [.. values.Select(static value => value.GetString())];

    private static SubsystemInMemoryService Reader()
    {
        var reader = new SubsystemInMemoryService().AddTarget("00", new SubsystemStatus("NE", "0", "IDLE", "")).AddTarget("01");

        reader.SetAttribute("01", "HeadID", "01");
        reader.SetAttribute("01", "DateInstalled", "20250101", isReadOnly: false);
        reader.SetId("01", "FOUP-1");
        reader.SetData("01", "1", "ABCDEFGH"u8.ToArray());
        reader.SetData("01", "2", "ij"u8.ToArray());

        return reader;
    }
}
