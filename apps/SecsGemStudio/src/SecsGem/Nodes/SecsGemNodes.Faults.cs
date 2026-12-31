// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.SecsGem.Links;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.SecsGem.Nodes;

internal sealed partial class SecsGemNodes
{
    private IEnumerable<KeyValuePair<string, INodeExecutor>> Faults() =>
    [
        Fault("fault.no-reply", FaultKind.Lost),
        Fault("fault.late-reply", FaultKind.Late),
        Fault("fault.corrupt", FaultKind.Corrupt),
        Fault("fault.stall", FaultKind.Stalled),
        Step("fault.cut-cable", CutAsync),
    ];

    private KeyValuePair<string, INodeExecutor> Fault(string key, FaultKind kind) => Step(key, (context, _) =>
    {
        (byte, byte)? message = null;

        if (context.Text("message") is { Length: > 0 } name)
        {
            message = ParameterRules.TryReadStreamFunction(name, out var stream, out var function)
                ? (stream, function)
                : throw context.Fail(IssueKinds.BadValue, "message", ("parameter", "message"), ("value", $"'{name}'"), ("expected", "a stream and a function, such as S6F11"));
        }

        var delay = kind == FaultKind.Late ? context.Seconds("seconds") : TimeSpan.Zero;
        SessionOf(context).Cable.Faults.Arm(new Fault(kind, From(context), message, delay), context.Count("times"));
        return new("next");
    });

    private async ValueTask<string?> CutAsync(IStepContext context, CancellationToken cancellationToken)
    {
        var session = SessionOf(context);
        var isNoticed = context.Flag("noticed");
        session.Cable.Pull(isNoticed);

        if (isNoticed)
        {
            await session.BothGoneAsync(cancellationToken).ConfigureAwait(false);
        }

        return "next";
    }
}
