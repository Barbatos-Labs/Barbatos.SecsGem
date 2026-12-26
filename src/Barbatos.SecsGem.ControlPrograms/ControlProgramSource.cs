// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ControlPrograms;

/// <summary>A source that gives what it was last told to.</summary>
/// <remarks>
/// It starts with nothing, which is right for the end that only asks: that end is still asked, because
/// either end of stream 8 may be, and says that it has no program. A machine with firmware large enough to
/// care where it lives implements <see cref="IControlProgramSource"/> over a file instead.
/// </remarks>
public sealed class ControlProgramSource : IControlProgramSource
{
    /// <summary>Gets or sets the boot program. <see langword="null"/> is none.</summary>
    public ReadOnlyMemory<byte>? BootProgram { get; set; }

    /// <summary>Gets or sets the executive program. <see langword="null"/> is none.</summary>
    public ReadOnlyMemory<byte>? ExecutiveProgram { get; set; }

    /// <inheritdoc/>
    public ValueTask<ReadOnlyMemory<byte>?> GetBootProgramAsync(CancellationToken cancellationToken)
        => ValueTask.FromResult(BootProgram);

    /// <inheritdoc/>
    public ValueTask<ReadOnlyMemory<byte>?> GetExecutiveProgramAsync(CancellationToken cancellationToken)
        => ValueTask.FromResult(ExecutiveProgram);
}
