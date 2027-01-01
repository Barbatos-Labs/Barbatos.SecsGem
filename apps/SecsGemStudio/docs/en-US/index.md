# What SecsGemStudio is

SecsGemStudio plays a factory on your computer: a HOST (MES) on one side, machines on the other, and the
SECS/GEM messages between them. You draw what is to happen, run it, and read every message that went over the
line. It is the real protocol over a cable in memory, so no message leaves this computer unless you allow it.

![The window, with a scenario that has just passed](run.png)

## What it is for

- To show a customer or a colleague how a HOST and a machine talk with each other.
- To try a scenario before the machine is there, or before anybody may touch it.
- To see a whole line at work, with many lots, over hours that take minutes.
- To see what a HOST does when an answer is late, is spoiled or never comes.
- To check on a build server that all scenarios still pass.

## Where to begin

| What you want to do | Page |
| --- | --- |
| Install it on a computer | [Install, update, remove](install.md) |
| See it work, in ten minutes | [The first ten minutes](first-lot.md) |
| Know what is where, and the keys | [The window](window.md) |
| Make a scenario from nothing | [Draw your own scenario](draw.md) |
| Say what a machine has: variables, events, alarms | [What a machine has](machine.md) |
| Let a whole line run, with lot after lot | [A line that makes lot after lot](line.md) |
| See what happens when the link fails | [When the link fails](faults.md) |
| Keep the differences between customers | [Customers and packages](customers.md) |
| Work with a real machine | [Real machines](real-machines.md) |
| Run all scenarios without a window | [On a build server](build-server.md) |
| Let an AI agent draw and run | [An AI agent](agent.md) |
| Know what a code such as SGS2003 means | [What the codes mean](errors.md) |
| Look up a word of SECS/GEM | [Words](words.md) |

## Good to know

- F1 opens this manual. It is on your computer and needs no network.
- Every change can be taken back with Ctrl+Z, also one that an AI agent has made.
- Once a day Studio asks GitHub whether there is a newer version, and says nothing about you or your work. You can
  [turn that off](install.md#update).
- Studio speaks English and Vietnamese. The list at the top on the right changes it at once.
- Nothing is sent to a real machine before you have turned on **Real machines** and said yes to the addresses.
