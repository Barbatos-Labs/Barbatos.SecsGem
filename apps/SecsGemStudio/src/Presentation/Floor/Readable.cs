// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Presentation.Floor;

/// <summary>What can be read on the floor from where the camera is.</summary>
public enum Legibility
{
    /// <summary>Nothing. What would be written there would only hide the machines.</summary>
    Nothing,

    /// <summary>The name of a machine, and a bar for how far it is with its work.</summary>
    Names,

    /// <summary>All of it: its lot, how it is, and how long it still takes.</summary>
    Words,
}

/// <summary>Says how much is written on the floor, so that what stands over one machine does not lie on the next.</summary>
/// <remarks>
/// A floor of ten machines in the upper half of a window has fourteen pixels for a metre, and one of two has thirty. How
/// much room there is for the words is up to where the machines stand as well: some stand side by side, and some far apart.
/// </remarks>
public static class Readable
{
    private const double RoomForWords = 18;
    private const double RoomForNames = 9;

    // Words, with a bar and the time that is left.
    private const double Card = 132;

    /// <summary>Gives what can be read.</summary>
    /// <param name="metre">How many pixels a metre has.</param>
    /// <param name="between">How many metres there are between two machines, as <see cref="FloorPlan.Between"/> says.</param>
    /// <param name="isLookedAt">Whether it is about the one machine that somebody chose or points at. That one has all of it, on top of the others.</param>
    public static Legibility At(double metre, double between, bool isLookedAt = false)
        => (isLookedAt && metre >= RoomForNames) || (metre >= RoomForWords && metre * between >= Card) ? Legibility.Words : metre >= RoomForNames ? Legibility.Names : Legibility.Nothing;

    /// <summary>Asks whether a message that is under way has its name beside it.</summary>
    /// <remarks>
    /// Its colour says what kind it is. A line has a Linktest on one of its links all the time, and where its machines
    /// stand close only what is wrong has a name. In a scenario somebody reads one after the other.
    /// </remarks>
    /// <param name="packet">The message.</param>
    /// <param name="legibility">What can be read.</param>
    /// <param name="isLine">Whether it is a line that runs.</param>
    public static bool Says(Packet packet, Legibility legibility, bool isLine) => legibility != Legibility.Nothing && packet.Group switch
    {
        PacketGroup.Alarm or PacketGroup.Error => true,
        PacketGroup.Connection => !isLine && legibility == Legibility.Words,
        _ => !isLine || legibility == Legibility.Words,
    };
}
