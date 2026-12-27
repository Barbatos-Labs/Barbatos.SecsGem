# Barbatos.SecsGem.Gem

The GEM (SEMI E30) layer for **.NET 8, 9 and 10**: both state models, the standard message set,
and host-configured reporting - on top of an HSMS link that already works. Both ends of it:
`GemEquipment` is the machine, and [`GemHost`](#the-other-end-of-the-conversation) is the host
driving it.

> Part of **[Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem)** - a modern, allocation-conscious SECS-II / HSMS-SS / GEM stack
> for .NET 8, 9 and 10.

Every message here is held against [the catalogue](../Barbatos.SecsGem.Catalog/README.md) in a test,
as it goes on the wire. **The catalogue is not SEMI E5**, and some rows have one public source
behind them; the sections below say which. Hold those against your copy of the standard.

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
equipment.IsOnline        // does it take part at all?
equipment.IsOnlineRemote  // may the host command this machine?

equipment.GoOffline();                        // the operator's switch
await equipment.GoOnlineAsync(remote: false); // and the other one, which asks the host
```

`EquipmentOffline` is the machine's own decision. `HostOffline` is an operator who wants the machine
on-line and a host that does not: it asked with S1F15, or did not agree when the machine asked.
Collapsing them would leave an operator with no way to find out why the machine is not taking
orders, and there is a difference a host can observe: **S1F17 brings a machine back from
`HostOffline`, and is refused with ONLACK 1 in `EquipmentOffline`.** The machine's own decision is
not the host's to overrule. Whether it comes back local or remote is the operator's too: it is
whichever `GoOnlineAsync` last said.

**An off-line machine takes no part.** Three things follow, and they are the same for both states:

- **Everything it is asked but S1F13 and S1F17 is aborted with function 0** of its stream, S1F1
  included. In `GemHost` that is a `SecsRefusedException`, and `null` from `AreYouThereAsync`.
- **It reports nothing.** Events, alarms and traces go nowhere, and the methods that send them say
  so as they do when there is no host: `false`, `null`, `Busy`.
- **And keeps nothing.** The spool is for a machine that is on-line and has lost its host.

This covers the whole link, not just the messages of this package. `GemEquipment` puts itself on
the connection as its `PrimaryGate`, so the carriers and wafer maps of the packages beside it are
aborted too, and a report one of them tries to send throws a `SecsException` as it would with the
link down.

### Going on-line is a question

From `EquipmentOffline`, `GoOnlineAsync` puts the machine in `AttemptOnline` and sends S1F1. The host
answers S1F2 and the machine is on-line, or it answers S1F0. No answer within T3, a lost link and no
host at all count as S1F0. The call then returns `false`, and the machine is in
`FailedOnlineControlState`:

| `FailedOnlineControlState` | Who has the next word |
| --- | --- |
| `HostOffline`, the default | The host, with S1F17 when it is ready. |
| `EquipmentOffline` | The operator, with `GoOnlineAsync` again. S1F17 is refused. |

While S1F1 waits for its answer `GoOffline` does nothing, as E30 has it; cancel the token to give up.
In `HostOffline` `GoOnlineAsync` asks nothing and returns `false`: the operator has asked already.
`GoOffline` first makes it a new attempt. On-line, the call only moves between local and remote.

At the other end `GemHost` raises `OnlineRequested` for every S1F1, and lets the machine on-line
unless a handler sets `IsAllowed` to `false`.

```csharp
host.OnlineRequested += (_, request) => request.IsAllowed = !maintenance;
```

### Control is not communication

E30 has two state models, and losing the link moves only one of them. A machine that was on-line
stays on-line and spools; one that an operator took off-line is still off-line when the host comes
back. `DefaultControlState` is where the machine starts, and is not consulted again. It may be any of
the five: `HostOffline` waits for an S1F17, and `AttemptOnline` waits for the first host and asks it.

### Telling the host

```csharp
.AddStandardVariable(1, GemStandardVariable.ControlState)
.AddControlStateEvents(offline: 3_000, local: 3_001, remote: 3_002)
.AddReport(5_000, 1)
```

With those three events declared the equipment reports them itself: which on-line state the first
host finds it in, each change between local and remote, and going off-line. That last one is why
they are not yours to trigger. It has to follow the S1F16 and it has to get past the rule above,
and an event triggered from `ControlStateChanged` would be too late for it. The handler runs before
the report is built, so a variable of your own set there is in it.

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
that takes one identifier - S6F7, S6F15, S6F17, S6F19, S6F21 - answers an unreadable one as an
identifier it does not have, never as identifier zero, which a machine may well declare. Each of
those used to do the most a host can ask for; none of them was tested, because no test had ever sent
one.

**A `CEED` or an `ALED` that is not one BOOLEAN or one byte is refused**, ERACK 1 and ACKC5 1. It
used to be read as *off*, and beside an empty list that switched off every event on the machine. An
identifier or a code is one value too: of several in one item the first is no longer taken for all.

**And a command runs with the parameters the host sent, or not at all.** S2F41's list is pairs of
`CPNAME` and `CPVAL`, and a pair this end cannot read - a name with no value, a name that is not
text, a list where a pair belongs - used to be skipped, so START ran with three of the host's four
parameters and answered `Accepted`. Now the command is refused with HCACK 3 and the reply's list
names each parameter it could not take, with the `CPACK` the reference gives for it: 1 for a name
that is not text (echoed as it arrived), 3 for a pair with no value or more than one. **A name given
twice is refused too**, `CPACK` 2, because the handler is given one value per name and keeping the
last would be choosing for the host. A blank name is a name, and the handler sees it. The handler is
never run with a list the host did not send. A host built on this package reads the list back with
`GemHost.SendHostCommandAsync`, below.

**The machine hears its own events, whatever the host wants of them.** `EventOccurred` is raised when
one happens: disabled, off-line or with nobody there too, because those say who is told and not what
happened. It is for what goes by the event itself, such as the jobs that a host has told to pause at one:

```csharp
equipment.EventOccurred += (_, happened) =>
{
    controlJobs.PauseOnEvent(happened.EventId);     // Barbatos.SecsGem.ControlJobs
    processJobs.PauseOnEvent(happened.EventId);     // Barbatos.SecsGem.ProcessJobs
};
```

It comes before the report goes out, because a machine that is to stop cannot wait for its host to answer,
and after the values of the report have been read.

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

**A bound nobody documented is empty text, not a zero.** Leave `Minimum` off and S2F30 says so. The
two are different answers, and a host acting on the second would refuse values the machine would have
taken. The bounds are for the namelist and nothing else - a setpoint may be limited by
what the chamber is doing right now, which no static minimum can express, so `Write` remains the
authority.

**A refused S2F15 changes nothing.** A host may set several constants at once, and an EAC that is not
0 tells it that all of them are as they were. When the third is refused, the first two are written
back with what `Read` gave before. For a setpoint the chamber would start to follow, that is a moment
too long: `Check` is asked about every constant in the message before the first is written.

```csharp
    Check = item => chamber.MayHaveSetpoint(item.FirstValueOrDefault<double>()),
```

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

## An event says what it is about

A data variable is read when the report is made, and "which carrier" is not a thing a machine can be
asked then: two may have arrived. So the value goes with the event:

```csharp
model.AddDataVariable(30_014, "CarrierID");       // nothing to read: the event brings it

await equipment.TriggerEventAsync(
    CarrierArrived,
    new Dictionary<uint, Func<SecsItem>> { [30_014] = () => SecsItem.A(carrierId) });
```

The host still decides what is in the report. A value for a variable it did not link is not read, and a
variable that no value came for reads as it always does. A variable that is in two reports is
in both, which is why a value is a function: each place needs an item of its own. A `VID` the model
does not have throws, whether or not a host is there.

The values are read before the call returns, so a spooled report has them. Outside its event such a
variable is an empty list, also in a report that a host asks for with S6F15. A machine whose host
expects the last value there gives `AddDataVariable` a function that reads it.

This is how the .NET events of the packages beside this one become collection events. What is raised
inside a manager's lock can be put on a queue together with what it is about, and sent from there.

## The three forms of an event report

`TriggerEventAsync` sends the reports a host linked to the event. Three messages carry them, and
`GemOptions.EventReportForm` says which one this machine uses:

| Form | Row | Beside each value |
| --- | --- | --- |
| `EventReport`, the default | S6F11 | nothing: a host knows the order, because it defined the report |
| `AnnotatedEventReport` | S6F13 | its `VID` |
| `DiscreteVariables` | S6F3 | its name |

At the host, S6F11 and S6F13 are both `EventReportReceived`, and `GemReceivedReport.VariableIds` is
what the second one adds. S6F3 is `DiscreteDataReceived`, because its groups are named and need not
be reports at all.

```csharp
host.EventReportReceived += (_, e) =>
{
    foreach (var report in e.Reports)
    {
        // VariableIds is null for an S6F11.
        Store(e.EventId, report.Id, report.VariableIds, report.Values);
    }
};
```

S2F43 selects by function, so a host that wants a machine's reports held while it is away names the
function that machine uses.

**A host can ask for the same thing.** S6F15 and S6F17 ask for an event's reports, without the
`VID`s and with them; S6F19 and S6F21 ask for one report the same two ways:

```csharp
using var reply = await host.RequestAnnotatedEventReportAsync(1_001);   // S6F17

if (GemHost.ReadEventReport(reply) is { } data)                         // null: no such event
{
    Console.WriteLine($"{data.EventId}: {data.Reports.Count} report(s)");
}

using var one = await host.RequestAnnotatedReportAsync(5_000);          // S6F21

foreach (var value in GemHost.ReadAnnotatedReport(one))
{
    Console.WriteLine($"{value.VariableId} = {value.Value}");
}
```

The values are **views into the reply**, which the caller owns. The readers are static, so a stored
reply can be read later without a link.

## The variables GEM names

GEM asks a machine for some variables by name. Those whose values `GemEquipment` keeps itself need a
number and nothing else:

```csharp
.AddStandardVariable(1, GemStandardVariable.ControlState)
.AddStandardVariable(2, GemStandardVariable.Clock)
.AddStandardVariable(3, GemStandardVariable.AlarmsSet)
.AddStandardVariable(4, GemStandardVariable.SpoolCountActual)
```

| | |
| --- | --- |
| `Clock` | `Now`, in the form `GemOptions.TimeFormat` says: sixteen characters unless told otherwise. |
| `ControlState`, `PreviousControlState` | 1 to 5, and 0 for a machine that has not left its first state. |
| `AlarmsEnabled`, `AlarmsSet`, `EventsEnabled` | Lists of identifiers, in order. |
| `SpoolCountActual`, `SpoolCountTotal` | `U4`. |
| `SpoolStartTime`, `SpoolFullTime` | As `Clock`, or empty for never. Both stay readable when the spool has ended. |
| `ModelName`, `SoftwareRevision` | `MDLN` and `SOFTREV`. |

They are status variables like any other: a host reads them with S1F3, puts them in a report, traces
them. The spool's two times are by the same clock as `Clock`, and move with it when a host sets it, so
the difference between them is a length of time.

The formats are the ones Keithley's KIGEM-901 (section 4) and GPD Global's manual both print. They
disagree about `SpoolState`, which is 1 and 2 in the first and a sum of flags in the second, so that
one is yours to number from `equipment.SpoolState`. So are the process state and the program in use,
which only the machine knows.

## The constants GEM names

A host tunes a machine with S2F15, and GEM has names for the constants that are about GEM itself. They
are the options this library already has, so they need a number as well and nothing else:

```csharp
.AddStandardConstant(200, GemStandardConstant.EstablishCommunicationsTimeout)
.AddStandardConstant(201, GemStandardConstant.MaxSpoolTransmit)
.AddStandardConstant(202, GemStandardConstant.WBitS6, defaultValue: () => SecsItem.Boolean(true))
```

| | Option | Value |
| --- | --- | --- |
| `EstablishCommunicationsTimeout` | `EstablishCommunicationsRetryInterval` | `U2`, seconds from 1. The next wait has it. |
| `MaxSpoolTransmit` | `MaxSpoolTransmit` | `U4`, and 0 for no limit. |
| `OverWriteSpool` | `SpoolOverflow` | Whether a full spool drops the oldest for the newest. |
| `SpoolEnabled` | `SpoolingEnabled` | Whether losing the host starts a spool. |
| `WBitS5` | `AlarmReportsExpectReply` | Whether an alarm report asks for an answer. |
| `WBitS6` | `EventReportsExpectReply` | The same for event reports and traces. |
| `TimeFormat` | `TimeFormat` | `U1`: 0 for `YYMMDDhhmmss`, 1 for `YYYYMMDDhhmmsscc`, 2 for `YYYY-MM-DDThh:mm:ss.sTZD`. |

The four switches are read as `BOOLEAN` and set with one, or with a number that is 0 or 1. The three about
the spool need a spool: a machine without one refuses the model when it is built.

**`SpoolEnabled` decides whether a spool starts, and not when one ends.** Switched off while there are
reports waiting, those stay, new ones still go behind them, and the next loss of the host starts
nothing. GPD Global's manual says so. Keithley's, which calls it `ConfigSpool`, counts switching it off
among the ways to end a spool. A host that wants that sends S6F23 with RSDC 1.

**`TimeFormat` is about what the machine sends**: S2F18, the clock and the spool's times among the
variables, the time of an exception and that of a trace. It reads all three whatever it is set to. The
extended form names its zone, and it is always UTC here: a host that set the clock to local time in one
of the other two, which name none, will read a `Z` that is not true. `ProcessJobEquipment` and
`PerformanceTracker` have a `TimeFormat` of their own, since neither depends on this package:

```csharp
equipment.ConstantsChanged += (_, _) => processJobs.TimeFormat = performance.TimeFormat = options.TimeFormat;
```

**A restart forgets them.** The machine starts from its `GemOptions` again. Save what a host set if it
is to last:

```csharp
equipment.ConstantsChanged += (_, change) => settings.Save(options);   // change.ConstantIds says which
```

It is raised for every S2F15 that was accepted, whoever owns the constants in it, and before the host
has its answer.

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

S2F59 is answered only by a machine with a spool, and S2F61 and S2F63 only by one with traces.

## Data the machine groups itself

A report carries variables. Results that are no variable of the machine go out in groups it makes up
as it needs them, under an event the host has enabled:

```csharp
await equipment.SendDiscreteVariableDataAsync(new GemDiscreteData(1_001,     // S6F3
[
    new GemDiscreteDataSet("Uniformity",
    [
        new GemDiscreteValue("Mean", SecsItem.F8(1.02)),
        new GemDiscreteValue("Sigma", SecsItem.F8(0.03)),
    ]),
]));

host.DiscreteDataReceived += (_, e) =>
{
    foreach (var set in e.Data.DataSets)
    {
        Archive(e.Data.EventId, set.Id, set.Values);              // views; read them here
    }
};
```

- **`SendFormattedVariableDataAsync` leaves the names out** and puts a form code in front - S6F9.
  The two ends have to agree what each form means; `DiscreteDataReceived` hands over its `FormCode`,
  and values whose `Name` is null.
- **The values are consumed by the call**, sent or not. An event the host disabled with S2F37 is not
  reported this way either, and one for a host that is away is held like any other report.
- **S6F7 asks for such data by its `DATAID`.** Set `AnswerDataTransfer` to answer it; until then the
  answer is an empty list, which is how S6F8 says "not here". The host reads it with
  `RequestDataTransferAsync` and `ReadDiscreteData`.

Of these rows S6F7, S6F8, S6F11, S6F15, S6F16 and S6F19 to F22 are printed by two sources. S6F3,
S6F9, S6F13, S6F17 and S6F18 are in one of the catalogue's, and an equipment maker's manual the
catalogue was not built from prints S6F3 and S6F13 the same.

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
| 3 | DSPER was not a period, or was shorter than `MinTracePeriod` |
| 4 | A variable it does not have - or a *data* variable, which only has a value inside the event it belongs to |
| 5 | REPGSZ does not fit the samples asked for, or is more than `MaxTraceGroupSize` |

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

## Reports one at a time, and traces of whole reports

Stream 17 does two things again, in smaller steps, and one that stream 2 cannot. A host makes a
report, deletes some, and adds or takes away one link, each with an answer of its own; and it makes
a trace of whole reports, which an event can start and another can stop:

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddGemEquipment(model => { /* ... */ })
    .AddGemDataReports()        // S17F1 to F13, S6F29, and the S6F27 groups
    .RunAsHostedService();
```

```csharp
await host.CreateReportAsync(6_100, [2, 3]);          // S17F1: nothing else changes
await host.LinkReportsAsync(1_001, [6_100]);          // S17F9: beside the ones the event has

host.TraceReportReceived += (_, e) =>
{
    // Each sample is a list of reports, each with its values, valid only inside the handler.
    foreach (var report in e.Samples.SelectMany(static sample => sample))
    {
        Store(report.Id, report.Values);
    }
};

// S17F5: from the start of a lot to its end, every half second, ten samples to a message.
var made = await host.CreateTraceAsync(new GemReportTrace
{
    Id = 1,
    ReportIds = [6_100],
    Period = TimeSpan.FromMilliseconds(500),
    GroupSize = 10,
    StartEventId = 1_000,
    StopEventId = 1_001,
});

if (!made.IsSuccessful)
{
    Console.WriteLine(made.ErrorCode);                // one of GemReportErrors
}
```

| Method | Row | What it does |
| --- | --- | --- |
| `CreateReportAsync` | S17F1 | makes one report |
| `DeleteReportsAsync` | S17F3 | deletes the ones named, with their links and from their traces |
| `CreateTraceAsync` | S17F5 | makes one trace |
| `DeleteTracesAsync` | S17F7 | deletes the ones named |
| `LinkReportsAsync` | S17F9 | adds reports to an event |
| `UnlinkReportAsync` | S17F11 | takes one away |
| `ResetTracesAsync` | S17F13 | puts traces back to their beginning |
| `RequestTraceReportAsync` | S6F29 | asks for a trace's reports with the values of now |

**An empty list is every one** for the three methods that take a list to delete or reset.

What the messages look like is in two sources. What they do is SEMI E53's, which SEMI has withdrawn
and nobody has published, so the following is what the item descriptions say and, where they say
nothing, what this library does:

- **The reports and links are the ones S2F33 and S2F35 define.** Either stream sees what the other
  did, and a report made here comes in S6F11.
- **The machine itself is the only source.** `DATASRC` and `EVNTSRC` may name a part of a machine; a
  name is refused with `UnknownSource`, and the zero-length item means the machine.
- **A report or trace that exists is not replaced.** `DuplicateReport` and `DuplicateTrace` say so;
  delete it first. S17F9 links all the reports it names or none.
- **S17F3, F7 and F13 take each identifier by itself.** What can be done is done, the reply lists
  the rest with a code and a text, and `ACKA` is false when there are any.
- **The first sample comes one period after the start**, and the start is the message or, with a
  `StartEventId`, the event. An event that is not enabled for reporting starts and stops a trace all
  the same.
- **A trace ends** after `TotalSamples` or at its `StopEventId`. What is in an unfinished group is
  sent. It stays defined, and runs again after a reset; with `DeletesItself` it is deleted.
  A reset or a deletion drops the samples of an unfinished group.
- **`SendsOnlyChanges` leaves a report out of a sample when its values are what was last sent.** The
  sample keeps its place, with no report in it if nothing changed, and a group with nothing in it is
  not sent.
- **`IsEnabled` false makes a trace that takes no samples.** S6F29 can still ask for it. No message
  enables it later: delete it and create it again.
- **A deleted report leaves its traces**, a sample that is being read among them, and a trace with no
  report left is deleted.
- **These are not the traces of S2F23.** Either kind has its own identifiers and its own `MaxTraces`,
  and S2F61 and F63 read back only the others. Identifiers are numbers here, as everywhere in this
  package. `MaxTraceVariables`, `MaxTraceGroupSize` and `MinTracePeriod` hold for both kinds.

The period is in seconds, so unlike S2F23's it can be a fraction of any size; `MinTracePeriod`, 10 ms
unless you say otherwise, is what keeps a host from asking for a million samples a second. Samples
are taken on the equipment's own loop, a group nobody is there for is spooled, and no trace of
either kind survives a re-established link, unless `ResetLinkStateOnDisconnect` is off.

S6F28 is the host's answer to a group, and it is the trace's identifier rather than a code: a host
cannot refuse one. A group `GemHost` cannot read is logged and raised to nobody.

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
equipment.SpoolCountTotal;       // put to it since spooling became active, room or not
equipment.SpoolCountDiscarded;   // lost because it was full
equipment.SpoolStartTime;        // how much history is on offer
```

`AddStandardVariable` publishes them, all but the state and the discarded ones: see
[The variables GEM names](#the-variables-gem-names).

**It never pushes the backlog.** When communication returns, the equipment waits. The host sends
**S6F23** with RSDC 0 to ask for the spooled data or RSDC 1 to throw it away, and the equipment
answers S6F24. A host that has just come up may not want an hour of history, and that is its call
to make rather than something it has done to it.

**Until it asks, it hears nothing new.** Losing the host makes the spool active, and so does the
first report of a machine that never had one. From then until the last held message is delivered or
purged, everything new goes behind what is held, with the host back on the line or not, so the host
reads what happened in the order it happened. A message that is not one of those held is dropped, a
question such as `SynchronizeClockAsync` says that there is nobody to ask, and a primary of another
package on the same connection throws a `SecsException`. Only stream 1 passes. Replies always do.
**A host has to send S6F23 after it has established communications**, or this machine will not
report to it again:

```csharp
await host.EstablishCommunicationsAsync();
await host.RequestSpooledDataAsync(GemSpooledDataRequest.Transmit);   // NothingSpooled is fine too
```

The one exception is ours, and GEM has no word on it. A host that comes back to an active spool with
nothing in it could only be answered NothingSpooled, so the spool ends there by itself.

**The answer goes first.** The transmit runs on the equipment's own loop, and it is started only
once the S6F24 has been flushed - so a host that reads frames in order never meets a report before
the acknowledgement that announced it. Queueing the transmit ahead of the answer left the two racing
for the link, and the loop could win. A request sent with W clear gets no S6F24 and its transmit all
the same, and if the S6F24 cannot be sent the messages stay held for the host's next S6F23.

### Saying so

```csharp
.AddSpoolEvents(activated: 3_100, deactivated: 3_101, transmitFailure: 3_102)
```

With those three declared the equipment reports them itself:

- **Activated** is the first message in the spool, in front of all the host missed. With it enabled,
  every loss of the host leaves something to fetch.
- **Deactivated** follows the last held message, or the S6F24 of a purge. One that ended while the machine
  was off-line is not reported, and not after it has gone on-line either.
- **TransmitFailure** says that a held message the host had asked for could not be sent. It is kept,
  and the event goes behind it. Reaching `MaxSpoolTransmit` is not one.

There is none for a full spool, in GEM or here. `SpoolState` says it.

### What it keeps, and what it does not

These are decisions worth knowing:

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

**Full lasts until the spool is empty.** A spool that keeps the oldest and has refused one refuses
the rest, also when a transmit has made room since. What the host gets then has an end and no gap in
the middle. `SpoolCountTotal` counts the refused ones as well, which is E30's definition of it.

**A report that ran into T3 is not held.** GEM calls that a fault and not a failure of
communications: the link is there, and S9F9 has told the host. Holding it would make the spool
active, and silence the machine for a host that has no reason to send S6F23. A report that was
waiting for its answer when the link went is held.

**A report the host refuses is not held.** The spool is for a host that was not there. One that
answers S6F11 with S6F0, or reports it with S9F5, was there and would refuse it again, so the report
is dropped and logged as an error. The same goes for one that is refused while the spool is being
sent: it leaves the spool, and the reports behind it still go.

`MaxSpoolTransmit` caps one burst. Without it, a thousand transactions land the moment a link
recovers, which is how equipment knocks over the host that was waiting for it.

A host sets that one, and what a full spool does, if the machine lets it: see
[The constants GEM names](#the-constants-gem-names). Told to overwrite, a full spool takes the newest
from then on, the gap in the middle included.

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
used" and reserves the rest. Of the two sources that print the item, one has only the 1, so any code
can be declared.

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
| S7F17 | Delete these - or all of them, with an empty list | S7F18 (ACKC7) |
| S7F19 | What do you have? | S7F20 - the PPID list |
| S7F33 | In which forms do you have this one? | S7F34 - PPID and two lengths |

Selecting a program is not here. That is the remote command `PP-SELECT`, sent in S2F41, and S7F1
does not do it: S7F1 only asks for room.

**S7F34 gives a length for each form, and nought for a form that is not there.** A machine may hold
one recipe as bytes and as structure, so a host that reads S7F33 knows whether to ask for it with
S7F5 or with S7F25:

```csharp
var held = await host.ReadProcessProgramAvailabilityAsync("RECIPE-7");

// RECIPE-7: unformatted 0, formatted 74
if (held.FormattedLength > 0)
{
    var recipe = await host.RequestFormattedProcessProgramAsync("RECIPE-7");
}
```

**Equipment that calls neither `AddGemProcessPrograms` nor `AddGemFormattedProcessPrograms` does
not answer stream 7 at all.** The routing table is the declaration of what an entity understands,
so leaving both out means the connection reports S9F3 - "I do not do stream 7" - which is true and
useful. Declaring the messages and then refusing every one with an acknowledgement code would be
neither. That is why `ProcessProgramMessages` is a separate list from `HandledMessages`.

**Three of the rows above are about a program rather than about its form**: S7F17, S7F19 and S7F33.
They are in `SharedProcessProgramMessages`, either method declares them, and their handlers look in
whichever stores there are. A formatted program appears in S7F20 beside the unformatted ones, an
identifier in both is listed once, and an S7F17 naming a program only one store has is still
ACKC7 0.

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
    .AddGemFormattedProcessPrograms()            // S7F23 and S7F25, with S7F17, S7F19 and S7F33
    .AddGemProcessCapabilities(capabilities)     // S7F21 and S7F31, and the check they bring
    .RunAsHostedService();
```

| Message | The host is doing | Answered with |
| --- | --- | --- |
| S7F23 | Here is a structured recipe | S7F24 (ACKC7) |
| S7F25 | Send that one back | S7F26 - the same four items, or a zero-length list |
| S7F21 | What may a recipe for you be made of? | S7F22 - the commands, their parameters, the limits |
| S7F31 | Would you take this one? Do not keep it | S7F32 (ACKC7), and then S7F27 |

| Message | The machine is saying | Answered with |
| --- | --- | --- |
| S7F27 | This is what I found in that recipe | S7F28 - nothing |
| S7F29 | What I found is long. May I send it? | S7F30 (PPGNT) |

A command is a `CCODE`, a number of two bytes, and its parameters. Each parameter is text, a flag or
a number, and it goes back in the format it came in, because 350 as text and 350 as an `F8` are two
different recipes:

```csharp
var recipe = new GemFormattedProcessProgram(
    "RECIPE-7", "BRBTOS-1", "0.1.0",
    [
        new(12, ["ZONE-1", 350.0]),
        new(13, [5, true]),
    ]);
```

Text, `bool`, `int` and `double` convert by themselves, to `A`, `Boolean`, `I4` and `F8`. For
another format, or for a parameter of several values, use `GemProcessParameter.From(item)`.

### Whether the machine will take a recipe

`GemProcessCapabilities` describes what this machine takes: its command codes, which of them a
recipe must have, the parameters of each with their limits, and how long a recipe may be.

```csharp
var capabilities = new GemProcessCapabilities("BRBTOS-1", "0.1.0",
[
    new GemProcessCommandSpecification(12, "SETPOINT",
    [
        new("ZONE", GemProcessParameterKind.Text) { IsRequired = true, Templates = ["ZONE-"] },
        new("LEVEL", GemProcessParameterKind.Numeric)
        {
            IsRequired = true,
            LowerLimit = 0,
            UpperLimit = 400,
        },
    ]),
]);
```

`AddGemProcessCapabilities` answers S7F21 with it and has every formatted recipe checked against it.
**The check comes after the acknowledgement.** S7F24 says the recipe is stored, S7F32 that it was
taken to be checked, and S7F27 follows with what was found, one entry for each error and none for a
good recipe:

```csharp
host.ProcessProgramVerified += (_, e) =>
{
    // RECIPE-8: InvalidParameter at command 1: LEVEL is 900, more than 400
    foreach (var error in e.Verification.Errors)
    {
        Console.WriteLine($"{e.Verification.ProgramId}: {error}");
    }
};

await host.VerifyProcessProgramAsync(recipe);
```

A recipe that S7F23 stored stays stored whatever the check finds: S7F24 has said so already. A
machine that will not store a bad one refuses it in its store.

`GemCapabilityVerifier` checks the model and the revision, the number of commands and the length, a
command that must be there, and each command's code and parameters. It does not check the order of
the commands or their blocks, `BLKDEF` and the six lists of codes, which a host reads and this
library only carries. A machine that knows more has its own check, `IGemProcessProgramVerifier`,
registered with `AddGemProcessProgramVerifier`. A verifier that throws is reported as an error too,
because an empty S7F27 would call the recipe good.

A host can check a recipe before it sends it:

```csharp
var capabilities = await host.ReadProcessCapabilitiesAsync();
var found = new GemCapabilityVerifier(capabilities).Verify(recipe);
```

**S7F27 is not spooled.** After an outage it would describe a recipe that may have been replaced, so
a host asks again with S7F31. A machine with a long result asks first, with
`InquireProcessProgramVerificationAsync`; a host grants it unless it handles
`ProcessProgramVerificationInquired`.

**What S7F23 to F26 have two sources for, the rest of this has one.** S7F21, S7F22 and S7F27 to F34
are printed by a single public source, and the three layouts of a parameter in S7F22 are too. Hold
them against your copy of SEMI E5 before you rely on them.

### Which program is for which material

A machine can keep a matrix of the programs and the material each one is for. Then a host, or an
operator who has scanned a lot, asks about the lot and not about a recipe.

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddGemEquipment(model => { /* ... */ })
    .AddGemProcessPrograms()
    .AddGemProcessMatrix()               // S7F7 to S7F15, and S7F35
    .RunAsHostedService();
```

| Message | The host is saying | Answered with |
| --- | --- | --- |
| S7F11 | These programs are for this material | S7F12 (ACKC7) |
| S7F13 | Take this material from these programs | S7F14 (ACKC7) |
| S7F9 | Show me the matrix | S7F10 - each program with its material |
| S7F7 | Which program is for this lot? | S7F8 - the program and the lot, or a zero-length list |
| S7F35 | Send me the program for this lot | S7F36 - the lot, the program and its bytes, or a zero-length list |
| S7F15 | Use the matrix this way (`MMODE`) | S7F16 (ACKC7) |

```csharp
await host.UpdateProcessMatrixAsync([new("RECIPE-7", ["LOT-1", "LOT-2"])]);

string? program = await host.ReadProgramForMaterialAsync("LOT-1");         // RECIPE-7
var sent = await host.RequestProgramForMaterialAsync("LOT-1");             // and its bytes
```

A material has one program, because S7F8 has room for one. **The sources give the bodies and little
about what they do**, so this is what the matrices in this package decided:

- An update adds to the matrix. Material that had another program moves, and material the host did
  not name keeps the program it has.
- A message is taken whole or not at all.
- An empty message, or a program with no material, is refused with ACKC7 2. In a delete it could
  mean nothing or everything.
- Material given to two programs in one message is ACKC7 1, a full matrix is 3, and a delete of
  something that is not there is 4.
- What a mode means is the machine's own. Set `Modes` to the ones it has and read `Mode`; until then
  every S7F15 is answered ACKC7 5.

The matrix holds names, and S7F11 does not check that the machine has the programs. S7F35 answers
nothing for one it does not have as bytes, and S7F7 still names it. A `MID` may be binary in E5, and
here it is text only. `IGemProcessMatrix` is the interface for a machine that decides otherwise.

**One public source prints these rows**, S7F7 to S7F16 and S7F35. Hold them against your copy of
SEMI E5.

### When the machine asks the host

In many fabs the host has the recipes, and the machine has what it was sent last. The catalogue lets
either end send nine of these messages, and `GemEquipment.HostProcessPrograms` is the machine sending
them. A lot arrives, and the machine asks what to run:

```csharp
var host = equipment.HostProcessPrograms;

if (await host.RequestForMaterialAsync(lot) is { } sent)      // S7F35: the program for this lot
{
    await programs.SaveAsync(sent.ProgramId, sent.Body, cancellationToken);
}
```

| Method | Message | `null` means |
| --- | --- | --- |
| `FindForMaterialAsync` | S7F7 | The host has no program for this material |
| `RequestForMaterialAsync` | S7F35 | It has none to send: ask S7F7 whether it knows one |
| `RequestAsync`, `RequestFormattedAsync` | S7F5, S7F25 | It has no such program |
| `InquireAsync`, `SendAsync`, `SendFormattedAsync` | S7F1, S7F3, S7F23 | |
| `ReadAvailabilityAsync`, `ReadMatrixAsync` | S7F33, S7F9 | |

**A question that was never asked is an exception, and not `null`.** While there is no
communication, or the machine is off-line, every one of these throws a `SecsException`: a machine
that took "nobody to ask" for "no program" would run the lot on the wrong one. Nothing here is
spooled, and nothing is stored: what the host sends comes back to the caller.

At the other end, a host answers from stores of its own:

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddGemHost()
    .AddGemHostProcessPrograms(new GemFileProcessProgramStore(directory))   // S7F1, F3, F5 and F33
    .AddGemHostFormattedProcessPrograms()                                   // S7F23, F25 and F33
    .AddGemHostProcessMatrix();                                             // S7F7, F9 and F35
```

They are the interfaces the machine's own programs are behind. A host whose recipes are in a
database implements `IGemProcessProgramStore`, and one that works out the program for a lot when it
is asked implements `IGemProcessMatrix.FindProgramAsync`. `AddGemProcessPrograms` and its
neighbours are the machine's, and do nothing for a host.

**A host that keeps no programs does not answer.** It reports S9F5, or S9F3, and that is no reply:
the machine's question ends with a `SecsRefusedException`, and not with `null`, which would be a host
that looked.

S7F11 to S7F15 change the matrix and are only ever sent to a machine, as are the delete and the
directory. The sources say who may send each of these messages. They do not say when a machine
should, and that is for the machine and its host to agree.

### A formatted recipe in the store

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

**A body this stack cannot represent is refused, not reshaped.** A command code no `U2` holds, or a
parameter that is a list or binary, is answered with ACKC7 5, `ModeUnsupported` - *I do formatted
process programs, just not that flavour of one*. The alternative is telling a host its recipe landed
when what landed was something else. A body that is not the shape E5 defines at all is ACKC7 2, the
`LengthError` S7F3 already uses for a body it could not read.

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
    .AddGemFileProcessMatrix(Path.Combine(AppContext.BaseDirectory, "process-matrix"))
    .RunAsHostedService();
```

Stream 7 is the most used transfer in this stack, and a recipe a host spent a shift validating is
not something to send again because a controller was upgraded. The two program stores keep each
program in a file - written through, committed with a rename, the identifier *inside* the record so
a `PPID` never becomes part of a path - and adopt whatever is in the directory when they are
constructed. The mechanism is shared source with the transfer packages.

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

**The extension is load-bearing.** Records are `.processprogram` and `.formattedprogram`, and that
is not decoration: both are an identifier and a payload, so a store pointed at another's directory
would otherwise adopt its programs and answer S7F5 with them. Give each store a directory of its own
anyway: sharing one works, and is tested, but the sweep of unfinished writes is directory-wide.

The matrix is one record with everything in it, so an S7F11 about ten programs is on the disk whole
or not at all.

| | survives | why |
| --- | --- | --- |
| the programs, formatted and plain | yes | what a host sent |
| the matrix and its selected mode | yes | what a host sent |
| the grant | not a thing | computed from what is held, so there is nothing to keep |
| `Capacity`, `MaxBodyLength`, `Modes` | no | this machine's configuration, not anything a host said |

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
end the `DATAID` of S6F3, S6F5, S6F9, S6F11 and S6F13 and S6F1's `TRID` and `SMPLN`. Each
used to be clamped onto 4294967295, which named a message or a trace the far end never sent. A
number that is only *ordered* against a store's room is refused when no store could be told it - an
S2F1 or S7F1 length no `int` holds, an S2F39 `DATALENGTH` no `U4` holds - which is `NoSpace`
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

The machine may ask as well, which is what it does after a restart, since the offset is not kept:

```csharp
var set = await equipment.SynchronizeClockAsync();   // S2F17, and S2F18's TIME becomes Now
```

`false` is nobody to ask, or an S2F18 without a time in it, and the clock is then as it was. Nothing
asks by itself, and `AcceptHostClockSet` has no say in it. `GemHost` answers S2F17 with the time of
the `TimeProvider` it was given.

## Configuration

```json
{
  "Barbatos": {
    "Gem": {
      "ModelName": "BRBTOS-1",
      "SoftwareRevision": "0.1.0",
      "DefaultControlState": "OnlineRemote",
      "FailedOnlineControlState": "HostOffline",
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
lock, because the next message is answered by the state they leave behind. `ControlStateChanged`
and the event report come after the answer.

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

### What the operator does, the host hears

GEM has a machine report three things that somebody does at it. The application knows when, and the
library does the rest:

```csharp
.AddMessageRecognitionEvent(3_200)                                          // the event
.AddConstantChangeEvent(3_201, variableId: 20)                              // and which constant
.AddProcessProgramChangeEvent(3_202, nameVariableId: 21, statusVariableId: 22)
```

```csharp
await equipment.RecognizeMessageAsync();                                    // the button beside the text
await equipment.ReportConstantChangeAsync(100);                             // after the change
await equipment.ReportProcessProgramChangeAsync("ETCH-7", GemProcessProgramChange.Edited);
```

**ACKC10 0 says that a text arrived, and this event that somebody has read it.** Until then the text is
in `equipment.UnrecognizedMessages`, which is what lights the lamp: at most one for each terminal,
since a new text takes the place of the one before it. A broadcast takes the place of all, and the
first operator to recognise it does so for everybody. With nothing there to recognise, there is no
event.

**What a host does itself is not reported to it.** Its S2F15, S7F3 and S7F17 have their answers.

The variables are `ECIDChange`, a `U4`, and `PPChangeName` and `PPChangeStatus`, text and a `U1`: 1 for
created, 2 for edited, 3 for deleted. A host links a report with them to the event, and each report
says what its own event was about, however fast they follow each other. Asked for later they are about
the last change there was, and of no value before the first.

## Exceptions, inquiries and two diagnostics

The messages that are nobody's capability in particular.

| Message | What it is for | Answered with |
| --- | --- | --- |
| S5F9 | An exception, and what can be done about it | S5F10, a header |
| S5F11 | ... and it has gone | S5F12, a header |
| S5F13 | A host asking for one of the recoveries | S5F14 (ACKA, with a reason) |
| S5F15 | ... and the recovery is over, and how it went | S5F16, a header |
| S5F17 | A host asking that a recovery stop | S5F18 (ACKA, with a reason) |
| S10F7 | This terminal shows one block at a time | nothing - the row has no reply |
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

**S10F7 says a terminal cannot show a message of several blocks.** It goes beside the ACKC10 that
answers an S10F5, which has no code for that, and a host then sends the text again with S10F3, a
block at a time. Only the machine knows what its terminal can show, so it decides when to send this.
It is not spooled.

```csharp
await equipment.ReportMultiBlockNotAllowedAsync(terminalId: 2);
host.MultiBlockNotAllowed += (_, e) => Console.WriteLine(e);   // terminal 2 cannot show several blocks
```

Until chapter 124 this library read S10F7 as "this terminal cannot be reached", which ACKC10 2 says.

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
the machine. A machine that is off-line aborts it like the rest, and that crossed the link as well.
It goes both ways, so `GemHost` answers it too.

```csharp
await host.LoopbackAsync([0x00, 0x7F, 0xFF]);     // true when the echo matched exactly
await host.LoopbackDataAsync([0x00, 0x7F, 0xFF]); // the bytes, for a caller that wants to look
```

## What the material ports are doing

```csharp
equipment.AnswerMaterialTransferStatus =
    () => new GemMaterialTransferStatus(GemInputPortStatus.TrackOn, GemOutputPortStatus.Idle);
```

```csharp
var status = await host.RequestMaterialTransferStatusAsync();   // S1F9

Console.WriteLine(status);          // TSIP=TrackOn TSOP=Idle
```

`TSIP` and `TSOP` are one byte each, and 4 is not the same thing in both: material is stuck in the
receiver, or in the sender. **One source of the four prints these values**, so check the two enums with
the standard before you depend on them. A byte that is no member is handed over as it arrived.

**A port that is not there is `null`, not `Idle`.** A machine with neither, which is the default,
answers with an empty list and `IsEmpty` is true. One with an input port alone sends its status and an
empty item. S1F10 has no acknowledgement code, so there is nothing else to say no with.

This is the machine's own two ports. Load ports and carriers are `Barbatos.SecsGem.Carriers`, and the
handshake that hands a piece of material over is in `Barbatos.SecsGem.Material`.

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
| Equipment data - S1F4, S2F14, S6F8, S6F16, S6F18, S6F20, S6F22 | The `SecsMessage`, which **the caller disposes**, because a value is whatever this machine says it is. `ReadEventReport`, `ReadAnnotatedReport` and `ReadDiscreteData` read the shape around the values. S1F4 and S2F14 are positional, so one with another number of values than was asked for throws, except an empty one |

What the machine says unprompted arrives as an event: `EventReportReceived` (S6F11 and S6F13),
`DiscreteDataReceived` (S6F3 and S6F9), `AlarmReceived` (S5F1), `ExceptionReceived` (S5F9, S5F11 and
S5F15), `TraceDataReceived` (S6F1), `MultiBlockInquired` (S6F5) and `ErrorReported` (stream 9). Each
but two carries a settable acknowledgement, because whether a host could store what it was sent is
the one decision about an inbound report that cannot be made for it. The two are `ErrorReported` and
`ExceptionReceived`: neither message has an answer with a code in it.

One of those has a default worth knowing. `MultiBlockInquired` **grants** unless a handler says
otherwise, because a handshake whose only purpose is to let a host refuse should not refuse by
silence - a host with nothing wired up would otherwise stop a machine reporting at all.

**Stream 9 is declared, and that matters.** A report about a question ends the question with a
`SecsRefusedException`, but a report about something sent without waiting has nobody else to tell, and
`ErrorReported` hears both.

**A stream 6 primary this end cannot read whole is refused and raised to nobody.** A `DATAID` no
`U4` holds, a `CEID` that is not a number, one report in S6F11's list without a readable `RPTID`, a
`TRID` or `SMPLN` past any `U4`, an S6F5 `DATALENGTH` that is not a number or that no `U4` holds:
each is answered with the row's refusal - `ACKC6` 1, `GRANT6` 2 - and logged, and no event fires.
They used to fire with nought where the number could not be read and the refusal pre-set, and that
is the defect: a handler that sets its own answer - accept what was stored, grant what fits - acted
on numbers the machine never sent, and a length of nought fits any room. The line is what the
arguments can say. A time S6F1 cannot parse still raises the group,
with `SampledAt` null: when is metadata and the values are the news.

**So are stream 5's alarm and stream 10's two primaries**, which that rule had stopped short of. An
S5F1 without an `ALCD` that fits a byte or an `ALID` that is a number is answered `ACKC5` 1, where
it used to raise alarm nought, category nought, cleared - a real alarm being cleared. An S10F1
without a `TID` that fits a byte is answered `ACKC10` 1, will not be displayed, where it used to
raise a blank message from terminal nought, the operator's own console. And an S10F7 with no
readable `TID` is logged and nothing else, because the row has no reply to refuse with - it used to
report the main terminal gone.

**And a reply list is n entries or no answer.** Every listing this host reads - S1F12, S1F22, S1F24,
S2F12, S2F30, S2F48, S5F6, S5F8, S6F22, S7F8, S7F20 and S7F36 - throws `SecsException` for an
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
| S7F37 to F44 | They move large process programs as the data sets of stream 13, and are in `Barbatos.SecsGem.DataSets`, which goes on the same link |
| S6F25 | It reports a change to a recipe, and is in [`Barbatos.SecsGem.Recipes`](../Barbatos.SecsGem.Recipes/README.md) |
| A trace that outlives a reconnect | Deliberate. Every trace is cancelled where the host's report definitions are reset, on a re-establish. `ResetLinkStateOnDisconnect` set to false keeps both |
| Streams this library does not implement at either end | Stream 3 material status, stream 12 wafer mapping, stream 14 object services: each has a package of its own. `GemHost` covers what `GemEquipment` answers, by construction and by test, so the way to add one of these is to add it to the machine's side first - a host method for a message no equipment here answers would be an API with nothing to talk to |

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
