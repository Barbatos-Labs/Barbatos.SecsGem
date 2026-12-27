// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem;
using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.SecsGem.Links;

/// <summary>A message that has arrived and is not an answer, while it is dealt with.</summary>
internal sealed class Arrival(FrameSent frame, SecsTransaction transaction)
{
    private readonly TaskCompletionSource _answered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _done = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public FrameSent Frame => frame;

    /// <summary>Gets what completes when a node has answered it.</summary>
    public Task Answered => _answered.Task;

    /// <summary>Gets what completes when its answer has gone, whoever gave it, or when it will have none.</summary>
    public Task Done => _done.Task;

    /// <summary>Answers it, in place of the standard.</summary>
    /// <returns>Why it cannot be answered, or nothing.</returns>
    public async ValueTask<string?> AnswerAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        if (!transaction.ReplyExpected)
        {
            return "whoever sent it did not ask for an answer";
        }

        if (transaction.IsReplied || Done.IsCompleted)
        {
            return "it has been answered already";
        }

        try
        {
            await transaction.ReplyAsync(message, cancellationToken).ConfigureAwait(false);
        }
        catch (InvalidOperationException)
        {
            return "it has been answered already";
        }

        _answered.TrySetResult();
        return null;
    }

    public void Finish() => _done.TrySetResult();
}
