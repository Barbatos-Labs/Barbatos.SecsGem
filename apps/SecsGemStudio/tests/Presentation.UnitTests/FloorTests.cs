// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Presentation.Floor;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Presentation.UnitTests;

/// <summary>What the floor is made of: ways, a camera and messages on their way.</summary>
public sealed class FloorTests
{
    private static readonly Id<Link> Link = new("mes-etch-01");

    [Fact]
    public void AMessageGoesAlongTheWay()
    {
        var route = new FloorRoute(new(0, 0), new(4, 0), new(4, 0), new(4, 6));

        Assert.Equal((3, 10.0), (route.Points.Count, route.Length));
        Assert.Equal([new(0, 0), new(4, 0), new(4, 1), new(4, 6), new(4, 6)], [route.At(-1), route.At(0.4), route.At(0.5), route.At(1), route.At(2)]);
        Assert.Equal(new FloorArea(0, 0, 4, 6), route.Area);
        Assert.Equal((0, 1, 5), (route.DistanceTo(new(4, 3)), route.DistanceTo(new(2, 1)), route.DistanceTo(new(8, 9))));
    }

    [Fact]
    public void AMachineBesideTheHostIsReachedStraight()
    {
        var project = Fab(new Placement(3, 0));
        var route = FloorPlan.Routes(project).Values.Single();

        Assert.Equal([new FloorPoint(-4.8, 0), new FloorPoint(2, 0)], route.Points);

        // Somebody in between, and it goes around them, into the front of the machine.
        project = project with { Endpoints = project.Endpoints.Add(Machine("other", new Placement(-1, 0))) };
        route = FloorPlan.Routes(project).Values.Single();
        Assert.Equal((5, new FloorPoint(3, 1)), (route.Points.Count, route.Points[^1]));
        Assert.All(route.Points.Zip(route.Points.Skip(1)), leg => Assert.True(leg.First.X == leg.Second.X || leg.First.Z == leg.Second.Z));
    }

    [Fact]
    public void AMachineOnTheOtherSideIsReachedFromThere()
        => Assert.Equal([new FloorPoint(-7.2, 0), new FloorPoint(-11, 0)], FloorPlan.Routes(Fab(new Placement(-12, 0))).Values.Single().Points);

    /// <summary>Fifty links, and nobody has to guess which is which.</summary>
    [Fact]
    public void NoTwoLinksLieOnEachOther()
    {
        var project = InOrder(50);
        var routes = FloorPlan.Routes(project);
        var legs = routes.SelectMany(route => route.Value.Points.Zip(route.Value.Points.Skip(1), (from, to) => (route.Key, From: from, To: to))).ToList();

        Assert.Equal(50, routes.Count);
        Assert.All(legs, one => Assert.DoesNotContain(legs, other => one.Key != other.Key && LieOnEachOther(one, other)));

        // And none of them goes through a machine.
        Assert.All(project.Endpoints, endpoint => Assert.DoesNotContain(legs, leg => FloorPlan.AreaOf(endpoint).Grown(-0.01).Meets(Area(leg.From, leg.To))));

        static bool LieOnEachOther((Id<Link>, FloorPoint From, FloorPoint To) one, (Id<Link>, FloorPoint From, FloorPoint To) other)
            => (one.From.X == one.To.X && other.From.X == other.To.X && one.From.X == other.From.X && Overlap(one.From.Z, one.To.Z, other.From.Z, other.To.Z))
                || (one.From.Z == one.To.Z && other.From.Z == other.To.Z && one.From.Z == other.From.Z && Overlap(one.From.X, one.To.X, other.From.X, other.To.X));

        static bool Overlap(double from, double to, double otherFrom, double otherTo)
            => Math.Max(Math.Min(from, to), Math.Min(otherFrom, otherTo)) < Math.Min(Math.Max(from, to), Math.Max(otherFrom, otherTo)) - 1e-9;

        static FloorArea Area(FloorPoint from, FloorPoint to)
            => new(Math.Min(from.X, to.X), Math.Min(from.Z, to.Z), Math.Max(from.X, to.X) + 1e-9, Math.Max(from.Z, to.Z) + 1e-9);
    }

