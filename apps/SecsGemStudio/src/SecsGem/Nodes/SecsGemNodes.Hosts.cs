// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem;
using Barbatos.SecsGem.Gem;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.SecsGem.Links;
using Barbatos.SecsGemStudio.SecsGem.Messages;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.SecsGem.Nodes;

internal sealed partial class SecsGemNodes
{
    private delegate ValueTask<bool> Question(GemHost host, IStepContext context, CancellationToken cancellationToken);

    private IEnumerable<KeyValuePair<string, INodeExecutor>> Hosts() =>
    [
        Ask("host.establish-communications", async (host, _, token) => await host.EstablishCommunicationsAsync(token).ConfigureAwait(false) is GemCommunicationAcknowledgement.Accepted),
        Ask("host.are-you-there", async (host, _, token) => await host.AreYouThereAsync(token).ConfigureAwait(false) is not null),
        Ask("host.request-online", async (host, _, token) => await host.RequestOnlineAsync(token).ConfigureAwait(false) is GemOnlineAcknowledgement.Accepted or GemOnlineAcknowledgement.AlreadyOnline),
        Ask("host.request-offline", async (host, _, token) => await host.RequestOfflineAsync(token).ConfigureAwait(false) is GemOfflineAcknowledgement.Acknowledged),
        Ask("host.define-reports", DefineReportsAsync),
        Ask("host.link-events", async (host, context, token) => await host.LinkEventsAsync(Groups(context, "events", "event", "reports"), token).ConfigureAwait(false) == 0),
        Ask("host.enable-events", async (host, context, token) => await host.EnableEventsAsync(context.Flag("enabled"), Ids(context["events"]), token).ConfigureAwait(false) == 0),
        Ask("host.enable-alarm", async (host, context, token) => await host.EnableAlarmAsync(context.Flag("enabled"), context["alarm"] is { } alarm ? Id(alarm) : 0, token).ConfigureAwait(false) == 0),
        Ask("host.start-trace", async (host, context, token) => await host.StartTraceAsync(TraceOf(context), token).ConfigureAwait(false) == 0),
        Ask("host.read-status", (host, context, token) => ReadAsync(host.ReadStatusAsync(Ids(context["variables"]), token), context)),
        Ask("host.read-constants", (host, context, token) => ReadAsync(host.ReadConstantsAsync(Ids(context["constants"]), token), context)),
        Step("host.send-command", SendCommandAsync),
        Step("host.wait-for-event", WaitForEventAsync),
        Trigger("host.on-event", context => OnArrival(context, 6, 11, IdAt(context, "event", place: 1))),
        Trigger("host.on-alarm", context => OnArrival(context, 5, 1, IdAt(context, "alarm", place: 1))),
        Trigger("host.on-trace-data", context => OnArrival(context, 6, 1, IdAt(context, "trace", place: 0))),
    ];

    /// <summary>Makes a node that asks the machine something and goes on by what it says.</summary>
    private KeyValuePair<string, INodeExecutor> Ask(string key, Question question) => Step(key, (context, cancellationToken) =>
    {
        var session = Selected(context, EndpointRole.Host);
        return AskAsync(context, session, question, cancellationToken);
    });

    private static async ValueTask<string?> AskAsync(IStepContext context, LinkSession session, Question question, CancellationToken cancellationToken)
    {
        using var exchange = Exchange.Begin();
        string port;

        try
        {
            var asking = question(session.Host, context, cancellationToken);
            NoteWait(context, asking.IsCompleted, session.Link.Timers.T3);
            port = await asking.ConfigureAwait(false) ? "done" : "refused";
        }
        catch (SecsTimeoutException)
        {
            return "timeout";
        }
        catch (SecsRefusedException)
        {
            port = "refused";
        }
        catch (SecsDecodeException exception)
        {
            // It is no yes, and nobody can say what it is.
            NoteUnreadable(context, exception);
            return "refused";
        }
        catch (SecsException exception) when (!session.HostSide.Connection.IsSelected)
        {
            throw Down(context, session, exception);
        }

        if (exchange.Reply is { } reply)
        {
            context.Output("reply", new MessageValue(reply));
        }

        return port;
    }

    private static NodeFailedException Down(INodeContext context, LinkSession session, SecsException exception)
        => new(IssueKinds.LinkDown.At(context.Where, ("endpoint", session.MachineEndpoint.Name), ("error", exception.Message)), exception);

    private static async ValueTask<bool> DefineReportsAsync(GemHost host, IStepContext context, CancellationToken cancellationToken)
    {
        var reports = Groups(context, "reports", "id", "variables");

        return (reports.Count == 0
            ? await host.DeleteAllReportsAsync(cancellationToken).ConfigureAwait(false)
            : await host.DefineReportsAsync(reports, cancellationToken).ConfigureAwait(false)) == 0;
    }

    private static async ValueTask<bool> ReadAsync(ValueTask<SecsMessage> asking, IStepContext context)
    {
        using var reply = await asking.ConfigureAwait(false);

        if (reply.Item is { } values)
        {
            context.Output("values", new ItemValue(values.ToByteArray()));
        }

        return true;
    }

