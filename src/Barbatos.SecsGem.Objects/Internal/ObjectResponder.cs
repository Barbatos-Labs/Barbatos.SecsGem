// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Internal;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Objects;

/// <summary>Answers the requests of stream 14 and S1F19 out of a provider.</summary>
/// <remarks>
/// What is the same for every kind of object is here, so that a provider cannot get it wrong: an empty list
/// is every one, a name that means nothing is an error and not a gap, and a body that cannot be read is
/// answered rather than guessed at.
/// </remarks>
internal sealed class ObjectResponder
{
    private readonly IObjectProvider _provider;
    private readonly ILogger _logger;

    internal ObjectResponder(IObjectProvider provider, ILogger logger)
    {
        _provider = provider;
        _logger = logger;
    }

    /// <summary>Builds the body that answers a request, or <see langword="null"/> for one this is not for.</summary>
    internal async ValueTask<SecsItem?> AnswerAsync(byte stream, byte function, SecsItem? body, CancellationToken cancellationToken)
    {
        try
        {
            return (stream, function) switch
            {
                (1, 19) => await DataAsync(body, cancellationToken).ConfigureAwait(false),
                (14, 1) => await GetAsync(body, cancellationToken).ConfigureAwait(false),
                (14, 3) => await SetAsync(body, cancellationToken).ConfigureAwait(false),
                (14, 5) => await TypesAsync(body, cancellationToken).ConfigureAwait(false),
                (14, 7) => await AttributeNamesAsync(body, cancellationToken).ConfigureAwait(false),
                (14, 9) => await CreateAsync(body, cancellationToken).ConfigureAwait(false),
                (14, 11) => await DeleteAsync(body, cancellationToken).ConfigureAwait(false),
                (14, 13) => await AttachAsync(body, cancellationToken).ConfigureAwait(false),
                (14, 15) => await ActOnAttachedAsync(body, cancellationToken).ConfigureAwait(false),
                (14, 17) => await ActOnSupervisedAsync(body, cancellationToken).ConfigureAwait(false),
                (14, 19) => await ServiceAsync(body, cancellationToken).ConfigureAwait(false),
                (14, 25) => await ServiceNamesAsync(body, cancellationToken).ConfigureAwait(false),
                (14, 27) => await ServiceParameterNamesAsync(body, cancellationToken).ConfigureAwait(false),
                _ => null,
            };
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A provider that throws is a bug in the application, and no reason to drop a link that serves
            // everything else. The host is told, because what the provider had done by then is not known.
            _logger.LogError(exception, "The object provider threw on S{S}F{F}.", stream, function);

            return Refusal(stream, function, new ServiceError(ServiceErrorCodes.FailedDueToErrors, "the request failed at this end"));
        }
    }

    // ------------------------------------------------------- S14F1 to S14F8

    private async ValueTask<SecsItem> GetAsync(SecsItem? body, CancellationToken cancellationToken)
    {
        if (body is not { IsList: true, Count: 5 }
            || !ObjectCodec.TryReadText(body.Items[0], out var specification)
            || !ObjectCodec.TryReadName(body.Items[1], out var objectType)
            || !ObjectCodec.TryReadNames(body.Items[2], out var objectIds)
            || !ObjectCodec.TryReadQualifiers(body.Items[3], out var qualifiers)
            || !ObjectCodec.TryReadNames(body.Items[4], out var wanted))
        {
            return Unreadable(14, 1);
        }

        ErrorList errors = new();
        List<ObjectAttributeValues> values = [];

        if (await FindTypeAsync(specification, objectType, errors, cancellationToken).ConfigureAwait(false) is { } found)
        {
            // Said here as well as below, because there may be no object to say it of.
            CheckNames(found, [.. wanted, .. qualifiers.Select(static one => one.Name)], errors);

            var ids = await IdsAsync(found, objectIds, cancellationToken).ConfigureAwait(false);

            foreach (var objectId in ids)
            {
                var name = new ObjectName(objectType, objectId);

                if (!await MeetsAsync(found, name, qualifiers, errors, cancellationToken).ConfigureAwait(false))
                {
                    continue;
                }

                if (await ReadAsync(found, name, wanted.Count == 0 ? found.Names : wanted, cancellationToken)
                        .ConfigureAwait(false) is { } read)
                {
                    CheckRead(objectType, wanted, read, errors);
                    values.Add(new ObjectAttributeValues { ObjectId = objectId, Attributes = read });
                }
                else if (objectIds.Count > 0)
                {
                    // One that was listed and has gone since was not asked for by name.
                    errors.Add(ObjectErrors.UnknownInstance(objectType, objectId));
                }
            }
        }

        return SecsItem.L(ObjectCodec.Values(values), ObjectCodec.Status(errors.All));
    }