    [Fact]
    public void InOrderNoTwoLinksCross()
    {
        var legs = FloorPlan.Routes(InOrder(50)).SelectMany(route => route.Value.Points.Zip(route.Value.Points.Skip(1), (from, to) => (route.Key, From: from, To: to))).ToList();

        foreach (var (key, from, to) in legs.Where(leg => leg.From.X == leg.To.X))
        {
            Assert.DoesNotContain(legs, other => other.Key != key && other.From.Z == other.To.Z
                && from.X > Math.Min(other.From.X, other.To.X) && from.X < Math.Max(other.From.X, other.To.X)
                && other.From.Z > Math.Min(from.Z, to.Z) && other.From.Z < Math.Max(from.Z, to.Z));
        }
    }

    [Fact]
    public void EverybodyInOrderHasRoom()
    {
        var project = InOrder(23);

        Assert.All(project.Endpoints, one => Assert.DoesNotContain(project.Endpoints, other => other != one && FloorPlan.AreaOf(one).Meets(FloorPlan.AreaOf(other))));

        // Once they are in order there is nothing left to do.
        Assert.Empty(FloorPlan.Arrange(project));
    }

    [Fact]
    public void AnotherMachineStandsWhereNobodyIs()
    {
        var project = Fab(new Placement(3, 0));

        for (var number = 0; number < 12; number++)
        {
            var place = FloorPlan.FreePlace(project);
            var machine = Machine($"new-{number}", place);
            Assert.DoesNotContain(project.Endpoints, other => FloorPlan.AreaOf(other).Meets(FloorPlan.AreaOf(machine)));
            project = project with { Endpoints = project.Endpoints.Add(machine) };
        }
    }

    [Theory]
    [InlineData(1200, 500, 45)]
    [InlineData(1200, 500, 70)]
    [InlineData(300, 900, 70)]
    [InlineData(800, 800, 89)]
    public void WhatTheCameraIsToShowIsInSight(double width, double height, double tilt)
    {
        var camera = new TopDownCamera { Width = width, Height = height, Tilt = tilt };
        var area = new FloorArea(-8, -3, 30, 22);
        camera.Go(camera.PlaceFor(area, 1.4));

        Assert.True(camera.Sees(area, 1.4));

        // And it is not farther away than it has to be.
        camera.Go(camera.Place with { Distance = camera.Place.Distance * 0.8 });
        Assert.False(camera.Sees(area, 1.4));
    }

    [Fact]
    public void APointOfTheScreenAndOneOfTheFloorAreTheSame()
    {
        var camera = Camera();
        var at = new ScreenPoint(700, 120);
        var floor = camera.FloorAt(at);
        var back = camera.Project(floor.X, 0, floor.Z);

        Assert.Equal((at.X, at.Y), (back.X, back.Y), Close);

        // Farther back is higher up, and so is what is higher.
        Assert.True(camera.Project(0, 0, -5).Y < camera.Project(0, 0, 5).Y);
        Assert.True(camera.Project(0, 1, 0).Y < camera.Project(0, 0, 0).Y);
        Assert.True(camera.Project(1, 0, 0).X > camera.Project(0, 0, 0).X);
    }

    [Fact]
    public void ThePointUnderThePointerStaysThere()
    {
        var camera = Camera();
        var at = new ScreenPoint(900, 80);
        var floor = camera.FloorAt(at);

        camera.Zoom(5, at);
        Assert.Equal((floor.X, floor.Z), (camera.FloorAt(at).X, camera.FloorAt(at).Z), Close);
        Assert.True(camera.Place.Distance < 30);

        camera.Pan(-40, 25);
        var moved = camera.FloorAt(new(at.X - 40, at.Y + 25));

        // By the middle of the picture. Farther back a pixel is a longer way.
        Assert.InRange(moved.To(floor), 0, 0.5);
    }

    [Fact]
    public void TheCameraStaysWhereItCanSee()
    {
        var camera = Camera();

        camera.Tilt = 200;
        Assert.Equal(TopDownCamera.HighestTilt, camera.Tilt);
        camera.Tilt = 0;
        Assert.Equal(TopDownCamera.LowestTilt, camera.Tilt);

        camera.Zoom(500, new(0, 0));
        Assert.Equal(TopDownCamera.Nearest, camera.Place.Distance);
        camera.Zoom(-500, new(0, 0));
        Assert.Equal(TopDownCamera.Farthest, camera.Place.Distance);
    }

