// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using Barbatos.SecsGem;
using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.Simulation;
using Barbatos.SecsGemStudio.Tests;
using static Barbatos.SecsGemStudio.SecsGem.UnitTests.Floor;

namespace Barbatos.SecsGemStudio.SecsGem.UnitTests;

/// <summary>A link that leaves Studio, with somebody else at the other end of a real socket.</summary>
public sealed class OutsideTests
{
    private readonly Floor _floor = new();
    private readonly int _port = Stranger.FreePort();

    [Fact(Timeout = 30_000)]
    public async Task AHostOfStudioWorksWithAMachineOutside()
    {
        await using var etcher = Stranger.Etcher(_port);
        await Stranger.IsListeningAsync(_port, TestContext.Current.CancellationToken);
        _floor.Link = Floor.Patient;

        var run = Start(EndpointRole.Equipment, Connected(
            "s",
            [
                About("ask", "host.are-you-there"),
                About("define", "host.define-reports", Many("reports", Group(new Field("id", 1), Many("variables", 2001)))),
                About("link", "host.link-events", Many("events", Group(new Field("event", 101), Many("reports", 1)))),
                About("enable", "host.enable-events", new Field("enabled", true), Many("events", 101)),
                About("command", "host.send-command", new Field("command", "START")), About("wait", "host.wait-for-event", new Field("event", 101), new Field("seconds", 3600)),
            ],
            "connect.selected > ask.in",
            "ask.done > define.in",
            "define.done > link.in",
            "link.done > enable.in",
            "enable.done > command.in",
            "command.done > wait.in",
            "wait.received > done.in"));

        // The etcher has a clock of its own, and nothing here waits for the one of the test.
        await PassedAsync(run, TestContext.Current.CancellationToken);

        string[] asked = ["< S1F13 W", "> S1F14", "> S1F1 W", "< S1F2", "> S2F33 W", "< S2F34", "> S2F35 W", "< S2F36", "> S2F37 W", "< S2F38", "> S2F41 W"];
        Assert.Equal(asked, run.Messages()[..asked.Length]);

        // The etcher begins while it answers, so either may come first.
        Assert.Equal(["< S2F42", "< S6F11 W", "> S6F12"], run.Messages()[asked.Length..].Order(StringComparer.Ordinal));

        // What comes from outside is written down as what is sent here is: which question it answers, and what is in it.
        var frames = run.Trace.Read().OfType<FrameSent>().ToArray();
        var question = frames.Single(frame => frame.Name == "S1F1");
        var answer = frames.Single(frame => frame.Name == "S1F2");
        Assert.Equal((question.Sequence, null), (answer.Answers, answer.Node));
        Assert.Contains("OUTSIDE", _floor.Reader.ToSml(answer), StringComparison.Ordinal);
        Assert.All(frames, frame => Assert.Equal(1, frame.Connection));

        // Of the end outside is known what this end knows.
        Assert.Equal(
            [(EndpointRole.Host, LinkState.Selected), (EndpointRole.Equipment, LinkState.Selected)],
            run.Trace.Read().OfType<LinkChanged>().Where(change => change.State == LinkState.Selected).Select(change => (change.End, change.State)));
    }

    [Fact(Timeout = 30_000)]
    public async Task AMachineOfStudioWorksWithAnMesOutside()
    {
        await using var mes = Stranger.Mes(_port);
        using var arrived = new SemaphoreSlim(0);
        mes.Host.EventReportReceived += (_, e) =>
        {
            if (e.EventId == 101)
            {
                arrived.Release();
            }
        };

        var run = Start(EndpointRole.Host, Connected(
            "s",
            [
                About("on", "equipment.on-command", new Field("command", "START"), new Field("hcack", 4)), About("event", "equipment.trigger-event", new Field("event", 101)),
                About("expect", "check.expect-message", new Field("message", "S6F12"), new Field("from", "host"), new Field("seconds", 60)),
            ],
            "connect.selected > expect.in",
            "expect.received > done.in",
            "on.next > event.in"));

        await run.SeeAsync<MachineChanged>(change => change.State == MachineState.OnlineRemote, TestContext.Current.CancellationToken);
        await mes.Host.EnableEventsAsync(true, [101], TestContext.Current.CancellationToken);
        await mes.Host.SendCommandAsync("START", [], TestContext.Current.CancellationToken);

        await PassedAsync(run, TestContext.Current.CancellationToken);
        await arrived.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Contains("> S2F41 W", run.Messages());
        Assert.Contains("< S6F11 W", run.Messages());
    }

