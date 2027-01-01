// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;

namespace Barbatos.SecsGemStudio.Presentation.Floor;

/// <summary>Where everybody stands, and how the links go between them.</summary>
public static class FloorPlan
{
    /// <summary>How wide and how deep a machine is.</summary>
    public const double MachineSize = 2;

    /// <summary>How wide a host is.</summary>
    public const double HostWidth = 2.4;

    /// <summary>How deep a host is.</summary>
    public const double HostDepth = 3;

    /// <summary>How high the highest of them is, without its lamp.</summary>
    public const double Height = 1.4;

    /// <summary>What a place is rounded to when somebody lets go of a machine.</summary>
    public const double Grid = 0.5;

    private const int MachinesInARow = 5;
    private const double Column = 3.5;
    private const double Row = 5;

    // Between two links that go side by side, and between a machine and the first of them.
    private const double Lane = 0.14;
    private const double Aisle = 0.55;

    // Between the host and the first machine of a row, all of its links go to their rows.
    private const double Shaft = 2.2;

    /// <summary>Gives the part of the floor that somebody stands on.</summary>
    public static FloorArea AreaOf(Endpoint endpoint) => AreaOf(endpoint, endpoint.Placement);

    /// <summary>Gives the part of the floor that somebody would stand on somewhere else.</summary>
    public static FloorArea AreaOf(Endpoint endpoint, Placement placement) => endpoint.Role == EndpointRole.Host
        ? FloorArea.Around(new(placement.X, placement.Z), HostWidth, HostDepth)
        : FloorArea.Around(new(placement.X, placement.Z), MachineSize, MachineSize);

    /// <summary>Gives the part of the floor that all of them are on.</summary>
    public static FloorArea AreaOf(SimulationProject project) => project.Endpoints.Count == 0
        ? FloorArea.Around(default, 10, 8)
        : project.Endpoints.Select(AreaOf).Aggregate((one, other) => one.With(other));

    /// <summary>Tells how far the two machines of a row are apart that stand closest, from middle to middle.</summary>
    /// <returns>As far as somebody likes, if no row has two.</returns>
    public static double Between(SimulationProject project)
    {
        var machines = project.Endpoints.Where(endpoint => endpoint.Role == EndpointRole.Equipment).Select(endpoint => endpoint.Placement).ToList();
        var closest = double.PositiveInfinity;

        foreach (var (number, one) in machines.Index())
        {
            foreach (var other in machines.Skip(number + 1).Where(other => Math.Abs(other.Z - one.Z) < MachineSize))
            {
                closest = Math.Min(closest, Math.Abs(other.X - one.X));
            }
        }

        return closest;
    }

    /// <summary>Finds the ways of all links.</summary>
    /// <remarks>
    /// Out of the side of the host, along the aisle in front of the machine and into it from there. Each has a lane of
    /// its own, so that two of them never lie on each other. With nothing in between it goes straight.
    /// </remarks>
    public static IReadOnlyDictionary<Id<Link>, FloorRoute> Routes(SimulationProject project)
    {
        var routes = new Dictionary<Id<Link>, FloorRoute>();

        foreach (var ofHost in project.Links.GroupBy(link => link.Host.Endpoint))
        {
            if (project.FindEndpoint(ofHost.Key) is not { } host)
            {
                continue;
            }

            var ends = ofHost
                .Select(link => (Link: link, Machine: project.FindEndpoint(link.Equipment.Endpoint)!))
                .Where(end => end.Machine is not null)
                .OrderBy(end => end.Machine.Placement.Z).ThenBy(end => end.Machine.Placement.X)
                .ToList();

            var from = AreaOf(host);
            var spread = Math.Min(Lane, HostDepth * 0.8 / ends.Count);
            var inRow = new Dictionary<double, int>();

            for (var number = 0; number < ends.Count; number++)
            {
                var (link, machine) = ends[number];
                var to = AreaOf(machine);
                var isRight = machine.Placement.X >= host.Placement.X;
                var start = new FloorPoint(isRight ? from.Right : from.Left, from.Centre.Z + ((number - ((ends.Count - 1) / 2.0)) * spread));
                var lane = inRow[machine.Placement.Z] = inRow.GetValueOrDefault(machine.Placement.Z, -1) + 1;

                // Who goes to the front turns off first at the bottom, and who goes to the back at the top. So they do not cross.
                var turn = AisleOf(to, lane) > start.Z ? ends.Count - 1 - number : number;
                routes[link.Id] = Straight(project, host, machine, start, isRight)
                    ?? Around(start, to, (isRight ? 1 : -1) * (Aisle + (turn * Math.Min(Lane, Shaft / ends.Count))), lane);
            }
        }

        return routes;
    }

