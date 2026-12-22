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
/// The attributes are named after the items they hold. A host discovers them with S14F17 rather than
/// assuming them.
/// </para>
/// <para>
/// <strong>No create and no delete.</strong> Stream 16 has S16F11 and S16F17 for those. An action works -
/// a host with nothing but stream 14 can send a job's commands - but S16F5 says more about a refusal.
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
    public ValueTask<IReadOnlyList<string>> GetInstancesAsync(string objectType, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(objectType);
        cancellationToken.ThrowIfCancellationRequested();

        List<string> instances = [];

        if (IsMine(objectType))
        {
            foreach (var job in _manager.Jobs)
            {
                instances.Add(job.ProcessJobId);
            }
        }

        return ValueTask.FromResult<IReadOnlyList<string>>(instances);
    }

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<string>> GetAttributeNamesAsync(
        string objectSpecification,
        string objectType,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(objectSpecification);
        ArgumentNullException.ThrowIfNull(objectType);
        cancellationToken.ThrowIfCancellationRequested();

        var mine = objectType.Length > 0
            ? IsMine(objectType)
            : _manager.Find(objectSpecification) is not null;

        return ValueTask.FromResult<IReadOnlyList<string>>(mine ? AttributeNames : []);
    }

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<ObjectAttributeValues>> GetAttributesAsync(
        ObjectAttributeRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        List<ObjectAttributeValues> values = [];

        if (!IsMine(request.ObjectType))
        {
            return ValueTask.FromResult<IReadOnlyList<ObjectAttributeValues>>(values);
        }

        foreach (var specification in request.Objects)
        {
            if (_manager.Find(specification) is not { } job)
            {
                continue;
            }

            List<ObjectAttribute> attributes = [];

            foreach (var name in request.Attributes.Count == 0 ? AttributeNames : request.Attributes)
            {
                if (Read(job, name) is { } value)
                {
                    attributes.Add(new ObjectAttribute { Name = name, Value = value });
                }
            }

            values.Add(new ObjectAttributeValues
            {
                ObjectSpecification = specification,
                Attributes = attributes,
            });
        }

        return ValueTask.FromResult<IReadOnlyList<ObjectAttributeValues>>(values);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Four attributes are settable, each for as long as the manager allows it. <c>PRJOBID</c> and
    /// <c>PRSTATE</c> are the machine's: a host that could write the state would start a job by saying
    /// it had started. A set that names several is done in the order recipe, start method, pause events,
    /// which is the order they stop being settable in, so a job that refuses one has taken none.
    /// </remarks>
    public ValueTask<IReadOnlyList<ObjectSetResult>> SetAttributesAsync(
        ObjectAttributeWrite write,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(write);
        cancellationToken.ThrowIfCancellationRequested();

        List<ObjectSetResult> results = [];

        if (!IsMine(write.ObjectType))
        {
            return ValueTask.FromResult<IReadOnlyList<ObjectSetResult>>(results);
        }

        foreach (var specification in write.Objects)
        {
            if (_manager.Find(specification) is null)
            {
                continue;
            }

            results.Add(new ObjectSetResult
            {
                ObjectSpecification = specification,
                Acknowledgement = Write(specification, write.Attributes),
            });
        }

        return ValueTask.FromResult<IReadOnlyList<ObjectSetResult>>(results);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The commands of a job, for a host that has stream 14 and not stream 16. A refusal comes back as
    /// <see cref="ObjectAcknowledgement.Error"/>, which cannot say what was wrong. S16F6 can.
    /// </remarks>
    public ValueTask<IReadOnlyList<ObjectActionResult>> ActAsync(
        ObjectActionRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        List<ObjectActionResult> results = [];

        if (!IsMine(request.ObjectType))
        {
            return ValueTask.FromResult<IReadOnlyList<ObjectActionResult>>(results);
        }

        foreach (var specification in request.Objects)
        {
            if (_manager.Find(specification) is null)
            {
                continue;
            }

            var result = _manager.Command(specification, request.Command);

            results.Add(new ObjectActionResult
            {
                ObjectSpecification = specification,
                Acknowledgement = result.IsAccepted
                    ? ObjectAcknowledgement.Successful
                    : ObjectAcknowledgement.Error,
            });
        }

        return ValueTask.FromResult<IReadOnlyList<ObjectActionResult>>(results);
    }

    private static bool IsMine(string objectType)
        => objectType.Length == 0 || string.Equals(objectType, ProcessJobType, StringComparison.Ordinal);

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

    private ObjectAcknowledgement Write(string specification, IReadOnlyList<ObjectAttribute> attributes)
    {
        // Checked before anything is written, so a set naming one read-only attribute changes
        // nothing - the rule every other provider in this stack follows.
        foreach (var attribute in attributes)
        {
            if (!IsSettable(attribute.Name))
            {
                return ObjectAcknowledgement.InvalidAttribute;
            }
        }

        string? recipeId = null;
        ProcessJobRecipeMethod? recipeMethod = null;
        bool? startsAutomatically = null;
        List<uint>? pauseEventIds = null;

        // Every value is read before any is written, so one this end cannot read changes nothing.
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
                return ObjectAcknowledgement.Error;
            }
        }

        // Through the manager rather than onto the field, so a job the machine has taken up refuses
        // the edit here exactly as it would anywhere else.
        var isDone = (recipeId is null && recipeMethod is null
                || _manager.Describe(specification, recipeId, recipeMethod).IsAccepted)
            && (startsAutomatically is not { } automatically
                || _manager.SetStartMethod(specification, automatically).IsAccepted)
            && (pauseEventIds is null || _manager.SetPauseEvents(specification, pauseEventIds).IsAccepted);

        return isDone ? ObjectAcknowledgement.Successful : ObjectAcknowledgement.Error;
    }

    private static bool IsSettable(string name)
        => name is "RCPSPEC" or "PRRECIPEMETHOD" or "PRPROCESSSTART" or "PRPAUSEEVENT";

    private static ProcessJobRecipeMethod? ReadRecipeMethod(SecsItem item)
        => ServiceReplyItems.TryReadUnsigned(item, byte.MaxValue, out var code)
            && Enum.IsDefined((ProcessJobRecipeMethod)code)
                ? (ProcessJobRecipeMethod)code
                : null;
}