    [Fact(Timeout = 30_000)]
    public async Task BothEndsMayBeInStudioAndGoOverTcp()
    {
        _floor.Link = link => Floor.Patient(link) with { Transport = Tcp() };
        var run = Start(LotStart.Project.Scenarios[0]);
        await PassAsync(run);
        await PassedAsync(run, TestContext.Current.CancellationToken);

        var frames = run.Trace.Read().OfType<FrameSent>().ToArray();
        Assert.All(frames, frame => Assert.Equal(1, frame.Connection));

        // Each is seen once: where it is sent.
        Assert.Equal(frames.Length, frames.Select(frame => (frame.From, frame.Kind, HeaderOf(frame).SystemBytes)).Distinct().Count());
        Assert.Single(frames, frame => frame.Kind == FrameKind.SelectRequest);
    }

    [Fact(Timeout = 30_000)]
    public async Task WhoeverIsOutsideIsToldWhenTheRunIsOver()
    {
        using var peer = Peer.Listening(_port);
        var run = Start(EndpointRole.Equipment, Connected("s", [], "connect.selected > done.in"));
        await peer.AcceptAsync();
        await peer.SelectAsync();

        // This one leaves it to the host to open the conversation, so the host waits a moment and goes on.
        await run.SeeAsync<LinkChanged>(change => change is { End: EndpointRole.Host, State: LinkState.Selected }, TestContext.Current.CancellationToken);
        await PassAsync(run);
        await PassedAsync(run, TestContext.Current.CancellationToken);

        Assert.Equal(MessageType.SeparateRequest, (await peer.ReadAsync())?.MessageType);
        Assert.Null(await peer.ReadAsync());
        Assert.Equal(FrameKind.Separate, run.Trace.Read().OfType<FrameSent>().Last().Kind);
    }

    [Fact(Timeout = 30_000)]
    public async Task WhatComesInPiecesIsWrittenDownWhole()
    {
        using var peer = Peer.Listening(_port);

        var run = Start(EndpointRole.Equipment, Connected(
            "s",
            [About("expect", "check.expect-message", new Field("message", "S9F13"), new Field("from", "equipment"))],
            "connect.selected > expect.in",
            "expect.received > done.in"));

        await peer.AcceptAsync();
        await peer.SelectAsync();

        // One byte after the other, and then two at once. The pause is for them not to be put together on the way.
        foreach (var one in Peer.Frame(1, 13, 77, isQuestion: true, 1, 0))
        {
            await peer.SendAsync([one]);
            await Task.Delay(3, TestContext.Current.CancellationToken);
        }

        Assert.Equal((1, 14), await peer.ReadAsync() is { } answer ? (answer.Stream, answer.Function) : default);
        await peer.SendAsync([.. Peer.Frame(5, 1, 78, isQuestion: false, 1, 0), .. Peer.Frame(9, 13, 79, isQuestion: false)]);

        await PassedAsync(run, TestContext.Current.CancellationToken);
        Assert.Equal(["< S1F13 W", "> S1F14", "< S5F1", "< S9F13"], run.Messages());
        Assert.Equal(16, run.Trace.Read().OfType<FrameSent>().Single(frame => frame.Name == "S1F13").Bytes.Length);
    }

    [Fact(Timeout = 30_000)]
    public async Task WhoeverDoesNotSpeakHsmsIsNoConnection()
    {
        using var peer = Peer.Listening(_port);
        var run = Start(EndpointRole.Equipment, Connected("s", [], "connect.failed > done.in"));
        var allocated = GC.GetTotalAllocatedBytes();
        await peer.AcceptAsync();
        await peer.SendAsync("HTTP/1.1 400 Bad Request\r\n\r\n"u8.ToArray());

        await run.SeeAsync<LinkChanged>(change => change.State == LinkState.NotConnected, TestContext.Current.CancellationToken);
        await PassAsync(run);
        await PassedAsync(run, TestContext.Current.CancellationToken);
        Assert.DoesNotContain(run.Trace.Read().OfType<FrameSent>(), frame => frame.From == EndpointRole.Equipment);

        // Read as a length, the first four letters are more than a gigabyte, and nobody makes room for that.
        Assert.InRange(GC.GetTotalAllocatedBytes() - allocated, 0, 500_000_000);
    }

