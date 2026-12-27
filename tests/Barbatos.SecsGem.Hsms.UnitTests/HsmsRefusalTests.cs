// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Buffers.Binary;

namespace Barbatos.SecsGem.Hsms.UnitTests;

/// <summary>
/// What ends a wait besides an answer: function 0, a stream 9 report about the message, and a reply
/// that cannot be read.
/// </summary>
/// <remarks>
/// The clock here never moves. Every one of these waits used to end with T3 or, for function 0, with an
/// empty message that its caller took for a reply, so a test that finishes at all has found it ending
/// for the right reason.
/// </remarks>
public sealed class HsmsRefusalTests
{
    [Theory(Timeout = 15_000)]
    [InlineData((byte)7)]
    [InlineData((byte)1)]
    public async Task Function_0_is_an_abort_and_not_an_empty_reply(byte stream)
    {
        _ = TestContext.Current.CancellationToken;
        await using var asked = await AskedAsync();

        using var abort = new SecsMessage(stream, 0, replyExpected: false);
        await asked.Link.SendDataAsync(abort, asked.Sent.SystemBytes);

        var error = await Assert.ThrowsAsync<SecsRefusedException>(() => asked.Answer);
        Assert.Equal(SecsRefusal.Aborted, error.Refusal);
        Assert.Same(asked.Primary, error.SecsMessage);
        Assert.Contains("S7F5 was aborted", error.Message, StringComparison.Ordinal);
        Assert.Equal(0, asked.Link.Connection.OpenTransactions);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(1, SecsRefusal.UnrecognizedDeviceId)]
    [InlineData(3, SecsRefusal.UnrecognizedStream)]
    [InlineData(5, SecsRefusal.UnrecognizedFunction)]
    [InlineData(7, SecsRefusal.IllegalData)]
    [InlineData(11, SecsRefusal.DataTooLong)]
    public async Task A_report_about_the_message_ends_the_wait_and_still_reaches_its_handler(byte function, SecsRefusal expected)
    {
        _ = TestContext.Current.CancellationToken;
        var heard = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var asked = await AskedAsync(routes => routes.OnPrimary(9, function, (transaction, _) =>
        {
            heard.TrySetResult(transaction.Message.Item!.GetSpan<byte>().ToArray());
            return ValueTask.CompletedTask;
        }));

        await asked.ReportAsync(function, asked.Sent);

        var error = await Assert.ThrowsAsync<SecsRefusedException>(() => asked.Answer);
        Assert.Equal(expected, error.Refusal);
        Assert.Same(asked.Primary, error.SecsMessage);
        Assert.Contains($"S7F5 was refused: the far end reported S9F{function}", error.Message, StringComparison.Ordinal);
        Assert.Equal(Frames.HeaderBytes(asked.Sent), await heard.Task);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_report_about_anything_else_ends_nothing()
    {
        _ = TestContext.Current.CancellationToken;
        await using var asked = await AskedAsync();
        var sent = asked.Sent;

        // Another transaction, and the same number on another message: each end counts for itself, so
        // a report about a reply of ours can carry the id of a question of ours.
        await asked.ReportAsync(5, sent with { SystemBytes = sent.SystemBytes + 1 });
        await asked.ReportAsync(7, sent with { Function = 6 });
        await asked.ReportAsync(7, sent with { Stream = 1 });

        // S9F9 carries the header of something its sender sent. S9F13 and S9F0 carry none.
        await asked.ReportAsync(9, sent);
        using var conversation = S9Messages.ConversationTimeout("S7F6", "a program");
        await asked.Link.SendDataAsync(conversation, 0x7101);

        // Nine bytes, and ten that are not binary.
        var header = Frames.HeaderBytes(sent);
        using var shorter = new SecsMessage(9, 5, replyExpected: false) { Item = SecsItem.B(header[..9]) };
        await asked.Link.SendDataAsync(shorter, 0x7102);
        using var unsigned = new SecsMessage(9, 5, replyExpected: false) { Item = SecsItem.U1(header) };
        await asked.Link.SendDataAsync(unsigned, 0x7103);
        using var bare = new SecsMessage(9, 5, replyExpected: false);
        await asked.Link.SendDataAsync(bare, 0x7104);

        // Function 0 of a transaction nobody has open.
        using var abort = new SecsMessage(7, 0, replyExpected: false);
        await asked.Link.SendDataAsync(abort, sent.SystemBytes + 1);

        using var reply = new SecsMessage(7, 6, replyExpected: false) { Item = SecsItem.A("still open") };
        await asked.Link.SendDataAsync(reply, sent.SystemBytes);

        using var answer = await asked.Answer;
        Assert.Equal("still open", answer.Item!.GetString());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_report_may_be_followed_by_the_abort_it_goes_with()
    {
        _ = TestContext.Current.CancellationToken;
        await using var asked = await AskedAsync();

        // E30 lets an on-line machine send function 0 for this and nothing else: closing the
        // transaction of a message it has just reported.
        await asked.ReportAsync(7, asked.Sent);
        using var abort = new SecsMessage(7, 0, replyExpected: false);
        await asked.Link.SendDataAsync(abort, asked.Sent.SystemBytes);

        var error = await Assert.ThrowsAsync<SecsRefusedException>(() => asked.Answer);
        Assert.Equal(SecsRefusal.IllegalData, error.Refusal);

        // And the next question is asked and answered as ever.
        var next = asked.Link.Connection.SendAsync(asked.Primary, Frames.Token).AsTask();
        using var sent = await asked.Link.ReadAsync();
        Assert.Equal((7, 5), (sent.Header.Stream, sent.Header.Function));
        using var reply = new SecsMessage(7, 6, replyExpected: false) { Item = SecsItem.A("second") };
        await asked.Link.SendDataAsync(reply, sent.SystemBytes);
        using var answer = await next;
        Assert.Equal("second", answer.Item!.GetString());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_report_from_another_device_is_heard_and_not_reported()
    {
        _ = TestContext.Current.CancellationToken;
        var heard = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var asked = await AskedAsync(routes => routes
            .OnPrimary(9, 1, (_, _) =>
            {
                heard.TrySetResult();
                return ValueTask.CompletedTask;
            }));

        // The ends disagree about the device id, which is what S9F1 is for, so it comes under the
        // other one. Two of these libraries used to answer each other's for as long as the link held.
        await asked.ReportAsync(1, asked.Sent, deviceId: 99);

        var error = await Assert.ThrowsAsync<SecsRefusedException>(() => asked.Answer);
        Assert.Equal(SecsRefusal.UnrecognizedDeviceId, error.Refusal);
        await heard.Task;

        await asked.AssertNothingWasSentAsync();
    }

    [Fact(Timeout = 15_000)]
    public async Task A_reply_that_does_not_decode_ends_the_wait_and_is_reported()
    {
        _ = TestContext.Current.CancellationToken;
        await using var asked = await AskedAsync();
        var broken = asked.Sent with { Function = 6, ReplyExpected = false };

        await asked.Link.SendRawAsync(BrokenFrame(broken));

        var error = await Assert.ThrowsAsync<SecsDecodeException>(() => asked.Answer);
        Assert.Equal(Frames.HeaderBytes(broken), Frames.HeaderBytes(error.Header!.Value));

        using var report = await asked.Link.ReadAsync();
        Assert.Equal((9, 7), (report.Header.Stream, report.Header.Function));
        Assert.Equal(Frames.HeaderBytes(broken), Frames.ReportedHeader(report));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_question_that_does_not_decode_does_not_end_one_of_the_same_number()
    {
        _ = TestContext.Current.CancellationToken;
        await using var asked = await AskedAsync();

        await asked.Link.SendRawAsync(BrokenFrame(asked.Sent with { Function = 3 }));
        using var report = await asked.Link.ReadAsync();
        Assert.Equal((9, 7), (report.Header.Stream, report.Header.Function));

        using var reply = new SecsMessage(7, 6, replyExpected: false) { Item = SecsItem.A("still open") };
        await asked.Link.SendDataAsync(reply, asked.Sent.SystemBytes);
        using var answer = await asked.Answer;
        Assert.Equal("still open", answer.Item!.GetString());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_report_that_does_not_decode_is_not_reported()
    {
        _ = TestContext.Current.CancellationToken;
        await using var asked = await AskedAsync();

        await asked.Link.SendRawAsync(BrokenFrame(asked.Sent with { Stream = 9, Function = 7, ReplyExpected = false }));

        await asked.AssertNothingWasSentAsync();
    }

    [Theory]
    [InlineData(SecsRefusal.Aborted, "The message was aborted: the far end replied with function 0.")]
    [InlineData(SecsRefusal.UnrecognizedStream, "The message was refused: the far end reported S9F3 (UnrecognizedStream).")]
    public void A_refusal_of_no_message_in_particular_still_says_how(SecsRefusal refusal, string expected)
    {
        var error = new SecsRefusedException(refusal);

        Assert.Equal(expected, error.Message);
        Assert.Null(error.SecsMessage);
    }

    private static async Task<Question> AskedAsync(Action<SecsMessageRouterBuilder>? routes = null)
    {
        var link = TestLink.Start(
            active: true,
            routes: builder =>
            {
                builder.OnPrimary(1, 1, async (transaction, token) =>
                {
                    using var reply = new SecsMessage(1, 2, replyExpected: false);
                    await transaction.ReplyAsync(reply, token);
                });
                routes?.Invoke(builder);
            },
            configure: static options => options.LinkTestInterval = TimeSpan.Zero);

        await link.SelectAsync();

        var primary = new SecsMessage(7, 5) { Item = SecsItem.A("RECIPE-7") };
        var answer = link.Connection.SendAsync(primary, Frames.Token).AsTask();
        using var sent = await link.ReadAsync();

        return new Question(link, primary, answer, sent.Header);
    }

    /// <summary>A body announcing ten bytes and carrying none.</summary>
    private static byte[] BrokenFrame(MessageHeader header)
    {
        var frame = new byte[HsmsPipeDecoder.LengthPrefixSize + MessageHeader.Length + 2];
        BinaryPrimitives.WriteUInt32BigEndian(frame, MessageHeader.Length + 2);
        header.WriteTo(frame.AsSpan(HsmsPipeDecoder.LengthPrefixSize));
        frame[^2] = ((int)SecsFormat.Binary << 2) | 1;
        frame[^1] = 10;

        return frame;
    }

    /// <summary>One S7F5, sent and waiting.</summary>
    private sealed class Question(TestLink link, SecsMessage primary, Task<SecsMessage> answer, MessageHeader sent) : IAsyncDisposable
    {
        public TestLink Link => link;

        public SecsMessage Primary => primary;

        public Task<SecsMessage> Answer => answer;

        public MessageHeader Sent => sent;

        public async Task ReportAsync(byte function, MessageHeader about, ushort? deviceId = null)
        {
            using var report = new SecsMessage(9, function, replyExpected: false) { Item = SecsItem.B(Frames.HeaderBytes(about)) };
            await link.SendDataAsync(report, 0x7100, deviceId);
        }

        /// <summary>Asks S1F1 and finds its reply the very next frame out.</summary>
        public async Task AssertNothingWasSentAsync()
        {
            using var request = new SecsMessage(1, 1);
            await link.SendDataAsync(request, 0x7200);
            using var next = await link.ReadAsync();
            Assert.Equal((1, 2), (next.Header.Stream, next.Header.Function));
        }

        public async ValueTask DisposeAsync()
        {
            await link.DisposeAsync();

            // The link fails what is still open, and a test about something else has not awaited it.
            await answer.ContinueWith(static task => task.Exception, TaskScheduler.Default);
            primary.Dispose();
        }
    }
}
