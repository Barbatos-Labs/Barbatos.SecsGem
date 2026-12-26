// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.DataSets;

/// <summary>What the stores say to an offer, and to a request for a process program.</summary>
internal sealed class DataSetStoreRules
{
    internal int MaximumDataSets
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            field = value;
        }
    } = 1000;

    internal bool AcceptsOffers { get; set; } = true;

    /// <summary>An offer replaces a data set of the same name, so only the others take up room.</summary>
    internal DataSetAcknowledgement Inquire(int others)
        => AcceptsOffers && others < MaximumDataSets ? DataSetAcknowledgement.Accepted : DataSetAcknowledgement.CannotContinue;

    internal LargeProcessProgramAcknowledgement InquireProgram(int others)
        => !AcceptsOffers ? LargeProcessProgramAcknowledgement.PermissionNotGranted
            : others < MaximumDataSets ? LargeProcessProgramAcknowledgement.Accepted
            : LargeProcessProgramAcknowledgement.MatrixOverflow;

    /// <summary>A data set of the name that is something else is not the program that was asked for.</summary>
    internal static LargeProcessProgramAcknowledgement Prepare(DataSetKind? found, DataSetKind wanted)
        => found == wanted ? LargeProcessProgramAcknowledgement.Accepted : LargeProcessProgramAcknowledgement.ProgramNotFound;

    /// <summary>Between the offer and the data set, others may have taken the room.</summary>
    internal void RequireRoom(string name, int others)
    {
        if (others >= MaximumDataSets)
        {
            throw new InvalidOperationException($"There is no room for data set '{name}': the store takes {MaximumDataSets}.");
        }
    }
}
