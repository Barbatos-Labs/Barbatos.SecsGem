// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;

namespace Barbatos.SecsGem.Gem;

/// <summary>ACKC7A - what a verification says about one thing in a process program.</summary>
public enum GemProcessProgramErrorCode : byte
{
    /// <summary>0 - accepted.</summary>
    Accepted = 0,

    /// <summary>1 - the program is written for another model.</summary>
    ModelInconsistent = 1,

    /// <summary>2 - the program is written for another software revision.</summary>
    SoftwareRevisionInconsistent = 2,

    /// <summary>3 - a command code the machine does not have.</summary>
    InvalidCommandCode = 3,

    /// <summary>4 - a parameter whose value the machine does not take.</summary>
    InvalidParameter = 4,

    /// <summary>5 - anything else. ERRW7 says what.</summary>
    Described = 5,

    /// <summary>6 - a code between 6 and 63, which are reserved.</summary>
    /// <remarks>What arrived is logged, and <see cref="GemProcessProgramError.Text"/> is as it came.</remarks>
    Other = 6,
}

/// <summary>One entry of S7F27: something a verification found in a process program.</summary>
public sealed class GemProcessProgramError
{
    /// <summary>Initialises an entry.</summary>
    /// <param name="code">ACKC7A.</param>
    /// <param name="commandNumber">SEQNUM, the command it is about.</param>
    /// <param name="text">ERRW7, for a person to read.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    public GemProcessProgramError(GemProcessProgramErrorCode code, ulong commandNumber, string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        Code = code;
        CommandNumber = commandNumber;
        Text = text;
    }

    /// <summary>Gets what kind of error it is, ACKC7A.</summary>
    public GemProcessProgramErrorCode Code { get; }

    /// <summary>Gets the number of the command it is about, SEQNUM.</summary>
    /// <remarks>
    /// <see cref="GemCapabilityVerifier"/> counts from one and uses nought for the program as a
    /// whole. The sources say "command number" and not where it starts, so another machine may
    /// count from nought.
    /// </remarks>
    public ulong CommandNumber { get; }

    /// <summary>Gets the words, ERRW7.</summary>
    public string Text { get; }

    /// <summary>Returns the code, the command and the words.</summary>
    /// <returns>For example <c>InvalidParameter at command 2: SETPOINT is 900, more than 400</c>.</returns>
    public override string ToString()
        => string.Create(CultureInfo.InvariantCulture, $"{Code} at command {CommandNumber}: {Text}");
}

/// <summary>What a machine found when it verified a formatted process program - S7F27's body.</summary>
public sealed class GemProcessProgramVerification
{
    /// <summary>Initialises a result.</summary>
    /// <param name="programId">PPID.</param>
    /// <param name="errors">What is wrong with the program. None when nothing is.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public GemProcessProgramVerification(string programId, IReadOnlyList<GemProcessProgramError> errors)
    {
        ArgumentNullException.ThrowIfNull(programId);
        ArgumentNullException.ThrowIfNull(errors);

        ProgramId = programId;
        Errors = [.. errors];
    }

    /// <summary>Gets the program, PPID.</summary>
    public string ProgramId { get; }

    /// <summary>Gets the entries, in the order the machine gave them.</summary>
    public IReadOnlyList<GemProcessProgramError> Errors { get; }

    /// <summary>Gets whether the program is good: there is no entry, or each says it was accepted.</summary>
    public bool IsAccepted => Errors.All(static one => one.Code == GemProcessProgramErrorCode.Accepted);

    /// <summary>Returns the program and whether it was accepted.</summary>
    /// <returns>For example <c>RECIPE-7: 2 error(s)</c>.</returns>
    public override string ToString()
        => IsAccepted ? $"{ProgramId}: accepted" : $"{ProgramId}: {Errors.Count} error(s)";
}

/// <summary>Checks a formatted process program for the machine.</summary>
/// <remarks>
/// <para>
/// A machine with one declares S7F31, by which a host has a program checked without storing it, and
/// also checks each program S7F23 stored. Either way the message is acknowledged first and the
/// result goes to the host in S7F27, from <see cref="GemEquipment.RunAsync"/>'s loop.
/// </para>
/// <para>
/// That loop also runs the state models, traces and the spool, so a check that takes long holds
/// them up. The link goes on answering meanwhile.
/// </para>
/// </remarks>
public interface IGemProcessProgramVerifier
{
    /// <summary>Checks a program.</summary>
    /// <param name="program">The program, whole.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>
    /// What is wrong with it. One that throws is reported to the host as
    /// <see cref="GemProcessProgramErrorCode.Described"/>, because the host has been told to expect
    /// a result.
    /// </returns>
    ValueTask<GemProcessProgramVerification> VerifyAsync(
        GemFormattedProcessProgram program,
        CancellationToken cancellationToken);
}

