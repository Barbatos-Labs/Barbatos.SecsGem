// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.SecsGem.Links;

/// <summary>What is to go wrong with a message.</summary>
/// <param name="Kind">What.</param>
/// <param name="From">Who sends the message.</param>
/// <param name="Message">Which one it is, or nothing for the next that can have this.</param>
/// <param name="Delay">How long it is held back.</param>
internal sealed record Fault(FaultKind Kind, EndpointRole From, (byte Stream, byte Function)? Message, TimeSpan Delay)
{
    public bool Strikes(EndpointRole from, MessageHeader header)
        => from == From && header.IsDataMessage && (Message is { } named
            ? named == (header.Stream, header.Function)
            : Kind is not (FaultKind.Lost or FaultKind.Late) || !header.IsPrimary);
}

/// <summary>What is still to go wrong on a link. It stays through connections that come and go.</summary>
internal sealed class Faults
{
    private readonly Lock _gate = new();
    private readonly List<(Fault Fault, uint Times)> _armed = [];

    public void Arm(Fault fault, uint times)
    {
        lock (_gate)
        {
            _armed.Add((fault, times));
        }
    }

    /// <summary>Says what goes wrong with a frame, and that it has.</summary>
    public Fault? Take(EndpointRole from, MessageHeader header)
    {
        lock (_gate)
        {
            var index = _armed.FindIndex(armed => armed.Fault.Strikes(from, header));

            if (index < 0)
            {
                return null;
            }

            var (fault, times) = _armed[index];

            if (times > 1)
            {
                _armed[index] = (fault, times - 1);
            }
            else
            {
                _armed.RemoveAt(index);
            }

            return fault;
        }
    }

    /// <summary>Spoils the content of a frame. Its length and its header stay right, so that the connection does too.</summary>
    public static byte[] Corrupt(byte[] frame)
    {
        // An item of a format that SECS-II does not have. A message that has no content gets this one.
        const byte noFormat = 0xFF;
        const int body = FrameTap.LengthBytes + MessageHeader.Length;

        if (frame.Length > body)
        {
            var spoiled = (byte[])frame.Clone();
            spoiled[body] = noFormat;
            return spoiled;
        }

        byte[] longer = [.. frame, noFormat];
        longer[FrameTap.LengthBytes - 1]++;
        return longer;
    }
}
