# What the codes mean

What is wrong with a project is on the page **Issues**, with a code. Press the row and you are where it is.
Press the code and you are here.

An error has to be put right before the scenario can run. A warning does not stop it: it says that something
may not be as you mean it. A code stays the same for good and in every language, so it can be looked for and
sent to somebody.

## Changes that Studio did not make

### SGS0001

Somebody else has changed the project since it was last looked at. An agent gets this when you were faster. It
has to read the project again and send its change anew.

### SGS0002

There is one with this identifier already. Take another identifier, or change the one that is there.

### SGS0003

What was to be changed is not in the project. It may have been removed, or its identifier is written wrong.

### SGS0004

A name is 1 to 120 letters in one line. It cannot be empty.

### SGS0005

The two ports carry different things: a white one leads the way, a purple one carries a machine, an orange one
a message, a green one a value. Join two of the same colour.

### SGS0006

This port takes one line only, and has it. Remove that line first. In the window a new line takes its place by
itself.

### SGS0007

This kind of step has no port with that name. Look at the ports of the step in the drawing.

### SGS0008

A line leads from one step to another, and not back to the same one. For a repetition there is **Loop**.

### SGS0009

To find this value, Studio would need the value itself. Take one of the lines out of the circle.

### SGS0010

There is no such kind of step. The page **Steps** has all there are.

### SGS0011

A step stays the kind it is. Remove it and add the one that you want.

### SGS0012

There is nothing left to take back, or to do again.

### SGS0013

Open a project first, or begin a new one.

### SGS0014

An identifier has 1 to 64 small letters, digits and hyphens, such as `lot-start`, with no hyphen at either
end.

### SGS0015

Two variables of a scenario have the same name, so `$name` could mean either. Rename one.

### SGS0016

With this change, two things of the machine would have the same number or name for this customer. Choose a
number that this customer does not use yet.

## Links

### SGS1001

A machine has one link, because HSMS-SS allows one HOST at a time. Remove the others.

### SGS1002

*Warning.* The two ends have another **Device id**, so the machine answers every message with S9F1. Choose the
link and make them the same, unless this is what you want to show.

### SGS1003

Both ends connect, or both wait. One has to connect and the other has to listen. Usually it is **The host
dials, the machine listens**.

### SGS1004

A link has a HOST at one end and a machine at the other. One of its ends is something else, or is not in the
project.

### SGS1005

The timers do not go together. T8 has to be shorter than T3, T3 longer than T6, and Linktest is 0 or longer
than T6. All of them are more than 0.

### SGS1006

The address has to be an IP address such as 192.0.2.10, and the port a number from 1 to 65535.

### SGS1007

One end is outside Studio, and a cable in memory does not lead there. Choose the link and tick **Over TCP, to
somebody outside Studio**.

### SGS1008

Both ends are outside Studio, so nothing is left for it to do. Let it play one of them.

### SGS1009

A device id is a number from 0 to 32767.

### SGS1010

**Delay** is 0 or more, and only for a cable in memory. A real line has the delay that it has.

## Steps of a scenario

### SGS2001

The step names a number or a command that the machine does not have. Choose another in **Details**, or add it
on the page **Machine**.

### SGS2002

*Warning.* The message is not built as the standard has it. If you want to see what a machine says to that,
leave it. Otherwise compare it with the example on the page **Messages**.

### SGS2003

*Warning.* The step waits, and nothing is said for the case that what it waits for never comes. Draw a line
from its port **Timeout**, for example to **Fail** with a reason.

### SGS2004

The project comes from a newer Studio, or somebody has written the step by hand. Update Studio, or remove the
step.

### SGS2005

Choose the machine that the step is about, in **Details**, or join a step **Machine** to its purple port.

### SGS2006

A field has to have something in it. **Details** says what it takes.

### SGS2007

What is in the field does not fit. The sentence says what it takes, such as a number of seconds or one of a
few words.

### SGS2008

A line leads to a step or a port that is not there. It happens when a file was changed by hand. Remove the
line and draw it again.

### SGS2009

*Warning.* No line leads to this step, so it never runs. Join it, or remove it. **Pass this step over** also
stops the warning.

### SGS2010

The scenario runs another one that runs the first one again, for ever. Take one of the steps **Run scenario**
out.

### SGS2011

A field has `$name` in it, and the scenario has no variable with that name. Add it under **Variables** of the
scenario, or correct the name.

### SGS2012

A port on the left of the step has to get something, and nothing is joined to it.

### SGS2013

The scenario or the message that the step names is not in the project. Choose one that is.

### SGS2014

The text is no message in SML. The sentence says where it stops to make sense. Often an angle bracket is
missing, or the number in square brackets is not the number of items.

