// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Presentation.Floor;
using Barbatos.SecsGemStudio.Presentation.Running;
using Barbatos.SecsGemStudio.Presentation.Samples;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Presentation.UnitTests;

/// <summary>The factory from above, with the project and a run behind it.</summary>
public sealed class FactoryTests
{
    private static readonly TimeSpan Picture = TimeSpan.FromMilliseconds(16);
    private static readonly Id<Link> Link = new("mes-etch-01");

    [Fact(Timeout = 15_000)]
    public Task TheSampleIsInSight() => Desk.SampleAsync(desk =>
    {
        desk.Floor.Resize(900, 400);

        Assert.Equal(["MES", "ETCH-01"], desk.Floor.Stations.Select(station => station.Name));
        Assert.Equal([LampState.Off, LampState.Off], desk.Floor.Stations.Select(station => station.Lamp));
        Assert.Equal((Link, RouteLook.Open), (desk.Floor.Routes.Single().Id, desk.Floor.Routes[0].Look));
        Assert.All(desk.Floor.Stations, station => Assert.True(desk.Floor.Camera.Sees(station.Area, FloorPlan.Height)));
        Assert.False(desk.Floor.IsMoving);
    });

    /// <summary>The real protocol, and what of it is on the floor when all has arrived.</summary>
    [Fact(Timeout = 30_000)]
    public Task ARunIsPlayed() => Desk.SampleAsync(async desk =>
    {
        desk.Run.StartCommand.Execute(null);
        await desk.FinishAsync();
        Assert.True(desk.Floor.IsMoving);

        List<string> seen = [];
        Play(desk.Floor, () => seen.AddRange(desk.Floor.Packets.Select(packet => packet.Text)));

        Assert.NotEmpty(seen);
        Assert.Equal([LampState.Ready, LampState.Ready], desk.Floor.Stations.Select(station => station.Lamp));
        Assert.Equal(["1 of 1 links", "on-line, remote"], desk.Floor.Stations.Select(station => station.LampText));
        Assert.Equal(RouteLook.Selected, desk.Floor.Routes[0].Look);

        // Looked at again, each message goes by itself and in its order.
        desk.Floor.ReplayCommand.Execute(null);
        Assert.Equal([LampState.Off, LampState.Off], desk.Floor.Stations.Select(station => station.Lamp));
        var frames = desk.Get<RunFeed>().Run!.Trace.Read().OfType<FrameSent>().Select(frame => frame.Sequence).ToList();
        List<long> again = [];
        Play(desk.Floor, () => again.AddRange(desk.Floor.Packets.Select(packet => packet.First.Sequence)));
        Assert.Equal(frames, again.Distinct());
        Assert.Equal(LampState.Ready, desk.Floor.Stations[1].Lamp);

        // Another project with the same names knows nothing of that run, and nothing of it is on its way there.
        desk.Floor.ReplayCommand.Execute(null);

        while (desk.Floor.Packets.Count == 0)
        {
            Assert.True(desk.Floor.IsMoving);
            desk.Floor.Advance(Picture);
        }

        var before = desk.Project.Project;
        desk.Session.New(LotStartSample.Make(desk.Texts));
        await Desk.UntilAsync(() => desk.Project.Project != before);
        Play(desk.Floor, () => Assert.Empty(desk.Floor.Packets));
        Assert.Equal([LampState.Off, LampState.Off], desk.Floor.Stations.Select(station => station.Lamp));
    });

