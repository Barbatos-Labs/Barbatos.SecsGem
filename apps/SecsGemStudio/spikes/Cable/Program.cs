// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Diagnostics;
using System.Text;
using Barbatos.SecsGem;
using Barbatos.SecsGem.Gem;
using Barbatos.SecsGem.Hsms;

namespace Barbatos.SecsGemStudio.Spikes.Cable;

/// <summary>Phase 0, questions 1 and 2: a host and its machines in one process, and a trace taken at the cable.</summary>
/// <remarks>
/// <c>--machines 5 --branches 8 --speed 20</c>. <c>--wrong-node</c> reads the running node from one shared
/// field, which has to make the check of the nodes fail.
/// </remarks>
internal static class Program
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private static async Task<int> Main(string[] args)
    {
        var machines = Number(args, "--machines", 5);
        var branches = Number(args, "--branches", 8);
        var clock = new ScaledClock(Number(args, "--speed", 20));
        var trace = new Trace(clock);
        RunningNode.UseSharedField = args.Contains("--wrong-node");

        var checks = new Checks();
        var stations = Enumerable.Range(1, machines).Select(n => new Station($"EQP-{n:00}", clock, trace)).ToArray();
        var watch = Stopwatch.StartNew();

        try
        {
            foreach (var station in stations)
            {
                station.Start();
            }

            await Task.WhenAll(stations.Select(station => RunScenarioAsync(station, branches, "run1", checks)));
            await PullTheCableAsync(stations[0], stations.Skip(1), branches, checks, clock);
        }
        catch (Exception ex) when (ex is TimeoutException or SecsException or IOException)
        {
            checks.That(false, $"no step gave up: {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            foreach (var station in stations)
            {
                await station.DisposeAsync();
            }
        }

        var (simulated, real, frames) = (clock.Elapsed, watch.Elapsed, trace.Snapshot());
        CheckTrace(trace, checks, machines, branches);
        CheckPairingOfEqualNumbers(clock, checks);

        Print(frames.Where(frame => frame.Link == "EQP-01#1" && frame.IsData).Take(12), frames);
        Console.WriteLine($"{machines} machines, {frames.Count} frames, {simulated.TotalSeconds:F1} simulated s in {real.TotalSeconds:F1} s");

        return checks.Report();
    }

    /// <summary>One link from nothing to the event report, with branches running side by side on it.</summary>
    private static async Task RunScenarioAsync(Station station, int branches, string run, Checks checks)
    {
        await UntilAsync(() => station.HostLink.State == HsmsConnectionState.Selected, $"{station.Name} selected");

        await RunningNode.RunAsync($"{station.Name}/{run}/establish", async () =>
            checks.That(
                await station.Host.EstablishCommunicationsAsync() == GemCommunicationAcknowledgement.Accepted,
                $"{station.Name} {run}: S1F13 is accepted"));

        await UntilAsync(() => station.Machine.IsOnlineRemote && station.Machine.IsCommunicating, $"{station.Name} on-line");

        await RunningNode.RunAsync($"{station.Name}/{run}/reports", async () =>
        {
            await station.Host.EnableEventsAsync(false, []);
            await station.Host.DefineReportsAsync([]);
            var defined = await station.Host.DefineReportsAsync([(Station.Report, [Station.NodeVariable])]);
            var linked = await station.Host.LinkEventsAsync([(Station.StartedEvent, [Station.Report])]);
            var enabled = await station.Host.EnableEventsAsync(true, [Station.StartedEvent]);
            checks.That(
                (defined, linked, enabled) is (GemDefineReportAcknowledgement.Accepted, GemLinkReportAcknowledgement.Accepted, GemEnableEventAcknowledgement.Accepted),
                $"{station.Name} {run}: the report is defined, linked and enabled");
        });

        await Task.WhenAll(Enumerable.Range(1, branches).Select(n => Task.Run(() => RunBranchAsync(station, $"{station.Name}/{run}/b{n}", checks))));
    }

    /// <summary>START, the machine's own node that answers it with an event, and a loopback. Each says who sent it.</summary>
    private static async Task RunBranchAsync(Station station, string branch, Checks checks)
    {
        var commandNode = $"{branch}/start";
        var machineNode = $"{branch}/machine-started";
        var commanded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var reported = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        void OnCommand(string node) => _ = node == commandNode && commanded.TrySetResult();
        void OnReport(object? sender, GemEventReportEventArgs e)
            => _ = e.Reports is [{ Values: [var value] }] && value.GetString() == machineNode && reported.TrySetResult();

        station.CommandReceived += OnCommand;
        station.Host.EventReportReceived += OnReport;

        try
        {
            var machine = RunningNode.RunAsync(machineNode, async () =>
            {
                await commanded.Task.WaitAsync(Patience);
                await station.Machine.TriggerEventAsync(
                    Station.StartedEvent,
                    new Dictionary<uint, Func<SecsItem>> { [Station.NodeVariable] = () => SecsItem.A(machineNode) });
            });

            await RunningNode.RunAsync(commandNode, async () =>
            {
                var answer = await station.Host.SendHostCommandAsync("START", [("NODE", commandNode)]);
                checks.That(answer.Acknowledgement == GemHostCommandAcknowledgement.CompletionLater, $"{branch}: S2F42 says that it will be done");
            });

            await RunningNode.RunAsync($"{branch}/loopback", async () =>
                checks.That(await station.Host.LoopbackAsync(Encoding.ASCII.GetBytes($"{branch}/loopback")), $"{branch}: the loopback came back"));

            await machine;
            await reported.Task.WaitAsync(Patience);
            checks.That(true, $"{branch}: S6F11 arrived");
        }
        finally
        {
            station.CommandReceived -= OnCommand;
            station.Host.EventReportReceived -= OnReport;
        }
    }

    /// <summary>Pulls one cable with a request on it, and lets both ends find each other again.</summary>
    private static async Task PullTheCableAsync(
        Station station,
        IEnumerable<Station> others,
        int branches,
        Checks checks,
        ScaledClock clock)
    {
        var before = station.Cable.TimesPlugged;

        // The handler that START runs in pulls the cable, so S2F42 has nothing to travel on.
        void Pull(string node) => station.Cable.Cut();
        station.CommandReceived += Pull;

        try
        {
            await station.Host.SendHostCommandAsync("START", [("NODE", "nobody")]).AsTask().WaitAsync(Patience);
            checks.That(false, "a request on a cut cable fails");
        }
        catch (SecsException)
        {
            checks.That(true, "a request on a cut cable fails");
        }
        finally
        {
            station.CommandReceived -= Pull;
        }

        await UntilAsync(
            () => station.HostLink.State == HsmsConnectionState.NotConnected && station.MachineLink.State != HsmsConnectionState.Selected,
            "both ends notice");
        var cutAt = clock.Elapsed;

        // Longer than T5, so that the host knocks on a dead cable at least once.
        await Task.Delay(TimeSpan.FromSeconds(15), clock);
        checks.That(station.Cable.TimesPlugged == before, "nothing connects over a cut cable");
        checks.That(others.All(other => other.HostLink.State == HsmsConnectionState.Selected), "the other links stay up");

        station.Cable.Mend();
        await RunScenarioAsync(station, branches, "run2", checks);
        checks.That(station.Cable.TimesPlugged == before + 1, "one new link is made after the cable is back");
        Console.WriteLine($"cut at {cutAt.TotalSeconds:F1} s, everything done again at {clock.Elapsed.TotalSeconds:F1} s (simulated)");
    }

    /// <summary>Holds the trace against what the messages say of themselves.</summary>
    private static void CheckTrace(Trace trace, Checks checks, int machines, int branches)
    {
        var frames = trace.Snapshot();
        checks.That(trace.OddFlushes == 0, "every flush is one whole frame");

        var pairs = frames.Where(frame => frame.IsData && !frame.IsPrimary).ToDictionary(reply => reply, reply => Trace.PrimaryOf(reply, frames));
        var answers = pairs.Keys.ToLookup(reply => pairs[reply]);

        var told = 0;
        var wrongNodes = 0;
        var unanswered = 0;
        var wrongPairs = 0;

        foreach (var frame in frames.Where(frame => frame.IsPrimary))
        {
            // These three carry the node that sent them in their own body, put there by the scenario.
            var written = frame.Name is "S2F41" or "S6F11" or "S2F25" ? NodeInside(frame) : null;

            if (written is not null and not "nobody")
            {
                told++;
                wrongNodes += frame.Node == written ? 0 : 1;
            }

            unanswered += frame.Header.ReplyExpected && answers[frame].Count() != 1 && written != "nobody" ? 1 : 0;
        }

        foreach (var (reply, primary) in pairs)
        {
            var fits = primary is not null
                && (primary.Header.Stream, primary.Header.Function + 1) == (reply.Header.Stream, reply.Header.Function);

            // S2F26 gives back the bytes of its own S2F25, so a pair of two different loopbacks shows.
            if (fits && reply.Name == "S2F26")
            {
                fits = primary!.Bytes.AsSpan(14).SequenceEqual(reply.Bytes.AsSpan(14));
            }

            wrongPairs += fits ? 0 : 1;
        }

        checks.That(told == (machines + 1) * branches * 3, $"{told} messages say which node sent them, {(machines + 1) * branches * 3} expected");
        checks.That(wrongNodes == 0, $"the trace has the node that the message says ({wrongNodes} wrong)");
        checks.That(unanswered == 0, $"every primary has its one reply ({unanswered} without)");
        checks.That(wrongPairs == 0, $"every reply is with its own primary ({wrongPairs} wrong)");
        checks.That(frames.Where(frame => !frame.IsData).All(frame => frame.Node is null), "the link's own frames belong to no node");
    }

    /// <summary>Two ends and two cables that all count from one, which an equipment of somebody else's may do.</summary>
    /// <remarks>This library begins at a random number, so a run of its own never shows a pair that is wrong this way.</remarks>
    private static void CheckPairingOfEqualNumbers(ScaledClock clock, Checks checks)
    {
        var trace = new Trace(clock);
        Put(trace, "A#1", fromHost: true, function: 25);
        Put(trace, "B#1", fromHost: true, function: 25);
        Put(trace, "A#1", fromHost: false, function: 25);
        Put(trace, "A#1", fromHost: false, function: 26);
        Put(trace, "A#1", fromHost: true, function: 26);
        Put(trace, "B#1", fromHost: false, function: 26);

        var frames = trace.Snapshot();
        var found = frames.Skip(3).Select(reply => Trace.PrimaryOf(reply, frames)?.Sequence);
        checks.That(found.SequenceEqual([1, 3, 2]), $"equal system bytes are told apart by cable and direction ({string.Join(", ", found)})");

        static void Put(Trace trace, string link, bool fromHost, byte function)
        {
            var frame = new byte[4 + MessageHeader.Length];
            frame[3] = MessageHeader.Length;
            frame[6] = 2;
            frame[7] = function;
            frame[13] = 1;
            trace.Add(link, fromHost, node: null, frame);
        }
    }

    private static string? NodeInside(TracedFrame frame)
    {
        // Text is seven bits, so the ASCII of a node's name stands in the frame as it is written.
        var text = Encoding.ASCII.GetString(frame.Bytes);
        var start = text.IndexOf("EQP-", StringComparison.Ordinal);
        var end = start < 0 ? -1 : text.IndexOfAny(['/'], start);

        if (end < 0)
        {
            return text.Contains("nobody", StringComparison.Ordinal) ? "nobody" : null;
        }

        while (end < text.Length && (char.IsAsciiLetterOrDigit(text[end]) || text[end] is '/' or '-'))
        {
            end++;
        }

        return text[start..end];
    }

    private static void Print(IEnumerable<TracedFrame> shown, IReadOnlyList<TracedFrame> all)
    {
        foreach (var frame in shown)
        {
            var node = frame.Node ?? (Trace.PrimaryOf(frame, all) is { } primary ? $"answers #{primary.Sequence} {primary.Node}" : "-");
            var body = frame.Sml().ReplaceLineEndings(" ");
            Console.WriteLine($"#{frame.Sequence,-4} {frame.At.TotalSeconds,6:F2} {(frame.FromHost ? "H -> E" : "H <- E")} {frame.Name,-6} {node,-44} {(body.Length > 60 ? body[..60] + "..." : body)}");
        }
    }

    private static async Task UntilAsync(Func<bool> condition, string what)
    {
        var watch = Stopwatch.StartNew();

        while (!condition())
        {
            if (watch.Elapsed > Patience)
            {
                throw new TimeoutException(what);
            }

            await Task.Delay(5);
        }
    }

    private static int Number(string[] args, string name, int otherwise)
        => Array.IndexOf(args, name) is >= 0 and var at && int.Parse(args[at + 1]) is var value ? value : otherwise;

    private sealed class Checks
    {
        private readonly object _gate = new();
        private readonly List<(bool Holds, string What)> _all = [];

        public void That(bool holds, string what)
        {
            lock (_gate)
            {
                _all.Add((holds, what));
            }
        }

        public int Report()
        {
            var failed = _all.Where(check => !check.Holds).ToList();

            foreach (var (_, what) in failed)
            {
                Console.WriteLine($"FAILED: {what}");
            }

            Console.WriteLine(failed.Count == 0 ? $"OK, {_all.Count} checks" : $"{failed.Count} of {_all.Count} checks failed");
            return failed.Count == 0 ? 0 : 1;
        }
    }
}
