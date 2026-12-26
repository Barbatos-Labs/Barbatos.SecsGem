// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.PerformanceTracking;

/// <summary>
/// E116's modules as stream 14 objects.
/// </summary>
/// <remarks>
/// <para>
/// This is the whole of E116's wire presence. The standard defines no messages: a module is an
/// object, its state and its accounting are read with <c>GetAttr</c>, and the only other thing a
/// host sees is whichever collection events the equipment chose to define for the transitions.
/// </para>
/// <para>
/// <strong>Nothing here is writable.</strong> A module's EPT state is an observation of a machine, not an
/// instruction to it. A host that could set <c>EPTState</c> could record a chamber as executing while it stood
/// empty, and the utilisation this standard exists to produce would be a number the fab wrote down itself.
/// So every attribute is refused as read-only. A host that wants the machine to do something tells it to -
/// a remote command, a process job - and reads the consequence here.
/// </para>
/// <para>
/// <strong>On the attribute names.</strong> E116 is not in the catalogue - not a message, not an
/// item - so these are this library's spelling of E116's concepts rather than quoted item names,
/// and a host discovers them with S14F7 rather than assuming them. A fab whose host expects
/// different spellings changes them in this one file.
/// </para>
/// <para>
/// The durations come from one <see cref="PerformanceTracker.Statistics"/> snapshot, so they agree
/// with each other; the labels are read from the module afterwards. A read that lands in the same
/// instant as a transition can therefore pair a new state with the old task, which is a property
/// of asking a running machine what it is doing and not something this class can fix by holding a
/// lock for longer.
/// </para>
/// </remarks>
public sealed class PerformanceObjectProvider : IObjectProvider
{
    /// <summary>The object type a module is.</summary>
    /// <remarks>
    /// E116 calls the thing a module; this is the spelling that goes on the wire as <c>OBJTYPE</c>,
    /// and it is a constant so that a fab needing another one has somewhere to change it.
    /// </remarks>
    public const string ModuleType = "EPTModule";

    /// <summary>The 16-character form <c>TIMESTAMP</c> has in the catalogue.</summary>
    private const string TimeFormat = "yyyyMMddHHmmssff";

    private static readonly string[] ModuleAttributeNames =
    [
        "EPTState",
        "PreviousEPTState",
        "EPTStateEntryTime",
        "BlockedReasonCode",
        "BlockedReasonText",
        "TaskName",
        "TaskType",
        "TaskStartTime",
        "TimeInState",
        "TimeIdle",
        "TimeExecuting",
        "TimeBlocked",
        "TasksCompleted",
        "TasksAbandoned",
    ];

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

        return ValueTask.FromResult<IReadOnlyList<string>>([ModuleType]);
    }

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<string>> GetInstancesAsync(string objectType, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(objectType);
        cancellationToken.ThrowIfCancellationRequested();

        List<string> instances = [];

        if (string.Equals(objectType, ModuleType, StringComparison.Ordinal))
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

        return ValueTask.FromResult<IReadOnlyList<string>>(objectType == ModuleType ? ModuleAttributeNames : []);
    }

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<ObjectAttribute>?> ReadAsync(
        ObjectName name,
        IReadOnlyList<string> attributes,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(attributes);
        cancellationToken.ThrowIfCancellationRequested();

        if (name.ObjectType != ModuleType
            || _tracker.Statistics(name.ObjectId) is not { } statistics
            || _tracker.FindModule(name.ObjectId) is not { } module)
        {
            return ValueTask.FromResult<IReadOnlyList<ObjectAttribute>?>(null);
        }

        return ValueTask.FromResult<IReadOnlyList<ObjectAttribute>?>(
            Collect(attributes, attribute => Read(module, statistics, attribute)));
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

    private static SecsItem? Read(PerformanceModule module, PerformanceStatistics statistics, string name) => name switch
    {
        "EPTState" => SecsItem.A(module.State.ToString()),
        "PreviousEPTState" => SecsItem.A(module.PreviousState.ToString()),
        "EPTStateEntryTime" => Stamp(module.StateSince),

        // A zero-length item for a module that is not blocked, which is this library's rule
        // everywhere: an absent value is an empty item rather than a word like "none" that a host
        // would have to know not to believe.
        "BlockedReasonCode" => SecsItem.A(module.BlockedReason?.Code),
        "BlockedReasonText" => SecsItem.A(module.BlockedReason?.Text),
        "TaskName" => SecsItem.A(module.CurrentTask?.Name),
        "TaskType" => SecsItem.A(module.CurrentTask?.TaskType),
        "TaskStartTime" => module.CurrentTask is { } task ? Stamp(task.StartedAt) : SecsItem.A(null),
        "TimeInState" => Seconds(statistics.TimeInState),
        "TimeIdle" => Seconds(statistics.TimeIdle),
        "TimeExecuting" => Seconds(statistics.TimeExecuting),
        "TimeBlocked" => Seconds(statistics.TimeBlocked),
        "TasksCompleted" => SecsItem.U4((uint)statistics.TasksCompleted),
        "TasksAbandoned" => SecsItem.U4((uint)statistics.TasksAbandoned),
        _ => null,
    };

    private static SecsItem Stamp(DateTimeOffset at)
        => SecsItem.A(at.UtcDateTime.ToString(TimeFormat, CultureInfo.InvariantCulture));

    /// <summary>Whole seconds as a <c>U4</c>.</summary>
    /// <remarks>
    /// Seconds because that is the resolution a utilisation report is read at, and unsigned
    /// because a duration cannot be negative - which the tracker guarantees by measuring with a
    /// monotonic timestamp rather than a wall clock. Anything over a hundred and thirty-six years
    /// saturates rather than wrapping, since a machine that has been idle that long has a bigger
    /// problem than this attribute.
    /// </remarks>
    private static SecsItem Seconds(TimeSpan span)
        => SecsItem.U4((uint)Math.Clamp(span.TotalSeconds, 0d, uint.MaxValue));
}
