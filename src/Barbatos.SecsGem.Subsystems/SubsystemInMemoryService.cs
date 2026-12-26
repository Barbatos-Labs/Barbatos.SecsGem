// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Subsystems;

/// <summary>A carrier ID reader made of memory: targets, the tags in front of them, and nothing else.</summary>
/// <remarks>
/// <para>
/// For a simulator or a test of a host. It answers the way one carrier ID reader's manual says that reader
/// does: a target, an attribute, a segment or a command it does not have is
/// <see cref="SubsystemResult.CommunicationError"/>, a head with no tag in front of it is
/// <see cref="SubsystemResult.TagError"/>, and a status comes with every normal answer.
/// </para>
/// <para>
/// Attributes are text, as all but one of that reader's are. It has no states of its own:
/// <see cref="AnswerCommand"/> is where a simulator changes <see cref="SetStatus"/>, and refuses a write
/// that would need another state.
/// </para>
/// </remarks>
public sealed class SubsystemInMemoryService : ISubsystemService
{
#if NET9_0_OR_GREATER
    private readonly Lock _lock = new();
#else
    private readonly object _lock = new();
#endif
    private readonly Dictionary<string, Target> _targets = new(StringComparer.Ordinal);

    /// <summary>Gets or sets what carries out a command other than <see cref="SubsystemCommand.GetStatusName"/>.</summary>
    /// <remarks>
    /// Asked for a target there is, and outside this object's lock, so it may call its methods.
    /// <see langword="null"/>, and an answer of <see langword="null"/>, refuse the command. A normal answer
    /// with no status is sent with the target's.
    /// </remarks>
    public Func<SubsystemCommand, SubsystemReply?>? AnswerCommand { get; set; }

    /// <summary>Adds a target.</summary>
    /// <param name="targetId">What it is called - <c>TARGETID</c>. A reader calls itself <c>00</c> and its heads <c>01</c> and up.</param>
    /// <param name="status">What it says about itself. <see langword="null"/> is that it is idle and well.</param>
    /// <returns>This service, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="targetId"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">There is one of that name already.</exception>
    public SubsystemInMemoryService AddTarget(string targetId, SubsystemStatus? status = null)
    {
        ArgumentNullException.ThrowIfNull(targetId);

        lock (_lock)
        {
            _targets.Add(targetId, new Target { Status = status ?? new SubsystemStatus("NE", "0", "IDLE", "IDLE") });
        }

        return this;
    }

    /// <summary>Sets what a target says about itself.</summary>
    /// <param name="targetId">Which target.</param>
    /// <param name="status">What it says.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="KeyNotFoundException">There is no such target.</exception>
    public void SetStatus(string targetId, SubsystemStatus status)
    {
        ArgumentNullException.ThrowIfNull(status);

        Change(targetId, target => target.Status = status);
    }

    /// <summary>Sets an attribute of a target.</summary>
    /// <param name="targetId">Which target.</param>
    /// <param name="name">Which attribute - <c>ATTRID</c>.</param>
    /// <param name="value">Its value.</param>
    /// <param name="isReadOnly">Whether a host may only read it. <see langword="true"/> unless it is said otherwise.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="KeyNotFoundException">There is no such target.</exception>
    public void SetAttribute(string targetId, string name, string value, bool isReadOnly = true)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(value);

