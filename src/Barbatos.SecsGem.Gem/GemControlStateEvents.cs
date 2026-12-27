// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Gem;

/// <summary>
/// The collection events a machine reports its control state with.
/// </summary>
/// <param name="Offline">
/// The CEID for going off-line, by the operator's hand or the host's. Also for an operator taking over
/// a machine the host had put off-line.
/// </param>
/// <param name="Local">The CEID for being on-line with control at the machine.</param>
/// <param name="Remote">The CEID for being on-line with control at the host.</param>
/// <remarks>
/// Three events for five states, as GEM has it. Which of the two off-line states was entered is in the
/// <c>CONTROLSTATE</c> variable, and an attempt to go on-line that failed is nobody's event.
/// </remarks>
public sealed record GemControlStateEvents(uint Offline, uint Local, uint Remote);