    [Fact]
    public void ALineOfSightMeetsTheTopOfAMachine()
    {
        var camera = Camera();
        var area = FloorArea.Around(new(0, 0), 2, 2);

        // Its back edge at the top is seen over a floor that is behind the machine.
        var top = camera.Project(0, 1.4, -0.95);
        Assert.False(area.Holds(camera.FloorAt(top)));
        Assert.NotNull(TopDownCamera.DistanceTo(camera.Through(top), area, 1.4));
        Assert.Null(TopDownCamera.DistanceTo(camera.Through(camera.Project(1.2, 0, 0)), area, 1.4));
    }

    [Fact]
    public void AReplyGoesAfterItsRequestHasArrived()
    {
        var player = new PacketPlayer();
        Add(player, Frame(EndpointRole.Host, 2, 41), Frame(EndpointRole.Equipment, 2, 42));

        player.Advance(TimeSpan.Zero, Nothing);
        Assert.Equal(["S2F41"], player.Packets.Select(packet => packet.Text));

        player.Advance(PacketPlayer.Trip * 0.75, Nothing);
        Assert.Equal((0.75, 0.75), (player.Packets.Single().Part, player.Packets.Single().Place), (one, other) => Close(one, other));

        player.Advance(PacketPlayer.Trip * 0.25, Nothing);
        var reply = Assert.Single(player.Packets);
        Assert.Equal(("S2F42", 0.0, 1.0), (reply.Text, reply.Part, reply.Place));

        player.Advance(PacketPlayer.Trip, Nothing);
        Assert.False(player.IsMoving);
    }

    [Fact]
    public void TheSameWayTheyFollowEachOther()
    {
        var player = new PacketPlayer();
        Add(player, Frame(EndpointRole.Equipment, 6, 11), Frame(EndpointRole.Equipment, 5, 1));

        player.Advance(TimeSpan.Zero, Nothing);
        player.Advance(PacketPlayer.Gap / 2, Nothing);
        Assert.Single(player.Packets);
        player.Advance(PacketPlayer.Gap / 2, Nothing);
        Assert.Equal(["S6F11", "S5F1"], player.Packets.Select(packet => packet.Text));
    }

    [Fact]
    public void AStateIsShownWhenTheMessageBeforeItHasArrived()
    {
        var player = new PacketPlayer();
        List<TraceEvent> shown = [];
        var before = new LinkChanged(default, Link, EndpointRole.Host, LinkState.Connected);
        var after = new LinkChanged(default, Link, EndpointRole.Host, LinkState.Selected);
        Add(player, before, Frame(EndpointRole.Host, 1, 13), after);

        player.Advance(TimeSpan.Zero, shown.Add);
        Assert.Equal([before], shown);
        player.Advance(PacketPlayer.Trip * 0.9, shown.Add);
        Assert.Equal([before], shown);
        player.Advance(PacketPlayer.Trip * 0.1, shown.Add);
        Assert.Equal([before, after], shown);
    }

    [Fact]
    public void ManyAtOnceBecomeOne()
    {
        var player = new PacketPlayer();
        List<TraceEvent> shown = [];
        var state = new MachineChanged(default, new("etch-01"), MachineState.OnlineRemote);
        Add(player, [.. Enumerable.Range(0, 50).Select(_ => Frame(EndpointRole.Host, 1, 3)), state, Frame(EndpointRole.Equipment, 9, 7)]);

        player.Advance(TimeSpan.Zero, shown.Add);
        var packet = Assert.Single(player.Packets);
        Assert.Equal((51, "×51", PacketGroup.Error, false), (packet.Count, packet.Text, packet.Group, player.IsBehind));
        Assert.Empty(shown);

        player.Advance(PacketPlayer.Trip, shown.Add);
        Assert.Equal([state], shown);

        // Unless somebody wants to see each of them.
        player.TakesItsTime = true;
        Add(player, [.. Enumerable.Range(0, 50).Select(_ => Frame(EndpointRole.Host, 1, 3))]);
        player.Advance(TimeSpan.Zero, shown.Add);
        Assert.Equal("S1F3", Assert.Single(player.Packets).Text);
        Assert.True(player.IsBehind);
    }