/// <summary>Checks a program against what the machine says it can do in S7F22.</summary>
/// <remarks>
/// <para>
/// It finds a program for another model or revision, a command code the machine does not have, a
/// parameter that is missing, of the wrong kind, too long, out of its limits or matching no
/// template, a required command left out, and a program over CMDMAX or BYTMAX.
/// </para>
/// <para>
/// It does not check where a command stands among the others, blocks, or resolution. The sources
/// name those fields without saying how they are read; a machine that uses them has a verifier of
/// its own, and can call this one first.
/// </para>
/// </remarks>
public sealed class GemCapabilityVerifier : IGemProcessProgramVerifier
{
    private readonly GemProcessCapabilities _capabilities;

    /// <summary>Initialises the verifier.</summary>
    /// <param name="capabilities">What the machine can do.</param>
    /// <exception cref="ArgumentNullException"><paramref name="capabilities"/> is <see langword="null"/>.</exception>
    public GemCapabilityVerifier(GemProcessCapabilities capabilities)
    {
        ArgumentNullException.ThrowIfNull(capabilities);

        _capabilities = capabilities;
    }

    /// <inheritdoc/>
    public ValueTask<GemProcessProgramVerification> VerifyAsync(
        GemFormattedProcessProgram program,
        CancellationToken cancellationToken)
        => ValueTask.FromResult(Verify(program));

    /// <summary>Checks a program.</summary>
    /// <param name="program">The program.</param>
    /// <returns>Everything wrong with it, the program as a whole first and then command by command.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="program"/> is <see langword="null"/>.</exception>
    /// <remarks>The host's half of the same check: read S7F22, and call this before S7F23.</remarks>
    public GemProcessProgramVerification Verify(GemFormattedProcessProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);

        List<GemProcessProgramError> errors = [];

        CheckWhole(program, errors);

        for (var i = 0; i < program.Commands.Count; i++)
        {
            var command = program.Commands[i];

            if (_capabilities.Find(command.Code) is not { } specification)
            {
                errors.Add(new GemProcessProgramError(
                    GemProcessProgramErrorCode.InvalidCommandCode,
                    (ulong)i + 1,
                    $"CCODE {command.Code} is not one of this machine's"));

                continue;
            }

            foreach (var text in Faults(command, specification))
            {
                errors.Add(new GemProcessProgramError(GemProcessProgramErrorCode.InvalidParameter, (ulong)i + 1, text));
            }
        }

        return new GemProcessProgramVerification(program.Id, errors);
    }

    private void CheckWhole(GemFormattedProcessProgram program, List<GemProcessProgramError> errors)
    {
        if (!string.Equals(program.ModelName, _capabilities.ModelName, StringComparison.Ordinal))
        {
            errors.Add(new GemProcessProgramError(
                GemProcessProgramErrorCode.ModelInconsistent,
                0,
                $"written for {program.ModelName}, and this is {_capabilities.ModelName}"));
        }

        if (!string.Equals(program.SoftwareRevision, _capabilities.SoftwareRevision, StringComparison.Ordinal))
        {
            errors.Add(new GemProcessProgramError(
                GemProcessProgramErrorCode.SoftwareRevisionInconsistent,
                0,
                $"written for {program.SoftwareRevision}, and this is {_capabilities.SoftwareRevision}"));
        }

        if (_capabilities.MaximumCommands > 0 && program.Commands.Count > _capabilities.MaximumCommands)
        {
            errors.Add(new GemProcessProgramError(
                GemProcessProgramErrorCode.Described,
                0,
                $"{program.Commands.Count} commands, more than {_capabilities.MaximumCommands}"));
        }

        if (_capabilities.MaximumBytes > 0
            && GemFormattedProcessProgramCodec.LengthOf(program) is var length
            && length > _capabilities.MaximumBytes)
        {
            errors.Add(new GemProcessProgramError(
                GemProcessProgramErrorCode.Described,
                0,
                $"{length} bytes, more than {_capabilities.MaximumBytes}"));
        }

        foreach (var required in _capabilities.Commands.Where(static one => one.IsRequired))
        {
            if (program.Commands.All(one => one.Code != required.Code))
            {
                errors.Add(new GemProcessProgramError(
                    GemProcessProgramErrorCode.Described,
                    0,
                    $"CCODE {required.Code} {required.Name} is required and is not there"));
            }
        }
    }

    private static IEnumerable<string> Faults(
        GemProcessProgramCommand command,
        GemProcessCommandSpecification specification)
    {
        if (command.Parameters.Count > specification.Parameters.Count)
        {
            yield return $"{command.Parameters.Count} parameters, and it takes {specification.Parameters.Count}";
        }

        for (var i = 0; i < specification.Parameters.Count; i++)
        {
            var wanted = specification.Parameters[i];

            if (i >= command.Parameters.Count)
            {
                if (wanted.IsRequired)
                {
                    yield return $"{wanted.Name} is required and is not there";
                }
            }
            else if (FaultIn(command.Parameters[i], wanted) is { } fault)
            {
                yield return $"{wanted.Name} {fault}";
            }
        }
    }

    private static string? FaultIn(GemProcessParameter given, GemProcessParameterSpecification wanted)
    {
        var kind = given.Format.IsText()
            ? GemProcessParameterKind.Text
            : given.Format == SecsFormat.Boolean ? GemProcessParameterKind.Boolean : GemProcessParameterKind.Numeric;

        if (kind != wanted.Kind)
        {
            return $"is {given.Format.GetName()}, and it is {wanted.Kind}";
        }

        if (wanted.MaximumCount > 0 && given.Count > wanted.MaximumCount)
        {
            return $"has {given.Count} values, more than {wanted.MaximumCount}";
        }

        if (kind == GemProcessParameterKind.Text)
        {
            var text = given.Text!;

            return wanted.Templates.Count == 0
                || wanted.Templates.Any(template => text.StartsWith(template, StringComparison.Ordinal))
                    ? null
                    : $"is '{text}', which matches none of its templates";
        }

        foreach (var number in given.Numbers())
        {
            if (wanted.LowerLimit?.Numbers() is [var low, ..] && !low.IsAtMost(number))
            {
                return $"is {number}, less than {low}";
            }

            if (wanted.UpperLimit?.Numbers() is [var high, ..] && !number.IsAtMost(high))
            {
                return $"is {number}, more than {high}";
            }
        }

        return null;
    }
}