    /// <summary>Finds a place where nobody stands yet, for another machine.</summary>
    public static Placement FreePlace(SimulationProject project)
    {
        var taken = project.Endpoints.Select(endpoint => AreaOf(endpoint).Grown(Grid)).ToList();
        var host = project.Endpoints.Find(endpoint => endpoint.Role == EndpointRole.Host)?.Placement ?? new Placement(-6, 0);

        for (var number = 0; ; number++)
        {
            var place = PlaceOf(host, number);

            if (!taken.Any(FloorArea.Around(new(place.X, place.Z), MachineSize, MachineSize).Meets))
            {
                return place;
            }
        }
    }

    /// <summary>Puts everybody in order: the hosts on the left, and the machines in rows beside the host they talk to.</summary>
    /// <returns>Who has to go somewhere else.</returns>
    public static IReadOnlyList<Endpoint> Arrange(SimulationProject project)
    {
        var hosts = project.Endpoints.Where(endpoint => endpoint.Role == EndpointRole.Host).ToList();
        var machines = project.Endpoints.Where(endpoint => endpoint.Role == EndpointRole.Equipment)
            .GroupBy(machine => project.Links.Find(link => link.Equipment.Endpoint == machine.Id)?.Host.Endpoint)
            .ToDictionary(group => group.Key ?? default, group => group.ToList());

        List<Endpoint> placed = [];
        var back = 0.0;

        foreach (var host in hosts.Select(host => (Id<Endpoint>?)host.Id).Append(null))
        {
            var own = machines.GetValueOrDefault(host ?? default) ?? [];
            var corner = new Placement(-6, back);

            // As wide as the picture is, and not a tower beside two empty halves.
            var inARow = Math.Max(MachinesInARow, (int)Math.Ceiling(Math.Sqrt(own.Count * 3)));

            for (var number = 0; number < own.Count; number++)
            {
                placed.Add(own[number] with { Placement = PlaceOf(corner, number, inARow) });
            }

            var rows = Math.Max(1, (own.Count + inARow - 1) / inARow);

            if (host is { } id)
            {
                // In the middle of its rows.
                placed.Add(project.FindEndpoint(id)! with { Placement = new Placement(-6, back + ((rows - 1) * Row / 2)) });
            }

            back += rows * Row;
        }

        return [.. placed.Where(endpoint => endpoint.Placement != project.FindEndpoint(endpoint.Id)!.Placement)];
    }

    /// <summary>Rounds a place, so that two machines can stand in a line without much care.</summary>
    public static Placement Rounded(double x, double z, double rotation)
        => new(Math.Round(x / Grid) * Grid, Math.Round(z / Grid) * Grid, rotation);

    private static Placement PlaceOf(Placement host, int number, int inARow = MachinesInARow)
        => new(host.X + 5.5 + (number % inARow * Column), host.Z + (number / inARow * Row));

    private static FloorRoute? Straight(SimulationProject project, Endpoint host, Endpoint machine, FloorPoint start, bool isRight)
    {
        var to = AreaOf(machine);
        var end = new FloorPoint(isRight ? to.Left : to.Right, start.Z);

        if (start.Z <= to.Back || start.Z >= to.Front || (isRight ? end.X <= start.X : end.X >= start.X))
        {
            return null;
        }

        var way = new FloorArea(Math.Min(start.X, end.X), start.Z - Lane, Math.Max(start.X, end.X), start.Z + Lane);
        var isFree = !project.Endpoints.Any(other => other.Id != host.Id && other.Id != machine.Id && AreaOf(other).Meets(way));
        return isFree ? new FloorRoute(start, end) : null;
    }

    private static double AisleOf(FloorArea machine, int lane) => machine.Front + Aisle + (lane * Lane);

    private static FloorRoute Around(FloorPoint start, FloorArea to, double side, int lane)
    {
        var gate = start.X + side;
        var along = AisleOf(to, lane);

        return new FloorRoute(start, new(gate, start.Z), new(gate, along), new(to.Centre.X, along), new(to.Centre.X, to.Front));
    }
}
