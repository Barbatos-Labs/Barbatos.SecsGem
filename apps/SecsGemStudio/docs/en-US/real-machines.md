# Real machines

Studio can take the place of the HOST and work with a real machine, or take the place of the machine and work
with your real MES. It does so over TCP, and only when a person has allowed it.

> **A command that arrives at a real machine is carried out.** Try the scenario with a cable in memory first.
> Make sure that the machine may be used, and that nobody is working at it.

## Prepare it

1. Choose the link. Tick **Over TCP, to somebody outside Studio**, and write its **Address** and its **Port**.
   They are those of the end that listens. In most factories that is the machine.
2. Choose the end that is real, and tick **It is outside Studio**. Studio plays only the other one.
3. Look at **Device id**, the timers, and who dials: **The host dials, the machine listens** is the usual way.
4. Look at the page **Issues**. A step that the real end would have to do by itself, such as **Trigger
   event**, has [SGS2015](errors.md#sgs2015): pass it over, or remove it.

## Allow it

As soon as the scenario leads out of Studio, there is a switch **Real machines** at the top. Turn it on.
Studio shows every address that would be reached, and asks. Then run the scenario.

It is off again for another address, with another project, and whenever Studio is closed. Turning it off ends
the connection. An AI agent cannot turn it on, and neither can a build server.

## What is different

- A second is a real second: the speed is 1×, whatever the list says.
- **Pause** stops only the steps. The machine goes on.
- The floor says only whether the other end is there. What it thinks is its own.

## If it does not connect

| What you see | What to look at |
| --- | --- |
| [SGS3002](errors.md#sgs3002) | **Real machines** is off |
| [SGS3015](errors.md#sgs3015) | The address, the port, the firewall, and whether the other program is running |
| Connected, and never selected | Somebody else is connected already: a machine takes one HOST at a time |
| S9F1 in the trace | The two ends have another **Device id** |
| Studio is the one that listens | Its address is one of this computer, or 0.0.0.0 for all of them, and Windows has to let others in |
