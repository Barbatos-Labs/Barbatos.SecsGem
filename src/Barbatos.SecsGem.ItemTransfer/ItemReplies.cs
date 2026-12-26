// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Diagnostics.CodeAnalysis;

namespace Barbatos.SecsGem.ItemTransfer;

/// <summary>An answer that is a code and, when it is a refusal, words - <c>ITEMACK</c> and <c>ITEMERROR</c>.</summary>
public sealed record ItemReply
{
    /// <summary>Gets the answer that says yes.</summary>
    public static ItemReply Accepted { get; } = new() { Acknowledgement = ItemAcknowledgement.Accepted };

    /// <summary>Gets the code.</summary>
    public required ItemAcknowledgement Acknowledgement { get; init; }

    /// <summary>Gets the words. Empty when it was accepted. No more than 1024 characters of it are sent.</summary>
    public string Error { get; init; } = string.Empty;

    /// <summary>Gets a value indicating whether the answer was yes.</summary>
    public bool IsAccepted => Acknowledgement is ItemAcknowledgement.Accepted;

    /// <summary>Makes an answer that says no.</summary>
    /// <param name="acknowledgement">The code.</param>
    /// <param name="error">Why, for a person to read.</param>
    /// <returns>The answer.</returns>
    public static ItemReply Refused(ItemAcknowledgement acknowledgement, string error)
        => new() { Acknowledgement = acknowledgement, Error = error };
}

/// <summary>An item somebody asked for, or why there is none.</summary>
public sealed record ItemData
{
    /// <summary>Gets the code.</summary>
    public required ItemAcknowledgement Acknowledgement { get; init; }

    /// <summary>Gets the words of a refusal.</summary>
    public string Error { get; init; } = string.Empty;

    /// <summary>Gets the item. There is one exactly when the answer was yes.</summary>
    public Item? Item { get; init; }

    /// <summary>Gets a value indicating whether the answer was yes.</summary>
    [MemberNotNullWhen(true, nameof(Item))]
    public bool IsAccepted => Acknowledgement is ItemAcknowledgement.Accepted && Item is not null;

    /// <summary>Makes an answer that is an item.</summary>
    /// <param name="item">The item.</param>
    /// <returns>The answer.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <see langword="null"/>.</exception>
    public static ItemData Found(Item item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return new ItemData { Acknowledgement = ItemAcknowledgement.Accepted, Item = item };
    }

    /// <summary>Makes an answer that says no.</summary>
    /// <param name="acknowledgement">The code.</param>
    /// <param name="error">Why, for a person to read.</param>
    /// <returns>The answer.</returns>
    public static ItemData Refused(ItemAcknowledgement acknowledgement, string error)
        => new() { Acknowledgement = acknowledgement, Error = error };
}

/// <summary>The items of one type - S21F8.</summary>
public sealed record ItemListing
{
    /// <summary>Gets the code.</summary>
    public ItemAcknowledgement Acknowledgement { get; init; }

    /// <summary>Gets the words of a refusal.</summary>
    public string Error { get; init; } = string.Empty;

    /// <summary>Gets the items. Empty when there are none, and when the answer was no.</summary>
    public IReadOnlyList<ItemDescription> Items { get; init; } = [];

    /// <summary>Gets a value indicating whether the answer was yes.</summary>
    public bool IsAccepted => Acknowledgement is ItemAcknowledgement.Accepted;
}

/// <summary>The types of item an end has - S21F10.</summary>
public sealed record ItemTypeListing
{
    /// <summary>Gets the code.</summary>
    public ItemAcknowledgement Acknowledgement { get; init; }

    /// <summary>Gets the words of a refusal.</summary>
    public string Error { get; init; } = string.Empty;

    /// <summary>Gets the names of the types.</summary>
    public IReadOnlyList<string> Types { get; init; } = [];

    /// <summary>Gets a value indicating whether the answer was yes.</summary>
    public bool IsAccepted => Acknowledgement is ItemAcknowledgement.Accepted;
}

/// <summary>What became of a delete - S21F12.</summary>
/// <remarks>It names only what was not deleted: a delete that did everything it was asked has an empty list.</remarks>
public sealed record ItemDeletion
{
    /// <summary>Gets the code.</summary>
    public ItemAcknowledgement Acknowledgement { get; init; }

    /// <summary>Gets each item that is still there, or never was, and why.</summary>
    public IReadOnlyList<ItemFailure> Failures { get; init; } = [];

    /// <summary>Gets a value indicating whether everything asked for is gone.</summary>
    public bool IsAccepted => Acknowledgement is ItemAcknowledgement.Accepted && Failures.Count == 0;

    /// <summary>Makes the answer to a delete out of what could not be deleted.</summary>
    /// <param name="failures">Each item that was not deleted.</param>
    /// <returns>
    /// Accepted when there are none. Otherwise the code they all have, or
    /// <see cref="ItemAcknowledgement.Unspecified"/> when they differ.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="failures"/> is <see langword="null"/>.</exception>
    public static ItemDeletion From(IReadOnlyList<ItemFailure> failures)
    {
        ArgumentNullException.ThrowIfNull(failures);

        var codes = failures.Select(static failure => failure.Acknowledgement).Distinct().ToArray();

        return new ItemDeletion
        {
            Acknowledgement = codes switch
            {
                [] => ItemAcknowledgement.Accepted,
                [var only] => only,
                _ => ItemAcknowledgement.Unspecified,
            },
            Failures = failures,
        };
    }
}

/// <summary>An item that was not deleted.</summary>
public sealed record ItemFailure
{
    /// <summary>Gets which item.</summary>
    public required string Id { get; init; }

    /// <summary>Gets the code.</summary>
    public required ItemAcknowledgement Acknowledgement { get; init; }

    /// <summary>Gets the words.</summary>
    public string Error { get; init; } = string.Empty;
}

/// <summary>What an end can do with one type of item - an entry of S21F20.</summary>
public sealed record ItemTypeSupport
{
    /// <summary>Gets the type.</summary>
    public required string Type { get; init; }

    /// <summary>Gets the code. It is about this type alone.</summary>
    public ItemAcknowledgement Acknowledgement { get; init; }

    /// <summary>Gets the words of a refusal.</summary>
    public string Error { get; init; } = string.Empty;

    /// <summary>Gets the messages it accepts for the type.</summary>
    public ItemMessages Messages { get; init; }

    /// <summary>Gets a value indicating whether the answer was yes.</summary>
    public bool IsAccepted => Acknowledgement is ItemAcknowledgement.Accepted;
}