    [Fact(Timeout = 30_000)]
    public async Task AConnectionThatDoesNotComeSaysWhy()
    {
        // Nobody is at that port, and nobody calls.
        var active = Start(EndpointRole.Equipment, Connected("s", [], "connect.failed > done.in"));
        await PassAsync(active);
        await PassedAsync(active, TestContext.Current.CancellationToken);
        var why = Assert.Single(active.Trace.Read().OfType<IssueNoted>()).Issue;
        Assert.Equal((IssueKinds.NoConnection, "127.0.0.1", $"{_port}"), (why.Kind, Argument(why, "address"), Argument(why, "port")));
        Assert.NotEqual("nobody came.", Argument(why, "error"));

        var passive = Start(EndpointRole.Host, Connected("s", [], "connect.failed > done.in"));
        await PassAsync(passive);
        await PassedAsync(passive, TestContext.Current.CancellationToken);
        Assert.Equal("nobody came.", Argument(Assert.Single(passive.Trace.Read().OfType<IssueNoted>()).Issue, "error"));

        // And one who is there and says nothing.
        using var peer = Peer.Listening(_port);
        var silent = Start(EndpointRole.Equipment, Connected("s", [], "connect.failed > done.in"));
        await peer.AcceptAsync();
        await PassAsync(silent);
        await PassedAsync(silent, TestContext.Current.CancellationToken);
        Assert.Equal("somebody is there, and it came to no Select.", Argument(Assert.Single(silent.Trace.Read().OfType<IssueNoted>()).Issue, "error"));
    }

    /// <summary>A firewall says nothing at all, and neither does a computer that has too many waiting already.</summary>
    [Fact(Timeout = 30_000)]
    public async Task WhoeverCallsAndHearsNothingSaysSo()
    {
        using var busy = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        busy.Bind(new IPEndPoint(IPAddress.Loopback, _port));
        busy.Listen(0);
        var others = Enumerable.Range(0, 5).Select(_ => new Peer(_port)).ToArray();
        var calls = Array.ConvertAll(others, other => other.CallAsync());
        await calls[0];
        await Task.Delay(200, TestContext.Current.CancellationToken);

        var run = Start(EndpointRole.Equipment, Connected("s", [], "connect.failed > done.in"));
        await PassAsync(run);
        await PassedAsync(run, TestContext.Current.CancellationToken);
        var why = Argument(Assert.Single(run.Trace.Read().OfType<IssueNoted>()).Issue, "error");

        // Windows refuses after two seconds. That is most often too late to be the reason, and not always.
        if (OperatingSystem.IsWindows())
        {
            Assert.NotEqual("nobody came.", why);
        }
        else
        {
            Assert.Equal("nobody answered.", why);
        }

        Array.ForEach(others, other => other.Dispose());
        await Task.WhenAll(calls).ContinueWith(_ => { }, TaskScheduler.Default);
    }

