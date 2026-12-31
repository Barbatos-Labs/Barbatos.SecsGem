# What a machine has

A HOST can only ask for what a machine has. Choose a machine and open the page **Machine**: each kind of thing
is a table there, and **Add a row** makes a new one. The manual of a real machine has the same tables, so its
numbers can be taken over as they are.

![The page Machine, with the variables of an etcher](machine.png)

## The tables

| Table | What it is | What else it is called |
| --- | --- | --- |
| **Variables** | What the machine can tell: a pressure, the id of a lot | SVID and DVID, together VID |
| **Constants** | What can be set on the machine | ECID |
| **Events** | What the machine says when something happens | CEID |
| **Reports** | Variables that are sent together | RPTID |
| **Alarms** | What goes wrong, with a text | ALID |
| **Commands** | What the HOST can order | RCMD |

- **Only with events** is for a variable that means something only when an event comes, such as the id of the
  lot that has just ended. The HOST cannot ask for it at any other time.
- **CEID when set** and **CEID when cleared** let an alarm come with an event.
- **Remote only** is for a command that the machine takes only when the HOST is in charge.
- The parameters of a command are written as `LOTID:Ascii, QTY:U4`: the name, and what kind of value it takes.

The dots in front of a row are there to drag it. Drop a variable on an event or a report and it goes along with
that. Drop it below the rows of **Reports** and there is a new report. Drop an event on an alarm, and Studio
asks whether it comes when the alarm is set or cleared. Onto the drawing a row goes as a step: see
[Draw your own scenario](draw.md#drag-it-there).

A row in red does not say enough yet, or has a number that another row has. It is taken over when that is put
right.

## How it goes together

An event says that something has happened, and a report says with which values. The HOST puts them together
before the first lot:

1. **Define reports** says which variables are in a report.
2. **Link event reports** says which report comes with which event.
3. **Enable events** turns the events on. A machine keeps quiet about one that is off.

A report that the table **Reports** has already does not need the first step.

## The machine and its link

Choose the machine itself to give it a name, a kind and what it answers when it is asked who it is, its
**Model (MDLN)** and its **Software (SOFTREV)**. The kind only changes how it looks on the floor.

Choose its link for the **Device id**, which has to be the same at both ends, and for the timers T3 to T8 in
seconds. **Delay** is how long a message is on its way.

## More machines

The plus beside **Machines and hosts** adds a machine together with its link. A machine has one link, as
HSMS-SS wants it, and the HOST has one to each of its machines. All of them can talk at the same time.