    /// <summary>What is seen stays near what happens, and in a replay it does not have to.</summary>
    [Theory]
    [InlineData(false, PacketPlayer.Hurry)]
    [InlineData(true, 1)]
    public void TheyHurryWhenOthersWait(bool takesItsTime, double faster)
    {
        var player = new PacketPlayer { TakesItsTime = takesItsTime };
        Add(player, [.. Enumerable.Range(0, 20).Select(number => Frame(number % 2 == 0 ? EndpointRole.Host : EndpointRole.Equipment, 1, 3))]);

        player.Advance(TimeSpan.Zero, Nothing);
        player.Advance(PacketPlayer.Trip * 0.2, Nothing);
        Assert.Equal(0.2 * faster, player.Packets.Single().Part, 1e-6);
    }

    [Fact]
    public void NoMoreThanTheComputerCanDraw()
    {
        var player = new PacketPlayer { Most = 3 };

        foreach (var number in Enumerable.Range(0, 5))
        {
            player.Add(new($"link-{number}"), Frame(EndpointRole.Host, 1, 1));
        }

        player.Advance(TimeSpan.Zero, Nothing);
        Assert.Equal(3, player.Packets.Count);
        player.Advance(PacketPlayer.Trip, Nothing);
        Assert.Equal(2, player.Packets.Count);
    }

    /// <summary>Where there is room for few, each link has its turn, and the lamps of all of them are right.</summary>
    [Fact]
    public void NobodyWaitsForever()
    {
        var player = new PacketPlayer { Most = 2 };
        var links = Enumerable.Range(0, 5).Select(number => new Id<Link>($"link-{number}")).ToList();
        HashSet<Id<Link>> seen = [];

        for (var time = 0; time < 40; time++)
        {
            links.ForEach(link => player.Add(link, Frame(EndpointRole.Host, 1, 1) with { Link = link }));
            player.Advance(PacketPlayer.Trip / 2, Nothing);
            seen.UnionWith(player.Packets.Select(packet => packet.First.Link));
        }

        Assert.Equal(links, seen.Order());

        player = new PacketPlayer { Most = 0 };
        List<TraceEvent> shown = [];
        var state = new LinkChanged(default, Link, EndpointRole.Host, LinkState.Selected);
        Add(player, [state, .. Enumerable.Range(0, 50).Select(_ => Frame(EndpointRole.Host, 1, 3))]);
        player.Advance(TimeSpan.Zero, shown.Add);
        Assert.Equal([state], shown);
        Assert.False(player.IsMoving);
    }

    [Theory]
    [InlineData(1, 1, PacketGroup.Data)]
    [InlineData(1, 17, PacketGroup.Command)]
    [InlineData(2, 41, PacketGroup.Command)]
    [InlineData(2, 33, PacketGroup.Data)]
    [InlineData(5, 1, PacketGroup.Alarm)]
    [InlineData(6, 11, PacketGroup.Event)]
    [InlineData(9, 3, PacketGroup.Error)]
    [InlineData(2, 0, PacketGroup.Error)]
    public void AMessageHasTheColourOfWhatItIsAbout(byte stream, byte function, PacketGroup group)
        => Assert.Equal(group, Packet.GroupOf(Frame(EndpointRole.Host, stream, function)));

    [Fact]
    public void WhatIsNoMessageIsAboutTheConnection()
    {
        Assert.Equal(PacketGroup.Connection, Packet.GroupOf(Frame(EndpointRole.Host, 0, 0) with { Kind = FrameKind.SelectRequest }));
        Assert.Equal(PacketGroup.Error, Packet.GroupOf(Frame(EndpointRole.Host, 0, 0) with { Kind = FrameKind.Reject }));
    }

    /// <summary>What is written over one machine would lie on the next, and a line has a hundred messages a minute.</summary>
    [Theory]
    [InlineData(30, 11, 1, true, true)]
    [InlineData(30, 11, 1, false, true)]
    [InlineData(18, 11, 0, true, false)]
    [InlineData(18, 11, 0, false, true)]
    [InlineData(17.9, 11, 1, false, true)]
    [InlineData(17.9, 11, 1, true, false)]
    [InlineData(17.9, 11, 0, false, false)]
    [InlineData(17.9, 5, 1, true, true)]
    [InlineData(9, 9, 1, true, true)]
    [InlineData(8.9, 9, 1, true, false)]
    public void AMessageHasItsNameWhereItCanBeRead(double metre, byte stream, int kind, bool isLine, bool isSaid)
    {
        var player = new PacketPlayer();
        Add(player, [Frame(EndpointRole.Host, stream == 11 ? (byte)6 : stream, 11) with { Kind = kind == 0 ? FrameKind.LinktestRequest : FrameKind.Data }]);
        player.Advance(TimeSpan.FromMilliseconds(1), _ => { });
        Assert.Equal(isSaid, Readable.Says(Assert.Single(player.Packets), Readable.At(metre, 10), isLine));
    }

