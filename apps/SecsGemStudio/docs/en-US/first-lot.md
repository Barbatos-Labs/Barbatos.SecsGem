# The first ten minutes

The first page of Studio has three short lessons and three factories, and a guide goes along with each. The guide
says what to do, shows where it is, and notices by itself that you have done it. This page is for whoever wants to
know beforehand what comes.

## Run the first three lots

1. Start Studio and choose **Your first lot** on the first page.
2. Press **Run** at the top, or F5.
3. Watch the messages go along the cable. After a few seconds the bar at the top says **Passed**.

What you have seen: a HOST has connected to an etcher, has told it which events it wants to hear of, and has
sent the command START. The machine has worked on the lot and has said twice what it did: that it has begun,
and that it is done. For the second lot and the third the HOST begins again with START.

## Read what went over the line

The page **Trace** has a line for each message. Choose one, and its content is beside it in SML. These are the
messages of the first lot, in the order in which they come. The next two need only the last two lines:

| Message | From | What it says |
| --- | --- | --- |
| S1F13, S1F14 | both | “Let us talk.” “Yes.” |
| S1F17, S1F18 | HOST, machine | “Go on-line.” “I am.” |
| S2F33, S2F34 | HOST, machine | “This is what a report is to have in it.” |
| S2F35, S2F36 | HOST, machine | “Send this report with that event.” |
| S2F37, S2F38 | HOST, machine | “Tell me of these events from now on.” |
| S2F41, S2F42 | HOST, machine | “START.” “I will.” |
| S6F11, S6F12 | machine, HOST | “This has just happened.” “I have it.” |

Every second one is an answer: the same stream, and the function one higher.

## Go step by step

F10 runs one step and stops the clock. No timer runs out while you read. F6 lets the rest go on, and Shift+F5
ends the run.

## Change something

1. Choose the step **On remote command**. It is what the machine does when START arrives.
2. In **Details** on the right, change **HCACK** from 4 to 2: “I cannot do that now.”
3. Run it again. The scenario does not pass, and the last line of the trace says why.
4. Press Ctrl+Z until **HCACK** is 4 again.

## Where to go from here

All samples are on the first page, and behind the button **?** at the top on the right. There are two more lessons:
two machines with an alarm in the middle, and what happens [when the link fails](faults.md). To see a whole factory
at work, open [one of the three](line.md#look-at-a-factory-first). After that, [draw your own scenario](draw.md).
