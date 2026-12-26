// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ItemTransfer;

/// <summary>What became of a request about an item - <c>ITEMACK</c>.</summary>
/// <remarks>
/// A code that is not in this list is read as <see cref="Unspecified"/> and the number is logged: it was a
/// refusal, and which one is not known.
/// </remarks>
public enum ItemAcknowledgement : byte
{
    /// <summary>Accepted.</summary>
    Accepted = 0,

    /// <summary>There is no such type of item here.</summary>
    InvalidType = 1,

    /// <summary>The identifier is not one an item here can have.</summary>
    InvalidId = 2,

    /// <summary>At least one part is wrong, or came out of turn.</summary>
    InvalidPart = 3,

    /// <summary>The item is larger than this end takes.</summary>
    TooLarge = 4,

    /// <summary>Busy. Try later.</summary>
    Busy = 5,

    /// <summary>The item is here already.</summary>
    AlreadyHere = 6,

    /// <summary>Not permitted.</summary>
    PermissionDenied = 7,

    /// <summary>There is no such item here.</summary>
    UnknownItem = 8,

    /// <summary>What is in the item is wrong.</summary>
    InvalidContent = 9,

    /// <summary>The version is wrong.</summary>
    InvalidVersion = 10,

    /// <summary>There is no room for it.</summary>
    NoSpace = 11,

    /// <summary>There are too many items.</summary>
    TooManyItems = 12,

    /// <summary>It failed, and there is no code that says how.</summary>
    Unspecified = 13,

    /// <summary>Send the same thing again.</summary>
    TryAgain = 32,
}