    /// <summary>A card with the words is about 130 pixels wide, and two machines of one row can stand closer.</summary>
    [Fact]
    public void WhatIsWrittenOverAMachineHasTheRoomUpToTheNext()
    {
        Assert.Equal(Legibility.Words, Readable.At(24, 5.5));
        Assert.Equal(Legibility.Names, Readable.At(23, 5.5));
        Assert.Equal(Legibility.Words, Readable.At(18, double.PositiveInfinity));
        Assert.Equal(Legibility.Names, Readable.At(17.9, double.PositiveInfinity));
        Assert.Equal(Legibility.Words, Readable.At(9, 5.5, isLookedAt: true));
        Assert.Equal(Legibility.Nothing, Readable.At(8.9, 5.5, isLookedAt: true));

        Assert.Equal(double.PositiveInfinity, FloorPlan.Between(Of()));
        Assert.Equal(double.PositiveInfinity, FloorPlan.Between(Of(new(0, 0), new(1, 2))));
        Assert.Equal(4.5, FloorPlan.Between(Of(new(0, 0), new(10, 1.5), new(14.5, 0), new(1, 9))));

        static SimulationProject Of(params Placement[] places) => Fab(default) with { Endpoints = [.. places.Select((place, number) => Machine($"eqp-{number}", place))], Links = [] };
    }

    internal static FrameSent Frame(EndpointRole from, byte stream, byte function)
        => new(default, Link, 1, from, FrameKind.Data, stream, function, false, null, default);

    private static TopDownCamera Camera()
    {
        var camera = new TopDownCamera { Width = 1200, Height = 500 };
        camera.Go(new(0, 0, 30));
        return camera;
    }

    private static void Add(PacketPlayer player, params ReadOnlySpan<TraceEvent> events)
    {
        foreach (var happened in events)
        {
            player.Add(Link, happened);
        }
    }

    private static void Nothing(TraceEvent happened)
    {
    }

    private static bool Close((double, double) one, (double, double) other)
        => Math.Abs(one.Item1 - other.Item1) < 1e-6 && Math.Abs(one.Item2 - other.Item2) < 1e-6;

    private static SimulationProject InOrder(int machines)
    {
        var host = new Endpoint { Id = new("mes"), Name = "MES", Role = EndpointRole.Host };
        var project = new SimulationProject
        {
            Id = Guid.NewGuid(),
            Name = "Fab",
            Endpoints = [host, .. Enumerable.Range(1, machines).Select(number => Machine($"eqp-{number:00}", default))],
            Links = [.. Enumerable.Range(1, machines).Select(number => LinkTo($"eqp-{number:00}"))],
        };

        return FloorPlan.Arrange(project).Aggregate(project, (all, moved) => all with { Endpoints = [.. all.Endpoints.Select(one => one.Id == moved.Id ? moved : one)] });
    }

    private static SimulationProject Fab(Placement machine) => new()
    {
        Id = Guid.NewGuid(),
        Name = "Fab",
        Endpoints = [new Endpoint { Id = new("mes"), Name = "MES", Role = EndpointRole.Host, Placement = new(-6, 0) }, Machine("etch-01", machine)],
        Links = [LinkTo("etch-01")],
    };

    private static Endpoint Machine(string id, Placement placement) => new() { Id = new(id), Name = id, Role = EndpointRole.Equipment, Placement = placement };

    private static Link LinkTo(string machine) => new()
    {
        Id = new($"mes-{machine}"),
        Host = new LinkEnd { Endpoint = new("mes"), DeviceId = 1, Mode = ConnectionMode.Active },
        Equipment = new LinkEnd { Endpoint = new(machine), DeviceId = 1, Mode = ConnectionMode.Passive },
    };
}
