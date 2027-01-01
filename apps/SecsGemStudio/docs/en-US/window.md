# The window

![The window: the project on the left, the floor and the scenario in the middle, the details on the right, the trace below](window.png)

## What is where

| Where | What is there |
| --- | --- |
| At the top | Open and save, take back, the menu **View**, **Run**, how fast, as which customer, the language, the version, and help behind **?** |
| On the left | **Project**: the scenarios, the machines and the links. **Steps**: what a scenario is made of. **Messages**: all 514 messages of the standards |
| In the middle, above | The floor: the factory from above, with the messages on their way |
| In the middle, below | **Scenario**: the drawing. **Machine**: what a machine has. **Production**: what the factory makes. **Customers**: what is different for each |
| On the right | **Details** of what is selected, with everything that can be changed |
| Below | **Trace**: what has happened. **Lots**: where each lot is. **Issues**: what is wrong with the project. **AI agent**: who is connected and what it has done |

## Put the panels where you want them

Every panel has its name at the top. Take it by that name and the panel comes along, and the marks on the window say
what happens where you let go: at an edge it goes beside, and in the middle it shares the place with the panel that is
there. Outside the window it gets a window of its own, which can go to a second screen. The keys work there as well.

| You want | Do this |
| --- | --- |
| It wider or narrower | Drag the line between two panels |
| It out of the way, with only its name left | Press the pin. Point at the name at the edge of the window and the panel comes out, press the pin again and it stays |
| It closed | Press the × of the panel |
| It back | The menu **View** has every panel. It comes back to where it was |
| It back out of a window of its own | Press the arrow into the tray, or the name with the button on the right and then **Put it back into the window** |
| All as it was at first | The menu **View**, **Back to the default layout** |

The menu **View** also has three layouts that are ready. **Draw scenarios** gives the drawing nearly all the room.
**Watch production** has a large floor, with the trace right below it. **Find a fault** has the trace right beside
the drawing. When one suits you, **Keep this layout…** and give it a name, and it is in the same menu from then on.

![Watch production: a large floor, the trace below it, and the lists on the left with only their names](layout.png)

Close Studio and open it again, and every panel is where you put it. A layout is yours on this computer and no part
of the project: whoever else opens the project sees their own. Ctrl+K finds every panel and every layout as well.

## What is selected, and what goes on

What is selected in one place is selected in all of them: a message on the floor, its line in the trace, and
the step that has sent it.

| What you see | What it means |
| --- | --- |
| A blue frame around a step, and a white one in the small map | It is selected. The lines that lead to it and away from it are thicker |
| A blue bar and bold letters in the list on the left | This scenario is on the canvas. The tab above it has its name as well |
| A thin blue frame in the list on the left | What is selected is about this machine or this link |
| A pale line around something | A click takes this one |
| An amber frame around a step, with a time above it | It waits. The ring empties, and the time says how much is left, or how long it has waited if nobody knows the end |
| A yellow frame around a step, and **stopped here** above it | The run is paused, and this step is the next |
| A red dot at the corner of a step | A breakpoint: every run pauses before this step |
| A yellow bar at a machine | It is at work, for as long as the delay after what it has done |
| A small box beside a machine, or on it | A lot of [the line](line.md): it waits there, or it is at work |
| Arrows that run along a line | The scenario has just gone this way |
| A thin green frame, a red one | The step is done, the step has failed |

![A scenario that runs: the host waits for the event, the machine is at work, and both steps count down](waiting.png)

An open hand says that you can move what is under it, and a pointing one that you can click it. A cross is
over the ports, where lines begin.

## Keys

A press on **?** shows all of them on one sheet, together with what the mouse does.

| Key | What it does |
| --- | --- |
| Ctrl+K | Find or do anything: see below |
| ? | All keys on one sheet |
| F1 | This manual |
| Shift+F10 | The menu of what is selected |
| Ctrl+Tab, Ctrl+Shift+Tab | The next scenario, and the one before |
| Ctrl+Z, Ctrl+Y | Take back, do again |
| Ctrl+S, Ctrl+Shift+S | Save, save somewhere else |
| Ctrl+O, Ctrl+N | Open a project, begin a new one |

A run:

| Key | What it does |
| --- | --- |
| F5 | Run the scenario that is shown, or the line: what is chosen beside **Run** |
| F6 | Stop the clock, and let it go on |
| F10 | One step |
| Ctrl+F10 | Run to the selected step |
| F9 | Put a breakpoint at the selected steps, or take it away |
| Shift+F5 | End the run |

In the drawing:

| Key | What it does |
| --- | --- |
| Space | Look for a step to add, by its name or its message |
| Ctrl+F | Find something that is there. In a list it goes to the search of that list |
| F3, Shift+F3 | What was found next, and before |
| Ctrl+← ↑ ↓ → | Select the step that is beside the selected one |
| ← ↑ ↓ → | Move what is selected. With Shift it goes five times as far |
| N | A note where the mouse is |
| F2 | Write on the selected note, or change the title of the selected frame or the name of the selected row |
| F | Show the whole scenario |
| Ctrl+D | Duplicate what is selected: steps, notes, a frame, or a row of the list on the left |
| Ctrl+A, Ctrl+C, Ctrl+V | Select all, copy and paste |
| Ctrl+G, Ctrl+Shift+G | A frame around the selected steps, and no frame |
| Delete | Remove what is selected: steps, notes, a line, or a row of the list on the left |

