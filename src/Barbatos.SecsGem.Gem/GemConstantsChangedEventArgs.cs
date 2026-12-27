// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Gem;

/// <summary>What a host has just set with an S2F15 - see <see cref="GemEquipment.ConstantsChanged"/>.</summary>
public sealed class GemConstantsChangedEventArgs : EventArgs
{
    /// <summary>Initialises the arguments.</summary>
    /// <param name="constantIds">The ECIDs, each once.</param>
    /// <exception cref="ArgumentNullException"><paramref name="constantIds"/> is <see langword="null"/>.</exception>
    public GemConstantsChangedEventArgs(IReadOnlyList<uint> constantIds)
        => ConstantIds = constantIds ?? throw new ArgumentNullException(nameof(constantIds));

    /// <summary>Gets the ECIDs the host set, in the order it named them and each once.</summary>
    /// <remarks>Set, and not necessarily to something else: a host may send the value that was there.</remarks>
    public IReadOnlyList<uint> ConstantIds { get; }
}
