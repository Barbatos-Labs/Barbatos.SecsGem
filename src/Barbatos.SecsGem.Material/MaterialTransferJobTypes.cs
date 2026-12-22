// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.Material;

/// <summary>Which part a machine plays in a transfer - <c>TRROLE</c>.</summary>
/// <remarks>The primary gives the handoff commands, and the secondary carries them out and says so.</remarks>
public enum MaterialTransferRole : byte
{
    /// <summary>The one that commands.</summary>
    Primary = 1,

    /// <summary>The one that is commanded.</summary>
    Secondary = 2,
}

/// <summary>Which way the material goes, as this machine sees it - <c>TRDIR</c>.</summary>
public enum MaterialTransferDirection : byte
{
    /// <summary>It sends the material.</summary>
    Send = 1,

    /// <summary>It receives the material.</summary>
    Receive = 2,
}

/// <summary>Whether a machine moves the material or has it moved - <c>TRTYPE</c>.</summary>
public enum MaterialTransferType : byte
{
    /// <summary>It moves the material.</summary>
    Active = 1,

    /// <summary>The other one does.</summary>
    Passive = 2,
}

/// <summary>What a transfer job has reached - <c>TRJOBMS</c>.</summary>
public enum MaterialTransferJobMilestone : byte
{
    /// <summary>It has started.</summary>
    Started = 1,

    /// <summary>It is complete.</summary>
    Completed = 2,
}

/// <summary>The commands of a transfer job, as strings, because that is what they are on the wire - <c>TRCMDNAME</c>.</summary>
/// <remarks>A machine may have more. They are compared ordinally.</remarks>
public static class MaterialTransferCommands
{
    /// <summary>Take back a job that has not started.</summary>
    public const string Cancel = "CANCEL";

    /// <summary>Hold it.</summary>
    public const string Pause = "PAUSE";

    /// <summary>Go on with one that is held.</summary>
    public const string Resume = "RESUME";

    /// <summary>End it now.</summary>
    public const string Abort = "ABORT";

    /// <summary>End it in an orderly way.</summary>
    public const string Stop = "STOP";

    /// <summary>Start the handoff of a transfer that does not start by itself.</summary>
    public const string StartHandoff = "STARTHANDOFF";
}

/// <summary>A name and a value: a parameter of a command - <c>CPNAME</c> and <c>CPVAL</c>.</summary>
/// <remarks>
/// The value keeps the format it was given in, and is kept as bytes: an item belongs to the message it
/// arrived in and goes with it. <see cref="CreateValue"/> makes a new one each time.
/// </remarks>
public sealed class MaterialCommandParameter
{
    private readonly byte[] _value;

    /// <summary>Names a parameter and copies its value.</summary>
    /// <param name="name"><c>CPNAME</c>.</param>
    /// <param name="value"><c>CPVAL</c>. Copied: it stays the caller's.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="value"/> is a list.</exception>
    public MaterialCommandParameter(string name, SecsItem value)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(value);

        if (value.IsList)
        {
            throw new ArgumentException("the value of a parameter is not a list.", nameof(value));
        }

        Name = name;
        _value = value.ToByteArray();
    }

    /// <summary>Names a parameter whose value is text.</summary>
    /// <param name="name"><c>CPNAME</c>.</param>
    /// <param name="value">The text.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public MaterialCommandParameter(string name, string value)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(value);

        Name = name;

        using var item = SecsItem.A(value);
        _value = item.ToByteArray();
    }

    /// <summary>Gets the name - <c>CPNAME</c>. One that arrived as a number is its digits.</summary>
    public string Name { get; }

    /// <summary>Makes an item of the value.</summary>
    /// <returns>A new item, which the caller disposes.</returns>
    public SecsItem CreateValue() => SecsItem.Decode(_value);
}

/// <summary>One movement of one object between two machines: an atomic transfer.</summary>
/// <remarks>
/// A host gives each of the two machines a job with its own side of the movement, and the same
/// <see cref="Link"/> in both, which is how they know that they are doing the same thing.
/// </remarks>
public sealed class MaterialTransfer
{
    /// <summary>Gets what the two machines know the movement by - <c>TRLINK</c>.</summary>
    public required uint Link { get; init; }

    /// <summary>Gets this machine's port - <c>TRPORT</c>.</summary>
    public required uint Port { get; init; }

    /// <summary>Gets what is moved - <c>TROBJNAME</c>.</summary>
    public required string ObjectName { get; init; }

    /// <summary>Gets what kind of thing that is - <c>TROBJTYPE</c>. The numbers are the factory's.</summary>
    public uint ObjectType { get; init; }

    /// <summary>Gets which part this machine plays - <c>TRROLE</c>.</summary>
    public required MaterialTransferRole Role { get; init; }

    /// <summary>Gets the recipe for the handoff - <c>TRRCP</c>. Empty for none.</summary>
    /// <remarks>Between a host and a machine. The machines do not tell each other, so it is empty in S4F27.</remarks>
    public string Recipe { get; init; } = string.Empty;

