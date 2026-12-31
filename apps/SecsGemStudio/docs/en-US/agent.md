# An AI agent

An AI agent can draw a scenario, run it and read the trace, while you watch it on the window. Studio is an MCP
server for as long as it is open, so any client that knows MCP can work with it.

## Connect one

1. Open Studio and the page **AI agent**, below.
2. Copy the command there. For Claude Code it is needed once:

```
claude mcp add secsgem-studio -- "<folder of Studio>\SecsGemStudio.Bridge.exe"
```

3. Copy the second command as well. It gives Claude Code a skill: a text that shows how to work with Studio,
   with examples that run.

```
robocopy "<folder of Studio>\skills" "<your folder>\.claude\skills" /E
```

It takes nothing away that you have there. Do it once more when you have installed a newer Studio.

Another client is given the same program as its server, and the file `skills\secsgem-studio\SKILL.md` in the
folder of Studio to read. As soon as an agent is there, the page has its name.

## What to ask for

Say what you would say to a colleague, with the numbers that matter:

- “Build a MES and an etcher. Start a lot, and wait until it is done.”
- “What happens if the machine never answers S2F41? Draw it and run it.”
- “For Borealis the command is PP-START and the event is 30021. Make a customer of that.”
- “This scenario fails. Read the trace and tell me why.”

## What you see of it

- Everything an agent asks for has a line on the page **AI agent**.
- What it changes is one step, however much it is, and is lit for some seconds. Ctrl+Z takes it back.
- It does not write over what you have just changed. It is told, and looks again.

## What it may do

**Agents may** has three choices: **do nothing**, **read only**, and **change the project and run it**. Only
you can change it.

Whatever is chosen, an agent cannot reach a real machine, cannot turn on **Real machines**, and cannot stop a
run that you have started. A package goes only where you say when Studio asks you.

## If it does not come in

- Studio has to be open. The program that an agent starts only leads to it.
- One Studio has the door. If two are open, the agent is with the first.
- The agent has to run on this computer, and as the same user. Nothing listens on the network.
