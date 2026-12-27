// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Objects.UnitTests;

/// <summary>A machine with everything stream 14 can ask of one: chambers, what is inside them, and services.</summary>
/// <remarks>
/// The objects are an <see cref="ObjectInMemoryProvider"/>'s. What that does not do - objects inside objects,
/// attaching, services - is here, and notes what reached it.
/// </remarks>
internal sealed class Workshop : IObjectProvider
{
    /// <summary>A token past the sign bit, so that a reader which casts is found out.</summary>
    public const uint Token = 4_000_000_000;

    /// <summary>A link number past the sign bit.</summary>
    public const uint Link = 3_000_000_000;

    private readonly ObjectInMemoryProvider _objects = new();

    public Workshop()
    {
        foreach (var (name, capacity) in new[] { ("PM1", 25), ("PM2", 50), ("PM3", 13) })
        {
            ObjectName chamber = new("Chamber", name);

            _objects.Add(chamber);
            _objects.Set(chamber, "Capacity", SecsItem.U1((byte)capacity));
            _objects.Set(chamber, "Recipe", SecsItem.A("ETCH"));
        }

        _objects.AddType("Robot");

        ObjectName wafer = new("Wafer", "W01");

        Inside.Add(wafer);
        Inside.Set(wafer, "Lot", SecsItem.A("LOT-7"));
    }

    public ObjectInMemoryProvider Objects => _objects;

    /// <summary>What is inside PM1.</summary>
    public ObjectInMemoryProvider Inside { get; } = new();

    public List<string> Reached { get; } = [];

    /// <summary>What to do instead, for a test that needs it to go wrong.</summary>
    public Exception? Throws { get; set; }

    public ObjectServiceResult? ServiceAnswer { get; set; }

    public ValueTask<IReadOnlyList<string>> GetObjectTypesAsync(CancellationToken cancellationToken)
        => Throws is { } exception ? throw exception : _objects.GetObjectTypesAsync(cancellationToken);

    public ValueTask<IReadOnlyList<string>> GetAttributeNamesAsync(string objectType, CancellationToken cancellationToken)
        => _objects.GetAttributeNamesAsync(objectType, cancellationToken);

    public ValueTask<IReadOnlyList<string>> GetInstancesAsync(string objectType, CancellationToken cancellationToken)
        => _objects.GetInstancesAsync(objectType, cancellationToken);

    public ValueTask<IReadOnlyList<ObjectAttribute>?> ReadAsync(
        ObjectName name,
        IReadOnlyList<string> attributes,
        CancellationToken cancellationToken)
        => _objects.ReadAsync(name, attributes, cancellationToken);

    public ValueTask<IReadOnlyList<ServiceError>> WriteAsync(
        ObjectName name,
        IReadOnlyList<ObjectAttribute> attributes,
        CancellationToken cancellationToken)
    {
        Reached.Add($"write {name}");

        return _objects.WriteAsync(name, attributes, cancellationToken);
    }

    public ValueTask<IObjectProvider?> FindOwnerAsync(IReadOnlyList<ObjectName> owner, CancellationToken cancellationToken)
        => ValueTask.FromResult<IObjectProvider?>(owner is [{ ObjectType: "Chamber", ObjectId: "PM1" }] ? Inside : null);

    public ValueTask<ObjectCreateResult> CreateAsync(ObjectCreateRequest request, CancellationToken cancellationToken)
    {
        Reached.Add($"create {request.ObjectType} {request.ObjectId ?? "unnamed"} {Names(request.Attributes)}");

        return _objects.CreateAsync(request, cancellationToken);
    }

    public ValueTask<IReadOnlyList<ServiceError>> DeleteAsync(
        ObjectName name,
        IReadOnlyList<ObjectAttribute> attributes,
        CancellationToken cancellationToken)
    {
        Reached.Add($"delete {name} {Names(attributes)}");

        return name.ObjectId == "PM3"
            ? ValueTask.FromResult<IReadOnlyList<ServiceError>>([new ServiceError(ServiceErrorCodes.Busy, "it is running")])
            : _objects.DeleteAsync(name, attributes, cancellationToken);
    }

    public ValueTask<ObjectAttachResult> AttachAsync(ObjectAttachRequest request, CancellationToken cancellationToken)
    {
        Reached.Add($"attach {request.Target} {Names(request.Attributes)}");

        return ValueTask.FromResult(request.Target.ObjectId == "PM1"
            ? ObjectAttachResult.Attached(Token, [State("attached")])
            : ObjectAttachResult.Refused(new ServiceError(ServiceErrorCodes.Busy, "somebody else is")));
    }

    public ValueTask<ObjectActionResult> ActOnAttachedAsync(
        ObjectAttachedActionRequest request,
        CancellationToken cancellationToken)
    {
        Reached.Add($"{request.Command} {request.Target} {request.Token} {Names(request.Attributes)}");

        return ValueTask.FromResult(request.Token == Token
            ? ObjectActionResult.Done([State(request.Command.ToString())])
            : ObjectActionResult.Refused(new ServiceError(ServiceErrorCodes.InvalidToken, "that is not your token")));
    }

    public ValueTask<ObjectActionResult> ActOnSupervisedAsync(
        ObjectSupervisedActionRequest request,
        CancellationToken cancellationToken)
    {
        Reached.Add($"{request.Command} {request.TargetSpecification} by {request.Supervisor} {Names(request.Attributes)}");

        return ValueTask.FromResult(ObjectActionResult.Done([State(request.Command.ToString())]));
    }

    public ValueTask<IReadOnlyList<string>> GetServiceNamesAsync(string objectType, CancellationToken cancellationToken)
        => ValueTask.FromResult<IReadOnlyList<string>>(objectType == "Chamber" ? ["PURGE", "VENT"] : []);

    public ValueTask<IReadOnlyList<string>> GetServiceParameterNamesAsync(
        string objectType,
        string service,
        CancellationToken cancellationToken)
        => ValueTask.FromResult<IReadOnlyList<string>>(service == "PURGE" ? ["GAS", "SECONDS"] : []);

    /// <summary>A chamber that is purged need not be there. This is what a service that makes one looks like.</summary>
    public bool PurgeMakesChambers { get; set; }

    public ValueTask<bool> CreatesWithServiceAsync(string objectType, string service, CancellationToken cancellationToken)
        => ValueTask.FromResult(PurgeMakesChambers && objectType == "Chamber" && service == "PURGE");

    public ValueTask<ObjectServiceResult> RequestServiceAsync(ObjectServiceRequest request, CancellationToken cancellationToken)
    {
        Reached.Add($"{request.Service} {request.Target?.ToString() ?? "nothing"} {request.OperationId} {request.DataId} "
            + string.Join(',', request.Parameters.Select(static one => one.Name)));

        return ValueTask.FromResult(ServiceAnswer ?? (request.Service == "PURGE"
            ? new ObjectServiceResult
            {
                Acknowledgement = ObjectServiceAcknowledgement.CompletionLater,
                LinkId = Link,
                Parameters = [ObjectParameter.Of("SECONDS", 30u)],
            }
            : ObjectServiceResult.From(ObjectServiceAcknowledgement.UnknownService)));
    }

    private static ObjectAttribute State(string state) => new() { Name = "State", Value = SecsItem.A(state) };

    private static string Names(IReadOnlyList<ObjectAttribute> attributes)
        => $"[{string.Join(',', attributes.Select(static one => one.Name))}]";
}
