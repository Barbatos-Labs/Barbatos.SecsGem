// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Subsystems.UnitTests;

/// <summary>A subsystem that says yes to everything and keeps what it was asked.</summary>
internal sealed class RecordingService : ISubsystemService
{
    private readonly List<string> _asked = [];

    /// <summary>Gets what was asked, in order.</summary>
    public IReadOnlyList<string> Asked
    {
        get
        {
            lock (_asked)
            {
                return [.. _asked];
            }
        }
    }

    public ValueTask<SubsystemAttributeValues> ReadAttributesAsync(string targetId, IReadOnlyList<string> attributeIds, CancellationToken cancellationToken)
        => Answer(
            $"attributes {targetId} {string.Join(',', attributeIds)}",
            new SubsystemAttributeValues { Result = SubsystemResult.Normal, Values = [.. attributeIds.Select(SecsItem.A)] });

    public ValueTask<SubsystemReply> WriteAttributesAsync(string targetId, IReadOnlyList<SubsystemAttribute> attributes, CancellationToken cancellationToken)
        => Answer($"write {targetId} {string.Join(',', attributes.Select(static attribute => attribute.Name))}", SubsystemReply.Done());

    public ValueTask<SubsystemData> ReadDataAsync(SubsystemDataRequest request, CancellationToken cancellationToken)
        => Answer($"data {request.TargetId} '{request.Segment}' {request.Length}", new SubsystemData { Result = SubsystemResult.Normal });

    public ValueTask<SubsystemReply> WriteDataAsync(SubsystemDataWrite write, CancellationToken cancellationToken)
        => Answer($"put {write.TargetId} '{write.Segment}' {write.Length}", SubsystemReply.Done());

    public ValueTask<SubsystemIdentifier> ReadIdAsync(string targetId, CancellationToken cancellationToken)
        => Answer($"read {targetId}", new SubsystemIdentifier { Result = SubsystemResult.Normal });

    public ValueTask<SubsystemReply> WriteIdAsync(string targetId, string id, CancellationToken cancellationToken)
        => Answer($"id {targetId} {id}", SubsystemReply.Done());

    public ValueTask<SubsystemReply> CommandAsync(SubsystemCommand command, CancellationToken cancellationToken)
        => Answer(
            $"command {command.TargetId} {command.Name} {string.Join(',', command.Parameters.Select(static value => value.Format))}",
            SubsystemReply.Done());

    public ValueTask<SubsystemCodeCondition> ReadCodeConditionAsync(string targetId, CancellationToken cancellationToken)
        => Answer($"code {targetId}", new SubsystemCodeCondition { Result = SubsystemResult.Normal });

    private ValueTask<T> Answer<T>(string asked, T answer)
    {
        lock (_asked)
        {
            _asked.Add(asked);
        }

        return ValueTask.FromResult(answer);
    }
}
