# Draw your own scenario

This page goes from an empty project to a lot that a HOST starts and a machine finishes. It takes five
minutes, and everything in it is on the window as it is written here.

## A project with a machine

1. Choose **Begin a new project** on the first page. There is a HOST with the name MES, and a scenario with
   one step, **Start**.
2. On the page **Project** on the left, press the plus beside **Machines and hosts**. The new machine is on
   the floor at once and has a link to the MES. It knows the commands START and STOP, and the events 101
   ProcessStart and 102 ProcessEnd.

## What the HOST does

Choose the step **Start** in the drawing. Then, on the page **Steps** on the left, double-click these one
after the other. Each goes behind the one that is selected, and is joined to it:

1. **Connect**
2. **Establish communications**
3. **Enable events**. With none chosen, all of them are turned on.
4. **Send remote command**. In **Details** on the right, choose START as the **Command (RCMD)**.
5. **Wait for event**. Choose 102 ProcessEnd as the **Event (CEID)**.
6. **Pass**

## What the machine does

Click on an empty place in the drawing, so that no step is selected. Then double-click:

1. **On remote command**, with START as the **Command (RCMD)**. It begins a way of its own each time START
   arrives.
2. **Delay**, with 3 **Seconds**. The machine is working.
3. **Trigger event**, with 102 ProcessEnd as the **Event (CEID)**

Now press **Run**. The HOST sends START, the machine answers, works for three seconds and says that it is
done, and the scenario has **Passed**.

## What Studio says of it

The page **Issues** has one line, [SGS2003](errors.md#sgs2003): nothing happens when the time is up. The HOST
waits for ProcessEnd, and nobody has said what is to be done if it never comes. So say it:

1. Draw a line from the port **Timeout** of **Wait for event** to an empty place, and let go. Studio asks what
   comes next.
2. Choose **Fail** and write a **Reason**, such as “ProcessEnd never came”.

To see it happen, choose **Trigger event**, tick **Pass this step over** and run it again. After 60 simulated
seconds the scenario fails, with your reason in the last line. A speed of 20× makes that three seconds.

## Ports and lines

A line goes from a port on the right of a step to one on the left of the next. The colour says what goes
through it:

| Colour | What goes through |
| --- | --- |
| white | The way: which step comes next |
| purple | A machine |
| orange | A message |
| green | A value |

A line does not hold where it makes no sense, and Studio says why before you let go. A step that has a machine
of its own in **Details** needs no purple line. Click a line to select it, and press Delete to take it away. With many
steps about one machine, one step **Machine** joined to all of them is less work: another machine is chosen in one place.

## Drag it there

What a list shows can be dragged onto the drawing. Words beside the pointer say what comes of it, and what
would take it has a blue edge. If it can become several things, Studio asks which one when you let go.

| Drag this | And it becomes |
| --- | --- |
| A step from **Steps** | That step |
| A message from **Messages** | The step that is made for it, such as **Send remote command** for S2F41, or **Send message**, **Expect message** or **On message** |
| A row of the page **Machine**, by the dots in front of it | A step about this event, alarm, command or variable. The machine is filled in, and so are the parameters of a command |
| A message from the **Trace** | The same as from **Messages**, about the same event or command. **Send message** has exactly what went over the link |
| A machine or a scenario from **Project** | **Machine**, **Run scenario** |
| A link from **Project** | **Connect**, or another step about the link, such as **Cut the cable** |
| **Note (N)** | A note |

Where you let go of it matters:

- On an empty place it is a new step. In a frame it belongs to the frame.
- On a line it goes in between, and what comes after it moves to make room.
- On a port it is joined to that port.
- On a step it goes into a field that takes it, such as an event onto **Wait for event**. If there is none, it
  comes after that step.

A tab opens if you hold something over it for a moment. So an event can go from the page **Machine** to the page
**Scenario** in one go.

The lot of this page needs hardly more than that. Let go of each of these on the step before it, and choose what it
becomes where Studio asks:

1. The link onto **Start**: **Connect**
2. S1F13 from **Messages**: **Establish communications**
3. The variable 2001 LotId from the page **Machine**: **Define reports**
4. The event 102 ProcessEnd: **Link event reports**. The report with the lot is filled in already.
5. The event 102 once more, onto the port **Done** of that step: **Enable events**
6. The command START: **Send remote command**, with its parameter LOTID
7. The event 102 again: **Wait for event**
8. **Pass** from **Steps**

If the scenario has a variable `lot`, it stands in LOTID and in the LotId of the event by itself.

What is on the drawing already can do more, too:

- Drop a step that has no lines on a line, and it goes in between.
- Hold Ctrl when you let go of steps, a note or a frame. The original stays, and a copy goes there.
- Let go of a line anywhere on a step, and it finds the port that fits.
- Hold Shift and drag on an empty place, to the right or down. Everything beyond the pointer moves along, and there is
  room in the middle of a drawing. The other way it closes up again.
- Hold Alt and drag across lines, and all of them are cut.

All of it is one change: Ctrl+Z takes back the step, its lines and the room that was made.

## Notes and frames

A drawing is read by others too. A run knows nothing of what is in this part: it is there for people.

A note says why something is as it is. Hold the mouse where it belongs and press N, or press **Note (N)**, and
write. A click beside it or Esc ends the writing, and a double click begins it again.

- Over a step, N makes a note about that step. It goes along when the step is moved, and a thin line leads to it.
  A note that you drop on a step is about it from then on. In **Details**, **About the step** says which one it is.
- Drag its corner to make it larger. The colours are in the row above a selected note.

A frame holds steps together. Select a few steps, by drawing a rectangle around them or by clicking them with Ctrl
held, press Ctrl+G, and write its title.

- Drag a frame by its title or its line, and everything in it goes along.
- A step that you drop in a frame belongs to it. To get it out again, select the frame and press the cross behind the
  step under **Steps in it**.
- The arrow beside the title folds the frame up. What is left is a card that says how many steps are in it. When the
  scenario runs, it also shows what they do and how long they wait.
- Delete on a frame takes only the frame away. The steps stay.

## Values with a name

A lot id is needed in several places. Give it a name: choose the scenario on the page **Project** and add a
row under **Variables**, such as `lot` with the value LOT-001. In any field `$lot` stands for it from then on.
**Set variable** keeps a value that comes while the scenario runs, such as one from a report.

## Several things at once

- **Fork** goes several ways at the same time, and **Join** goes on when all of them have arrived.
- **On event**, **On alarm** and **On remote command** begin a way of their own whenever it happens.
- **Run scenario** runs another scenario of the project. What several of them need is drawn once.

## Any other message

The page **Messages** has every message of the standards with an example in SML. **Add to the scenario** makes
a step **Send message** of it, and its text can be changed there. **On message** and **Reply** are the other
side of it.
