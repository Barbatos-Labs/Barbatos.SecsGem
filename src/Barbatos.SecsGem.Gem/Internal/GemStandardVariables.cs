// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Gem;

/// <summary>Where the variables of a model that the equipment keeps itself are read.</summary>
/// <remarks>
/// A model is built before the equipment it is given to, so what its variables read is filled in later.
/// </remarks>
internal sealed class GemStandardVariables
{
    private Func<GemStandardVariable, SecsItem>? _read;

    internal void ReadFrom(Func<GemStandardVariable, SecsItem> read) => Volatile.Write(ref _read, read);

    internal SecsItem Read(GemStandardVariable variable)
        => Volatile.Read(ref _read) is { } read
            ? read(variable)
            : throw new InvalidOperationException(
                $"{variable} is read from the {nameof(GemEquipment)} this model is given to, and it has not been given to one.");
}
