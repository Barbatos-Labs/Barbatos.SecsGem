// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Gem;

/// <summary>One program and the material it is for: an entry of the material and process program matrix.</summary>
public sealed class GemProcessMatrixEntry
{
    /// <summary>Creates an entry.</summary>
    /// <param name="programId">PPID.</param>
    /// <param name="materials">MID, each piece or kind of material the program is for. Copied.</param>
    /// <exception cref="ArgumentNullException">An argument, or a material, is <see langword="null"/>.</exception>
    public GemProcessMatrixEntry(string programId, IReadOnlyList<string> materials)
    {
        ArgumentNullException.ThrowIfNull(programId);
        ArgumentNullException.ThrowIfNull(materials);

        string[] copy = [.. materials];

        if (Array.IndexOf(copy, null) >= 0)
        {
            throw new ArgumentNullException(nameof(materials), "A material is null.");
        }

        ProgramId = programId;
        Materials = copy;
    }

    /// <summary>Gets PPID, the program.</summary>
    public string ProgramId { get; }

    /// <summary>Gets each MID the program is for.</summary>
    public IReadOnlyList<string> Materials { get; }

    /// <summary>Returns the program and its material.</summary>
    /// <returns>For example <c>RECIPE-7: LOT-1, LOT-2</c>.</returns>
    public override string ToString() => $"{ProgramId}: {string.Join(", ", Materials)}";
}

/// <summary>The program for a piece of material, body included - what S7F36 carries.</summary>
public sealed class GemMaterialProcessProgram
{
    internal GemMaterialProcessProgram(string material, string programId, ReadOnlyMemory<byte> body)
    {
        Material = material;
        ProgramId = programId;
        Body = body;
    }

    /// <summary>Gets MID, the material that was asked about.</summary>
    public string Material { get; }

    /// <summary>Gets PPID, the program for it.</summary>
    public string ProgramId { get; }

    /// <summary>Gets PPBODY. The caller's own copy.</summary>
    public ReadOnlyMemory<byte> Body { get; }

    /// <summary>Returns the material, the program and its length.</summary>
    /// <returns>For example <c>LOT-1: RECIPE-7, 35 bytes</c>.</returns>
    public override string ToString() => $"{Material}: {ProgramId}, {Body.Length} bytes";
}

/// <summary>
/// The material and process program matrix: which program a machine runs on which material.
/// </summary>
/// <remarks>
/// <para>
/// A host fills it with S7F11, takes entries out with S7F13 and reads it with S7F9. S7F7 asks for
/// the program of one piece of material and S7F35 for the program with its body. A material has one
/// program, because S7F8 has room for one; a program may be for any number of materials.
/// </para>
/// <para>
/// <strong>The sources do not say what an entry with no material means.</strong> It could be
/// nothing at all, or everything the program has. It reaches this interface as it was sent, and the
/// two matrices in this package refuse it rather than choose.
/// </para>
/// <para>
/// It holds names and never a program, so it does not know which programs the machine has. A host
/// may therefore fill it before it sends the programs.
/// </para>
/// <para>
/// Every method may be called from the connection's dispatch loop, so a slow one holds up every
/// other message on the link. Answer
/// <see cref="GemProcessProgramAcknowledgement.PerformedLater"/> if the work cannot be quick.
/// </para>
/// </remarks>
public interface IGemProcessMatrix
{
    /// <summary>Finds the program for a piece of material, for S7F7 and S7F35.</summary>
    /// <param name="material">MID.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>PPID, or <see langword="null"/> when the matrix has none for it.</returns>
    ValueTask<string?> FindProgramAsync(string material, CancellationToken cancellationToken);

    /// <summary>Lists the whole matrix, for S7F9.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Each program with its material.</returns>
    ValueTask<IReadOnlyList<GemProcessMatrixEntry>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Puts entries in, for S7F11.</summary>
    /// <param name="entries">The entries, as the host sent them.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>ACKC7. Anything but an acceptance has to mean that nothing changed.</returns>
    ValueTask<GemProcessProgramAcknowledgement> UpdateAsync(
        IReadOnlyList<GemProcessMatrixEntry> entries,
        CancellationToken cancellationToken);