    [Fact(Timeout = 15_000)]
    public Task ALampSaysHowAMachineIs() => Desk.ScriptedAsync(async (desk, runs) =>
    {
        var machine = new Id<Endpoint>("etch-01");
        desk.Run.StartCommand.Execute(null);
        await Desk.UntilAsync(() => desk.Run.IsRunning);
        Assert.Equal((LampState.Off, "not connected"), Lamp());

        await HappensAsync(stamp => new LinkChanged(stamp, Link, EndpointRole.Host, LinkState.Selected));
        Assert.Equal((LampState.Waiting, "connected, not communicating"), Lamp());

        await HappensAsync(stamp => new MachineChanged(stamp, machine, MachineState.Offline));
        Assert.Equal((LampState.Offline, "off-line"), Lamp());

        await HappensAsync(stamp => new MachineChanged(stamp, machine, MachineState.OnlineLocal));
        Assert.Equal((LampState.Local, "on-line, local"), Lamp());

        // An alarm goes before all else, until the last one is over.
        await HappensAsync(stamp => new AlarmChanged(stamp, machine, 1, true));
        await HappensAsync(stamp => new AlarmChanged(stamp, machine, 2, true));
        await HappensAsync(stamp => new AlarmChanged(stamp, machine, 1, false));
        Assert.Equal((LampState.Alarm, "alarm"), Lamp());
        await HappensAsync(stamp => new AlarmChanged(stamp, machine, 2, false));
        Assert.Equal(LampState.Local, Lamp().Lamp);

        await HappensAsync(stamp => new LinkChanged(stamp, Link, EndpointRole.Host, LinkState.NotConnected));
        Assert.Equal((LampState.Off, RouteLook.Broken), (Lamp().Lamp, desk.Floor.Routes[0].Look));
        Assert.Equal((LampState.Off, "0 of 1 links"), (desk.Floor.Stations[0].Lamp, desk.Floor.Stations[0].LampText));

        (LampState Lamp, string Text) Lamp() => (desk.Floor.Stations[1].Lamp, desk.Floor.Stations[1].LampText);

        async Task HappensAsync(Func<TraceStamp, TraceEvent> make)
        {
            var before = desk.Trace.Rows.Count;
            runs.Last!.Add(make);
            await Desk.UntilAsync(() => desk.Trace.Rows.Count > before);
            Play(desk.Floor, () => { });
        }
    });

    /// <summary>A message that never came is seen as well, or the picture of a test of T3 is one in which nothing happens.</summary>
    [Fact(Timeout = 15_000)]
    public Task WhatGoesWrongOnPurposeIsSeen() => Desk.ScriptedAsync(async (desk, runs) =>
    {
        desk.Run.StartCommand.Execute(null);
        await Desk.UntilAsync(() => desk.Run.IsRunning);
        var link = desk.Project.Project!.Links[0].Id;
        runs.Last!.Add(stamp => new FaultHappened(stamp, link, EndpointRole.Equipment, FaultKind.Lost, 2, 42));
        runs.Last!.Add(stamp => new FaultHappened(stamp, link, null, FaultKind.Cut));
        await Desk.UntilAsync(() => desk.Trace.Rows.Count == 2);

        Assert.True(desk.Floor.IsMoving);
        desk.Floor.Advance(TimeSpan.FromMilliseconds(10));
        Assert.Equal(2, desk.Floor.Strikes.Count);
        Assert.Equal(["S2F42 · not sent", "cable cut"], desk.Floor.Strikes.Select(desk.Floor.TextOf));

        // The answer that the machine did not send is near the machine.
        var (mes, etcher) = (desk.Floor.Stations[0].Area.Centre, desk.Floor.Stations[1].Area.Centre);
        var (answer, cut) = (desk.Floor.PlaceOf(desk.Floor.Strikes[0])!.Value, desk.Floor.PlaceOf(desk.Floor.Strikes[1])!.Value);
        Assert.True(answer.To(etcher) < answer.To(mes));
        Assert.True(mes.X < cut.X && cut.X < answer.X);

        for (var time = TimeSpan.Zero; time < Strike.Shown; time += TimeSpan.FromMilliseconds(50))
        {
            Assert.NotEmpty(desk.Floor.Strikes);
            Assert.True(desk.Floor.IsMoving);
            desk.Floor.Advance(TimeSpan.FromMilliseconds(50));
        }

        desk.Floor.Advance(TimeSpan.FromMilliseconds(50));
        Assert.Empty(desk.Floor.Strikes);
        Assert.False(desk.Floor.IsMoving);

        // It is a part of the run, so it is seen again with it, and begins again with it.
        desk.Floor.ReplayCommand.Execute(null);
        desk.Floor.Advance(TimeSpan.FromMilliseconds(10));
        Assert.NotEmpty(desk.Floor.Strikes);
        desk.Floor.ReplayCommand.Execute(null);
        Assert.Empty(desk.Floor.Strikes);
    });

