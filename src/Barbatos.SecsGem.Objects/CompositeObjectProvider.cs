// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Objects;

/// <summary>Several object providers behind one.</summary>
/// <remarks>
/// <para>
/// A machine that does E87 and E90 has carriers from one package and substrates from another, and a
/// connection has one <see cref="ObjectServices"/>. <c>AddObjectProvider</c> puts what it is given behind
/// one of these.
/// </para>
/// <para>
/// A question about a type goes to the provider that has the type. Two may have the same one: then their
/// objects are listed together, and each question about an object goes to the provider that has it, the
/// first where both do.
/// </para>
/// </remarks>
public sealed class CompositeObjectProvider : IObjectProvider
{
    private readonly IObjectProvider[] _providers;

    /// <summary>Puts several providers behind one.</summary>
    /// <param name="providers">The providers, asked in order.</param>
    /// <exception cref="ArgumentNullException"><paramref name="providers"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="providers"/> is empty, or has a <see langword="null"/>.</exception>
    public CompositeObjectProvider(params IObjectProvider[] providers)
    {
        ArgumentNullException.ThrowIfNull(providers);

        if (providers.Length == 0 || Array.IndexOf(providers, null) >= 0)
        {
            throw new ArgumentException("At least one provider is needed, and none of them null.", nameof(providers));
        }

        _providers = [.. providers];
    }

    /// <summary>Gets the providers this one asks, in order.</summary>
    public IReadOnlyList<IObjectProvider> Providers => _providers;

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<string>> GetObjectTypesAsync(CancellationToken cancellationToken)
        => GatherAsync(_providers, provider => provider.GetObjectTypesAsync(cancellationToken));

    /// <inheritdoc/>
    public async ValueTask<IReadOnlyList<string>> GetAttributeNamesAsync(string objectType, CancellationToken cancellationToken)
        => await GatherAsync(
            await HavingAsync(objectType, cancellationToken).ConfigureAwait(false),
            provider => provider.GetAttributeNamesAsync(objectType, cancellationToken)).ConfigureAwait(false);

    /// <inheritdoc/>
    public async ValueTask<IReadOnlyList<string>> GetInstancesAsync(string objectType, CancellationToken cancellationToken)
        => await GatherAsync(
            await HavingAsync(objectType, cancellationToken).ConfigureAwait(false),
            provider => provider.GetInstancesAsync(objectType, cancellationToken)).ConfigureAwait(false);

    /// <inheritdoc/>
    public async ValueTask<IReadOnlyList<ObjectAttribute>?> ReadAsync(
        ObjectName name,
        IReadOnlyList<string> attributes,
        CancellationToken cancellationToken)
    {
        foreach (var provider in await HavingAsync(name.ObjectType, cancellationToken).ConfigureAwait(false))
        {
            if (await provider.ReadAsync(name, attributes, cancellationToken).ConfigureAwait(false) is { } read)
            {
                return read;
            }
        }

        return null;
    }

    /// <inheritdoc/>
    public async ValueTask<IReadOnlyList<ServiceError>> WriteAsync(
        ObjectName name,
        IReadOnlyList<ObjectAttribute> attributes,
        CancellationToken cancellationToken)
        => await HolderAsync(name, cancellationToken).ConfigureAwait(false) is { } holder
            ? await holder.WriteAsync(name, attributes, cancellationToken).ConfigureAwait(false)
            : [ObjectErrors.UnknownInstance(name.ObjectType, name.ObjectId)];

