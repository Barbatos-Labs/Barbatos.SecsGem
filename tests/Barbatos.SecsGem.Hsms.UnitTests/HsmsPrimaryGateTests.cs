// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Buffers.Binary;

namespace Barbatos.SecsGem.Hsms.UnitTests;

/// <summary>
/// A connection that lets only some primaries across, the way off-line equipment does.
/// </summary>
/// <remarks>The clock never moves, so nothing here ends because somebody stopped waiting.</remarks>
public sealed class HsmsPrimaryGateTests
{
    [Fact(Timeout = 15_000)]
    public async Task A_primary_that_may_not_arrive_is_aborted_and_never_reaches_its_handler()
    {
        _ = TestContext.Current.CancellationToken;
        var gate = new Gate();
        await using var shut = await StartAsync(gate);
        var sent = Asked(7, 5, 0x7001, shut);

        await shut.Link.SendDataAsync(new SecsMessage(7, 5) { Item = SecsItem.A("RECIPE-7") }, sent.SystemBytes);

        using var abort = await shut.Link.ReadAsync();
        Assert.Equal((7, 0), (abort.Header.Stream, abort.Header.Function));
        Assert.Equal(sent.SystemBytes, abort.Header.SystemBytes);
        Assert.False(abort.Header.ReplyExpected);
        Assert.Null(abort.Data?.Item);

        // The same question in the other state, so that the gate is what decided it.
        gate.Open = true;
        await shut.Link.SendDataAsync(new SecsMessage(7, 5) { Item = SecsItem.A("RECIPE-7") }, 0x7002);
        using var answer = await shut.Link.ReadAsync();
        Assert.Equal((7, 6), (answer.Header.Stream, answer.Header.Function));
        Assert.Equal([(7, 5)], shut.Handled);
    }

    [Fact(Timeout = 15_000)]
    public async Task What_the_gate_names_still_arrives()
    {
        _ = TestContext.Current.CancellationToken;
        await using var shut = await StartAsync(new Gate());

        await shut.AssertNothingWasSentAsync();
    }

    [Fact(Timeout = 15_000)]
    public async Task One_that_wants_no_reply_is_dropped_without_one()
    {
        _ = TestContext.Current.CancellationToken;
        await using var shut = await StartAsync(new Gate());

        await shut.Link.SendDataAsync(new SecsMessage(7, 5, replyExpected: false), 0x7001);

        // And one that nobody handles, which is found out somewhere else.
        await shut.Link.SendDataAsync(new SecsMessage(3, 1, replyExpected: false), 0x7002);

        await shut.AssertNothingWasSentAsync();
        Assert.Empty(shut.Handled);
    }

    [Fact(Timeout = 15_000)]
    public async Task One_that_nobody_handles_is_aborted_rather_than_reported()
    {
        _ = TestContext.Current.CancellationToken;
        var gate = new Gate();
        await using var shut = await StartAsync(gate);

        // An unknown stream, and an unknown function of a known one.
        foreach (var (stream, function) in new[] { ((byte)3, (byte)1), ((byte)7, (byte)19) })
        {
            await shut.Link.SendDataAsync(new SecsMessage(stream, function), 0x7001);
            using var abort = await shut.Link.ReadAsync();
            Assert.Equal((stream, 0), (abort.Header.Stream, abort.Header.Function));
        }

        gate.Open = true;
        await shut.Link.SendDataAsync(new SecsMessage(3, 1), 0x7002);
        using var report = await shut.Link.ReadAsync();
        Assert.Equal((9, 3), (report.Header.Stream, report.Header.Function));
    }

    [Fact(Timeout = 15_000)]
    public async Task One_that_does_not_decode_is_aborted_rather_than_reported()
    {
        _ = TestContext.Current.CancellationToken;
        var gate = new Gate();
        await using var shut = await StartAsync(gate);

        await shut.Link.SendRawAsync(BrokenFrame(Asked(7, 5, 0x7001, shut)));
        using var abort = await shut.Link.ReadAsync();
        Assert.Equal((7, 0, 0x7001), (abort.Header.Stream, abort.Header.Function, abort.Header.SystemBytes));

        // One that would have been let through is reported as it is with no gate at all.
        await shut.Link.SendRawAsync(BrokenFrame(Asked(1, 13, 0x7002, shut)));
        using var report = await shut.Link.ReadAsync();
        Assert.Equal((9, 7), (report.Header.Stream, report.Header.Function));
    }

