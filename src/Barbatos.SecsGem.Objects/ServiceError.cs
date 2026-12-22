// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;

namespace Barbatos.SecsGem.Objects;

/// <summary>One thing that is wrong, as a service of the material standards says it.</summary>
/// <remarks>
/// <para>
/// An <c>ERRCODE</c> and an <c>ERRTEXT</c>. Replies in streams 3, 5, 14, 15, 16 and 17 carry a list of
/// them beside an acknowledgement, so one reply can say several things and each of them why.
/// </para>
/// <para>
/// The code is a number and not an enum, because a machine may define its own:
/// <see cref="ServiceErrorCodes"/> has the ones that mean something to everybody.
/// </para>
/// </remarks>
public sealed class ServiceError
{
    /// <summary>Says what is wrong.</summary>
    /// <param name="code"><c>ERRCODE</c>. See <see cref="ServiceErrorCodes"/>. <see langword="null"/> gives none.</param>
    /// <param name="text"><c>ERRTEXT</c>, for a person to read. May be empty.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    public ServiceError(uint? code, string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        Code = code;
        Text = text;
    }

    /// <summary>Gets <c>ERRCODE</c>, or <see langword="null"/> when none was given or it could not be read.</summary>
    public uint? Code { get; }

    /// <summary>Gets <c>ERRTEXT</c>, for a person to read. May be empty.</summary>
    public string Text { get; }

    /// <summary>Returns the code and the text.</summary>
    /// <returns>For example <c>3 no such job</c>, or <c>no code</c> where there is none.</returns>
    public override string ToString()
        => $"{Code?.ToString(CultureInfo.InvariantCulture) ?? "no code"} {Text}".TrimEnd();
}

/// <summary>The codes of <c>ERRCODE</c> that have a meaning.</summary>
/// <remarks>
/// Up to 50 they are the item's general ones, and from 32768 the ones for actions. What is left out is
/// the end of that second group, which is about clients and transfers this library does not serve.
/// </remarks>
public static class ServiceErrorCodes
{
    /// <summary>Nothing is wrong.</summary>
    public const uint None = 0;

    /// <summary>An object named in an object specifier is not known.</summary>
    public const uint UnknownObjectInSpecifier = 1;

    /// <summary>The target is of a type that is not known.</summary>
    public const uint UnknownTargetObjectType = 2;

    /// <summary>There is no object of that name.</summary>
    public const uint UnknownObjectInstance = 3;

    /// <summary>There is no attribute of that name.</summary>
    public const uint UnknownAttributeName = 4;

    /// <summary>The attribute can be read and not written.</summary>
    public const uint ReadOnlyAttribute = 5;

    /// <summary>The object type is not known.</summary>
    public const uint UnknownObjectType = 6;

    /// <summary>The attribute does not take that value.</summary>
    public const uint InvalidAttributeValue = 7;

    /// <summary>The message could not be read.</summary>
    public const uint SyntaxError = 8;

    /// <summary>A verification failed.</summary>
    public const uint VerificationError = 9;

    /// <summary>A validation failed.</summary>
    public const uint ValidationError = 10;

    /// <summary>Another object already has that name.</summary>
    public const uint ObjectIdentifierInUse = 11;

    /// <summary>The parameters are not specified as they should be.</summary>
    public const uint ParametersImproperlySpecified = 12;

    /// <summary>Something that is needed was not given.</summary>
    public const uint InsufficientParameters = 13;

    /// <summary>The option asked for is not supported.</summary>
    public const uint UnsupportedOption = 14;

    /// <summary>The machine is busy.</summary>
    public const uint Busy = 15;

    /// <summary>It is not available for processing.</summary>
    public const uint NotAvailableForProcessing = 16;

    /// <summary>The command is not one the current state takes.</summary>
    public const uint CommandNotValidForState = 17;

    /// <summary>No material was altered.</summary>
    public const uint NoMaterialAltered = 18;