    private async ValueTask<SecsItem> SetAsync(SecsItem? body, CancellationToken cancellationToken)
    {
        if (body is not { IsList: true, Count: 4 }
            || !ObjectCodec.TryReadText(body.Items[0], out var specification)
            || !ObjectCodec.TryReadName(body.Items[1], out var objectType)
            || !ObjectCodec.TryReadNames(body.Items[2], out var objectIds)
            || !ObjectCodec.TryReadAttributes(body.Items[3], out var attributes))
        {
            return Unreadable(14, 3);
        }

        ErrorList errors = new();
        List<ObjectAttributeValues> values = [];

        if (attributes.Count == 0)
        {
            errors.Add(new ServiceError(ServiceErrorCodes.InsufficientParameters, "no attribute was given to set"));
        }
        else if (await FindTypeAsync(specification, objectType, errors, cancellationToken).ConfigureAwait(false) is { } found)
        {
            var identity = attributes.Where(static one => ObjectAttributeNames.IsIdentity(one.Name)).ToList();

            foreach (var one in identity)
            {
                errors.Add(ObjectErrors.ReadOnly(one.Name));
            }

            foreach (var objectId in await IdsAsync(found, objectIds, cancellationToken).ConfigureAwait(false))
            {
                var name = new ObjectName(objectType, objectId);

                if (await ReadAsync(found, name, [], cancellationToken).ConfigureAwait(false) is null)
                {
                    errors.Add(ObjectErrors.UnknownInstance(objectType, objectId));
                    values.Add(new ObjectAttributeValues { ObjectId = objectId, Attributes = [] });
                    continue;
                }

                // An object takes the whole set or none of it, and a set that renames it is none.
                if (identity.Count == 0)
                {
                    errors.AddRange(await found.Provider.WriteAsync(name, attributes, cancellationToken).ConfigureAwait(false));
                }

                // What it is now, so that a host sees what became of a set that was refused.
                var now = await ReadAsync(
                    found,
                    name,
                    [.. attributes.Select(static one => one.Name).Distinct(StringComparer.Ordinal)],
                    cancellationToken).ConfigureAwait(false);

                values.Add(new ObjectAttributeValues { ObjectId = objectId, Attributes = now ?? [] });
            }
        }

        return SecsItem.L(ObjectCodec.Values(values), ObjectCodec.Status(errors.All));
    }

    private async ValueTask<SecsItem> TypesAsync(SecsItem? body, CancellationToken cancellationToken)
    {
        var specification = string.Empty;

        if (body is not null && !ObjectCodec.TryReadText(body, out specification))
        {
            return Unreadable(14, 5);
        }

        ErrorList errors = new();
        IReadOnlyList<string> types = await FindOwnerAsync(specification, errors, cancellationToken).ConfigureAwait(false) is { } owner
            ? await owner.GetObjectTypesAsync(cancellationToken).ConfigureAwait(false)
            : [];

        return SecsItem.L(ObjectCodec.Names(types, "OBJTYPE"), ObjectCodec.Status(errors.All));
    }

    private ValueTask<SecsItem> AttributeNamesAsync(SecsItem? body, CancellationToken cancellationToken)
        => NamesByTypeAsync(
            7,
            body,
            "ATTRID",
            async (owner, objectType) => WithIdentity(
                await owner.GetAttributeNamesAsync(objectType, cancellationToken).ConfigureAwait(false)),
            cancellationToken);

    private ValueTask<SecsItem> ServiceNamesAsync(SecsItem? body, CancellationToken cancellationToken)
        => NamesByTypeAsync(
            25,
            body,
            "SVCNAME",
            (owner, objectType) => owner.GetServiceNamesAsync(objectType, cancellationToken),
            cancellationToken);

