// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Gem;

/// <content>What an operator does at the machine, which GEM has the host told.</content>
public sealed partial class GemEquipment
{
    private readonly GemUnrecognizedMessages _unrecognized = new();

    /// <summary>Gets the messages from the host that no operator has recognised yet, oldest first.</summary>
    /// <remarks>
    /// Those a terminal accepted, at most one for each terminal: a new one takes the place of the one
    /// before it, and a broadcast that of all. GEM has a machine show that there is one for as long as
    /// this is not empty. It is not kept past a restart.
    /// </remarks>
    public IReadOnlyList<GemTerminalMessage> UnrecognizedMessages => _unrecognized.Waiting;

    /// <summary>Says that an operator has seen the host's message, and reports the event for it.</summary>
    /// <param name="terminalId">TID, of the terminal the operator is at.</param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns><see langword="true"/> when a report went out, as for <see cref="TriggerEventAsync(uint, CancellationToken)"/>.</returns>
    /// <remarks>
    /// <para>
    /// The answer to S10F3 says that the text has arrived. This is how the host learns that somebody has
    /// read it. Nothing is reported when there was nothing to recognise on that terminal.
    /// </para>
    /// <para>
    /// A broadcast is recognised by the first operator who does so. The event is the one given to
    /// <see cref="GemEquipmentModelBuilder.AddMessageRecognitionEvent"/>; without one, this only takes
    /// the message off <see cref="UnrecognizedMessages"/>.
    /// </para>
    /// </remarks>
    public async ValueTask<bool> RecognizeMessageAsync(byte terminalId = 0, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        return _unrecognized.Recognize(terminalId)
            && Model.MessageRecognitionEvent is { } eventId
            && await TriggerEventAsync(eventId, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Says that an operator has changed an equipment constant, and reports the event for it.</summary>
    /// <param name="constantId">The ECID.</param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns><see langword="true"/> when a report went out, as for <see cref="TriggerEventAsync(uint, CancellationToken)"/>.</returns>
    /// <exception cref="ArgumentException">The model has no such constant.</exception>
    /// <remarks>
    /// Call it after the change, because a host that hears of it reads the constant. A host's own S2F15
    /// is not reported: it has its answer. The event is the one given to
    /// <see cref="GemEquipmentModelBuilder.AddConstantChangeEvent"/>.
    /// </remarks>
    public ValueTask<bool> ReportConstantChangeAsync(uint constantId, CancellationToken cancellationToken = default)
    {
        if (!Model.Constants.ContainsKey(constantId))
        {
            throw new ArgumentException($"This machine has no equipment constant {constantId}.", nameof(constantId));
        }

        return ReportOperatorEventAsync(
            Model.ConstantChangeEvent,
            build => Model.OperatorChanges.Report(constantId, build),
            cancellationToken);
    }

    /// <summary>Says what an operator has done to a process program, and reports the event for it.</summary>
    /// <param name="id">PPID.</param>
    /// <param name="change">What was done.</param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns><see langword="true"/> when a report went out, as for <see cref="TriggerEventAsync(uint, CancellationToken)"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="id"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="change"/> is none of the three.</exception>
    /// <remarks>
    /// Call it when the program is in the store or out of it, because a host that hears of it asks for
    /// the program. What a host does itself, with S7F3 or S7F17, is not reported. The event is the one
    /// given to <see cref="GemEquipmentModelBuilder.AddProcessProgramChangeEvent"/>.
    /// </remarks>
    public ValueTask<bool> ReportProcessProgramChangeAsync(
        string id,
        GemProcessProgramChange change,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);

        if (!Enum.IsDefined(change))
        {
            throw new ArgumentOutOfRangeException(nameof(change), change, "A process program is created, edited or deleted.");
        }

        return ReportOperatorEventAsync(
            Model.ProcessProgramChangeEvent,
            build => Model.OperatorChanges.Report(id, change, build),
            cancellationToken);
    }

    private async ValueTask<bool> ReportOperatorEventAsync(
        uint? eventId,
        Func<Func<SecsMessage?>, SecsMessage?> record,
        CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        using var report = record(() => eventId is { } known ? TryBuildEventReport(known, _options.EventReportForm, values: null) : null);

        return report is not null && await SendOrSpoolAsync(report, cancellationToken).ConfigureAwait(false);
    }
}
