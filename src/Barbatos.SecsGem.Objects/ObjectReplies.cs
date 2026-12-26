// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Objects;

/// <summary>A list of names from the other end, and how it ended: object types, or the objects of one type.</summary>
public sealed class ObjectListReply
{
    /// <summary>The names, in the order they arrived.</summary>
    public required IReadOnlyList<string> Names { get; init; }

    /// <summary>How it ended.</summary>
    public required ObjectStatus Status { get; init; }
}

/// <summary>The names that belong to one thing: a type's attributes or services, or a service's parameters.</summary>
public sealed class ObjectNameList
{
    /// <summary>What they belong to - <c>OBJTYPE</c> or <c>SVCNAME</c>.</summary>
    public required string Owner { get; init; }

    /// <summary>The names. Empty for an owner the other end does not know, which the errors then say.</summary>
    public required IReadOnlyList<string> Names { get; init; }
}

/// <summary>Names in lists, and how it ended - S14F8, S14F26 and S14F28.</summary>
public sealed class ObjectNamesReply
{
    /// <summary>A list for each owner, in the order they arrived.</summary>
    public required IReadOnlyList<ObjectNameList> Lists { get; init; }

    /// <summary>How it ended.</summary>
    public required ObjectStatus Status { get; init; }

    /// <summary>The names of one owner.</summary>
    /// <param name="owner">The type or the service.</param>
    /// <returns>Its names. Empty when the reply does not have it.</returns>
    public IReadOnlyList<string> this[string owner]
        => Lists.FirstOrDefault(list => string.Equals(list.Owner, owner, StringComparison.Ordinal))?.Names ?? [];
}

/// <summary>What the other end made - S14F10.</summary>
public sealed class ObjectCreateReply
{
    /// <summary>What to call it from now on - <c>OBJSPEC</c>. Empty when nothing was made.</summary>
    /// <remarks>As it arrived. <see cref="ObjectName.TryParse"/> takes it apart.</remarks>
    public required string ObjectSpecification { get; init; }

    /// <summary>How it ended.</summary>
    public required ObjectStatus Status { get; init; }
}

/// <summary>What came of an attach - S14F14.</summary>
public sealed class ObjectAttachReply
{
    /// <summary>What to show from now on - <c>OBJTOKEN</c>. <see langword="null"/> when there is none.</summary>
    public required uint? Token { get; init; }

    /// <summary>How it ended.</summary>
    public required ObjectStatus Status { get; init; }
}

/// <summary>What came of a generic service - S14F20.</summary>
public sealed class ObjectServiceReply
{
    /// <summary>Whether it is done, has begun, or was refused - <c>SVCACK</c>.</summary>
    public required ObjectServiceAcknowledgement Acknowledgement { get; init; }

    /// <summary>What a completion will carry - <c>LINKID</c>. <see langword="null"/> when none could be read.</summary>
    public required uint? LinkId { get; init; }

    /// <summary>What was wrong.</summary>
    public required IReadOnlyList<ServiceError> Errors { get; init; }

    /// <summary>Gets a value indicating whether it is done or has begun.</summary>
    public bool IsAccepted => Acknowledgement
        is ObjectServiceAcknowledgement.Completed
        or ObjectServiceAcknowledgement.CompletionLater;
}
