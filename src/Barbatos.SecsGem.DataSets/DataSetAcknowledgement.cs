// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.DataSets;

/// <summary>What the other end said about a data set - <c>ACKC13</c>.</summary>
public enum DataSetAcknowledgement : byte
{
    /// <summary>Yes.</summary>
    Accepted = 0,

    /// <summary>Not now. Ask again later.</summary>
    TryLater = 1,

    /// <summary>There is no data set of that name.</summary>
    UnknownDataSet = 2,

    /// <summary>The checkpoint is not one the data set has.</summary>
    IllegalCheckpoint = 3,

    /// <summary>As many data sets are open as may be.</summary>
    TooManyOpen = 4,

    /// <summary>This data set is open as many times as it may be.</summary>
    OpenTooManyTimes = 5,

    /// <summary>Nothing is open under that handle.</summary>
    NotOpen = 6,

    /// <summary>It cannot go on. This library says it for everything that no other code is for.</summary>
    CannotContinue = 7,

    /// <summary>There is nothing more to read. It answers a read, and is not a failure.</summary>
    EndOfData = 8,

    /// <summary>That handle is in use already.</summary>
    HandleInUse = 9,

    /// <summary>Something about this data set is under way already.</summary>
    PendingTransaction = 10,

    /// <summary>A code from 11 up, which is reserved. Never a yes.</summary>
    Other = 11,
}

/// <summary>What the other end said about a large process program - <c>ACKC7</c>.</summary>
/// <remarks>
/// The item is stream 7's, and so are the names of its codes. <c>Barbatos.SecsGem.Gem</c> has an enum of its
/// own for it: this package does not depend on GEM.
/// </remarks>
public enum LargeProcessProgramAcknowledgement : byte
{
    /// <summary>Yes.</summary>
    Accepted = 0,

    /// <summary>It is not allowed.</summary>
    PermissionNotGranted = 1,

    /// <summary>The length is wrong.</summary>
    LengthError = 2,

    /// <summary>There is no room for another process program.</summary>
    MatrixOverflow = 3,

    /// <summary>There is no process program of that name.</summary>
    ProgramNotFound = 4,

    /// <summary>That is not supported.</summary>
    ModeUnsupported = 5,

    /// <summary>It will be done later. A yes, but not one to begin on.</summary>
    WillBePerformedLater = 6,

    /// <summary>A code from 7 up, which is reserved. Never a yes.</summary>
    Other = 7,
}
