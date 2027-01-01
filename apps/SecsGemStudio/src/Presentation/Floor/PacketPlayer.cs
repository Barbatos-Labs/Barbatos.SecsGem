// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Presentation.Floor;

/// <summary>What a message is about, which is the colour that it has. A later one goes before an earlier one.</summary>
public enum PacketGroup
{
    /// <summary>Select, Linktest and the like.</summary>
    Connection,

    /// <summary>Values that somebody asked for, and all the rest.</summary>
    Data,

    /// <summary>What the host wants the machine to do.</summary>
    Command,

    /// <summary>What the machine reports by itself.</summary>
    Event,

    /// <summary>An alarm.</summary>
    Alarm,

    /// <summary>Stream 9, a function 0, or a Reject.</summary>
    Error,
}

/// <summary>A message on its way over the floor, or many of them in one.</summary>
public sealed class Packet
{
    internal Packet(IReadOnlyList<TraceEvent> carried)
    {
        Carried = carried;
        First = carried.OfType<FrameSent>().First();
        Count = carried.Count(happened => happened is FrameSent);
        Group = carried.OfType<FrameSent>().Max(GroupOf);
    }

    /// <summary>Gets the message, or the first of them.</summary>
    public FrameSent First { get; }

    /// <summary>Gets how many they are.</summary>
    public int Count { get; }

    /// <summary>Gets what it is about: of many, the one that somebody has to know of.</summary>
    public PacketGroup Group { get; }

    /// <summary>Gets what is written beside it: "S2F41", or "×37".</summary>
    public string Text => Count == 1 ? First.Name : $"×{Count}";

    /// <summary>Gets how much of its way is behind it, from nought to one.</summary>
    public double Part { get; internal set; }

    /// <summary>Gets where it is on the way from the host to the machine, from nought to one.</summary>
    public double Place => First.From == EndpointRole.Host ? Part : 1 - Part;

    /// <summary>Gets all that it stands for, in order.</summary>
    internal IReadOnlyList<TraceEvent> Carried { get; }

    /// <summary>Says what a message is about.</summary>
    public static PacketGroup GroupOf(FrameSent frame) => frame switch
    {
        { Kind: FrameKind.Reject } => PacketGroup.Error,
        { Kind: not FrameKind.Data } => PacketGroup.Connection,
        { Stream: 9 } or { Function: 0 } => PacketGroup.Error,
        { Stream: 5 } => PacketGroup.Alarm,
        { Stream: 6 } => PacketGroup.Event,
        { Stream: 1, Function: 15 or 16 or 17 or 18 } => PacketGroup.Command,
        { Stream: 2, Function: 21 or 22 or 41 or 42 or 49 or 50 } => PacketGroup.Command,
        _ => PacketGroup.Data,
    };
}

/// <summary>Plays a trace at the pace of the eye.</summary>
/// <remarks>
/// A request and its reply are over in less time than one picture takes. So the messages of a link go one after the
/// other here, each long enough to be seen, and what a state became is shown when the messages before it have arrived.
/// The engine does not wait for any of it.
/// </remarks>
public sealed class PacketPlayer
{
    /// <summary>How long a message is on its way.</summary>
    public static readonly TimeSpan Trip = TimeSpan.FromMilliseconds(600);

    /// <summary>How long after another one a message begins that goes the same way.</summary>
    public static readonly TimeSpan Gap = TimeSpan.FromMilliseconds(150);

    /// <summary>How many messages wait on a link before they are put together.</summary>
    public const int MostWaiting = 40;

    /// <summary>How much faster the messages of a link go when others wait behind them.</summary>
    public const double Hurry = 3;

    // An answer and what became of it are no crowd. With this many more behind it a message goes twice as fast.
    private const int Usual = 2;
    private const double Impatience = 8;

    private readonly Dictionary<Id<Link>, Lane> _lanes = [];
    private readonly List<Packet> _packets = [];

    /// <summary>Gets or sets how many are on their way at the most, on all links together.</summary>
    public int Most { get; set; } = 128;

    /// <summary>Gets or sets a value indicating whether every message goes by itself, however long that takes.</summary>
    public bool TakesItsTime { get; set; }

    /// <summary>Gets or sets for how long a message waits at the most before all that wait with it are put together, or null for as long as it takes.</summary>
    /// <remarks>Of a scenario somebody wants to see each message. Of a line that goes on and on they want to see how it is now.</remarks>
    public TimeSpan? Patience { get; set; }

    /// <summary>Gets those that are on their way.</summary>
    public IReadOnlyList<Packet> Packets => _packets;

    /// <summary>Gets a value indicating whether something has still to begin.</summary>
    public bool IsBehind => _lanes.Values.Any(lane => lane.Waiting.Count > 0);

    /// <summary>Gets a value indicating whether there is anything to play.</summary>
    public bool IsMoving => _packets.Count > 0 || IsBehind;