    /// <summary>Gets the other machine - <c>TRPTNR</c>.</summary>
    public required string PartnerName { get; init; }

    /// <summary>Gets the other machine's port - <c>TRPTPORT</c>.</summary>
    public required uint PartnerPort { get; init; }

    /// <summary>Gets which way it goes - <c>TRDIR</c>.</summary>
    public required MaterialTransferDirection Direction { get; init; }

    /// <summary>Gets which of the two moves it - <c>TRTYPE</c>.</summary>
    public required MaterialTransferType Type { get; init; }

    /// <summary>Gets the place in this machine it comes from or goes to - <c>TRLOCATION</c>.</summary>
    public uint Location { get; init; }

    /// <summary>Gets whether the handoff starts by itself - <c>TRAUTOSTART</c>.</summary>
    /// <remarks>
    /// When not, it waits for <see cref="MaterialTransferCommands.StartHandoff"/>. Between a host and a
    /// machine, like <see cref="Recipe"/>.
    /// </remarks>
    public bool StartsAutomatically { get; init; }

    /// <summary>Returns the link, what is moved and between what.</summary>
    /// <returns>For example <c>#7 CAR-1 Send port 1 -&gt; AGV-3 port 2</c>.</returns>
    public override string ToString()
        => $"#{Link} {ObjectName} {Direction} port {Port} {(Direction is MaterialTransferDirection.Send ? "->" : "<-")} {PartnerName} port {PartnerPort}";
}

/// <summary>What a host wants moved - S4F19.</summary>
public sealed class MaterialTransferJobRequest
{
    /// <summary>Gets the <c>DATAID</c> of the inquiry before it, or nought when there was none.</summary>
    /// <remarks><see langword="null"/> on a request that arrived with one this end could not read. Nothing here depends on it.</remarks>
    public uint? DataId { get; init; } = 0;

    /// <summary>Gets what the host calls the job - <c>TRJOBNAME</c>, 80 characters at most.</summary>
    public required string JobName { get; init; }

    /// <summary>Gets the movements it is made of.</summary>
    public required IReadOnlyList<MaterialTransfer> Transfers { get; init; }
}

/// <summary>What a machine answers to a new transfer job - S4F20.</summary>
public sealed class MaterialTransferJobCreated
{
    /// <summary>Gets what the machine calls the job - <c>TRJOBID</c>, one byte.</summary>
    /// <remarks>
    /// Every later message about the job has it, and none of them the name the host gave.
    /// <see langword="null"/> for a job that was refused.
    /// </remarks>
    public byte? JobId { get; init; }

    /// <summary>Gets what the machine calls each movement - <c>TRATOMICID</c>, in the order of the request.</summary>
    public IReadOnlyList<uint> TransferIds { get; init; } = [];

    /// <summary>Gets whether there is a job now - <c>TRACK</c>.</summary>
    public required bool IsAccepted { get; init; }

    /// <summary>Gets what was wrong - <c>ERRCODE</c> and <c>ERRTEXT</c>.</summary>
    public IReadOnlyList<ServiceError> Errors { get; init; } = [];

    /// <summary>Returns the job and what was wrong.</summary>
    /// <returns>For example <c>job 3</c>, or <c>refused: 14 no such partner</c>.</returns>
    public override string ToString()
        => IsAccepted ? $"job {JobId}" : $"refused: {string.Join("; ", Errors)}";
}

/// <summary>What a machine answers to a command - S4F22.</summary>
public sealed class MaterialTransferResult
{
    /// <summary>Gets whether it was done - <c>TRACK</c>.</summary>
    public required bool IsAccepted { get; init; }

    /// <summary>Gets what was wrong - <c>ERRCODE</c> and <c>ERRTEXT</c>.</summary>
    public IReadOnlyList<ServiceError> Errors { get; init; } = [];

    /// <summary>Returns the answer and what was wrong.</summary>
    /// <returns>For example <c>accepted</c>, or <c>refused: 17 job 3 is over</c>.</returns>
    public override string ToString() => IsAccepted ? "accepted" : $"refused: {string.Join("; ", Errors)}";
}

/// <summary>A transfer job has started or is over - S4F23.</summary>
public sealed class MaterialTransferJobAlertEventArgs : EventArgs
{
    /// <summary>Gets what the machine calls the job - <c>TRJOBID</c>.</summary>
    public required byte JobId { get; init; }

    /// <summary>Gets what the host calls it - <c>TRJOBNAME</c>.</summary>
    public string JobName { get; init; } = string.Empty;

    /// <summary>Gets what it has reached - <c>TRJOBMS</c>, or <see langword="null"/> for a code with no name.</summary>
    public required MaterialTransferJobMilestone? Milestone { get; init; }

    /// <summary>Gets the code as it arrived.</summary>
    public required byte MilestoneCode { get; init; }

    /// <summary>Gets whether it went well - <c>TRACK</c>.</summary>
    public required bool IsSuccessful { get; init; }

    /// <summary>Gets what went wrong - <c>ERRCODE</c> and <c>ERRTEXT</c>.</summary>
    public IReadOnlyList<ServiceError> Errors { get; init; } = [];
}
