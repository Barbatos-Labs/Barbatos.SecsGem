# The window

![The window: the project on the left, the floor and the scenario in the middle, the details on the right, the trace below](window.png)

## What is where

| Where | What is there |
| --- | --- |
| At the top | Open and save, take back, **Run**, how fast, as which customer, the language, and help behind **?** |
| On the left | **Project**: the scenarios, the machines and the links. **Steps**: what a scenario is made of. **Messages**: all 514 messages of the standards |
| In the middle, above | The floor: the factory from above, with the messages on their way |
| In the middle, below | **Scenario**: the drawing. **Machine**: what a machine has. **Customers**: what is different for each |
| On the right | **Details** of what is selected, with everything that can be changed |
| Below | **Trace**: what has happened. **Issues**: what is wrong with the project. **AI agent**: who is connected and what it has done |

What is selected in one place is selected in all of them: a message on the floor, its line in the trace, and
the step that has sent it.

## Keys

| Key | What it does |
| --- | --- |
| F1 | This manual |
| F5 | Run the scenario that is shown |
| F6 | Stop the clock, and let it go on |
| F10 | One step |
| Shift+F5 | End the run |
| Ctrl+S, Ctrl+Shift+S | Save, save somewhere else |
| Ctrl+Z, Ctrl+Y | Take back, do again |
| Space in the drawing | Look for a step, by its name or its message |
| Delete, Ctrl+A, Ctrl+C, Ctrl+V | Remove, select all, copy and paste steps |
| Ctrl+G, Ctrl+Shift+G | A frame around the selected steps, and no frame |
| F | Show the whole scenario |
| Home on the floor | Show the whole floor |

## The floor

The wheel goes nearer and farther. The middle button moves the floor, and the right one tilts it. A double
click flies to a machine. Drag a machine to put it somewhere else.

The lamp of a machine says how it is, by its colour and by its shape:

| Lamp | What it says |
| --- | --- |
| grey | not connected |
| yellow | connected, not communicating |
| white | off-line |
| blue | on-line, and somebody at the machine is in charge |
| green | on-line, and the HOST is in charge |
| red | there is an alarm |

What you see is a replay: each message takes long enough to be seen, however fast it was. The button with the
arrow shows the whole run once more, message by message. **Follow the messages** keeps in sight what is on its
way.

## The trace

- **HSMS control** hides or shows what only keeps the link alive, such as Select and Linktest.
- **Steps** also shows when each step has begun and ended.
- **Follow** always shows the newest line.
- **Search** finds a machine, a message or a word.

The time is that of the simulated clock. With a speed of 20× a minute is over in three seconds, and the timers
of the protocol go as fast.

## Save and open

A project is a folder: one file for each machine, each scenario and each customer. Put it under Git, and
everybody sees who has changed what. If somebody else has changed a file since you opened the project, Studio
says which one before it writes over it.
