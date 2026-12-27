// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Objects;

/// <summary>The two attributes that every object has, whoever defines the object.</summary>
/// <remarks>
/// This library answers for both, so a provider neither lists them nor reads them. Nor can a host set
/// them: an object that could be renamed by a set would be another object.
/// </remarks>
public static class ObjectAttributeNames
{
    /// <summary>What kind of object it is.</summary>
    public const string ObjectType = "ObjType";

    /// <summary>Which of them it is.</summary>
    public const string ObjectId = "ObjID";

    /// <summary>Whether a name is one of the two.</summary>
    internal static bool IsIdentity(string name) => name is ObjectType or ObjectId;
}

/// <summary>The objects at this end: what kinds there are, which exist, and what is known of each.</summary>
/// <remarks>
/// <para>
/// Stream 14 is a protocol over objects that other standards define: E87 has a carrier, E90 a substrate,
/// E94 a control job. So the objects are yours, and this is where they come in. The packages for those
/// standards bring providers of their own.
/// </para>
/// <para>
/// <strong>A provider answers small questions, and <see cref="ObjectServices"/> does the rest</strong>:
/// what an empty list means, which objects meet a condition, what an <c>OBJSPEC</c> points to, and an error
/// for each name that means nothing. Only the first four members have to be written. The others refuse
/// until you override them.
/// </para>
/// <para>
/// A name is compared as it is, capitals included. The rules for who disposes a value are on
/// <see cref="ObjectAttribute"/>.
/// </para>
/// </remarks>
public interface IObjectProvider
{
    /// <summary>What kinds of object there are.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Every type, those with no object at the moment included.</returns>
    ValueTask<IReadOnlyList<string>> GetObjectTypesAsync(CancellationToken cancellationToken);

    /// <summary>What a type's objects have.</summary>
    /// <param name="objectType">One of the types this provider has.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Every attribute, without <see cref="ObjectAttributeNames"/>.</returns>
    ValueTask<IReadOnlyList<string>> GetAttributeNamesAsync(string objectType, CancellationToken cancellationToken);

    /// <summary>Which objects of a type exist.</summary>
    /// <param name="objectType">One of the types this provider has.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The identifiers.</returns>
    ValueTask<IReadOnlyList<string>> GetInstancesAsync(string objectType, CancellationToken cancellationToken);

    /// <summary>Reads some attributes of one object.</summary>
    /// <param name="name">Which object.</param>
    /// <param name="attributes">
    /// Which attributes. <strong>Empty is none</strong>, which asks whether the object exists: a request for
    /// every attribute arrives here with their names.
    /// </param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>
    /// The attributes, one this object does not have left out. <see langword="null"/> when there is no such
    /// object.
    /// </returns>
    ValueTask<IReadOnlyList<ObjectAttribute>?> ReadAsync(
        ObjectName name,
        IReadOnlyList<string> attributes,
        CancellationToken cancellationToken);

    /// <summary>Sets some attributes of one object that exists.</summary>
    /// <param name="name">Which object.</param>
    /// <param name="attributes">The attributes and what to make them. Views: copy what is kept.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What was wrong. Empty when it is done.</returns>
    /// <remarks>
    /// <strong>All of it or none of it.</strong> Check every name and every value before writing the first,
    /// so that an object is never left between two descriptions. The default refuses each attribute as
    /// read-only, or as unknown where it is.
    /// </remarks>
    async ValueTask<IReadOnlyList<ServiceError>> WriteAsync(
        ObjectName name,
        IReadOnlyList<ObjectAttribute> attributes,
        CancellationToken cancellationToken)
        => ObjectErrors.NotSettable(
            name.ObjectType,
            attributes,
            await GetAttributeNamesAsync(name.ObjectType, cancellationToken).ConfigureAwait(false),
            settable: []);

    /// <summary>Finds the objects that belong to another object, for an <c>OBJSPEC</c> that names one.</summary>
    /// <param name="owner">The path, the outermost first. Never empty.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A provider for what is inside, or <see langword="null"/> when there is no such object.</returns>
    /// <remarks>
    /// For a machine with modules that have objects of their own. The default knows of none, so a request
    /// that is about somebody else's objects is refused rather than answered with this end's.
    /// </remarks>
    ValueTask<IObjectProvider?> FindOwnerAsync(IReadOnlyList<ObjectName> owner, CancellationToken cancellationToken)
        => ValueTask.FromResult<IObjectProvider?>(null);

