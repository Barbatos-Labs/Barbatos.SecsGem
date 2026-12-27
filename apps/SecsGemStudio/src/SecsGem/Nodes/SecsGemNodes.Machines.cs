// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Diagnostics.CodeAnalysis;
using Barbatos.SecsGem;
using Barbatos.SecsGem.Gem;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.SecsGem.Links;
using Barbatos.SecsGemStudio.SecsGem.Messages;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.SecsGem.Nodes;

internal sealed partial class SecsGemNodes
{
    private IEnumerable<KeyValuePair<string, INodeExecutor>> Machines() =>
    [
        Trigger("equipment.on-command", OnCommand),
        Step("equipment.trigger-event", TriggerEventAsync),
        Step("equipment.set-alarm", (context, token) => ChangeAlarmAsync(context, set: true, token)),
        Step("equipment.clear-alarm", (context, token) => ChangeAlarmAsync(context, set: false, token)),
    ];

    private IDisposable OnCommand(ITriggerContext context) => SessionOf(context).Listen(new CommandListener(
        context.Text("command"),
        (byte)Math.Min(context.Count("hcack"), byte.MaxValue),
        arrival =>
        {
            if (arrival is not null)
            {
                _ = context.Begin(arrival.Done, ("message", new MessageValue(arrival.Frame, arrival)));
            }
            else
            {
                _ = context.Begin(after: null);
            }
        }));

    private async ValueTask<string?> TriggerEventAsync(IStepContext context, CancellationToken cancellationToken)
    {
        var session = SessionOf(context);
        var @event = context.Count("event");
        Defined(context, session.MachineEndpoint.Definition.Events.Any(known => known.Id == @event), "event", @event.Invariant());
        var values = new Dictionary<uint, Func<SecsItem>>();

        foreach (var (name, value) in Named(context, "values"))
        {
            var variable = session.MachineEndpoint.Definition.Variables.Find(variable => variable.Name == name);
            Defined(context, variable is not null, "variable", name);
            Make(context, "values", variable.Format, value).Dispose();

            if (variable.Kind == VariableKind.Status)
            {
                // A status is what the machine is, so it stays so after the event.
                session.Memory.Set(variable.Id, value);
            }
            else
            {
                values[variable.Id] = () => Items.Make(variable.Format, value)!;
            }
        }

        var why = WhyNotReported(session, session.Machine.Model.IsEventEnabled(@event), "the host has turned it off");
        var telling = session.Machine.TriggerEventAsync(@event, values, cancellationToken);
        NoteWait(context, telling.IsCompleted, session.Link.Timers.T3);
        await TellAsync(context, telling, why, "event", @event.Invariant()).ConfigureAwait(false);
        return "next";
    }

    private async ValueTask<string?> ChangeAlarmAsync(IStepContext context, bool set, CancellationToken cancellationToken)
    {
        var session = SessionOf(context);
        ulong alarm = context.Count("alarm");
        Defined(context, session.MachineEndpoint.Definition.Alarms.Any(known => known.Id == alarm), "alarm", alarm.Invariant());
        var isNews = session.Machine.IsAlarmSet(alarm) != set;
        var why = WhyNotReported(session, session.Machine.Model.IsAlarmEnabled(alarm), "the host has turned it off");

        if (isNews)
        {
            context.Trace.Add(stamp => new AlarmChanged(stamp, session.MachineEndpoint.Id, alarm, set));
        }

        var telling = set ? session.Machine.SetAlarmAsync(alarm, cancellationToken) : session.Machine.ClearAlarmAsync(alarm, cancellationToken);
        NoteWait(context, telling.IsCompleted, session.Link.Timers.T3);
        await TellAsync(context, telling, why, "alarm", alarm.Invariant()).ConfigureAwait(false);
        return "next";
    }

    /// <summary>Ends the run if a machine is to do what it does not have. In a run a variable may have said what.</summary>
    private static void Defined(IStepContext context, [DoesNotReturnIf(false)] bool isDefined, string what, string id)
    {
        if (!isDefined)
        {
            throw context.Fail(IssueKinds.NotDefined, null, ("endpoint", context.Machine.Name), ("what", what), ("id", id));
        }
    }

    /// <summary>Says so if the host has not been told. The machine goes on all the same.</summary>
    private static async ValueTask TellAsync(IStepContext context, ValueTask<bool> telling, string? why, string what, string id)
    {
        if (!await telling.ConfigureAwait(false))
        {
            context.Trace.Add(stamp => new IssueNoted(
                stamp,
                IssueKinds.NotReported.At(context.Where, ("what", what), ("id", id), ("reason", why ?? "it did not get through"))));
        }
    }

    private static string? WhyNotReported(LinkSession session, bool isEnabled, string turnedOff)
        => !session.Machine.IsCommunicating ? "the machine is not communicating"
            : !session.Machine.IsOnline ? "the machine is off-line"
            : !isEnabled ? turnedOff
            : null;
}
