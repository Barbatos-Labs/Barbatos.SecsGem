// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ProcessDefinitions;

/// <summary>What is known about a process definition element - <c>PDEATTRIBUTE</c>.</summary>
/// <remarks>
/// The names are those of the header SEMI E139 gives an element, and no public source says more about them.
/// </remarks>
public enum PdeAttribute : byte
{
    /// <summary>What it is called: <c>name</c>.</summary>
    Name = 1,

    /// <summary>The group it belongs to: <c>gid</c>. The members of a group can stand in for one another.</summary>
    GroupId = 2,

    /// <summary>What that group is called: <c>groupName</c>.</summary>
    GroupName = 3,

    /// <summary>What it is for: <c>description</c>.</summary>
    Description = 4,

    /// <summary>What kind of element it is: <c>type</c>.</summary>
    Type = 5,

    /// <summary>Whether it can be run as it is: <c>executable</c>.</summary>
    Executable = 6,

    /// <summary><c>maxAntecedents</c>. It can be asked for, and it cannot be in a condition.</summary>
    MaxAntecedents = 7,

    /// <summary>When it was made: <c>createDate</c>.</summary>
    CreateDate = 8,

    /// <summary>Where it was made: <c>createNode</c>.</summary>
    CreateNode = 9,

    /// <summary>Who made it: <c>author</c>.</summary>
    Author = 10,

    /// <summary>What its user says about it: <c>userInfo</c>.</summary>
    UserInfo = 11,

    /// <summary>What the maker of the machine says about it: <c>supplierInfo</c>.</summary>
    SupplierInfo = 12,

    /// <summary><c>checksum</c>. It can be asked for, and it cannot be in a condition.</summary>
    Checksum = 13,
}

/// <summary>How an attribute has to stand to a value - <c>COMPARISONOPERATOR</c>.</summary>
/// <remarks>Said of the attribute: <see cref="LessThan"/> wants what the element has to be less than the value given.</remarks>
public enum PdeComparison : byte
{
    /// <summary>They are the same.</summary>
    EqualTo = 0,

    /// <summary>They are not the same.</summary>
    NotEqualTo = 1,

    /// <summary>The attribute is less.</summary>
    LessThan = 2,

    /// <summary>The attribute is less, or the same.</summary>
    LessThanOrEqualTo = 3,

    /// <summary>The attribute is greater.</summary>
    GreaterThan = 4,

    /// <summary>The attribute is greater, or the same.</summary>
    GreaterThanOrEqualTo = 5,

    /// <summary>The value given is somewhere in the text of the attribute.</summary>
    Contains = 6,

    /// <summary>The value given is nowhere in the text of the attribute.</summary>
    DoesNotContain = 7,
}

/// <summary>How a question for a directory went - <c>DIRRSPSTAT</c>.</summary>
public enum PdeListStatus : byte
{
    /// <summary>The directory is in the answer.</summary>
    Listed = 0,

    /// <summary>A condition is wrong.</summary>
    BadFilter = 1,

    /// <summary>An attribute that was asked for is wrong.</summary>
    BadAttribute = 2,

    /// <summary>Something else is wrong.</summary>
    OtherError = 255,
}

/// <summary>What became of an element that was to be deleted - <c>DELRSPSTAT</c>.</summary>
public enum PdeDeleteStatus : byte
{
    /// <summary>It is deleted.</summary>
    Deleted = 0,

    /// <summary>It is not there.</summary>
    NotFound = 1,

    /// <summary>It is locked.</summary>
    Locked = 2,

    /// <summary>Something else is wrong.</summary>
    OtherError = 255,
}

/// <summary>What became of an element that was asked for - <c>GETRSPSTAT</c>.</summary>
public enum PdeGetStatus : byte
{
    /// <summary>It is in the container.</summary>
    Given = 0,

    /// <summary>It is not there.</summary>
    NotFound = 1,

    /// <summary>It is locked.</summary>
    Locked = 2,

    /// <summary>It may not be given away.</summary>
    NotAllowed = 3,

    /// <summary>Something else is wrong.</summary>
    OtherError = 255,
}

