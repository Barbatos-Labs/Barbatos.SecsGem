# A line that makes lot after lot

A scenario shows what a HOST and a machine say about one lot. A factory never stops at one: a lot comes in every few
minutes, goes from machine to machine, and while the third is at the last of them the ninth waits for the first.
Studio can run that as well, with the same scenarios and the same messages.

## Look at a factory first

The first page has three of them under **Watch a factory at work**. Choose one and press **Run**; its guide goes on from there.

| Factory | What there is to see |
| --- | --- |
| **Factory: Chip packaging** | Nine steps and eleven machines. Every chip has a code, now and then a bonding wire breaks, and you pull out the cable of a machine |
| **Factory: A corner of a wafer fab** | Lots come back to the same machines for the next layer. Everybody waits for the scanner, a lot in a hurry goes first, and one is on hold because of a number |
| **Factory: A board line** | Which reel is on which board, and a shift in about a minute |

All three are short versions. Real lots have more units and go through more steps, and real machines seldom have the same
numbers for their events. They are projects like any other: change them, undo it, and keep what you have as your own.

## What goes through the line

| Word | What it is |
| --- | --- |
| Product | What is made, such as a pressure sensor. A project can have several |
| Lot | Units of one product that go through the factory together, with one number |
| Unit | A single piece of the lot, with a code of its own |
| Route | The steps that a lot goes through, one after the other |
| Step of a route | One operation, such as sawing or bonding, with the machines that can do it |
| Plan | How often a lot comes in, and how many there are |

## Say what is made

Open the page **Production** and press **New product**. Every lot gets a number and every unit a code, and both are
made from a pattern:

| In a pattern | It becomes |
| --- | --- |
| `{number:0000}` | A number that counts up, with as many digits as there are zeros |
| `{date:yyMMdd}` | The day |
| `{product}` | The product |
| `{lot.id}` | The number of the lot, in the code of a unit |

An example of each stands below its field. With 3 under **Share of the lots** here, and 1 at another product, three of
four lots are of this one.

## Say which way it goes

Each row under **Route** is a step, and a lot goes through them from top to bottom.

- **Machines**: all that can do this step. The lot goes to the first of them that has time.
- **With each lot**: the scenario that the machine goes through with every lot. Without one the lot is only there for
  as long as **Seconds** says, and no message is sent.
- **Before the first lot**: the scenario that makes a machine ready, once. Here the HOST connects and says which
  reports it wants. If a lot is held later because the link is gone, the machine goes through it again before the next.
- **Recipe**, **Seconds**, **± Seconds** and **Bad, %**: what the machine has to do, how long it takes, by how much
  that differs, and how many units of a hundred come out bad.

You can drag a machine or a scenario from the list on the left onto a step, or next to the steps for a new one. Below
the steps is what goes into the units at the selected one: wire, frames or glue. Each has a pattern for the numbers
of its lots, and says for how many units one of them is enough. Then the next one is taken, as on a real machine.

## The scenario of a step

It is an ordinary scenario, with two things more.

The lot is there by name. Write one of these into any field, and every lot has its own value there:

| In a field | What it is |
| --- | --- |
| `{lot.id}`, `{lot.product}`, `{lot.size}` | The number of the lot, its product, how many units it has |
| `{step.name}`, `{step.recipe}`, `{step.seconds}` | The step, its recipe, and how long it takes for this lot |
| `{step.good}`, `{step.bad}`, `{step.material}` | How many units are good now, how many became bad here, and what was used |
| `{unit.code}`, `{unit.number}` | The unit, inside of **Each unit** |
| `{machine.name}` | The machine |

And where several machines can do the step, choose **The machine of the route** for its steps in **Details**. Then one
scenario is enough for all of them. A step that you add to such a scenario is like this already.

**Each unit** goes through its body once for each unit. In there **Scan the code** draws the code of the unit and
reads it, **Take out the unit** makes it bad, and **Chance** goes the other way as often as you say.

To try a scenario alone, choose **Scenario** beside **Run**. It runs once, with one lot that is there for that.

## Run it

1. Choose **Line** beside **Run**.
2. Choose how fast. A shift of eight hours takes about a minute at 1000×.
3. Press **Run**. Each machine is made ready, and then the lots come in.

The plan says what comes, under **Plan** on the page **Production**:

- **Seconds between two lots** and **Lots in the line at most**. If that many are in it, the next one waits outside.
- **Lots in all**. Leave it empty, and the line never stops until you end the run.
- **Lots in a hurry, %**. These go before all others wherever they wait.
- **Number for chance**. With the same number the same lots come, take the same time and meet the same troubles, whichever
  machine they get. Two lots that come to a machine at the same moment may still go in either order.

However fast it goes, no answer is late because of that: the clock waits for whoever has something to do.

## Watch it

The layout **Watch production** in the menu **View** is made for this.

- On the floor each lot is a small box. It waits beside a machine, goes to the next one and lies on it. Below the
  name of a machine is how many wait there and how many are done. Where machines stand close together there is only the
  name and a bar for the work: click a machine, or point at it, to read all of it.
- The panel **Lots** has a row for each of them: where it is, for how long, and how many units are good. Select one and
  you see below where it has been, which material was used, and every unit with its code. If one is bad, it says where
  and why.
- The drawing shows the steps of one lot, and its number stands above. Click the number to stay with this lot,
  and once more to go on to whichever comes next.
- The trace has the lot of each line. It says nothing of Select and Linktest before you switch **HSMS control** on. A
  right click shows only the lines of that one, and **In the trace** in the panel **Lots** does the same.

A lot that you select in one of these places is selected in all of them.

## When a lot is on hold

If the scenario of a step fails, the lot is held there, and the others go on. The panel **Lots** says why. Put it right,
press **Release**, and the lot goes through the same step again. **Release all** does it for all of them.

A machine that could not be made ready takes no lots, and the floor says **down** there. It is asked again as soon as
you release a lot that could go to it.

A machine that loses its link forgets its reports, even if the link is back by itself a moment later. So it is made ready
again before its next lot. Only the lot that was in it then is held.

The machine remembers its reports as long as its link is there. A scenario that makes a machine ready can run a second
time only if it takes the old reports away first: **Define reports** with an empty list does that.

## Good to know

- The trace keeps the last hundred thousand lines and the list the last 2000 lots that are done. So Studio can run all night.
- Everything here can be taken back with Ctrl+Z, and an AI agent can do it as well.
- A line also runs [without a window](build-server.md), and fails there if a lot did not come through.
- For a customer whose events have other numbers, a step that is about the machine of the route keeps the number that
  all have. Studio warns of it, and you can change it at the step for this customer.
