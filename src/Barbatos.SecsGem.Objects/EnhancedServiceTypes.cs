// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Objects;

/// <summary>
/// <c>HCACK</c> - the answer to an enhanced remote command, S2F50.
/// </summary>
/// <remarks>
/// <para>
/// The same seven codes as GEM's own S2F42, spelled the same way on purpose, because a host that
/// moves between S2F41 and S2F49 is reading one item. A second enum rather than a reference to
/// <c>Barbatos.SecsGem.Gem</c>'s: this package does not depend on GEM and must not start.
/// </para>
/// <para>
/// <strong><see cref="NoSuchObject"/> is the code that only this stream can produce.</strong> It
/// is in the catalogue's <c>HCACK</c> definition, and nothing in GEM can ever return it: S2F41
/// commands the equipment, and there is only one of those. A code for "no such object" is the
/// catalogue saying out loud that a command is expected to be addressed to something.
/// </para>
/// <para>
/// <see cref="CompletionLater"/> is the one worth reading twice, as in GEM: the command was
/// accepted and has <em>not</em> finished, and completion will arrive as a collection event.
/// </para>
/// </remarks>
public enum EnhancedCommandAcknowledgement : byte
{
    /// <summary>Accepted and performed.</summary>
    Accepted = 0,

    /// <summary>There is no such command.</summary>
    InvalidCommand = 1,

    /// <summary>The command exists but cannot be performed now.</summary>
    CannotPerformNow = 2,

    /// <summary>At least one parameter is invalid - see <see cref="EnhancedCommandResult.Parameters"/>.</summary>
    InvalidParameter = 3,

    /// <summary>Accepted; completion will be signalled by a collection event.</summary>
    CompletionLater = 4,

    /// <summary>Rejected: the object is already in the condition the command asks for.</summary>
    AlreadyInDesiredCondition = 5,

    /// <summary>There is no such object to command.</summary>
    /// <remarks>The reason this stream exists, in one code. See the remarks on this enum.</remarks>
    NoSuchObject = 6,

    /// <summary>Some other answer: E5 reserves 7 to 63 for the equipment to define.</summary>
    /// <remarks>
    /// Every code from 7 upwards reads as this one, and the host logs the code that arrived - the
    /// member <c>Barbatos.SecsGem.Gem</c> already has, at
    /// the same value, for the same item. Added in the chapter that read S2F50 whole: this enum
    /// stopped at 6 while the table reserves 7 to 63, so an equipment-specific acknowledgement
    /// arrived as a cast with no name on it. Never a success, as no unnamed code is anywhere here.
    /// </remarks>
    Other = 7,
}

/// <summary>
/// <c>CEPACK</c> - what was wrong with one parameter of an enhanced remote command, S2F50.
/// </summary>
/// <remarks>
/// <strong>Not <c>CPACK</c>.</strong> S2F42 answers with that, a binary with three codes and no nought. This
/// is a <c>U1</c>, or a list where the value was one, with a nought for a parameter that was fine and a
/// fourth code.
/// </remarks>
public enum EnhancedParameterAcknowledgement : byte
{
    /// <summary>Nothing was wrong with it.</summary>
    Accepted = 0,

    /// <summary>No parameter of that name.</summary>
    NameDoesNotExist = 1,

    /// <summary>That value is not allowed.</summary>
    IllegalValue = 2,

    /// <summary>That value is not in a form this parameter takes.</summary>
    IllegalFormat = 3,

    /// <summary>There is such a parameter, and not for this command or this object.</summary>
    NotValidAsUsed = 4,

    /// <summary>Something else was wrong with it.</summary>
    /// <remarks>
    /// The first reserved code. Every reserved one reads as this, the host logging the code that
    /// arrived, and so does one the host could not read.
    /// </remarks>
    Error = 5,
}

/// <summary>Telling one object to do something - S2F49.</summary>
/// <remarks>
/// GEM's S2F41 with a <c>DATAID</c> and an <c>OBJSPEC</c> in front, which is the whole of the
/// difference and the whole of the point: a cluster tool has four chambers, and S2F41 can only
/// address the machine.
/// </remarks>
public sealed class EnhancedCommandRequest
{
    /// <summary>Which object - <c>OBJSPEC</c>.</summary>
    public required string ObjectSpecification { get; init; }

    /// <summary>What to do - <c>RCMD</c>.</summary>
    public required string Command { get; init; }

    /// <summary>The host's own correlation number - <c>DATAID</c>.</summary>
    /// <remarks>Echoed nowhere: S2F50 does not carry it. It is the host's handle on its own request.</remarks>
    public uint DataId { get; init; }

