# Barbatos.SecsGem.Gem

The GEM (SEMI E30) layer for **.NET 8, 9 and 10**: both state models, the standard message set,
and host-configured reporting - on top of an HSMS link that already works. Both ends of it:
`GemEquipment` is the machine, and [`GemHost`](#the-other-end-of-the-conversation) is the host
driving it.

> Part of **[Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem)** - a modern, allocation-conscious SECS-II / HSMS-SS / GEM stack
> for .NET 8, 9 and 10.

**Not every row here is right yet.** The messages GEM requires are; some of the rest were written
from a reference that turned out to be wrong. `GemAgainstTheCatalogueTests` lists the ones that
still differ from [the catalogue](../Barbatos.SecsGem.Catalog/README.md): parts of streams 6 and 7.
Ask for those only from this library's own other end.

## Install

```
dotnet add package Barbatos.SecsGem.Gem
```

## A piece of GEM equipment, whole

```csharp
services
    .AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddGemEquipment((model, provider) =>
    {
        var chamber = provider.GetRequiredService<Chamber>();

        model
            .AddStatusVariable(2, "Pressure", () => SecsItem.F8(chamber.Pressure), "mbar")
            .AddDataVariable(10, "LotId", () => SecsItem.A(chamber.LotId))
            .AddEvent(1_001, "ProcessEnd")
            .AddReport(5_000, 2, 10)
            .AddAlarm(new GemAlarm
            {
                Id = 9_000,
                Text = "Chamber pressure outside the setpoint window",
                SetEventId = 2_000,
                ClearEventId = 2_001,
            })
            .AddRemoteCommand("START", (context, _) =>
            {
                chamber.Start(context.GetText("LOTID")!);

                // Accepted and not finished. Completion arrives as a collection event.
                return ValueTask.FromResult(GemHostCommandAcknowledgement.CompletionLater);
            });
    })
    .RunAsHostedService();
```

That is the whole of it. S1F13 establish-communications with a retry delay, the control state
model, S1F1, S1F3, S2F13/F15, S2F17/F31, S2F33/F35/F37, S2F41 and S5F3 are all answered; S6F11 and
S5F1 go out when you say so:

```csharp
await equipment.TriggerEventAsync(1_001);
await equipment.SetAlarmAsync(9_000);
```

`TriggerEventAsync` returns `false` rather than throwing when the event is disabled, unknown, or
there is nobody to tell. Every one of those is ordinary operation - a host that disabled an event
has said it does not want it - and ordinary operation should not look like a fault.

## A selected link is not a conversation

This is the distinction the whole layer exists to keep.

```csharp
connection.IsSelected      // the bytes can flow
equipment.IsCommunicating  // both sides have agreed to talk
```

HSMS Select means a socket is up and framed. GEM communication means both entities have exchanged
S1F13 and S1F14 and agreed they are ready for application messages. Equipment that reports an event
on the strength of the first is equipment a host is entitled to ignore - and nothing here will:
every outbound report checks `IsCommunicating` first.

| `GemCommunicationState` | |
| --- | --- |
| `Disabled` | Switched off. No S1F13 goes out; one that arrives is denied. |
| `WaitingToRetry` | Enabled, not communicating: waiting out the retry interval, or waiting for a link. |
| `WaitingForAcknowledge` | S1F13 is out and unanswered. E30's WAIT CRA. |
| `Communicating` | Agreed. Application messages may flow. |

The retry delay is why `WaitingToRetry` exists. Without it, two entities that come up together spend
the day exchanging denied requests, each one a transaction the other has to answer. It runs on
`TimeProvider`, so a test advances a clock instead of waiting thirty seconds.

## Off-line is two different states, and the difference matters

```csharp
equipment.ControlState    // EquipmentOffline, AttemptOnline, HostOffline, OnlineLocal, OnlineRemote
equipment.IsOnlineRemote  // may the host command this machine?
```

`EquipmentOffline` is the machine's own decision. `HostOffline` is the host having asked with S1F15.
Both refuse remote commands, and collapsing them would leave an operator with no way to find out
why the machine is not taking orders.

Two consequences you can observe:

- **S1F1 answers with a zero-length list while off-line**, not with the model name. E30 is specific
  about this: it is how a host learns the machine is alive but not available without asking a
  second question.
- **S1F17 is refused with ONLACK 1 while the equipment itself is off-line.** The machine's own
  decision is not the host's to overrule, and answering 0 would promise a transition that is not
  going to happen.

A remote command is gated on the control state by default:

```csharp
.AddRemoteCommand("START", handler)                                // needs OnlineRemote
.AddRemoteCommand("PP-SELECT", handler, requiresRemoteControl: false)  // a read is fine in local
```

## The host defines the reports, not you

This is the part of GEM that makes equipment usable by a host nobody wrote it for. You declare the
variables; the host says which ones it wants, grouped how it likes, attached to which events.

| Message | What the host is doing | Answered with |
| --- | --- | --- |
| S2F33 | Define reports - or delete them all with an empty list | DRACK |
| S2F35 | Link reports to a collection event | LRACK |
| S2F37 | Enable or disable events | ERACK |
| S5F3 | Enable or disable alarms | ACKC5 |

Those four live in `GemEquipmentModel`, and each one returns the acknowledgement code E30 says it
should. A batch that fails validation **changes nothing at all**, because a host told DRACK 4 is
entitled to assume its definition was rejected in full. Deleting a report also unlinks it, because
a link to a report that no longer exists is not a link.

**Only the host's own empty list means "all of them".** In GEM the list of none is the biggest thing
a host can ask for - every status variable at S1F3, every event at S2F37, the deletion of a report
at S2F33 and of every link at S2F35, every program at S7F17, a whole stream at S2F43 - so an element
this end cannot read (a zero-length `U4`, text that is not digits, a number no `U4` holds) is never
dropped to make the list shorter. A row that changes something refuses the message: DRACK and LRACK
2, ERACK 1, ACKC7 `LengthError`, RSPACK 1, VLAACK 1. A row that answers keeps the element's place
with the zero-length item an unknown identifier gets, so a positional reply stays positional. A row
that takes one identifier - S6F7, S6F15, S6F17, S6F19, S6F27 - answers an unreadable one as an
identifier it does not have, never as identifier zero, which a machine may well declare. Each of
those used to do the most a host can ask for; none of them was tested, because no test had ever sent
one.

**And a command runs with the parameters the host sent, or not at all.** S2F41's list is pairs of
`CPNAME` and `CPVAL`, and a pair this end cannot read - a name with no value, a name that is not
text, a list where a pair belongs - used to be skipped, so START ran with three of the host's four
parameters and answered `Accepted`. Now the command is refused with HCACK 3 and the reply's list
names each parameter it could not take, with the `CPACK` the reference gives for it: 1 for a name
that is not text (echoed as it arrived), 3 for a pair with no value or more than one. **A name given
twice is refused too**, `CPACK` 2, because the handler is given one value per name and keeping the
last would be choosing for the host. A blank name is a name, and the handler sees it. S7F41 carries
the same list and its `CMDA` has no parameter code, so it answers `CannotPerformNow`. The handler is
never run with a list the host did not send. A host built on this package reads the list back with
`GemHost.SendHostCommandAsync`, below.

The state is reset when communication is re-established, which `ResetLinkStateOnDisconnect`
controls. A host that reconnects has not re-sent its definitions and E30 never promised they
survived - keeping them would be inventing a guarantee, and it shows up as a host receiving a
report it never asked for.

## And it can be asked what it has

The reports above assume the host already knows the identifiers. These are how it finds them out
on a machine nobody wrote it for:

| Message | The host is asking | Answered with |
| --- | --- | --- |
| S1F5 | Give me status in form *n* | S1F6 - SV, in form order |
| S1F7 | ... and tell me what they are called | S1F8 - SVNAME beside every SV |
| S1F11 | What status variables are there? | S1F12 - SVID, SVNAME, UNITS |
| S1F21 | What data variables are there? | S1F22 - VID, DVVALNAME, UNITS |
| S1F23 | What collection events are there, and what is each about? | S1F24 - CEID, CENAME, VID |
| S2F29 | What constants, and what may I set them to? | S2F30 - ECID, ECNAME, ECMIN, ECMAX, ECDEF, UNITS |
| S5F5 | What alarms are there, and which are in alarm now? One item holding every ALID, zero-length for all | S5F6 - ALCD, ALID, ALTX |
| S5F7 | Which alarms are enabled? | S5F8 - the same shape, enabled only |
| S6F15 | Give me this event's reports now | S6F16 |
| S6F19 | Give me this one report now | S6F20 |

**S1F11 and S1F21 are not each other.** E30 keeps status variables and data variables apart, and
the two namelists keep them apart too: a status variable asked for by S1F21 comes back named
nothing, exactly as an identifier the machine has never heard of does. That is not pedantry - a
host that read one list as the other would build reports out of variables the machine will not
report.

**S1F24 answers what an event is about, not what the host asked to be told.** The variables a
collection event names are the machine's own description of it, declared in the model; the reports
linked to it with S2F35 are the host's current subscription, and the two move independently.
Relink the event to a single-variable report and the namelist does not change. So the event's own
variable list is declared where the event is:

```csharp
.AddEvent(1_001, "ProcessEnd", [2u, 10u, 11u])   // what this event is about
.AddEvent(1_002, "Loaded")                       // an event about nothing in particular
```

An event with no variables is a legitimate answer and not a refusal: S1F24 has no way to say "I
decline to tell you", and a machine may well have an event that is simply an occurrence.

**A form is the machine's, where a report is the host's.** S1F5 and S1F7 ask for status "in form
*n*", and `SFCD` is that *n*: a `B[1]` with **no table of values**, so which form a code selects is
the machine's to document and this library carries the byte - exactly as it carries an
`HOCMDNAME`. So the model declares them:

```csharp
.AddStatusForm(1, ControlStateVariable, PressureVariable)   // what form 1 means here
.AddStatusForm(9, PressureVariable)
```

A host cannot define one with S2F33, a re-establish does not clear them, and a form naming a
variable the machine has not got - or a *data* variable, where the row asks for status - is caught
at `Build()` rather than answered short a value. A form the machine does not have is the
zero-length list those rows use as a refusal, since neither carries an acknowledgement code.

Three of the namelists carry a decision worth knowing about:

```csharp
.AddConstant(new GemEquipmentConstant
{
    Id = 100, Name = "PressureSetpoint", Units = "mbar",
    Read = () => SecsItem.F8(chamber.Setpoint),
    Write = item => chamber.TrySetpoint(item.FirstValueOrDefault<double>()),

    // For S2F30 only. Write still has the last word on what is accepted.
    Minimum = () => SecsItem.F8(100d),
    Maximum = () => SecsItem.F8(2_000d),
    Default = () => SecsItem.F8(1_013.25d),
})
```

**A bound nobody documented is a zero-length item, not a zero.** Leave `Minimum` off and S2F30 says
so. The two are different answers, and a host acting on the second would refuse values the machine
would have taken. The bounds are for the namelist and nothing else - a setpoint may be limited by
what the chamber is doing right now, which no static minimum can express, so `Write` remains the
authority.

**Enabled and in-alarm are different questions.** S5F3 configures the first; S5F6 reports the
second, in ALCD's top bit:

```csharp
await equipment.SetAlarmAsync(9_000);
equipment.IsAlarmSet(9_000);                  // true - the chamber is out of range
equipment.Model.IsAlarmEnabled(9_000);        // whether the host wants to hear about it
```

The in-alarm state is tracked even when nothing can be reported, because the machine is in alarm
whether or not there is a host to tell. Collapsing the two would have listed every alarm as quiet
while the chamber was out of range.

**S6F15 answers a disabled event.** S2F37 governs what the equipment sends on its own; a host
asking directly has already said it wants this one now.

## Cancelling a command the machine is already running

```csharp
await host.SendProgramCommandAsync("RECIPE-7", "START", []);

// ... and then changing your mind.
var cmda = await host.CancelProgramCommandAsync("RECIPE-7", "START");
```

```csharp
equipment.AnswerProgramCommandCancel = (programId, command) => running.TryStop(programId, command)
    ? GemRemoteCommandAcknowledgement.Performed
    : GemRemoteCommandAcknowledgement.CannotPerformNow;
```

**S7F43 names the command by the same two items that started it**, because there is no command
identifier anywhere in stream 7. So a host that sent one command for a program can cancel it, and a
host that sent the same command twice has said nothing the reference can tell apart.

**It refuses by default**, with `CannotPerformNow` rather than `DoesNotExist` - a machine that
tracks nothing in flight is not saying the command never existed, it is saying it will not stop it,
and a host deciding whether to wait or to give up needs those apart. The cancel also does **not**
check the command against the model, which is the one place it differs from S7F37: a command may
have been withdrawn since it was started, and a host that could not then cancel it would be stuck
with something running that nothing can stop.

This row was refused for nine chapters on the ground that cancelling "needs a register of commands
in flight that neither this library nor the reference has". The second half is true; the first is a
confusion, because *this library* needs no register - it carries a `PPID` and an `RCMD` and hands
back a `CMDA`, which is item for item what S7F37 already does. The same error `TRJOBMS` exposed in
stream 4: an argument about what an application must track, mistaken for one about what the row
carries.

## A report that says what its values are

S6F19 answers with a report's values in the order the report defines them, so a host has to have
read a namelist already to know what the third number is. **S6F17 answers the same report with
each value identified and its units attached**:

```csharp
using var reply = await host.RequestAnnotatedReportAsync(5_000);

foreach (var value in GemHost.ReadAnnotatedReport(reply))
{
    Console.WriteLine($"{value.VariableId} = {value.Value} {value.Units}");
}
```

The values are **views into the reply**, which the caller owns - the same contract an event
report's values have, with the caller in the handler's place. `ReadAnnotatedReport` is static
because a stored S6F18 can be read later without a link.

## Reading back what the host configured

A host that restarts, or one that takes over from another, does not know what is defined. Sending
the definitions again is not a way to find out, because sending them is what changes the table.
S2F51 to S2F64 ask, one question for each thing a host configures:

| Method | Row | Answer |
| --- | --- | --- |
| `ReadReportIdsAsync` | S2F51 | every `RPTID` |
| `ReadReportDefinitionsAsync` | S2F53 | the variables in each report |
| `ReadEventLinksAsync` | S2F55 | each event's name and the reports linked to it |
| `ReadEnabledEventsAsync` | S2F57 | the events that report |
| `ReadSpoolingAsync` | S2F59 | what S2F43 selected, function by function |
| `ReadTraceIdsAsync` | S2F61 | every running trace |
| `ReadTracesAsync` | S2F63 | each trace as the `GemTraceRequest` that started it |

```csharp
foreach (var report in await host.ReadReportDefinitionsAsync([]))   // an empty list asks for all
{
    Console.WriteLine($"{report.Id}: {string.Join(", ", report.VariableIds)}");
}
```

**None of the replies has a code for "no such thing"**, so the machine answers an identifier it
does not have with the shape and nothing in it: a report without variables, an event without a name
or reports, a trace that takes no samples. A report cannot be defined empty and a trace of no
samples is one that was stopped, so those two cannot be mistaken for something real. `Exists` on the
first two says it, and so does a `TotalSamples` of nought on a trace. An identifier the machine
cannot read keeps its place as a zero-length list.

**`ReadTracesAsync` also teaches the host the traces it reads**, so S6F1 groups from a trace this
host did not start, or one that was given other variables since, are divided rightly from then on.

S2F59 is answered only by a machine with a spool, and S2F61 and S2F63 only by one with traces. One
source prints these fourteen rows and no second one confirms them.

## Two ways to say that an event happened

Stream 6 has two rows whose whole body is `DATAID` and `CEID` - S6F3 and **S6F25**, the
notification report send - and on the wire they are the same two items in the same formats:

```csharp
await equipment.SendDiscreteVariableDataAsync(1_000);   // S6F3
await equipment.SendNotificationReportAsync(1_000);     // S6F25

host.EventReportReceived += (_, args) =>
{
    // 11, 13, 3 or 25. Nothing in the body can tell the last two apart.
    Console.WriteLine($"S6F{args.Function}: event {args.EventId}");
};
```

**S6F25 was refused over a *shape* rather than a field** - one of only two rows here ever refused
that way, S7F35 being the other, and both are served now. Its two items are both defined and both
already read here; what
was open is whether a report list follows them, because the reference records this row exactly as
it records S6F16 - and S6F16 is served here carrying a whole event report. The tie-break is to ask
*why* S6F16's body exceeds its record:
**S6F15 is the Event Report _Request_**, and a reply to a request for a report has to carry one.
Nothing asks an S6F25 for anything, and `RPTID` - the item that makes a report list a report list -
is named by S6F11's row, by S6F13's and by S6F28's in this very family, but by none of the other
three rows of that family.

So what keeps the two rows apart is the reference and not their bytes: E5 gives the notification
report its own request - S6F27, above - and its own enable, S6F29, **and both are here now**. The
enable stayed out for several chapters because `NRED` is the flag that row exists to carry and
nothing defines it, which is one true half and one that does not follow: S6F29 is S2F37 item for
item, same order and same direction, so `NRED` stands where the defined `BOOLEAN CEED` stands, and
a flag read as a boolean needs no code table to be told from its opposite.

So **which form to announce with is no longer the application's to guess**: a host turns the
notification form off for a CEID with `EnableNotificationReportAsync`, and
`SendNotificationReportAsync` answers `false` for it while `SendDiscreteVariableDataAsync` keeps
going. Three gates now rather than two - the event must be one the machine declares, the host must
not have disabled it with S2F37, and the notification form must not be disabled for it with S6F29 -
and both forms are held for a host that is away, unless it chose with S2F43 not to have them. Every
declared event starts notifying, because the reference gives no default and starting empty would
switch off a form this library already sent.

## Data that is not an event

Everything above hangs off a `CEID`. Two rows of stream 6 have no `CEID` anywhere in them, which
is the whole reason they exist - a log an operator dumped, or a trace the machine gathered on its
own, has nowhere else in the stream to go:

```csharp
// The machine, pushing. The item is consumed by the call.
await equipment.SendUnformattedDataAsync(SecsItem.B(contents));

// The host, pulling - by the identifier it saw go past.
using var reply = await host.RequestDataTransferAsync(41);
```

```csharp
// What the machine has filed under an identifier. Returns a fresh item, or null for nothing.
equipment.AnswerDataTransfer = id => store.TryGet(id, out var bytes) ? SecsItem.B(bytes) : null;

host.UnformattedDataReceived += (_, args) =>
{
    Archive(args.DataId, args.Data);        // a view; the handler is the whole of its life
    args.Acknowledgement = GemReportAcknowledgement.Error;   // only if it could not be stored
};
```

**`V` is carried exactly as it arrives**, because the reference defines no format for it. That is
not a decision taken here: S6F11 carries `V` as well and is a row the reference illustrates in
full, so the reading was already in the stream before these rows were served. A handler that sets
nothing on the event args accepts.

`AnswerDataTransfer` returns nothing by default, and a machine that answers nothing is answering
honestly - S6F8 has no acknowledgement item, so an empty body is the only way the row can say "not
here".

## A value every second, without asking every second

A trace is the answer to a host that wants a variable sampled on an interval. It names the
variables, the period, how many samples it wants and how many should travel together; the
equipment samples on its own clock and sends a group when it has one:

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddGemEquipment(model => { /* ... */ })
    .AddGemTraces()                              // S2F23, S2F61, S2F63, and the S6F1 groups
    .RunAsHostedService();
```

```csharp
// From the host: 600 samples of two variables, one a second, ten to a message.
await host.StartTraceAsync(new GemTraceRequest(1, TimeSpan.FromSeconds(1), 600, 10, [2, 3]));
```

Sixty messages rather than six hundred, which is the whole point of REPGSZ.

**The sampling happens on the equipment's own loop.** The timer does nothing but say which trace is
due; reading the variables and building the report happen where every other message is handled, so
a sample is never taken while a handler is halfway through changing the thing being sampled.

**Each sample is the value at its own moment.** A trace is not three reads of whatever the variable
holds when the group goes out - that would make the interval meaningless.

```csharp
_pressure = 100; // sample 1
_pressure = 200; // sample 2
_pressure = 300; // sample 3
// one S6F1 carrying 100, 200, 300
```

**A group is one list of values, and the message does not say where a sample ends.** S6F1 carries
`TRID`, `SMPLN`, `STIME` and a list of `SV`: every variable of the first sample, then every variable
of the next. Two samples of two variables are four values in one list. `GemHost` divides it, because
it remembers how many variables the trace it started has:

```csharp
host.TraceDataReceived += (_, e) =>
{
    // [[pressure, flow], [pressure, flow], ...], valid only inside the handler
    foreach (var sample in e.Samples ?? [])
    {
        Store(sample[0].FirstValueOrDefault<double>(), sample[1].FirstValueOrDefault<double>());
    }
};
```

A list that is not whole samples has a value missing somewhere and every later one under the wrong
variable, so it is refused with `ACKC6` 1, logged, and raised to nobody. For a trace this host did
not start - its previous run did, and the groups were spooled - `Samples` is null and `Values` holds
everything in the order it arrived, for a handler that knows the trace, until `ReadTracesAsync` has
asked the machine about it. The same goes for a group
that arrives while a `TRID` is being given another number of variables. Until chapter 115 both ends
of this library wrote and read a list for each sample, which only this library understood.

**SMPLN and STIME describe the last sample in the group**, which is what lets a host put a group
that arrived late back in order. A trace group goes out through the same path as an event report,
so one that cannot be delivered is spooled rather than lost.

**The last group goes even when it is short.** A trace of three samples in groups of two sends two
and then one: the host asked for three, and holding the third back for a group that will never fill
would lose it.

**TIAACK names the reason.** The five refusals are the five ways an S2F23 can be wrong, and each is
something a host can fix:

| Code | Means |
| --- | --- |
| 1 | More variables than `MaxTraceVariables` |
| 2 | As many traces already running as `MaxTraces` |
| 3 | DSPER was not a period this equipment can sample on |
| 4 | A variable it does not have - or a *data* variable, which only has a value inside the event it belongs to |
| 5 | REPGSZ does not fit the samples asked for |

One caveat worth knowing: E5's own table for TIAACK is these six codes, while
[`Barbatos.SecsGem.Catalog`](../Barbatos.SecsGem.Catalog/README.md) flags S2F24 as a representative
entry and lists only 0 and 1. Both agree on the only thing a host must get right - zero is accepted
- so a host that tests for zero is safe against either reading.

**A request for zero samples is a request to stop.** E5 defines S2F23 as *initialising* a trace, so
re-initialising a running TRID to take none of them and cancelling it are the same request;
`StopTraceAsync` sends exactly that. The standard leaves room for reading zero as "run for ever"
instead, and this is the safer of the two: a host that meant "stop" and was understood as "for ever"
floods, while one that meant "for ever" and was understood as "stop" gets no data and asks again.

A re-initialised TRID needs no new slot, which is how a host changes a running trace's period. And
a trace does not survive a re-established link: it is host configuration, like a report definition,
and a host that has forgotten about one has no TRID left to cancel it with.

## A limit, and a message when the value crosses it

The other way of not polling. The host says which level it cares about; the equipment reports a
collection event when a variable crosses it, either way:

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddGemEquipment(model => model
        .AddStatusVariable(2, "Pressure", () => SecsItem.F8(chamber.Pressure), "mbar",
            limitEventId: 2_500, limitMinimum: 0, limitMaximum: 2_000)
        .AddEvent(2_500, "PressureLimitCrossed"))
    .AddGemLimits()                              // S2F45 and S2F47
    .RunAsHostedService();
```

```csharp
// From the host: tell me when the pressure goes over 1100, and when it is back under 1050.
var reply = await host.DefineVariableLimitsAsync([new(2, [new GemVariableLimit(1, 1_050, 1_100)])]);
```

**One limit is one threshold, and its two numbers are the deadband.** The value is above the limit
once it reaches the upper number and below it once it reaches the lower one. In between it is on the
side it was on before, so a value that wobbles there is reported once and not at every wobble. To
hear a pressure leave a window, set a limit at each end of it.

**The first look reports nothing**, because there is nothing to have crossed from. A value first
seen inside the deadband is on neither side until it leaves.

**The limit is the host's and the event is the machine's.** S2F45 carries no CEID, so E30 leaves the
collection event to the equipment - which is why `limitEventId` is on the variable. A variable
without one cannot have limits, and `LVACK` 2 says so.

**`CheckLimitsAsync` is called by the application, when a value changes.** Nothing in this layer
knows when a chamber's pressure moves - a variable is a delegate it reads on demand - so the
alternative was a timer on every monitored variable with a period nobody asked for. A machine that
already raises events when it does things has the right moment to hand:

```csharp
chamber.Drift();
await equipment.CheckLimitsAsync(PressureVariable);
```

One look is one event, however many limits the value went through. `LimitsCrossed` is raised first
with the limits and the direction, for a machine that puts them in its reports.

**A definition changes what it names.** Limits the message does not mention stay; `Removed`
undefines some, a definition with nothing in it undefines all of a variable's, and a request with
nothing in it undefines every limit on the machine.

**One fault and nothing changes.** The reply lists each thing that was wrong - the variable, the
limit and why - and the limits in force are the ones from before. A half-applied definition would
leave the host guessing which half it got.

## Holding reports for a host that is not there

A machine does not stop while the host is away. Spooling is E30's answer: hold what could not be
delivered, and let the host decide what to do with it.

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddGemEquipment(model => { /* ... */ })
    .AddGemSpooling()                            // bounded, in memory
    .RunAsHostedService();
```

```csharp
equipment.SpoolState;            // Inactive, Active, Full
equipment.SpoolCountActual;      // held now
equipment.SpoolCountTotal;       // held since spooling became active
equipment.SpoolCountDiscarded;   // lost because it was full
equipment.SpoolStartTime;        // how much history is on offer
```

Those five are E30's spool status variables, and wiring them as SVIDs is a line each - the
numbering is yours.

**It never pushes the backlog.** When communication returns, the equipment waits. The host sends
**S6F23** with RSDC 0 to ask for the spooled data or RSDC 1 to throw it away, and the equipment
answers S6F24. A host that has just come up may not want an hour of history, and that is its call
to make rather than something it has done to it.

**The answer goes first.** The transmit runs on the equipment's own loop, and it is started only
once the S6F24 has been flushed - so a host that reads frames in order never meets a report before
the acknowledgement that announced it. Queueing the transmit ahead of the answer left the two racing
for the link, and the loop could win. A request sent with W clear gets no S6F24 and its transmit all
the same, and if the S6F24 cannot be sent the messages stay held for the host's next S6F23.

Three things in here are decisions worth knowing:

**A held report carries the values from when the event happened.** The spool holds an *encoded*
message, not a note to go and read the variables later:

```csharp
_pressure = 500;
await equipment.TriggerEventAsync(ProcessEnd);   // held, at 500
_pressure = 1200;                                // the machine moves on
// ... the host returns, asks with S6F23, and receives 500
```

A report timestamped an hour ago carrying today's pressure is worse than no report at all.
Encoding at spool time also hands the pooled buffers straight back, which matters when a thousand
reports are waiting for a host that returns in an hour.

**`TriggerEventAsync` still returns `false` for a held report.** Nothing reached the host, so
saying it had would be a lie. `SpoolCountActual` is what distinguishes kept from dropped. An event
the host *disabled* is never held - putting it in the spool would only deliver it later, which is
not what disabling it meant.

**A full spool keeps the oldest by default.** A host replaying a backlog wants the beginning of
what it missed: the first events after the link dropped are the ones that explain the rest.
`GemSpoolOverflowPolicy.DiscardOldest` is there for equipment where the latest value matters more
than the history.

`MaxSpoolTransmit` caps one burst. Without it, a thousand transactions land the moment a link
recovers, which is how equipment knocks over the host that was waiting for it.

Equipment that calls neither `AddGemSpooling` nor `AddGemFileSpooling` does not spool, and answers
S9F5 for S6F23 - "I do not do that", which is a different answer from RSDA 2 and a more useful one
for a host deciding whether to wait.

### A spool that outlives the process

`AddGemSpooling` holds reports in memory, and loses them when the equipment is upgraded, crashes or
loses power - three of the more likely reasons a host was not there. `AddGemFileSpooling` writes
each held message to a directory instead:

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddGemEquipment(model => { /* ... */ })
    .AddGemFileSpooling()                        // Barbatos:Gem:SpoolDirectory
    .RunAsHostedService();
```

Same `SpoolCapacity`, same `SpoolOverflow`, same S6F23. The difference is what is there when the
process comes back: `GemFileSpool` adopts the records still in the directory, and the equipment
adopts what the spool is holding - so `SpoolCountActual` is right, S6F23 Transmit is accepted rather
than refused, and **`SpoolStartTime` is the oldest held message's own timestamp rather than the time
the process started.** A host reads that variable to work out how much history it is being offered,
and the restart is not when the history began.

**One file per message, not one append-only log.** A log is the obvious shape and the wrong one: the
head has to be removed, so there is a read cursor that must be as durable as the log; the file grows
until something compacts it; and a record half written when the power went has to be found with a
checksum. A file per message replaces all three with a rename. The record is written under
`.spooling` and `File.Move`d into place, and a move within one directory is atomic - so a message is
either entirely a record or not a record at all. The price is a directory entry per held message,
which `SpoolCapacity` bounds.

Those three steps - write through, temporary name, rename - are **shared source** with the seven
keyed stores in this repository (`src/Shared/DurableRecordDirectory.cs`), and this spool uses
exactly that part of it: the **record format stays its own**, because a spool is a queue with a head
and a capacity rather than a store you look things up in. A partial is therefore named by appending,
`0000000000000000017.spool.spooling`, and the sweep that clears one is a pattern on the extension -
so a directory written by an older version, where a partial was `0000000000000000017.spooling`, is
swept just the same.

```
spool/
  0000000000000000017.spool     a held message
  0000000000000000018.spool
```

The sequence, not a timestamp: three reports raised inside the same millisecond still have an
order, and a host replaying a spool is reading a sequence of events. A reopened spool carries on
from the highest number it finds, so a message appended after a restart files behind the ones
already held rather than in front of them.

**Writes go through to the disk.** `FileOptions.WriteThrough`, which costs a disk round trip per
held message and is the entire point: a buffered write the operating system has not flushed is
exactly what a power cut takes, and a spool that lost its contents to the failure it exists for
would be worse than no spool - the equipment would have reported the message held.

**A record that cannot be read is dropped, and counted.** `GemFileSpool.Unreadable` and
`Discarded` are both observable. A spool that kept retrying a record it cannot read would never
deliver the messages behind it: every S6F23 would stop on the same file. The same goes for a record
whose body is not a decodable item tree - the spool stores bytes and cannot know, so the equipment
catches that one, drops it and carries on with the next.

**A filesystem fails in ways memory does not.** A full disk, a revoked permission, a volume that
went away: none of them takes the equipment down. A report that cannot be written is not reported
as held, and the spool state goes to `Full` - which is what a host needs to know, since from its
side the difference between "out of room" and "out of disk" is nothing it can act on differently.

One spool per directory. Two over the same one would hand the same host each other's messages and
fight over the sequence numbers.

## Service programs, which are not recipes

Stream 2's first twelve functions are E5's own capability and nothing to do with E30. They look
like stream 7 until you see what a host can do with one:

| | A service program | A process program |
| --- | --- | --- |
| the name | `SPID`, text | `PPID`, text |
| the body | `SPD`, binary | `PPBODY`, binary here |
| what you can do | send, fetch, **run**, read the **results** | send, fetch, verify, delete |

**It runs.** S2F7 and S2F9 have no stream 7 equivalent at all, and that is why this is a capability
of its own rather than a second flavour of recipes:

```csharp
services.AddSecsGem(builder.Configuration)
    .AddGemEquipment(...)
    .AddGemServicePrograms();            // or AddGemServicePrograms<MyStore>()
```

```csharp
// The host. The inquire is not optional - see below.
await host.InquireServiceProgramAsync("LEAK-CHECK", program.Length);
await host.SendServiceProgramAsync(program);          // ReadOnlyMemory<byte>
await host.RunServiceProgramAsync("LEAK-CHECK");

using var results = await host.ReadServiceProgramResultsAsync("LEAK-CHECK");
```

**S2F3 carries no identifier.** Only the program - so the `SPID` it is filed under is the one from
the S2F1 before it, and a send with no granted inquire behind it is refused because there is nothing
to file it under. The grant is consumed, not held: one send per inquire.

**An empty program is refused.** A zero-length `SPD` is the only way S2F6 has to say "no such
program", so one that was stored could never be fetched.

**The send and the run answer with different items.** `SPAACK` is accepted or an error. `CSAACK`
says why: busy, no such program, or a program this machine cannot run.

**Results are one item in any format but a list**, so `ReadServiceProgramResultsAsync` hands back a
`SecsItem`, which is the caller's to dispose. On the machine, `Run` answers with a
`GemServiceProgramRun`:

```csharp
Run = (id, program) =>
{
    if (interpreter.IsBusy)
    {
        return GemServiceProgramRun.Refuse(GemServiceProgramRunAcknowledgement.Busy);
    }

    using var readings = SecsItem.F8(interpreter.Execute(program));
    return GemServiceProgramRun.Completed(readings);     // copied
},
```

One source prints these six rows and nobody confirms them.

### Service programs that outlive the process, and results that do not

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddGemEquipment(model => { /* ... */ })
    .AddGemServicePrograms(new GemFileServiceProgramStore(
        Path.Combine(AppContext.BaseDirectory, "service-programs"))
    {
        Run = (id, program) => RunOnTheMachine(id, program),
    })
    .RunAsHostedService();
```

`GemFileServiceProgramStore` keeps each program in a file, the same way the recipe and process
program stores do. `AddGemFileServicePrograms(directory)` is the shorter way in, and it leaves `Run`
at its default - which refuses - so a machine that really runs service programs builds the store
with its own delegate, as above. The run is the machine's own wiring, which is why it is a property
and not a durable fact.

**The results of a run are not written down**, and that is the one judgement this store had to make.
Everything else here is what a host told the machine, and comes back. A result is what the machine
*produced* by running code, and a restarted machine has run nothing - so answering S2F9 out of a file
would be claiming a run that never happened. The host sends S2F7 again, and the program is still
there to run. The in-memory store already makes the smaller version of this argument: it clears a
program's results when the program is replaced, because they are the output of code that is no longer
there.

| | survives | why |
| --- | --- | --- |
| the programs | yes | a host wrote them and asked this machine to keep them |
| the results of a run | **no** | what the machine produced, and after a restart it has produced nothing |
| `Run` | no | not state: the machine's own wiring, supplied on every start |
| `Capacity`, `MaxLength` | no | configuration, not anything a host said |

A host reading S2F10 after a restart gets a **zero-length** item, which `GemHost` hands back as
`null`. So does one asking about a program that ran and produced nothing: the row cannot tell them
apart.

Records carry `.spd`. The store this one replaces named programs by number and wrote
`.serviceprogram`; those files are left where they are and not read.

## Three more rows of stream 2

```csharp
// S2F27 - start processing: this program, here, on this material. Refused unless the machine says
// otherwise. An empty LOC is null, and leaves the place to the machine.
equipment.AnswerInitiateProcessing = asked => store.Has(asked.ProgramId)
    ? chamber.TryStart(asked.Location, asked.ProgramId, asked.Materials)
        ? GemRemoteCommandAcknowledgement.Performed
        : GemRemoteCommandAcknowledgement.CannotPerformNow
    : GemRemoteCommandAcknowledgement.DoesNotExist;

// S2F39 - may the host send something too big for one block? Granted unless it says otherwise.
equipment.AnswerMultiBlockInquiry = (dataId, length) => length > Capacity
    ? GemGrant.NoSpace
    : GemGrant.Accepted;

// S2F43 - hold these for me while I am away, and nothing else.
var reply = await host.SelectSpoolingAsync([
    new GemSpoolSelection(6, [11]),   // just the event report
    new GemSpoolSelection(5, []),     // every message of stream 5
]);
```

**S2F27 is read whole or refused.** A `MID` that cannot be read is a wafer the host would believe
was being processed, so the machine is not asked. `MID` and `PPID` may also be binary, and this
library's names are text, so those are refused too.

**S2F39 is S6F5 the other way round**, and the two grants differ by exactly one code: `GRANT` has a
duplicate-identifier refusal that `GRANT6` has not, because a stream 6 inquire names nothing that
could be duplicated. This package reads both now, so `GemGrant` and `GemMultiBlockGrant` are two
types on purpose.

**S2F43 says what to spool, and it is the whole of the answer.** A stream it does not name is not
spooled. A stream with **no functions means all of it**, and an **empty request turns spooling
off**. Until a host sends one, everything in `GemEquipment.SpoolableMessages` is held.

**One stream in error and nothing changes.** `RSPACK` 1 comes back with the streams that were wrong
and why: spooling is not allowed for stream 1, this machine has no stream 77, S6F12 is a reply.

A report that is not selected is **dropped and logged**. `SpooledMessages` is what is in force;
`SelectSpooledMessages` sets it from the machine's side, for a starting point or after a restart.

## Reset and initialize, the last row of stream 2

```csharp
.AddReset(new GemReset
{
    Code = 1,                                    // what reset 1 means here is yours to document
    Handler = (code, ct) => ValueTask.FromResult(
        chamber.IsIdle ? GemResetAcknowledgement.Ok : GemResetAcknowledgement.Denied),
    AfterReply = (code, ct) => controller.RestartAsync(ct),   // after S2F20 has gone out
})
```

```csharp
// The host's side. Ok means accepted, not done - and the link may go away next.
var answer = await host.ResetAsync(1);
```

**What a code does is for the machine to document.** `RIC` names 1 as a power up reset, calls 0 "not
used" and reserves the rest. One source prints that table and nobody confirms it, so any code can be
declared.

**Decide in `Handler`; reset in `AfterReply`.** The handler's answer goes back as S2F20, and
`AfterReply` runs only on `Ok` and only once that reply has been flushed - the order S6F23 keeps
between its answer and the spool it then sends, for the same reason: a reset that restarts the
controller or drops the link before then loses the answer the host is waiting for. A host that
sends S2F19 with the wait bit clear gets no answer, and an accepted reset is still performed.

**Every refusal is one code.** `RAC` has done and denied and reserves the rest, so a code the
machine does not declare, a reset needing remote control while the host is not in charge - true by
default, as for a remote command - a body that is not a code, and a handler that threw all answer
Denied, and the equipment's log says which. A host that gets a code from the reserved range reads
`GemResetAcknowledgement.Other`, never `Ok`.

## Recipes, if the machine has any

Stream 7 moves process programs - recipes - onto the machine and off it. It is **opt-in**, and that
is the interesting part:

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddGemEquipment(model => { /* ... */ })
    .AddGemProcessPrograms()                     // in memory; see "Recipes that outlive the process"
    .RunAsHostedService();
```

| Message | The host is doing | Answered with |
| --- | --- | --- |
| S7F1 | May I send you this program, this many bytes? | S7F2 (PPGNT) |
| S7F3 | Here it is | S7F4 (ACKC7) |
| S7F5 | Send me this one back | S7F6 - PPID and PPBODY, or a zero-length list |
| S7F7 | What do you have? | S7F8 - the PPID list |
| S7F9 | Is this body the one you hold? | S7F10 (ACKC7) |
| S7F17 | Delete these - or all of them, with an empty list | S7F18 (ACKC7) |
| S7F19 | What do you have? | S7F20 - the PPID list |
| S7F31 | Do you have this one at all? | S7F32 (PPGNT) |
| S7F37 | Run this command, about this program | S7F38 (CMDA) |
| S7F41 | ... and with these parameters | S7F42 (CMDA) |

Five of those are rows the reference **illustrates** rather than defines, and they are here because
the measurement said so rather than because the table looked copyable. The argument is in
[`SecsCatalogStream7Tests`](../../tests/Barbatos.SecsGem.Catalog.UnitTests/SecsCatalogStream7Tests.cs),
and it comes to this: **stream 7 has no gaps at all.** Every name it uses is defined, and two of
them - `PPGNT` and `ACKC7` - are named by no other stream in the whole reference, so its firm
ground is its own vocabulary. That is the inverse of the four streams this repository has refused,
every one of which has gaps *and* nothing of its own. Six of the nine pairs added read their body
off a documented row in stream 7 itself; the three command pairs borrow `RCMD`, `CPNAME`, `CPVAL`
and `CMDA` from stream 2, where this library already serves them.

**S7F7 and S7F19 are the same question.** The reference names S7F8 "Process Program Directory Data"
and S7F20 "Current EPPD Data", and gives both bodies one item: a list of `PPID`. Nothing in it
tells them apart, so answering them differently would be inventing a distinction - one handler
serves both, and a host calls whichever the machine on the other end understands.

**S7F9 is the one message in stream 7 that cannot report its own finding.** A verify exists to
discover that the body you hold is not the body here, and `ACKC7` has no code for that: its seven
names are acceptance, permission not granted, a length error, matrix overflow, PPID not found, mode
unsupported and performed later. So equipment written to this library answers `NotFound` for an
unknown identifier, `LengthError` for a body of the wrong length - which is exactly what it says -
and `PermissionNotGranted` for one of the right length and the wrong contents, the table's nearest
word for "I will not confirm that". The comparison is logged, because the code cannot carry it.
**Treat anything but `Accepted` as "not verified"** rather than reading the reason out of the code:
another machine may well choose differently.

**S7F31 uses two of `PPGNT`'s six codes and the other four answer S7F1.** The item exists for a
load grant, so `AlreadyHave` is yes and `InvalidId` is no, while `Ok` means "go ahead and send" -
an answer to a question nobody asked here. Compare on `AlreadyHave`, not on "anything but a
refusal". It is also far cheaper than the directory for one identifier: a machine holding several
hundred recipes answers this with one byte.

**S7F37 and S7F41 are S2F21 and S2F41 with a program named**, and they run the same command table
for that reason - a machine that can be told to START has one START whether or not the host
mentioned a recipe. The program reaches a handler as `GemRemoteCommandContext.ProcessProgramId`:

```csharp
.AddRemoteCommand("START", (context, _) =>
{
    // Empty for S2F21 and S2F41, set for the stream 7 pair. A command naming a program the
    // machine has not got never reaches here - it is refused as CannotPerformNow, because
    // CMDA 1 would claim the *command* does not exist.
    var recipe = context.ProcessProgramId;

    return ValueTask.FromResult(GemHostCommandAcknowledgement.Accepted);
})
```

Both are declared with the process program capability and not with the core set, although the
command table they use is the core set's: stream 7 is declared by equipment that manages programs,
so a machine with no recipes answers S9F3 for the whole stream rather than refusing one function
of it.

**And two things the machine says first.** Everything else in stream 7 is the host asking, which
means an operator editing a recipe at the machine is invisible until somebody asks for the
directory:

```csharp
await equipment.NotifyProgramChangedAsync("RECIPE-7");    // S7F29
await equipment.NotifyProgramSelectedAsync("RECIPE-7");   // S7F39
```

Both return the host's `ACKC7`, or `null` when there was nobody to tell. **Neither is spooled**, and
that is deliberate: a held "RECIPE-7 changed" would reach a host that can get something strictly
better by asking, since S7F7 answers with the directory as it is *now*. Reports and alarms are
spooled because a host reads those as history; these are prompts to look, and a stale prompt is
worse than none.

**Equipment that calls neither `AddGemProcessPrograms` nor `AddGemFormattedProcessPrograms` does
not answer stream 7 at all.** The routing table is the declaration of what an entity understands,
so leaving both out means the connection reports S9F3 - "I do not do stream 7" - which is true and
useful. Declaring the messages and then refusing every one with an acknowledgement code would be
neither. That is why `ProcessProgramMessages` is a separate list from `HandledMessages`.

**Four of the rows above are about a program rather than a flavour**, and a stream and function may
be declared only once - so S7F7, S7F17, S7F19, S7F31, S7F37 and S7F41 live in
`ProcessProgramMessages` and their handlers consult whichever stores are configured. **A machine
that offers only formatted recipes and wants them calls both methods.** The sample does, and says
so; getting this wrong is a T3 timeout rather than an error, because an undeclared function is
answered with an S9F5 that arrives as a new primary while the host is still waiting for a reply.

**S7F1 exists so a refusal is cheap.** A recipe can be megabytes. The host names the identifier and
the length first, and the equipment answers on the strength of that:

```csharp
public ValueTask<GemProcessProgramGrant> InquireAsync(string id, int length, CancellationToken ct)
    => ValueTask.FromResult(length > _budget ? GemProcessProgramGrant.NoSpace : GemProcessProgramGrant.Ok);
```

Where recipes actually live is the application's business - a file, a database row, something a
controller already owns - so `IGemProcessProgramStore` is an interface with a usable default rather
than a storage decision baked in. `GemInMemoryProcessProgramStore` is enough for a simulator or for
recipes regenerated at start-up; anything that must survive a restart wants its own.

One thing the interface insists on: **the body you are handed is only valid for the length of the
call.** It is a window onto the message that arrived, and that message is disposed as soon as the
handler returns. Copy what you keep - the in-memory store does.

### Formatted recipes, the second capability of stream 7

An unformatted process program is a PPBODY: bytes the equipment stores and hands back, whose
meaning is between the host and the machine. A **formatted** one is structure E5 defines, and S7F23
carries it as a list of four - PPID, the MDLN and SOFTREV it was written for, and a list of CCODE
commands each with its own parameters. It is a capability of its own:

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddGemEquipment(model => { /* ... */ })
    .AddGemProcessPrograms()                     // the unformatted half, and S7F17/S7F19 with it
    .AddGemFormattedProcessPrograms()            // S7F23, S7F25, the verify, the inquire, the directory
    .RunAsHostedService();
```

| Message | The host is doing | Answered with |
| --- | --- | --- |
| S7F23 | Here is a structured recipe | S7F24 (ACKC7) |
| S7F25 | Send that one back | S7F26 - the same four items, or a zero-length list |
| S7F27 | Is this structure the one you hold? | S7F28 (ACKC7) |
| S7F33 | May I send you this one? | S7F34 (PPGNT) |
| S7F35 | What structured recipes do you hold? | S7F36 - every one of them, whole |

### The matrix, stream 7's third capability

A process program matrix is E5's third object in this stream, with three transactions of its own and
nothing else: S7F13 asks whether one may be sent, S7F11 sends it, S7F15 asks whether the machine
holds the one the host has. There is **no matrix request and no matrix directory** anywhere in the
reference.

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddGemEquipment(model => { /* ... */ })
    .AddGemProcessProgramMatrices()               // S7F11, S7F13, S7F15 - and nothing else
    .RunAsHostedService();
```

```csharp
var grant = await host.InquireProcessProgramMatrixAsync("MATRIX-1", matrix.Length);
await host.SendProcessProgramMatrixAsync("MATRIX-1", matrix);

// The read-back, and the only one a matrix has: the host already holds the bytes.
var held = await host.VerifyProcessProgramMatrixAsync("MATRIX-1", matrix);
```

**These three rows were refused for a dozen chapters, on two reasons, and both were answered by one
decision.** The first was that a matrix "could be written and never read" - which had searched the
family for a row whose name says Request or Directory and found neither. **S7F15 is the read**: the
host holds the bytes, so what it needs is not a copy but an answer to "do you hold these", and this
library serves exactly that row for the plain half at S7F9 and the formatted half at S7F27. A
capability with no read-back at all is already here too, and has been since stream 10 - `IGemTerminal`
has one method and nothing reads a terminal.

The second was that the matrix rows are item for item the plain ones, so a matrix would be stored
under a `PPID` that S7F5 hands back as a plain program. True of a shared store, and this one is not
shared: **the matrix is its own capability with its own store and its own opt-in list**, and S7F5,
S7F19 and S7F31 have never seen it. There is no delete either, because the reference gives the
family none - a host that wants a matrix gone sends another one.

The second pair are S7F9's and S7F1's twins for this half, and each has a difference worth
knowing. **The verify compares the whole structure** - the model name and the software revision as
well as the commands - because a program whose commands match but which was written for another
machine is not the same program, which is the entire reason `MDLN` and `SOFTREV` are in the body.
And **the inquire cannot refuse on capacity.** `IGemProcessProgramStore` has an `InquireAsync`
whose purpose is exactly that refusal; `IGemFormattedProcessProgramStore` has none, and adding a
method would break every store anybody has already written. So `NoSpace`, `Busy` and
`WillNotAccept` are unreachable at S7F33, a `PPGNT` of `Ok` is not a promise that S7F23 will be
accepted, and the acknowledgement to *that* message remains the one that decides. `LENGTH` is read
and discarded: read, because a body that does not carry it is not this message; discarded, because
acting on it would mean inventing a capacity the store never declared.

The two program halves are independent: equipment may offer either, both, or neither - and the
matrix below is a third, independent of them again. **S7F17 and S7F19 come with the unformatted
half**, because a stream and function may be declared only once and deleting or listing a program
is not per-format. Register both and those two handlers cover both
stores: a formatted program appears in S7F20 beside the unformatted ones, an identifier that exists
in both is listed once, and an S7F17 naming a program only one store has is still ACKC7 0 - saying
"no such program" because the other half had not heard of it would be refusing something that just
happened.

**S7F35 is the one directory that is per-format**, which is why it belongs to this half and why it
is worth having at all: nothing else here lets a host ask which of a machine's programs are
structured, let alone fetch them in one message.

```csharp
foreach (var program in await host.RequestFormattedProcessProgramDirectoryAsync())
{
    Console.WriteLine(program);        // RECIPE-7 (BRBTOS-1 0.1.0, 2 commands)
}
```

**It answers with the programs and not with their names**, and that was refused for a dozen chapters
as a body whose readings disagree - the reference's other two directory requests, S7F7 and S7F19,
are answered with a list of `PPID` and nothing else. What settles it is *which* item each row
names: S7F8 and S7F20 name `PPID` alone, S7F36 names `PPID` **and** `PPBODY`, and `PPBODY` is named
by nine rows of this stream of which seven are served - in every one of the seven it is the program
itself. Three of the seven are unformatted rows carrying bytes and four are formatted ones carrying
the structure, this row among them. The silence of the other two directories is evidence about
them, not about a row that speaks.

And the other reading would have refused the row rather than shaped it: a formatted directory
returning identifiers alone does the job S7F20 does, S7F20 is one of the reference's definitions
where this row is one of its illustrations, and the firmer source wins. **A reading that makes a
row redundant is a reading to doubt**, because the reference wrote the row anyway.

A host reads both shapes even though this end writes one, since the nesting is an inference: a
single unwrapped program is understood too, and cannot be confused with a directory of four
because a program's first item is text where a directory's is a list. An entry that reads as neither
throws `SecsException`, one in a flavour this end does not represent included: S7F36 has no
acknowledgement item to tell the machine with, and a directory without the program would tell the
host the machine does not hold it. `ListProcessProgramsAsync` asks for the names alone.

A formatted program arrives as data rather than as a window onto the message, so
`IGemFormattedProcessProgramStore` has nothing to say about copying:

```csharp
public ValueTask<GemProcessProgramAcknowledgement> SaveAsync(
    GemFormattedProcessProgram program, CancellationToken ct)
{
    foreach (var command in program.Commands)
    {
        _recipes.Add(program.Id, command.Code, command.Parameters);
    }

    return ValueTask.FromResult(GemProcessProgramAcknowledgement.Accepted);
}
```

**A body this stack cannot represent is refused, not reshaped.** E5 types CCODE `U1[1]`, and a
PPARM here is text, so a command code that will not fit in a byte or a parameter that arrived as a
number is answered with ACKC7 5, `ModeUnsupported` - *I do formatted process programs, just not
that flavour of one*. The alternative is telling a host its recipe landed when what landed was
something else. A body that is not the shape E5 defines at all is ACKC7 2, the `LengthError` S7F3
already uses for a body it could not read; a host told "length error" for a numeric PPARM would go
looking for the wrong thing.

Nothing is trimmed on the way back out except PPID, MDLN and SOFTREV, which are fixed-width fields
in E5. A PPARM that arrived space-padded is returned padded, because S7F26 has to give back what
S7F23 sent and a trim is not reversible.

MDLN and SOFTREV arrive as the host sent them, and nothing here compares them against
`GemOptions.ModelName`. Whether a machine accepts a recipe written for another model is a fab
decision, and the store gets the whole program and can refuse it.

### Recipes that outlive the process

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddGemEquipment(model => { /* ... */ })
    .AddGemFileProcessPrograms(Path.Combine(AppContext.BaseDirectory, "programs-plain"))
    .AddGemFileFormattedProcessPrograms(Path.Combine(AppContext.BaseDirectory, "programs-formatted"))
    .AddGemFileProcessProgramMatrices(Path.Combine(AppContext.BaseDirectory, "programs-matrix"))
    .RunAsHostedService();
```

Stream 7 is the most used transfer in this stack, and a recipe a host spent a shift validating is
not something to send again because a controller was upgraded. The three stores keep each program in
a file - written through, committed with a rename, the identifier *inside* the record so a `PPID`
never becomes part of a path - and adopt whatever is in the directory when they are constructed. The
mechanism is shared source with the four transfer packages; the README of
[`Barbatos.SecsGem.Recipes`](../Barbatos.SecsGem.Recipes/README.md) sets it out at length.

**Three things are this stream's own.**

**The grant is computed, not remembered.** S7F1 asks for room and S7F3 sends, and the answer to
S7F1 is worked out from what is held - so unlike every other durable store here, stream 7 has
nothing in flight for a restart to end. A machine that comes back says `AlreadyHave` for a recipe it
still has, which is S7F1 doing its job rather than a fault, and a host that treated it as one would
be insisting the machine forget what it was sent.

**A formatted program is written down as the body S7F23 carries.** The in-memory store's remarks had
said structure would be easier to persist than bytes; it is the other way round - bytes are one
field and a payload, where structure needs a nesting - so the honest format for structure is the one
the standard already defines, written and read by the codec that does it for the wire. The
alternative was a second format for the disk, kept in step with the first by hand. One consequence:
a record whose item is not the shape the codec expects reads as nothing at all and the program stays
out of the directory, which is the codec's own rule - mangling a recipe into something storable
would be worse than refusing it, because the sender was told its recipe landed.

**The extension is load-bearing.** Records are `.processprogram`, `.formattedprogram` and `.matrix`,
and that is not decoration: all three records are an identifier and a payload, so a store pointed at
another's directory would otherwise adopt its programs and answer S7F5 with them - the matrix
chapter's separation, which is about *stores*, carried onto a disk where the same mistake is
available again and quieter. A store pointed at the wrong directory now finds nothing. Give each
store a directory of its own anyway: sharing one works, and is tested, but the sweep of unfinished
writes is directory-wide.

| | survives | why |
| --- | --- | --- |
| the programs, formatted and plain | yes | what a host sent |
| the matrices | yes | likewise - and **only** `Forget` removes one, since stream 7 gives the family no delete |
| the grant | not a thing | computed from what is held, so there is nothing to keep |
| `Capacity`, `MaxBodyLength` | no | this machine's configuration, not anything a host said |

A record the disk refuses to delete is a **refusal**, not a silent success: the program keeps its
place in the index so the store and the disk agree, and the host is told `PermissionNotGranted` -
the nearest honest code, `ACKC7` having nothing that means "I could not".

## Identifiers are numbers, not U4s

```csharp
<L [1] <U4 [1] 2>>     // works
<L [1] <U1 [1] 2>>     // works
<L [1] <U8 [1] 2>>     // works
<L [1] <A  [1] '2'>>   // works
```

GEM says an SVID is "a number". Equipment that only accepts `U4` works with the host it was tested
against and fails with the next one, which is the single most common shape of SECS interop bug.
Every identifier this layer reads goes through one tolerant reader; the ones it writes are `U4`,
and a `U8` where no `U4` holds the value.

**Tolerant of the format, and never of the value.** A clamp keeps order and loses identity, so a
number this layer *matches* is read as itself or refused - the `DATAID` of S2F39, and at the host's
end the `DATAID` of S6F3, S6F5, S6F9, S6F11, S6F13 and S6F25 and S6F1's `TRID` and `SMPLN`. Each
used to be clamped onto 4294967295, which named a message or a trace the far end never sent. A
number that is only *ordered* against a store's room is refused when no store could be told it - an
S2F1, S7F1 or S7F13 length no `int` holds, an S2F39 `DATALENGTH` no `U4` holds - which is `NoSpace`
and not the smaller length a clamp made of it. And a name-list (S1F12, S1F22, S1F24, S2F30) echoes
the identifier it was asked about as itself. **An S2F1 this end cannot read takes back the grant an
earlier one was given**, because the S2F3 after it answers this inquire and not the last one.

And one number is only **reported**: the `ERRCODE` in S5F14, S5F15 and S5F18, which this end hands
to its caller and neither matches nor orders. So an unreadable one costs the code and not the
refusal it came with - `GemExceptionRecoveryResult.ErrorCode` is a `uint?`, and `null` is a code
that was not given, was not a number or was past any `U4`. It used to be clamped, or nought, which
is the code an acceptance carries. A machine with a reason and no number for it answers
`Refuse(null, "why")`, and the field goes out zero-length.

## The clock a host may set

S2F31 lets a host set the equipment clock. This implementation keeps an offset of its own and
applies it to the time it **reports**:

```csharp
equipment.Now    // TimeProvider.GetUtcNow() + whatever the host set
```

So a host that sets the clock changes what S2F18 answers and what timestamps reports carry, and
changes nothing else on the machine. Nothing here touches the operating system clock, which is not
a decision a SECS message should be able to make. Set `AcceptHostClockSet` to `false` to answer
TIACK 1 instead.

## Configuration

```json
{
  "Barbatos": {
    "Gem": {
      "ModelName": "BRBTOS-1",
      "SoftwareRevision": "0.1.0",
      "DefaultControlState": "OnlineRemote",
      "EstablishCommunicationsRetryInterval": "00:00:30",
      "EventReportsExpectReply": true
    }
  }
}
```

Validated on start, so a `ModelName` too long for MDLN fails the host rather than surfacing days
later as equipment a host refuses to talk to.

## Two actors, and the one place they overlap

The equipment is an actor, like the connection underneath it. Link transitions arrive on a channel
and one loop processes them - because `HsmsConnection.StateChanged` is raised *on the connection's
own actor loop*, so establishing communications from inside that handler would stall the link it is
establishing communications over.

Inbound handlers run on the connection's dispatch loop, which is single-reader, so they never run
concurrently with each other - only with the equipment's own loop. That one overlap is the only
place to be careful, and it is where the first version of this layer had a bug: an S1F13 from the
host while the equipment's own S1F13 was still in flight gave two writers to the communication
state, and the loser silently undid the winner. So the establish transition is **posted** to the
equipment's loop and applied there in order. Control transitions happen in the handler, under a
gate, because a host asking for off-line has to be answered with the state its request produced.

## A word with the operator

Stream 10 puts text in front of whoever is standing at the machine, and brings text back from
them. **Opt-in**, like the rest:

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddGemEquipment(model => { /* ... */ })
    .AddGemTerminal<ChamberHmi>()                // or AddGemTerminal() for the in-memory one
    .RunAsHostedService();
```

| Message | The host is doing | Answered with |
| --- | --- | --- |
| S10F3 | Show this on terminal *n* | S10F4 (ACKC10) |
| S10F5 | Show these blocks on terminal *n* | S10F6 (ACKC10) |
| S10F9 | Show this on all of them | S10F10 (ACKC10) |

The whole content of this capability is outside the library, so `IGemTerminal` is one method:

```csharp
public ValueTask<GemTerminalAcknowledgement> DisplayAsync(GemTerminalMessage message, CancellationToken ct)
{
    _hmi.Show(message.Lines, message.IsBroadcast);
    return ValueTask.FromResult(GemTerminalAcknowledgement.Accepted);
}
```

**It runs on the dispatch loop, so it must not wait for a human.** An implementation that blocks
until somebody presses a key has stopped every other message on the link. Accept the message,
return, and show it in your own time.

**Three acknowledgement codes, and the difference is the host's to act on.** Accepted means taken
for display, not read by anybody. `WillNotDisplay` is a decision the machine made.
`TerminalNotAvailable` is a fault - and it is the only one of the three worth a host retrying.

**A message to a person is shown whole or not at all.** A block that is there and is not text
answers `WillNotDisplay` on all three rows and `DisplayAsync` is not called, where that line used to
be left out and the host told the message had been displayed. A block of nothing is a blank line.
That is also why the capability is opt-in: equipment with no screen answers S9F3 for the stream,
which is a fourth answer again, and the one that tells a host to stop asking.

The other direction is a method rather than an interface, because the application starts it -
nothing calls into an operator:

```csharp
var ackc10 = await equipment.SendTerminalRequestAsync("cassette jammed in load port 2");
```

`null` means there was nobody to tell. **It is not spooled**, and that is deliberate: a message
from an operator is a prompt for a person at the host, and handing it over an hour later when both
of them have gone home is worse than saying it did not go. Reports and alarms are spooled because
a host reads those as history.

## Exceptions, bare notifications and two diagnostics

The messages that are nobody's capability in particular.

| Message | What it is for | Answered with |
| --- | --- | --- |
| S5F9 | An exception, and what can be done about it | S5F10, a header |
| S5F11 | ... and it has gone | S5F12, a header |
| S5F13 | A host asking for one of the recoveries | S5F14 (ACKA, with a reason) |
| S5F15 | ... and the recovery is over, and how it went | S5F16, a header |
| S5F17 | A host asking that a recovery stop | S5F18 (ACKA, with a reason) |
| S10F7 | A terminal nobody can reach | nothing - the row has no reply |
| S6F3 | An event happened; no values attached | S6F4 (ACKC6) |
| S6F25 | The same two items again, as a notification report | S6F26 (ACKC6) |
| S6F5 | May I send something too big for one block? | S6F6 (GRANT6) |
| S2F21 | A remote command with no parameters | S2F22 (CMDA) |
| S2F25 | Send these bytes back to me | S2F26 (ABS) |

```csharp
await equipment.PostExceptionAsync("PRESSURE-HIGH", "ALARM", "Chamber pressure above limit");
await equipment.SendDiscreteVariableDataAsync(1_001);

if (await equipment.InquireMultiBlockAsync(70_000) == GemMultiBlockGrant.Ok)
{
    await equipment.TriggerEventAsync(1_001);
}
```

**An exception is not an alarm.** An alarm has a numeric ALID in the model, a host enables or
disables it with S5F3, and S5F5 lists them. An exception is named by text, nothing in stream 5
lists the ones outstanding, and it can be recovered from by asking. So `PostExceptionAsync` takes
its fields as arguments instead of an identifier into a table, there is nothing to enable, and
`EXTYPE` stays a string: it has no code table. Everything a machine says about an exception is
spooled like a report, for exactly the reason that nothing else will repeat it.

**A host asks for the recovery; the machine says how it ended.** The post offers the ways out, the
host picks one, and the answer says only whether the machine has started:

```csharp
// The machine.
equipment.AnswerExceptionRecovery = (id, action) => _recoveries.TryStart(id, action)
    ? GemExceptionRecoveryResult.Accept()
    : GemExceptionRecoveryResult.Refuse(39, "busy with another recovery");

await equipment.PostExceptionAsync("PRESSURE-HIGH", "ALARM", "above limit", ["VENT", "ABORT"]); //
S5F9

// The host, on ExceptionReceived with GemExceptionStage.Posted. var answer = await
host.RecoverExceptionAsync("PRESSURE-HIGH", "VENT");                         // S5F13

// The machine, when it is over - and when the condition has gone, which is a different thing. await
equipment.NotifyExceptionRecoveryCompleteAsync(                                           // S5F15
"PRESSURE-HIGH", GemExceptionRecoveryResult.Accept()); await
equipment.ClearExceptionAsync("PRESSURE-HIGH", "ALARM", "back below limit");              // S5F11
```

The three notices arrive on one event, `ExceptionReceived`, with `GemExceptionStage` saying which.
**There is nothing in it to set**: the confirmations are headers, so a host cannot refuse one. A
notice this end cannot read is confirmed, logged as a warning and raised to nobody.

**Both requests are refused until the machine says how**, which is the opposite way round from this
stack's other answer delegates and deliberate. A machine nobody told how to recover cannot, and
saying TRUE would leave a host waiting for an S5F15 that never comes; a machine nobody told how to
stop a recovery cannot stop one. `AnswerExceptionAbort` is the second of the two, for S5F17.

`ACKA` is a `BOOLEAN`. The reason beside it is an `ERRCODE` and an `ERRTEXT`, left out altogether
when there is nothing to explain. `ERRCODE` has a table - 38 to 42 are about recoveries, and a
machine's own run from 64 to 32767 - and it crosses here as the number it is.

**These were other messages until chapter 118**: S5F13 used to be the machine announcing a recovery,
the three notices were short of the exception's type, text and recoveries, and their confirmations
carried an `ACKC5`. Two ends of this library agreed about it, and nobody else would have.

**S10F7 is not `ACKC10` 2 by another route**, which is the reason this row used to be left out and
does not survive reading it. That code answers a display request: a host asked, and the machine
says the terminal is not available. S10F7 is a primary with no reply at all, volunteered before
anybody tries - so a host that stops sending to terminal 2 on the strength of it never makes the
failing request. It needs no `IGemTerminal`, because it is the machine talking about its own
hardware, and it is **not spooled**: which terminals were unreachable an hour ago is not news
anybody can act on.

```csharp
await equipment.ReportTerminalNotAccessibleAsync(terminalId: 2);
host.TerminalNotAccessible += (_, e) => Console.WriteLine(e);   // terminal 2 is not accessible
```

The machine sends it and does not answer it. The reference marks the row as travelling either way,
and there is no host method here to send it: a host telling a machine that one of the *host's*
terminals had gone would be a message nothing in this library answers, which is the one thing this
README says a host method must not be.

**S6F3 carries DATAID and CEID and nothing else**, which is what this reference's row names. E5 as
it is usually quoted has the discrete variable data send carrying values, nested under `DSID`,
`DVNAME` and `DVVAL` - and in the source behind
[`Barbatos.SecsGem.Catalog`](../Barbatos.SecsGem.Catalog/README.md) the last two of those are
defined and then named by **none** of its 524 rows. A gap the whole reference shares is a
vocabulary it never wrote down, so the row is implemented as given rather than filled in from
memory, and [a test pins the
measurement](../../tests/Barbatos.SecsGem.Catalog.UnitTests/SecsCatalogStream6Tests.cs). What it
is good for is an event whose values are expensive to gather: the host hears that it happened and
asks for what it wants with S6F15.

Because the message is thinner, it is easy to confuse with an S6F11 for an event that has no
reports linked to it - both arrive carrying nothing. `GemEventReportEventArgs.Function` is how a
host tells them apart, and the reason that property exists.

**S6F5 is a question, so it is never spooled.** Everything else the machine sends is news, and news
keeps; permission nobody is there to give is not permission, and a grant delivered when the host
comes back would answer a send that was abandoned an hour ago. With no link it answers `NoSpace`,
because `GRANT6` has no code for "nobody was listening" and `Busy` would invite an immediate retry
against the same absent host. Nothing here sends the large message afterwards or measures one to
decide whether it needs asking about: how many bytes fit in a block is a property of the link, and
whether a report is worth the extra round trip is the application's call.

**S2F21 is S2F41 with the detail taken out.** Both run the same command table and both obey the
same control-state rule - the shorter message is not the safer one - but a handler answers in
`HCACK`'s seven codes and S2F22 carries `CMDA`'s three. So `Accepted` becomes `Performed`,
`InvalidCommand` becomes `DoesNotExist`, and everything else, "will complete later" included,
becomes `CannotPerformNow`. That loss is the message's and not this library's: a host that wants
the fuller answer sends S2F41 with an empty parameter list.

**S2F25 is the one message here that changes nothing**, which makes it the right first thing to
send when a link is behaving oddly - it proves a body crosses in both directions without touching
the machine. It is answered **off-line as well as on**, deliberately: refusing it would make the
link untestable in exactly the state where a host most wants to test it. And it goes both ways, so
`GemHost` answers it too.

```csharp
await host.LoopbackAsync([0x00, 0x7F, 0xFF]);     // true when the echo matched exactly
await host.LoopbackDataAsync([0x00, 0x7F, 0xFF]); // the bytes, for a caller that wants to look
```

## Where the material is, which is two strings and no vocabulary

```csharp
equipment.AnswerMaterialTransferStatus = () => new GemMaterialTransferStatus("READY", "BLOCKED");
```

```csharp
var status = await host.RequestMaterialTransferStatusAsync();   // S1F9

Console.WriteLine(status);          // TSIP=READY TSOP=BLOCKED
Console.WriteLine(status.IsEmpty);  // false
```

**`TSIP` and `TSOP` are carried untouched**, because the reference defines them - both `A[n]` - and
never says what values they take. A machine with no transfer ports answers with both strings
empty, which is the only "no" the row has: S1F10 carries no acknowledgement code.

**This row was refused for five chapters and the sweep that re-read every refusal found both of its
reasons wrong.** The first was that two items of text with no table and named by stream 1 alone
leave no sibling to read a reading off. True, and not a reason to leave the row out - it is
`TRACK`'s position exactly, which kept stream 4's job half out for nine chapters until somebody
looked the item up. **Untabled is not undefined**, and carrying a field nobody wrote values for is
what this repository does for every own gap.

The second was that material transfer is a subject served properly in stream 3 and in E87. It is -
on **worse** evidence. E87's storage port status, S3F21/F22, carries `PORTSTATUS`, which has no
dictionary entry at all, and `Barbatos.SecsGem.Carriers` serves that row by choosing a meaning and
saying so. Two rows, one job, and the firmer source wins: this one's items are defined where that
one's is not, so the repository was serving the weaker of the pair and refusing the better.

With it, **stream 1 is served whole** - and so are all seven of the streams this reference leaves
no gap in.

## The other end of the conversation

E30 models the *equipment*, so everything above is the machine's side. `GemHost` is the host's:

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()                                    // link.Mode = Active, for a host
    .AddGemHost(builder.Configuration);
```

```csharp
var host = provider.GetRequiredService<GemHost>();

await host.EstablishCommunicationsAsync();
await host.DeleteAllReportsAsync();
await host.DefineReportsAsync([(6_000, [2, 10])]);
await host.LinkEventsAsync([(1_001, [6_000])]);
await host.EnableEventsAsync(enable: true, [1_001]);

host.EventReportReceived += (_, e) =>
    Console.WriteLine($"CEID {e.EventId}: {e.Reports[0].Values[0].FirstValueOrDefault<double>()}");

var hcack = await host.SendCommandAsync("START", [("LOTID", "LOT-1")]);
```

**S2F42 is a code and a list, and `SendCommandAsync` returns the code.** The list names each
parameter the machine refused, with its `CPACK`, and a host told `InvalidParameter` learns which one
nowhere else. `SendHostCommandAsync` sends the same message and returns it whole:

```csharp
var result = await host.SendHostCommandAsync("START", [("LOTID", "LOT-1"), ("PPID", "RECIPE-7")]);

if (!result.IsAccepted)
{
    foreach (var fault in result.Faults)
    {
        // CPACK has no code zero - the list carries the parameters that were WRONG - so every
        // entry is a refusal: UnknownName, IllegalValue, IllegalFormat, or Other.
        Console.WriteLine($"{fault.Name}: {fault.Acknowledgement}");
    }
}
```

`IsAccepted` is `Accepted` or `CompletionLater`, the two successes. **Every entry the machine sent
comes back, in order**: a `CPACK` the table does not name - a reserved code, or the zero it has no
meaning for - or no code at all reads as `Other` rather than vanishing, because a list of faults
one short is a parameter the host goes on believing was fine. A name the machine echoed as a
number, which this package's own equipment does for a `CPNAME` that arrived as one, reads as its
digits.

**It is not a second state machine.** A host has no control state to defend, nothing to spool and
no reports of its own, so there is no loop to run and nothing to configure but an identity. E30
gives the *equipment* the duty of retrying until communications are established; a host decides
when it wants to talk.

**What it is, is the acknowledgement codes.** `HCACK` 4 means accepted and `HCACK` 1 means
refused. `DRACK` 0, `LRACK` 0, `ERACK` 0, `PPGNT` 0 and `ACKC7` 0 all mean yes, and
`GemOnlineAcknowledgement.AlreadyOnline` is not a failure. A host written against
`reply.Item?.FirstValueOrDefault<byte>()` is one typo from treating a refusal as a success, and no
test it writes will say so. Every method here returns the enum.

**Every primary the equipment answers has a method**, and [a test asserts
that](../../tests/Barbatos.SecsGem.Gem.UnitTests/GemHostTests.cs) rather than this paragraph
claiming it: the equipment records what it is asked, the test calls every host method once, and
the recorded set has to cover `HandledMessages`, `ProcessProgramMessages`,
`FormattedProcessProgramMessages` and `SpoolMessages` together.

| Reply | What you get back |
| --- | --- |
| An acknowledgement code | The enum - `GemDefineReportAcknowledgement`, `GemHostCommandAcknowledgement`, `ACKC7`, and the rest |
| A shape E5 pins down | Decoded: `GemEquipmentIdentity`, `GemVariableDescription`, `GemConstantDescription`, `GemAlarmReport`, `GemFormattedProcessProgram`, a `DateTimeOffset`, a list of PPIDs |
| Equipment data - S1F4, S2F14, S6F16, S6F20 | The `SecsMessage`, which **the caller disposes**. A typed wrapper over "whatever this machine calls a value" would be a guess with an API attached. S1F4 and S2F14 are positional, so one with another number of values than was asked for throws, except an empty one |

What the machine says unprompted arrives as an event: `EventReportReceived` (S6F11, S6F13 and S6F3
and S6F25), `AlarmReceived` (S5F1), `ExceptionReceived` (S5F9, S5F11 and S5F15), `TraceDataReceived`
(S6F1), `MultiBlockInquired` (S6F5) and `ErrorReported` (stream 9). Each but two carries a settable
acknowledgement, because whether a host could store what it was sent is the one decision about an
inbound report that cannot be made for it. The two are `ErrorReported` and `ExceptionReceived`:
neither message has an answer with a code in it.

One of those has a default worth knowing. `MultiBlockInquired` **grants** unless a handler says
otherwise, because a handshake whose only purpose is to let a host refuse should not refuse by
silence - a host with nothing wired up would otherwise stop a machine reporting at all.

**Stream 9 is declared, and that matters.** An entity that has not declared stream 9 answers an
incoming S9F5 with another S9F5, and the two ends then explain the problem to each other until
something gives out. The hand-written host this replaced had that bug.

**A stream 6 primary this end cannot read whole is refused and raised to nobody.** A `DATAID` no
`U4` holds, a `CEID` that is not a number, one report in S6F11's list without a readable `RPTID`, a
`TRID` or `SMPLN` past any `U4`, an S6F5 `DATALENGTH` that is not a number or that no `U4` holds:
each is answered with the row's refusal - `ACKC6` 1, `GRANT6` 2 - and logged, and no event fires.
They used to fire with nought where the number could not be read and the refusal pre-set, and that
is the defect: a handler that sets its own answer - accept what was stored, grant what fits - acted
on numbers the machine never sent, and a length of nought fits any room. The line is what the
arguments can say. A time S6F1 cannot parse still raises the group,
with `SampledAt` null: when is metadata and the values are the news.

**So are stream 5's alarm and stream 10's two primaries**, which that rule had stopped short of and
which `Barbatos.SecsGem.Subsystems`' S18F13 - this alarm re-addressed - is how it was found. An S5F1
without an `ALCD` that fits a byte or an `ALID` that is a number is answered `ACKC5` 1, where it
used to raise alarm nought, category nought, cleared - a real alarm being cleared. An S10F1 without
a `TID` that fits a byte is answered `ACKC10` 1, will not be displayed, where it used to raise a
blank message from terminal nought, the operator's own console. And an S10F7 with no readable `TID`
is logged and nothing else, because the row has no reply to refuse with - it used to report the main
terminal gone.

**And a reply list is n entries or no answer.** Every listing this host reads - S1F12, S1F22, S1F24,
S2F12, S2F30, S2F48, S5F6, S5F8, S6F18, S6F28, S7F8, S7F20 and S7F36 - throws `SecsException` for an
entry whose identifier it cannot read, where it used to skip it: a directory one entry short is a
machine holding less than it does. An alarm needs its `ALCD` as well, because the top bit is whether
it is set and one read as nought had cleared. What is left out is a zero-length entry where the host
asked by name, which is how a machine says it has no such thing.

**`null` is the machine's answer and never this end's.** `AreYouThereAsync`,
`RequestServiceProgramAsync`, `ReadServiceProgramResultsAsync`, `RequestProcessProgramAsync` and
`RequestFormattedProcessProgramAsync` return it for a zero-length body, which is how each row says
no, and throw `SecsException` for a body that says something they cannot read. A recipe in a format
this host does not represent is a recipe the machine has, and a host told otherwise would send its
own over it. A program under another `PPID` throws too, because the bytes come back alone and a host
would archive one recipe as another. `ReadClockAsync` is the exception and says so: its `null` is a
`TIME` it could not read.

**A fault list keeps every place instead**, because the verdict stands without a name: S2F46's
variables and limits and S2F44's streams come back with `null` for an identifier this host could not
read, S2F42's parameters with an empty name.

One thing to know about the event arguments: the values in a report are a **view into the message
that arrived**, and it is disposed the moment the handler returns. Read what you need inside the
handler - the host sample does.

`GemHost` covers the equipment side of this library and no more. A host that needs stream 3,
stream 10 or stream 14 still has the connection it was built over: this is a layer over the link,
not a wall in front of it.

## What is not here yet

| Not implemented | Why it is not a one-line addition |
| --- | --- |
| A spool over a database | `GemFileSpool` holds reports across the equipment's own restart, which is the durability E30 does not require and most fabs want. A spool over a database - shared between two controllers, or backed up with everything else - is an `IGemSpool` of about a hundred lines, and the interface is the whole contract |
| One pair of stream 7 | Twenty-one of its twenty-two primaries are here now, and **stream 7 is where the item list stopped discriminating**: nine of its rows carry `PPID, PPBODY` and every one of the nine is served, and seven of its primaries carry `PPID` alone with six of those served. So "every item in this row is defined" was true of all six of its refusals and said nothing about any of them - what decides is whether the row's *name* names an action on its fields. **The matrix family**, S7F11 to S7F16, was refused as write-only and is served now: a verify *is* a read, and the family has one. It is the third capability of stream 7, with its own store - which is what stops a matrix coming back from S7F5 as a plain program, the other half of that refusal. **S7F21/F22** is `PPID` answered by an `ACKC7`, which is the shape of six served rows - so the shape says nothing and what is left is the word "Reference". Its name has a verb; what it has no second instance of is its *object*: two of the reference's 524 row names say Reference and they are this row and its own acknowledgement, and the dictionary's own name for the idea - `PDEREF` - is carried by no message at all. **A row answered by nothing but an acknowledgement has to name what it does**, because the acknowledgement is the whole of what a host gets back: serving this one would answer "done" to an instruction nobody defined, where S9F5 says "I do not do that function" and is true. **S7F35/F36** was served the chapter before the matrix family: it was refused as a body whose two readings put different bytes on the wire, and what settles it is which item each row names - S7F8 and S7F20 name `PPID` alone where S7F36 names `PPBODY` too, and no row in this stream names `PPBODY` and carries nothing. The figures are pinned in [`SecsCatalogStream7Tests`](../../tests/Barbatos.SecsGem.Catalog.UnitTests/SecsCatalogStream7Tests.cs) and [`SecsCatalogStream7RefusalTests`](../../tests/Barbatos.SecsGem.Catalog.UnitTests/SecsCatalogStream7RefusalTests.cs) |
| One pair of stream 6 | The rest of the stream is here. **S6F21/F22** is refused on the field the row turns on: `CELLNAME` is what makes a data cell report a *cell* report rather than the event report it is otherwise identical to, it is undefined, and it is named by one row. The sharp part is that its slot is **not** empty - S6F21 is S6F11 item for item, so the slot holds `RPTID`, a `U4`, and a `U4` is not what a thing called `CELLNAME` can be. A slot that contradicts the item's own name has told you nothing, which is the one place in this repository where the slot question answers against the row. **S6F29/F30 was the second and is served now**, on that same question answered the other way: S6F29 is S2F37 item for item, so `NRED` stands where the defined `BOOLEAN CEED` stands. **S6F25/F26 was the third and is served too**, on a *shape* rather than a field - S6F16's body exceeds its record because S6F15 is the Event Report *Request*, which is a thing no primary's record has to explain. [`SecsCatalogStream6Tests`](../../tests/Barbatos.SecsGem.Catalog.UnitTests/SecsCatalogStream6Tests.cs) pins the refusal and the two measurements that overturned the others |
| A trace that outlives a reconnect | Deliberate, and the only part of tracing with no test of its own. Every trace is cancelled where the host's report definitions are reset, on a re-establish - and an in-memory transport pair cannot re-select after a deselect, because the select is driven by the connection's own state machine and nothing public asks it to. The test covers the other side: that a second S1F13 on a live conversation resets nothing |
| Streams this library does not implement at either end | Stream 3 material status, stream 12 wafer mapping, stream 14 object services. `GemHost` covers what `GemEquipment` answers, by construction and by test, so the way to add one of these is to add it to the machine's side first - a host method for a message no equipment here answers would be an API with nothing to talk to |

## Documentation

- Concepts and worked examples: this file.
- Member-by-member reference: [`API-REFERENCE.md`](API-REFERENCE.md).
- The link underneath: [`Barbatos.SecsGem.Hsms`](../Barbatos.SecsGem.Hsms/README.md).
- Repository overview: [Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem).

A host and a piece of GEM equipment in one process, establishing communications, configuring
reports and exchanging an event report, with no port:

```
dotnet run --project samples/Barbatos.SecsGem.Samples.Host
```

The same two over a socket:

```
dotnet run --project samples/Barbatos.SecsGem.Samples.Equipment
dotnet run --project samples/Barbatos.SecsGem.Samples.Host -- --tcp
```

## Status

Version 0.1.0 - the public surface is still settling. See the roadmap in the
[repository README](https://github.com/Barbatos-Labs/Barbatos.SecsGem#roadmap).