    /// <summary>S14F7 and S14F25: names for each type asked for, or for every type.</summary>
    private async ValueTask<SecsItem> NamesByTypeAsync(
        byte function,
        SecsItem? body,
        string item,
        Func<IObjectProvider, string, ValueTask<IReadOnlyList<string>>> ask,
        CancellationToken cancellationToken)
    {
        if (body is not { IsList: true, Count: 2 }
            || !ObjectCodec.TryReadText(body.Items[0], out var specification)
            || !ObjectCodec.TryReadNames(body.Items[1], out var asked))
        {
            return Unreadable(14, function);
        }

        ErrorList errors = new();
        List<ObjectNameList> lists = [];

        if (await FindOwnerAsync(specification, errors, cancellationToken).ConfigureAwait(false) is { } owner)
        {
            var types = await owner.GetObjectTypesAsync(cancellationToken).ConfigureAwait(false);

            foreach (var objectType in asked.Count == 0 ? types : asked)
            {
                var isKnown = types.Contains(objectType, StringComparer.Ordinal);

                if (!isKnown)
                {
                    errors.Add(ObjectErrors.UnknownType(objectType));
                }

                lists.Add(new ObjectNameList
                {
                    Owner = objectType,
                    Names = isKnown ? await ask(owner, objectType).ConfigureAwait(false) : [],
                });
            }
        }

        return SecsItem.L(ObjectCodec.NameLists(lists, "OBJTYPE", item), ObjectCodec.Status(errors.All));
    }

    private async ValueTask<SecsItem> ServiceParameterNamesAsync(SecsItem? body, CancellationToken cancellationToken)
    {
        if (body is not { IsList: true, Count: 3 }
            || !ObjectCodec.TryReadText(body.Items[0], out var specification)
            || !ObjectCodec.TryReadName(body.Items[1], out var objectType)
            || !ObjectCodec.TryReadNames(body.Items[2], out var asked))
        {
            return Unreadable(14, 27);
        }

        ErrorList errors = new();
        List<ObjectNameList> lists = [];

        if (await FindTypeAsync(specification, objectType, errors, cancellationToken).ConfigureAwait(false) is { } found)
        {
            var services = await found.Provider.GetServiceNamesAsync(objectType, cancellationToken).ConfigureAwait(false);

            foreach (var service in asked.Count == 0 ? services : asked)
            {
                var isKnown = services.Contains(service, StringComparer.Ordinal);

                if (!isKnown)
                {
                    errors.Add(ObjectErrors.Unsupported($"{objectType} has no service {service}"));
                }

                lists.Add(new ObjectNameList
                {
                    Owner = service,
                    Names = isKnown
                        ? await found.Provider.GetServiceParameterNamesAsync(objectType, service, cancellationToken).ConfigureAwait(false)
                        : [],
                });
            }
        }

        return SecsItem.L(ObjectCodec.NameLists(lists, "SVCNAME", "SPNAME"), ObjectCodec.Status(errors.All));
    }

    // ------------------------------------------------------ S14F9 to S14F18

    private async ValueTask<SecsItem> CreateAsync(SecsItem? body, CancellationToken cancellationToken)
    {
        if (body is not { IsList: true, Count: 3 }
            || !ObjectCodec.TryReadText(body.Items[0], out var specification)
            || !ObjectCodec.TryReadName(body.Items[1], out var objectType)
            || !ObjectCodec.TryReadAttributes(body.Items[2], out var attributes))
        {
            return Unreadable(14, 9);
        }

        ErrorList errors = new();

        if (await FindTypeAsync(specification, objectType, errors, cancellationToken).ConfigureAwait(false) is not { } found
            || !TryReadIdentity(attributes, out var givenType, out var objectId, errors)
            || !Agrees(ObjectAttributeNames.ObjectType, givenType, objectType, errors))
        {
            return Refusal(14, 9, errors.All);
        }

        var result = await found.Provider.CreateAsync(
            new ObjectCreateRequest
            {
                ObjectType = objectType,
                ObjectId = objectId,
                Attributes = WithoutIdentity(attributes),
            },
            cancellationToken).ConfigureAwait(false);

        if (result.Errors.Count > 0)
        {
            return Refusal(14, 9, result.Errors);
        }

        var name = new ObjectName(objectType, result.ObjectId);

        // Asked for again, because an object may bring attributes that its type had none of until now.
        var made = await DescribeAsync(found.Provider, name, cancellationToken).ConfigureAwait(false);

        return SecsItem.L(
            SecsItem.A(ObjectName.Format([.. found.Owner, name])).Named("OBJSPEC"),
            ObjectCodec.Attributes(made),
            ObjectCodec.Status([]));
    }

