// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Carriers;

/// <summary>Which piece of which carrier's tag - S3F29 and S3F31.</summary>
/// <remarks>
/// A tag is the memory some carriers have, and it holds what the fab puts there. The carrier may be named
/// by where it is, by what it is, or both.
/// </remarks>
public sealed class CarrierTagRequest
{
    /// <summary>Gets where the carrier is - <c>LOCID</c>, for example <c>LP1</c>. Empty when it is not given.</summary>
    public string LocationId { get; init; } = string.Empty;

    /// <summary>
    /// Gets which carrier, as an object specifier - <c>CARRIERSPEC</c>, for example <c>Carrier:CAR-001</c>.
    /// Empty when it is not given.
    /// </summary>
    public string CarrierSpecification { get; init; } = string.Empty;

    /// <summary>Gets which part of the tag - <c>DATASEG</c>, for example <c>S01</c>. Empty for all of it.</summary>
    public string DataSegment { get; init; } = string.Empty;

    /// <summary>Gets how much - <c>DATALENGTH</c>. <see langword="null"/> when it is not given.</summary>
    public uint? DataLength { get; init; }
}

/// <summary>What was read from a tag - S3F30.</summary>
public sealed class CarrierTagReadResult
{
    /// <summary>Gets whether it was read, and what was wrong if it was not.</summary>
    public required CarrierActionResult Result { get; init; }

    /// <summary>Gets what the tag says - <c>DATA</c>. Empty when it was not read.</summary>
    public string Data { get; init; } = string.Empty;
}

/// <summary>A machine's reader and writer of carrier tags.</summary>
/// <remarks>
/// The one part of E87 this package cannot do for a machine: it is hardware. Register one, and S3F29 and
/// S3F31 are answered through it; without one both are refused as not supported.
/// </remarks>
public interface ICarrierTagAccess
{
    /// <summary>Reads a tag - S3F29.</summary>
    /// <param name="request">Which.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What it says, or what was wrong.</returns>
    ValueTask<CarrierTagReadResult> ReadAsync(CarrierTagRequest request, CancellationToken cancellationToken);

    /// <summary>Writes a tag - S3F31.</summary>
    /// <param name="request">Which.</param>
    /// <param name="data">What to write - <c>DATA</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was written.</returns>
    ValueTask<CarrierActionResult> WriteAsync(CarrierTagRequest request, string data, CancellationToken cancellationToken);
}
