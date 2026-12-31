# When the link fails

A HOST that works on a good day is half a HOST. Studio can spoil the link on purpose, so that you see what
happens before it happens in the factory. The sample **When the link fails** shows three of them, with a
guide.

![The floor after a message was kept back](faults.png)

## The steps that spoil something

They are on the page **Steps**, under **Faults**. Put one in front of the message that it is about.

| Step | What it does | What the other end sees |
| --- | --- | --- |
| **No reply** | Keeps an answer back | Waits for T3, and never knows whether it was done |
| **Late reply** | Sends an answer after some seconds | If that is more than T3, it has given up already |
| **Corrupt content** | Spoils what a message says | S9F7: it cannot be read |
| **Stop halfway** | Sends half of a message | Waits for T8 and ends the connection |
| **Cut the cable** | Cuts the cable | Notices at once, or only when Linktest or T3 says so |

In **Message** you say which one it is about, such as S2F42. Without it, it is the next one.

What went wrong on purpose has a red mark on the floor and a line of its own in the trace. So nobody takes it
for a fault of the software.

## What a HOST should do

- **No answer is not a refusal.** The machine may have taken the command and be working. Ask it with **Read
  status** before you send START again, or it runs a second lot.
- **S9F7 means that nothing was done.** The machine could not read it. The same command can be sent again.
- **After the cable was cut, ask.** What happened meanwhile is over, and its event does not come again unless
  the machine keeps such events for later. Connect, **Establish communications**, and read how things are.
- **Give every wait a way out.** A step that waits has a port **Timeout**. If it leads nowhere, Studio says so
  with [SGS2003](errors.md#sgs2003).

## The timers

| Timer | What it is for | In a factory often |
| --- | --- | --- |
| T3 | How long to wait for an answer | 45 s |
| T5 | The pause between two attempts to connect | 10 s |
| T6 | How long to wait for an answer to a control message, such as Select | 5 s |
| T7 | How long a connection may be there without Select | 10 s |
| T8 | The longest pause inside a message | 5 s |

They belong to the link: choose it to change them.
