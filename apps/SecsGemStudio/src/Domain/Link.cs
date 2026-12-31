// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Domain;

/// <summary>Who opens the connection.</summary>
public enum ConnectionMode
{
    /// <summary>This end waits for the other.</summary>
    Passive,

    /// <summary>This end connects.</summary>
    Active,
}

/// <summary>One end of a link, as it is set up there.</summary>
/// <remarks>
/// Both ends have a device id and a mode of their own because they have in a factory, where they are set up by
/// two people. That they do not agree is a thing to simulate and not a thing to rule out.
/// </remarks>
public sealed record LinkEnd
{
    /// <summary>Gets who is at this end.</summary>
    public required Id<Endpoint> Endpoint { get; init; }

    /// <summary>Gets the device id it puts into its messages and expects in what it gets.</summary>
    public ushort DeviceId { get; init; }

    /// <summary>Gets whether it connects or waits.</summary>
    public required ConnectionMode Mode { get; init; }
}

/// <summary>How the two ends reach each other.</summary>
public abstract record LinkTransport
{
    private protected LinkTransport()
    {
    }
}

/// <summary>A cable inside Studio. No network has a part in it.</summary>
public sealed record InMemoryTransport : LinkTransport;

/// <summary>A TCP connection, which is what a real machine or a real MES is reached through.</summary>
public sealed record TcpTransport : LinkTransport
{
    /// <summary>Gets the address: of the far end for who connects, and to listen on for who waits.</summary>
    public required string Address { get; init; }

    /// <summary>Gets the port.</summary>
    public required int Port { get; init; }
}

/// <summary>The times of HSMS.</summary>
/// <remarks>What nobody set is what the library under Studio has.</remarks>
public sealed record LinkTimers
{
    /// <summary>Gets the times nobody changed.</summary>
    public static LinkTimers Default { get; } = new();

    /// <summary>Gets how long a reply may take.</summary>
    public TimeSpan T3 { get; init; } = TimeSpan.FromSeconds(45);

    /// <summary>Gets how long to wait before connecting again.</summary>
    public TimeSpan T5 { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>Gets how long the answer to a control message may take.</summary>
    public TimeSpan T6 { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Gets how long a connection may stay without being selected.</summary>
    public TimeSpan T7 { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>Gets how long a message may stop halfway.</summary>
    public TimeSpan T8 { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Gets how often a Linktest goes out on a quiet link. Zero sends none.</summary>
    public TimeSpan LinkTest { get; init; } = TimeSpan.FromMinutes(1);
}

/// <summary>What joins a host and a machine.</summary>
public sealed record Link
{
    /// <summary>Gets what names it.</summary>
    public required Id<Link> Id { get; init; }

    /// <summary>Gets the host's end.</summary>
    public required LinkEnd Host { get; init; }

    /// <summary>Gets the machine's end.</summary>
    public required LinkEnd Equipment { get; init; }

    /// <summary>Gets how they reach each other.</summary>
    public LinkTransport Transport { get; init; } = new InMemoryTransport();

    /// <summary>Gets its times.</summary>
    public LinkTimers Timers { get; init; } = LinkTimers.Default;

    /// <summary>Gets how long a frame is on its way, each way. Only a cable inside Studio can be made slow.</summary>
    public TimeSpan Delay { get; init; }

    /// <summary>Gets a value indicating whether it goes over a network, where anybody may be at the other end.</summary>
    public bool IsOutside => Transport is TcpTransport;

    /// <summary>Asks whether somebody is at one of its ends.</summary>
    public bool Joins(Id<Endpoint> endpoint) => Host.Endpoint == endpoint || Equipment.Endpoint == endpoint;
}
