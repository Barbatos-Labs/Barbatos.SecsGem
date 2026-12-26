// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ItemTransfer;

/// <summary>The body of S21F17, read.</summary>
internal sealed record ItemPart
{
    /// <summary>The number that says every part has been sent.</summary>
    internal const uint Done = 0;

    /// <summary>The number that says the rest will not be.</summary>
    internal const uint GivenUp = uint.MaxValue;

    internal required ItemDescription Of { get; init; }

    internal required uint Index { get; init; }

    internal required uint Count { get; init; }

    /// <summary>What was in the message, which is gone when the message is.</summary>
    internal required ReadOnlyMemory<byte> Bytes { get; init; }
}
