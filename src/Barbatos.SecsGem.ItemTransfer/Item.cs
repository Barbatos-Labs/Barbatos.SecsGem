// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ItemTransfer;

/// <summary>What an item is, without what is in it.</summary>
public sealed record ItemDescription
{
    /// <summary>Gets its type - <c>ITEMTYPE</c>.</summary>
    public required string Type { get; init; }

    /// <summary>Gets its identifier - <c>ITEMID</c>. One that arrived as a number is its digits.</summary>
    public required string Id { get; init; }

    /// <summary>Gets how many bytes are in it - <c>ITEMLENGTH</c>. It is the parts added up, not the length of a message.</summary>
    public ulong Length { get; init; }

    /// <summary>Gets its version - <c>ITEMVERSION</c>. Empty when nobody knows it.</summary>
    /// <remarks>
    /// Usually the time the item last changed, as <c>YYYYMMDDhhmmsscc</c>. This library keeps the text and
    /// reads nothing into it.
    /// </remarks>
    public string Version { get; init; } = string.Empty;
}

/// <summary>An item: a named file of some type.</summary>
public sealed record Item
{
    /// <summary>Gets its type - <c>ITEMTYPE</c>.</summary>
    public required string Type { get; init; }

    /// <summary>Gets its identifier - <c>ITEMID</c>.</summary>
    public required string Id { get; init; }

    /// <summary>Gets its version - <c>ITEMVERSION</c>. Empty when nobody knows it.</summary>
    public string Version { get; init; } = string.Empty;

    /// <summary>Gets what is in it.</summary>
    public required ItemContent Content { get; init; }

    /// <summary>Gets what it is, without what is in it.</summary>
    public ItemDescription Description
        => new() { Type = Type, Id = Id, Length = (ulong)Content.Length, Version = Version };
}
