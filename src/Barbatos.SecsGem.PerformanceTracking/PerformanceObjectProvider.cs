// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.PerformanceTracking;

/// <summary>
/// E116's modules as stream 14 objects of type <c>EPTTracker</c>.
/// </summary>
/// <remarks>
/// <para>
/// This is the whole of E116's wire presence. The standard defines no messages: a module is an
/// object, what it is doing is read with <c>GetAttr</c>, and the only other thing a host sees is
/// whichever collection event the equipment chose to define for the transitions.
/// </para>
/// <para>
/// <strong>One attribute is writable, and it is a label.</strong> A module's EPT state is an observation
/// of a machine, not an instruction to it. A host that could set <c>EPTState</c> could record a chamber as
/// busy while it stood empty, and the utilisation this standard exists to produce would be a number the fab
/// wrote down itself. <c>EPTElementName</c> is what the factory calls the module, which is the factory's to
/// say, and no two modules may have the same one.
/// </para>
/// <para>
/// <strong>On provenance.</strong> The fifteen names, their formats, their codes and which one a host may
/// set are what the manual of a parametric tester prints. A second vendor's introduction to E116 has ten of the
/// names and the same codes, and spells an eleventh <c>TransitionTimeStamp</c>. Neither is SEMI E116.
/// </para>
/// <para>
/// <strong>What a host cannot read here is how the shift went.</strong> E116 reports a module's state, the
/// last one and how long that was, and leaves the adding up to whoever listens. The totals of
/// <see cref="PerformanceTracker.Statistics"/> are the machine's own, and an application that wants a host
/// to have them reports them as status variables, under names it chooses.
/// </para>
/// </remarks>
public sealed class PerformanceObjectProvider : IObjectProvider
{
    /// <summary>The object type a module is - E116's own name for it.</summary>
    public const string TrackerType = "EPTTracker";

    /// <summary>The 16-character form <c>TIMESTAMP</c> has in the catalogue.</summary>
    private const string TimeFormat = "yyyyMMddHHmmssff";

    private static readonly string[] AttributeNames =
    [
        "BlockedReason",
        "BlockedReasonText",
        "DisableEventOnTransition",
        "EPTElementType",
        "EPTState",
        "EPTStateTime",
        "EPTElementName",
        "PreviousEPTState",
        "PreviousTaskName",
        "PreviousTaskType",
        "TaskName",
        "TaskType",
        "EPTTransitionTimestamp",
        "Transition",
        "TrackerEventID",
    ];

    private static readonly string[] SettableNames = ["EPTElementName"];

    private readonly PerformanceTracker _tracker;

