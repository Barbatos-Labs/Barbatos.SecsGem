// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ItemTransfer;

/// <summary>A type of item an end has a place for - <c>ITEMTYPE</c>.</summary>
/// <remarks>
/// The name is compared letter for letter, capitals included. The three names here are the ones SEMI gives;
/// a machine's own types are called whatever its manual calls them.
/// </remarks>
public sealed record ItemType
{
    /// <summary>A process program with no format the host can read.</summary>
    public const string UnformattedProcessProgram = "SEMI:UNFORMATTEDPROCESSPROGRAM";

    /// <summary>The machine's GEM documentation.</summary>
    public const string GemDocumentation = "SEMI:GEMDOCUMENTATION";

    /// <summary>The machine's data dictionary, a SEDD file as E172 has it.</summary>
    public const string DataDictionary = "SEMI:SEDD";

    /// <summary>Gets its name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets a value indicating whether the other end may read items of this type and not write them.</summary>
    /// <remarks>Documentation is like this. A send or a delete is answered <see cref="ItemAcknowledgement.PermissionDenied"/>.</remarks>
    public bool IsReadOnly { get; init; }

    /// <summary>Makes a type the other end may read and write.</summary>
    /// <param name="name">Its name.</param>
    /// <returns>The type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    public static ItemType Writable(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return new ItemType { Name = name };
    }

    /// <summary>Makes a type the other end may only read.</summary>
    /// <param name="name">Its name.</param>
    /// <returns>The type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    public static ItemType ReadOnly(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return new ItemType { Name = name, IsReadOnly = true };
    }
}