        Change(targetId, target =>
        {
            if (!target.Attributes.ContainsKey(name))
            {
                target.AttributeOrder.Add(name);
            }

            target.Attributes[name] = (value, isReadOnly);
        });
    }

    /// <summary>Gets an attribute of a target, which a host may have written.</summary>
    /// <param name="targetId">Which target.</param>
    /// <param name="name">Which attribute.</param>
    /// <returns>Its value, or <see langword="null"/> when there is no such target or attribute.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public string? Attribute(string targetId, string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        lock (_lock)
        {
            return Find(targetId) is { } target && target.Attributes.TryGetValue(name, out var held) ? held.Value : null;
        }
    }

    /// <summary>Puts a tag in front of a head, or takes it away.</summary>
    /// <param name="targetId">Which head.</param>
    /// <param name="id">The identifier on it - <c>MID</c>. <see langword="null"/> is that there is no tag.</param>
    /// <exception cref="ArgumentNullException"><paramref name="targetId"/> is <see langword="null"/>.</exception>
    /// <exception cref="KeyNotFoundException">There is no such target.</exception>
    public void SetId(string targetId, string? id) => Change(targetId, target => target.Id = id);

    /// <summary>Gets the identifier on the tag in front of a head, which a host may have written.</summary>
    /// <param name="targetId">Which head.</param>
    /// <returns>The identifier, or <see langword="null"/> when there is no such target or no tag.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="targetId"/> is <see langword="null"/>.</exception>
    public string? Id(string targetId)
    {
        lock (_lock)
        {
            return Find(targetId)?.Id;
        }
    }

    /// <summary>Sets a segment of the data on the tag in front of a head. Its length is the segment's from then on.</summary>
    /// <param name="targetId">Which head.</param>
    /// <param name="segment">Which segment - <c>DATASEG</c>. Segments are read in the order they were first set.</param>
    /// <param name="data">The bytes, which are copied.</param>
    /// <exception cref="ArgumentException"><paramref name="segment"/> is empty, which on the wire is all of them.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="targetId"/> or <paramref name="segment"/> is <see langword="null"/>.</exception>
    /// <exception cref="KeyNotFoundException">There is no such target.</exception>
    public void SetData(string targetId, string segment, ReadOnlyMemory<byte> data)
    {
        ArgumentException.ThrowIfNullOrEmpty(segment);

        Change(targetId, target =>
        {
            if (!target.Segments.ContainsKey(segment))
            {
                target.SegmentOrder.Add(segment);
            }

            target.Segments[segment] = data.ToArray();
        });
    }

    /// <summary>Gets a segment of the data on the tag in front of a head, which a host may have written.</summary>
    /// <param name="targetId">Which head.</param>
    /// <param name="segment">Which segment.</param>
    /// <returns>A copy of its bytes, or <see langword="null"/> when there is no such target or segment.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public byte[]? Data(string targetId, string segment)
    {
        ArgumentNullException.ThrowIfNull(segment);

        lock (_lock)
        {
            return Find(targetId) is { } target && target.Segments.TryGetValue(segment, out var held) ? [.. held] : null;
        }
    }

    /// <summary>Sets what is known about the 2D code in front of a reader.</summary>
    /// <param name="targetId">Which reader.</param>
    /// <param name="conditions">What is known - <c>CONDITION</c>. <see langword="null"/> is that it cannot read one.</param>
    /// <exception cref="ArgumentNullException"><paramref name="targetId"/> is <see langword="null"/>.</exception>
    /// <exception cref="KeyNotFoundException">There is no such target.</exception>
    public void SetCodeCondition(string targetId, IReadOnlyList<string>? conditions)
        => Change(targetId, target => target.Conditions = conditions is null ? null : [.. conditions]);

    /// <inheritdoc/>
    public ValueTask<SubsystemAttributeValues> ReadAttributesAsync(
        string targetId,
        IReadOnlyList<string> attributeIds,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(attributeIds);

        lock (_lock)
        {
            if (Find(targetId) is not { } target || !attributeIds.All(target.Attributes.ContainsKey))
            {
                return ValueTask.FromResult(new SubsystemAttributeValues { Result = SubsystemResult.CommunicationError });
            }

            var names = attributeIds.Count == 0 ? target.AttributeOrder : attributeIds;

            return ValueTask.FromResult(new SubsystemAttributeValues
            {
                Result = SubsystemResult.Normal,
                Values = [.. names.Select(name => SecsItem.A(target.Attributes[name].Value))],
                Status = target.Status,
            });
        }
    }

    /// <inheritdoc/>
    public ValueTask<SubsystemReply> WriteAttributesAsync(
        string targetId,
        IReadOnlyList<SubsystemAttribute> attributes,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(attributes);

        lock (_lock)
        {
            // All of it is looked at before any of it is written, because there is one answer for the lot.
            if (Find(targetId) is not { } target
                || !attributes.All(attribute => attribute.Value.Format.IsText()
                    && target.Attributes.TryGetValue(attribute.Name, out var held)
                    && !held.IsReadOnly))
            {
                return Refused();
            }

            foreach (var attribute in attributes)
            {
                target.Attributes[attribute.Name] = (attribute.Value.GetString(), false);
            }

            return Done(target);
        }
    }

    /// <inheritdoc/>
    public ValueTask<SubsystemData> ReadDataAsync(SubsystemDataRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        lock (_lock)
        {
            if (Find(request.TargetId) is not { } target || Held(target, request.Segment, request.Length) is not { } length)
            {
                return ValueTask.FromResult(new SubsystemData { Result = SubsystemResult.CommunicationError });
            }

            byte[] all = request.Segment.Length == 0
                ? [.. target.SegmentOrder.SelectMany(segment => target.Segments[segment])]
                : [.. target.Segments[request.Segment]];

            return ValueTask.FromResult(new SubsystemData
            {
                Result = SubsystemResult.Normal,
                Data = all.AsMemory(0, length),
                Status = target.Status,
            });
        }
    }

    /// <inheritdoc/>
    /// <remarks>The data has to be as long as the length says. Shorter than the segment, it goes at its front and the rest stays.</remarks>
    public ValueTask<SubsystemReply> WriteDataAsync(SubsystemDataWrite write, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(write);

        lock (_lock)
        {
            if (Find(write.TargetId) is not { } target
                || Held(target, write.Segment, write.Length) is not { } length
                || write.Data.Length != length)
            {
                return Refused();
            }

            var left = write.Data;

            foreach (var segment in write.Segment.Length == 0 ? target.SegmentOrder : [write.Segment])
            {
                var held = target.Segments[segment];
                var part = left[..Math.Min(left.Length, held.Length)];

                part.CopyTo(held);
                left = left[part.Length..];
            }

            return Done(target);
        }
    }

    /// <inheritdoc/>
    public ValueTask<SubsystemIdentifier> ReadIdAsync(string targetId, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return ValueTask.FromResult(Find(targetId) switch
            {
                null => new SubsystemIdentifier { Result = SubsystemResult.CommunicationError },
                { Id: { } id } target => new SubsystemIdentifier
                {
                    Result = SubsystemResult.Normal,
                    Id = id,
                    Status = target.Status,
                },
                _ => new SubsystemIdentifier { Result = SubsystemResult.TagError },
            });
        }
    }

    /// <inheritdoc/>
    public ValueTask<SubsystemReply> WriteIdAsync(string targetId, string id, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(id);

        lock (_lock)
        {
            if (Find(targetId) is not { } target)
            {
                return Refused();
            }

            if (target.Id is null)
            {
                return ValueTask.FromResult(SubsystemReply.Refused(SubsystemResult.TagError));
            }

            target.Id = id;

            return Done(target);
        }
    }

    /// <inheritdoc/>
    public ValueTask<SubsystemReply> CommandAsync(SubsystemCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        lock (_lock)
        {
            if (Find(command.TargetId) is not { } target)
            {
                return Refused();
            }

            if (command.Name == SubsystemCommand.GetStatusName)
            {
                return Done(target);
            }
        }

        if (AnswerCommand?.Invoke(command) is not { } answer)
        {
            return Refused();
        }

        lock (_lock)
        {
            return answer.IsNormal && answer.Status.Values.Count == 0 && Find(command.TargetId) is { } target
                ? Done(target)
                : ValueTask.FromResult(answer);
        }
    }

    /// <inheritdoc/>
    public ValueTask<SubsystemCodeCondition> ReadCodeConditionAsync(string targetId, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return ValueTask.FromResult(Find(targetId) switch
            {
                { Conditions: { } conditions, Id: { } id } target => new SubsystemCodeCondition
                {
                    Result = SubsystemResult.Normal,
                    Id = id,
                    Status = target.Status,
                    Conditions = conditions,
                },
                { Conditions: not null } => new SubsystemCodeCondition { Result = SubsystemResult.TagError },
                _ => new SubsystemCodeCondition { Result = SubsystemResult.CommunicationError },
            });
        }
    }

    private static ValueTask<SubsystemReply> Refused()
        => ValueTask.FromResult(SubsystemReply.Refused(SubsystemResult.CommunicationError));

    private static ValueTask<SubsystemReply> Done(Target target) => ValueTask.FromResult(SubsystemReply.Done(target.Status));

    /// <summary>How many bytes a request is about, or <see langword="null"/> when it is about more than there is.</summary>
    /// <remarks>A length of nought is all of it as well as no length at all.</remarks>
    private static int? Held(Target target, string segment, uint? length)
    {
        int? all = segment.Length == 0
            ? target.Segments.Values.Sum(static held => held.Length)
            : target.Segments.TryGetValue(segment, out var one) ? one.Length : null;

        return length is null or 0 ? all : length <= all ? (int)length.Value : null;
    }

    private Target? Find(string targetId)
    {
        ArgumentNullException.ThrowIfNull(targetId);

        return _targets.GetValueOrDefault(targetId);
    }

    private void Change(string targetId, Action<Target> change)
    {
        lock (_lock)
        {
            change(Find(targetId) ?? throw new KeyNotFoundException($"There is no target \"{targetId}\"."));
        }
    }

    private sealed class Target
    {
        public required SubsystemStatus Status { get; set; }

        public Dictionary<string, (string Value, bool IsReadOnly)> Attributes { get; } = new(StringComparer.Ordinal);

        public List<string> AttributeOrder { get; } = [];

        public Dictionary<string, byte[]> Segments { get; } = new(StringComparer.Ordinal);

        public List<string> SegmentOrder { get; } = [];

        public string? Id { get; set; }

        public IReadOnlyList<string>? Conditions { get; set; }
    }
}