### SGS2015

The step belongs to an end that is outside Studio, and Studio cannot tell a real machine to do it. Tick **Pass
this step over**, or remove it. The machine does this by itself.

## While a scenario runs

### SGS3001

The other end is real and its clock cannot be made faster. Run it at 1×.

### SGS3002

The scenario leads to a real address and nobody has said yes to it. Turn on **Real machines** after you have
read [what that means](real-machines.md).

### SGS3003

A step **Fail** has ended the scenario. The reason is what somebody wrote into it.

### SGS3004

A step **Assert** has compared two values, and they are not as they should be. The trace shows where the value
came from.

### SGS3005

A step went on at a port that leads nowhere, such as **Refused**. Join it, and say what is to be done then.

### SGS3006

A value was needed before there was one. The step that gives it has not run yet, or has given none. Look at
the order of the steps.

### SGS3007

A field was right as it was written. With what `$name` stood for in this run it is not.

### SGS3008

A message was to go over a link that is not up. Put **Connect** in front, and after the cable was cut once
more.

### SGS3009

Something went wrong that Studio did not expect. Open the folder of the log from the button **?**, and send
the last file together with the project to whoever looks after Studio.

### SGS3010

One scenario runs at a time. Stop the one that runs, or wait for its end.

### SGS3011

The scenario goes round and round and never waits for anything. Put a **Delay** or a step that waits into the
circle.

### SGS3012

The message was no question, or it has been answered already, or it is not the one that has just come.
**Reply** belongs right behind **On message**.

### SGS3013

*Warning.* Something has happened at the machine, and the HOST does not hear of it. The sentence says why.
Mostly the event is not turned on: use **Enable events** or **Enable alarm** before.

### SGS3014

*Warning.* An answer came that is not built as it should be. With a real machine, look at it in the trace and
compare it with the manual of the machine.

### SGS3015

*Warning.* Nobody answered at this address, or whoever did speaks no HSMS. Look at the address, the port, the
firewall, and whether the other program is running. See [Real machines](real-machines.md).

### SGS3016

An event, an alarm or a command by hand happens in a run, and none goes on. Press **Run** first. A run that ends in
the same moment says this too.

### SGS3017

The line runs without a scenario of its own: it takes its lots from the products. Add a product on the page
**Production**, and steps to it.

### SGS3018

*Warning.* A machine goes through a scenario of its own before its first lot, and that one did not hold. The reason
stands right above it in the trace. The lots go to the other machines of the step, if there are some.

### SGS3019

The plan has an end, and some lots never got there. The panel **Lots** says for each of them where it stands and
why. Put it right, and press **Release** there while the line runs, or run it again.

## What a machine has

### SGS4001

Two rows of the machine have the same number or name. Each needs one of its own.

### SGS4002

A report or an event names a variable or an event that the machine does not have. Add it, or take the number
out.

### SGS4003

The value does not go into its format: a text into a number, or 300 into a U1. Change the value or the format.

### SGS4004

In S5F3, alarm 0 means all alarms. Give this one another number.

## Customers

### SGS5001

*Warning.* Something is different for a customer, and what it was different from is gone. **As all have it**,
on the page **Customers**, takes the difference away.

## What the factory makes

### SGS6001

A step needs at least one machine that can do it. Choose one on the page **Production**.

### SGS6002

*Warning.* The product is there, and no step is. The line passes it over, and makes the others.

### SGS6003

A code is what is written on a lot or on a unit. Without `{number:0000}` in it all of them would be the same. Each
0 is a digit, so this one goes from 0001 on.

### SGS6004

The number is too small or too large for what it says. The sentence says from where to where it goes.

### SGS6005

Words in braces such as `{lot.id}`, and the steps about a unit, take what they say from the lot that the machine
has. In this scenario no machine has one, because no route leads here. Put the scenario into a step of a product on
the page **Production**, or write a value instead.

What a machine goes through before its first lot has no lot either. It knows `{step.name}`, `{step.number}`,
`{step.recipe}` and the machine.

### SGS6006

Something in braces looks like a part of a lot, and there is none with this name. These are there:
`{lot.id}`, `{lot.product}`, `{lot.size}`, `{lot.hot}`, `{step.name}`, `{step.number}`, `{step.recipe}`,
`{step.seconds}`, `{step.good}`, `{step.bad}`, `{step.material}`, `{unit.code}`, `{unit.number}`,
`{unit.good}`, `{machine.name}` and `{machine.id}`.

### SGS6007

*Warning.* Several machines go through this scenario, and a step in it is about one of them by name. It would talk to
that one also when the lot is at another. Select the step and choose **The machine of the route** in **Details**. A
machine that is no part of the route, such as one that measures for all of them, can be there by name.