    private async ValueTask<SecsItem> DeleteAsync(SecsItem? body, CancellationToken cancellationToken)
    {
        if (body is not { IsList: true, Count: 2 }
            || !ObjectCodec.TryReadText(body.Items[0], out var specification)
            || !ObjectCodec.TryReadAttributes(body.Items[1], out var attributes))
        {
            return Unreadable(14, 11);
        }

        ErrorList errors = new();

        if (!TryReadIdentity(attributes, out var objectType, out var objectId, errors))
        {
            return Refusal(14, 11, errors.All);
        }

        // An object may be named by the two attributes instead of the specifier, which some hosts leave empty.
        var target = specification.Length == 0 && objectId is not null
            ? await FindObjectAsync(_provider, [], new ObjectName(objectType ?? string.Empty, objectId), errors, cancellationToken).ConfigureAwait(false)
            : await FindTargetAsync(specification, errors, cancellationToken).ConfigureAwait(false);

        if (target is not { } found
            || !Agrees(ObjectAttributeNames.ObjectType, objectType, found.Name.ObjectType, errors)
            || !Agrees(ObjectAttributeNames.ObjectId, objectId, found.Name.ObjectId, errors))
        {
            return Refusal(14, 11, errors.All);
        }

        // Read before it is gone: the reply says what was removed, and the request what the host thinks it is.
        var was = await DescribeAsync(found.Provider, found.Name, cancellationToken).ConfigureAwait(false);
        var conditions = WithoutIdentity(attributes);
        var known = await found.Provider.GetAttributeNamesAsync(found.Name.ObjectType, cancellationToken).ConfigureAwait(false);

        foreach (var condition in conditions)
        {
            if (!known.Contains(condition.Name, StringComparer.Ordinal))
            {
                errors.Add(ObjectErrors.UnknownAttribute(found.Name.ObjectType, condition.Name));
            }
            else if (Find(was, condition.Name) is not { } value || ItemComparison.AreEqual(value, condition.Value) is not true)
            {
                errors.Add(new ServiceError(
                    ServiceErrorCodes.ParametersImproperlySpecified,
                    $"the {condition.Name} given is not the one that {found.Name} has"));
            }
        }

        if (errors.All.Count > 0)
        {
            foreach (var one in was)
            {
                one.Value.Dispose();
            }

            return Refusal(14, 11, errors.All);
        }

        var refused = await found.Provider.DeleteAsync(found.Name, conditions, cancellationToken).ConfigureAwait(false);

        return refused.Count > 0
            ? Refusal(14, 11, refused)
            : SecsItem.L(ObjectCodec.Attributes(was), ObjectCodec.Status([]));
    }

    private async ValueTask<SecsItem> AttachAsync(SecsItem? body, CancellationToken cancellationToken)
    {
        if (body is not { IsList: true, Count: 2 }
            || !ObjectCodec.TryReadText(body.Items[0], out var specification)
            || !ObjectCodec.TryReadAttributes(body.Items[1], out var attributes))
        {
            return Unreadable(14, 13);
        }

        ErrorList errors = new();

        if (await FindTargetAsync(specification, errors, cancellationToken).ConfigureAwait(false) is not { } found)
        {
            return Refusal(14, 13, errors.All);
        }

        var result = await found.Provider
            .AttachAsync(new ObjectAttachRequest { Target = found.Name, Attributes = attributes }, cancellationToken)
            .ConfigureAwait(false);

        return SecsItem.L(
            (result.Token is { } token ? SecsItem.U4(token) : SecsItem.U4()).Named("OBJTOKEN"),
            ObjectCodec.Attributes(result.Attributes),
            ObjectCodec.Status(result.Errors));
    }

    private async ValueTask<SecsItem> ActOnAttachedAsync(SecsItem? body, CancellationToken cancellationToken)
    {
        // The token is matched, so one that cannot be read as itself is not a token.
        if (body is not { IsList: true, Count: 4 }
            || !ObjectCodec.TryReadText(body.Items[0], out var specification)
            || !ServiceReplyItems.TryReadUnsigned(body.Items[1], byte.MaxValue, out var command)
            || !ServiceReplyItems.TryReadUnsigned(body.Items[2], uint.MaxValue, out var token)
            || !ObjectCodec.TryReadAttributes(body.Items[3], out var attributes))
        {
            return Unreadable(14, 15);
        }

        ErrorList errors = new();

        return await FindTargetAsync(specification, errors, cancellationToken).ConfigureAwait(false) is { } found
            ? ActionReply(await found.Provider.ActOnAttachedAsync(
                new ObjectAttachedActionRequest
                {
                    Target = found.Name,
                    Command = (ObjectCommand)command,
                    Token = (uint)token,
                    Attributes = attributes,
                },
                cancellationToken).ConfigureAwait(false))
            : Refusal(14, 15, errors.All);
    }

