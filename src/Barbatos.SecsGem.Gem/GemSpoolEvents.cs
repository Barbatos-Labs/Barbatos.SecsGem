// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Gem;

/// <summary>
/// The collection events a machine reports its spooling with.
/// </summary>
/// <param name="Activated">The CEID for a spool that has started to hold messages.</param>
/// <param name="Deactivated">The CEID for a spool that is empty again, whether it was sent or purged.</param>
/// <param name="TransmitFailure">The CEID for held messages that could not be sent when the host asked for them.</param>
/// <remarks>
/// There is none for a spool that is full, and none for a transmit that stopped at
/// <see cref="GemOptions.MaxSpoolTransmit"/>. GEM has a host read the spool's variables for those.
/// </remarks>
public sealed record GemSpoolEvents(uint Activated, uint Deactivated, uint TransmitFailure);
