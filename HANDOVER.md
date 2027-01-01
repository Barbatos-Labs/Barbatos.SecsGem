# Handover

Where this repository stands, and what is unfinished. Brought up to date by chapter 231. **Read
[`CLAUDE.md`](CLAUDE.md) first** - it is the working agreement. Every chapter's own account is in
[`CHAPTERS.md`](CHAPTERS.md); earlier versions of this file argued from a catalogue that has been
replaced, and are in the history if one is ever wanted.

## The state

| | |
| --- | --- |
| Packages | 28 shipping, one folder each under `src/`, version 0.1.0 and untagged |
| Test projects | 25 under `tests/`, green on net8.0, net9.0 and net10.0 |
| Platforms | Linux and Windows; CI runs both |
| Package smoke test | `build/package-smoke/verify-packages.ps1`, on all three runtimes |
| Samples | both modes run and print `OK` |

## What is being done, and in which order

Chapter 117 replaced the catalogue. The old source was one web page, and it was wrong about most of
the streams above 12 and parts of 2, 3, 6 and 7. The owner agreed to rewrite what was built on it,
public API included. Chapter 127 found a source that prints nearly every body and the refusal codes
of streams 3, 15, 18 and 21, so the packages still to do have two witnesses. In order:

1. **`Gem`** is done, in chapters 118 to 124. `GemAgainstTheCatalogueTests` drives everything both
   ends send, reads it off the wire through `tests/Shared/CatalogueWitness.cs`, and nothing differs
   from its row.

   S6F25 (a recipe changed) is in `Recipes`, and S7F37 to F44 (large programs as data sets) in
   `DataSets`. Stream 17, with S6F27 to F30, is served since chapter 139: data reports one at a
   time and traces of them. What it does is SEMI E53's, which no public source prints, so the README
   lists what is this library's own reading. The catalogue lets either end
   send S7F1, F3, F5, F7, F9, F23, F25, F33 and F35, and since chapter 142 either does:
   `GemEquipment.HostProcessPrograms` asks and `AddGemHostProcessPrograms` and its two neighbours
   answer. One class asks for both ends and one answers for both, in `Internal`.
2. **`WaferMap`** is done, in chapter 125, and `WaferMapAgainstTheCatalogueTests` holds it there.
   Its nesting was right all along, so the witness alone would have passed it: the wrong part was
   what the fields and codes mean. Read each item's text and code table as well as the body.
3. **`ProcessJobs` and `ControlJobs`** (stream 16) are done, in chapter 126. S16F13 and F14 are not
   served: no source prints their bodies. `ServiceError` in `Objects` and
   `src/Shared/ServiceReplyItems.cs` are the `ACKA`, `ERRCODE` and `ERRTEXT` that streams 3, 14, 15
   and 17 use as well.
4. **`Carriers`** (stream 3 from F17) is done, in chapter 128. S3F21 to F24, port groups, are not
   served: their bodies are printed twice and no source says what `PGRPACTION` may be or do. S3F33
   to F36 are another standard's.
5. **`Material`** (stream 3 to F16, and stream 4) is done, in chapter 129. S4F27 has an eleventh
   entry that no source names; the package sends an empty text and lets the application put
   something else there.
6. **`Objects`** (stream 14, S1F19, S2F49) is done, in chapter 131, and
   `ObjectsAgainstTheCatalogueTests` holds it there. `ObjectServices` settles what is the same for
   every provider; a provider answers small questions, and `tests/Shared/ObjectProbe.cs` asks them
   in the tests of the five that bring one.
7. **The attributes of those five providers** come from two manuals that agree on nearly all of it:
   the Mitsubishi one named below, and Tektronix KIGEM-901-01 Rev. B,
   https://download.tek.com/manual/KIGEM-901-01B_Sep_2019.pdf. `Substrates`, `ControlJobs`,
   `ProcessJobs` and `Carriers` are done, in chapter 132, and `PerformanceTracking` with
   `PerformanceFlow` in chapter 133. The bridge between a control job and its process jobs is in
   `MaterialFlow` since chapter 141, with E94's transition table and S16F27's `Action` from the same
   two manuals.