    [Fact(Timeout = 30_000)]
    public async Task NobodyGetsInWhileTheCableIsOutOrTaken()
    {
        var run = Start(EndpointRole.Host, Connected(
            "s",
            [
                LotStart.Step("before", "flow.delay", new Field("seconds", 1)), About("bye", "link.disconnect", new Field("from", "equipment")),
                LotStart.Step("after", "flow.delay", new Field("seconds", 1)), About("again", "link.connect"),
            ],
            "connect.selected > before.in",
            "before.next > bye.in",
            "bye.next > after.in",
            "after.next > again.in",
            "again.selected > done.in"));

        await Stranger.IsListeningAsync(_port, TestContext.Current.CancellationToken);
        using var peer = new Peer(_port);
        await peer.CallAsync();
        await peer.SendAsync(Peer.Control(MessageType.SelectRequest, 1));
        Assert.Equal(MessageType.SelectResponse, (await peer.ReadAsync())?.MessageType);
        Assert.Equal((1, 13), await peer.ReadAsync() is { } opening ? (opening.Stream, opening.Function) : default);

        // One MES is all that a machine has. T3 is over before it answers S1F13, and the scenario goes on.
        await Assert.ThrowsAsync<SocketException>(RefusedAsync);
        await PassUntilAsync(run, "before");
        _floor.Time.Advance(TimeSpan.FromSeconds(1));

        while (await peer.ReadAsync() is { } last)
        {
            Assert.True(last.MessageType is MessageType.SeparateRequest or MessageType.DataMessage or MessageType.LinkTestRequest, $"{last.MessageType}");
        }

        await run.SeeWaitingAsync("after", TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<SocketException>(RefusedAsync);
        _floor.Time.Advance(TimeSpan.FromSeconds(1));

        // And then it is let in again, after T5.
        await run.SeeWaitingAsync("again", TestContext.Current.CancellationToken);
        await run.SettleAsync(TestContext.Current.CancellationToken);
        _floor.Time.Advance(TimeSpan.FromSeconds(10));
        await Stranger.IsListeningAsync(_port, TestContext.Current.CancellationToken);
        using var next = new Peer(_port);
        await next.CallAsync();
        await next.SendAsync(Peer.Control(MessageType.SelectRequest, 2));
        await PassAsync(run);
        await PassedAsync(run, TestContext.Current.CancellationToken);
        Assert.Equal(2, run.Trace.Read().OfType<FrameSent>().Max(frame => frame.Connection));

        async Task RefusedAsync()
        {
            using var other = new Peer(_port);
            await other.CallAsync();
        }
    }

    [Theory(Timeout = 30_000)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ACableToTheOutsideCanBeCut(bool isNoticed)
    {
        using var peer = Peer.Listening(_port);
        _floor.Link = Floor.Patient;

        var run = Start(EndpointRole.Equipment, Connected(
            "s",
            [
                About("cut", "fault.cut-cable", new Field("noticed", isNoticed)), LotStart.Step("fork", "flow.fork"),
                About("ask", "message.send", new Field("sml", "S2F25 .")), LotStart.Step("rest", "flow.delay", new Field("seconds", 1)),
                About("again", "link.connect"), LotStart.Step("then", "flow.delay", new Field("seconds", 1)),
            ],
            isNoticed
                ? ["connect.selected > cut.in", "cut.next > rest.in", "rest.next > done.in"]
                : ["connect.selected > cut.in", "cut.next > fork.in", "fork.branch-1 > ask.in", "fork.branch-2 > rest.in", "rest.next > again.in", "again.selected > then.in", "then.next > done.in"]));

        await peer.AcceptAsync();
        await peer.SelectAsync();
        await run.SeeAsync<LinkChanged>(change => change is { End: EndpointRole.Host, State: LinkState.Selected }, TestContext.Current.CancellationToken);
        await PassUntilAsync(run, "rest");
        Assert.Equal(FaultKind.Cut, Assert.Single(run.Trace.Read().OfType<FaultHappened>()).Fault);

        if (isNoticed)
        {
            Assert.Null(await peer.ReadAsync());
            await run.SeeAsync<LinkChanged>(change => change is { End: EndpointRole.Equipment, State: LinkState.NotConnected }, TestContext.Current.CancellationToken);
        }
        else
        {
            // Neither end hears of the other, and what they say is there when the cable is back.
            await run.SeeAsync<FrameSent>(frame => frame.Name == "S2F25", TestContext.Current.CancellationToken);
            await peer.SendAsync(Peer.Frame(1, 1, 90, isQuestion: true));
            var arriving = peer.ReadAsync();
            await run.SettleAsync(TestContext.Current.CancellationToken);
            Assert.False(arriving.IsCompleted);
            Assert.DoesNotContain("< S1F1 W", run.Messages());

            _floor.Time.Advance(TimeSpan.FromSeconds(1));
            Assert.Equal((2, 25), await arriving is { } late ? (late.Stream, late.Function) : default);
            Assert.Equal((1, 2), await peer.ReadAsync() is { } answer ? (answer.Stream, answer.Function) : default);
            await run.SeeWaitingAsync("then", TestContext.Current.CancellationToken);
            Assert.All(run.Trace.Read().OfType<FrameSent>(), frame => Assert.Equal(1, frame.Connection));
        }

        _floor.Time.Advance(TimeSpan.FromSeconds(1));
        await PassedAsync(run, TestContext.Current.CancellationToken);
    }

    [Fact(Timeout = 30_000)]
    public async Task AFaultStrikesWhatStudioSends()
    {
        using var peer = Peer.Listening(_port);
        _floor.Link = Floor.Patient;

        var run = Start(EndpointRole.Equipment, Connected(
            "s",
            [
                About("spoil", "fault.corrupt", new Field("message", "S2F25"), new Field("from", "host")), About("send", "message.send", new Field("sml", "S2F25 <B 1 2 3>.")),
                About("again", "message.send", new Field("sml", "S2F25 <B 1 2 3>.")),
            ],
            "connect.selected > spoil.in",
            "spoil.next > send.in",
            "send.next > again.in",
            "again.next > done.in"));

        await peer.AcceptAsync();
        await peer.SelectAsync();
        await run.SeeAsync<LinkChanged>(change => change is { End: EndpointRole.Host, State: LinkState.Selected }, TestContext.Current.CancellationToken);
        await PassAsync(run);
        await PassedAsync(run, TestContext.Current.CancellationToken);

        Assert.NotNull(await peer.ReadAsync());
        var spoiled = peer.Body;
        Assert.NotNull(await peer.ReadAsync());
        Assert.NotEqual(spoiled, peer.Body);
        Assert.Equal([0x21, 3, 1, 2, 3], peer.Body);
    }

    [Fact]
    public void NobodyLeavesStudioWhoWasNotAllowed()
    {
        _floor.Link = link => link with { Transport = Tcp() };
        var scenario = Connected("s", [], "connect.selected > done.in");
        var outer = LotStart.Draw("outer", [LotStart.Step("start", "flow.start"), LotStart.Step("in", "flow.scenario", new Field("scenario", "s"))], "start.next > in.in");
        var other = LotStart.Draw("other", [LotStart.Step("start", "flow.start")]);
        var project = _floor.Project(scenario, outer, other);

        Assert.Equal([IssueKinds.OutsideNotAllowed], Why(scenario, 1, mayLeave: false));
        Assert.Equal([IssueKinds.SpeedWithTcp, IssueKinds.OutsideNotAllowed], Why(outer, 2, mayLeave: false));
        Assert.Equal([IssueKinds.SpeedWithTcp], Why(outer, 2, mayLeave: true));
        Assert.Empty(Why(scenario, 1, mayLeave: true));
        Assert.Empty(Why(other, 2, mayLeave: false));

        IEnumerable<IssueKind> Why(Scenario what, double speed, bool mayLeave)
            => _floor.Engine.WhyNot(new RunRequest(project, what.Id) { Speed = speed, MayLeaveStudio = mayLeave }).Select(issue => issue.Kind);
    }

    private static string Argument(Issue issue, string name) => issue.Arguments.Single(argument => argument.Name == name).Value;

    private static MessageHeader HeaderOf(FrameSent frame) => MessageHeader.Parse(frame.Bytes.Span[4..]);

    private TcpTransport Tcp() => new() { Address = "127.0.0.1", Port = _port };

    /// <summary>Starts a scenario in which one of the two is outside.</summary>
    private ISimulationRun Start(EndpointRole outside, Scenario scenario)
    {
        var project = _floor.Project(scenario);

        return _floor.Engine.Start(new RunRequest(
            project with
            {
                Links = project.Links.Map(link => link with { Transport = Tcp() }),
                Endpoints = project.Endpoints.Map(endpoint => endpoint with { Drive = endpoint.Role == outside ? EndpointDrive.External : EndpointDrive.Simulated }),
            },
            scenario.Id) { MayLeaveStudio = true });
    }

    private ISimulationRun Start(Scenario scenario) => _floor.Engine.Start(new RunRequest(_floor.Project(scenario), scenario.Id) { MayLeaveStudio = true });

    private static async Task PassedAsync(ISimulationRun run, CancellationToken cancellationToken)
        => FloorTraces.Passed((await run.Completion.WaitAsync(cancellationToken), run));

    /// <summary>Lets time pass bit by bit until the run is over, for what begins while it passes.</summary>
    private async Task PassAsync(ISimulationRun run)
    {
        while (true)
        {
            await run.SettleAsync(TestContext.Current.CancellationToken);

            if (run.Completion.IsCompleted)
            {
                return;
            }

            _floor.Time.Advance(TimeSpan.FromSeconds(1));
        }
    }

    private async Task PassUntilAsync(ISimulationRun run, string node)
    {
        while (!run.Nodes().Contains(node))
        {
            await run.SettleAsync(TestContext.Current.CancellationToken);

            if (!run.Nodes().Contains(node))
            {
                _floor.Time.Advance(TimeSpan.FromSeconds(1));
            }
        }

        await run.SeeWaitingAsync(node, TestContext.Current.CancellationToken);
    }

    /// <summary>A socket and nothing else, to see and to send what no library would.</summary>
    private sealed class Peer(int port) : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, port);
        private Socket? _socket;

        public byte[] Body { get; private set; } = [];

        public static byte[] Frame(byte stream, byte function, int systemBytes, bool isQuestion, params byte[] body)
            => Bytes(new MessageHeader { SessionId = LotStart.Project.Links[0].Host.DeviceId, Stream = stream, Function = function, ReplyExpected = isQuestion, SystemBytes = systemBytes }, body);

        public static byte[] Control(MessageType type, int systemBytes) => Bytes(new MessageHeader { SessionId = 0xFFFF, MessageType = type, SystemBytes = systemBytes }, []);

        /// <summary>Makes one whom somebody can call. It is there before anybody does, because who is refused calls again after T5.</summary>
        public static Peer Listening(int port)
        {
            var peer = new Peer(port);
            peer._listener.Start();
            return peer;
        }

        public async Task AcceptAsync()
        {
            _socket = await _listener.AcceptSocketAsync(TestContext.Current.CancellationToken);
            _listener.Stop();
        }

        /// <summary>Calls somebody, once. Windows takes two seconds to say that nobody is there.</summary>
        public async Task CallAsync()
        {
            _socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            await _socket.ConnectAsync(new IPEndPoint(IPAddress.Loopback, port), TestContext.Current.CancellationToken);
        }

        public async Task SelectAsync()
        {
            var asked = await ReadAsync();
            Assert.Equal(MessageType.SelectRequest, asked?.MessageType);
            await SendAsync(Control(MessageType.SelectResponse, asked!.Value.SystemBytes));
        }

        public async Task SendAsync(byte[] bytes) => await _socket!.SendAsync(bytes.AsMemory(), TestContext.Current.CancellationToken);

        /// <summary>Reads the next frame, or finds that there are no more.</summary>
        public async Task<MessageHeader?> ReadAsync()
        {
            var length = new byte[4];

            if (!await FillAsync(length))
            {
                return null;
            }

            var frame = new byte[BinaryPrimitives.ReadInt32BigEndian(length)];
            Assert.True(await FillAsync(frame));
            Body = frame[MessageHeader.Length..];
            return MessageHeader.Parse(frame);
        }

        public void Dispose()
        {
            _socket?.Dispose();
            _listener.Dispose();
        }

        private static byte[] Bytes(MessageHeader header, byte[] body)
        {
            var frame = new byte[4 + MessageHeader.Length + body.Length];
            BinaryPrimitives.WriteInt32BigEndian(frame, MessageHeader.Length + body.Length);
            header.WriteTo(frame.AsSpan(4));
            body.CopyTo(frame, 4 + MessageHeader.Length);
            return frame;
        }

        private async Task<bool> FillAsync(byte[] buffer)
        {
            for (var count = 0; count < buffer.Length;)
            {
                var read = await _socket!.ReceiveAsync(buffer.AsMemory(count), TestContext.Current.CancellationToken);

                if (read == 0)
                {
                    return false;
                }

                count += read;
            }

            return true;
        }
    }
}