    [Fact(Timeout = 15_000)]
    public async Task The_gate_is_asked_when_a_message_has_its_turn()
    {
        _ = TestContext.Current.CancellationToken;
        var gate = new Gate { Open = true };
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var shut = await StartAsync(gate, routes => routes.OnPrimary(1, 15, async (transaction, token) =>
        {
            entered.TrySetResult();
            await release.Task;
            gate.Open = false;
            await transaction.ReplyAsync(new SecsMessage(1, 16, replyExpected: false), token);
        }));

        // Both arrive on-line. The first of them says off-line.
        await shut.Link.SendDataAsync(new SecsMessage(1, 15), 0x7001);
        await entered.Task;
        await shut.Link.SendDataAsync(new SecsMessage(7, 5), 0x7002);

        // Answered in the order things arrive, so the question has arrived.
        await shut.Link.SendAsync(HsmsMessage.Control(MessageType.LinkTestRequest, 0x7003));
        using var alive = await shut.Link.ReadAsync();
        Assert.Equal(MessageType.LinkTestResponse, alive.Header.MessageType);
        release.SetResult();

        using var first = await shut.Link.ReadAsync();
        Assert.Equal((1, 16), (first.Header.Stream, first.Header.Function));
        using var second = await shut.Link.ReadAsync();
        Assert.Equal((7, 0), (second.Header.Stream, second.Header.Function));
        Assert.Empty(shut.Handled);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_error_report_is_heard_through_a_shut_gate()
    {
        _ = TestContext.Current.CancellationToken;
        var heard = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var shut = await StartAsync(new Gate(), routes => routes.OnPrimary(9, 5, (_, _) =>
        {
            heard.TrySetResult();
            return ValueTask.CompletedTask;
        }));

        await shut.Link.SendDataAsync(S9Messages.UnrecognizedFunction(Asked(7, 5, 1, shut)), 0x7001);
        await heard.Task;

        // And sent.
        await shut.Link.Connection.PostAsync(S9Messages.UnrecognizedFunction(Asked(7, 5, 1, shut)), Frames.Token);
        using var report = await shut.Link.ReadAsync();
        Assert.Equal((9, 5), (report.Header.Stream, report.Header.Function));
    }

    [Fact(Timeout = 15_000)]
    public async Task What_may_not_leave_throws_and_puts_nothing_on_the_link()
    {
        _ = TestContext.Current.CancellationToken;
        var gate = new Gate();
        await using var shut = await StartAsync(gate);
        using var asking = new SecsMessage(6, 11) { Item = SecsItem.L() };
        using var telling = new SecsMessage(6, 11, replyExpected: false) { Item = SecsItem.L() };

        var error = await Assert.ThrowsAsync<SecsException>(async () => await shut.Link.Connection.SendAsync(asking, Frames.Token));
        Assert.Contains("S6F11", error.Message, StringComparison.Ordinal);
        Assert.Contains("was not sent", error.Message, StringComparison.Ordinal);
        Assert.Same(asking, error.SecsMessage);
        Assert.Equal(0, shut.Link.Connection.OpenTransactions);

        await Assert.ThrowsAsync<SecsException>(async () => await shut.Link.Connection.PostAsync(telling, Frames.Token));
        await shut.AssertNothingWasSentAsync();

        // S1F13 is what the gate names, in this direction as well.
        await shut.Link.Connection.PostAsync(new SecsMessage(1, 13, replyExpected: false), Frames.Token);
        using var named = await shut.Link.ReadAsync();
        Assert.Equal((1, 13), (named.Header.Stream, named.Header.Function));

        gate.Open = true;
        await shut.Link.Connection.PostAsync(telling, Frames.Token);
        using var sent = await shut.Link.ReadAsync();
        Assert.Equal((6, 11), (sent.Header.Stream, sent.Header.Function));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_connection_with_no_gate_lets_everything_across()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = await StartAsync(new Gate());
        Assert.NotNull(link.Link.Connection.PrimaryGate);

        link.Link.Connection.PrimaryGate = null;

        await link.Link.SendDataAsync(new SecsMessage(7, 5), 0x7001);
        using var answer = await link.Link.ReadAsync();
        Assert.Equal((7, 6), (answer.Header.Stream, answer.Header.Function));
    }

    private static MessageHeader Asked(byte stream, byte function, int systemBytes, Shut shut) => new()
    {
        SessionId = shut.Link.Options.DeviceId,
        Stream = stream,
        Function = function,
        ReplyExpected = true,
        MessageType = MessageType.DataMessage,
        SystemBytes = systemBytes,
    };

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

    private static async Task<Shut> StartAsync(Gate gate, Action<SecsMessageRouterBuilder>? routes = null)
    {
        List<(byte Stream, byte Function)> handled = [];
        var link = TestLink.Start(
            active: false,
            routes: builder =>
            {
                builder
                    .OnPrimary(1, 13, static (transaction, token)
                        => transaction.ReplyAsync(new SecsMessage(1, 14, replyExpected: false), token))
                    .OnPrimary(7, 5, async (transaction, token) =>
                    {
                        handled.Add((transaction.S, transaction.F));

                        if (transaction.ReplyExpected)
                        {
                            await transaction.ReplyAsync(new SecsMessage(7, 6, replyExpected: false), token);
                        }
                    });
                routes?.Invoke(builder);
            },
            configure: static options => options.LinkTestInterval = TimeSpan.Zero);

        link.Connection.PrimaryGate = gate;
        await link.SelectAsync();

        return new Shut(link, handled);
    }

    /// <summary>Lets S1F13 across and, unless it is open, nothing else.</summary>
    private sealed class Gate : ISecsPrimaryGate
    {
        private volatile bool _open;

        public bool Open
        {
            get => _open;
            set => _open = value;
        }

        public bool MayArrive(byte stream, byte function) => Open || (stream, function) is (1, 13);

        public bool MayLeave(SecsMessage primary) => Open || primary is { S: 1, F: 13 };
    }

    private sealed class Shut(TestLink link, List<(byte Stream, byte Function)> handled) : IAsyncDisposable
    {
        public TestLink Link => link;

        public List<(byte Stream, byte Function)> Handled => handled;

        /// <summary>Asks S1F13 and finds its reply the very next frame out.</summary>
        public async Task AssertNothingWasSentAsync()
        {
            await link.SendDataAsync(new SecsMessage(1, 13), 0x7200);
            using var next = await link.ReadAsync();
            Assert.Equal((1, 14), (next.Header.Stream, next.Header.Function));
        }

        public ValueTask DisposeAsync() => link.DisposeAsync();
    }
}
