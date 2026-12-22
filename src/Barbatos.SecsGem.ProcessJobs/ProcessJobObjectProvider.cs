// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.ProcessJobs;

/// <summary>
/// E40's process jobs as stream 14 objects - where a job is described, as against driven.
/// </summary>
/// <remarks>
/// <para>
/// E40 has a stream of its own, so this provider is not the standard's whole wire presence the way
/// E90's and E94's providers were. It is the other half of a division the standard makes itself:
/// <strong>stream 16 drives a job and stream 14 describes it.</strong> S16F1 carries three items -
/// an identifier, a recipe and some material - and everything else a job has is an attribute, so a
/// host creates a job over stream 16 and then sets how its recipe may be tuned, whether it starts
/// itself and what order its material goes in over stream 14, while the job is still queued.
/// </para>
/// <para>
/// <strong>Every attribute name here is a data item the catalogue defines.</strong> That is worth
/// saying because it is the first time in these four packages it has been true: E87's, E90's and
/// E94's attribute names are those standards as this library reads them, while
/// <c>PRJOBID</c>, <c>PRSTATE</c>, <c>PPID</c>, <c>PRRECIPEMETHOD</c>, <c>PRPROCESSSTART</c>,
/// <c>PRMTRLORDER</c> and <c>PRPAUSEEVENTID</c> are all in the dictionary, five of them with their
/// code values. A host still discovers them with S14F17 rather than assuming them.
/// </para>
/// <para>
/// <strong>No create and no delete.</strong> S14F5 and S14F7 are refused for a process job, which
/// is the one place in this stack a provider turns down the actionable half on purpose: E40 has
/// S16F1 and S16F9 for those, and a create over stream 14 would have to invent the recipe that
/// S16F1 insists on. An action does work - a host with nothing but stream 14 can send E40's
/// commands over S14F9 - but S16F3 says more about a refusal, because <c>CMDA</c> can tell a host
/// that a command does not exist where <c>OBJACK</c> has one code for every no.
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
        "PPID",
        "PRRECIPEMETHOD",
        "PRPROCESSSTART",
        "PRMTRLORDER",
        "PRPAUSEEVENTID",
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
    /// Five attributes are settable: the recipe and the three that say how it is to be run, while
    /// the job is still <see cref="ProcessJobState.Queued"/>, and the pause event at any time
    /// before the job is over. <c>PRJOBID</c> and <c>PRSTATE</c> are the machine's - a host that
    /// could write the state would start a job by saying it had started, which is the same refusal
    /// E87, E90 and E94 all make.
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
    /// E40's commands, for a host that has stream 14 and not stream 16. <c>RCMD</c> goes to
    /// <see cref="ProcessJobManager.Command"/> unchanged, and a refusal comes back as
    /// <see cref="ObjectAcknowledgement.Error"/> - which is why a host that can send S16F3 should:
    /// <c>CMDA</c> distinguishes a command that does not exist from one that cannot be done now,
    /// and this reply cannot.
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
        "PPID" => SecsItem.A(job.RecipeId),
        "PRRECIPEMETHOD" => SecsItem.U1((byte)job.RecipeMethod),
        "PRPROCESSSTART" => SecsItem.Boolean(job.StartsAutomatically),
        "PRMTRLORDER" => SecsItem.U1((byte)job.MaterialOrder),

        // A job with no pause event says so with a zero-length item rather than with event 0.
        "PRPAUSEEVENTID" => job.PauseEventId is { } pauseEvent ? SecsItem.U4(pauseEvent) : SecsItem.U4(),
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
        ProcessJobMaterialOrder? materialOrder = null;
        var (setsPauseEvent, pauseEventId) = (false, default(uint?));

        // Every value is read before any is written, so one this end cannot read changes nothing
        // either. It used to be read as something - no recipe, no tuning, arrival sequence, pause
        // event 0 - and answered as if the host had asked for that.
        foreach (var attribute in attributes)
        {
            var value = attribute.Value;
            var read = attribute.Name switch
            {
                // The manager refuses a job with no recipe, so what is not text needs no second
                // refusal here - and it is asked before anything else is written.
                "PPID" => (recipeId = Text(value)) is not null,
                "PRRECIPEMETHOD" => TryReadRecipeMethod(value, out recipeMethod),
                "PRPROCESSSTART" => TryReadFlag(value, out startsAutomatically),
                "PRMTRLORDER" => TryReadOrder(value, out materialOrder),
                _ => setsPauseEvent = TryReadPauseEvent(value, out pauseEventId),
            };

            if (!read)
            {
                return ObjectAcknowledgement.Error;
            }
        }

        // Through the manager rather than onto the field, so a job the machine has taken up refuses
        // the edit here exactly as it would anywhere else. The four go in one call, which the
        // manager takes or refuses whole, and before the pause event, which it takes for longer.
        if ((recipeId is not null || recipeMethod is not null || startsAutomatically is not null || materialOrder is not null)
            && !_manager.Describe(specification, recipeId, recipeMethod, startsAutomatically, materialOrder).IsAccepted)
        {
            return ObjectAcknowledgement.Error;
        }

        return !setsPauseEvent || _manager.SetPauseEvent(specification, pauseEventId).IsAccepted
            ? ObjectAcknowledgement.Successful
            : ObjectAcknowledgement.Error;
    }

    private static bool IsSettable(string name)
        => name is "PPID" or "PRRECIPEMETHOD" or "PRPROCESSSTART" or "PRMTRLORDER" or "PRPAUSEEVENTID";

    private static string Text(SecsItem item)
        => item.Format.IsText() && item.Count > 0 ? item.GetString().TrimEnd() : string.Empty;

    /// <summary>Reads one number, or the digits of one. An array of several is not one of them.</summary>
    private static bool TryReadNumber(SecsItem item, out ulong value)
    {
        value = 0;

        return (item.Count == 1 || item.Format.IsText()) && ProcessJobCodec.TryReadUnsigned(item, out value);
    }

    /// <summary>Reads <c>PRRECIPEMETHOD</c>, one of the two codes the catalogue defines.</summary>
    private static bool TryReadRecipeMethod(SecsItem item, out ProcessJobRecipeMethod? method)
    {
        method = TryReadNumber(item, out var code)
            && code is (ulong)ProcessJobRecipeMethod.WithoutVariableTuning or (ulong)ProcessJobRecipeMethod.WithVariableTuning
                ? (ProcessJobRecipeMethod)code
                : null;

        return method is not null;
    }

    /// <summary>Reads <c>PRPROCESSSTART</c>, which is a <c>BOOLEAN</c> and sometimes is not.</summary>
    /// <remarks>
    /// Tolerant read: a host that sends one, zero, <c>TRUE</c> or <c>True</c> means the same thing,
    /// and any number but nought is true. A word that is none of those is not read, where any word
    /// used to be true - so <c>NO</c> made a job start itself.
    /// </remarks>
    private static bool TryReadFlag(SecsItem item, out bool? flag)
    {
        flag = null;

        if (item.Format is SecsFormat.Boolean)
        {
            flag = item.Count == 1 ? item.FirstValueOrDefault<bool>() : null;
        }
        else if (item.Format.IsText() && bool.TryParse(item.GetString(), out var parsed))
        {
            flag = parsed;
        }
        else if (TryReadNumber(item, out var code))
        {
            flag = code != 0;
        }

        return flag is not null;
    }

    /// <summary>Reads <c>PRMTRLORDER</c>, one of the three codes the catalogue defines.</summary>
    /// <remarks>
    /// Any other used to read as arrival sequence, as the one that asks nothing of the machine. The
    /// host asked for something else, and S14F4 has a code to say it was not done.
    /// </remarks>
    private static bool TryReadOrder(SecsItem item, out ProcessJobMaterialOrder? order)
    {
        order = TryReadNumber(item, out var code)
            && code is >= (ulong)ProcessJobMaterialOrder.ArrivalSequence and <= (ulong)ProcessJobMaterialOrder.ListedSequence
                ? (ProcessJobMaterialOrder)code
                : null;

        return order is not null;
    }

    /// <summary>Reads <c>PRPAUSEEVENTID</c>, a <c>CEID</c> or a zero-length item for none.</summary>
    private static bool TryReadPauseEvent(SecsItem item, out uint? eventId)
    {
        eventId = TryReadNumber(item, out var id) && id <= uint.MaxValue ? (uint)id : null;

        return item.Count == 0 || eventId is not null;
    }
}
