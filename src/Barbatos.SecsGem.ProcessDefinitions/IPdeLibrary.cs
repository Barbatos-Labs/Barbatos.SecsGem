// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ProcessDefinitions;

/// <summary>The process definition elements an end has, for the other end to ask about and to add to.</summary>
/// <remarks>
/// <para>
/// Either end can have some: a machine always, and a host that keeps the recipes of a fab. There is no
/// implementation here, because what is in a container and in an element is an XML schema of SEMI's, E139.1,
/// which no public source prints.
/// </para>
/// <para>
/// A container is a data set of stream 13. <see cref="GetAsync"/> makes one and puts it where that stream finds
/// it, and <see cref="TakeAsync"/> reads one from the other end. <c>Barbatos.SecsGem.DataSets</c> does both.
/// </para>
/// <para>A call that throws is answered as a failure of each element, and the exception is logged.</para>
/// </remarks>
public interface IPdeLibrary
{
    /// <summary>Lists elements - S19F1.</summary>
    /// <param name="query">Which, and what to say about them.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The directory. <see cref="PdeQuery.Answer"/> makes one from a list of everything there is.</returns>
    ValueTask<PdeListing> ListAsync(PdeQuery query, CancellationToken cancellationToken);

    /// <summary>Puts elements in a container for the other end to read - S19F7.</summary>
    /// <param name="uids">Which. There is at least one.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>
    /// What the container is called, and what became of each element. The container has to be there by now. An
    /// element nothing is said about is answered as an error.
    /// </returns>
    ValueTask<PdeContainer> GetAsync(IReadOnlyList<string> uids, CancellationToken cancellationToken);

    /// <summary>Puts the headers of elements in a container for the other end to read - S19F5.</summary>
    /// <param name="uids">Which elements. There is at least one.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>As for <see cref="GetAsync"/>.</returns>
    ValueTask<PdeContainer> GetHeadersAsync(IReadOnlyList<string> uids, CancellationToken cancellationToken);

    /// <summary>Says whether the other end may send a container - S19F9.</summary>
    /// <param name="containerId">What it is called.</param>
    /// <param name="size">How long it is, in bytes.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The answer.</returns>
    ValueTask<PdePermission> AllowAsync(string containerId, ulong size, CancellationToken cancellationToken);

    /// <summary>Reads a container from the other end and takes what is in it - S19F11.</summary>
    /// <param name="containerId">What it is called.</param>
    /// <param name="cancellationToken">Cancels the work. It is cancelled when the link is lost.</param>
    /// <returns>
    /// What became of each element in it. It is sent to the other end as S19F13, under this container's name.
    /// </returns>
    /// <remarks>
    /// Called after S19F12 is on its way, so it can take as long as it needs. The other end may send a container
    /// it was never given permission for, and this is the place to refuse it.
    /// </remarks>
    ValueTask<PdeContainerReport> TakeAsync(string containerId, CancellationToken cancellationToken);
}

/// <summary>What a host can have a machine do with the process definition elements it has.</summary>
/// <remarks>A call that throws is answered as a failure of each element, and the exception is logged.</remarks>
public interface IPdeExecutor
{
    /// <summary>Deletes elements - S19F3.</summary>
    /// <param name="uids">Which. There is at least one.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What became of each. An element nothing is said about is answered as an error.</returns>
    ValueTask<IReadOnlyList<PdeOutcome<PdeDeleteStatus>>> DeleteAsync(IReadOnlyList<string> uids, CancellationToken cancellationToken);

    /// <summary>Finds out what the references of an element stand for - S19F15.</summary>
    /// <param name="target">The element to begin with.</param>
    /// <param name="inputMap">What the host says some of them stand for. It can be empty.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What they stand for.</returns>
    ValueTask<PdeResolution> ResolveAsync(string target, IReadOnlyList<PdeReference> inputMap, CancellationToken cancellationToken);

    /// <summary>Verifies an element - S19F17.</summary>
    /// <param name="request">Which, and how.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What was found.</returns>
    ValueTask<PdeVerificationResult> VerifyAsync(PdeVerifyRequest request, CancellationToken cancellationToken);
}