    [Fact(Timeout = 15_000)]
    public Task WhatIsSelectedIsSeenEverywhere() => Desk.SampleAsync(desk =>
    {
        var floor = desk.Floor;
        floor.Resize(900, 400);

        floor.SelectAt(OnScreen(floor, floor.Stations[1].Area.Centre, 1));
        Assert.Equal(new SelectedEndpoint(new("etch-01")), desk.Selection.Current);
        Assert.Equal([false, true], floor.Stations.Select(station => station.IsSelected));
        Assert.True(desk.Tree.Endpoints[1].IsSelected);

        floor.SelectAt(OnScreen(floor, floor.Routes[0].Way.At(0.5), 0));
        Assert.Equal(new SelectedLink(Link), desk.Selection.Current);
        Assert.Equal((false, true), (floor.Stations[1].IsSelected, floor.Routes[0].IsSelected));

        // The machine that a step is about, although the step does not name it.
        desk.Selection.Select(new SelectedNodes(desk.Scenario.Id, [new("send")]));
        Assert.Equal([false, true], floor.Stations.Select(station => station.IsSelected));

        floor.SelectAt(new(1, 1));
        Assert.Null(desk.Selection.Current);
        Assert.DoesNotContain(floor.Stations, station => station.IsSelected);
    });

    [Fact(Timeout = 15_000)]
    public Task AMessageOnTheFloorIsALineOfTheTrace() => Desk.ScriptedAsync(async (desk, runs) =>
    {
        desk.Floor.Resize(900, 400);
        desk.Run.StartCommand.Execute(null);
        await Desk.UntilAsync(() => desk.Run.IsRunning);
        runs.Last!.Add(stamp => new LogWritten(stamp, "first"));
        runs.Last.Add(stamp => FloorTests.Frame(EndpointRole.Host, 2, 41) with { Stamp = stamp });
        await Desk.UntilAsync(() => desk.Trace.Rows.Count == 2);

        desk.Floor.Advance(Picture);
        desk.Floor.Advance(TimeSpan.FromMilliseconds(90));
        desk.Floor.SelectAt(OnScreen(desk.Floor, desk.Floor.PlaceOf(desk.Floor.Packets.Single())!.Value, 0.3));

        Assert.Equal("S2F41", desk.Trace.Selected?.Name);
        Assert.True(desk.Floor.Routes[0].IsSelected);
    });

    [Fact(Timeout = 15_000)]
    public Task AMachineIsPutSomewhereElse() => Desk.SampleAsync(desk =>
    {
        var floor = desk.Floor;
        var machine = floor.Stations[1];
        var before = machine.Placement;
        var way = floor.Routes[0].Way;

        // While somebody holds it, it is no change yet, and its link comes along.
        floor.Hold(machine, new(4.13, 6.9));
        Assert.Equal(new Placement(4, 7), machine.Placement);
        Assert.NotEqual(way.Points[^1], floor.Routes[0].Way.Points[^1]);
        Assert.False(desk.Shell.CanUndo);

        floor.Drop(stays: false);
        Assert.Equal((before, false), (machine.Placement, desk.Shell.CanUndo));
        Assert.Equal(way.Points, floor.Routes[0].Way.Points);

        floor.Hold(machine, new(4.13, 6.9));
        floor.Drop();
        Assert.Equal(new Placement(4, 7), desk.Project.Project!.FindEndpoint(machine.Id)!.Placement);

        desk.Shell.UndoCommand.Execute(null);
        Assert.Equal(before, floor.Stations[1].Placement);
        Assert.Equal(way.Points, floor.Routes[0].Way.Points);
    });

