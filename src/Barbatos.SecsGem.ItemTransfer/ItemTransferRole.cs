// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ItemTransfer;

/// <summary>Which end of the link this is.</summary>
/// <remarks>
/// Nine of the ten messages of stream 21 that ask something go either way. The tenth, S21F11, deletes items
/// and only a host sends it.
/// </remarks>
public enum ItemTransferRole
{
    /// <summary>The host. It can delete the machine's items, and nobody can delete its own.</summary>
    Host = 0,

    /// <summary>The machine.</summary>
    Equipment = 1,
}