    /// <summary>Some of the material was processed.</summary>
    public const uint MaterialPartiallyProcessed = 19;

    /// <summary>All of the material was processed.</summary>
    public const uint AllMaterialProcessed = 20;

    /// <summary>Something is wrong with the recipe specification.</summary>
    public const uint RecipeSpecificationError = 21;

    /// <summary>It failed while processing.</summary>
    public const uint FailedDuringProcessing = 22;

    /// <summary>It failed while not processing.</summary>
    public const uint FailedWhileNotProcessing = 23;

    /// <summary>It failed because there was no material.</summary>
    public const uint FailedForLackOfMaterial = 24;

    /// <summary>The job was aborted.</summary>
    public const uint JobAborted = 25;

    /// <summary>The job was stopped.</summary>
    public const uint JobStopped = 26;

    /// <summary>The job was cancelled.</summary>
    public const uint JobCancelled = 27;

    /// <summary>The selected recipe cannot be changed.</summary>
    public const uint CannotChangeSelectedRecipe = 28;

    /// <summary>The event is not known.</summary>
    public const uint UnknownEvent = 29;

    /// <summary>The report identifier is taken.</summary>
    public const uint DuplicateReportId = 30;

    /// <summary>The data report is not known.</summary>
    public const uint UnknownDataReport = 31;

    /// <summary>The data report is not linked.</summary>
    public const uint DataReportNotLinked = 32;

    /// <summary>The trace report is not known.</summary>
    public const uint UnknownTraceReport = 33;

    /// <summary>The trace identifier is taken.</summary>
    public const uint DuplicateTraceId = 34;

    /// <summary>There are too many data reports.</summary>
    public const uint TooManyDataReports = 35;

    /// <summary>The sample period is out of range.</summary>
    public const uint SamplePeriodOutOfRange = 36;

    /// <summary>The group size is too large.</summary>
    public const uint GroupSizeTooLarge = 37;

    /// <summary>The recovery action is not valid now.</summary>
    public const uint RecoveryActionInvalid = 38;

    /// <summary>Another recovery is in progress.</summary>
    public const uint BusyWithAnotherRecovery = 39;

    /// <summary>No recovery is in progress.</summary>
    public const uint NoActiveRecovery = 40;

    /// <summary>The recovery failed.</summary>
    public const uint RecoveryFailed = 41;

    /// <summary>The recovery was aborted.</summary>
    public const uint RecoveryAborted = 42;

    /// <summary>A table element is not valid.</summary>
    public const uint InvalidTableElement = 43;

    /// <summary>A table element is not known.</summary>
    public const uint UnknownTableElement = 44;

    /// <summary>It is predefined and cannot be deleted.</summary>
    public const uint CannotDeletePredefined = 45;

    /// <summary>A token is not valid.</summary>
    public const uint InvalidToken = 46;

    /// <summary>A parameter is not valid.</summary>
    public const uint InvalidParameter = 47;

    /// <summary>There is no such load port.</summary>
    public const uint LoadPortDoesNotExist = 48;

    /// <summary>The load port is in use.</summary>
    public const uint LoadPortInUse = 49;

    /// <summary>The carrier is not there.</summary>
    public const uint MissingCarrier = 50;

    /// <summary>The first of the codes a machine may define for itself, which run to <see cref="LastUserDefined"/>.</summary>
    public const uint FirstUserDefined = 64;

    /// <summary>The last of the codes a machine may define for itself.</summary>
    public const uint LastUserDefined = 32767;

    /// <summary>It will be done at the earliest opportunity.</summary>
    public const uint WillBePerformed = 32768;

    /// <summary>It cannot be done now.</summary>
    public const uint CannotPerformNow = 32769;

    /// <summary>It failed because of errors.</summary>
    public const uint FailedDueToErrors = 32770;

    /// <summary>There is no such command.</summary>
    public const uint InvalidCommand = 32771;
}
