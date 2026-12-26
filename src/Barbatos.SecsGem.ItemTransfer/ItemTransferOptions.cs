// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ItemTransfer;

/// <summary>How an end sends an item in parts, and how long it waits for one.</summary>
public sealed class ItemTransferOptions
{
    /// <summary>Gets or sets how many bytes a part has. All have this many except the last.</summary>
    /// <value>65 536, which is also the most it can be: a longer part would need an array on the large object heap.</value>
    /// <exception cref="ArgumentOutOfRangeException">The value is not from 1 to <see cref="ItemContent.ChunkSize"/>.</exception>
    public int PartSize
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, ItemContent.ChunkSize);
            field = value;
        }
    } = ItemContent.ChunkSize;

    /// <summary>
    /// Gets or sets a value indicating whether a part numbered 0 is sent after the last one, and a part
    /// numbered 4 294 967 295 when the transfer is given up.
    /// </summary>
    /// <value><see langword="true"/>.</value>
    /// <remarks>
    /// One public source gives <c>ITEMINDEX</c> these two values and another says only that it counts from 1.
    /// An end that knows them may wait for the 0 before it keeps the item, and one that does not will refuse
    /// it, so the answer to the 0 is part of the result. Turn this off for an end that refuses it. This end
    /// understands both whatever the setting is.
    /// </remarks>
    public bool SendsMarkers { get; set; } = true;

    /// <summary>Gets or sets how many times a part is sent again when it is answered <see cref="ItemAcknowledgement.TryAgain"/>.</summary>
    /// <value>3.</value>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int MaximumRetries
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            field = value;
        }
    } = 3;

    /// <summary>Gets or sets how long to wait before a part is sent again.</summary>
    /// <value>One second.</value>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public TimeSpan RetryDelay
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
            field = value;
        }
    } = TimeSpan.FromSeconds(1);

    /// <summary>Gets or sets how long an item that is arriving may go without a part before it is given up.</summary>
    /// <value>45 seconds, which is what T3 starts at.</value>
    /// <exception cref="ArgumentOutOfRangeException">The value is not positive.</exception>
    public TimeSpan PartTimeout
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(value, TimeSpan.Zero);
            field = value;
        }
    } = TimeSpan.FromSeconds(45);

    /// <summary>Gets or sets how many items may be arriving in parts at one time.</summary>
    /// <value>8. One more is answered <see cref="ItemAcknowledgement.Busy"/>.</value>
    /// <remarks>Each is in memory until it is whole. What this end asked for itself is not counted.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The value is not positive.</exception>
    public int MaximumArriving
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            field = value;
        }
    } = 8;
}