8. **`ControlPrograms` and `Subsystems`** (streams 8 and 18) are done, in chapters 134 and 135.
   Stream 18 is a carrier ID reader's (SEMI E99); what its fields hold comes from one manual, Omron
   Z218,
   https://files.omron.eu/downloads/latest/manual/en/z218_v640-ham12_v640-hs62_cirdw_system_users_manual_en.pdf.
   No source found explains `CONDITION` in S18F16.
9. **`ItemTransfer`** (stream 21) is done, in chapter 136. What its fields mean comes from
   secsgem.net and from Hume's message reference, https://www.hume.com/secs/items; only Hume has
   S21F19, S21F20 and the two values of `ITEMINDEX` that end a transfer.
10. **`DataSets`** (stream 13, with S7F37 to F44) is done, in chapter 137. `src/Shared` has the
   chunked bytes that it and `ItemTransfer` keep their contents in. What its codes and lengths mean
   comes from secsgem.net and from Hume's message reference; its README lists what neither says.
11. **`Recipes`** (stream 15, with S6F25) is done, in chapter 138. What its services mean is in SEMI
   E42, and no public source prints it, so the package has a store for a machine and only an
   interface for an end with recipe namespaces. S15F37 to F48 are not served.
12. **Stream 19** is served since chapter 140, in the new `ProcessDefinitions`. Two sources print its
   bodies and say what each service does; SEMI E139.1, which has what is inside a container, is
   public nowhere, so the application brings that through `IPdeLibrary` and `IPdeExecutor`.
   **Stream 20 is not served.** It is SEMI E170's, and both sources print names, formats and codes
   and neither says what an operation, an operator session (`SRO`) or a recipe space is, when one
   may be made, or what a recipe's states are. With that standard at hand it can be decided again.

That is the end of what chapter 117 set out to do.

**E30's control state is done**, with chapters 144 and 145: what an off-line machine answers and
sends (`HsmsConnection.PrimaryGate`, set by `GemEquipment`), a control state that does not follow
the link, its three events, and the S1F1 with which a machine asks to go on-line. The rule is
printed in Keithley's "KIGEM Automation Software Reference Manual" (KIGEM-901-01), section 3, and
"User's Manual" (KIGEM-900-01), both on tek.com, and in sections 3.2 and 4.14 of GPD Global's,
below. Two places in Keithley's differ and were not followed. The button in section 5 of KIGEM-900
gives an attempt up, where its section 3 and GPD's have both switches do nothing while one lasts.
And page 7-140 of KIGEM-901 prints S1F2 for the host that agrees and for the one that does not,
where GPD's 4.14.3.2 prints S1F0 for the second.

**What reading section 4 of GPD's manual and section 3 of KIGEM-901 beside `Gem` turned up is done**,
with chapter 153. The tables those manuals print after them, of variables, events and constants, have
been read for the names GEM itself gives. For the other standards the two manuals are KIGEM-901 and
the Mitsubishi one, and what they print is a numbered state table for each: E40's, E94's, E87's and
E90's are done, in chapters 154 to 157. Of E94 nothing that is known is left: several jobs at
a time is chapter 164, a job that goes when its material has left is chapter 165, and the output it asks
for becoming the destinations of wafers is chapter 168,
and the events that pause a job are chapter 169. The two attributes of a control job that are about
its process jobs are chapter 170, and until when a host may change one is chapter 171. Values that belong to one event are chapter 172, and the status variables of E87 and E94 are chapter 173. Not done of E87: the events that are only
the machine's to know, such as a clamp or a door, which `Carriers` leaves to the application and says
so. A substrate's history is chapter 158, and a host that registers one or says that one is gone is chapter
159. The state of its identifier is chapter 161; the numbers 15 to 20 of its transitions, and what sets
17 and 18 apart, are this library's and want checking against E90. That a batch location's positions
are numbered from one is this library's too. `UpdateSubstrateObject`, which page 7-48 of KIGEM-901
prints as an S14F19, is chapter 167. That a state in it is compared and not written is this library's
rule, and wants the same check. Nothing of E90 that those two manuals print is known to be left.