    /// <inheritdoc/>
    public async ValueTask<IObjectProvider?> FindOwnerAsync(IReadOnlyList<ObjectName> owner, CancellationToken cancellationToken)
    {
        foreach (var provider in _providers)
        {
            if (await provider.FindOwnerAsync(owner, cancellationToken).ConfigureAwait(false) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Asked of each provider that has the type, until one makes it. One that does not make objects says
    /// <see cref="ServiceErrorCodes.UnsupportedOption"/>, and only that passes the request on.
    /// </remarks>
    public async ValueTask<ObjectCreateResult> CreateAsync(ObjectCreateRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var result = ObjectCreateResult.Refused(ObjectErrors.UnknownType(request.ObjectType));

        foreach (var provider in await HavingAsync(request.ObjectType, cancellationToken).ConfigureAwait(false))
        {
            result = await provider.CreateAsync(request, cancellationToken).ConfigureAwait(false);

            if (result.Errors is not [{ Code: ServiceErrorCodes.UnsupportedOption }])
            {
                return result;
            }
        }

        return result;
    }

    /// <inheritdoc/>
    public async ValueTask<IReadOnlyList<ServiceError>> DeleteAsync(
        ObjectName name,
        IReadOnlyList<ObjectAttribute> attributes,
        CancellationToken cancellationToken)
        => await HolderAsync(name, cancellationToken).ConfigureAwait(false) is { } holder
            ? await holder.DeleteAsync(name, attributes, cancellationToken).ConfigureAwait(false)
            : [ObjectErrors.UnknownInstance(name.ObjectType, name.ObjectId)];

    /// <inheritdoc/>
    public async ValueTask<ObjectAttachResult> AttachAsync(ObjectAttachRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return await HolderAsync(request.Target, cancellationToken).ConfigureAwait(false) is { } holder
            ? await holder.AttachAsync(request, cancellationToken).ConfigureAwait(false)
            : ObjectAttachResult.Refused(ObjectErrors.UnknownInstance(request.Target.ObjectType, request.Target.ObjectId));
    }

    /// <inheritdoc/>
    public async ValueTask<ObjectActionResult> ActOnAttachedAsync(
        ObjectAttachedActionRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return await HolderAsync(request.Target, cancellationToken).ConfigureAwait(false) is { } holder
            ? await holder.ActOnAttachedAsync(request, cancellationToken).ConfigureAwait(false)
            : ObjectActionResult.Refused(ObjectErrors.UnknownInstance(request.Target.ObjectType, request.Target.ObjectId));
    }

    /// <inheritdoc/>
    public async ValueTask<ObjectActionResult> ActOnSupervisedAsync(
        ObjectSupervisedActionRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return await HolderAsync(request.Supervisor, cancellationToken).ConfigureAwait(false) is { } holder
            ? await holder.ActOnSupervisedAsync(request, cancellationToken).ConfigureAwait(false)
            : ObjectActionResult.Refused(ObjectErrors.UnknownInstance(request.Supervisor.ObjectType, request.Supervisor.ObjectId));
    }

    /// <inheritdoc/>
    public async ValueTask<IReadOnlyList<string>> GetServiceNamesAsync(string objectType, CancellationToken cancellationToken)
        => await GatherAsync(
            await HavingAsync(objectType, cancellationToken).ConfigureAwait(false),
            provider => provider.GetServiceNamesAsync(objectType, cancellationToken)).ConfigureAwait(false);

    /// <inheritdoc/>
    public async ValueTask<IReadOnlyList<string>> GetServiceParameterNamesAsync(
        string objectType,
        string service,
        CancellationToken cancellationToken)
        => await GatherAsync(
            await HavingAsync(objectType, cancellationToken).ConfigureAwait(false),
            provider => provider.GetServiceParameterNamesAsync(objectType, service, cancellationToken)).ConfigureAwait(false);

    /// <inheritdoc/>
    public async ValueTask<bool> CreatesWithServiceAsync(string objectType, string service, CancellationToken cancellationToken)
        => await CreatorAsync(objectType, service, cancellationToken).ConfigureAwait(false) is not null;

    /// <inheritdoc/>
    /// <remarks>
    /// One about no object goes to each provider in turn, until one knows the service.
    /// </remarks>
    public async ValueTask<ObjectServiceResult> RequestServiceAsync(
        ObjectServiceRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Target is { } target)
        {
            var holder = await HolderAsync(target, cancellationToken).ConfigureAwait(false)
                ?? await CreatorAsync(target.ObjectType, request.Service, cancellationToken).ConfigureAwait(false);

            return holder is not null
                ? await holder.RequestServiceAsync(request, cancellationToken).ConfigureAwait(false)
                : ObjectServiceResult.From(
                    ObjectServiceAcknowledgement.NoSuchObject,
                    ObjectErrors.UnknownInstance(target.ObjectType, target.ObjectId));
        }

        foreach (var provider in _providers)
        {
            var result = await provider.RequestServiceAsync(request, cancellationToken).ConfigureAwait(false);

            if (result.Acknowledgement is not ObjectServiceAcknowledgement.UnknownService)
            {
                return result;
            }
        }

        return ObjectServiceResult.From(ObjectServiceAcknowledgement.UnknownService);
    }

    private static async ValueTask<IReadOnlyList<string>> GatherAsync(
        IEnumerable<IObjectProvider> providers,
        Func<IObjectProvider, ValueTask<IReadOnlyList<string>>> ask)
    {
        List<string> all = [];

        foreach (var provider in providers)
        {
            all.AddRange((await ask(provider).ConfigureAwait(false)).Except(all, StringComparer.Ordinal).ToArray());
        }

        return all;
    }

    /// <summary>The providers that have a type.</summary>
    private async ValueTask<IReadOnlyList<IObjectProvider>> HavingAsync(string objectType, CancellationToken cancellationToken)
    {
        List<IObjectProvider> having = [];

        foreach (var provider in _providers)
        {
            var types = await provider.GetObjectTypesAsync(cancellationToken).ConfigureAwait(false);

            if (types.Contains(objectType, StringComparer.Ordinal))
            {
                having.Add(provider);
            }
        }

        return having;
    }

    /// <summary>The provider that makes an object of a type with a service.</summary>
    private async ValueTask<IObjectProvider?> CreatorAsync(string objectType, string service, CancellationToken cancellationToken)
    {
        foreach (var provider in await HavingAsync(objectType, cancellationToken).ConfigureAwait(false))
        {
            if (await provider.CreatesWithServiceAsync(objectType, service, cancellationToken).ConfigureAwait(false))
            {
                return provider;
            }
        }

        return null;
    }

    /// <summary>The provider that has an object.</summary>
    private async ValueTask<IObjectProvider?> HolderAsync(ObjectName name, CancellationToken cancellationToken)
    {
        foreach (var provider in await HavingAsync(name.ObjectType, cancellationToken).ConfigureAwait(false))
        {
            if (await provider.ReadAsync(name, [], cancellationToken).ConfigureAwait(false) is not null)
            {
                return provider;
            }
        }

        return null;
    }
}
