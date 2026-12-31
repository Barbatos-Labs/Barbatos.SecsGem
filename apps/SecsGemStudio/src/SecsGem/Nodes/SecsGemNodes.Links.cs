// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGem;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.SecsGem.Nodes;

internal sealed partial class SecsGemNodes
{
    private IEnumerable<KeyValuePair<string, INodeExecutor>> Links() =>
    [
        Step("link.connect", ConnectAsync),
        Step("link.linktest", LinkTestAsync),
        Step("link.deselect", DeselectAsync),
        Step("link.disconnect", DisconnectAsync),
    ];

    private async ValueTask<string?> ConnectAsync(IStepContext context, CancellationToken cancellationToken)
    {
        var session = SessionOf(context);
        var timers = session.Link.Timers;

        // After a connection has ended, the active end waits T5 before the next. Then it selects, for which it
        // has T6 and the other end T7.
        var limit = timers.T5 + timers.T6 + timers.T7;

        if (await session.ConnectAsync(limit, () => context.Waiting(limit), cancellationToken).ConfigureAwait(false))
        {
            return "selected";
        }

        if (session.Link.Transport is TcpTransport tcp)
        {
            // Inside Studio it is what the project says. Out there it can be a plug, a firewall or a wrong number.
            context.Trace.Add(stamp => new IssueNoted(stamp, IssueKinds.NoConnection.At(
                context.Where,
                ("address", tcp.Address),
                ("port", tcp.Port.ToString(CultureInfo.InvariantCulture)),
                ("error", session.WhyNotConnected))));
        }

        return "failed";
    }

    private async ValueTask<string?> LinkTestAsync(IStepContext context, CancellationToken cancellationToken)
    {
        var session = Selected(context, From(context));

        try
        {
            var asking = session.Side(From(context)).Connection.LinkTestAsync(cancellationToken);
            NoteWait(context, asking.IsCompleted, session.Link.Timers.T6);
            await asking.ConfigureAwait(false);
            return "answered";
        }
        catch (SecsTimeoutException)
        {
            return "timeout";
        }
    }

    private async ValueTask<string?> DeselectAsync(IStepContext context, CancellationToken cancellationToken)
    {
        var session = Selected(context, From(context));
        var side = session.Side(From(context));

        try
        {
            var asking = side.Connection.DeselectAsync(cancellationToken);
            NoteWait(context, asking.IsCompleted, session.Link.Timers.T6);
            await asking.ConfigureAwait(false);

            // The connection leaves the state after this has returned, and what comes next counts on it.
            await side.Changed.UntilAsync(() => !side.Connection.IsSelected, cancellationToken).ConfigureAwait(false);
            return "next";
        }
        catch (SecsException)
        {
            return "failed";
        }
    }

    private async ValueTask<string?> DisconnectAsync(IStepContext context, CancellationToken cancellationToken)
    {
        await SessionOf(context).DisconnectAsync(From(context), context.Flag("separate"), cancellationToken).ConfigureAwait(false);
        return "next";
    }

    /// <summary>Says until when a step may take, once the library's timer is there.</summary>
    private static void NoteWait(IStepContext context, bool isOver, TimeSpan limit)
    {
        if (!isOver)
        {
            context.Waiting(limit);
        }
    }
}