    private async ValueTask<SecsItem> ActOnSupervisedAsync(SecsItem? body, CancellationToken cancellationToken)
    {
        if (body is not { IsList: true, Count: 4 }
            || !ObjectCodec.TryReadText(body.Items[0], out var specification)
            || !ServiceReplyItems.TryReadUnsigned(body.Items[1], byte.MaxValue, out var command)
            || !ObjectCodec.TryReadText(body.Items[2], out var target)
            || !ObjectCodec.TryReadAttributes(body.Items[3], out var attributes))
        {
            return Unreadable(14, 17);
        }

        ErrorList errors = new();

        return await FindTargetAsync(specification, errors, cancellationToken).ConfigureAwait(false) is { } found
            ? ActionReply(await found.Provider.ActOnSupervisedAsync(
                new ObjectSupervisedActionRequest
                {
                    Supervisor = found.Name,
                    Command = (ObjectCommand)command,
                    TargetSpecification = target,
                    Attributes = attributes,
                },
                cancellationToken).ConfigureAwait(false))
            : Refusal(14, 17, errors.All);
    }

    private static SecsItem ActionReply(ObjectActionResult result)
        => SecsItem.L(ObjectCodec.Attributes(result.Attributes), ObjectCodec.Status(result.Errors));

    // -------------------------------------------------------------- S14F19

    private async ValueTask<SecsItem> ServiceAsync(SecsItem? body, CancellationToken cancellationToken)
    {
        if (body is not { IsList: true, Count: 5 }
            || !ServiceReplyItems.TryReadUnsigned(body.Items[0], uint.MaxValue, out var dataId)
            || !ServiceReplyItems.TryReadUnsigned(body.Items[1], ulong.MaxValue, out var operationId)
            || !ObjectCodec.TryReadText(body.Items[2], out var specification)
            || !ObjectCodec.TryReadName(body.Items[3], out var service)
            || !ObjectCodec.TryReadParameters(body.Items[4], out var parameters))
        {
            return Unreadable(14, 19);
        }

        ErrorList errors = new();
        IObjectProvider? provider = _provider;
        ObjectName? target = null;

        if (specification.Length > 0)
        {
            var found = await FindTargetAsync(specification, errors, cancellationToken).ConfigureAwait(false);

            provider = found?.Provider;
            target = found?.Name;

            // One that is not there may be what the service is to make.
            if (found is null
                && ObjectName.TryParse(specification, out var path)
                && path is [{ ObjectType.Length: > 0 } missing]
                && await _provider.CreatesWithServiceAsync(missing.ObjectType, service, cancellationToken).ConfigureAwait(false))
            {
                provider = _provider;
                target = missing;
            }
        }

        return ServiceReply(provider is null
            ? ObjectServiceResult.From(ObjectServiceAcknowledgement.NoSuchObject, [.. errors.All])
            : await provider.RequestServiceAsync(
                new ObjectServiceRequest
                {
                    DataId = (uint)dataId,
                    OperationId = operationId,
                    ObjectSpecification = specification,
                    Target = target,
                    Service = service,
                    Parameters = parameters,
                },
                cancellationToken).ConfigureAwait(false));
    }

    /// <summary>S14F20, with the code in both of the places it has.</summary>
    private static SecsItem ServiceReply(ObjectServiceResult result)
        => SecsItem.L(
            SecsItem.B((byte)result.Acknowledgement).Named("SVCACK"),
            SecsItem.U4(result.LinkId).Named("LINKID"),
            ObjectCodec.Parameters(result.Parameters, "SPNAME"),
            SecsItem.L(SecsItem.B((byte)result.Acknowledgement).Named("SVCACK"), ServiceReplyItems.Errors(result.Errors)));

    // --------------------------------------------------------------- S1F19

    /// <summary>S1F19: values with no names, in the order they were asked for.</summary>
    /// <remarks>
    /// The place is all that says what a value is, so none is ever left out: an object there is none of has
    /// an empty row, and an attribute there is none of an empty value.
    /// </remarks>
    private async ValueTask<SecsItem> DataAsync(SecsItem? body, CancellationToken cancellationToken)
    {
        if (body is not { IsList: true, Count: 3 }
            || !ObjectCodec.TryReadName(body.Items[0], out var objectType)
            || !ObjectCodec.TryReadNames(body.Items[1], out var objectIds)
            || !ObjectCodec.TryReadNames(body.Items[2], out var wanted))
        {
            return Unreadable(1, 19);
        }

        ErrorList errors = new();
        List<SecsItem> rows = [];

        if (await FindTypeAsync(string.Empty, objectType, errors, cancellationToken).ConfigureAwait(false) is { } found)
        {
            CheckNames(found, wanted, errors);

            var names = wanted.Count == 0 ? found.Names : wanted;

            foreach (var objectId in await IdsAsync(found, objectIds, cancellationToken).ConfigureAwait(false))
            {
                var read = await ReadAsync(found, new ObjectName(objectType, objectId), names, cancellationToken).ConfigureAwait(false);

                if (read is null)
                {
                    errors.Add(ObjectErrors.UnknownInstance(objectType, objectId));
                }
                else
                {
                    CheckRead(objectType, wanted, read, errors);
                }

                rows.Add(read is null
                    ? SecsItem.L()
                    : SecsItem.L([.. names.Select(name => Find(read, name) ?? SecsItem.A(string.Empty))]));
            }
        }

        return SecsItem.L(SecsItem.L([.. rows]), ServiceReplyItems.Errors(errors.All));
    }

