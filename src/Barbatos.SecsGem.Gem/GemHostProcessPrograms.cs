// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Gem.Internal;
using Barbatos.SecsGem.Hsms;

namespace Barbatos.SecsGem.Gem;

/// <summary>The process programs its host keeps, as a machine asks for them on stream 7.</summary>
/// <remarks>
/// <para>
/// Most of stream 7 may be sent by either end, and these are the questions of a machine:
/// which program is for the lot that has just arrived, send me that program, and here is the one an
/// operator has edited. <see cref="GemEquipment.HostProcessPrograms"/> has them. What the host asks is
/// in <see cref="GemHost"/>, under longer names and with the same answers.
/// </para>
/// <para>
/// <strong>Nothing here is stored.</strong> A program that the host sends comes back to the caller, and
/// what a machine does with it, putting it in its <see cref="IGemProcessProgramStore"/> for instance, is
/// the application's.
/// </para>
/// <para>
/// <strong>Nothing here is spooled.</strong> Each of these is a question, or a program that somebody
/// waits to see accepted. While there is no host to ask, or the machine is off-line, each throws a
/// <see cref="SecsException"/>, because "the host has no such program" would be another answer. A
/// host that does not keep programs never answers: it reports S9F3 or S9F5, and the question ends with
/// a <see cref="SecsTimeoutException"/> when T3 does.
/// </para>
/// </remarks>
public sealed class GemHostProcessPrograms
{
    private readonly GemProcessProgramRequests _requests;

    internal GemHostProcessPrograms(GemProcessProgramRequests requests) => _requests = requests;

    /// <summary>Asks which program is for a piece of material - S7F7, answered by S7F8.</summary>
    /// <param name="material">MID. What names a lot is for the machine and its host to agree.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>PPID, or <see langword="null"/> when the host has none for it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="material"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">
    /// There is no host to ask, S7F8 could not be read, or it answered for other material.
    /// </exception>
    public ValueTask<string?> FindForMaterialAsync(string material, CancellationToken cancellationToken = default)
        => _requests.FindForMaterialAsync(material, cancellationToken);

    /// <summary>Asks for the program for a piece of material - S7F35, answered by S7F36.</summary>
    /// <param name="material">MID.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>
    /// The program with its body, or <see langword="null"/> when the host has none to send.
    /// <see cref="FindForMaterialAsync"/> says whether it at least knows one.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="material"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">
    /// There is no host to ask, S7F36 could not be read, or it answered for other material.
    /// </exception>
    public ValueTask<GemMaterialProcessProgram?> RequestForMaterialAsync(
        string material,
        CancellationToken cancellationToken = default)
        => _requests.RequestForMaterialAsync(material, cancellationToken);

    /// <summary>Asks for a process program - S7F5, answered by S7F6.</summary>
    /// <param name="id">PPID.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>PPBODY, or <see langword="null"/> when the host has no such program.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="id"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">
    /// There is no host to ask, or S7F6 carried something that is not a program of bytes, or one under
    /// another <c>PPID</c>.
    /// </exception>
    public ValueTask<ReadOnlyMemory<byte>?> RequestAsync(string id, CancellationToken cancellationToken = default)
        => _requests.RequestAsync(id, cancellationToken);

    /// <summary>Asks for a formatted process program - S7F25, answered by S7F26.</summary>
    /// <param name="id">PPID.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The program, or <see langword="null"/> when the host has no such program.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="id"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">
    /// There is no host to ask, or S7F26 could not be read as a formatted process program.
    /// </exception>
    public ValueTask<GemFormattedProcessProgram?> RequestFormattedAsync(
        string id,
        CancellationToken cancellationToken = default)
        => _requests.RequestFormattedAsync(id, cancellationToken);

    /// <summary>Asks whether the host will take a process program - S7F1, answered by S7F2.</summary>
    /// <param name="id">PPID.</param>
    /// <param name="length">How many bytes the body will be.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>PPGNT.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="id"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is negative.</exception>
    /// <exception cref="SecsException">There is no host to ask, or S7F2 carried no code.</exception>
    /// <remarks>
    /// <see cref="GemProcessProgramGrant.AlreadyHave"/> is how a machine learns that it is about to send
    /// a program over the host's own. <see cref="SendAsync"/> does not ask first.
    /// </remarks>
    public ValueTask<GemProcessProgramGrant> InquireAsync(
        string id,
        int length,
        CancellationToken cancellationToken = default)
        => _requests.InquireAsync(id, length, cancellationToken);

    /// <summary>Sends the host a process program to keep - S7F3, answered by S7F4.</summary>
    /// <param name="id">PPID.</param>
    /// <param name="body">PPBODY.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>ACKC7.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="id"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">There is no host to send it to, or S7F4 carried no code.</exception>
    /// <remarks>
    /// What a machine does with a program that an operator wrote at it, on a host that keeps them all.
    /// </remarks>
    public ValueTask<GemProcessProgramAcknowledgement> SendAsync(
        string id,
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken = default)
        => _requests.SendAsync(id, body, cancellationToken);

    /// <summary>Sends the host a formatted process program to keep - S7F23, answered by S7F24.</summary>
    /// <param name="program">The program.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>ACKC7.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="program"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">There is no host to send it to, or S7F24 carried no code.</exception>
    public ValueTask<GemProcessProgramAcknowledgement> SendFormattedAsync(
        GemFormattedProcessProgram program,
        CancellationToken cancellationToken = default)
        => _requests.SendFormattedAsync(program, cancellationToken);

    /// <summary>Asks in which forms the host holds a program - S7F33, answered by S7F34.</summary>
    /// <param name="id">PPID.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The length of each form, nought for one the host does not have.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="id"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">
    /// There is no host to ask, S7F34 could not be read, or it answered for another program.
    /// </exception>
    public ValueTask<GemProcessProgramAvailability> ReadAvailabilityAsync(
        string id,
        CancellationToken cancellationToken = default)
        => _requests.ReadAvailabilityAsync(id, cancellationToken);

    /// <summary>Asks which program is for which material - S7F9, answered by S7F10.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Each program with its material.</returns>
    /// <exception cref="SecsException">There is no host to ask, or S7F10 could not be read whole.</exception>
    public ValueTask<IReadOnlyList<GemProcessMatrixEntry>> ReadMatrixAsync(CancellationToken cancellationToken = default)
        => _requests.ReadMatrixAsync(cancellationToken);
}
