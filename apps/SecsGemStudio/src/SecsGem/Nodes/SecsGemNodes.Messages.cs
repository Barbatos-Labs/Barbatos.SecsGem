// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGem;
using Barbatos.SecsGem.Serialization.Sml;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.SecsGem.Links;
using Barbatos.SecsGemStudio.SecsGem.Messages;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.SecsGem.Nodes;

internal sealed partial class SecsGemNodes
{
    private IEnumerable<KeyValuePair<string, INodeExecutor>> Messages() =>
    [
        Step("message.send", SendAsync),
        Step("message.reply", ReplyAsync),
        Trigger("message.on", OnMessage),
        Step("check.expect-message", ExpectAsync),
        Value("data.body", (_, context) => BodyOf(context)),
        Value("data.item-at", ItemAt),
    ];

    private async ValueTask<string?> SendAsync(IStepContext context, CancellationToken cancellationToken)
    {
        var from = From(context);
        var session = Selected(context, from);
        var connection = session.Side(from).Connection;
        using var message = Written(context);
        using var exchange = Exchange.Begin();

        try
        {
            if (!message.ReplyExpected)
            {
                await connection.PostAsync(message, cancellationToken).ConfigureAwait(false);
                return "next";
            }

            var asking = connection.SendAsync(message, cancellationToken);
            NoteWait(context, asking.IsCompleted, session.Link.Timers.T3);
            (await asking.ConfigureAwait(false)).Dispose();
        }
        catch (SecsTimeoutException)
        {
            return "timeout";
        }
        catch (SecsRefusedException)
        {
            // The other end said no, and that is an answer too. The scenario can look at it.
        }
        catch (SecsDecodeException exception)
        {
            NoteUnreadable(context, exception);
            return "next";
        }
        catch (SecsException exception) when (!connection.IsSelected)
        {
            throw Down(context, session, exception);
        }

        if (exchange.Reply is { } reply)
        {
            context.Output("reply", new MessageValue(reply));
        }

        return "next";
    }

    private static async ValueTask<string?> ReplyAsync(IStepContext context, CancellationToken cancellationToken)
    {
        var asked = context.Need<MessageValue>("message");
        using var message = Written(context);

        var why = asked.Arrival is { } arrival
            ? await arrival.AnswerAsync(message, cancellationToken).ConfigureAwait(false)
            : "it is not one that has just arrived";

        return why is null
            ? "next"
            : throw context.Fail(IssueKinds.CannotAnswer, "message", ("message", asked.ToString()), ("reason", why));
    }

    private IDisposable OnMessage(ITriggerContext context)
    {
        if (!ParameterRules.TryReadStreamFunction(context.Text("message"), out var stream, out var function))
        {
            throw context.Fail(IssueKinds.MissingParameter, "message", ("parameter", "message"));
        }

        var answers = context.Feeds("message", "message.reply");

        return SessionOf(context).Side(From(context), isFar: true).Listen(new Listener(
            stream,
            function,
            _ => true,
            arrival => context.Begin(answers ? null : arrival.Done, ("message", new MessageValue(arrival.Frame, arrival))),
            answers));
    }

    private async ValueTask<string?> ExpectAsync(IStepContext context, CancellationToken cancellationToken)
    {
        if (!ParameterRules.TryReadStreamFunction(context.Text("message"), out var stream, out var function))
        {
            throw context.Fail(IssueKinds.MissingParameter, "message", ("parameter", "message"));
        }

        var from = From(context);

        return await FindAsync(
            context,
            SessionOf(context).Tap.Messages,
            frame => frame.From == from && frame.Stream == stream && frame.Function == function,
            cancellationToken).ConfigureAwait(false);
    }

    private static ItemValue? BodyOf(INodeContext context)
    {
        if (context.Input("message") is not MessageValue message)
        {
            return null;
        }

        using var body = message.ReadBody();
        return body is null ? null : new ItemValue(body.ToByteArray());
    }

    private static object? ItemAt(string port, INodeContext context)
    {
        if (context.Input("item") is not ItemValue item)
        {
            return null;
        }

        var path = context.Text("path");
        var places = path.Split('.', StringSplitOptions.TrimEntries).Select(part => int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var place) ? place : -1).ToArray();

        if (places.Contains(-1))
        {
            throw context.Fail(IssueKinds.BadValue, "path", ("parameter", "path"), ("value", $"'{path}'"), ("expected", "places with dots between them, such as 1.0"));
        }

        using var whole = item.Read();
        return Items.At(whole, places) is not { } found ? null : port == "value" ? Items.ToValue(found) : new ItemValue(found.ToByteArray());
    }

    /// <summary>Reads the message that somebody wrote in the node, or else the template it names.</summary>
    private static SecsMessage Written(IStepContext context)
    {
        var sml = context.Text("sml");

        if (sml.Length == 0)
        {
            var name = context.Text("template");

            sml = Id<MessageTemplate>.TryParse(name, out var id) && context.Project.FindMessage(id) is { } template
                ? template.Sml
                : throw context.Fail(IssueKinds.NotInProject, "template", ("what", "message"), ("id", name));
        }

        try
        {
            // What is in the field has been filled in for the lot, and what a template has has not.
            return SmlConvert.ParseSml(context.Filled(sml));
        }
        catch (SecsException exception)
        {
            throw context.Fail(IssueKinds.BadSml, "sml", ("error", exception.Message));
        }
    }
}
