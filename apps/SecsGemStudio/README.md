# SecsGemStudio

<img src="packaging/branding/logo.svg" width="96" alt="The logo of SecsGemStudio">

A Windows application that shows how a host and its machines talk SECS/GEM: the factory from above, the
messages on their links, and a graph that says what happens when. It runs the real protocol, because it is
built on the projects under [`src/`](../../src) and not on their packages, so nothing has to be released
first.

Whoever uses it reads the manual, [in English](docs/en-US/index.md) or [in Vietnamese](docs/vi-VN/index.md),
which F1 opens in Studio. This page is for whoever changes it. [`DESIGN.md`](DESIGN.md) is the design, in
Vietnamese: the layers, the data, the scene, the graph, the agent and the plan in phases.

There is a window, in English and Vietnamese, where a scenario is drawn, run and read, the factory from above
with its messages on their way, and a way in for an AI agent. A project that says what it makes runs as a
line, with lot after lot from machine to machine, up to a thousand times as fast as a clock. A project can
have customers, each with what is different for them, and a scenario works with a real machine over TCP when a
person allows it. Three short lessons and three factories each have a guide that goes along, and there are an
installer, a manual and a skill for agents. The code under `spikes/` is what phase 0 tried before, and is
thrown away when nothing needs it any more.

On Windows, with the .NET 10 SDK:

```
dotnet run --project apps/SecsGemStudio/src/App -c Release
```

"Your first lot" on the first page and then F5 is the shortest way to see it work.

```
dotnet build apps/SecsGemStudio/SecsGemStudio.slnx
dotnet test apps/SecsGemStudio/SecsGemStudio.slnx
```

It compiles on Linux as well, and a window runs on Windows only. Nothing under `apps/` is packed: see
[`apps/Directory.Build.props`](../Directory.Build.props). It is in `Barbatos.SecsGem.slnx` as well, in the folder
`apps`; this solution is for whoever wants Studio alone. [A workflow](../../.github/workflows/secsgemstudio.yml)
does what only an application needs.

## Giving it to somebody

```
pwsh apps/SecsGemStudio/eng/Build-Installer.ps1
```

makes three files in `artifacts/setup`:

| File | |
| --- | --- |
| `secsgemstudio-v<version>-setup.exe` | Installs it, in English or Vietnamese. Studio then speaks the language that was chosen |
| `secsgemstudio-v<version>-portable.zip` | The same program in a folder, for a computer where nothing may be installed |
| `SHA256SUMS.txt` | How to tell that a copy is the one that was made |

The .zip is made anywhere. **The installer needs two things**: Windows, and access to the private feed of
Barbatos Labs, where `barbatos-pack` is, the packaging engine. That is a classic token of GitHub that may read
packages (`read:packages`), in one of two places:

- your own NuGet settings, once for a computer: `dotnet nuget add source` with that feed, your name and the
  token, and `barbatos-internal` as the name of the source. If you have it for another application, it is there.
- `BARBATOS_PACKAGES_TOKEN` in the environment. In the workflow it is a secret of this repository with that name.

Without either there is the .zip alone, and the script says why. Whoever only builds Studio is never asked.

| | |
| --- | --- |
| [`packaging`](packaging) | What goes into the installer, as in every application of Barbatos Labs, and nothing that runs |
| [`packaging/Barbatos.SecsGemStudio.json`](packaging/Barbatos.SecsGemStudio.json) | What the installer is and does |
| [`packaging/identity.lock.json`](packaging/identity.lock.json) | Who Studio is. `validate` writes it, and it belongs into the commit |
| [`eng`](eng) | The scripts: one makes the files, one tries them, one tries an update |
| [`release-notes`](release-notes) | What is new in each version, in both languages |
| [`.config/dotnet-tools.json`](.config/dotnet-tools.json) | The version of the engine |
| [`nuget.config`](nuget.config) | Where the engine comes from |

The version of Studio is in the first file and in [`Directory.Build.props`](Directory.Build.props), and a test
compares them. To see what the engine says of the file, from this folder:

