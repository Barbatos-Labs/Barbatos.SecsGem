// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.ProcessJobs;

/// <summary>
/// E40's process jobs as stream 14 objects - where a job is read, as against driven.
/// </summary>
/// <remarks>
/// <para>
/// <strong>Nothing here is writable.</strong> Stream 16 creates a job, commands it, and changes what may be
/// changed of it: its recipe variables with S16F23, who starts it with S16F25. A host that wants another
/// recipe takes the queued job out with S16F17 and creates another one.
/// </para>
/// <para>
/// <strong>On provenance.</strong> The attribute names, their formats and their being read-only are what the
/// manuals of two equipment suites print; neither is SEMI E40. They differ on a job with no material, whose
/// <c>PRMtlType</c> is empty in one, as it is here, and nought in the other. They are not the names of the
/// items on stream 16, and one of the formats differs: <c>PRRecipeMethod</c> is a <c>U1</c> here.
/// </para>
/// </remarks>
public sealed class ProcessJobObjectProvider : IObjectProvider
{
    /// <summary>The object type a process job is.</summary>
    public const string ProcessJobType = "ProcessJob";

    private static readonly string[] AttributeNames =
    [
        "PRJobState",
        "PRMtlType",
        "PRMtlNameList",
        "RecID",
        "PRRecipeMethod",
        "RecVariableList",
        "PRProcessStart",
        "PauseEvent",
    ];

    private readonly ProcessJobManager _manager;

    /// <summary>Exposes a manager's process jobs as objects.</summary>
    /// <param name="manager">The state machines.</param>
    /// <exception cref="ArgumentNullException"><paramref name="manager"/> is <see langword="null"/>.</exception>
    public ProcessJobObjectProvider(ProcessJobManager manager)
        => _manager = manager ?? throw new ArgumentNullException(nameof(manager));

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<string>> GetObjectTypesAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult<IReadOnlyList<string>>([ProcessJobType]);
    }

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<string>> GetAttributeNamesAsync(string objectType, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(objectType);
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult<IReadOnlyList<string>>(objectType == ProcessJobType ? AttributeNames : []);
    }

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<string>> GetInstancesAsync(string objectType, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(objectType);
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult<IReadOnlyList<string>>(
            objectType == ProcessJobType ? [.. _manager.Jobs.Select(static job => job.ProcessJobId)] : []);
    }

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<ObjectAttribute>?> ReadAsync(
        ObjectName name,
        IReadOnlyList<string> attributes,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(attributes);
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult(name.ObjectType == ProcessJobType && _manager.Find(name.ObjectId) is { } job
            ? Collect(attributes, attribute => Read(job, attribute))
            : null);
    }

    private static IReadOnlyList<ObjectAttribute> Collect(IReadOnlyList<string> names, Func<string, SecsItem?> read)
    {
        List<ObjectAttribute> attributes = new(names.Count);

        foreach (var name in names)
        {
            if (read(name) is { } value)
            {
                attributes.Add(new ObjectAttribute { Name = name, Value = value });
            }
        }

        return attributes;
    }

    private static SecsItem? Read(ProcessJob job, string name) => name switch
    {
        "PRJobState" => SecsItem.U1(StateCode(job)),

        // A job for no material has no kind of it either, and one kind in particular would be a claim.
        "PRMtlType" => job.Material.IsEmpty ? SecsItem.B() : SecsItem.B((byte)job.Material.Format),
        "PRMtlNameList" => ProcessJobCodec.MaterialList(job.Material),
        "RecID" => SecsItem.A(job.RecipeId),
        "PRRecipeMethod" => SecsItem.U1((byte)job.RecipeMethod),
        "RecVariableList" => ProcessJobCodec.Parameters(job.Parameters, "RCPPARNM", "RCPPARVAL"),
        "PRProcessStart" => SecsItem.Boolean(job.StartsAutomatically),
        "PauseEvent" => SecsItem.L([.. job.PauseEventIds.Select(static id => SecsItem.U4(id))]),
        _ => null,
    };

    /// <summary>The state as the attribute counts it, which is two past what <c>PRSTATE</c> does.</summary>
    /// <remarks>
    /// <c>PRSTATE</c> ends at aborting, so S16F20 says of a job that was aborted that it is complete. The
    /// attribute has 10 for stopped and 11 for aborted, and a host that reads one is told which. It has no
    /// number for a job called off before it ran, which reads as complete.
    /// </remarks>
    private static byte StateCode(ProcessJob job) => job.Completion switch
    {
        ProcessJobCompletion.Stopped => 10,
        ProcessJobCompletion.Aborted => 11,
        _ => (byte)job.State,
    };
}
