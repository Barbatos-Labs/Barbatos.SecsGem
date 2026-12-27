// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Gem;

/// <summary>A collection event has happened - see <see cref="GemEquipment.EventOccurred"/>.</summary>
public sealed class GemEventOccurredEventArgs : EventArgs
{
    /// <summary>Initialises the arguments.</summary>
    /// <param name="eventId">The CEID.</param>
    public GemEventOccurredEventArgs(uint eventId) => EventId = eventId;

    /// <summary>Gets the CEID.</summary>
    public uint EventId { get; }
}
