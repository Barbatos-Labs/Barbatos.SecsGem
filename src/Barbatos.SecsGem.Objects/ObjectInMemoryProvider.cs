// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;

namespace Barbatos.SecsGem.Objects;

/// <summary>Objects kept in memory: for a simulator, a test, or a machine whose objects are few.</summary>
/// <remarks>
/// Values are kept as bytes and read back as fresh items, because an item that arrives is gone with its
/// message. Safe to use from several threads at once.
/// </remarks>
public sealed class ObjectInMemoryProvider : IObjectProvider
{
    private readonly ConcurrentDictionary<string, byte> _types = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<ObjectName, ConcurrentDictionary<string, byte[]>> _objects = new();
    private int _created;

    /// <summary>Gets or sets a value indicating whether a host may set an attribute that an object does not have yet.</summary>
    /// <remarks>
    /// <see langword="false"/> by default, so a misspelt name is an error rather than a new attribute.
    /// </remarks>
    public bool AllowNewAttributes { get; set; }

    /// <summary>Gets how many objects there are.</summary>
    public int Count => _objects.Count;

    /// <summary>Declares a type. An object declares its own, so this is for a type that has none yet.</summary>
    /// <param name="objectType">The type.</param>
    /// <exception cref="ArgumentException"><paramref name="objectType"/> is <see langword="null"/> or empty.</exception>
    /// <remarks>A host can only create an object of a type that is declared.</remarks>
    public void AddType(string objectType)
    {
        ArgumentException.ThrowIfNullOrEmpty(objectType);

        _types[objectType] = 0;
    }

    /// <summary>Adds an object with no attributes, replacing one of the same name.</summary>
    /// <param name="name">Its type and identifier.</param>
    /// <exception cref="ArgumentException">The type or the identifier is <see langword="null"/> or empty.</exception>
    public void Add(ObjectName name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name.ObjectId, nameof(name));

        AddType(name.ObjectType);
        _objects[name] = new ConcurrentDictionary<string, byte[]>(StringComparer.Ordinal);
    }

    /// <summary>Sets an attribute of an object.</summary>
    /// <param name="name">Which object.</param>
    /// <param name="attribute">Which attribute.</param>
    /// <param name="value">What to make it. It is copied and stays the caller's.</param>
    /// <returns><see langword="false"/> when there is no such object.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="attribute"/> or <paramref name="value"/> is <see langword="null"/>.</exception>
    public bool Set(ObjectName name, string attribute, SecsItem value)
    {
        ArgumentNullException.ThrowIfNull(attribute);
        ArgumentNullException.ThrowIfNull(value);

        if (!_objects.TryGetValue(name, out var held))
        {
            return false;
        }

        held[attribute] = value.ToByteArray();
        return true;
    }

    /// <summary>Forgets every object and every type.</summary>
    public void Clear()
    {
        _objects.Clear();
        _types.Clear();
    }

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<string>> GetObjectTypesAsync(CancellationToken cancellationToken)
        => ValueTask.FromResult<IReadOnlyList<string>>([.. _types.Keys.Order(StringComparer.Ordinal)]);

    /// <inheritdoc/>
    /// <remarks>Everything that at least one object of the type has.</remarks>
    public ValueTask<IReadOnlyList<string>> GetAttributeNamesAsync(string objectType, CancellationToken cancellationToken)
        => ValueTask.FromResult<IReadOnlyList<string>>(
        [
            .. _objects
                .Where(one => string.Equals(one.Key.ObjectType, objectType, StringComparison.Ordinal))
                .SelectMany(static one => one.Value.Keys)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal),
        ]);

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<string>> GetInstancesAsync(string objectType, CancellationToken cancellationToken)
        => ValueTask.FromResult<IReadOnlyList<string>>(
        [
            .. _objects.Keys
                .Where(one => string.Equals(one.ObjectType, objectType, StringComparison.Ordinal))
                .Select(static one => one.ObjectId)
                .Order(StringComparer.Ordinal),
        ]);

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<ObjectAttribute>?> ReadAsync(
        ObjectName name,
        IReadOnlyList<string> attributes,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(attributes);

        if (!_objects.TryGetValue(name, out var held))
        {
            return ValueTask.FromResult<IReadOnlyList<ObjectAttribute>?>(null);
        }

        List<ObjectAttribute> read = new(attributes.Count);

        foreach (var attribute in attributes)
        {
            if (held.TryGetValue(attribute, out var encoded))
            {
                read.Add(new ObjectAttribute { Name = attribute, Value = SecsItem.Decode(encoded) });
            }
        }

        return ValueTask.FromResult<IReadOnlyList<ObjectAttribute>?>(read);
    }

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<ServiceError>> WriteAsync(
        ObjectName name,
        IReadOnlyList<ObjectAttribute> attributes,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(attributes);

        if (!_objects.TryGetValue(name, out var held))
        {
            return ValueTask.FromResult<IReadOnlyList<ServiceError>>([ObjectErrors.UnknownInstance(name.ObjectType, name.ObjectId)]);
        }

        ServiceError[] errors = AllowNewAttributes
            ? []
            : [.. attributes.Where(one => !held.ContainsKey(one.Name)).Select(one => ObjectErrors.UnknownAttribute(name.ObjectType, one.Name))];

        if (errors.Length == 0)
        {
            foreach (var attribute in attributes)
            {
                held[attribute.Name] = attribute.Value.ToByteArray();
            }
        }

        return ValueTask.FromResult<IReadOnlyList<ServiceError>>(errors);
    }

    /// <inheritdoc/>
    /// <remarks>With the attributes sent, whatever they are. One with no <c>ObjID</c> is numbered: <c>Lot1</c>, <c>Lot2</c>.</remarks>
    public ValueTask<ObjectCreateResult> CreateAsync(ObjectCreateRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        ConcurrentDictionary<string, byte[]> held = new(StringComparer.Ordinal);

        foreach (var attribute in request.Attributes)
        {
            held[attribute.Name] = attribute.Value.ToByteArray();
        }

        if (request.ObjectId is { } objectId)
        {
            return ValueTask.FromResult(_objects.TryAdd(new ObjectName(request.ObjectType, objectId), held)
                ? ObjectCreateResult.Created(objectId)
                : ObjectCreateResult.Refused(new ServiceError(
                    ServiceErrorCodes.ObjectIdentifierInUse,
                    $"there already is a {request.ObjectType} called {objectId}")));
        }

        string numbered;

        do
        {
            numbered = $"{request.ObjectType}{Interlocked.Increment(ref _created)}";
        }
        while (!_objects.TryAdd(new ObjectName(request.ObjectType, numbered), held));

        return ValueTask.FromResult(ObjectCreateResult.Created(numbered));
    }

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<ServiceError>> DeleteAsync(
        ObjectName name,
        IReadOnlyList<ObjectAttribute> attributes,
        CancellationToken cancellationToken)
        => ValueTask.FromResult<IReadOnlyList<ServiceError>>(_objects.TryRemove(name, out _)
            ? []
            : [ObjectErrors.UnknownInstance(name.ObjectType, name.ObjectId)]);
}