On the floor:

| Key | What it does |
| --- | --- |
| Home | Show the whole floor |
| F | Go to what is selected |
| ← ↑ ↓ → | Move the floor |
| +, − | Nearer and farther |

## Find or do anything

Ctrl+K, or **Find…** at the top, opens one field for everything. Type a word or two and press Enter:

- a step, a note, a frame, a machine or a scenario by its name, and it is shown;
- an event, an alarm, a command or a variable by its name or its number, such as 102, and the page **Machine** opens at
  its row;
- a message, such as S6F11, and the page **Messages** opens there;
- a product or a lot by its name or number, and its page opens there;
- a kind of step, and one is put behind the step that is selected;
- something to do, such as **Remove all breakpoints**. The key that does the same stands beside it.

Several words narrow it down, in whatever order: *102 event*. Nobody has to type the marks of Vietnamese letters. With
nothing typed yet the list begins with what you have done last.

Ctrl+F looks in the drawing alone, and also in what the steps hold: a value, a CEID, the name of a machine. F3 goes on
to the next place without the list.

## The button on the right

A right click opens a menu of what you can do with what is under the mouse. It selects it as well, so that you see
what the menu is about. If something has a key, the menu says so. Shift+F10 opens the menu without the mouse.

| Click on | And the menu has, for example |
| --- | --- |
| A step | **Add a step after it…**, **Run to here**, **Breakpoint**, **Pass it over**, **Select all that comes after it**, **Delete, and close the gap** |
| Several steps | **Put in line**, **Put a frame around** |
| A line | **Put a step in between…** |
| An empty place in the drawing | **Add a step…**, **Put a note here**, **Paste here** |
| A scenario | **Rename**, **Duplicate** |
| A machine, in the list or on the floor | **Go to it on the floor**, **Rename**, **Duplicate** |
| An empty place on the floor | **Add a machine here** |
| A lot, in the panel or on the floor | **Release**, **Show it in the trace**, **Follow it**, **Copy the number** |
| A line of the trace | **Keep it in the project**, **Look it up in the messages**, and **Copy**, as SML or as JSON |
| A message, or a row of the page **Machine** | **Put it into the scenario** |

The copy of a machine has a link of its own to the same HOST. What is different for a customer is different in a
copy as well.

## By hand, while a scenario runs

You can have a hand in a run. A right click on a machine offers **Trigger an event**, **Set or clear an alarm**,
**Send a command** and **Make something go wrong**. A step has **Do it now**, and the rows of the page **Machine**
have **Trigger it now**, **Set it now** and **Send it now**.

It happens at once, beside what the scenario does, and with the values that its variables have at that moment. The
trace says of each that it was done by hand. If it does not work, that does not end the run, and Studio says why
not.

Nothing can be done for a machine that is outside Studio, or has no part in the run. An event that you have added
since the run began is there from the next run on.

## Pause before a step

To look at one place as long as you like, have the run pause there.

- **Run to here**, in the menu of a step or with Ctrl+F10, does it once. A run that goes on goes on until this step is
  about to begin, and if there is none, one begins.
- **Breakpoint**, in the same menu or with F9, does it in every run and each time, in a loop as well. A click on the red
  dot takes it away.

The canvas shows the step, on whichever scenario it is, and the clock stands still: no timer runs out while you look.
F10 runs this step and pauses before the next one, and F6 lets the run go on.

Breakpoints belong to you and not to the project. They are not saved, and with another project they are gone. A step
that only gives a value to others has none, because no run comes by it. With a real machine only the scenario stands
still, and the timers at the other end go on.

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
- While a line runs, **Lot** says which lot a line is about. **Show all lots again** ends that only one is shown.
- **Search** finds a machine, a message or a word.
- A click on the head of a column puts the lines in its order, and another click turns it round. The arrow
  says which column it is. The newest line is on top if you click **Time** once more.
- A right click on **Time** also chooses how the time is shown: the clock with thousandths, the clock to the
  second, or how long after the beginning. Studio remembers it. The date is in the tip of the time.
- A right click on a line can show only its message or only its machine. **Show all lines again** ends that.

The run begins at the time on the wall, and has a clock of its own from then on. With a speed of 20× a minute is
over in three seconds, and the timers of the protocol go as fast. Whenever that clock is no longer the one on
the wall, because of the speed or a pause, **simulated time** is written beside it at the top.

## Save and open

A project is a folder: one file for each machine, each scenario and each customer. Put it under Git, and
everybody sees who has changed what. If somebody else has changed a file since you opened the project, Studio
says which one before it writes over it.

The fastest way to open one is to drag its folder, or a package, from the Explorer onto the window.