    /// <summary>Makes an object - S14F9.</summary>
    /// <param name="request">What to make.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What it is called, or why it was not made.</returns>
    ValueTask<ObjectCreateResult> CreateAsync(ObjectCreateRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return ValueTask.FromResult(ObjectCreateResult.Refused(
            ObjectErrors.Unsupported($"a {request.ObjectType} is not made with S14F9")));
    }

    /// <summary>Removes an object that exists - S14F11.</summary>
    /// <param name="name">Which object.</param>
    /// <param name="attributes">What was sent with it, <see cref="ObjectAttributeNames"/> left out.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What was wrong. Empty when it is gone.</returns>
    /// <remarks>
    /// The attributes are what the host says the object is, and <see cref="ObjectServices"/> has compared
    /// them with what <see cref="ReadAsync"/> gives before it calls this. A request that they do not fit
    /// does not get here.
    /// </remarks>
    ValueTask<IReadOnlyList<ServiceError>> DeleteAsync(
        ObjectName name,
        IReadOnlyList<ObjectAttribute> attributes,
        CancellationToken cancellationToken)
        => ValueTask.FromResult<IReadOnlyList<ServiceError>>(
            [ObjectErrors.Unsupported($"a {name.ObjectType} is not removed with S14F11")]);

    /// <summary>Attaches the requestor to an object that exists - S14F13.</summary>
    /// <param name="request">Which object, and what was sent with it.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A token, or why there is none.</returns>
    ValueTask<ObjectAttachResult> AttachAsync(ObjectAttachRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return ValueTask.FromResult(ObjectAttachResult.Refused(
            ObjectErrors.Unsupported($"nothing is attached to a {request.Target.ObjectType}")));
    }

    /// <summary>Has an attached object do something - S14F15.</summary>
    /// <param name="request">Which object, what to do, and the requestor's token.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What to say of it, or why it was not done.</returns>
    ValueTask<ObjectActionResult> ActOnAttachedAsync(ObjectAttachedActionRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return ValueTask.FromResult(ObjectActionResult.Refused(
            ObjectErrors.Unsupported($"nothing is attached to a {request.Target.ObjectType}")));
    }

    /// <summary>Has an object make another do something - S14F17.</summary>
    /// <param name="request">Which object, what to do, and to what.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What to say of it, or why it was not done.</returns>
    ValueTask<ObjectActionResult> ActOnSupervisedAsync(ObjectSupervisedActionRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return ValueTask.FromResult(ObjectActionResult.Refused(
            ObjectErrors.Unsupported($"a {request.Supervisor.ObjectType} supervises nothing")));
    }

    /// <summary>Which services a type's objects have, for S14F19 - S14F25.</summary>
    /// <param name="objectType">One of the types this provider has.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The names. The default has none.</returns>
    ValueTask<IReadOnlyList<string>> GetServiceNamesAsync(string objectType, CancellationToken cancellationToken)
        => ValueTask.FromResult<IReadOnlyList<string>>([]);

    /// <summary>What a service takes - S14F27.</summary>
    /// <param name="objectType">One of the types this provider has.</param>
    /// <param name="service">One of the services that type has.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The names. The default has none.</returns>
    ValueTask<IReadOnlyList<string>> GetServiceParameterNamesAsync(
        string objectType,
        string service,
        CancellationToken cancellationToken)
        => ValueTask.FromResult<IReadOnlyList<string>>([]);

    /// <summary>Whether a service may name an object that is not there, because it makes it.</summary>
    /// <param name="objectType">One of the types this provider has.</param>
    /// <param name="service">What is wanted.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The default is <see langword="false"/>, and a request about nothing is then refused before it gets here.</returns>
    ValueTask<bool> CreatesWithServiceAsync(string objectType, string service, CancellationToken cancellationToken)
        => ValueTask.FromResult(false);

    /// <summary>Performs a service that has no message of its own - S14F19.</summary>
    /// <param name="request">Which object, what is wanted, and what with.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What came of it.</returns>
    /// <remarks>
    /// <para>
    /// One that takes long answers <see cref="ObjectServiceAcknowledgement.CompletionLater"/> and a
    /// <see cref="ObjectServiceResult.LinkId"/>, and ends with
    /// <see cref="ObjectServices.CompleteServiceAsync"/>.
    /// </para>
    /// <para>
    /// <strong>Whether a host may do this now is yours to check.</strong> This package does not depend on GEM
    /// and cannot see whether the equipment is on-line remote.
    /// </para>
    /// </remarks>
    ValueTask<ObjectServiceResult> RequestServiceAsync(ObjectServiceRequest request, CancellationToken cancellationToken)
        => ValueTask.FromResult(ObjectServiceResult.From(ObjectServiceAcknowledgement.UnknownService));
}
