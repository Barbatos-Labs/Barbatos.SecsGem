// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ItemTransfer;

/// <summary>Which messages of stream 21 an end accepts for one type of item - <c>ITEMTYPESUPPORT</c>.</summary>
[Flags]
public enum ItemMessages : uint
{
    /// <summary>None.</summary>
    None = 0,

    /// <summary>S21F1: may an item be sent.</summary>
    Inquire = 1 << 0,

    /// <summary>S21F3: here is an item, whole.</summary>
    Send = 1 << 1,

    /// <summary>S21F5: give me an item, whole.</summary>
    Request = 1 << 2,

    /// <summary>S21F7: which items of this type are there.</summary>
    List = 1 << 3,

    /// <summary>S21F9: which types are there.</summary>
    ListTypes = 1 << 4,

    /// <summary>S21F11: delete items. Only a host sends it.</summary>
    Delete = 1 << 5,

    /// <summary>S21F13: may an item be sent in parts.</summary>
    InquireInParts = 1 << 6,

    /// <summary>S21F15: give me an item, in parts.</summary>
    RequestInParts = 1 << 7,

    /// <summary>S21F17: here is one part.</summary>
    SendPart = 1 << 8,
}