    /// <summary>Takes entries out, for S7F13.</summary>
    /// <param name="entries">The entries, as the host sent them.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>ACKC7. Anything but an acceptance has to mean that nothing changed.</returns>
    ValueTask<GemProcessProgramAcknowledgement> DeleteAsync(
        IReadOnlyList<GemProcessMatrixEntry> entries,
        CancellationToken cancellationToken);

    /// <summary>Selects how the machine uses the matrix, for S7F15.</summary>
    /// <param name="mode">
    /// MMODE. The sources give it one byte and no list of values, so what a value means is this
    /// machine's own.
    /// </param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>
    /// ACKC7, where <see cref="GemProcessProgramAcknowledgement.ModeUnsupported"/> is for a mode
    /// this machine does not have.
    /// </returns>
    ValueTask<GemProcessProgramAcknowledgement> SelectModeAsync(byte mode, CancellationToken cancellationToken);
}

/// <summary>A material and process program matrix kept in memory.</summary>
/// <remarks>
/// <para>
/// Enough for a simulator, a test, or a machine whose host sends the matrix on every start.
/// <see cref="GemFileProcessMatrix"/> keeps it on a disk and follows the same rules.
/// </para>
/// <para>
/// An update adds to what is there. A material that had another program moves to the new one, and a
/// material the host did not name keeps the one it has. A message is taken whole or not at all.
/// </para>
/// </remarks>
public sealed class GemInMemoryProcessMatrix : IGemProcessMatrix
{
#if NET9_0_OR_GREATER
    private readonly Lock _gate = new();
#else
    private readonly object _gate = new();
#endif

    private GemProcessMatrixMap _map = GemProcessMatrixMap.Empty;

    /// <summary>Gets or sets how many materials may be in the matrix at once.</summary>
    public int Capacity { get; set; } = 4096;

    /// <summary>Gets or sets the MMODE values this machine has. None by default, so S7F15 is refused.</summary>
    /// <remarks>What each one does is up to the application, which reads <see cref="Mode"/>.</remarks>
    public IReadOnlyCollection<byte> Modes { get; set; } = [];

    /// <summary>Gets the MMODE a host selected last, or <see langword="null"/> when none has.</summary>
    public byte? Mode { get; private set; }

    /// <summary>Gets how many materials are in the matrix.</summary>
    public int Count => Volatile.Read(ref _map).Count;

    /// <inheritdoc/>
    public ValueTask<string?> FindProgramAsync(string material, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(material);

        return ValueTask.FromResult(Volatile.Read(ref _map).Find(material));
    }

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<GemProcessMatrixEntry>> ListAsync(CancellationToken cancellationToken)
        => ValueTask.FromResult(Volatile.Read(ref _map).Entries());

    /// <inheritdoc/>
    public ValueTask<GemProcessProgramAcknowledgement> UpdateAsync(
        IReadOnlyList<GemProcessMatrixEntry> entries,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entries);

        lock (_gate)
        {
            return ValueTask.FromResult(_map.Update(entries, Capacity, out _map));
        }
    }

    /// <inheritdoc/>
    public ValueTask<GemProcessProgramAcknowledgement> DeleteAsync(
        IReadOnlyList<GemProcessMatrixEntry> entries,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entries);

        lock (_gate)
        {
            return ValueTask.FromResult(_map.Delete(entries, out _map));
        }
    }

    /// <inheritdoc/>
    public ValueTask<GemProcessProgramAcknowledgement> SelectModeAsync(byte mode, CancellationToken cancellationToken)
    {
        if (!Modes.Contains(mode))
        {
            return ValueTask.FromResult(GemProcessProgramAcknowledgement.ModeUnsupported);
        }

        Mode = mode;
        return ValueTask.FromResult(GemProcessProgramAcknowledgement.Accepted);
    }
}
