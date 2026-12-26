// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.DataSets;

/// <summary>The data sets one end has.</summary>
/// <remarks>
/// A method that throws is answered <see cref="DataSetAcknowledgement.CannotContinue"/>, or
/// <see cref="LargeProcessProgramAcknowledgement.PermissionNotGranted"/>, and logged.
/// </remarks>
public interface IDataSetStore
{
    /// <summary>Gives a data set to the other end, which has asked to open it - S13F3.</summary>
    /// <param name="name">Which.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The data set, or why there is none.</returns>
    /// <remarks>What is given is what the other end reads to the end, whatever happens in the store meanwhile.</remarks>
    ValueTask<DataSetResult> GetAsync(string name, CancellationToken cancellationToken);

    /// <summary>Says whether a data set the other end offers is wanted - S13F1.</summary>
    /// <param name="name">Which.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The answer. On <see cref="DataSetAcknowledgement.Accepted"/>, and on nothing else, this end fetches it.</returns>
    ValueTask<DataSetAcknowledgement> InquireAsync(string name, CancellationToken cancellationToken);

    /// <summary>Says whether a process program the other end offers is wanted - S7F37 and S7F39.</summary>
    /// <param name="name">Which.</param>
    /// <param name="kind">Whether it is a formatted one.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The answer. On <see cref="LargeProcessProgramAcknowledgement.Accepted"/>, and on nothing else, this end fetches it.</returns>
    ValueTask<LargeProcessProgramAcknowledgement> InquireProgramAsync(string name, DataSetKind kind, CancellationToken cancellationToken);

    /// <summary>Has a process program ready for the other end to open - S7F41 and S7F43.</summary>
    /// <param name="name">Which.</param>
    /// <param name="kind">Whether a formatted one is wanted.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The answer. After a yes, <see cref="GetAsync"/> has to give the program under that name.</returns>
    ValueTask<LargeProcessProgramAcknowledgement> PrepareProgramAsync(string name, DataSetKind kind, CancellationToken cancellationToken);

    /// <summary>Keeps a data set that was offered, wanted, and has arrived.</summary>
    /// <param name="dataSet">All of it.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once it is kept.</returns>
    /// <remarks>
    /// Throw when it cannot be kept. The other end has no message that would tell it, so what is thrown goes to
    /// <see cref="DataSetPeer.Received"/>.
    /// </remarks>
    ValueTask SaveAsync(DataSet dataSet, CancellationToken cancellationToken);
}
