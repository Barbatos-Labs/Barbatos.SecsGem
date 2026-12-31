# On a build server

`SecsGemStudio.Bridge.exe` lies beside Studio and runs the scenarios of a project without a window. A build
server starts it, and knows from the number at the end whether all is well.

```powershell
.\SecsGemStudio.Bridge.exe run Fab12.sgs --all-customers --report out\junit.xml
```

`Fab12.sgs` is the folder of a project. A package (`.sgspkg`) can stand there as well. On a build server the
`.zip` of Studio is enough: nothing has to be installed.

## What can be said

| Option | What it does |
| --- | --- |
| `--scenario <id>` | Runs this one. It can be there more than once. Without it, all run that no other scenario calls |
| `--customer <id>` | Runs them as this customer has them. It can be there more than once |
| `--all-customers` | Runs them as all have them, and then as each customer has them |
| `--speed <number>` | How many simulated seconds one second is, from 0.1 to 20. Without it, 10 |
| `--timeout <seconds>` | How long one scenario may take, in seconds of this computer. Without it, 300 |
| `--report <file>` | Writes how it went as JUnit XML, which most build servers read |

The id of a scenario is the name of its file without `.json`: `scenarios/lot-start.json` is `lot-start`. It is
the same for a customer.

## What it ends with

| Number | What it says |
| --- | --- |
| 0 | None failed |
| 1 | One failed. The report has its trace, with every message in SML |
| 2 | Nothing was run: a wrong name, a project that cannot be read, or only scenarios that lead out of Studio |

It never reaches a real machine. A scenario that leads to one is passed over, and fails if you ask for it by
name.
