// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Internal;
using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.ProcessJobs;

/// <summary>
/// E40's process jobs as stream 14 objects - where a job is described, as against driven.
/// </summary>
/// <remarks>
/// <para>
/// Stream 16 creates a job and drives it; this lets a host read what it is, and change what stream 16
/// has no message for: the recipe of a queued job and the events that pause it.
/// </para>
/// <para>
/// The attributes are named after the items they hold. A host discovers them with S14F7 rather than
/// assuming them.
/// </para>
/// <para>
/// <strong>No create, no delete and no commands.</strong> Stream 16 has S16F11, S16F17 and S16F5 for those.
/// </para>
/// </remarks>
public sealed class ProcessJobObjectProvider : IObjectProvider
{
    /// <summary>The object type a process job is.</summary>
    public const string ProcessJobType = "ProcessJob";

    private static readonly string[] AttributeNames =
    [
        "PRJOBID",
        "PRSTATE",
        "RCPSPEC",
        "PRRECIPEMETHOD",
        "PRPROCESSSTART",
        "PRPAUSEEVENT",
    ];

    private static readonly string[] SettableNames =
    [
        "RCPSPEC",
        "PRRECIPEMETHOD",
        "PRPROCESSSTART",
        "PRPAUSEEVENT",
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

    /// <inheritdoc/>
    /// <remarks>
    /// Four attributes are settable, each for as long as the manager allows it. <c>PRJOBID</c> and
    /// <c>PRSTATE</c> are the machine's: a host that could write the state would start a job by saying
    /// it had started. A set that names several is done in the order recipe, start method, pause events,
    /// which is the order they stop being settable in, so a job that refuses one has taken none.
    /// </remarks>
    public ValueTask<IReadOnlyList<ServiceError>> WriteAsync(
        ObjectName name,
        IReadOnlyList<ObjectAttribute> attributes,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult(Write(name.ObjectId, attributes));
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
        "PRJOBID" => SecsItem.A(job.ProcessJobId),

        // The state as its code, not its name: PRSTATE is U1 with ten defined values, so a number
        // here is the standard's own answer rather than this library's spelling of it.
        "PRSTATE" => SecsItem.U1((byte)job.State),
        "RCPSPEC" => SecsItem.A(job.RecipeId),
        "PRRECIPEMETHOD" => SecsItem.U4((uint)job.RecipeMethod),
        "PRPROCESSSTART" => SecsItem.Boolean(job.StartsAutomatically),
        "PRPAUSEEVENT" => SecsItem.L([.. job.PauseEventIds.Select(static id => SecsItem.U4(id))]),
        _ => null,
    };

    private IReadOnlyList<ServiceError> Write(string processJobId, IReadOnlyList<ObjectAttribute> attributes)
    {
        // Every name and every value is checked before anything is written, so a set with one thing wrong
        // changes nothing.
        if (ObjectErrors.NotSettable(ProcessJobType, attributes, AttributeNames, SettableNames) is { Count: > 0 } refused)
        {
            return refused;
        }

        string? recipeId = null;
        ProcessJobRecipeMethod? recipeMethod = null;
        bool? startsAutomatically = null;
        List<uint>? pauseEventIds = null;

        foreach (var attribute in attributes)
        {
            var value = attribute.Value;
            var read = attribute.Name switch
            {
                "RCPSPEC" => ProcessJobCodec.TryReadText(value, out var text) && (recipeId = text) is not null,
                "PRRECIPEMETHOD" => (recipeMethod = ReadRecipeMethod(value)) is not null,
                "PRPROCESSSTART" => ServiceReplyItems.TryReadFlag(value, out var flag) && (startsAutomatically = flag) is not null,
                _ => (pauseEventIds = ProcessJobCodec.TryReadNumbers(value)) is not null,
            };

            if (!read)
            {
                return [ObjectErrors.InvalidValue(attribute.Name)];
            }
        }

        // Through the manager rather than onto the field, so a job the machine has taken up refuses
        // the edit here as it would anywhere else.
        IReadOnlyList<ServiceError> errors = recipeId is null && recipeMethod is null
            ? []
            : _manager.Describe(processJobId, recipeId, recipeMethod).Errors;

        if (errors.Count == 0 && startsAutomatically is { } automatically)
        {
            errors = _manager.SetStartMethod(processJobId, automatically).Errors;
        }

        if (errors.Count == 0 && pauseEventIds is not null)
        {
            errors = _manager.SetPauseEvents(processJobId, pauseEventIds).Errors;
        }

        return errors;
    }

    private static ProcessJobRecipeMethod? ReadRecipeMethod(SecsItem item)
        => ServiceReplyItems.TryReadUnsigned(item, byte.MaxValue, out var code)
            && Enum.IsDefined((ProcessJobRecipeMethod)code)
                ? (ProcessJobRecipeMethod)code
                : null;
}