```
dotnet tool restore
dotnet tool run barbatos-pack validate --profile packaging/Barbatos.SecsGemStudio.json
```

- **Nothing is needed beforehand.** .NET is in both. Windows 10 1809 or later, 64 bits.
- **No administrator.** It is installed for whoever installs it, in `%LOCALAPPDATA%\Programs\Barbatos
  Labs\SecsGemStudio`. For everybody on a computer, and then an administrator is needed: `setup.exe
  /ALLUSERS`. Without a question, for many computers: `/VERYSILENT /LANG=vietnamese`.
- **Windows warns of it**, because neither file is signed: "Windows protected your PC", and "Run anyway" is
  behind "More info". With a certificate it is `Signing` in the same file.
- **A newer one goes over the older one.** A Studio that is open is closed for it, and one with work that is
  not saved asks first.
- **What is removed is the program, its logs and what it has fetched.** The projects stay where they are, and so do the settings,
  in `%LOCALAPPDATA%\Barbatos Labs\{6B0C7C5E-4E0B-4B59-9C53-1F5D0E7A2B94}`. That name stays for good: Windows
  knows by it that a newer one is the same program.

[The workflow](../../.github/workflows/secsgemstudio.yml) makes them on every push, installs, uses and removes
them with [`Test-Installer.ps1`](eng/Test-Installer.ps1), and keeps them for two weeks as the artifact `setup`.

### A version of its own

Studio is released apart from the packages, with a tag that begins with `app-v`:

1. Write what is new in `release-notes/<version>.md`, in English below `<!-- en-US -->` and in Vietnamese below
   `<!-- vi-VN -->`. A test compares the two, and says so when the version has no such file.
2. Set the version in [`Directory.Build.props`](Directory.Build.props) and in the file of the installer.
3. Publish a GitHub Release with the tag `app-v<version>`. Left empty, it gets the notes of step 1.

[A workflow](../../.github/workflows/secsgemstudio-release.yml) makes the files then, tries them and puts them on
that release, which takes about ten minutes. Started by hand it is a rehearsal and puts nothing anywhere. The
workflow that pushes the packages runs for tags that begin with `v` only.

**A Studio that is installed finds it by itself**, within a day: a green dot beside the version at the top right,
the notes behind it, and a button that fetches, compares, installs and opens again. To try that without a
release there is [`Test-Update.ps1`](eng/Test-Update.ps1), for a computer that may be changed. It sets
`SECSGEMSTUDIO_RELEASES` to a list on that computer. An address anywhere else is not taken.

