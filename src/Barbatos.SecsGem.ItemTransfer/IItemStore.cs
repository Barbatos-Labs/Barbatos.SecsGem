// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ItemTransfer;

/// <summary>The items one end has.</summary>
/// <remarks>
/// <para>
/// Both ends of stream 21 have one, because either may ask the other what it has. An end that only ever
/// sends still answers: with the types it knows and an empty list.
/// </para>
/// <para>
/// A method that throws does not leave the other end waiting. The exception is logged and the request is
/// answered <see cref="ItemAcknowledgement.Unspecified"/>.
/// </para>
/// </remarks>
public interface IItemStore
{
    /// <summary>Gives the types of item this end has a place for.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The types, whether or not there is an item of each.</returns>
    ValueTask<IReadOnlyList<ItemType>> GetTypesAsync(CancellationToken cancellationToken);

    /// <summary>Gives every item of one type.</summary>
    /// <param name="type">The type.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The items, or a refusal when there is no such type.</returns>
    ValueTask<ItemListing> ListAsync(string type, CancellationToken cancellationToken);

    /// <summary>Says whether an item would be taken. Nothing is reserved by a yes.</summary>
    /// <param name="item">What would be sent.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The answer.</returns>
    ValueTask<ItemReply> InquireAsync(ItemDescription item, CancellationToken cancellationToken);

    /// <summary>Keeps an item that arrived.</summary>
    /// <param name="item">The item, whole: its bytes are as many as its sender said.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The answer. A yes means it is kept.</returns>
    /// <remarks>An item can be sent without asking first, so everything a store refuses it refuses here too.</remarks>
    ValueTask<ItemReply> SaveAsync(Item item, CancellationToken cancellationToken);

    /// <summary>Gives one item.</summary>
    /// <param name="type">Its type.</param>
    /// <param name="id">Its identifier.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The item, or why there is none.</returns>
    ValueTask<ItemData> GetAsync(string type, string id, CancellationToken cancellationToken);

    /// <summary>Deletes items of one type.</summary>
    /// <param name="type">The type.</param>
    /// <param name="ids">
    /// Which. <see langword="null"/> is every item of the type; an empty list is none of them. On the wire it
    /// is the empty list that means every one, and the peer has already read that.
    /// </param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What was not deleted. One item that cannot be deleted does not save the others.</returns>
    ValueTask<ItemDeletion> DeleteAsync(string type, IReadOnlyList<string>? ids, CancellationToken cancellationToken);
}
