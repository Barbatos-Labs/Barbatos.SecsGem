// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Subsystems;

/// <summary>What a subsystem does when a host asks: one method for each of the eight messages.</summary>
/// <remarks>
/// <para>
/// <strong>Every answer can refuse.</strong> A subsystem that has no tags to write, or no 2D codes, answers
/// those methods with <see cref="SubsystemResult.CommunicationError"/>, which is what a reader says to a
/// request it does not take - a target it does not have included.
/// </para>
/// <para>Each is called while the host waits, so none of them should take long.</para>
/// </remarks>
public interface ISubsystemService
{
    /// <summary>Reads attributes - S18F1.</summary>
    /// <param name="targetId">Of what - <c>TARGETID</c>.</param>
    /// <param name="attributeIds">Which - <c>ATTRID</c>. <strong>An empty list is every one</strong>, and leaves out what is not supported.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The values, one for each that was asked for.</returns>
    ValueTask<SubsystemAttributeValues> ReadAttributesAsync(
        string targetId,
        IReadOnlyList<string> attributeIds,
        CancellationToken cancellationToken);

    /// <summary>Writes attributes - S18F3.</summary>
    /// <param name="targetId">Of what - <c>TARGETID</c>.</param>
    /// <param name="attributes">Which, and what to write. The values are the transaction's.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it ended. There is one result for all of them, so write all or none.</returns>
    ValueTask<SubsystemReply> WriteAttributesAsync(
        string targetId,
        IReadOnlyList<SubsystemAttribute> attributes,
        CancellationToken cancellationToken);

    /// <summary>Reads data from a tag - S18F5.</summary>
    /// <param name="request">Which data.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The bytes.</returns>
    ValueTask<SubsystemData> ReadDataAsync(SubsystemDataRequest request, CancellationToken cancellationToken);

    /// <summary>Writes data to a tag - S18F7.</summary>
    /// <param name="write">The bytes, and where they go.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it ended.</returns>
    ValueTask<SubsystemReply> WriteDataAsync(SubsystemDataWrite write, CancellationToken cancellationToken);

    /// <summary>Reads an identifier - S18F9.</summary>
    /// <param name="targetId">With which head - <c>TARGETID</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The identifier.</returns>
    ValueTask<SubsystemIdentifier> ReadIdAsync(string targetId, CancellationToken cancellationToken);

    /// <summary>Writes an identifier - S18F11.</summary>
    /// <param name="targetId">With which head - <c>TARGETID</c>.</param>
    /// <param name="id">The identifier - <c>MID</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it ended.</returns>
    ValueTask<SubsystemReply> WriteIdAsync(string targetId, string id, CancellationToken cancellationToken);

    /// <summary>Carries out a command - S18F13.</summary>
    /// <param name="command">The command. Its parameters are the transaction's.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it ended.</returns>
    ValueTask<SubsystemReply> CommandAsync(SubsystemCommand command, CancellationToken cancellationToken);

    /// <summary>Reads a 2D code and what state it is in - S18F15.</summary>
    /// <param name="targetId">With which reader - <c>TARGETID</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The identifier, and the condition of the code.</returns>
    ValueTask<SubsystemCodeCondition> ReadCodeConditionAsync(string targetId, CancellationToken cancellationToken);
}