    // ---------------------------------------------------------- finding things

    /// <summary>A type at this end or inside another object, with everything its objects have.</summary>
    private sealed record FoundType(
        IObjectProvider Provider,
        IReadOnlyList<ObjectName> Owner,
        string ObjectType,
        IReadOnlyList<string> Names);

    private readonly record struct FoundObject(IObjectProvider Provider, ObjectName Name);

    private async ValueTask<FoundType?> FindTypeAsync(
        string specification,
        string objectType,
        ErrorList errors,
        CancellationToken cancellationToken)
    {
        if (await FindOwnerAsync(specification, errors, cancellationToken).ConfigureAwait(false) is not { } provider
            || !ObjectName.TryParse(specification, out var owner))
        {
            return null;
        }

        var types = await provider.GetObjectTypesAsync(cancellationToken).ConfigureAwait(false);

        if (!types.Contains(objectType, StringComparer.Ordinal))
        {
            errors.Add(ObjectErrors.UnknownType(objectType));
            return null;
        }

        return new FoundType(
            provider,
            owner,
            objectType,
            WithIdentity(await provider.GetAttributeNamesAsync(objectType, cancellationToken).ConfigureAwait(false)));
    }

    /// <summary>The provider of what is inside the object a specifier names, or this end's own for none.</summary>
    private async ValueTask<IObjectProvider?> FindOwnerAsync(string specification, ErrorList errors, CancellationToken cancellationToken)
    {
        if (specification.Length == 0)
        {
            return _provider;
        }

        if (!ObjectName.TryParse(specification, out var path))
        {
            errors.Add(new ServiceError(ServiceErrorCodes.SyntaxError, $"{specification} is not an object specifier"));
            return null;
        }

        return await FindInsideAsync(path, errors, cancellationToken).ConfigureAwait(false);
    }

    private async ValueTask<IObjectProvider?> FindInsideAsync(
        IReadOnlyList<ObjectName> path,
        ErrorList errors,
        CancellationToken cancellationToken)
    {
        var inside = await _provider.FindOwnerAsync(path, cancellationToken).ConfigureAwait(false);

        if (inside is null)
        {
            errors.Add(new ServiceError(
                ServiceErrorCodes.UnknownObjectInSpecifier,
                $"nothing at this end is inside {ObjectName.Format([.. path])}"));
        }

        return inside;
    }