/// <summary>Whether a container may be sent - <c>RTSRSPSTAT</c>.</summary>
public enum PdePermissionStatus : byte
{
    /// <summary>Send it.</summary>
    Granted = 0,

    /// <summary>There are not enough resources.</summary>
    InsufficientResources = 1,

    /// <summary>The container is too large.</summary>
    ContainerTooLarge = 2,

    /// <summary>There is not enough room to keep it.</summary>
    InsufficientStorage = 3,

    /// <summary>It is refused for another reason.</summary>
    OtherDenial = 255,
}

/// <summary>What became of an element that was sent - <c>SENDRSPSTAT</c>.</summary>
public enum PdeSendStatus : byte
{
    /// <summary>It was taken.</summary>
    Taken = 0,

    /// <summary>There were not enough resources.</summary>
    InsufficientResources = 1,

    /// <summary>It is not for anything this machine has to run it on.</summary>
    NoMatchingExecutionTarget = 2,

    /// <summary>It is there already and cannot be written over now.</summary>
    CannotOverwrite = 3,

    /// <summary>It did not pass verification.</summary>
    FailedVerification = 4,

    /// <summary>It may not be sent.</summary>
    NotAllowed = 5,

    /// <summary>Something else is wrong.</summary>
    OtherError = 255,
}

/// <summary>What came of looking up the references of an element - <c>RESPDESTAT</c>.</summary>
/// <remarks>When several of these are so, the first of them is the one to answer with.</remarks>
public enum PdeResolveStatus : byte
{
    /// <summary>All of them were found.</summary>
    Resolved = 0,

    /// <summary>The input map is wrong.</summary>
    InvalidInputMap = 1,

    /// <summary>A map is not there.</summary>
    MapNotFound = 2,

    /// <summary>A reference may not be resolved.</summary>
    ResolutionDenied = 3,

    /// <summary>What a reference names was not found.</summary>
    ReferenceNotFound = 4,

    /// <summary>The element itself is not there.</summary>
    NotFound = 5,

    /// <summary>Something else is wrong.</summary>
    OtherError = 255,
}

/// <summary>What came of verifying an element - <c>VERIFYRSPSTAT</c>.</summary>
public enum PdeVerifyStatus : byte
{
    /// <summary>It is as it should be.</summary>
    Verified = 0,

    /// <summary>The input map is wrong.</summary>
    InvalidInputMap = 1,

    /// <summary>A map is not there.</summary>
    /// <remarks>
    /// The name is this library's. Both sources say "reference not found" here and at 4 as well. In
    /// <see cref="PdeResolveStatus"/>, whose first codes are the same, 2 is a map.
    /// </remarks>
    MapNotFound = 2,

    /// <summary>A reference may not be resolved.</summary>
    ResolutionDenied = 3,

    /// <summary>What a reference names was not found.</summary>
    ReferenceNotFound = 4,

    /// <summary>The element itself is not there.</summary>
    NotFound = 5,

    /// <summary>The checksum is not that of the contents.</summary>
    ChecksumError = 6,

    /// <summary>It is not written the way it should be.</summary>
    SyntaxError = 7,

    /// <summary>What it says is wrong.</summary>
    ContentError = 8,

    /// <summary>It is not for what is to run it.</summary>
    ExecutionTargetNotMatched = 9,

    /// <summary>One of its output parameters is wrong.</summary>
    OutputParameterError = 10,

    /// <summary>Nobody looked.</summary>
    NotVerified = 11,

    /// <summary>Something else is wrong.</summary>
    OtherError = 255,
}

/// <summary>What a machine is to look at when it verifies - <c>VERIFYTYPE</c>.</summary>
public enum PdeVerification : byte
{
    /// <summary>The checksum and no more.</summary>
    Checksum = 0,

    /// <summary>Everything.</summary>
    Complete = 1,
}

/// <summary>How far a machine is to go when it verifies - <c>VERIFYDEPTH</c>.</summary>
public enum PdeVerificationDepth : byte
{
    /// <summary>The element that is named.</summary>
    TargetOnly = 0,

    /// <summary>That element and everything it refers to.</summary>
    WithReferences = 1,
}

/// <summary>The answer to a multi-block inquiry - <c>GRANT</c>.</summary>
public enum PdeGrant : byte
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