An on-line machine whose handler throws, or returns without answering a W=1 primary, answers nothing,
and its host waits out T3. Function 0 would end that wait and was not chosen: KIGEM-901 section 3 has
an on-line machine never refuse a primary with SxF0, and a host may take it for a machine that has
gone off-line.

For a new package: list its rows with `SecsCatalog.TryGetStream`, compare name and `Body` with what
the codec builds, rewrite, and put the witness on its pair harness, as Gem's does: link the shared
file, wrap both transports, drive everything, and compare `Mismatches` with the list of what is
left. `NeverFilled` and `EmptyInAnotherFormat` have to be empty too: an empty item fits every row,
and S1F10 was text for a hundred chapters behind one.

**An equipment maker's GEM manual is a second opinion for what a message means**, which the
catalogue does not say: GPD Global's "FLOware GEM Interface",
https://gpd-global.com/pdf/doc/FLOwareGEMInterface_1.2.0.pdf. It prints bodies and rules for most of
S1, S2F13 to F50, S5F1 to F8, S6F1 to F24, S7F1 to F6 and F17 to F20, S9 and S10. **For the 300 mm
standards read Mitsubishi Electric's "SECS/GEM Communication Software Reference Manual (For GEM300
Standards)"**, https://dl.mitsubishielectric.com/dl/fa/document/manual/plc/sh082616eng/sh082616engc.pdf:
its appendix 4 has every S3F17 to F28, S14 and S16 service with the parameters it needs, the states
it is allowed from and the error codes it answers with. Read the section before writing a handler.
Facts only; none of either's prose belongs here.

## SecsGemStudio

An application under `apps/`, begun with chapter 177. [Its README](apps/SecsGemStudio/README.md) has what
phase 0 asked and found, and [its design](apps/SecsGemStudio/DESIGN.md) the plan in phases. The code under
`spikes/` is thrown away when nothing needs it any more. All seven phases are done: the data, the changes, the
files, the engine, a window to draw and run a scenario in, the factory from above, an MCP server for agents,
customers, packages, faults on purpose, links to real machines, samples with their guides, an installer, a
manual and a skill for agents.
Open:

- **The second round.** After the first real trial the design has phases 8 to 14, in its chapter 5.12, and what
  came of each in the chapters after it. Phase 8 is done: what is selected, open, waiting and under the pointer can
  be told apart, and the trace has the time of day. So is phase 9: notes, frames, menus, breakpoints, one field that
  finds everything, and a lot that is drawn by dragging alone. So is phase 10: panels that are moved, closed, torn
  off and where they were the next time. So is phase 11: Studio finds a newer version of itself, shows what is new
  and installs it. So is phase 12: a project has products with a route and a plan, and a run is a line that makes lot
  after lot. So is phase 13: three factories to begin with, for chips, wafers and boards, each with a guide. The next
  and last is phase 14, lessons inside the window in the way of a game.
- **The factories speak GEM and nothing of the 300 mm standards.** Carriers, process jobs and wafer maps have packages
  here and no steps in Studio. Their lots are small, and all machines of one factory share the numbers of their events.
- **The frame rate on an office machine.** `SecsGemStudio.exe --measure <folder>` writes it down in half a
  minute. If 60 is not reached, the messages become a 2D layer over the scene. Where they are is known without
  WPF, so only `SceneView` and `PacketDrawing` change.
- **A run cannot be kept.** The floor replays the run that is in the window, and none from a file.
- **No real machine of a fab was tried.** Over TCP it was the sample machine of this repository, and nothing else.
- **The installer depends on a token.** The secret `BARBATOS_PACKAGES_TOKEN` lets the job `setup` fetch
  `barbatos-pack`. The day it runs out that job is red and names the feed. A fork has no such secret and gets
  the .zip alone.
- **The installer is not signed**, so Windows warns of it. The SHA-256 that Studio compares says that a file came
  as it was published, and not whose it is.
- **Studio was never released.** The owner does that with a GitHub Release and the tag `app-v0.1.0`; run
  `secsgemstudio-release.yml` by hand first, that is the rehearsal. Whoever has a Studio without phase 11 is never
  told of a newer one. On that release take the tick from "Set as the latest release" if the packages are to be
  the first thing that somebody sees on the page of the repository. Releases must not be immutable in the settings
  of the repository, because the files are added after it is published.