    /// <summary>What to do it with - <c>CPNAME</c> and <c>CEPVAL</c>.</summary>
    /// <remarks>
    /// A value of any format, lists of values and lists of further names with values included. For a handler
    /// they are gone when it returns; see <see cref="ObjectAttribute"/> for who owns them.
    /// </remarks>
    public IReadOnlyList<ObjectParameter> Parameters { get; init; } = [];
}

/// <summary>What happened to an enhanced remote command - S2F50.</summary>
public sealed class EnhancedCommandResult
{
    /// <summary>Whether it was done - <c>HCACK</c>.</summary>
    public required EnhancedCommandAcknowledgement Acknowledgement { get; init; }

    /// <summary>What was wrong with which parameter - <c>CPNAME</c> and <c>CEPACK</c>.</summary>
    /// <remarks>
    /// Empty for a command that had nothing wrong with it, which is what GEM's own S2F42 always
    /// sends. A list here with <see cref="Acknowledgement"/> anything but
    /// <see cref="EnhancedCommandAcknowledgement.InvalidParameter"/> is not forbidden by E5, and
    /// this library neither adds one nor takes one away.
    /// </remarks>
    public IReadOnlyList<EnhancedParameterResult> Parameters { get; init; } = [];

    /// <summary>Gets a value indicating whether the command was accepted.</summary>
    /// <remarks>
    /// True for <see cref="EnhancedCommandAcknowledgement.Accepted"/> and for
    /// <see cref="EnhancedCommandAcknowledgement.CompletionLater"/>, which is the trap this
    /// property exists to close: four is a success, and a caller testing for nought alone treats
    /// every long-running command as a failure. GEM's host side says the same thing about S2F42.
    /// </remarks>
    public bool IsAccepted => Acknowledgement
        is EnhancedCommandAcknowledgement.Accepted
        or EnhancedCommandAcknowledgement.CompletionLater;

    /// <summary>An accepted answer with nothing to say about parameters.</summary>
    /// <param name="acknowledgement">The code.</param>
    /// <returns>The result.</returns>
    public static EnhancedCommandResult From(EnhancedCommandAcknowledgement acknowledgement)
        => new() { Acknowledgement = acknowledgement };
}

/// <summary>What was wrong with one parameter - <c>CPNAME</c> and <c>CEPACK</c>.</summary>
public sealed class EnhancedParameterResult
{
    /// <summary>Which parameter - <c>CPNAME</c>. <see langword="null"/> only for a part that has none.</summary>
    public required string? Name { get; init; }

    /// <summary>What was wrong with it - <c>CEPACK</c>.</summary>
    /// <remarks>
    /// With <see cref="Parts"/> the message carries only theirs. A host that reads one finds here the first
    /// that is not <see cref="EnhancedParameterAcknowledgement.Accepted"/>.
    /// </remarks>
    public required EnhancedParameterAcknowledgement Acknowledgement { get; init; }

    /// <summary>The answer for each part of a value that was a list, in the same order. Empty for one that was not.</summary>
    /// <remarks>
    /// <c>CEPACK</c> has the shape of the <c>CEPVAL</c> it answers: a list of values is answered by a list of
    /// codes, whose parts have no name, and a list of names with values by names with codes.
    /// </remarks>
    public IReadOnlyList<EnhancedParameterResult> Parts { get; init; } = [];
}

/// <summary>
/// What this end's objects can be told to do.
/// </summary>
/// <remarks>
/// The protocol is the library's and the machine is the application's. A command is asked for inside
/// a transaction the other end is waiting on, so one that takes long is answered with
/// <see cref="EnhancedCommandAcknowledgement.CompletionLater"/> and finishes afterwards.
/// </remarks>
public interface IEnhancedServiceProvider
{
    /// <summary>Tells one object to do something - S2F49.</summary>
    /// <param name="request">Which object, what to do, and what to do it with.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The code to answer with, and anything wrong with a parameter.</returns>
    /// <remarks>
    /// <para>
    /// The default refuses with <see cref="EnhancedCommandAcknowledgement.InvalidCommand"/>, which
    /// is the honest answer from an end that serves no commands at all.
    /// </para>
    /// <para>
    /// <strong>The control state is yours to check.</strong> This package does not depend on GEM
    /// and so cannot see whether the equipment is on-line remote; an implementation that performs
    /// work must gate it the way <c>GemRemoteCommand.RequiresRemoteControl</c> does, or a host can
    /// drive a machine that a person at it has in local. (Off-line, <c>GemEquipment</c> on the same
    /// connection aborts the request before it gets here.) The E87 package says the same thing about
    /// its carrier actions, and for the same reason.
    /// </para>
    /// </remarks>
    ValueTask<EnhancedCommandResult> CommandAsync(
        EnhancedCommandRequest request,
        CancellationToken cancellationToken)
        => ValueTask.FromResult(EnhancedCommandResult.From(EnhancedCommandAcknowledgement.InvalidCommand));
}