    /// <summary>The object a specifier names, for a service that is about one.</summary>
    private async ValueTask<FoundObject?> FindTargetAsync(string specification, ErrorList errors, CancellationToken cancellationToken)
    {
        if (!ObjectName.TryParse(specification, out var path))
        {
            errors.Add(new ServiceError(ServiceErrorCodes.SyntaxError, $"{specification} is not an object specifier"));
            return null;
        }

        if (path.Count == 0)
        {
            errors.Add(new ServiceError(ServiceErrorCodes.InsufficientParameters, "no object was named"));
            return null;
        }

        IReadOnlyList<ObjectName> owner = [.. path.Take(path.Count - 1)];
        var provider = owner.Count == 0
            ? _provider
            : await FindInsideAsync(owner, errors, cancellationToken).ConfigureAwait(false);

        return provider is null
            ? null
            : await FindObjectAsync(provider, owner, path[^1], errors, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>An object by its name, and by its identifier alone where only one type has it.</summary>
    private static async ValueTask<FoundObject?> FindObjectAsync(
        IObjectProvider provider,
        IReadOnlyList<ObjectName> owner,
        ObjectName name,
        ErrorList errors,
        CancellationToken cancellationToken)
    {
        var types = await provider.GetObjectTypesAsync(cancellationToken).ConfigureAwait(false);

        if (name.ObjectType.Length > 0 && !types.Contains(name.ObjectType, StringComparer.Ordinal))
        {
            errors.Add(ObjectErrors.UnknownType(name.ObjectType));
            return null;
        }

        List<ObjectName> found = [];

        foreach (var objectType in name.ObjectType.Length > 0 ? [name.ObjectType] : types)
        {
            var candidate = name with { ObjectType = objectType };

            if (await provider.ReadAsync(candidate, [], cancellationToken).ConfigureAwait(false) is not null)
            {
                found.Add(candidate);
            }
        }

        switch (found)
        {
            case [var one]:
                return new FoundObject(provider, one);

            case []:
                errors.Add(ObjectErrors.UnknownInstance(name.ObjectType, name.ObjectId));
                return null;

            default:
                errors.Add(new ServiceError(
                    ServiceErrorCodes.UnknownTargetObjectType,
                    $"{name.ObjectId} is more than one object: {string.Join(", ", found)}"));
                return null;
        }
    }

    // ----------------------------------------------------------- reading things

    private static async ValueTask<IReadOnlyList<string>> IdsAsync(
        FoundType found,
        List<string> asked,
        CancellationToken cancellationToken)
        => asked.Count > 0
            ? asked
            : await found.Provider.GetInstancesAsync(found.ObjectType, cancellationToken).ConfigureAwait(false);

    /// <summary>Reads attributes in the order they are named, the two that every object has included.</summary>
    private static async ValueTask<IReadOnlyList<ObjectAttribute>?> ReadAsync(
        FoundType found,
        ObjectName name,
        IReadOnlyList<string> names,
        CancellationToken cancellationToken)
        => await ReadAsync(found.Provider, name, names, cancellationToken).ConfigureAwait(false);

    private static async ValueTask<IReadOnlyList<ObjectAttribute>?> ReadAsync(
        IObjectProvider provider,
        ObjectName name,
        IReadOnlyList<string> names,
        CancellationToken cancellationToken)
    {
        // Once each: a value belongs to one place in one message, so a name said twice cannot have it twice.
        string[] distinct = [.. names.Distinct(StringComparer.Ordinal)];
        string[] wanted = [.. distinct.Where(static one => !ObjectAttributeNames.IsIdentity(one))];

        if (await provider.ReadAsync(name, wanted, cancellationToken).ConfigureAwait(false) is not { } read)
        {
            return null;
        }

        List<ObjectAttribute> ordered = new(distinct.Length);

        foreach (var one in distinct)
        {
            var value = one switch
            {
                ObjectAttributeNames.ObjectType => SecsItem.A(name.ObjectType),
                ObjectAttributeNames.ObjectId => SecsItem.A(name.ObjectId),
                _ => Find(read, one),
            };

            if (value is not null)
            {
                ordered.Add(new ObjectAttribute { Name = one, Value = value });
            }
        }

        return ordered;
    }

    private static async ValueTask<IReadOnlyList<ObjectAttribute>> DescribeAsync(
        IObjectProvider provider,
        ObjectName name,
        CancellationToken cancellationToken)
        => await ReadAsync(
            provider,
            name,
            WithIdentity(await provider.GetAttributeNamesAsync(name.ObjectType, cancellationToken).ConfigureAwait(false)),
            cancellationToken).ConfigureAwait(false) ?? [];

    /// <summary>Whether an object meets every condition. One that is not there meets them: its absence is said later.</summary>
    private static async ValueTask<bool> MeetsAsync(
        FoundType found,
        ObjectName name,
        List<ObjectQualifier> qualifiers,
        ErrorList errors,
        CancellationToken cancellationToken)
    {
        if (qualifiers.Count == 0)
        {
            return true;
        }

        if (await ReadAsync(
            found,
            name,
            [.. qualifiers.Select(static one => one.Name)],
            cancellationToken).ConfigureAwait(false) is not { } held)
        {
            return true;
        }

        try
        {
            foreach (var qualifier in qualifiers)
            {
                // An object without the attribute meets no condition on it, "differs" included.
                if (Find(held, qualifier.Name) is not { } attribute)
                {
                    return false;
                }

                var meets = ObjectRelations.Matches(qualifier.Value, qualifier.Relation, attribute);

                if (meets is null)
                {
                    errors.Add(new ServiceError(
                        ServiceErrorCodes.InvalidAttributeValue,
                        $"{qualifier.Name} cannot be compared with the value given"));
                }

                if (meets is not true)
                {
                    return false;
                }
            }

            return true;
        }
        finally
        {
            foreach (var one in held)
            {
                one.Value.Dispose();
            }
        }
    }

    private static SecsItem? Find(IReadOnlyList<ObjectAttribute> attributes, string name)
        => attributes.FirstOrDefault(one => string.Equals(one.Name, name, StringComparison.Ordinal))?.Value;

    private static IReadOnlyList<string> WithIdentity(IReadOnlyList<string> names)
        =>
        [
            ObjectAttributeNames.ObjectType,
            ObjectAttributeNames.ObjectId,
            .. names.Where(static one => !ObjectAttributeNames.IsIdentity(one)),
        ];

    private static List<ObjectAttribute> WithoutIdentity(List<ObjectAttribute> attributes)
        => [.. attributes.Where(static one => !ObjectAttributeNames.IsIdentity(one.Name))];

    // ---------------------------------------------------------------- errors

    /// <summary>Errors, each said once: a wrong attribute name is wrong for every object it was asked of.</summary>
    private sealed class ErrorList
    {
        private readonly List<ServiceError> _all = [];

        internal IReadOnlyList<ServiceError> All => _all;

        internal void Add(ServiceError error)
        {
            if (!_all.Exists(one => one.Code == error.Code && string.Equals(one.Text, error.Text, StringComparison.Ordinal)))
            {
                _all.Add(error);
            }
        }

        internal void AddRange(IEnumerable<ServiceError> errors)
        {
            foreach (var error in errors)
            {
                Add(error);
            }
        }
    }

    private static void CheckNames(FoundType found, IEnumerable<string> names, ErrorList errors)
        => errors.AddRange(names
            .Where(name => !found.Names.Contains(name, StringComparer.Ordinal))
            .Select(name => ObjectErrors.UnknownAttribute(found.ObjectType, name)));

    /// <summary>Says which of the attributes asked for by name an object does not have.</summary>
    private static void CheckRead(string objectType, List<string> wanted, IReadOnlyList<ObjectAttribute> read, ErrorList errors)
        => errors.AddRange(wanted
            .Where(name => Find(read, name) is null)
            .Select(name => ObjectErrors.UnknownAttribute(objectType, name)));

    /// <summary>Reads <c>ObjType</c> and <c>ObjID</c> where they are among the attributes sent.</summary>
    private static bool TryReadIdentity(
        List<ObjectAttribute> attributes,
        out string? objectType,
        out string? objectId,
        ErrorList errors)
    {
        objectType = null;
        objectId = null;

        foreach (var attribute in attributes.Where(static one => ObjectAttributeNames.IsIdentity(one.Name)))
        {
            if (!ObjectCodec.TryReadName(attribute.Value, out var name) || name.Length == 0)
            {
                errors.Add(new ServiceError(
                    ServiceErrorCodes.ParametersImproperlySpecified,
                    $"the {attribute.Name} given is not a name"));
                return false;
            }

            if (attribute.Name is ObjectAttributeNames.ObjectType)
            {
                objectType = name;
            }
            else
            {
                objectId = name;
            }
        }

        return true;
    }

    /// <summary>Whether a name said twice is the same both times. Two objects at once is neither.</summary>
    private static bool Agrees(string attribute, string? given, string name, ErrorList errors)
    {
        if (given is null || string.Equals(given, name, StringComparison.Ordinal))
        {
            return true;
        }

        errors.Add(new ServiceError(
            ServiceErrorCodes.ParametersImproperlySpecified,
            $"the {attribute} given is {given}, and the request is about {name}"));

        return false;
    }

    private SecsItem Unreadable(byte stream, byte function)
    {
        _logger.LogWarning("S{S}F{F} arrived with a body this end could not read. Nothing was done.", stream, function);

        return Refusal(stream, function, ObjectErrors.Unreadable($"S{stream}F{function}"));
    }

    /// <summary>The reply to a request of which nothing was done.</summary>
    private static SecsItem Refusal(byte stream, byte function, params IReadOnlyList<ServiceError> errors) => (stream, function) switch
    {
        (1, 19) => SecsItem.L(SecsItem.L(), ServiceReplyItems.Errors(errors)),
        (14, 9) => SecsItem.L(SecsItem.A(string.Empty).Named("OBJSPEC"), SecsItem.L(), ObjectCodec.Status(errors)),
        (14, 13) => SecsItem.L(SecsItem.U4().Named("OBJTOKEN"), SecsItem.L(), ObjectCodec.Status(errors)),
        (14, 19) => ServiceReply(ObjectServiceResult.From(
            errors is [{ Code: ServiceErrorCodes.SyntaxError }]
                ? ObjectServiceAcknowledgement.InvalidParameter
                : ObjectServiceAcknowledgement.NotCompleted,
            [.. errors])),
        _ => SecsItem.L(SecsItem.L(), ObjectCodec.Status(errors)),
    };
}