/// <summary>In which forms a machine holds a process program - S7F34's body.</summary>
public sealed class GemProcessProgramAvailability
{
    /// <summary>Initialises an answer.</summary>
    /// <param name="programId">PPID.</param>
    /// <param name="unformattedLength">UNFLEN.</param>
    /// <param name="formattedLength">FRMLEN.</param>
    /// <exception cref="ArgumentNullException"><paramref name="programId"/> is <see langword="null"/>.</exception>
    public GemProcessProgramAvailability(string programId, ulong unformattedLength, ulong formattedLength)
    {
        ArgumentNullException.ThrowIfNull(programId);

        ProgramId = programId;
        UnformattedLength = unformattedLength;
        FormattedLength = formattedLength;
    }

    /// <summary>Gets the program, PPID.</summary>
    public string ProgramId { get; }

    /// <summary>Gets how long the unformatted program is, UNFLEN, or nought when there is none.</summary>
    /// <remarks>S7F5 fetches it.</remarks>
    public ulong UnformattedLength { get; }

    /// <summary>Gets how long the formatted program is, FRMLEN, or nought when there is none.</summary>
    /// <remarks>
    /// S7F25 fetches it. A machine written with this library gives the bytes S7F26's body takes;
    /// the sources name the item and do not say what it counts.
    /// </remarks>
    public ulong FormattedLength { get; }

    /// <summary>Gets whether the machine holds the program in either form.</summary>
    public bool IsAvailable => UnformattedLength > 0 || FormattedLength > 0;

    /// <summary>Returns the program and its two lengths.</summary>
    /// <returns>For example <c>RECIPE-7: unformatted 512, formatted 0</c>.</returns>
    public override string ToString() => string.Create(
        CultureInfo.InvariantCulture,
        $"{ProgramId}: unformatted {UnformattedLength}, formatted {FormattedLength}");
}

/// <summary>A machine's verification of a process program - S7F27.</summary>
public sealed class GemProcessProgramVerificationEventArgs : EventArgs
{
    internal GemProcessProgramVerificationEventArgs(GemProcessProgramVerification verification)
    {
        Verification = verification;
    }

    /// <summary>Gets what the machine found.</summary>
    public GemProcessProgramVerification Verification { get; }

    /// <summary>Returns the program and whether it was accepted.</summary>
    /// <returns>For example <c>S7F27 RECIPE-7: accepted</c>.</returns>
    public override string ToString() => $"S7F27 {Verification}";
}

/// <summary>A machine asking whether it may send a verification of many blocks - S7F29.</summary>
public sealed class GemProcessProgramVerificationInquiryEventArgs : EventArgs
{
    internal GemProcessProgramVerificationInquiryEventArgs(uint length)
    {
        Length = length;
    }

    /// <summary>Gets how long the S7F27 will be, LENGTH.</summary>
    public uint Length { get; }

    /// <summary>Gets or sets the PPGNT to answer with. Granted unless a handler says otherwise.</summary>
    public GemProcessProgramGrant Grant { get; set; } = GemProcessProgramGrant.Ok;

    /// <summary>Returns the length and the answer.</summary>
    /// <returns>For example <c>S7F29 LENGTH 900: Ok</c>.</returns>
    public override string ToString()
        => string.Create(CultureInfo.InvariantCulture, $"S7F29 LENGTH {Length}: {Grant}");
}