    private ValueTask<string?> SendCommandAsync(IStepContext context, CancellationToken cancellationToken)
    {
        var session = Selected(context, EndpointRole.Host);
        var message = CommandOf(context);

        return AskAsync(context, session, AskCommandAsync, cancellationToken);

        async ValueTask<bool> AskCommandAsync(GemHost host, IStepContext step, CancellationToken token)
        {
            using (message)
            {
                using var reply = await session.HostSide.Connection.SendAsync(message, token).ConfigureAwait(false);

                if (Items.ToId(reply.Item is { IsList: true, Count: > 0 } body ? body[0] : reply.Item) is not { } hcack)
                {
                    throw step.Fail(IssueKinds.Unexpected, null, ("error", "The answer to the command has no HCACK in it."));
                }

                step.Output("hcack", new NumberValue(hcack));

                // 4 is yes too: the machine does it and says so with an event.
                return hcack is 0 or 4;
            }
        }
    }

    private static SecsMessage CommandOf(IStepContext context)
    {
        var name = context.Text("command");
        var command = context.Machine.Definition.Commands.Find(command => command.Name == name);
        var parameters = new List<SecsItem>();

        foreach (var (parameter, value) in Named(context, "parameters"))
        {
            var format = command?.Parameters.Find(definition => definition.Name == parameter)?.Format;
            var item = format is { } given ? Make(context, "parameters", given, value) : Items.Make(value);
            parameters.Add(SecsItem.L(SecsItem.A(parameter).Named("CPNAME"), item.Named("CPVAL")));
        }

        return new SecsMessage(2, 41)
        {
            Name = "HostCommandSend",
            Item = SecsItem.L(SecsItem.A(name).Named("RCMD"), SecsItem.L([.. parameters])),
        };
    }

    private async ValueTask<string?> WaitForEventAsync(IStepContext context, CancellationToken cancellationToken)
    {
        var session = SessionOf(context);
        var isIt = IdAt(context, "event", place: 1);

        return await FindAsync(
            context,
            session.HostSide.Arrivals,
            frame => frame is { Stream: 6, Function: 11 } && isIt(frame),
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Waits for a message that nobody on this way has had yet.</summary>
    private static async ValueTask<string?> FindAsync(IStepContext context, FrameHistory history, Func<FrameSent, bool> match, CancellationToken cancellationToken)
    {
        var limit = context.Seconds("seconds");

        var found = await history.FindAsync(
            context.Since,
            frame => match(frame) && !context.HasTaken(frame),
            limit,
            () => context.Waiting(limit),
            cancellationToken).ConfigureAwait(false);

        if (found is null)
        {
            return "timeout";
        }

        context.Take(found);
        context.Output("message", new MessageValue(found));
        return "received";
    }

    private IDisposable OnArrival(ITriggerContext context, byte stream, byte function, Func<FrameSent, bool> isIt)
        => SessionOf(context).HostSide.Listen(new Listener(
            stream,
            function,
            isIt,
            arrival => context.Begin(arrival.Done, ("message", new MessageValue(arrival.Frame, arrival)))));

    /// <summary>Looks for the identifier of a node at a place of the body. One that is not given is any.</summary>
    private static Func<FrameSent, bool> IdAt(INodeContext context, string parameter, int place)
    {
        if (context[parameter] is not { } value)
        {
            return _ => true;
        }

        var wanted = Id(value);

        return frame =>
        {
            try
            {
                using var body = Bodies.Read(frame);
                return body is { IsList: true } && place < body.Count && Items.ToId(body[place]) == wanted;
            }
            catch (SecsDecodeException)
            {
                return false;
            }
        };
    }

    private static GemTraceRequest TraceOf(IStepContext context) => new(
        context.Count("trace"),
        context.Seconds("seconds"),
        Whole(context, "samples"),
        Whole(context, "group"),
        [.. Ids(context["variables"]).Select(id => (uint)id)]);

    private static int Whole(IStepContext context, string parameter)
        => context.Count(parameter) is <= int.MaxValue and var number
            ? (int)number
            : throw context.Fail(IssueKinds.BadValue, parameter, ("parameter", parameter), ("value", $"'{context[parameter]}'"), ("expected", $"a number up to {int.MaxValue}"));

    private static ulong Id(ParameterValue value) => value is NumberValue number ? (ulong)number.Number : 0;

    private static ulong[] Ids(ParameterValue? value) => value is ListValue list ? [.. list.Items.Select(Id)] : [];

    private static List<(ulong, IReadOnlyList<ulong>)> Groups(INodeContext context, string parameter, string id, string members)
        => context[parameter] is ListValue list
            ? [.. list.Items.OfType<GroupValue>().Select(group => (Id(group[id]!), (IReadOnlyList<ulong>)Ids(group[members])))]
            : [];

    private static IEnumerable<(string Name, ParameterValue Value)> Named(INodeContext context, string parameter)
        => (context[parameter] as ListValue)?.Items.OfType<GroupValue>().Select(group => (group["name"]!.ToString()!, group["value"]!)) ?? [];

    private static SecsItem Make(INodeContext context, string parameter, Domain.Equipment.ItemFormat format, ParameterValue value)
        => Items.Make(format, value)
            ?? throw context.Fail(IssueKinds.BadValue, parameter, ("parameter", parameter), ("value", $"'{value}'"), ("expected", $"what goes into {format}"));
}