    /// <summary>Takes something that happened on a link, or on the machine at its end.</summary>
    public void Add(Id<Link> link, TraceEvent happened)
    {
        if (!_lanes.TryGetValue(link, out var lane))
        {
            _lanes.Add(link, lane = new Lane());
        }

        lane.Waiting.Enqueue(happened);
    }

    /// <summary>Lets nothing else begin on a link for a while, because something is to be seen at the end of it.</summary>
    public void Hold(Id<Link> link, TimeSpan time)
    {
        if (_lanes.TryGetValue(link, out var lane))
        {
            lane.Held = time;
        }
    }

    /// <summary>Lets what waits wait no longer: nobody has looked for a while, and it has become too much.</summary>
    /// <param name="most">How much may wait on a link.</param>
    /// <param name="shown">Told of each thing that is no message.</param>
    public void Shorten(int most, Action<TraceEvent> shown)
    {
        ArgumentNullException.ThrowIfNull(shown);

        foreach (var lane in _lanes.Values.Where(lane => lane.Waiting.Count > most))
        {
            Show(lane.Waiting, shown);
            lane.Waiting.Clear();
        }
    }

    /// <summary>Forgets everything.</summary>
    public void Clear()
    {
        _lanes.Clear();
        _packets.Clear();
    }

    /// <summary>Lets time pass.</summary>
    /// <param name="by">How much.</param>
    /// <param name="shown">Told of each thing that is no message, when its turn has come.</param>
    public void Advance(TimeSpan by, Action<TraceEvent> shown)
    {
        ArgumentNullException.ThrowIfNull(shown);

        foreach (var lane in _lanes.Values)
        {
            // A little faster with each that waits, so that what is seen stays near what happens. Three times as fast is
            // what an eye can still follow.
            var time = by * (TakesItsTime ? 1 : Math.Clamp(1 + ((lane.Waiting.Count - Usual) / Impatience), 1, Hurry));
            lane.SinceLast += time;
            lane.Held -= by;
            lane.Behind = lane.Waiting.Count == 0 ? TimeSpan.Zero : lane.Behind + by;

            foreach (var packet in lane.OnTheirWay)
            {
                packet.Part += time / Trip;
            }

            while (lane.OnTheirWay.TryPeek(out var first) && first.Part >= 1)
            {
                lane.OnTheirWay.Dequeue();
                _packets.Remove(first);
                Show(first.Carried, shown);
            }
        }

        // Who has waited longest is the first. Otherwise some would never have room where there is little.
        foreach (var lane in _lanes.Values.OrderByDescending(lane => lane.SinceLast))
        {
            Begin(lane, shown);
        }
    }

    private static void Show(IEnumerable<TraceEvent> events, Action<TraceEvent> shown)
    {
        foreach (var happened in events.Where(happened => happened is not FrameSent))
        {
            shown(happened);
        }
    }

    private void Begin(Lane lane, Action<TraceEvent> shown)
    {
        if (!TakesItsTime && IsTooMuch(lane))
        {
            // Those that go the same way follow each other without a break, so nobody else begins until these are there.
            if (lane.OnTheirWay.Count > 0)
            {
                return;
            }

            List<TraceEvent> all = [.. lane.Waiting];
            lane.Waiting.Clear();

            // With no room for even one, the lamps still show what is.
            if (_packets.Count < Most)
            {
                Send(lane, all);
            }
            else
            {
                Show(all, shown);
            }

            return;
        }

        while (lane.Held <= TimeSpan.Zero && lane.Waiting.TryPeek(out var next))
        {
            if (next is FrameSent frame)
            {
                // What goes the other way is an answer to what is on its way, or has nothing to do with it. Nobody can
                // tell which from looking, so it waits.
                var isClear = lane.OnTheirWay.All(other => other.First.From == frame.From) && (lane.OnTheirWay.Count == 0 || lane.SinceLast >= Gap);

                if (isClear && _packets.Count < Most)
                {
                    Send(lane, [lane.Waiting.Dequeue()]);
                }

                return;
            }

            if (lane.OnTheirWay.Count > 0)
            {
                return;
            }

            shown(lane.Waiting.Dequeue());
        }
    }

    private bool IsTooMuch(Lane lane)
    {
        var frames = lane.Waiting.Count(happened => happened is FrameSent);
        return frames > MostWaiting || (frames > 1 && lane.Behind > Patience);
    }

    private void Send(Lane lane, IReadOnlyList<TraceEvent> carried)
    {
        var packet = new Packet(carried);
        lane.OnTheirWay.Enqueue(packet);
        lane.SinceLast = TimeSpan.Zero;
        _packets.Add(packet);
    }

    private sealed class Lane
    {
        public Queue<TraceEvent> Waiting { get; } = [];

        public Queue<Packet> OnTheirWay { get; } = [];

        public TimeSpan SinceLast { get; set; }

        /// <summary>Gets or sets for how long nothing begins here. It is over at nought.</summary>
        public TimeSpan Held { get; set; }

        /// <summary>Gets or sets for how long something has waited without a break.</summary>
        public TimeSpan Behind { get; set; }
    }
}
