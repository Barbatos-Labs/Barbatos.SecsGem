// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.DataSets;

/// <summary>How data sets are read, and how many may be open.</summary>
public sealed class DataSetOptions
{
    /// <summary>Gets or sets how many bytes this end asks for at once - <c>READLN</c>. 16 KiB unless it is set.</summary>
    /// <remarks>It asks for more when a record is longer. The other end may always give fewer.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The value is not positive.</exception>
    public int ReadLength
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            field = value;
        }
    } = 16_384;

    /// <summary>Gets or sets how many bytes this end gives at once, from 1 to 65536. 65536 unless it is set.</summary>
    /// <remarks>
    /// What <c>RECLEN</c> says for a stream. For records it says how long the longest is, and one read gives
    /// one at least.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The value is not in that range.</exception>
    public int MaximumReadLength
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 65_536);
            field = value;
        }
    } = 65_536;

    /// <summary>Gets or sets how many bytes of one data set this end takes. 128 MiB unless it is set.</summary>
    /// <remarks>Stream 13 has no message that says how long a data set is, so this is what stops one without an end.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The value is not positive.</exception>
    public long MaximumLength
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            field = value;
        }
    } = 128 * 1024 * 1024;

    /// <summary>Gets or sets how many data sets the other end may have open at once. 16 unless it is set.</summary>
    /// <remarks>An open data set is held in memory until it is closed.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The value is not positive.</exception>
    public int MaximumOpen
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            field = value;
        }
    } = 16;

    /// <summary>Gets or sets how many times it may have one data set open. 4 unless it is set.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not positive.</exception>
    public int MaximumOpenPerDataSet
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            field = value;
        }
    } = 4;

    /// <summary>Gets or sets how long a data set stays open when nobody reads it. A minute unless it is set.</summary>
    /// <remarks>
    /// It is looked at when the next message about a data set arrives. A reader that comes back later opens the
    /// data set again, at the last checkpoint it was given.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The value is not positive.</exception>
    public TimeSpan OpenTimeout
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(value, TimeSpan.Zero);
            field = value;
        }
    } = TimeSpan.FromMinutes(1);

    /// <summary>Gets or sets how often <see cref="DataSetPeer.ReceiveAsync"/> asks again when it is told to try later. 10 unless it is set.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int MaximumRetries
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            field = value;
        }
    } = 10;

    /// <summary>Gets or sets how long it waits before it does. A second unless it is set.</summary>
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
}
