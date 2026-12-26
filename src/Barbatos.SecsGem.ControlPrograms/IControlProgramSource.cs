// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ControlPrograms;

/// <summary>What one end has to give when the other asks for a program.</summary>
/// <remarks>
/// <para>
/// Stream 8 has two programs and no way to name a third: the <em>boot program</em>, which a controller
/// starts from, and the <em>executive program</em>, which it runs afterwards. Neither request says
/// which version or which machine, so whatever tells one apart from another is for the source to know.
/// </para>
/// <para>
/// Each is asked for when a request arrives and not before, so a source may read a file, and may answer
/// differently tomorrow. The memory is read until the reply is on the wire and never written to; it can be
/// used again when the next request arrives.
/// </para>
/// </remarks>
public interface IControlProgramSource
{
    /// <summary>Gets the boot program - <c>BPD</c>.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Its bytes, or <see langword="null"/> when this end has none.</returns>
    ValueTask<ReadOnlyMemory<byte>?> GetBootProgramAsync(CancellationToken cancellationToken);

    /// <summary>Gets the executive program - <c>EPD</c>.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Its bytes, or <see langword="null"/> when this end has none.</returns>
    ValueTask<ReadOnlyMemory<byte>?> GetExecutiveProgramAsync(CancellationToken cancellationToken);
}
