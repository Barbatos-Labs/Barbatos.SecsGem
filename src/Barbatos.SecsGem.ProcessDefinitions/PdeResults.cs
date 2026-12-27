// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ProcessDefinitions;

/// <summary>What became of one element.</summary>
/// <typeparam name="TStatus">The codes this service has. Nought is that it went well, in each of them.</typeparam>
/// <param name="Uid">Which element - <c>UID</c>.</param>
/// <param name="Status">How it went. A code with no name is as it came.</param>
/// <param name="Text">More about that - <c>STATUSTXT</c>. At most eighty characters are sent.</param>
public sealed record PdeOutcome<TStatus>(string Uid, TStatus Status, string Text = "")
    where TStatus : struct, Enum
{
    /// <summary>Gets a value indicating whether it went well.</summary>
    public bool IsSuccessful => EqualityComparer<TStatus>.Default.Equals(Status, default);
}

/// <summary>The elements somebody asked for, on their way in a container - S19F6 and F8.</summary>
/// <remarks>
/// The container is a data set. Its name is <see cref="ContainerId"/>, and stream 13 moves it: whoever asked
/// opens it under that name and reads it.
/// </remarks>
public sealed class PdeContainer
{
    /// <summary>What the container is called - <c>TCID</c>. <see langword="null"/> when none of the elements is in one.</summary>
    public string? ContainerId { get; init; }

    /// <summary>What became of each element that was asked for.</summary>
    public required IReadOnlyList<PdeOutcome<PdeGetStatus>> Outcomes { get; init; }

    /// <summary>Gets a value indicating whether every element is in the container.</summary>
    public bool IsComplete => Outcomes.Count > 0 && Outcomes.All(static one => one.IsSuccessful);
}

/// <summary>Whether a container may be sent - S19F10.</summary>
/// <param name="Status">The answer - <c>RTSRSPSTAT</c>.</param>
/// <param name="Text">More about that - <c>STATUSTXT</c>. At most eighty characters are sent.</param>
public sealed record PdePermission(PdePermissionStatus Status, string Text = "")
{
    /// <summary>Gets the answer that it may.</summary>
    public static PdePermission Granted { get; } = new(PdePermissionStatus.Granted);

    /// <summary>Gets a value indicating whether it may be sent.</summary>
    public bool IsGranted => Status is PdePermissionStatus.Granted;
}

/// <summary>What became of one element that arrived in a container.</summary>
/// <param name="Uid">Which element - <c>UID</c>.</param>
/// <param name="Status">Whether it was taken - <c>SENDRSPSTAT</c>.</param>
/// <param name="Verification">What came of verifying it - <c>VERIFYRSPSTAT</c>. A machine always verifies.</param>
/// <param name="Text">More about that - <c>STATUSTXT</c>. At most eighty characters are sent.</param>
public sealed record PdeReceived(
    string Uid,
    PdeSendStatus Status = PdeSendStatus.Taken,
    PdeVerifyStatus Verification = PdeVerifyStatus.NotVerified,
    string Text = "");

/// <summary>What became of the elements in a container, from whoever read it - S19F13.</summary>
public sealed class PdeContainerReport
{
    /// <summary>Which container - <c>TCID</c>. <see langword="null"/> when the report did not say.</summary>
    /// <remarks>One source prints this report with the container and the result in front, and one without them.</remarks>
    public string? ContainerId { get; init; }

    /// <summary>How the whole of it went - <c>SENDRESULT</c>. <see langword="null"/> when nobody said.</summary>
    /// <remarks>
    /// "Overall success or failure" is all that any source says, and none says which number is which. Nought is
    /// that it went well in every other code of this stream. <see cref="Elements"/> says the same without a doubt.
    /// </remarks>
    public byte? Result { get; init; }

    /// <summary>What became of each element that was in the container.</summary>
    public required IReadOnlyList<PdeReceived> Elements { get; init; }

    /// <summary>Gets a value indicating whether every element was taken.</summary>
    public bool IsSuccessful => Elements.Count > 0 && Elements.All(static one => one.Status is PdeSendStatus.Taken);
}

/// <summary>What a reference between elements stands for.</summary>
/// <param name="Reference">The reference: the identifier of an element, or of a group - <c>PDEREF</c>.</param>
/// <param name="Resolution">The element that is meant - <c>RESOLUTION</c>.</param>
/// <remarks>
/// An element can refer to a group, whose members can stand in for one another. A map says which member it is
/// this time.
/// </remarks>
public sealed record PdeReference(string Reference, string Resolution);

/// <summary>What the references of an element stand for on this machine - S19F16.</summary>
public sealed class PdeResolution
{
    /// <summary>The references that were resolved, and to what.</summary>
    public IReadOnlyList<PdeReference> Map { get; init; } = [];

    /// <summary>What came of each element that was looked at.</summary>
    public IReadOnlyList<PdeOutcome<PdeResolveStatus>> Outcomes { get; init; } = [];

    /// <summary>Gets a value indicating whether nothing went wrong. It is so when there was nothing to resolve, too.</summary>
    public bool IsSuccessful => Outcomes.All(static one => one.IsSuccessful);
}

/// <summary>What a machine is to verify - S19F17.</summary>
public sealed class PdeVerifyRequest
{
    /// <summary>The element to begin with - <c>TARGETPDE</c>.</summary>
    public required string Target { get; init; }

    /// <summary>What its references stand for. With none, that is for the machine to find out.</summary>
    public IReadOnlyList<PdeReference> InputMap { get; init; } = [];

    /// <summary>What to look at - <c>VERIFYTYPE</c>.</summary>
    public PdeVerification Verification { get; init; } = PdeVerification.Complete;

    /// <summary>How far to go - <c>VERIFYDEPTH</c>.</summary>
    public PdeVerificationDepth Depth { get; init; } = PdeVerificationDepth.WithReferences;
}

/// <summary>What a machine found - S19F18.</summary>
public sealed class PdeVerificationResult
{
    /// <summary>Whether nothing is wrong - <c>VERIFYSUCCESS</c>.</summary>
    public required bool IsSuccessful { get; init; }

    /// <summary>What came of each element that was looked at.</summary>
    public IReadOnlyList<PdeOutcome<PdeVerifyStatus>> Outcomes { get; init; } = [];
}

/// <summary>What <see cref="PdePeer.Reported"/> carries.</summary>
/// <param name="report">What the other end says.</param>
public sealed class PdeContainerReportedEventArgs(PdeContainerReport report) : EventArgs
{
    /// <summary>Gets what the other end says about a container it read.</summary>
    public PdeContainerReport Report { get; } = report ?? throw new ArgumentNullException(nameof(report));
}
