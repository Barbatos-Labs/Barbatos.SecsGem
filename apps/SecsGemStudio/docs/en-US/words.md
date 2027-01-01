# Words

## Who and what

| Word | What it is |
| --- | --- |
| MES, HOST | The program of the factory that gives the orders. HOST is its part in SECS/GEM |
| Equipment | The machine. SEMI says equipment, this manual says machine |
| Lot | Wafers, or other units of one product, that go through the factory together under one number |
| Route | The steps that a lot goes through, each at a machine that can do it. See [the line](line.md) |
| SEMI | The organisation that publishes the standards: E5 is SECS-II, E30 is GEM, E37 is HSMS |

## On the line

| Word | What it is |
| --- | --- |
| HSMS | How messages go over TCP. HSMS-SS is one HOST and one machine |
| Active, passive | Who connects, and who listens |
| Select, SELECTED | After connecting the two ends agree to talk. Before that no message goes through |
| Linktest | “Are you still there?” |
| Device id | A number that both ends have to agree on |
| T3 to T8 | How long to wait, and for what. See [the timers](faults.md) |

## In a message

| Word | What it is |
| --- | --- |
| SECS-II | What the messages look like and what they mean |
| S2F41 | Stream 2, function 41. The stream is the subject. An odd function asks, and the even one after it answers |
| W | “I want an answer” |
| SML | A message as text, for people |
| Item | A value in a message, or a list of them. Each has a format, such as ASCII or U4 |

## What a machine has

| Word | What it is |
| --- | --- |
| VID | The number of a variable. SVID can be asked for at any time, DVID belongs to an event |
| ECID | The number of a constant, which can be set |
| CEID | The number of an event |
| RPTID | The number of a report: variables that are sent together |
| ALID, ALCD | The number of an alarm, and whether it is set or cleared |
| RCMD | The name of a command, such as START |
| HCACK | What the machine says to a command. 0: done. 4: it will be done, and an event says when. All others: no |
| On-line, local and remote | Whether the machine talks with the HOST, and whether the operator or the HOST is in charge |