    [Fact(Timeout = 15_000)]
    public Task MachinesAreAddedAndPutInOrder() => Desk.SampleAsync(desk =>
    {
        for (var number = 0; number < 6; number++)
        {
            desk.Tree.AddMachineCommand.Execute(null);
        }

        Assert.Equal((8, 7), (desk.Floor.Stations.Count, desk.Floor.Routes.Count));
        Assert.All(desk.Floor.Stations, one => Assert.DoesNotContain(desk.Floor.Stations, other => other != one && one.Area.Meets(other.Area)));

        desk.Floor.ArrangeCommand.Execute(null);
        Assert.Equal("Undo: put the machines in rows", desk.Shell.UndoText);
        Assert.Equal(2, desk.Floor.Stations.Where(station => !station.IsHost).Select(station => station.Placement.Z).Distinct().Count());

        desk.Shell.NewCommand.Execute(null);
        desk.Dialogs.Answer = SaveAnswer.Discard;
        desk.Shell.NewCommand.Execute(null);
        Assert.Equal((1, 0), (desk.Floor.Stations.Count, desk.Floor.Routes.Count));
    });

    [Fact(Timeout = 15_000)]
    public Task TheCameraFliesAndStaysWhereItIsPut() => Desk.SampleAsync(desk =>
    {
        var floor = desk.Floor;
        floor.Resize(900, 400);
        var all = floor.Camera.Place;

        floor.FlyTo(floor.Stations[1]);
        Assert.True(floor.IsMoving);
        floor.Advance(Picture);
        Assert.True(floor.Camera.Place.Distance < all.Distance);
        Play(floor, () => { });
        Assert.Equal(floor.Stations[1].Area.Centre.X, floor.Camera.Place.X, 1e-9);

        // Another size of the window leaves it there. After "all" the picture is fitted again.
        var near = floor.Camera.Place;
        floor.Resize(700, 400);
        Assert.Equal(near, floor.Camera.Place);

        floor.ShowAllCommand.Execute(null);
        Play(floor, () => { });
        floor.Resize(300, 400);
        Assert.All(floor.Stations, station => Assert.True(floor.Camera.Sees(station.Area, FloorPlan.Height)));

        floor.Pan(50, 0);
        floor.Resize(900, 400);
        Assert.NotEqual(all, floor.Camera.Place);
    });

    [Fact(Timeout = 15_000)]
    public Task TheCameraFollowsAMessage() => Desk.ScriptedAsync(async (desk, runs) =>
    {
        var floor = desk.Floor;
        floor.Resize(900, 400);
        desk.Run.StartCommand.Execute(null);
        await Desk.UntilAsync(() => desk.Run.IsRunning);
        floor.Pan(5000, 0);
        Assert.False(floor.Camera.Sees(floor.Routes[0].Way.Area));

        await SendAsync();
        Assert.False(floor.Camera.Sees(floor.Routes[0].Way.Area));

        floor.IsFollowing = true;
        await SendAsync();
        Assert.True(floor.Camera.Sees(floor.Routes[0].Way.Area));

        async Task SendAsync()
        {
            var before = desk.Trace.Rows.Count;
            runs.Last!.Add(stamp => FloorTests.Frame(EndpointRole.Host, 1, 1) with { Stamp = stamp });
            await Desk.UntilAsync(() => desk.Trace.Rows.Count > before);
            Play(floor, () => { });
        }
    });

    [Fact(Timeout = 15_000)]
    public Task ALampSpeaksTheLanguage() => Desk.SampleAsync(desk =>
    {
        Assert.Equal("chưa kết nối", desk.Floor.Stations[1].LampText);
        desk.Texts.Culture = new("en-US");
        Assert.Equal("not connected", desk.Floor.Stations[1].LampText);
    }, "vi-VN");

    private static ScreenPoint OnScreen(FloorViewModel floor, FloorPoint point, double height) => floor.Camera.Project(point.X, height, point.Z);

    private static void Play(FloorViewModel floor, Action look)
    {
        for (var picture = 0; floor.IsMoving; picture++)
        {
            Assert.True(picture < 10_000, "It never comes to rest.");
            floor.Advance(Picture);
            look();
        }
    }
}