The compiler of the installer is [Inno Setup](https://jrsoftware.org/isinfo.php). Its license allows any use,
and its author asks companies that use it commercially to buy a license.

A package that Studio has not used before has to be in
[`THIRD-PARTY-NOTICES.txt`](THIRD-PARTY-NOTICES.txt), or `Build-Installer.ps1` stops and says which one is
missing.

## The logo

A cable between a host and a machine, in the shape of an S, with a message on its way. It is in
[`packaging/branding`](packaging/branding):

| Drawing | What is made of it |
| --- | --- |
| `logo.svg` | `barbatos.ico` from 48 pixels up, and `barbatos-small.bmp`, the corner of the installer |
| `logo-32.svg`, `logo-16.svg` | The same at 32, 24 and 20 pixels, and at 16, with what cannot be seen there left out |
| `side.svg` | `barbatos-wizard.bmp`, the side of the installer |

What is made of them is called as the engine looks for it.

Windows has no cursor for a hand that takes hold of something. `python3 eng/make-hands.py` draws the open and the
closed one, in three sizes, into `src/Presentation.Graph/Hands`.

## The manual

It is Markdown in [`docs`](docs), a folder for each language with the same pages in both. A build of `App`
makes pages for a browser out of it, in `docs` beside the program: no script, and nothing from the network. F1
opens it, and in the list of issues the code of each opens what it means and what to do.

The pictures are of Studio on Windows. The self-check makes them with the others, so a run of the workflow has
them in its artifact `studio`, in `<language>/manual`. When the window has changed, unpack it, and

```
python3 eng/make-pictures.py <the unpacked artifact>
```

puts them into `docs/<language>` with 256 colours each. It needs Pillow.

A page is a file there and a name in `ManualPages.Order`. What is **bold** is a word of the window, as it is
written there. To see the pages without Studio:

```
dotnet run --project apps/SecsGemStudio/src/Manual -- apps/SecsGemStudio/docs artifacts/manual
```

## What there is

| Project | What is in it |
| --- | --- |
| [`Domain`](src/Domain) | A project as records that never change: endpoints, links, what a machine has, scenarios. The kinds of node, and the validator |
| [`Application.Abstractions`](src/Application.Abstractions) | The changes there are, `IProjectCommandBus`, `IProjectSession`, `IProjectStore`, `IRunControl` |
| [`Application`](src/Application) | The one way a project is changed: all of a batch or nothing, and one step to take it back. Starts what is open |
| [`Persistence`](src/Persistence) | A project as a folder of text files, and as one file for somebody else |
| [`Simulation.Abstractions`](src/Simulation.Abstractions) | A run, its trace, and what a kit of nodes has to be |
| [`Simulation`](src/Simulation) | Goes through a graph on a clock of its own. Knows the nodes that lead the way, and no SECS |
| [`SecsGem`](src/SecsGem) | The hosts and machines, the cable between them, and the nodes that make them talk |
| [`Mcp.Abstractions`](src/Mcp.Abstractions) | What the window has to know of the agents: who is there, what they may do, what they did |
| [`Mcp`](src/Mcp) | An MCP server inside Studio, on a named pipe, and its tools |
| [`Mcp.Bridge`](src/Mcp.Bridge) | The program without a window. An MCP client starts it, and it carries bytes between stdio and the pipe. A build server starts it with `run`, and it runs scenarios |
| [`Presentation.Abstractions`](src/Presentation.Abstractions) | What is selected, the texts, the thread of the window, its dialogs and settings |
| [`Presentation`](src/Presentation) | Everything that is on the screen, without the screen, and all texts in both languages. No WPF, so its tests run anywhere |
| [`Presentation.Graph`](src/Presentation.Graph) | The canvas, the list of steps and the inspector, in WPF with Nodify, and how Studio looks |
| [`Presentation.Docking`](src/Presentation.Docking) | The panels: beside one another, at an edge, or in windows of their own, with AvalonDock. Where they are is an `Arrangement`, and that is in `Presentation` |
| [`Updates`](src/Updates) | Which versions of Studio there are on GitHub, and the installer of a newer one, compared with what was published. No other project asks anybody outside for anything |
| [`Presentation.TopDown`](src/Presentation.TopDown) | The factory from above, in one `Viewport3D`. Where everything is, and what is on its way, is in `Presentation` |
| [`App`](src/App) | The window, its tables, its questions, and what puts it all together |
| [`Manual`](src/Manual) | What the build of `App` starts to make the pages of the manual. It is not in Studio, only its pages are |

Which may refer to which is a table in [`ArchitectureTests.cs`](tests/IntegrationTests/ArchitectureTests.cs).
A new project needs a row there.

- **Everything that changes a project is a `ProjectEdit`** and goes through `IProjectCommandBus.Apply`, from
  the window as from an agent. A new kind of change is a record in `ProjectEdit.cs` and a line in
  `ProjectEditor.cs`.
- **What is refused and what is only reported are two things.** A change that would leave the project pointing
  at nothing is refused. What cannot run yet is an issue of the validator, because somebody in the middle of
  the work passes through it. Both have a code, in `IssueKinds.cs`, that stays for good.
- **A kind of node is a row in `StandardNodes.cs`.** Its key and the names of its ports and fields are in the
  files of whoever has used it.
- **What a node does is in a kit**, an `INodeKit`: the nodes of the flow in `Simulation`, those of the
  protocol in `SecsGem`. A test holds that somebody does the work of every row of `StandardNodes.cs`.
- **What goes wrong on purpose is done to the wire**, in `Links/Wire.cs`: a `fault.*` node says what is to
  happen to which message, and it happens when that message is sent. The two ends are the library as it is,
  and know nothing.
- **An end that is outside Studio is not made.** A link over TCP has one end here, or both, and nothing knows
  the other but `Links/SocketCable.cs`, which writes down what arrives from there. A step that such an end
  would have to do is an error before anything runs.
- **A run has a copy of the project and a clock of its own.** What is changed meanwhile is not in it, and
  every timer of the protocol goes by that clock: paused, step by step, or up to 20 times as fast.
- **A run pauses before a node, and never in one.** Every node goes through `Simulation/RunGate.cs`, those that
  listen too, so breakpoints, single steps and "run to here" are one rule. Breakpoints are the user's
  (`IBreakpoints`): no file has them, and there is nothing to undo.
- **A customer is what is different for them**, in `Domain/Customers`, and no copy.
  `ProjectState.For(customer)` is an ordinary project with it in place, and everything reads that one. A
  change with `EditRequest.Customer` is written against it: what can be one customer's own stays with them,
  and the rest is for all.
- **What an engine says is a code and its arguments.** The sentence is the window's, in its language.
- **A text on the screen is a key** in `src/Presentation/Locales`, in both languages. A test finds a key that
  is missing in one of them, or that the code and the XAML ask for and no file has.
- **A view has no logic.** What it shows and does is a view model in `Presentation`. The code behind a view is
  for what only WPF knows: a drag, a key, the place that is in sight.
- **What a right click offers is made in `Presentation/Menus`**, a list of lines with what each does, and
  `Menu.Source` in the XAML says who makes it. The look is one for all, and a test chooses a line by its words.
- **Nothing is asked with a message box of Windows.** `Views/AskWindow` asks, in the language and the looks of
  Studio. A button says what it does and never "Yes", the last one changes nothing and is what Esc gives, and
  what cannot be taken back is never what Enter gives.
- **A guide is a row in `Guides/StudioGuides.cs`** and two texts for each of its steps. A step that has
  something to do sees that it was done, from the project, the run and what is selected. `GuideTests` does
  what each guide says, in both languages, so one that no longer fits the window or its sample fails there. A
  word in `**bold**` has to be a word of the window.
- **The manual is held against Studio.** `ManualTests` does what the page "Draw your own scenario" says,
  compares the messages, the keys and the codes with those that there are, and wants both languages to have
  the same headings, tables and numbers. A new code needs its entry in `docs/*/errors.md`, and a new word on a
  button is a new word there.
- **An agent writes what the files have**, and the records of both are in `src/Shared/Shapes`. A tool takes a
  record and says what it takes from the same one, so the two cannot drift apart. What is refused says why, in
  a text for the agent.
- **The files are a format of their own**, in `src/Shared/Shapes/Shapes.cs`.
  `tests/Persistence.UnitTests/Fixtures/schema-1.sgs` is schema 1 for good, and `schema-2.sgs` is what is written
  now: when one of them can no longer be read, the change is wrong and not the fixture. Schema 2 added notes, and
  the colour of a frame and whether it is folded. A project of schema 1 opens, and is of schema 2 when it is saved.

A project on the disk:

```
Fab12.sgs/
  project.json             the schema, who is there and what joins them
  equipment/etch-01.json   what a machine has
  scenarios/lot-start.json
  customers/borealis.json  only what is different for them
  messages/s1f1.sml
  layout.json              where things are, on the floor and on the canvas
```

A file is written only when what it says has changed, so a commit shows what somebody did. What somebody else
changed in the folder since it was read is not written over: saving says which files, and goes on only when it
is told to.

## Running a scenario

```csharp
var services = new ServiceCollection().AddLogging().AddStudioRunning().AddSimulation().AddStudioSecsGem();
await using var provider = services.BuildServiceProvider();

// ... open or make a project through IProjectSession and IProjectCommandBus ...

var start = provider.GetRequiredService<IRunControl>().Start(new Id<Scenario>("lot-start"), speed: 20);

if (start.Run is { } run)
{
    var result = await run.Completion;          // Passed, Failed with an issue, Completed, Stopped
    var trace = run.Trace.Read();               // every node, frame, state and line, numbered and timed
}
```

`Start(..., customer: new("borealis"))` runs the same scenario as that customer has it.

What does not run says why, in `start.Refusals`: a project with an error in that scenario, a run that is still
going on, or a link that leads out of Studio.

A link over TCP is one that does, and it needs somebody's word: `IOutsideAccess.Allowed` has the places that a
person has said yes to. It is empty at first, is kept nowhere, is emptied when another project is opened, and
what is out there stops when its place is taken away. Such a run goes by a real clock, so its speed is 1, and
it goes on while the scenario is paused. `RunControlTests` has one that works with the [sample
machine](../../samples/Barbatos.SecsGem.Samples.Equipment) of the libraries.

## Without a window

```
dotnet run --project apps/SecsGemStudio/src/Mcp.Bridge -c Release -- run Fab12.sgs --all-customers --report out/junit.xml
```

It runs every scenario that no other one calls, as all have it and then as each customer has it, on Windows
and on Linux. `--scenario` and `--customer` choose, `--speed` is 10 and `--timeout` 300 seconds for each if
nothing else is said. `--help` has all of it. It ends with 0 if none failed, with 1 if one did, and with 2 if
nothing was run: a wrong name, a project that cannot be read, or only scenarios that lead out of Studio.

The report is JUnit XML, which Jenkins, GitLab and Azure DevOps read. A scenario that failed has its trace in
it, with the messages in SML, so nobody has to run it again to see why.

It never reaches a real machine, because nobody is there to say that it may. A scenario over TCP is skipped,
and fails if somebody asks for it by name.

## The window

| Where | What |
| --- | --- |
| Left | The project, the kinds of steps, and the 514 messages of the standards with an example of each in SML |
| Middle, above | The factory from above: the lamps say how each machine is, and the messages go along their links |
| Middle, below | The scenario, or what the machine has: its variables, constants, events, reports, alarms and commands |
| Right | What is selected, and all of its fields |
| Below | The trace, a line for each message with its SML beside it, what is wrong with the project, what is different for a customer, and the AI agent |

| Key | |
| --- | --- |
| Ctrl+K | Find or do anything: a step, an event by its number, a message, a machine, or a command |
| ? | All keys on one sheet, and what the mouse does |
| F5, F6, F10, Shift+F5 | Run, pause or go on, one step, stop |
| Ctrl+F10, F9 | Run to the selected step; a breakpoint at the selected steps, or none |
| Space on the canvas, or a line let go there | Search for a step, by its name or its message |
| Ctrl+F, F3 | Find in the drawing, by what its steps hold as well; the next place |
| The arrows, with Ctrl | Move what is selected; go to the step beside it |
| Shift+drag, Alt+drag | Push what is beyond aside, or close it up; cut the lines that are crossed |
| Ctrl+Tab | The next scenario |
| F | Show the whole scenario, or on the floor what is selected |
| Home, the wheel, the arrows on the floor | Show all of it, nearer or farther, move over it |
| Delete, Ctrl+A, C, V, Z, Y | As everywhere. Every change can be taken back, and the button says what it would be |
| N | A note where the mouse is. Over a step it is about that step, and goes where the step goes |
| Ctrl+G, Ctrl+Shift+G | A frame around the selected steps, and none |
| Ctrl+D | Another one of what is selected: steps, notes, a frame, or a scenario or a machine in the list |
| F2 | Write on the selected note, or a new title for the selected frame, or a new name for the row |

What a list shows can be dragged onto the drawing: a kind of step, a message, an event or a command of a machine, a
line of the trace, a link. Words beside the pointer say what it becomes there: a step behind the one under it, in a
line, at a port, or a value in a field. A lot can be drawn that way and no other, and a test does it.

A right click opens a menu wherever there is something to do, and Shift+F10 does so without the mouse. While a
scenario runs, the menus of machines, links and steps do something by hand: an event, an alarm, a command, a cable
that is cut. The trace says that it was by hand.

A run pauses where somebody wants to look: Ctrl+F10 goes to the selected step once, F9 puts a breakpoint there for
every run. The canvas goes along, into another scenario too, and comes back when the run is over.

A note is dropped on a step to be about it, and dragged at its corner to be larger. A frame is taken by its title
or its line, and everything in it goes along; a step that is dropped in it belongs to it. The arrow beside the title
folds it up: only a card is left, which says how many steps are in there and what they do, and the lines end at its
sides. The colours to choose from are beside whatever is selected.

On the floor the left button selects, and moves a machine; twice flies to it. With the middle button, or with
the left one beside everything, the floor itself is moved, and the right one tilts it. A message can be
selected too, and then its line in the trace and the step that sent it are.

What the floor shows is a replay of the trace, and never the run itself: each message takes its 600 ms,
however fast it was. Where many wait they hurry, and where very many do they become one with a number on it.
The button with the arrow shows the whole run once more, one after the other.

What goes wrong on purpose is seen there too: a red mark on the link where a message was held back, stopped or
spoiled, or where the cable was cut, for as long as it takes to read it.

A step that has something wrong says so on the canvas, and a line that does not go where it is held says why
before it is let go. Warnings and errors of Studio itself are in `%LOCALAPPDATA%\SecsGemStudio\logs`. What
went over a link is not: that is in the trace.

`SecsGemStudio.exe --self-check <folder>` opens the samples, runs them, writes a picture of each page and ends
with 0 when every scenario passed and nothing went wrong. The workflow does it in both languages on Windows.

`SecsGemStudio.exe <project>` opens a folder of a project, its `project.json` or a `.sgspkg`, which is what a
double click on a package does where Studio was installed.

`SecsGemStudio.exe --measure <folder>` runs a factory with 50 machines and writes to `floor.md` how many
pictures a second this computer draws of it. It takes half a minute, with the window in front.

### Samples and guides

| Sample | What it is for |
| --- | --- |
| Your first lot | A host starts three lots, one after the other, and the machine says of each that it is done. The guide goes from the first run to a message of its own, a refusal and a customer |
| Two machines, one lot | Two links at once. An alarm comes in the middle, and the host decides what becomes of the lot |
| When the link fails | Nothing answers, a message is spoiled, the cable is cut: what a host sees of each, and what it should do |
| Factory: Chip packaging | Eleven machines, two products and nine steps from back grinding to final test. Every chip has a code and ends up in a bin. The guide follows a lot, pulls out a cable and looks for the bottleneck |
| Factory: A corner of a wafer fab | Two layers over the same eight machines, and a scanner that everybody waits for. A measurement holds one lot, and somebody decides |
| Factory: A board line | Seven machines that place and solder parts. From a bad reel to the boards that have its parts, and a shift in about a minute |

The factories are made of GEM messages alone and are short versions, and their guides say so. `FactoryParts` has
what they share: a scenario that makes a machine ready and one that a lot goes through, both for the machine of the
route. Seed and rhythm are chosen so that what a guide speaks of happens soon: a lot that is held, a wire that breaks, a
queue. `FactorySampleTests` runs each of them and fails when it does not any more.

A sample is a project like any other, and nothing in it is saved until somebody does. Its guide is a card
below the project. It says what to do, "Show me" selects what it speaks of, and it notices when it is done. It
never does the work and never holds anybody up: "Continue" goes on in any case. Closed, it comes back from the
button with the question mark, which also has the keys, the version and the folder of the logs.

### Customers

The list on the bar says as whom the project is shown. As a customer, everything that is changed goes where it
belongs: ids and names of commands, the timers and addresses of links, the fields of steps and whether a step
is passed over are theirs alone, and all the rest is for everybody. A line above the canvas says so for as
long as it is like that, what is theirs has a pink mark on the canvas and in the inspector, and one button
makes it as all have it.

The page "Customers" has all of it in a table, with what everybody else has beside it. The sample has two, and
the same scenario passes for both. "Export" writes one file, `.sgspkg`, with the project as it is shown and no
other customer in it, not even by name. Opening one gives a new project that is not saved anywhere yet.

### Real machines

A link is over TCP when the inspector says so, with an address and a port, and an end of it is outside when
the inspector of that host or machine says so. The floor says of it whether it is there, and no more: what it
thinks is its own.

Such a scenario does not start before "Real machines" on the bar is on. It asks first, with every address that
would be reached, and is on for those alone: another address in the project, or another project, is a new
question. It is off whenever Studio starts, and turning it off stops what is out there.

## An agent

Studio is an MCP server for as long as it is open. The page "AI agent" has the command that tells Claude Code
of it, once:

```
claude mcp add secsgem-studio -- "<folder of Studio>\SecsGemStudio.Bridge.exe"
```

Another client is given the same program. Then "build a MES and an etcher, start a lot and wait until it is
done" is something to ask for.

The skill [`secsgem-studio`](../../.claude/skills/secsgem-studio/SKILL.md) comes with the connection, so nobody
fetches or copies it. It is a part of `Mcp`, and the server lists it with the
[skills extension of MCP](https://modelcontextprotocol.io/extensions/skills/overview), by way of
`ModelContextProtocol.Extensions.Skills`. Claude Code takes it from there from version 2.1.331 on. For another client
it is a resource, and the server's instructions name it. The same files are in the folder `skills` beside the program,
for a client that takes skills from a folder only.

An agent finds its way with the tools alone. The skill has what they cannot say:
a lot from an empty project to `passed`, what a failure looks like in the trace and where it mostly comes
from, and what is for the user to do. Its examples are one session, and `SkillTests` sends them to a Studio:
when a tool, a kind of step or an answer changes, change them too.

| Tool | |
| --- | --- |
| `project_get`, `equipment_get`, `scenario_get`, `customer_get` | What is open |
| `node_catalog`, `message_search` | The kinds of steps, and the messages of the standards |
| `project_validate` | What is wrong, with a code for each |
| `project_apply_edits` | A batch of changes, all or none. `dryRun` only says what would come of it |
| `run_start`, `run_wait`, `run_stop` | A run, one at a time. It cannot stop one that a person started |
| `run_breakpoints`, `run_pause`, `run_continue` | Has a run pause before a node, and go on: to its end, to a node, or for one node. The breakpoints are those that the user sees. Only a person has a run pause that reaches a real system |
| `run_do` | An event, an alarm, a command or a cut cable at once, in whichever run goes on. The project stays as it is |
| `trace_query` | What went over the links, in parts, with the SML if it is asked for |
| `customer_export` | Asks you where a package is to go, and writes it there. Nothing without your answer |

- **A batch is one step**, with the name of the agent on it, and Ctrl+Z takes it back. The steps it touched
  are lit for four seconds.
- **It does not overwrite what somebody has just changed**: a batch for an older revision is refused.
- **Only a person says what the agents may do**: nothing, read, or change and run. It is kept.
- **It cannot make a link that leaves Studio, or start a scenario that uses one.** An order that goes to a
  real machine by mistake is an accident. It can read the trace of one that a person started.
- Nothing listens on the network. The pipe can be opened by the same user of the same computer only, and by
  one Studio: a second one has no agents until the first is closed.

## Phase 0

| | Question | Project | Answer |
| --- | --- | --- | --- |
| 1 | Do a host and its machines run in one process, each session in a container of its own, and find each other again after the cable was pulled? | `Cable` | Yes |
| 2 | Does a trace taken at the cable know which node sent a frame, and which request a reply answers? | `Cable` | Yes |
| 3 | Does `Viewport3D` carry 50 machines and 128 messages at 60 FPS, with 8 ms of the window's thread? | `Desktop` | The thread, yes. The frame rate has to be measured on an office machine |
| 4 | Does an agent reach a server inside the running application? | `Mcp`, `Mcp.Bridge`, `Mcp.Check` | Yes |
| 5 | Does Nodify carry 200 nodes with typed ports? | `Desktop` | Yes |

```
dotnet run --project apps/SecsGemStudio/spikes/Cable
dotnet run --project apps/SecsGemStudio/spikes/Mcp.Check
```

Each ends with `OK`. `Cable` takes `--machines`, `--branches` and `--speed`; with `--wrong-node` it has to
fail.

### Measuring the window

On Windows, with the window left in front for about 45 seconds:

```
dotnet run --project apps/SecsGemStudio/spikes/Desktop -c Release -- --measure --out .
```

It writes `phase0-report.md` and two pictures. Question 3 is answered when the first two rows show 60 FPS on
render tier 2. Without `--measure` it is a window to try by hand: the wheel zooms, the middle button pans, a
double click goes to a machine, and a connection is drawn from port to port.

What the build machine says, which has four processors and no graphics card:

| What | FPS | Thread busy, median | Thread busy, 95 of 100 |
| --- | --- | --- | --- |
| Scene, 50 machines, 128 packets | 48.2 | 0.22 ms | 0.28 ms |
| The same, and the camera moving | 52.1 | 0.33 ms | 0.45 ms |
| Graph, 200 nodes, moving over it at zoom 0.8 | 42.1 | 0.60 ms | 0.89 ms |
| Graph, zooming in and out | 40.3 | 0.66 ms | 1.00 ms |
| Graph, 25 nodes moving with their connections | 33.1 | 1.96 ms | 2.58 ms |
| Scene, while an agent asks | 47.9 | 0.20 ms | 0.24 ms |

The thread is far from its 8 ms, so what holds the frames back there is outside it. The missing graphics card
is the likely reason, and an office machine will tell.

## What it found

**The protocol**

- `HsmsConnection` writes one frame and flushes it, on the flow of whoever sends. A tap in the transport's
  `PipeWriter` therefore sees whole frames, and an `AsyncLocal` says which node is running.
- Replies are matched by system bytes, by cable **and by direction**. This library begins at a random number,
  so two ends of it practically never use the same one, and a test between them does not notice a match
  without the direction. Two ends that both count from one collide at once.
- One clock for all containers, up to 200 times as fast. At 500 the links break: T6 is ten milliseconds then.
- `MessageHeader` could not be compared or hashed, so a record with a header in it threw. It can since chapter
  178.

**The window**

- Its own projection agrees with WPF's to the thousandth of a pixel, so labels and picking need no 3D hit
  test. Picking tests the box around each machine rather than the floor, because a machine has a height.
- On a screen smaller than the window, WPF centres the size that was asked for and leaves a part of the window
  beside the screen. The window here is fitted to the work area by hand.
- `Barbatos.Wpf.Core` hosts the window, and starts no hosted service. The MCP server is started by hand.
- Opening 200 nodes takes about a second there, once. A large scenario wants a sign that it is loading.

**Nodify 7.3**

- `ConnectionCompletedCommand` is documented to pass a `Tuple` and passes a `ValueTuple`. A handler that
  matches the first does nothing, and says nothing.
- By default the first click into the editor moves the view to the first node, and the line that was being
  drawn ends somewhere else. `AutoFocusFirstElement` and `AutoPanOnNodeFocus` are off here.

**The agent**

- `ModelContextProtocol.Core` 2.4.1, which `Barbatos.Wpf.Core` brings, has the server as well. A server for
  each connection, on a pipe that only its own user can open.
- The bridge knows nothing of the protocol. Without the application it says so on stderr and ends, and stdout
  stays clean.
- Claude Code listed the tool and called it through the bridge.
