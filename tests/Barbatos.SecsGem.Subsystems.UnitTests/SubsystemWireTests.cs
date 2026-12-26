// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Catalog;

namespace Barbatos.SecsGem.Subsystems.UnitTests;

/// <summary>What each end does with a body the other should not have sent, or that somebody else's end would.</summary>
public sealed class SubsystemWireTests
{
    public static TheoryData<int, string, string> Unreadable => new()
    {
        { 1, "nothing", "" },
        { 1, "one entry", "01" },
        { 1, "attributes that are not a list", "01" },
        { 1, "an attribute that is a list", "01" },
        { 1, "an attribute that is a signed number", "01" },
        { 1, "a target that is a number", "" },
        { 3, "a pair of one", "01" },
        { 3, "a pair with no name", "01" },
        { 3, "not a list", "01" },
        { 5, "two entries", "01" },
        { 5, "a segment that is a number", "01" },
        { 5, "a length below nought", "01" },
        { 5, "a length above the largest", "01" },
        { 5, "two lengths", "01" },
        { 5, "a length that is text", "01" },
        { 7, "data that is binary", "01" },
        { 7, "three entries", "01" },
        { 9, "a list", "" },
        { 9, "nothing", "" },
        { 11, "an identifier that is a number", "01" },
        { 13, "parameters that are not a list", "01" },
        { 13, "a parameter that is a list", "01" },
        { 13, "a command that is a number", "01" },
        { 15, "a list", "" },
    };

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(Unreadable))]
    public async Task A_request_nobody_can_read_is_answered_CE_and_does_nothing(int function, string what, string target)
    {
        var service = new RecordingService();

        await using var pair = await SubsystemPair.OpenAsync(service);
        using var reply = await pair.SendAsync((byte)function, Body(function, what), TestContext.Current.CancellationToken);

        Assert.Equal((18, function + 1), (reply.S, reply.F));
        Assert.Equal(target, reply.Item![0].GetString());
        Assert.Equal("CE", reply.Item[1].GetString());
        Assert.True(SecsCatalog.TryGetMessage(18, (byte)(function + 1), out var row));
        Assert.Null(row!.FindMismatch(reply));
        Assert.Empty(service.Asked);
        Assert.Contains(pair.MachineLog.Entries, entry => entry.Message.Contains($"S18F{function} ", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task What_a_request_may_be_written_in_is_read()
    {
        var token = TestContext.Current.CancellationToken;
        var service = new RecordingService();

        await using var pair = await SubsystemPair.OpenAsync(service);

        (await pair.SendAsync(1, SecsItem.L(SecsItem.A("01 "), SecsItem.L(SecsItem.A("HeadID"), SecsItem.U1(7), SecsItem.U8(ulong.MaxValue))), token)).Dispose();
        (await pair.SendAsync(3, SecsItem.L(SecsItem.A("01"), SecsItem.L(SecsItem.L(SecsItem.U2(300), SecsItem.L(SecsItem.A("x"))))), token)).Dispose();
        (await pair.SendAsync(5, SecsItem.L(SecsItem.A("01"), SecsItem.A(""), SecsItem.U4()), token)).Dispose();
        (await pair.SendAsync(5, SecsItem.L(SecsItem.A("01"), SecsItem.A(""), SecsItem.A("")), token)).Dispose();
        (await pair.SendAsync(5, SecsItem.L(SecsItem.A("01"), SecsItem.A("1"), SecsItem.I8(uint.MaxValue)), token)).Dispose();
        (await pair.SendAsync(11, SecsItem.L(SecsItem.A("01"), SecsItem.B(0x46, 0xE9)), token)).Dispose();
        (await pair.SendAsync(13, SecsItem.L(SecsItem.A("01"), SecsItem.A("Reset"), SecsItem.L(SecsItem.U4(1), SecsItem.Boolean(true))), token)).Dispose();

        Assert.Equal(
            [
                "attributes 01 HeadID,7,18446744073709551615",
                "write 01 300",
                "data 01 '' ",
                "data 01 '' ",
                "data 01 '1' 4294967295",
                "id 01 Fé",
                "command 01 Reset U4,Boolean",
            ],
            service.Asked);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_write_that_wants_no_answer_is_still_done()
    {
        var token = TestContext.Current.CancellationToken;
        var service = new RecordingService();

        await using var pair = await SubsystemPair.OpenAsync(service);

        using var primary = new SecsMessage(18, 11, replyExpected: false) { Item = SecsItem.L(SecsItem.A("01"), SecsItem.A("X")) };

        await pair.HostLink.PostAsync(primary, token);
        await SubsystemPair.WaitUntilAsync(() => service.Asked.Count == 1, "the write");

        Assert.Single(pair.Witness.Seen);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_message_of_somebody_elses_is_left_alone()
    {
        var token = TestContext.Current.CancellationToken;

        await using var pair = await SubsystemPair.OpenAsync(new RecordingService(), alsoRoute: (18, 17));

        using var primary = new SecsMessage(18, 17, replyExpected: false);

        await pair.HostLink.PostAsync(primary, token);
        await SubsystemPair.WaitUntilAsync(() => pair.Strangers == 1, "the handler to have been given it");

        Assert.Contains(pair.MachineLog.Entries, static entry => entry.Message.Contains("does not answer it", StringComparison.Ordinal));
        Assert.Single(pair.Witness.Seen);
    }

    // ------------------------------------------------------------------ the host's end

    [Theory(Timeout = 15_000)]
    [InlineData("NO", SubsystemResult.Normal)]
    [InlineData("NO ", SubsystemResult.Normal)]
    [InlineData("EE", SubsystemResult.ExecutionError)]
    [InlineData("CE", SubsystemResult.CommunicationError)]
    [InlineData("HE", SubsystemResult.HardwareError)]
    [InlineData("TE", SubsystemResult.TagError)]
    public async Task Each_code_is_read_as_itself(string code, SubsystemResult result)
    {
        await using var pair = await SubsystemPair.OpenScriptedAsync(() => Acknowledge("01", code));

        Assert.Equal(result, (await pair.Host.WriteIdAsync("01", "X", TestContext.Current.CancellationToken)).Result);
    }

    [Fact]
    public void The_codes_are_the_items_own_table()
    {
        Assert.True(SecsCatalog.TryGetDataItem("SSACK", out var item));
        Assert.True(item!.AreCodesConfirmed);
        Assert.Equal(["NO", "EE", "CE", "HE", "TE"], item.Codes.Select(static code => code.Value));
        Assert.Equal(item.Codes.Count, Enum.GetValues<SubsystemResult>().Length);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("OK")]
    [InlineData("no")]
    [InlineData("")]
    public async Task A_code_there_is_none_of_throws_and_says_it(string code)
    {
        await using var pair = await SubsystemPair.OpenScriptedAsync(() => Acknowledge("01", code));

        var thrown = await Assert.ThrowsAsync<SecsException>(
            () => pair.Host.WriteIdAsync("01", "X", TestContext.Current.CancellationToken).AsTask());

        Assert.Contains($"\"{code}\"", thrown.Message, StringComparison.Ordinal);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_yes_from_another_target_throws_and_a_no_does_not()
    {
        var token = TestContext.Current.CancellationToken;
        var code = "NO";

        await using var pair = await SubsystemPair.OpenScriptedAsync(() => Acknowledge("02", code));

        await Assert.ThrowsAsync<SecsException>(() => pair.Host.WriteIdAsync("01", "X", token).AsTask());

        code = "CE";
        Assert.Equal(SubsystemResult.CommunicationError, (await pair.Host.WriteIdAsync("01", "X", token)).Result);
    }

    [Fact(Timeout = 15_000)]
    public async Task Attributes_without_a_status_are_read_and_have_none()
    {
        await using var pair = await SubsystemPair.OpenScriptedAsync(
            static () => SecsItem.L(SecsItem.A("01"), SecsItem.A("NO"), SecsItem.L(SecsItem.U4(5))));

        uint read = 0;
        var answer = await pair.Host.ReadAttributesAsync(
            "01", ["Cycles"], values => read = values[0].FirstValueOrDefault<uint>(), TestContext.Current.CancellationToken);

        Assert.Equal(5u, read);
        Assert.Empty(answer.Status.Values);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(1)]
    [InlineData(3)]
    public async Task Another_number_of_values_than_of_attributes_throws(int values)
    {
        var token = TestContext.Current.CancellationToken;

        await using var pair = await SubsystemPair.OpenScriptedAsync(() => SecsItem.L(
            SecsItem.A("01"), SecsItem.A("NO"), SecsItem.L([.. Enumerable.Range(0, values).Select(static _ => SecsItem.A("x"))]), SecsItem.L()));

        var isRead = false;

        await Assert.ThrowsAsync<SecsException>(() => pair.Host.ReadAttributesAsync("01", ["A", "B"], _ => isRead = true, token).AsTask());
        Assert.False(isRead);

        // Asked for every one, there is no number to hold it to.
        await pair.Host.ReadAttributesAsync("01", [], _ => isRead = true, token);
        Assert.True(isRead);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("nothing")]
    [InlineData("two entries")]
    [InlineData("a status that is not a list")]
    [InlineData("a status with a number in it")]
    [InlineData("a target that is a number")]
    [InlineData("a code that is a number")]
    public async Task A_reply_nobody_can_read_throws_whichever_it_is(string what)
    {
        var token = TestContext.Current.CancellationToken;

        SecsItem? Reply() => what switch
        {
            "nothing" => null,
            "two entries" => SecsItem.L(SecsItem.A("01"), SecsItem.A("CE")),
            _ => SecsItem.L(
                what == "a target that is a number" ? SecsItem.U1(1) : SecsItem.A("01"),
                what == "a code that is a number" ? SecsItem.U1(0) : SecsItem.A("CE"),
                what switch
                {
                    "a status that is not a list" => SecsItem.A("NE"),
                    "a status with a number in it" => SecsItem.L(SecsItem.A("NE"), SecsItem.U1(0)),
                    _ => SecsItem.L(),
                }),
        };

        await using var pair = await SubsystemPair.OpenScriptedAsync(Reply);

        await Assert.ThrowsAsync<SecsException>(() => pair.Host.WriteAttributesAsync("01", [], token).AsTask());
        await Assert.ThrowsAsync<SecsException>(() => pair.Host.WriteDataAsync(new() { TargetId = "01", Data = default }, token).AsTask());
        await Assert.ThrowsAsync<SecsException>(() => pair.Host.WriteIdAsync("01", "X", token).AsTask());
        await Assert.ThrowsAsync<SecsException>(() => pair.Host.CommandAsync(SubsystemCommand.Reset("01"), token).AsTask());

        // Three entries are the acknowledgement's and nobody else's.
        await Assert.ThrowsAsync<SecsException>(() => pair.Host.ReadDataAsync(new() { TargetId = "01" }, token).AsTask());
        await Assert.ThrowsAsync<SecsException>(() => pair.Host.ReadIdAsync("01", token).AsTask());
        await Assert.ThrowsAsync<SecsException>(() => pair.Host.ReadCodeConditionAsync("01", token).AsTask());
    }

    [Fact(Timeout = 15_000)]
    public async Task What_a_normal_answer_brings_has_to_be_readable_and_a_refusals_does_not()
    {
        var token = TestContext.Current.CancellationToken;
        var code = "NO";

        await using var four = await SubsystemPair.OpenScriptedAsync(
            () => SecsItem.L(SecsItem.A("01"), SecsItem.A(code), SecsItem.U4(7), SecsItem.L()));
        await using var five = await SubsystemPair.OpenScriptedAsync(
            () => SecsItem.L(SecsItem.A("01"), SecsItem.A(code), SecsItem.U4(7), SecsItem.L(), SecsItem.L()));

        await Assert.ThrowsAsync<SecsException>(() => four.Host.ReadIdAsync("01", token).AsTask());
        await Assert.ThrowsAsync<SecsException>(() => four.Host.ReadDataAsync(new() { TargetId = "01" }, token).AsTask());
        await Assert.ThrowsAsync<SecsException>(() => five.Host.ReadCodeConditionAsync("01", token).AsTask());

        code = "TE";
        Assert.Equal(SubsystemResult.TagError, (await four.Host.ReadIdAsync("01", token)).Result);
        Assert.Equal(SubsystemResult.TagError, (await four.Host.ReadDataAsync(new() { TargetId = "01" }, token)).Result);
        Assert.Equal(SubsystemResult.TagError, (await five.Host.ReadCodeConditionAsync("01", token)).Result);

        await Assert.ThrowsAsync<SecsException>(() => four.Host.ReadAttributesAsync("01", ["A"], static _ => { }, token).AsTask());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_condition_that_is_not_text_throws()
    {
        await using var pair = await SubsystemPair.OpenScriptedAsync(static () => SecsItem.L(
            SecsItem.A("01"), SecsItem.A("NO"), SecsItem.A("W1"), SecsItem.L(), SecsItem.L(SecsItem.U1(1))));

        await Assert.ThrowsAsync<SecsException>(
            () => pair.Host.ReadCodeConditionAsync("01", TestContext.Current.CancellationToken).AsTask());
    }

    [Theory(Timeout = 15_000)]
    [InlineData(null, SecsFormat.U2, 0)]
    [InlineData(65535u, SecsFormat.U2, 1)]
    [InlineData(65536u, SecsFormat.U4, 1)]
    public async Task A_length_is_sent_in_two_bytes_until_it_needs_four(uint? length, SecsFormat format, int count)
    {
        var token = TestContext.Current.CancellationToken;

        (SecsFormat, int) sent = default;

        await using var pair = await SubsystemPair.OpenScriptedAsync(request =>
        {
            sent = (request![2].Format, request[2].Count);

            return SecsItem.L(SecsItem.A("01"), SecsItem.A("NO"), SecsItem.A(""), SecsItem.L());
        });

        await pair.Host.ReadDataAsync(new() { TargetId = "01", Length = length }, token);

        Assert.Equal((format, count), sent);
    }

    private static SecsItem Acknowledge(string target, string code)
        => SecsItem.L(SecsItem.A(target), SecsItem.A(code), SecsItem.L());

    private static SecsItem? Body(int function, string what) => (function, what) switch
    {
        (_, "nothing") => null,
        (9 or 15, "a list") => SecsItem.L(SecsItem.A("01")),
        (1, "one entry") => SecsItem.L(SecsItem.A("01")),
        (1, "attributes that are not a list") => SecsItem.L(SecsItem.A("01"), SecsItem.A("HeadID")),
        (1, "an attribute that is a list") => SecsItem.L(SecsItem.A("01"), SecsItem.L(SecsItem.A("HeadID"), SecsItem.L())),
        (1, "an attribute that is a signed number") => SecsItem.L(SecsItem.A("01"), SecsItem.L(SecsItem.I4(1))),
        (1, "a target that is a number") => SecsItem.L(SecsItem.U1(1), SecsItem.L()),
        (3, "a pair of one") => SecsItem.L(SecsItem.A("01"), SecsItem.L(SecsItem.L(SecsItem.A("X")))),
        (3, "a pair with no name") => SecsItem.L(SecsItem.A("01"), SecsItem.L(SecsItem.L(SecsItem.L(), SecsItem.A("X")))),
        (3, "not a list") => SecsItem.L(SecsItem.A("01"), SecsItem.A("X")),
        (5, "two entries") => SecsItem.L(SecsItem.A("01"), SecsItem.A("1")),
        (5, "a segment that is a number") => SecsItem.L(SecsItem.A("01"), SecsItem.U1(1), SecsItem.U2()),
        (5, "a length below nought") => SecsItem.L(SecsItem.A("01"), SecsItem.A("1"), SecsItem.I2(-1)),
        (5, "a length above the largest") => SecsItem.L(SecsItem.A("01"), SecsItem.A("1"), SecsItem.U8(uint.MaxValue + 1ul)),
        (5, "two lengths") => SecsItem.L(SecsItem.A("01"), SecsItem.A("1"), SecsItem.U2(1, 2)),
        (5, "a length that is text") => SecsItem.L(SecsItem.A("01"), SecsItem.A("1"), SecsItem.A("4")),
        (7, "data that is binary") => SecsItem.L(SecsItem.A("01"), SecsItem.A("1"), SecsItem.U2(1), SecsItem.B(1)),
        (7, "three entries") => SecsItem.L(SecsItem.A("01"), SecsItem.A("1"), SecsItem.A("x")),
        (11, "an identifier that is a number") => SecsItem.L(SecsItem.A("01"), SecsItem.U4(1)),
        (13, "parameters that are not a list") => SecsItem.L(SecsItem.A("01"), SecsItem.A("Reset"), SecsItem.A("")),
        (13, "a parameter that is a list") => SecsItem.L(SecsItem.A("01"), SecsItem.A("Reset"), SecsItem.L(SecsItem.L())),
        (13, "a command that is a number") => SecsItem.L(SecsItem.A("01"), SecsItem.U1(1), SecsItem.L()),
        _ => throw new ArgumentOutOfRangeException(nameof(what), what, "No such body."),
    };
}
