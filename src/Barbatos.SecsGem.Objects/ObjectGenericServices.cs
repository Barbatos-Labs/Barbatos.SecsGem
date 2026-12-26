// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Objects;

/// <summary>What came of a generic service - <c>SVCACK</c>.</summary>
/// <remarks>Only one source gives the table, so it is not confirmed. The catalogue says so too.</remarks>
public enum ObjectServiceAcknowledgement : byte
{
    /// <summary>It is done.</summary>
    Completed = 0,

    /// <summary>There is no such service.</summary>
    UnknownService = 1,

    /// <summary>It cannot be done now.</summary>
    CannotPerformNow = 2,

    /// <summary>At least one parameter is wrong.</summary>
    InvalidParameter = 3,

    /// <summary>It has begun, and S14F21 says when it is over.</summary>
    CompletionLater = 4,

    /// <summary>It was not completed, or it is not allowed.</summary>
    NotCompleted = 5,

    /// <summary>There is no such object.</summary>
    NoSuchObject = 6,

    /// <summary>A code from 7 up, which is reserved. Never a yes.</summary>
    Other = 7,
}

/// <summary>What the end that asked for a service says when it is told the service is over - <c>DATAACK</c>.</summary>
public enum ObjectDataAcknowledgement : byte
{
    /// <summary>It is taken.</summary>
    Accepted = 0,

    /// <summary>Nobody here was waiting for it.</summary>
    UnknownDataId = 1,

    /// <summary>At least one parameter is wrong.</summary>
    InvalidParameter = 2,
}

/// <summary>The answer to a multi-block inquiry - <c>GRANT</c>.</summary>
public enum ObjectServiceGrant : byte
{
    /// <summary>Send it.</summary>
    Granted = 0,

    /// <summary>Busy: try again.</summary>
    Busy = 1,

    /// <summary>There is no space for it.</summary>
    NoSpace = 2,

    /// <summary>That <c>DATAID</c> is already in use.</summary>
    DuplicateDataId = 3,

    /// <summary>A code from 4 up, which is reserved and says nothing this library can read.</summary>
    Other = 4,
}

/// <summary>Asking an object for a service that has no message of its own - S14F19.</summary>
public sealed class ObjectServiceRequest
{
    /// <summary>Which object - <c>OBJSPEC</c>. Empty for the other end itself.</summary>
    public string ObjectSpecification { get; init; } = string.Empty;

    /// <summary>Which object the specifier names at this end.</summary>
    /// <remarks>
    /// Filled in for a provider, after the object was found. <see langword="null"/> when
    /// <see cref="ObjectSpecification"/> is empty, and ignored in a request that is sent.
    /// </remarks>
    public ObjectName? Target { get; init; }

    /// <summary>What is wanted - <c>SVCNAME</c>.</summary>
    public required string Service { get; init; }

    /// <summary>What it is wanted with - <c>SPNAME</c> and <c>SPVAL</c>.</summary>
    public IReadOnlyList<ObjectParameter> Parameters { get; init; } = [];

    /// <summary>The asking end's own number for the operation - <c>OPID</c>. A completion repeats it.</summary>
    public ulong OperationId { get; init; }

    /// <summary>The asking end's own number for the message - <c>DATAID</c>.</summary>
    public uint DataId { get; init; }
}

/// <summary>What came of a service, from a provider - S14F20.</summary>
public sealed class ObjectServiceResult
{
    /// <summary>Whether it is done, has begun, or was refused - <c>SVCACK</c>.</summary>
    public required ObjectServiceAcknowledgement Acknowledgement { get; init; }

    /// <summary>What ties a completion to this answer - <c>LINKID</c>.</summary>
    /// <remarks>
    /// Give one with <see cref="ObjectServiceAcknowledgement.CompletionLater"/>, and the same one to
    /// <see cref="ObjectServices.CompleteServiceAsync"/>. Nought where nothing follows.
    /// </remarks>
    public uint LinkId { get; init; }

    /// <summary>What the service gave - <c>SPNAME</c> and <c>SPVAL</c>.</summary>
    public IReadOnlyList<ObjectParameter> Parameters { get; init; } = [];

    /// <summary>What was wrong.</summary>
    public IReadOnlyList<ServiceError> Errors { get; init; } = [];

    /// <summary>A refusal.</summary>
    /// <param name="acknowledgement">Which.</param>
    /// <param name="errors">Why. May be none, because the code says something too.</param>
    /// <returns>The result.</returns>
    public static ObjectServiceResult From(ObjectServiceAcknowledgement acknowledgement, params ServiceError[] errors)
        => new() { Acknowledgement = acknowledgement, Errors = errors ?? [] };
}

/// <summary>That a service which began has ended - S14F21.</summary>
public sealed class ObjectServiceCompletion
{
    /// <summary>The number the asking end gave the operation - <c>OPID</c>.</summary>
    public required ulong OperationId { get; init; }

    /// <summary>The number S14F20 gave - <c>LINKID</c>.</summary>
    public required uint LinkId { get; init; }

    /// <summary>How it ended - <c>SVCACK</c>.</summary>
    public ObjectServiceAcknowledgement Acknowledgement { get; init; }

    /// <summary>What it gave - <c>SPNAME</c> and <c>SPVAL</c>.</summary>
    public IReadOnlyList<ObjectParameter> Parameters { get; init; } = [];

    /// <summary>What went wrong.</summary>
    public IReadOnlyList<ServiceError> Errors { get; init; } = [];

    /// <summary>This message's own number - <c>DATAID</c>.</summary>
    public uint DataId { get; init; }
}

/// <summary>That the other end has finished a service - S14F21.</summary>
public sealed class ObjectServiceCompletedEventArgs : EventArgs
{
    internal ObjectServiceCompletedEventArgs(ObjectServiceCompletion completion) => Completion = completion;

    /// <summary>Gets what ended and how. The parameters are gone when the handler returns.</summary>
    public ObjectServiceCompletion Completion { get; }

    /// <summary>Gets or sets what S14F22 says. <see cref="ObjectDataAcknowledgement.Accepted"/> unless a handler says otherwise.</summary>
    /// <remarks>A handler that does not know the operation says <see cref="ObjectDataAcknowledgement.UnknownDataId"/>.</remarks>
    public ObjectDataAcknowledgement Acknowledgement { get; set; }
}
