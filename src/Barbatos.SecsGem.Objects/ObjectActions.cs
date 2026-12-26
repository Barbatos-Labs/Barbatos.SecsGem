// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Objects;

/// <summary>What an object is told to do about a requestor - <c>OBJCMD</c>.</summary>
/// <remarks>Only one source gives these four, so the table is not confirmed. The catalogue says so too.</remarks>
public enum ObjectCommand : byte
{
    /// <summary>Attach to the requestor.</summary>
    Attach = 1,

    /// <summary>Detach from it.</summary>
    Detach = 2,

    /// <summary>Attach to it again.</summary>
    Reattach = 3,

    /// <summary>Set the attributes given.</summary>
    SetAttributes = 4,
}

/// <summary>Asking to be attached to an object, as a provider gets it - S14F13.</summary>
public sealed class ObjectAttachRequest
{
    /// <summary>Which object. The type is filled in, whether the request gave it or not.</summary>
    public required ObjectName Target { get; init; }

    /// <summary>What is sent with it.</summary>
    public IReadOnlyList<ObjectAttribute> Attributes { get; init; } = [];
}

/// <summary>What an attached object is told to do, as a provider gets it - S14F15.</summary>
public sealed class ObjectAttachedActionRequest
{
    /// <summary>Which object.</summary>
    public required ObjectName Target { get; init; }

    /// <summary>What to do - <c>OBJCMD</c>. A number with no name here is one the other end uses and the table does not have.</summary>
    public required ObjectCommand Command { get; init; }

    /// <summary>The token that <see cref="ObjectAttachResult.Token"/> gave - <c>OBJTOKEN</c>. The provider's to check.</summary>
    public required uint Token { get; init; }

    /// <summary>What is sent with it.</summary>
    public IReadOnlyList<ObjectAttribute> Attributes { get; init; } = [];
}

/// <summary>What an object is told to have another do, as a provider gets it - S14F17.</summary>
public sealed class ObjectSupervisedActionRequest
{
    /// <summary>The object that supervises.</summary>
    public required ObjectName Supervisor { get; init; }

    /// <summary>What to do - <c>OBJCMD</c>.</summary>
    public required ObjectCommand Command { get; init; }

    /// <summary>The object it is done to, as it arrived - <c>TARGETSPEC</c>. It need not be at this end.</summary>
    public required string TargetSpecification { get; init; }

    /// <summary>What is sent with it.</summary>
    public IReadOnlyList<ObjectAttribute> Attributes { get; init; } = [];
}

/// <summary>Asking for an object to exist, as a provider gets it - S14F9.</summary>
public sealed class ObjectCreateRequest
{
    /// <summary>What kind of object - <c>OBJTYPE</c>.</summary>
    public required string ObjectType { get; init; }

    /// <summary>What it is to be called: the <c>ObjID</c> attribute, or <see langword="null"/> when none was sent.</summary>
    public string? ObjectId { get; init; }

    /// <summary>What it should start out as, <c>ObjType</c> and <c>ObjID</c> left out.</summary>
    public IReadOnlyList<ObjectAttribute> Attributes { get; init; } = [];
}

/// <summary>What a provider made, or why it did not.</summary>
public sealed class ObjectCreateResult
{
    private ObjectCreateResult(string objectId, IReadOnlyList<ServiceError> errors)
    {
        ObjectId = objectId;
        Errors = errors;
    }

    /// <summary>Gets what it is called - <c>OBJID</c>. Empty when nothing was made.</summary>
    public string ObjectId { get; }

    /// <summary>Gets why nothing was made. Empty when something was.</summary>
    public IReadOnlyList<ServiceError> Errors { get; }

    /// <summary>It was made.</summary>
    /// <param name="objectId">What it is called.</param>
    /// <returns>The result.</returns>
    /// <exception cref="ArgumentException"><paramref name="objectId"/> is <see langword="null"/> or empty.</exception>
    public static ObjectCreateResult Created(string objectId)
    {
        ArgumentException.ThrowIfNullOrEmpty(objectId);

        return new ObjectCreateResult(objectId, []);
    }

    /// <summary>It was not made.</summary>
    /// <param name="errors">Why. At least one.</param>
    /// <returns>The result.</returns>
    /// <exception cref="ArgumentException">There is no error.</exception>
    public static ObjectCreateResult Refused(params ServiceError[] errors) => new(string.Empty, ObjectErrors.AtLeastOne(errors));
}

/// <summary>What came of an attach, from a provider.</summary>
public sealed class ObjectAttachResult
{
    private ObjectAttachResult(uint? token, IReadOnlyList<ObjectAttribute> attributes, IReadOnlyList<ServiceError> errors)
    {
        Token = token;
        Attributes = attributes;
        Errors = errors;
    }

    /// <summary>Gets what the requestor shows from now on - <c>OBJTOKEN</c>. <see langword="null"/> when it is not attached.</summary>
    public uint? Token { get; }

    /// <summary>Gets what the reply says of the object.</summary>
    public IReadOnlyList<ObjectAttribute> Attributes { get; }

    /// <summary>Gets why it is not attached. Empty when it is.</summary>
    public IReadOnlyList<ServiceError> Errors { get; }

    /// <summary>It is attached.</summary>
    /// <param name="token">What the requestor shows from now on.</param>
    /// <param name="attributes">What to say of the object. <see langword="null"/> for nothing.</param>
    /// <returns>The result.</returns>
    public static ObjectAttachResult Attached(uint token, IReadOnlyList<ObjectAttribute>? attributes = null)
        => new(token, attributes ?? [], []);

    /// <summary>It is not.</summary>
    /// <param name="errors">Why. At least one.</param>
    /// <returns>The result.</returns>
    /// <exception cref="ArgumentException">There is no error.</exception>
    public static ObjectAttachResult Refused(params ServiceError[] errors) => new(null, [], ObjectErrors.AtLeastOne(errors));
}

/// <summary>What came of an action, from a provider.</summary>
public sealed class ObjectActionResult
{
    private ObjectActionResult(IReadOnlyList<ObjectAttribute> attributes, IReadOnlyList<ServiceError> errors)
    {
        Attributes = attributes;
        Errors = errors;
    }

    /// <summary>Gets what the reply says of the object.</summary>
    public IReadOnlyList<ObjectAttribute> Attributes { get; }

    /// <summary>Gets why it was not done. Empty when it was.</summary>
    public IReadOnlyList<ServiceError> Errors { get; }

    /// <summary>It was done.</summary>
    /// <param name="attributes">What to say of the object. <see langword="null"/> for nothing.</param>
    /// <returns>The result.</returns>
    public static ObjectActionResult Done(IReadOnlyList<ObjectAttribute>? attributes = null) => new(attributes ?? [], []);

    /// <summary>It was not.</summary>
    /// <param name="errors">Why. At least one.</param>
    /// <returns>The result.</returns>
    /// <exception cref="ArgumentException">There is no error.</exception>
    public static ObjectActionResult Refused(params ServiceError[] errors) => new([], ObjectErrors.AtLeastOne(errors));
}