- **No model has used the tools.** A test plays the agent, and sends every example of the skill
  `secsgem-studio`. `.claude/evals/secsgem-studio.json` has eight requests for a real one. A chat inside the
  window, with `ConfigureMcp`, is not there either.
- **No Claude Code has loaded the skill from Studio's server.** The client of the SDK and one written by hand
  have, byte for byte. That Claude Code does it from 2.1.331 on is what its documentation says.
- **Nobody new to Studio has tried it.** A test follows the guides and the manual word by word, and CI installs
  it on a Windows that has never seen it. Whether they explain enough is for a person to say.

## Before the first release

Everything here is ready to be rehearsed. What is left is the owner's, in this order; the skill
[`barbatos-dev-release`](.claude/skills/barbatos-dev-release/SKILL.md) has the details.

1. Create the environment `production` in the repository's settings and put the strong-name key in
   its secret `STRONG_NAME_KEY`, as Base64. The key of the first version is the key for good.
2. Add the Trusted Publishing policy on nuget.org for `barbatos-secsgem-cd-nuget.yml` and that
   environment.
3. Run that workflow by hand. It does everything except pushing, and leaves the packages to look at.
4. Put the date in `CHANGELOG.md`, and publish a GitHub Release with the tag `v0.1.0`.

Decided by the owner, in chapter 176:

- **The first version targets .NET 8, 9 and 10.** 8 and 9 have been out of support since 2026-11-10,
  and a fab keeps a runtime for long. .NET 11 is added later, which breaks nobody.
- `build/nuget.png` is the icon.

## Open questions

- **Nobody has read these messages against SEMI E5 itself.** Two public sources agree on 501 of the
  514 bodies, and the catalogue's README names the thirteen and why. The owner knows, and a copy of
  the standard is needed before certifying or delivering.
- **The nine numbers of E116's transitions are partly ours.** Two public sources count nine, and one
  says that a module is blocked after 5, 8 and 9 and after no other. No source I could read prints
  which each single number is, so `PerformanceTransition` is an assignment within that. It is the
  first thing to compare with a copy of SEMI E116, and one enum to change.
- **One failure nobody could reproduce.** During chapter 100's control sweep,
  `GemMessageTests.A_remote_command_runs_and_sees_its_parameters` failed once in 22 ms beside a
  control that changes nothing it calls. In chapter 173 its body ran 40,000 times, 24 at a time on a busy
  machine, on that chapter's code and as often on chapter 100's own commit, and never failed. A race
  inside that test is therefore unlikely, and something another test did beside it is likelier. If it
  shows up again, capture the message before rerunning. In chapter 174 every suite ran once with
  `PooledPayloadThreshold = 1`, where a read of memory that went back throws, and found none.

## How a chapter runs here

1. **Read the rows first**, in the catalogue, and note which are confirmed.
2. **Negative controls are the deliverable.** Break each new rule singly in a copy, assert the patch
   matched exactly once, check which test failed, and rebuild afterwards.
3. **Documentation is part of the change**: the package `README.md`, its `API-REFERENCE.md`, the
   sample, the smoke consumer and the `.csproj` description.
4. **Run the touched projects on all three runtimes**, the whole suite on net10.0, and the smoke
   test after anything that changes what gets packed.
5. **Add the chapter to `CHAPTERS.md`**, put the previous chapter's hash on its entry, and check the
   [`ROADMAP.md`](ROADMAP.md) has a row for it.
6. **Look at what CI says of the push**, both legs: `gh api
   "repos/{owner}/{repo}/actions/runs?branch=main&per_page=3"`. It was red from chapter 117 to 165 and
   nobody looked, because everything passed here. A test that fails there now and then is read like one
   that always does: of the six that did, four had found a defect.

Running the smoke test needs `pwsh`. Where it is not installed, `dotnet tool install --global
PowerShell --version 7.4.6` worked on Linux; the latest version of that tool failed to install
against the .NET 10 SDK.
