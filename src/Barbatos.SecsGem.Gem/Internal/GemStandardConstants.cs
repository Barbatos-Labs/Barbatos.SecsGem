// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Gem;

/// <summary>Where the constants of a model that the equipment keeps itself are read and set.</summary>
/// <remarks>
/// A model is built before the equipment it is given to, so what is behind its constants is filled in
/// later.
/// </remarks>
internal sealed class GemStandardConstants
{
    private readonly HashSet<GemStandardConstant> _declared = [];
    private GemEquipment? _equipment;

    /// <summary>Those the model has.</summary>
    internal IReadOnlyCollection<GemStandardConstant> Declared => _declared;

    internal void Declare(GemStandardConstant constant) => _declared.Add(constant);

    internal void KeepIn(GemEquipment equipment) => Volatile.Write(ref _equipment, equipment);

    internal SecsItem Read(GemStandardConstant constant) => Equipment(constant).ReadStandardConstant(constant);

    internal bool Set(GemStandardConstant constant, SecsItem value, bool isTrial)
        => Equipment(constant).SetStandardConstant(constant, value, isTrial);

    private GemEquipment Equipment(GemStandardConstant constant)
        => Volatile.Read(ref _equipment) ?? throw new InvalidOperationException(
            $"{constant} is kept by the {nameof(GemEquipment)} this model is given to, and it has not been given to one.");
}