    /// <summary>Exposes a tracker's modules as objects.</summary>
    /// <param name="tracker">The state machines and the accounting.</param>
    /// <exception cref="ArgumentNullException"><paramref name="tracker"/> is <see langword="null"/>.</exception>
    public PerformanceObjectProvider(PerformanceTracker tracker)
        => _tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<string>> GetObjectTypesAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult<IReadOnlyList<string>>([TrackerType]);
    }

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<string>> GetInstancesAsync(string objectType, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(objectType);
        cancellationToken.ThrowIfCancellationRequested();

        List<string> instances = [];

        if (string.Equals(objectType, TrackerType, StringComparison.Ordinal))
        {
            foreach (var module in _tracker.Modules)
            {
                instances.Add(module.ModuleId);
            }
        }

        return ValueTask.FromResult<IReadOnlyList<string>>(instances);
    }

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<string>> GetAttributeNamesAsync(string objectType, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(objectType);
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult<IReadOnlyList<string>>(objectType == TrackerType ? AttributeNames : []);
    }

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<ObjectAttribute>?> ReadAsync(
        ObjectName name,
        IReadOnlyList<string> attributes,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(attributes);
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult(name.ObjectType == TrackerType
            ? _tracker.Look(name.ObjectId, module => Collect(attributes, attribute => Read(module, attribute)))
            : null);
    }

    /// <inheritdoc/>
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

    private static SecsItem? Read(PerformanceModule module, string name) => name switch
    {
        // Nought and a zero-length text while nothing is in the way: the code for "not blocked" is a code,
        // and a module that came unblocked must not go on telling a host why it was not.
        "BlockedReason" => SecsItem.U1((byte)(module.BlockedReason?.Code ?? PerformanceBlockedReason.NotBlocked)),
        "BlockedReasonText" => Text(module.BlockedReason?.Text),
        "DisableEventOnTransition" => SecsItem.L([.. module.DisabledTransitions.Select(one => SecsItem.U1((byte)one))]),
        "EPTElementType" => SecsItem.U1((byte)module.ElementType),
        "EPTState" => SecsItem.U1((byte)module.State),
        "EPTStateTime" => Seconds(module.PreviousStateTime),
        "EPTElementName" => Text(module.ElementName),
        "PreviousEPTState" => SecsItem.U1((byte)module.PreviousState),
        "PreviousTaskName" => Text(module.PreviousTask?.Name),
        "PreviousTaskType" => SecsItem.U1((byte)(module.PreviousTask?.TaskType ?? PerformanceTaskType.NoTask)),
        "TaskName" => Text(module.CurrentTask?.Name),
        "TaskType" => SecsItem.U1((byte)(module.CurrentTask?.TaskType ?? PerformanceTaskType.NoTask)),
        "EPTTransitionTimestamp" => SecsItem.A(module.StateSince.UtcDateTime.ToString(TimeFormat, CultureInfo.InvariantCulture)),
        "Transition" => SecsItem.U1((byte)module.Transition),

        // Nought is an event a machine may have, so one nobody named is an empty item.
        "TrackerEventID" => module.EventId is { } eventId ? SecsItem.I4(eventId) : SecsItem.I4(),
        _ => null,
    };

    /// <summary>Text cut to what the attribute carries.</summary>
    /// <remarks>
    /// Cut here and whole in the model. A task named after a longer recipe is still that task, and a host
    /// told eighty characters of a reason is better off than one told nothing.
    /// </remarks>
    private static SecsItem Text(string? value)
        => SecsItem.A(value is { Length: > PerformanceTracker.MaximumNameLength }
            ? value[..PerformanceTracker.MaximumNameLength]
            : value);

    /// <summary>Whole seconds as a <c>U4</c>.</summary>
    /// <remarks>
    /// Unsigned because a duration cannot be negative - which the tracker guarantees by measuring with a
    /// monotonic timestamp rather than a wall clock. Anything over a hundred and thirty-six years
    /// saturates rather than wrapping, since a machine that has been idle that long has a bigger
    /// problem than this attribute.
    /// </remarks>
    private static SecsItem Seconds(TimeSpan span)
        => SecsItem.U4((uint)Math.Clamp(span.TotalSeconds, 0d, uint.MaxValue));

    private IReadOnlyList<ServiceError> Write(string moduleId, IReadOnlyList<ObjectAttribute> attributes)
    {
        // Every attribute is checked before anything is written, so a set with one thing wrong changes nothing.
        if (ObjectErrors.NotSettable(TrackerType, attributes, AttributeNames, SettableNames) is { Count: > 0 } refused)
        {
            return refused;
        }

        string? elementName = null;

        foreach (var attribute in attributes)
        {
            if (attribute.Value.Count > 0 && !attribute.Value.Format.IsText())
            {
                return [ObjectErrors.InvalidValue(attribute.Name)];
            }

            elementName = attribute.Value.Count > 0 ? attribute.Value.GetString().TrimEnd() : string.Empty;
        }

        if (elementName is null)
        {
            return [];
        }

        var result = _tracker.Rename(moduleId, elementName);

        return result.IsAccepted ? [] : [new ServiceError(ServiceErrorCodes.InvalidAttributeValue, result.Reason)];
    }
}
