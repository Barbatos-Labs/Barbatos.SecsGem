// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.Material;

/// <summary>Which message of a handoff between two machines it is. The values are the function numbers.</summary>
/// <remarks>S4F27 is not among them. It says what the handoff is, and the others are about one by its number.</remarks>
public enum MaterialTransferNotice
{
    /// <summary>S4F29 - the primary commands something.</summary>
    Command = 29,

    /// <summary>S4F31 - the secondary has done it, or could not.</summary>
    CommandComplete = 31,

    /// <summary>S4F33 - one end says how the handoff ended.</summary>
    Verified = 33,

    /// <summary>S4F35 - one end wants to take back that it is ready.</summary>
    CancelRequest = 35,

    /// <summary>S4F37 - the other end answers that.</summary>
    CancelAnswer = 37,

    /// <summary>S4F39 - one end wants everything to stop.</summary>
    HaltRequest = 39,

    /// <summary>S4F41 - the other end answers that.</summary>
    HaltAnswer = 41,
}

/// <summary>The answer to a machine that takes back that it is ready - <c>HOCANCELACK</c>.</summary>
public enum MaterialTransferCancelAcknowledgement : byte
{
    /// <summary>Agreed.</summary>
    Accepted = 0,

    /// <summary>There is no handoff with that <c>TRLINK</c>.</summary>
    UnknownLink = 1,

    /// <summary>Too late: the handoff has started.</summary>
    AlreadyStarted = 2,

    /// <summary>A code from 3 up, which no table has.</summary>
    /// <remarks>Read, and not one to send.</remarks>
    Other = 3,
}

/// <summary>The answer to a machine that wants everything to stop - <c>HOHALTACK</c>.</summary>
public enum MaterialTransferHaltAcknowledgement : byte
{
    /// <summary>Agreed.</summary>
    Accepted = 0,

    /// <summary>There is no handoff with that <c>TRLINK</c>.</summary>
    UnknownLink = 1,

    /// <summary>A code from 2 up, which no table has.</summary>
    /// <remarks>Read, and not one to send.</remarks>
    Other = 2,
}

/// <summary>The other machine is ready for a handoff - S4F27.</summary>
public sealed class MaterialTransferReadyEventArgs : EventArgs
{
    /// <summary>Gets what that machine is called - <c>EQNAME</c>.</summary>
    public required string EquipmentName { get; init; }

    /// <summary>Gets the movement, as <em>that</em> machine sees it: its port, its role, its direction.</summary>
    /// <remarks>Two members of it are between a host and a machine and are not in this message: <c>Recipe</c> and <c>StartsAutomatically</c>.</remarks>
    public required MaterialTransfer Transfer { get; init; }
}

/// <summary>One message of a handoff between two machines - S4F29 to S4F41.</summary>
/// <remarks><see cref="Notice"/> says which. What that message does not have is empty or <see langword="null"/>.</remarks>
public sealed class MaterialTransferNoticeEventArgs : EventArgs
{
    /// <summary>Gets which message it is.</summary>
    public required MaterialTransferNotice Notice { get; init; }

    /// <summary>Gets which handoff - <c>TRLINK</c>.</summary>
    public required uint Link { get; init; }

    /// <summary>Gets which command - <c>MCINDEX</c>, for a command and its completion.</summary>
    public uint? Index { get; init; }

    /// <summary>Gets what is commanded - <c>HOCMDNAME</c>, for a command.</summary>
    public string Command { get; init; } = string.Empty;

    /// <summary>Gets what comes with it, for a command.</summary>
    public IReadOnlyList<MaterialCommandParameter> Parameters { get; init; } = [];

    /// <summary>Gets whether it went well - <c>HOACK</c>, for a completion and a verification.</summary>
    public bool? IsSuccessful { get; init; }

    /// <summary>Gets what went wrong - <c>ERRCODE</c> and <c>ERRTEXT</c>, beside <see cref="IsSuccessful"/>.</summary>
    public IReadOnlyList<ServiceError> Errors { get; init; } = [];

    /// <summary>Gets the answer to a cancel.</summary>
    public MaterialTransferCancelAcknowledgement? CancelAcknowledgement { get; init; }

    /// <summary>Gets the answer to a halt.</summary>
    public MaterialTransferHaltAcknowledgement? HaltAcknowledgement { get; init; }

    /// <summary>Returns the message and which handoff it is about.</summary>
    /// <returns>For example <c>Command #7</c>.</returns>
    public override string ToString() => $"{Notice} #{Link}";
}
