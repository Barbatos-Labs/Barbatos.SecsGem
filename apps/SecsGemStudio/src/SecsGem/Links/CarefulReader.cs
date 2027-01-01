// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.IO.Pipelines;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.SecsGem.Links;

/// <summary>What one end of a cable reads from, and by which a fast clock knows that it is still at what it has read.</summary>
/// <remarks>The library asks for more when it has done with a frame. Until then nothing says that it has to do.</remarks>
internal sealed class CarefulReader(PipeReader inner, IRunPace pace) : PipeReader
{
    // Nobody takes that long, and one that never comes back is not waited for.
    private static readonly TimeSpan Longest = TimeSpan.FromSeconds(10);

    private IDisposable? _care;

    public override void AdvanceTo(SequencePosition consumed) => inner.AdvanceTo(consumed);

    public override void AdvanceTo(SequencePosition consumed, SequencePosition examined) => inner.AdvanceTo(consumed, examined);

    public override void CancelPendingRead() => inner.CancelPendingRead();

    public override void Complete(Exception? exception = null)
    {
        Done();
        inner.Complete(exception);
    }

    public override ValueTask CompleteAsync(Exception? exception = null)
    {
        Done();
        return inner.CompleteAsync(exception);
    }

    public override async ValueTask<ReadResult> ReadAsync(CancellationToken cancellationToken = default)
    {
        Done();
        var result = await inner.ReadAsync(cancellationToken).ConfigureAwait(false);
        Volatile.Write(ref _care, pace.Careful(Longest));
        return result;
    }

    public override bool TryRead(out ReadResult result) => inner.TryRead(out result);

    private void Done() => Interlocked.Exchange(ref _care, null)?.Dispose();
}
