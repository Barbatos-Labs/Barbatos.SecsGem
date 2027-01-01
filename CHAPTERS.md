# Chapters

How this repository got where it is, one chapter at a time. The [roadmap](ROADMAP.md)
groups these by what they delivered; this file is the account of each.

**Read a chapter as what was true when it landed.** Its figures are that chapter's figures - the
count of declared primaries, of tests, of refusals - and several of the reasons it states were
overturned by a later one, which is most of what the later chapters are about. **Chapters 48 to 114
reason from a catalogue that chapter 117 replaced**, so what they say about which rows exist, are
defined or are refused no longer holds. The current rules live in [`CLAUDE.md`](CLAUDE.md) and in
each package's own `README.md`. A chapter here is never edited to agree with a later one: a
correction is the later chapter's to make.

**The two halves read differently, and that is deliberate.** Chapters 0 to 47 were rows of the
roadmap table in the root README and are kept word for word. The table stopped there while the
chapters went on, and by then its rows had become chapter narratives rather than milestones - rows
0 to 41 each name something built, 42 onwards each argue a measurement - so a table was the wrong
shape for them. From 48 on, each chapter is its commit message, which this repository writes as
that chapter's own account; the short hash under each heading is the commit, and `git show` on it
is the change. Aligned blocks in those messages are fenced so they keep their columns; nothing else
was reworded.

## Contents

- 0. The repository and its build
- 1. Core, the serialization contracts and four formats
- 2. The HSMS frame codec
- 3. The connection state machine and the transaction manager
- 4. The format round-trip matrix and the conformance fixtures
- 5. The source generator and its analyzer
- 6. Benchmarks, and a README and an API reference for every package
- 7. GEM (E30): the equipment layer
- 8. The deferred E30 messages, and the catalogue
- 9. Spooling
- 10. A consumer of the packed packages
- 11. Formatted process programs
- 12. A spool that survives the equipment's own restart
- 13. GemHost: the host side of every primary
- 14. Terminal services (stream 10)
- 15. Trace data collection
- 16. Limits monitoring
- 17. Wafer mapping (stream 12)
- 18. Material status (stream 3)
- 19. Object services (stream 14)
- 20. Carrier management (E87)
- 21. Substrate tracking (E90)
- 22. Control jobs (E94)
- 23. Processing management (E40)
- 24. The E87-E90 join
- 25. The E40-E90 join
- 26. Equipment performance tracking (E116)
- 27. The rest of E39
- 28. Equipment productivity (E10 and E79)
- 29. The E116-E10 join
- 30. The E87-E94 join
- 31. Stream 17, refused
- 32. State that outlives the process
- 33. Two more of E87's stream 3, and two that stay out
- 34. Storage status, and the model under it
- 35. S3F19/F20, and E87's stream 3 complete
- 36. The storage location as a third object type
- 37. E88, refused
- 38. Stream 4's interlocked handoff, chosen by measurement
- 39. Stream 13, data set transfer
- 40. Stream 18, subsystem control and data
- 41. Stream 8, control program transfer
- 42. Stream 19, refused
- 43. Stream 21, item transfer
- 44. Stream 15, recipe management
- 45. The fourth provenance measure
- 46. The fourth measure's first sweep
- 47. One item cannot mean two things
- 48. The last seven primaries the reference documents - and the hole they found
- 49. Nine of stream 7's fifteen illustrated rows, on the measure that overturned them
- 50. Stream 4's handoff protocol, and two refusals argued from the wrong place
- 51. The gapless streams finished, and one row of the nine that stays out
- 52. Stream 14's last two pairs, and the gap that is the message it sits in
- 53. Stream 6 finished, and one byte that had three names
- 54. Stream 2 finished, and the end of the rows nobody had argued about
- 55. Streams 19 and 20 re-read, and two refusals argued from the wrong place
- 56. Stream 17 re-read, confirmed, and the tie-break that was missing
- 57. Stream 4's job half, and a refusal that was wrong three times
- 58. Stream 7's command cancel, and the stream where the item list stopped discriminating
- 59. Stream 15's rename, copy and lock, and the measure that reports a relation
- 60. Stream 1's last row, and the sweep that found two of three measures do not scale
- 61. Stream 6's notification report, and how to break a tie about a body
- 62. Stream 7's formatted directory, and the item measure that was not spent
- 63. Stream 7's matrix family, and the four readers nobody had driven
- 64. S7F21 re-read and confirmed, on the dictionary instead of an analogy
- 65. Stream 15's current recipe, and the size a shape argument needs
- 66. Stream 20 re-read a second time, and two of its own reasons moved
- 67. The fifty-nine refusals as one partition, measured and pinned
- 68. A recipe store that outlives the process, and the rule the spool had no need of
- 69. The other three transfer stores, and one mechanism under all four
- 70. Stream 7's three stores on a disk, and the code nothing ever sent
- 71. Service programs that outlive the process, and results that do not
- 72. The spool takes the shared write, and two reasons are replaced by measurements
- 73. All 524 rows audited against the reference, and the invariant nobody had pinned
- 74. The routing-table measure is retired, and twenty-four rows get a name
- 75. The addressing measure held fifteen rows and holds one
- 76. S6F29, because a flag in a defined boolean's slot needs no code table
- 77. The recipe attribute pair, because a SECS-II item carries its own format
- 78. The recipe directory, because a nesting comes from a served sibling
- 79. The owner and the namespace attribute, because producer and reader asks who must READ
- 80. A store's own ATTRDATA went into S21F4, and a sweep of the other twenty-six
- 81. The recipe version, because a firmer row means the capability and not the body
- 82. The two recipe flags, because the reference's own word for a flag is BOOLEAN
- 83. The blocked transfer, because stream 21's own family defines every block of it
- 84. The newline a caller asks for on every machine, and a delete refused in Linux's terms
- 85. The chapter log out of the roadmap, and the prose's figures read back by a test
- 86. Stream 20's versioned download, because a tie-break needs a firmer row
- 87. Stream 2's reset, because the dictionary defines both halves under names no row uses
- 88. Stream 20's lock rows, because a lock state is a flag
- 89. Stream 15's validate, because its reason refused rows already served
- 90. Stream 20's versioned upload, because its reason refused a grant already served
- 91. Stream 20's rename that moves, because its reason refused a rename and a copy already served
- 92. Stream 19's timed directory, because its time per recipe is an addition no served row reports
- 93. Stream 15's namespace space, because a quantity takes the unit of what it is compared with
- 94. Stream 8's blocked request, because a block number is an item and not a stream's
- 95. Stream 8's blocked send, because a declared length is an end given in advance
- 96. Stream 13's blocked send, because a block is a piece of the stream's own whole send
- 97. S19F9's checksum stays, because a checksum is one function implemented at two ends
- 98. A list of n identifiers is n, because only the host's own empty list means every
- 99. A list of n parameters is n, because a command runs with what the host sent or not at all
- 100. A reply's list of n faults is n, because a refusal nobody can read is a refusal nobody learns of
- 101. S2F49 runs with what the host sent and S2F50 is read whole, because the last parameter reader and its reply had both defects
- 102. A number is read as itself or not at all, because a clamp keeps order and loses identity
- 103. A matched number is read as itself, and no event is raised for a body it cannot describe
- 104. Streams 3, 4 and 18 read a number as itself, and the event rule reaches streams 5 and 10
- 105. Streams 12, 16 and 3 read a number as itself, and nought stops meaning unreadable
- 106. A reported number says when it was not read
- 107. A listing of n is n, or no answer
- 108. GEM's listings are n, or no answer
- 109. A null that means "no such thing" is the machine's to say
- 110. A value nobody could read is not the mildest value
- 111. An empty name is a real name
- 112. A name in a reply is read or the reply is not
- 113. An answer about something else is not an answer
- 114. Values with no names are as many as were asked for
- 115. A trace group is one list, and the host knows how to divide it
- 116. Eighteen rows are another message to everybody else
- 117. The catalogue rebuilt on three sources, and a check for the nesting
- 118. A witness on the wire, and the exceptions of stream 5
- 119. Limits and spooling, the right way round
- 120. Service programs, resets and S2F27
- 121. Reading back what a host configured
- 122. An event report in each of its three forms
- 123. A machine says what it takes in a recipe, and checks one
- 124. Which program is for which material, and a terminal that shows one block
- 125. A wafer map that means what it says
- 126. A job is what stream 16 says it is
- 127. A fourth source reads every row
- 128. A carrier the host can speak about
- 129. Material is found, lost and handed over
- 130. A field that is always empty was never checked
- 131. An object is what stream 14 says it is
- 132. The attributes two manuals print
- 133. E116 in its own codes
- 134. Stream 8 is two questions
- 135. Stream 18 is a carrier ID reader
- 136. Stream 21 moves files
- 137. Whoever wants a data set reads it
- 138. A machine takes a recipe, checks it, and uses it
- 139. A trace of whole reports, from one event to another
- 140. Elements go in containers, and this names the container
- 141. A control job ends when its process jobs do
- 142. A machine asks its host which program a lot needs
- 143. A question the far end refuses ends when it says so
- 144. An off-line machine takes no part
- 145. A machine asks before it goes on-line
- 146. A host has no model name
- 147. A machine asks its host for the time
- 148. A spool keeps the order
- 149. The variables GEM names
- 150. A refused S2F15 changes nothing
- 151. The constants GEM names
- 152. What an operator does is an event
- 153. The form of the time
- 154. A process job goes where E40 says
- 155. A control job goes where E94 says
- 156. A carrier goes where E87 says
- 157. A wafer goes where E90 says
- 158. A wafer knows where it has been
- 159. A host may register a wafer
- 160. A host says which object it means
- 161. Is it the wafer it was taken for?
- 162. A host may silence a place
- 163. A place that holds several
- 164. The next lot while this one runs
- 165. A lot that is over goes with its material
- 166. What the build machines had been saying
- 167. A host tells a machine about a wafer
- 168. Where a wafer goes when it is done
- 169. A job stops at the event its host named
- 170. A control job says how far its process jobs are
- 171. A control job can be changed until it runs
- 172. An event says what it is about
- 173. The variables E87 and E94 name
- 174. An item that has given its memory back says so
- 175. What a first release needs
- 176. Three decisions before the first release
- 177. Five questions before SecsGemStudio
- 178. A header can be compared
- 179. The design of SecsGemStudio
- 180. A project of SecsGemStudio
- 181. Changes to a project that nobody would think of
- 182. An SML message on one line keeps its body
- 183. SecsGemStudio runs a scenario
- 184. SecsGemStudio has a window
- 185. SecsGemStudio shows the factory from above
- 186. SecsGemStudio lets an agent in
- 187. SecsGemStudio says what an agent only tried
- 188. SecsGemStudio knows what is different for a customer
- 189. SecsGemStudio makes a link fail on purpose
- 190. Closing a TCP connection sends what was written to it first
- 191. SecsGemStudio reaches a real machine over TCP
- 192. A call that nobody answers is not one that nobody made
- 193. SecsGemStudio goes into one file, and runs without its window
- 194. SecsGemStudio shows customers, packages and real machines
- 195. A link that closes under a handler is no error of the handler
- 196. SecsGemStudio teaches itself, with three samples and a guide for each
- 197. SecsGemStudio has an installer, and a .zip for where nothing may be installed
- 198. SecsGemStudio has a manual in English and Vietnamese, and F1 opens it
- 199. A skill for the agent that works in SecsGemStudio
- 200. The manual of SecsGemStudio has its pictures
- 201. SecsGemStudio has a logo of its own
- 202. SecsGemStudio is packaged as every application of Barbatos is
- 203. SecsGemStudio is laid out as the other applications of Barbatos Labs are
- 204. SecsGemStudio is in the solution of the repository
- 205. SecsGemStudio gives an agent its skill over MCP
- 206. The installer of SecsGemStudio is made and tried on Windows
- 207. Publishing the packages leaves the applications out
- 208. SecsGemStudio has a plan for its second round
- 209. SecsGemStudio shows what is selected, what waits and when something was
- 210. SecsGemStudio keeps the name of a working machine in sight
- 211. Time in a test of SecsGemStudio goes on when nobody is at work
- 212. The manual of SecsGemStudio shows what waits
- 213. A scenario of SecsGemStudio has notes, and its frames a colour
- 214. Notes and frames are on the canvas of SecsGemStudio
- 215. What a list of SecsGemStudio shows can be dragged onto the drawing
- 216. A run of SecsGemStudio takes something that is done by hand
- 217. A right click in SecsGemStudio offers what can be done there
- 218. A run of SecsGemStudio pauses where somebody wants to look
- 219. Find anything with Ctrl+K, and move, cut and push without a menu
- 220. A lot in SecsGemStudio is drawn by dragging alone, which ends phase 9
- 221. A test of the data sets waits for what is said after the answer
- 222. The panels of SecsGemStudio are where somebody wants them
- 223. The manual of SecsGemStudio shows panels that were moved, which ends phase 10
- 224. SecsGemStudio finds a newer version of itself, shows what is new and installs it
- 225. The update of SecsGemStudio is tried on Windows from the button to the Studio that opens again
- 226. The manual of SecsGemStudio shows where a newer version is, which ends phase 11
- 227. SecsGemStudio runs a line that makes lot after lot
- 228. The window of SecsGemStudio shows a line at work
- 229. A step of SecsGemStudio is for the machine of the route, and phase 12 is done
- 230. Closing a link in memory leaves its memory alone
- 231. SecsGemStudio has three factories that never stop, and runs them as they are again

## 0. The repository and its build

Repository, build infrastructure, 22 projects.

## 1. Core, the serialization contracts and four formats

Core AST, serialization contracts + `SecsTranscoder`, `SecsSerializer`, `AddSecsGem`, and all four format spokes - which ran ahead of schedule.

## 2. The HSMS frame codec

HSMS frame codec: two decode paths, T8 on `TimeProvider`, chunk-boundary and framing tests.

## 3. The connection state machine and the transaction manager

Connection state machine, transaction manager, T3/T5/T6/T7, automatic S9Fx, loopback integration tests.

## 4. The format round-trip matrix and the conformance fixtures

The 25-pair format round-trip matrix, committed conformance fixtures, per-spoke reader tests.

## 5. The source generator and its analyzer

Source generator, analyzer BSG001, generated-against-reflection parity tests.

## 6. Benchmarks, and a README and an API reference for every package

BenchmarkDotNet suite, and a README plus an API reference for every shipping package. The benchmarks found a missing contract cache that made the source generator slower than the reflection it replaces.

## 7. GEM (E30): the equipment layer

GEM (E30) equipment layer: both state models as actors, the standard message set, host-configured report definitions, alarms, remote commands gated on the control state. Brought `DeselectAsync` and container-resolved message handlers back into the HSMS package.

## 8. The deferred E30 messages, and the catalogue

The deferred E30 messages - namelists, alarm listings, host-requested reports, and opt-in process program management (stream 7) - plus `Barbatos.SecsGem.Catalog`, the 524-message reference table.

## 9. Spooling

Spooling: holding reports while the host is away, and handing them over - or throwing them away - when it asks with S6F23.

## 10. A consumer of the packed packages

A consumer that restores the packed `.nupkg` files rather than the projects, on all three runtimes and both CI legs. The first check of `lib/` layout, declared dependencies, embedded resources, and whether the compiler loads the generator out of `analyzers/dotnet/cs`.

## 11. Formatted process programs

Formatted process programs (S7F23-S7F26): a recipe as the structure E5 defines rather than a block of bytes, refused rather than reshaped when it carries something this stack cannot represent. Completes the stream 7 that E30 asks for - what is left of the stream is outside the GEM capability and is flagged representative in the catalogue.

## 12. A spool that survives the equipment's own restart

A spool that survives the equipment's own restart: one file per held message, committed with an atomic rename, written through to the disk. The equipment adopts what it finds, reports `SpoolStartTime` from the oldest message rather than from the restart, and stays up when the filesystem does not.

## 13. GemHost: the host side of every primary

`GemHost`: the host side of every primary the equipment answers, with a test that asserts "every" rather than a comment claiming it. Acknowledgement codes come back as enums, replies E5 pins down come back decoded, and the host sample now drives the conversation through it instead of hand-building bodies.

## 14. Terminal services (stream 10)

Terminal services (stream 10), both ends: text in front of the operator and text back from them, behind a one-method `IGemTerminal`. Three acknowledgement codes a host can act on differently, and S10F1 deliberately not spooled.

## 15. Trace data collection

Trace data collection (S2F23/S6F1), both ends: variables sampled on the equipment's own loop, reported in groups, every sample carrying the value at its own moment. It also corrected the catalogue - S6F1 and S6F2 carried S6F11's name and items - and added the invariant that found it.

## 16. Limits monitoring

Limits monitoring (S2F45-S2F48), both ends, which completes E30's data collection: a band per variable, a crossing reported as a collection event, and a deadband rather than a threshold so a wobble is silent. Three of its four message rows are representative in the catalogue, and the implementation says where to check.

## 17. Wafer mapping (stream 12)

Wafer mapping, stream 12, as its own package: all nineteen functions at both ends, the three map data formats, and the directions inverted - here the *equipment* sends every odd function and the host answers. E5 rather than E30, so it depends on Hsms and not on Gem, and a prober that maps wafers without implementing GEM can use it alone. The one thing a flat item list cannot pin down is nesting, so the four repeating bodies are written one way and read three.

## 18. Material status (stream 3)

Material status, stream 3, as its own package - the first stream here where *both* ends send primaries: the host asks five questions and the equipment reports four things unasked. It also comes with a warning the other chapters did not need. Not one of stream 3's thirty-six catalogue rows is a definition rather than a representative subset, and five of its item names have no dictionary entry at all, so two fields are inferred outright and the package says which. S3F17-S3F34, the carrier half, is E87's and is left out rather than guessed at.

## 19. Object services (stream 14)

Object services, stream 14: `GetAttr` and `SetAttr` for one object or many, and the three namelists - one class, because E5 lets either end ask and either answer, and a pair of them can each ask the other. The package ships the protocol and no object types at all: those belong to E87, E90 and E94, so they live behind an interface the application implements. `ATTRDATA` has no format of its own, so an attribute value is a whole item, and the two ownership rules for one are written down where they can be read. One of the stream's twenty-eight rows is a definition; the implemented subset touches no undefined item.

## 20. Carrier management (E87)

Carrier management, SEMI E87 - the first standard here that is behaviour rather than a message set. The carrier and load port objects, their seven state machines, and the actions that drive them over S3F17, with every transition enforced and every refusal naming the state that refused it. It also resolves what stream 3 could not: S3F20, S3F22, S3F28 and S3F32 need items the catalogue never defines, and E87 puts that content in object attributes on stream 14, which the previous chapter built. The caveat is sharper than elsewhere and the package says so - E87 is not in the catalogue, so these transitions are checked by tests rather than against reference data.

## 21. Substrate tracking (E90)

Substrate tracking, SEMI E90: where each wafer is, what has happened to it, and which transitions may follow which - enforced, with the transport state derived from the geography rather than asked for twice. E90 has no message set at all, so a substrate is an object and the stream 14 of chapter 19 is its whole wire presence; the catalogue has no mention of a substrate, which makes this the thinnest provenance in the repository and the package says so. Building it also found two real faults in the previous chapters: two packages each registering an object provider silently kept one and dropped the other, and declaring stream 14 twice threw. Providers now compose.

## 22. Control jobs (E94)

Control jobs, SEMI E94 - the host's instruction to run some material, and the standard that completes the material-flow set. One job at a time, cancel only before it has run and abort or stop only after, one terminal state with the reason beside it, and every refusal naming the state that refused it. E94 has no messages either, so this chapter had to build the *actionable* half of stream 14 first - S14F5 create, S14F7 delete, S14F9 and S14F27 act - which is the half E87 and E90 never needed, and E94 is the standard that asked for it rather than completeness. Three packages now answer one stream for five object types, which is also the first real check that composition was not fixed for exactly two.

## 23. Processing management (E40)

Processing management, SEMI E40, and the first standard in this group with a message set of its own: stream 16's fourteen transactions at both ends - create, command, status, list, deselect, event report, additional material, parameter change, queue position, reorder, multi-command, material binding, parameter report, queue status. Nine states, and this time the names and the numbers are quoted rather than read: the catalogue defines `PRSTATE` as `U1` with ten code values, and the gap at 5 in the enum is the one it reserves. Most of a job's attributes are defined too, which makes this the first provider in the stack whose whole vocabulary is the dictionary's. What is not defined is any of stream 16's twenty-eight rows - none is a definition - so five item names were inferred, each from a defined item doing the same job. Measuring that also turned up a mistake in chapter 22, fixed in its own commit first: E94's commands are `CTLJOBCMD`'s six spellings, not PascalCase.

## 24. The E87-E90 join

The join between E87 and E90, as the nineteenth package rather than a method in either: a verified slot map becomes one tracked substrate per occupied slot, at a location named for the slot, with the carrier's lot on it and its own slot as its destination - and the whole of that is nine replaceable options, because neither standard says how one becomes the other and both packages say so. It only acts on a map the host has agreed, reports the slots the tracker refused instead of rolling back, and forgets a carrier's wafers only where E90 allows forgetting them. It also deletes the loop this repository's own sample had written twice.

## 25. The E40-E90 join

The second join, in the same package: E40's endings reaching E90's. A stopped job stops the work in progress and skips the wafers nobody got to - stopped for stopped and aborted for aborted, the one mapping here that needed no choosing, since both standards use the same two words - because without it E90's own rules leave a half-run lot untouchable for ever: work ends only from `InProcess` and skipping only from `NeedsProcessing`. What it refuses to do is tidy up: a completed job with an unprocessed wafer is a machine telling two stories, and both are reported rather than one being quietly picked.

## 26. Equipment performance tracking (E116)

Equipment performance tracking, SEMI E116, as the twentieth package: the first standard here whose output is a *number* rather than a state, and the first whose correctness is a question about clocks. Three states per module, and the whole standard is the distinction between the second and the third - a machine with nothing to do is the factory's problem and a machine something is stopping is the machine's, so a figure that adds them together cannot be acted on by anybody. A block keeps the task it interrupted, which is what lets a recipe that is slow be told from a recipe that keeps waiting; ending that task leaves the module blocked, because an interlock does not close when a host cancels a job. Durations are measured from `TimeProvider.GetElapsedTime` and only the timestamps a host reads come off the wall clock, so an operator correcting the machine's clock cannot push a chamber's utilisation past one - and the control that broke exactly that found the test written for it was watching only half the code. Nothing on stream 14 is writable or actionable here, which is a first in the stack and the point: a host that could assign an EPT state could record a chamber as productive while it stood empty. E10's six states and the mapping onto them are deliberately absent - *engineering* versus *productive* is a statement about intent, and only the factory knows.

## 27. The rest of E39

The rest of SEMI E39, and the first chapter here that widens a shipped package rather than adding one - because stream 14 was already E39's binding and its other half belongs beside it. S2F49 to S2F64, both ends: GEM's own questions with an `OBJSPEC` in front, which is the whole of the difference and the whole of the point - a cluster tool has four chambers and S1F3 can only address the machine. The best provenance in this repository and a reminder of how thin it is elsewhere: **two** of these sixteen rows are definitions rather than a representative subset, and the fourteen others have a pattern to check instead of prose, every one being the GEM message it scopes with an object in front - checked against this repository's own GEM package, which won wherever the two readings disagreed. Three item names have no dictionary entry at all, and the codec says which defined item each was inferred from. `HCACK` settles whether the reading is a guess: the catalogue gives it a sixth code, *no such object exists*, that nothing in GEM can ever return, because S2F41 commands the equipment and there is only one of those. Two asymmetries with stream 14 are deliberate and both are written down - one provider rather than several, because these replies are positional and two halves of one cannot be merged; and the control-state gate stays the application's, because this package still does not depend on GEM.

## 28. Equipment productivity (E10 and E79)

Equipment productivity, SEMI E10 and E79, as the twenty-first package - and the first chapter here with no wire presence at all, which for once is not thin reference data but the right answer: these two standards define *measurements*, so there is nothing for SECS-II to carry and the catalogue's silence about them is correct. Six states, and the distinction that pays for the whole standard is that standby is not downtime - a tool with nothing to do is the factory's problem and a tool that cannot work is the tool's - with non-scheduled a third thing again, which is why every ratio exists over an operations denominator and a total one. A tool that ran perfectly through one staffed shift of three is at 100% and at 33%, and both are right; confusing them is the commonest mistake made against E10, so the names say which and E79's first factor is deliberately not the one called `Availability`. The counts are the transitions - a failure is an entry into unscheduled downtime, a repair an exit from it *into a state the tool can work in* - so nothing is counted by hand and MTBF cannot drift from the availability over the same window. A shift that ends mid-repair is not a completed repair, and MTTR divides only finished ones, because dividing all the downtime would make a tool that is broken right now look quicker at being fixed the longer it stays broken. E79's four factors telescope to the overall efficiency, so their product is a free check on each of them, asserted on a worked day and on forty random moves. What is absent is the mapping from E116's three states onto these six: every one of those needs intent or a schedule, and neither is observable from a tool.

## 29. The E116-E10 join

The join three chapters in a row said could not be made - and they were right about the *states*. Nothing about the word *executing* says whether a tool was producing or learning, which is why E116 and E10 ship with no mapping between them. What makes it possible is the **task type**: E116 does not only record that a module is executing, it records what it is executing, and a task type is exactly the intent E10 is asking after. So the mapping is from a task to a state rather than a state to a state, and two of its entries need no choosing at all - a `Process` task is productive time and an `Engineering` task is engineering time, in both standards' own words. The rest is asked for rather than guessed: which module *is* the tool (E116 tracks many, E10 measures one, and deriving one from four chambers has more than one answer), what the machine's task types and blocked reason codes mean, and whether anybody staffed the shift. Where a default could not be avoided it is the one that cannot flatter: an unmapped reason is charged to unscheduled downtime and reported *every time*, because one warning at start-up is how a half-finished mapping survives a year. The headline is the blocked reason - E116 reports it changing without moving, which is right for E116 and wrong for E10 when `NO_MATERIAL` and `INTERLOCK` mean standby and a failure - and when two reasons map to the same E10 state, E10's own reason-change rule keeps the stretch whole without anybody arranging it. A whole shift driven entirely through E116 now adds up in E10 with no application code between them.

## 30. The E87-E94 join

The join `MaterialFlow`'s README recorded a refusal to make, now made in the same package rather than a new one: **E87 to E94**, a control job learning that its boxes turned up. E94 gives a job two transitions the machine makes rather than the host - its material is ready, and its material is all dealt with - and the E94 package has both of them and nothing that calls either, because E94 does not say what the material *is*. E87 does. So the shape needed no guessing after all: the answer is a quorum over a list of identifiers E94 already keeps, and the parts a fab must decide became options instead of a paragraph explaining their absence. The headline is what a negative control found: naming foreign material began as a flag meaning "tolerate the identifiers you do not know", and E87 cannot tell an identifier it is not responsible for from **a carrier that has not arrived yet** - both are simply absent from it - so the flag would also have started a lot whose second carrier was still on a conveyor. Six tests failed instead of one, and it is a predicate now, with everything unrecognised treated as material on its way. The other decision is a lock order: both managers raise their events inside their own lock, and on a machine the receive loop carrying a host command and the control software reading a port are two real threads, so a bridge listening to both would be the one deadlock this package exists to prevent. One direction listens - the one whose trigger is a quorum nobody outside can see - and the other is two methods that hold no lock when they begin. A stopped carrier does not quietly complete a lot, and says so rather than leaving a job that never ends.

## 31. Stream 17, refused

The chapter that implements nothing, because the evidence said not to. The previous one turned up stream 17 in the catalogue: fourteen rows, eight of them named *Control Job* something, next to a CLAUDE.md line claiming E94 has no messages at all - so either the claim or the package was wrong. Neither was. **The catalogue's stream 17 describes a control job E94 does not have**: every function number, direction, reply partner and body in the control job half is stream 16's process job set with `PJ` rewritten to `CJ`, the other half carries S2F23's trace body unchanged, and nothing in the stream goes beyond either template. Its key items `CJID`, `CJACK`, `CJSTATE` are defined nowhere - while `CTLJOBID` and `CTLJOBCMD`, the two control job items the dictionary *does* define, are named by no message in the catalogue at all. Two halves of one reference disagreeing about one standard's own item names is what an extrapolation looks like from the outside, and `S17F1` settles it by creating a control job from a `PJID`, which is backwards. What ships instead is the measurement: `SecsStreamInfo.Provenance`, because every chapter here began with an awk script over the data file, and it immediately disproved something this repository had in writing - the Catalog README said the streams implemented here were the well-covered ones, and **stream 3 and stream 16 have no definitions at all**. So "entirely representative" was never the bar; it means check against the item dictionary and against the standard's subject matter, and stream 17 is the first to fail both. Eleven negative controls, one of which confirms the single line of the new type no test can reach, and why it stays.

## 32. State that outlives the process

State that outlives the process, across all six state machines at once - nine READMEs had been recording the same gap. `Capture()` and `Restore()` on E87's carriers, E90's substrates, E94's and E40's queues, E116's modules and E10's buckets, with no new package and no serializer dependency: a snapshot is a plain object and where it goes is the application's, the same way its container is. Two rules hold across all six. **The snapshot is faithful and the judgement is in `Restore`** - the file says what was true, including what a restart will not claim again, because filtering in `Capture` would hide the rules in the data instead of in testable code. And **what a host told the machine comes back while what the machine observed does not**: a port's service status and reservations survive, its association does not; a carrier's lot survives, its identifier verification goes back to unread, because E87 wants the label re-read and a machine claiming a verification it never performed would process a lot nobody confirmed. There is exactly one exception, documented as one - E90 keeps a wafer's position, because nothing can re-sense what is on a chuck and a tracker that forgot would lose twenty-five wafers inside a machine. Anything in progress ends the way an interruption ends rather than the way it started: a carrier `InAccess` comes back `CarrierStopped`, which is E87's own word for a fault and the only honest option since E87 itself forbids going back to never-accessed; a lot that was executing ends aborted and one whose material was still arriving ends cancelled, because a host reading "queued" would expect fresh material. Where the hours a machine was off go is the standard's answer and not a house style, which is the sharpest thing here: **E10 charges them to a bucket the caller names** (default unscheduled downtime, the reading that cannot flatter) because every E10 ratio divides by some sum of the six, so an hour in none of them silently improves one of them - and **E116 charges them to nothing and hands them back**, because its three states have nowhere honest to put it. The test that earned the most was a day run twice, once through a capture and a restore, compared figure for figure: it found that the restart counted a repair with no failure to match it, so a tool could end a day with more repairs than failures. 74 tests and 22 negative controls, two of which found test gaps rather than bugs - both guards that only a hand-written snapshot can reach, now pinned by tests that write one.

## 33. Two more of E87's stream 3, and two that stay out

Two more of E87's stream 3, and two that stay out - the four pairs the Carriers README had listed together under one reason. **S3F21/F22 Storage Port Status and S3F27/F28 Slot Map**, both ends. Each carries exactly one item the catalogue defines nowhere, `PORTSTATUS` and `SLOTMAP`, and neither reading is invented: **this same package already serves both values as stream 14 attributes**, so there was something to check against. `SLOTMAP` needed no choosing - a `B` item of one byte a slot is what `Carrier.SlotMap` already holds. `PORTSTATUS` is the transfer state out of a port's four state machines, because that is the one E87 calls what a material handler actually looks at and the one the `CARRIERID` beside it is about. A test for each asserts S3F22 and S3F28 agree with the stream 14 attribute byte for byte, so the machine cannot answer differently depending on which question it was asked. The other two pairs stay out, and the one vague reason became two specific ones: **S3F19/F20** because `CARRIERSTATUS` is one item where a carrier here has three state machines and nothing in E87 crowns one of them - the asymmetry with the port is real and documented in E87's own words; **S3F31/F32** because its request is empty, meaning *all your storage locations*, and this package has none to report, which is a model to design rather than a message to encode. The chapter's find was a C# trap: `cond ? null : slotMap` compiles with no warning and does **not** give a null, because `ReadOnlyMemory<byte>` has an implicit conversion from `byte[]`, so the `null` goes through `(byte[])null` and arrives as an *empty map* inside a nullable that has a value - inverting the exact distinction the method promises, between a map nobody agreed and a map that is genuinely empty. Two tests caught it and a control pins it. 14 tests and 11 controls; one control hangs the suite rather than failing it, because an undeclared primary gets no reply and T3 never elapses on a fake clock, and that is worth knowing about the declaration guard.

## 34. Storage status, and the model under it

The model the previous chapter refused to invent, and with it the one request in E87's half of stream 3 that **names nothing**. **S3F31/F32 Storage Status**, both ends, on top of a storage model: a `CarrierStorageLocation` is somewhere inside the machine a carrier can sit that is not a load port - a stocker shelf, a buffer, an internal station - addressed by `LOC` rather than `PTN` and declared from configuration the way a port is. **One state machine, and not an eighth**: its state is a `PortTransferState`, the same type a port's is, because S3F32 carries `PORTSTATUS` - the same item name S3F22 carries - and an item means one thing in a message set, so a shelf with a vocabulary of its own would be this library inventing a second meaning for an item that already has one here. No access mode, no reservation, no association state, each left out with its own reason. The rules are a port's rules for a port's reasons, plus one that is new: **a carrier is in one place**, so `StoreCarrier` refuses a carrier that is on a port and `PlaceCarrier` refuses one that is on a shelf, because two answers to *where is CAR-001* is one more than S3F24 can give. The provenance is better and worse than the last chapter's at once - `LOC` and `CARRIERID` are both defined, where S3F22 had one undefined item of three, but `PORTSTATUS` here has **no stream 14 attribute to check against**, only the item name it shares with the transaction three functions earlier. That is one hop further from firm ground, the docs say so out loud, and a test pins it by asserting that a port and a shelf in the same state report the same word. The find was in a default nobody touched: `CarrierEquipment.LocationOf` answered S3F24 with `carrier.PortId ?? 0`, which was honest while a port was the only place a carrier could be - a carrier the host has merely announced is nowhere, and S3F24 has no acknowledgement code to say *I do not know* with - but the moment a shelf exists, that same expression reports a carrier that is **somewhere** as being **nowhere**, because zero is a location. Adding storage made an untouched line wrong. Also swept up eleven stale counts the previous chapter left in the XML docs across four files, which had gone from five primaries to seven while the comments still said five, plus an API reference row still listing the five old function numbers. 28 tests and 23 negative controls, all 23 landing, twenty of them on exactly the test written for the rule.

## 35. S3F19/F20, and E87's stream 3 complete

S3F19/F20 for the third time, and this time it goes in - which makes E87's half of stream 3 **complete, all nine pairs, both ends**. Twice refused on the grounds that `CARRIERSTATUS` is one item where a carrier has three state machines and nothing in E87 crowns one, and that part was right: all three are called *carrier something status*, so unlike `PORTSTATUS` the item's own name settles nothing. What was missing was a measurement. **Across those three enums, eleven of the twelve state names are unique to one of them - and the twelfth is `WaitingForHost`, which belongs to the identifier and to the slot map both.** So a state can travel as a single word only if the word says which machine it came from, which means the two verification states **cannot** honestly be one item at all, while every access state names itself. That is a fact about E87's own vocabulary rather than a preference, it is now a test, and with the second ground - stream 3 is *Material Status*, and of a carrier's three states the access status is the one about the material rather than about what the machine managed to read - it is enough to default. Enough to default, not enough to fix: `CarrierEquipment.StatusOf` is `LocationOf`'s sibling, the second place this package hands back a choice E87 declined to make. So S3F20 says how far through the boxes a machine has got and does **not** say whether a carrier is verified; a host that needs that asks stream 14 for `IDStatus` and `SlotMapStatus` by name, where they cannot be confused - which is why E87 put them there. The find came out of asking what reads a status word back: **`Enum.TryParse` accepts the number as well as the name**, so the text `"2"` was read as whichever state happens to be 2 - a second inference, about numbering, stacked on top of reading an item nobody defined, and flatly against what four doc comments already promised. Worse where it was not even a reading: the `ChangeAccess` argument took the same path, and the one numeric vocabulary here that the catalogue *does* define disagrees with this library's - `ACCESSMODE` has 0 for automatic where `PortAccessMode.Manual` is 0 - so a host sending the dictionary's number for manual was put into automatic, silently, by a reader meaning to be generous. `CarrierWords.ReadName` is now the one rule: names only, in E87's own spelling, everywhere a state is read. 13 tests and 10 negative controls, all 10 landing; one of them fails both number tests at once, which is the point of there being one rule rather than three readings. Then the full suite caught something no single package could: `MaterialFlow`'s guard that *the bridge declares no message of its own* ended with "and S3F19 is nobody's" - true until this chapter, so a correct statement about MaterialFlow began failing for a reason that had nothing to do with MaterialFlow. It now derives the whole expected routing table from what the two registrations declare and sweeps every stream and odd function against it, which cannot go stale that way, and the tenth control confirms it still catches a bridge that declares a message.

## 36. The storage location as a third object type

The third object type, which the storage chapter had refused: a storage location is now a stream 14 object as well as an S3F31 row. The refusal said a third type would be "attributes nobody can check against anything", and that was simply wrong about this one - **S3F32 already reports every storage location as `LOC`, `PORTSTATUS` and `CARRIERID`, which is an attribute list written by the one transaction E5 has on the subject.** So the type is read off a wire format rather than invented, and the direction is the reverse of S3F22's: there stream 14 came first and the transaction had to agree with it, here the transaction came first. The test is the same either way - two routes, one answer, item for item. The shape is also the one `Barbatos.SecsGem.Substrates` already serves for E90's substrate location, an identity and a state and what is in it, which is a second in-repo check the refusal never looked for. Three decisions worth naming. The type is **advertised only by a machine that has one**, where a carrier and a load port are advertised always - the same asymmetry S3F31 keeps, because a load port is hardware E87 assumes every machine has and a shelf is hardware it does not, so "no storage locations" is a fact about the machine rather than a gap in what it implements. It is the **first object type here with nothing a host may write**: a carrier has `LotID` and `Usage`, a port has `AccessMode`, and a shelf has an identity it was configured with, a state that means material has moved, and the name of whatever is sitting in it - none of them a host's to assign, and writing the state would move a box by saying so. And the objspec convention fixes what the storage chapter could not: a shelf numbered 1 beside a load port 1 is `StorageLocation1` and `LoadPort1`, two names that cannot be confused, where `LOC` has room for one number and no way to say which kind of place it means. What stays out is the other half of that old gap - a `Location` attribute on a carrier - and now for a reason instead of a shrug: it would be a third route to a question that already has two, and the only one of the three that could disagree, because `LOC` for a carrier is decided by `CarrierEquipment.LocationOf`, a hook an application may replace and the object provider is built from the manager and cannot see. Serving it would mean coupling stream 14 to a stream 3 decision or duplicating the fallback, and a duplicate is wrong the moment somebody replaces the hook. 12 tests and 11 negative controls, all 11 landing, and three stale comments swept up on the way - the object provider class, its tests and one in the pair tests, all still describing the transactions this package "does not implement", three chapters after it started implementing them.

## 37. E88, refused

A stocker was asked for - **E88**, a storage service standard of its own - and it is not here, with the measurement that settles it rather than a preference. Three findings, in order. **No stream in the catalogue carries a storage service**: twenty streams, 524 messages, and nothing names a stocker, a zone, a shelf or a storage capacity. **The two items it would be built on are defined and named by nothing**: `LOCID`, an `A` item, and `SLOTID`, a `U1` - the same signature stream 17's control job items have, and it means there is no message to read either item *in*, no neighbours and no direction and no reply. And **the storage model this stack has already exists**, in `Barbatos.SecsGem.Carriers`, because S3F31 demanded one; a second storage model in a second package would be a machine with two answers about one shelf, and E87's stream 3 cannot hand storage over while S3F31/F32 is still its transaction to answer. So a stocker here is a `CarrierStorageLocation` - a `LOC`, a transfer state, what is in it - and what E88 adds on top is a standard to buy and read, not one to extrapolate. What ships instead is the second half of the provenance question, which this chapter needed and the repository could not ask. `SecsStreamInfo.Provenance` answers *how firm is this stream*; nothing answered *does any message use this item*, and no per-stream measure could, because an item nothing names is invisible from every stream at once. `SecsCatalog.Provenance` and `SecsDataItemInfo.IsNamedByNoMessage` answer it, and the numbers are worth knowing before anybody treats a dictionary entry as a specification: of **375 definitions, 213 are named by no message**; of the **236 names messages use, 74 have no definition**; **162** are both. Each unanchored set is larger than the anchored one. The flag is evidence and not a verdict, and the docs say so with the counterexample - `CARRIERSPEC`, `CATTRID`, `CATTRDATA`, `PORTACTION` and `PODID` are E87's own object items, all unused, and E87 ships here on stream 3 and the stream 14 object services, neither of which needs those five names. 12 tests and 10 negative controls. Eight landed; **two found nothing and both stay**, each documented as a line no test reaches and why - dropping an empty item name, which no row in this data has, and sorting a list the reference already sorts. The second was worth a tenth control to prove the ordering assertion is not vacuous: removing the same sort from the undefined list does fail it, because that one comes out of a hash set.

## 38. Stream 4's interlocked handoff, chosen by measurement

The next stream, chosen by measurement rather than by taste. Nine streams in the catalogue had nothing implemented against them, and the question *which one* now has an answer the repository can compute: **stream 4, Material Control, is the best-covered stream nothing here had touched** - 27 rows, and **every item name in all of them defined in the dictionary**, which is true of no other stream in this stack, the implemented ones included. The two with firm *rows* (8 and 13, four definitions each) both need an undefined body item; the recipe streams need eighteen, thirteen and six; stream 17 was already refused. So **S4F1 to S4F18, the interlocked material handoff**, into `Barbatos.SecsGem.Material` beside stream 3 - an offer, an acceptance, sending, received, finished, and the four things E5 says can go wrong, including material stuck at either end. **One type, not two, and the catalogue is why.** Every other pair in this stack has a direction, which is how this repository ends up with a `…Host` and an `…Equipment` answering each other's primaries; all eleven rows here are marked as travelling **either** way, because the two parties to a handoff are a sender and a receiver of material - two machines, or a machine and a handling system, and no host need be involved. So `MaterialHandoff` is the first type here that is neither end of anything: both ends call the same registration, both declare the same nine primaries, and a test runs the whole handshake in each direction. **Seven of the nine have no reply at all** - E5 gives them no secondary - so they are posted and what tells a sender it was heard is the next step coming back, which is what *interlocked* means. For once almost nothing is inferred: `RSACK` and `RRACK` arrive **with their own tables of values**, so the two acknowledgement enums are quoted, and E5's four reasons to refuse a box (no such port, port occupied, busy, not in a mode anybody may drive) are more than the rest of this stream says out loud - stream 3's only denial carries no reason at all. The equipment-specific ranges read as `Other` with the code logged, never as the zero of the enum, which here would turn somebody else's refusal into *will accept*. What stays out is stream 4's other two halves, each with its own reason: the transfer **jobs** of S4F19-F26 are a model and not a format - every item is defined, but the behaviour is nowhere in this reference, where E94 and E40 each own a state machine their standard defines - and the handoff commands of S4F27-F41 are addressed by a `TRLINK` that S4F19 creates, so that half **depends** on the half above it and cannot go in first. 22 tests and 12 negative controls - ten landing on their own test, one that found a gap between the code and its own remarks, one that found nothing and stays documented as the line no test reaches, and one that hangs the suite rather than failing it, because the body it breaks leaves an offer unanswered on a clock that never advances.

## 39. Stream 13, data set transfer

**Stream 13, data set transfer, as its own package** - the stream the previous chapter had measured and set aside, and the measurement held up: 16 rows, four of them definitions, and of seven item names five are defined including **both** code tables, `GRANT6` with its three codes and a reserved range and `ACKC13` with four and none. `DATAID` has an in-repo route as well, served as a `U4` by three packages already. The two undefined names turned out to be undefined for **different** reasons, and separating them is what made the chapter possible. `BLKNUM` is one of **seven** block-transfer items in this catalogue and **all seven are undefined** - `BLKNUM`, `BLKSIZE`, `BLKACK`, `BLKEND`, `CHECKSUM`, `CHKSUM`, `CKSUM` - so that is a vocabulary the source never wrote down, and S13F9/F10 stays out on the same measurement that keeps streams 8 and 21 out entirely. `DSDATA` is the payload, and the source *does* define payloads when it has them (`PPBODY` is a `B`, `ATTRDATA` an `L`), so that one is a gap in its row - but **a payload needs no definition to be carried honestly**: carry the item that arrived. So fourteen of sixteen rows, both ends. Stream 13 also completes a set: every one of its primaries is the host's, where stream 12 is all the equipment's, stream 3 is both and stream 4 is either - four streams, four answers to who begins. Two consequences, and both are asserted rather than described: `DataSetHost.HandledMessages` is **empty** and `AddDataSetHost` is the only registration here that adds no route, and `DataSetEquipment` takes **no connection**, so it is also the only end with no DI cycle to break. The design is forced by something concrete rather than chosen: a `SecsItem` is `IDisposable`, borrows pooled memory and **has no clone**, so a store that kept the item it was handed would hold a buffer the next message is about to reuse - which is exactly the problem the GEM spool met first and answered the same way, `GemSpooledMessage.Body` being the encoded item tree. Hence `DataSetPayload`, the encoded item with its headers; and hence a named type rather than a bare `ReadOnlyMemory<byte>`, because `Barbatos.SecsGem.Gem` hands a process program about as plain bytes *for the opposite reason* - `PPBODY` **is** defined - and the same C# type meaning two things one package apart is a trap. The same undefined item costs something concrete: **`LENGTH` cannot be checked.** Stream 7 does check it and can, because `PPBODY` is a `B` and `ACKC7` has a length-error code; `ACKC13` has none, so the declared length is handed to the store and never compared with what arrives. Two more findings are the reference's own. **`GRANT6` has no word for "no such data set"** - three codes, none of them that - so an open to read is refused `NoSpace` whether the equipment is unwilling or has never heard of it, which is why S13F15 is the transaction to send first: of seven replies it is the only one carrying a length *and* an acknowledgement. And `ACKC13` **declares no reserved range at all**, where `GRANT6`, `ACKC7`, `PPGNT`, `RSACK` and `RRACK` all do - but that is this source's habit rather than a promise, 53 of its 88 code tables saying nothing, so `Other` here is the library covering for a table instead of quoting one, and the docs say which. The chapter's own bug was found by its own test on the first run: **an encoded empty item is not zero bytes.** A zero-length list carries a format byte and a length byte, so it encodes to two - and since S13F8 has no acknowledgement code, an empty `DSDATA` *is* how an equipment says it has not got the data set asked for, which made `IsEmpty` answer the wrong question. It now asks about values, not bytes. 53 tests and 31 negative controls, all 31 landing - though one only after the test it should have failed was rewritten: **a `ConcurrentDictionary` of small `uint` keys enumerates them in ascending order by accident**, because a `uint` hashes to itself, so an ordering assertion over 9, 2 and 5 passed with the sort removed and proved nothing. Identifiers spread across the range do not agree by luck, and that test now uses some.

## 40. Stream 18, subsystem control and data

**Stream 18, subsystem control and data, as its own package** - and the chapter is mostly the argument for why it is not a second refusal. Stream 18 looks exactly like stream 17 did: another stream's rows with letters changed. **Not one of its sixteen rows is a definition**, and three of the twenty item names it uses are defined nowhere - `SSID`, `SSNAME`, `SSSTATE`, which are the subsystem's identity, name and state. Stream 17 was refused on that signature. Two measurements separate them. Stream 17's rows were **one** stream's set rewritten (stream 16's, `PJ` to `CJ`) while stream 18's are drawn from **five** GEM streams - S2F41's command, S1F3's variable read, S2F15's write shape, S1F11's namelist, S5F1's alarm, S6F11's event - which is a composition and not a template. And **`SSACK` is defined**, with four codes whose three refusals *name stream 18's own data-write transaction*: "unknown VID (data-write context)" and the rest. A stream nobody meant does not get an acknowledgement item of its own with its own transaction written into the code descriptions - where stream 17's own items were undefined *and* the two the dictionary did define were named by no message. So: all sixteen rows, both ends. The package says out loud what the measurement also shows: **six of the eight pairs are the same capability SEMI E39's enhanced stream 2 already gives** by an `OBJSPEC` instead of an `SSID`, `Barbatos.SecsGem.Objects` ships it, and **E39's route is the firmer one** because S2F49/F50 are definitions where every stream 18 row is representative. Serve one or the other. Stream 18 earns its place on the three things E39 does not reach: a **variable write per subsystem** (the enhanced stream 2 is all getters), a **list of subsystems with their states**, and the **2D code condition read**, which is in no other stream at all and - not by coincidence worth leaning on - is the only pair here whose every item the dictionary defines. The identifier is the chapter's real work. `SSID` is the spine (eleven of sixteen rows) and has two readings with nothing to choose between them: of the catalogue's eight identifier-and-name pairs, **five are a `U4` beside an `A` and three are an `A` beside an `A`**, and stream 18 contradicts itself from inside, `TARGETID` being `A` and `ALID` being `U4`. A wrong guess is total rather than partial, so `SubsystemId` carries **either** reading - the caller says which, this library writes exactly that - and equality is strict **by format and never by content**: an `A` carrying "7" is the name "7" and not the number 7, the rule the carrier chapters arrived at when `Enum.TryParse` read a number where a name was promised. Its own test caught the mistake it made first: with the discriminator inferred from a null name, **`default(SubsystemId)` was the number zero**, so an unset identifier addressed subsystem 0 - and some machine somewhere numbers from zero. The empty name is the safe default; no machine has a subsystem called nothing. `SSSTATE` is written as text and the package owns that as an inference, with the measurement that makes it a small one: **every item a message uses whose name ends in `STATE` is undefined** - `CJSTATE`, `JOBSTATE`, `RCPSTATE`, `SSSTATE`, four for four - so the gap is the source's habit, and `PRSTATE` is defined with ten codes and named by no message at all. Three more findings are E5's own. **`SSACK` serves four replies and its table was written for one**: its three refusals only mean anything in a write, so an event report, an alarm report and a failed code read can only be answered accepted-or-unnamed. **`CPACK` has no code zero** - the table starts at 1, because the list carries the parameters that were *wrong* - so the enum has no success member and a machine that sends a zero is logged. And **a write can be refused where a read of the same variable cannot**, because S18F4, S18F6 and S18F10 carry no acknowledgement code at all. Serving `HCACK` a second time also closed a hole in an older package: `GemHostCommandAcknowledgement` stopped at 6 while the table reserves 7 to 63, and `GemHost` cast the arriving byte straight to the enum, so an equipment-specific code came back as a value with no name on it. Never the dangerous direction, since an unnamed code is not a success either way - but one item cannot be read two ways in one repository, so `Other` now exists and a test asserts the two enums agree member for member. 58 tests and 34 negative controls. 33 landed; one **hangs** the suite rather than failing it, which is the finding that a report left unanswered leaves the machine on a T3 a fake clock never advances, and is exactly why the host acknowledges a report it could not read. The last control is the one worth the most: it **found nothing**, because the test returned `Other` from a handler, the machine wrote 7, and the reverted cast gave `Other` straight back. The test was rewritten to play a machine by hand that answers 40 - a code the enum cannot express - and the control then landed. A guard whose own test passes means the test is weak, not the guard.

## 41. Stream 8, control program transfer

**Stream 8, control program transfer, as its own package** - and the thing that made it implementable is that it is somebody else's design. Sixteen rows, four of them definitions, and of eight item names **three are undefined**: `CPID`, `CPBODY` and `ACKC8` - the identifier, the program and the acknowledgement, which is to say everything that matters. What rescues it: **stream 8 is stream 7's transfer design applied to firmware instead of recipes.** The load inquire and grant, the send and its acknowledgement, the request and its data, the directory, all in the same order with the same shapes - so `CPID` sits where `PPID` sits and `CPBODY` sits where `PPBODY` sits, and those two **are** defined, as an `A[120]` and a `B`. So the formats are read off a slot rather than guessed, and **two tests pin them on the wire** rather than through this package's own reader, because a round trip through a tolerant reader cannot tell a `B` from an `A` - which is exactly how the first negative control found nothing. **That is a different answer from stream 13's, and the difference is the template**: `DSDATA` is also an undefined payload, but stream 13 is nobody's copy, so there was no slot to read a format off and `Barbatos.SecsGem.DataSets` carries a data set as the encoded item that arrived. Same C# type, two different things, one package apart - and the READMEs of both now say so. The consequence runs further than the type: **`LENGTH` can be checked here and in stream 13 it could not**, because `CPBODY` has a format and therefore a byte count, so the store refuses a program that is not the length the inquire declared. Two structural findings. **The firm half of the stream is the half with no identifier** - S8F1 to S8F4 are exactly the four rows the reference documented and exactly the rows that carry no `CPID`, because they are the *boot* program and a machine has one of it. So **you cannot name what you send and you must name what you ask for**, which is why `SaveAsync` takes bytes and no identifier and why the boot program is not in the directory. And **stream 8 runs one way**, all eight primaries the host's, which makes it the second such stream after 13 - so four claims in `Barbatos.SecsGem.DataSets` about being the only one of its kind were stale the moment this shipped, and are fixed. The codes split three ways. `GRANT` is **quoted from a row that is a definition** - it is named by seven messages across five streams and S8F2 is the only one of the seven the reference documented, so the table is anchored here; it also already exists in this repository as `MaterialGrant`, and a test asserts the two agree member for member. `SOFTREV` is defined. And `ACKC8` **has no dictionary entry and no table at all**, so zero is accepted on the strength of a family measurement - the catalogue defines eight items named `ACKCn` and **every one has 0 = accepted**, eight for eight - while everything above it is a refusal with no reason, logged, with deliberately no `Other` member: one named code makes a third member a distinction between kinds of silence. The blocked half, S8F7 to S8F10, stays out on the measurement that has now kept three stream halves out of this repository: all seven of the catalogue's block-transfer items are undefined. 55 tests and 33 negative controls, all 33 landing - but **six only after something was fixed**, which is the most this method has turned up in one chapter. One was a no-op control of my own writing. One proved a guard existed in two places and was live in one, so the duplicate came out of the handler. Three were masked by things between the store and the assertion - the codec drops an empty `CPID` on the way back, and a program the store never heard of is absent with or without the revision check - so those three rules are now tested on the store, where they live. And one proved the whole `CPBODY` inference was unpinned. The ordering control needed eight keys rather than three to land, for the reason the last chapter found with integers and this one found again with strings.

## 42. Stream 19, refused

**The second chapter that implements nothing, and the evidence is the sharpest this repository has produced.** Stream 19 is one of three streams the catalogue calls Recipe Management - and the measurement starts there, because **two of them carry the identical name**: streams 15 and 19, the only name collision among the twenty. Underneath that, three facts. **108 rows across streams 15, 19 and 20, and not one is a definition** - the source documented none of the recipe management it lists. **Streams 15 and 19 use all twenty of the same function numbers**, four carrying the identically named transaction (the directory pair and the download send pair) and two more differing by one word, with the rest shifted - so **S19F11 is a recipe delete where S15F11 is a recipe verify.** And **four roles have two vocabularies**: the namespace is `RCPSPEC` in 15 and 20 and `RCPNS` in 19, the revision is `RCPVER` or `RCPREV`, the parameter pair is `RCPATTRNAME`/`RCPATTRVAL` or `RCPPNAME`/`RCPPVAL`, the checksum is `CHECKSUM` or `CKSUM` - and of those eight names the dictionary defines exactly one, `RCPSPEC`, which is the one stream 19 does not use. So implementing stream 19 would mean choosing the undefined vocabulary over the defined one, and answering S19F11 as a delete while a machine built from the other half of the same reference means it as a verify. **That is a recipe deleted when a host asked to check one**, which is a sharper reason to stop than stream 17's and is the first refusal here that rests on harm rather than on tidiness. What ships instead is the measure that makes it checkable, and it is the one every chapter of this session computed by hand before writing a line: **`SecsStreamInfo.Anchoring`**. Two independent facts about each item name a stream uses - does the dictionary define it, and does any other stream name it - give four buckets that partition exactly: own anchors (its own documented vocabulary), borrowed anchors (firm ground that is somebody else's), shared gaps (the source's habit) and own gaps (nothing anywhere to read them against). **The gap half had already decided two questions without being a property**: `BLKNUM` is a shared gap, one of seven block-transfer items defined nowhere, which is why no blocked transfer is implemented here; `DSDATA` is an own gap, a hole in one row of a stream whose siblings' payloads are defined, which is why a data set is carried untouched instead. The anchor half is what stream 19 needed: it has **no own anchor at all**, and its five borrowed ones are a length, a timestamp, a process program body and the two items it shares with the streams that spell everything else differently. Also shipped: **`SecsDataItemInfo.Streams`**, the most-reused measurement in this repository's history finally made a property - `GRANT` across five streams, `DATAID` across seven, `SSID` across one - and **`SecsCatalogProvenance.StreamNameClashes`**, one line that is the headline of this refusal. The new measure immediately corrected something shipped one chapter earlier: the control program docs said `GRANT` was named across **six** streams, and it is five. 79 tests and 15 negative controls. Twelve landed; **three found nothing and all three are the same kind of line** - two empty-name filters that the reader makes unreachable by turning an empty item field into no items, and the case-insensitive grouping of stream names, which is the one non-ordinal comparison in this repository and is deliberate: every other one is over an identifier where `PUMP` and `pump` are two things, and a stream name is prose. All three are kept and documented as lines no test reaches, which is three in one chapter and worth saying out loud rather than glossing.

## 43. Stream 21, item transfer

**Stream 21, item transfer, as its own package** - and it is the first stream in this repository that split *cleanly*. Twenty rows, **not one of them a definition**, and eighteen item names of which seven are defined; on the measurement that refused stream 17 that is an unpromising start, and it turned out not to matter, because **of the eleven undefined names only four fall in the half worth implementing, one field per row.** Three pairs need no inference at all - the directory, the attributes and the transfer request - which has not happened before here. Eighteen of the twenty-two fields the six implemented pairs carry are defined, and those eighteen use **all seven** of the stream's defined names, so the half left out gives up no firm ground. The structural finding is **one end type**: every row of stream 21 is marked as travelling either way, so there is no host and no equipment, one registration that both ends call, and a store at both ends - a process that only ever sends still has to answer a directory request. `MaterialHandoff` for stream 4 is the only other type here like that. Three inferences, each by a route already used in this repository. `ITEMDATA` is carried as **the encoded item that arrived**, which is stream 13's answer and not stream 8's, and the difference is the template: stream 8 could read `CPBODY` off `PPBODY`'s slot because stream 8 *is* stream 7's design, and nothing was copied to make stream 21. The attribute body follows **S14F2's nesting**, because `ATTRID` and `ATTRDATA` are E39's items and `Barbatos.SecsGem.Objects` already writes them that way - a flat item list cannot say what the nesting is, so the shape comes from the stream that owns the vocabulary. And `ACKC21`, `ABTACK` and `DELACK` have no tables at all, so zero is accepted off a family measurement that is now exact: **fifty** `*ACK` items, **forty-two** with a table, **forty-one of those with 0 = accepted**, and the one exception is `CPACK`, whose table starts at 1 because its job is to name a bad *parameter* rather than a refused message - which strengthens the inference instead of denting it, since nothing in stream 21 has that role. `GRANT` makes this the **third** package to serve one item's table, and a test asserts all three agree. `LENGTH` is the one figure nobody can interpret: the reference gives it no units, so the store reports the value count of what arrived and says so, and `Item.ToString` deliberately does not print "bytes". 59 tests and **43 negative controls, every one landing - but eleven only after something was fixed**, the most this method has turned up in one chapter. Four were coverage holes with no test at all, three were second-order properties whose whole effect is a log line (so the harness now records both ends' logs, not just the asker's), and the other four could not be expressed as written: an abort refused by the store either way, a delete whose two failures answer the same byte, an acknowledgement item with no value, and a two-field transfer request. **Two controls did not fail but hung**, which is worse than either, and both are now written down where the next chapter will read them: a reader that throws leaves the sender on a T3 a fake clock never advances, and resolving the end inside the router's factory closes the cycle and stops the container dead - no failure, no summary, the whole run gone. The patience in the wait helper came down from five thousand attempts to four hundred for the same reason: `Task.Delay(1)` waits a Windows timer tick, so a wait that will never come good was costing seventy-eight seconds and reading like a hang. Measured and pinned, in `SecsCatalogStream21Tests`, so the README's figures are checkable rather than remembered - which immediately caught two of my own: the pairs left out are the transfer *status* and the transfer *complete*, not a "hash pair", and there is no `ITEMHASH` anywhere in the reference. The sample's missing-stream probe moved for the fourth time, to stream 20, and this is the last time it can move for free: the four streams nothing here implements - 15, 17, 19 and 20 - have all been **refused for cause**, so the next chapter to touch one will be overturning an argument rather than getting round to it.

## 44. Stream 15, recipe management

**Stream 15, recipe management, as its own package - and the first chapter here that reopens a refusal.** Chapter 42 refused stream 19 on sharp evidence and swept streams 15 and 20 in on a figure the three share: 108 rows, not one a definition. That figure is provenance, and the working agreement says provenance is not a veto - stream 21 has the same zero and shipped. The measure that decides is the item dictionary, and the four remaining streams are nothing alike on it: counting pairs whose primary **and** reply are made entirely of defined items gives stream 15 **nine**, stream 20 two, stream 17 two and stream 19 **none**. Nine is three times what stream 21 shipped on, so the refusal did not survive its own measurement. The nine lean on five items and **the recipe body needs no inference at all** - a first here. Stream 15 carries it in `PPBODY`, stream 7's own defined `B`, in a row whose stream 7 siblings S7F3, S7F6, S7F23 and S7F26 the reference *documented*. Stream 8 had to read `CPBODY` off `PPBODY`'s **slot**; streams 13 and 21 had no slot and carry the encoded item that arrived. Four packages, three answers, and the difference is how much the source wrote down - which also means `LENGTH` can be compared with what arrives here, as in stream 8 and unlike 13 and 21. `RMACK` is **defined, with a table**, so this is the first acknowledgement in four chapters that is quoted rather than read off siblings - and `RecipeAcknowledgement` gets a third member honestly, because the table names a reserved range the way `GRANT` does. **The chapter's finding cost it two pairs it had planned.** Rename and copy were going in on a suffix route - read `RCPIDNEW` off `RCPID` as stream 8 read `CPID` off `PPID`. The measurement refused it. **The reference defines twenty-four items whose names begin `RCP` and its messages use two of them**; every row left out reaches for an undefined name while a near-twin sits in the dictionary unused - `RCPSTATE` against `RCPSTAT`, `RCPVER` against `RCPVERS`, and `RCPIDNEW` against `RCPNEWID`, which is an **exact anagram**. Of 74 names used by a message and defined nowhere, exactly **three** are anagrams of a definition, and **two of the three are recipe names**: the same concept is `RCPIDNEW` in stream 15, `NEWRCPID` in stream 20 and `RCPNEWID` in the dictionary. That is not a gap in a vocabulary, it is one vocabulary spelled several ways, and choosing a spelling would be correcting the source - get it backwards on a rename and a recipe is written under a name nobody asked for. The suffix route is weak anyway: of 25 pairs where the dictionary defines a name and that name plus a suffix, only **eleven** keep the format, and the counter-example is inside this vocabulary, `RCPBODYA` being an `A[n]` where `RCPBODY` is a `B[n]`. Stream 15 also runs one way - all 27 primaries the host's - making it the third such package, and it is the only one of the four transfer streams with a **two-level space**, so the store gets two rules the others cannot have: a namespace must exist (checked at the grant **and again** at the send, because two transactions mean the state can change between them) and a namespace holding recipes is not deleted, since S15F17 names no recipe and one message could take a directory with it. 78 tests and **54 negative controls, every one landing - four only after a fix**. Three were the stream 8 chapter's pattern exactly: the store's length check sat between the broken codec and the assertion and refused for the wrong reason, so those tests now declare a length the broken reader would satisfy. The fourth guard was unreachable because an earlier one caught the same body first. Every figure quoted is pinned in `SecsCatalogStream15Tests`, which also records why stream 17's refusal stands where stream 15's did not: its only two readable pairs are a trace, which stream 2 already does, and the rest is control jobs that E94 already serves through stream 14.

## 45. The fourth provenance measure

**The fourth provenance measure, and the first that audits this repository rather than the reference.** The three before it are all about what is missing: how much of a stream the source documented, whether a definition is used at all, and whose vocabulary a stream's firm ground is. This one is about what is present **twice**. `UndefinedDataItems` and `UnusedDefinitions` are the two unanchored sets - 74 names messages use with no definition, 213 definitions no message names - and `RivalSpellings` is the overlap the names themselves reveal: a gap whose field the source *did* write down, under another spelling. **That changes what a gap means.** With no rival it is a field never recorded, so carry it untouched and say so, which is what two packages here do with `DSDATA` and `ITEMDATA`. With a rival it cannot be treated that way at all: reading a format off a sibling would mean choosing between two spellings of one item while the source's own sits unused, and that is correcting the reference rather than reading it. **Eight rivals in twenty streams, and every one is a recipe name** - which is why nine packages were built before anybody met this hazard, and why stream 15 carries seven of the eight and lost its rename and its copy to them. Three relations are anagrams, including `RCPIDNEW` against the defined-and-unused `RCPNEWID`; four name a definition messages *also* use, which is worse, since both spellings are then live and nothing says they mean the same thing. The companion figure explains several standing refusals at once: **44 of the 213 unused definitions carry a full table of code values**, specified in detail and wired to nothing - `ACKC15` names the four reasons a recipe download can be refused, and no row names the item, which is why stream 15 carries `RMACK` with one refusal and no reason. `RMNSCMD` enumerates create, delete, rename and list for a namespace in one item, where stream 15 spends four pairs reaching three of them. **And two of those unused tables describe things already shipped here**, which is what takes this chapter outside the Catalog: `PRSTATE` against `ProcessJobState` and `CTLJOBCMD` against `ControlJobCommands`, each stated twice from different sources with nothing connecting them - the shape of mistake that let a stale `GRANT` figure survive chapter 41. Both now meet in a test. `PRSTATE` has ten rows with **5 reserved** and `ProcessJobState` is numbered 0 to 4 and 6 to 9: it agrees exactly, hole and all, where an enum written by counting would have put every state after `ProcessComplete` one too low. `ControlJobCommands` already said of two members that they are "not one of `CTLJOBCMD`'s six" - a claim in a doc comment with nothing asserting it - so the six are now driven through `ControlJobManager.Command` and the two extras named. Those test projects reference the Catalog; the libraries do not and must not. 18 negative controls, **14 landing and 4 provably unable to**, which is the honest part: three of the four bounds that keep the measure from being noise cannot fire on this data, and my own doc comment had claimed all of them were chosen against it. Only the four-character stem floor bites - it drops `LOC` against `LOCKID`, a location against a lock. The other three are kept for a refreshed reference and **a test now asserts the arithmetic that makes them idle**, so a refresh that makes one matter fails it and says which. Also fixed a claim this chapter made stale: the Catalog README said no package here implements any of the three recipe streams.

## 46. The fourth measure's first sweep

**The fourth measure's first sweep, and it found a live defect in the oldest package here.** Chapter 45 audited two of the forty-four definitions the reference specifies with a full code table and names from no message. This is the rest of that sweep, and it turned up something bigger than more agreements: **E5 gives thirteen of the acknowledgement items `Barbatos.SecsGem.Gem` reads a reserved range** - 7 to 63 for `ACKC7`, 3 to 63 for `ONLACK`, and so on - **and twelve of them were cast straight to their enum.** An equipment answering S1F18 with 40 produced an `ONLACK` value with no name, and a caller switching on it fell through every case. `HCACK` was fixed on its own in chapter 40, in the same file, and the other twelve were not, because nothing compared the enums with the tables. Ten enums gained an `Other` member at the first reserved code; `ACKC5` and `RSPACK` needed none, since each names only a zero and the single non-zero member already was the range. One helper now folds the range and logs the arriving code, which is the only place it survives. **Both halves are tested, and the division matters**: one file compares every enum's boundary with its item's table, so the fourteenth cannot be missed the way the twelve were, and another makes a machine answer 40 and drives every reader that can meet one - because a boundary that is right in the enum and unused in the reader passes the comparison and fails a fab. Two acknowledgements are deliberately left unfolded and say why: `COMMACK` reserves nothing, and `TRACK` has **no table at all**, so that enum's six members are E30's prose rather than the dictionary's. 11 negative controls, all landing - one as a build failure, since deleting a member stops the tests compiling. **Two found nothing first.** One deleted the log line and nothing noticed, because the driving test asserted the value and not the diagnostic - so the Gem suite now has a recording logger and the assertion. The other moved the `ACKC7` boundary at one of its three read sites while the test drove a different one; all three are driven now. The harness needed fixing too: `GemHost.cs` is CRLF where the newer files are LF, so four controls reported "matched 0 times" until the patch text was converted - a one-line fix in the runner and worth recording, because the next chapter to touch an older file will meet it. Also noted and not chased: `GemSpoolingTests.A_full_spool_can_be_told_to_keep_the_newest_instead` failed once in six runs of the suite and passes alone, so there is a flake in that file that predates this chapter.

## 47. One item cannot mean two things

**One item cannot mean two things in one repository - asserted for all six of them, not one.** Thirty-four defined items are served from more than one package here, and six carry code tables, which is where a disagreement does damage: `GRANT` (Material, ControlPrograms, ItemTransfer), `HCACK` (Gem, Subsystems, ProcessJobs), `CPACK` (Subsystems, ProcessJobs), and `ALCD`, `CMDA` and `GRANT6` in one package each. The working agreement has stated that rule since the stream 8 chapter and it was asserted for **`GRANT` alone**; the other five were correct by nobody having touched them. They are asserted now - and asserted **against the reference's table rather than against each other's enums**, which is what makes three packages agree transitively without a pairwise list to keep in step. **The chapter is also a correction.** I opened it claiming three disagreements and measurement left one. `ProcessJobCommandAcknowledgement` turned out to model `CMDA`, not `HCACK` - stream 16 carries both, S16F4 and S16F24 the first and S16F22 the second - and its three members are `CMDA`'s three exactly, name for name. `ProcessJobQueueAcknowledgement` does read `HCACK`, and was already guarded and logged. Both fold the reserved range onto a meaningful refusal rather than onto an `Other`, with the reasoning written down - *a machine answering a code this library cannot read has the command, or it would have said 1 itself* - so that is now asserted too, to stop a later tidy-up towards the house pattern changing the answer silently. Reading enum member lists and not the readers is what produced the wrong claim; the readers were right. **The one real difference is `CPACK`, and it is a decision rather than a fault.** That item has no code zero - the single exception in the reference's whole family of forty-two tabled acknowledgements, which chapter 45 asserts - because the list in S18F2 and S2F42 carries the parameters that were *wrong*. `Barbatos.SecsGem.Subsystems` therefore has no member at zero and says so at length. `Barbatos.SecsGem.ProcessJobs` reads S16F18 as one code per parameter *named*, successes included, so it needs one, and says that at length too. Neither shape is in the catalogue, which records which items a row carries and not how the row is built. Both were reasoned out independently and **neither mentioned that the other existed**, so a reader comparing them found a contradiction where there was a choice. Each side now cross-references the other and asserts the difference as deliberate. Six negative controls, all landing, and two of them also tripped tests the stream 18 chapter had already written from literal lists - so the reference is now the common anchor underneath those rather than a second opinion beside them. No production code changed in this chapter, which is the honest outcome: five accidental agreements became tested ones and one contradiction became a documented decision.

## 48. The last seven primaries the reference documents - and the hole they found

`0d8718d` - feat(gem)

The inventory first, because the number is the point. Of the 274 primaries in
the catalogue this repository implemented 152 and left 122, but only seven of
those 122 are rows the source behind Barbatos.SecsGem.Catalog documents rather
than illustrates. All seven are here now, all seven in Barbatos.SecsGem.Gem,
and the other 115 remain representative - a starting point for reading E5, not
a table to copy.

```text
  S1F21/F22  the data variable namelist. Not S1F11's: E30 keeps status and data
             variables apart, so a status variable asked for here comes back
             named nothing, exactly as an identifier the machine has never had.
  S1F23/F24  the collection event namelist, and what each event is about. The
             machine's own description, declared beside the event, which does
             not move when the host relinks its reports with S2F35.
  S2F21/F22  the remote command with no parameters. The same command table and
             the same control-state rule as S2F41 - the shorter message is not
             the safer one - and CMDA's three codes where a handler answers in
             HCACK's seven, so the narrowing is written down rather than left
             to be inferred.
  S2F25/F26  the loopback, at both ends, answered off-line as well as on:
             refusing it would make the link untestable in exactly the state
             where a host most wants to test it.
  S5F9/F10   the exception post, which is not an alarm. An alarm is a condition
             with a numeric ALID, an enable message and S5F6 to serve it again;
             an exception is an occurrence named by free text that nothing in
             stream 5's documented half will mention twice. So three strings
             instead of an identifier into a table, its own event on the host,
             its own W setting, and spooled for precisely that reason.
  S6F3/F4    the discrete variable data send, carrying DATAID and CEID and
             nothing else.
  S6F5/F6    the multi-block inquire. A question rather than news, so it is the
             one outbound message here that is never spooled: permission nobody
             is there to give is not permission.
```

Two of those needed a measurement rather than a memory, and both are pinned in
SecsCatalogStream6Tests.

E5 as it is usually quoted has S6F3 carrying values nested under DSID, DVNAME
and DVVAL. This reference defines the last two and then names neither of them
in any of its 524 rows, and DSID only in stream 13 - so there is nowhere in it
to read the nesting off. A gap the whole reference shares is a vocabulary it
never wrote down, and those rows are left alone, which here means the row ships
exactly as given rather than filled in from memory. Because the message is
thinner it is easy to confuse with an S6F11 for an event nothing is linked to,
both arriving with no reports, so GemEventReportEventArgs.Function now says
which primary brought it - which also tells the annotated report from the plain
one, a smaller version of the same hole.

And S6F5 is the only one of the reference's three multi-block inquires that is
a definition: S2F39 and S4F25 are representative, and both answer with GRANT
where this one answers with GRANT6. DATALENGTH therefore gets its first reading
here with nothing to check it against, so it is passed through as the caller
gave it - the reference records no units, and this layer does not invent any.

Then the shared-item rule found a defect in work this chapter had just written.

CMDA is read in two packages now, and neither reading had a member at 3 where
the table reserves 3 to 63. The new GemRemoteCommandAcknowledgement did not,
because nobody consulted the table for a brand-new enum - the author of the
enum being the author of its reader in the same sitting, two chapters after the
sweep that closed twelve of these. ProcessJobCommandAcknowledgement did not
either, and in its case deliberately: it folded the reserved range onto
CannotPerformNow, with the reasoning written down and a test asking that a
later tidy-up argue with it rather than change the answer quietly.

So, the argument. What that reasoning establishes is that a reserved code is
not DoesNotExist. It does not establish that the code is a refusal, because
those are not the only two readings left - the table's own first code is
"performed / completed", and an equipment-specific code can qualify an
acceptance as easily as deny one. Folding onto 2 reported a refusal the machine
had not made, and the distinction thrown away is one a caller can act on: "not
now" is a state to wait out, where "I cannot read your answer" is a
disagreement about vocabulary. Both have Other = 3 now, both fold onto it, both
say so in their docs and point at each other, and both are driven by a machine
answering a reserved code rather than only compared with a table. The rule that
a code E5 does not define never reads as success is untouched.

GRANT6 is the other item that became shared, and it agrees with DataSetGrant
member for member and name for name - Ok, Busy, NoSpace, Other. The names are
the half a table cannot settle, so each side asserts them directly, and the
remark in DataSets claiming Gem did not model the item is corrected rather than
left to mislead.

Twenty-six negative controls, each one caught by the test that should catch it.
Three earned a change rather than a tick.

  - Control 19 found nothing. GemMultiBlockInquiryEventArgs.Grant's documented
    default was unreachable, because the handler wrote the property on every
    path; changing the initialiser to NoSpace left the suite green. The handler
    writes only the refusal now, so the default a host reads is the one that
    runs.
  - Controls 7 and 22 hung instead of failing. Delete the guard in front of
    either send and the machine waits on a T3 the FakeTimeProvider never
    advances, so a broken rule killed the run rather than reporting itself.
    Both tests bound the await on a real clock now.
  - GemPair.WaitUntilAsync and GemLink.WaitUntilAsync went from 5,000 attempts
    to 400. Task.Delay(1) is about 15.6 ms on Windows, so a wait that never
    came cost 78 seconds - free while tests pass and ruinous when one does not,
    and a control that breaks an event makes four of them wait at once.

2,862 tests across 24 projects, no failures. The package smoke test passes on
net8.0, net9.0 and net10.0. Both sample modes end OK, in process and over a
socket, and the socket run is what caught an assertion of mine that counted
events instead of naming one.

## 49. Nine of stream 7's fifteen illustrated rows, on the measure that overturned them

`e815875` - feat(gem)

The second time "representative" has been reopened, and for the same reason as the first.
Provenance says what it said about stream 15: fifteen of stream 7's twenty-two primaries are rows
the reference illustrates rather than defines. The measure that decided it says the opposite.

**Stream 7 has no gaps at all.** Every one of the nine names it uses is defined, and two of them -
PPGNT and ACKC7 - are named by no other stream in the whole reference, so its firm ground is its
own vocabulary. That is the inverse of the four streams this repository has refused, every one of
which has gaps AND nothing of its own: stream 15 has eighteen gaps and no own anchors, stream 20
thirteen and none, streams 17 and 19 five and six. Measured across all twenty streams the two
tests never disagree - seven are gapless, six are rootless, and no stream is both. That figure is
new and it is pinned in SecsCatalogStream7Tests.

So nine pairs, and what let each in:

```text
  S7F7/F8    the directory. The reference names S7F8 "Process Program Directory Data" and S7F20
             "Current EPPD Data" and gives both bodies one item, a list of PPID - nothing in it
             tells them apart, so one handler serves both and answering them differently would be
             inventing a distinction. S7F19/F20 is the documented pair and the one to prefer; this
             is for a machine that answers S9F5 to it
  S7F9/F10   the verify, and the one row in the stream that cannot report its own finding
  S7F27/F28  the formatted verify, which compares MDLN and SOFTREV as well as the commands: a
             program whose commands match but which was written for another machine is not this one
  S7F29/F30  a program changed - one of only two things a machine says first in stream 7
  S7F31/F32  is it here at all, in two of PPGNT's six codes
  S7F33/F34  the formatted load inquire, which cannot refuse on capacity and says so
  S7F37/F38  a remote command about a program
  S7F39/F40  a program was selected
  S7F41/F42  ... and the command with parameters
```

Six of those read their body off a documented row in stream 7 itself. The three command pairs
borrow RCMD, CPNAME, CPVAL and CMDA from stream 2, where this library already serves them from
rows the reference documents - which is the same loan S21F4 takes from S14F2. The first version of
the test asserting this claimed all nine stayed inside stream 7's own five names, and the test
failed on RCMD: stream 7's documented rows never carry it. The claim is now two assertions, which
is what it should have been.

**ACKC7 has no code for "those bytes are not these bytes"**, which is the one thing a verify exists
to discover. Its seven names are acceptance, permission not granted, a length error, matrix
overflow, PPID not found, mode unsupported and performed later. So the mapping is stated rather
than derived - NotFound for an unknown identifier, LengthError for the wrong length, and
PermissionNotGranted for the right length with the wrong contents, the table's nearest word for "I
will not confirm that" - and the comparison is logged, because the code cannot carry it. The host
side says to read anything but Accepted as "not verified" rather than as a reason.

Five messages added and not one method on IGemProcessProgramStore, which was a constraint rather
than luck: that interface is public, so a new member breaks every store anybody has written. The
verify compares with LoadAsync and the equipment does the comparing; the availability question and
the program-related commands ask LoadAsync whether a program exists rather than scanning ListAsync.
S7F33 is where the asymmetry shows - the unformatted store has an InquireAsync whose whole purpose
is to refuse on capacity and the formatted one has none, so NoSpace is unreachable there and an Ok
is not a promise that S7F23 will be accepted. Said in the docs rather than papered over.

Six pairs stayed out, each refused on evidence:

```text
  S7F11-F16  the matrix family. No item in the reference is named for a matrix - 375 items, not
             one - and the only matrix word anywhere is ACKC7 3, "Matrix overflow". That was the
             strongest evidence FOR implementing them and it is not enough: a capability's failure
             mode is not its definition, and what these rows transfer is a vocabulary the source
             never wrote down
  S7F21/F22  whose name is the whole of what the reference says about it. A one-item body answered
             with an ACKC7 could be made to mean anything, and "reference" is not a transaction
  S7F35/F36  a directory reply that carries bodies. Either the reference abbreviated and it is
             PPID alone, like S7F8 and S7F20, or a directory request returns every formatted
             program whole - which is not a directory. The two readings put different bytes on the
             wire and nothing here chooses between them
  S7F43/F44  cancelling a command sent earlier, which needs a register of commands in flight that
             neither this library nor the reference has
```

Twenty-eight negative controls. Twenty-six bit on the first run; the two that did not were both my
own fault and both worth recording. One did not compile, because the control was malformed. The
other changed nothing at all - I had written it as a substitution with no behavioural difference,
which is not a control, and rewriting it to drop the PPID from the command context made two tests
fail at once.

**And one control found a real hole: CMDA is read at three sites now and only one was driven.** The
enum had its member at 3 and its row in the comparison file, both added last chapter, and moving
the boundary in SendProgramCommandAsync left the whole suite green. ACKC7 had exactly this once,
with one of three sites driven, and the fix then was the same: drive every site. So the working
agreement gains the general form of it - the rule is per reader and not per item, because a new
reader of an old item escapes both the enum-versus-table comparison and the drive. ACKC7 is read
at four sites and CMDA at three, and the counts are in the API reference so a sweep can check them.

The sample timed out before it printed anything, which turned out to be the design working. Four
of these rows are about a *program* rather than a flavour - the directory, the availability
question and the two commands consult whichever stores are configured - and a stream and function
may be declared only once, so they live with the unformatted capability, as S7F17 and S7F19 always
have. The sample's machine had only a formatted store, so the functions were undeclared, and an
undeclared function is answered with an S9F5 that arrives as a new primary while the host is still
waiting for a reply: a T3 timeout rather than an error. The sample registers both capabilities now
and says why, and so does the README.

Stream 7 goes from 7 of 22 primaries to 16. Across the reference, 168 of 274 primaries are
declared and all 64 definitions remain complete. 2,892 tests across 24 projects, no failures;
package smoke test passes on net8.0, net9.0 and net10.0; both sample modes end OK.

## 50. Stream 4's handoff protocol, and two refusals argued from the wrong place

`3148ed3` - feat(material)

The handoff half of stream 4 - S4F27 to S4F41 - was refused in this package's README for two
stated reasons, and both were arguments about the message rows where the answer was in the item
dictionary. That is the same error the stream 15 chapter corrected, made twice more.

**"Every one of them is addressed by a TRLINK, which is created by S4F19"**, so the handoff rows
could not go in before the transfer jobs. Nine rows name TRLINK and S4F19 is one of them - and
S4F27 is another. It carries the same descriptor the job does, and it travels either way where the
job is the host's alone. Nothing in the reference reserves link naming to a job: two ends can agree
a handoff between themselves, which is what a stream whose every row travels either way is for.

**"A transfer job has no state machine anywhere in this reference"**, against E94's and E40's.
True of the message rows; false of the dictionary. TRJOBMS names six states - Queued, Selected,
Executing, Paused, Completed, Cancelled - and S4F23 carries it. Six state names are not a
transition model, which is a reason not to *enforce* a sequence; this package had already made
that choice for stream 4 and written it down, so it was never a reason to leave the messages
unserved.

So eight primaries, served from the type that already serves the interlocked handshake, because
they are the same design one stream further on: none of them answered, every one travelling either
way, seventeen declared at both ends with disjoint function numbers.

```text
  S4F27  here is a link - the nine descriptor items, and where a TRLINK comes from
  S4F29  run this on it, by index, with CPNAME/CPVAL parameters
  S4F31  that command finished
  S4F33  the handoff is verified, or is not - the one row that can say why
  S4F35  cancel, answered by S4F37, a primary of its own
  S4F39  halt, answered by S4F41 - two ways to stop, named differently, and the reference says
         nothing about the difference, so both are carried and neither is defined here
```

TRROLE turned out to carry the argument for what stays out as well as its own reading. It is an A
that arrives *with* a table - SOURCE and DESTINATION - so the wire carries the word, the comparison
is ordinal, and an unrecognised word reads as Other rather than as a guess at which end holds the
material. And it proves the source writes values down for a text item when it knows them, which is
what makes the silence around TRACK a measurement instead of a shrug.

**The job half stays out, on TRACK rather than on a missing state model.** S4F20 and S4F22 are the
only answers to a job create and a job command, and TRACK is the whole of the outcome in both: an A
with no table of values, beside an ERRCODE that is a U4 with none either. A host cannot tell whether
its job was created. S4F23 goes with them, since it reports the state of jobs that do not exist, and
S4F25/F26 with them too - the multi-block handshake in front of a message this library does not
send, and the host's alone where this package's stream 4 type is one type for both ends. Its format
is not the reason and the README says so, which is what makes it reopenable.

HOACK, HOCANCELACK and HOHALTACK have no tables between them, so one enum serves all three: zero is
the favourable answer, read off this stream's own RSACK and RRACK rather than invented, and every
non-zero code is a refusal the reference names no reason for. That is the ACKC8 reading, in a better
position than ACKC8 was - its siblings are in the same stream.

**And the measurement found a four-chapter mistake in another package.** GEM documents its trace
acknowledgement as TRACK and asserts a test against it, on the ground that TRACK has no table "so
this package's six trace codes come from E30's prose". Every word of that is true of TRACK and none
of it is about S2F24, which carries TIAACK - TRACK being an A[n] in streams 4 and 17, where it is a
*transfer* acknowledgement. The test passed for four chapters because the wrong item exists. TIAACK
does have a table and it names two codes, so the claim changes from "a gap in the dictionary" to "a
disagreement with it", and the interoperability half is now written down: a machine built to the
dictionary answers 1 for every denial, which this package reports as TooManyVariables. The six names
are trustworthy only from a machine built to E30; non-zero means denied either way.

Twenty negative controls. Eighteen bit on the first run, and the three that did not each earned
something:

  - One found the arity guard on S4F27 unassertable: relax it and the reader walks off the end of a
    short list, which throws inside the dispatch loop instead of dropping the body with a reason -
    and no test could tell the two apart, because the event goes unraised either way. The harness
    gained a logger and the test asserts the reason.
  - One found that nothing watched the wire for an unnamed TRROLE. Both spellings read back as
    Other, so a round-trip cannot see it; the test reads the bytes instead.
  - One found no test asserting that a link cannot be announced under no name.
  - One is recorded as unassertable on purpose: SECS-II does not carry item names on the wire at
    all, so giving S4F37's code HOCANCELACK or HOHALTACK changes nothing any test can reach. That
    is true of every .Named(...) in this repository, so it is written down once rather than chased.

**The package smoke test caught what 2,916 tests could not**, which is the third time it has earned
its place: the consumer asserts the packed assembly declares all of stream 4, and it still said
nine. A ProjectReference build cannot see that, because the count lives in the package.

Also in the working agreement, because it has now decided three chapters: the pair of measures that
matters is gaps and own anchors. Across twenty streams they never disagree - seven are gapless, six
are rootless, and no stream is both - every stream refused here is rootless, and streams 4 and 7 are
gapless, which is why both had refusals overturned once somebody asked. And a refusal's stated
reason is part of the API: it goes stale like the rest of it, so a chapter that reopens a stream
re-reads every reason its packages give and replaces the wrong ones rather than deleting them.

Stream 4 goes from 9 of 21 primaries to 17. Across the reference, 176 of 274 primaries are declared
and all 64 definitions remain complete. 2,916 tests across 24 projects, no failures; package smoke
test passes on net8.0, net9.0 and net10.0; both sample modes end OK.

## 51. The gapless streams finished, and one row of the nine that stays out

`76d661d` - feat(gem, objects)

Streams 1, 5 and 10 were the last of the seven streams in this reference with no gaps of either
kind that still had rows left. Eight of their nine went in; the ninth is a refusal measured rather
than assumed. **All seven gapless streams are now finished**, which retires the measure that has
decided the last three chapters: everything still unimplemented is in a stream with gaps, so what
is left needs measuring row by row rather than as a group.

The test that let these in is the one stream 7's rows passed: every item they carry is one an
implemented sibling in the same stream already carries.

```text
  S5F11/F12   an exception has gone
  S5F13/F14   ... the machine is recovering
  S5F15/F16   ... the recovery finished, with a message
  S5F17/F18   a host asking that a recovery stop - the only message a host sends about an exception
  S10F7       a terminal nobody can reach
  S1F5/F6     status in one of the machine's own forms
  S1F7/F8     ... with the names beside the values
  S1F19/F20   an attribute get, on Barbatos.SecsGem.Objects
```

**An exception has four stages and now one event.** The coverage chapter served the post; these are
the other three, and they arrive on ExceptionReceived with a GemExceptionStage saying which -
because an application watching an exception wants its life, not four unrelated notifications, and
the bodies are nearly one body. The post is the only stage with an EXTYPE; the post and the
recovery are the only ones with an EXMESSAGE, and because the two sit at different positions the
reader works by stage rather than by position. The arity guard is per stage too: a clear shaped
like a post is a body this end did not understand, and nothing in stream 5 will repeat any of them.

S5F17's answer refuses by default, which is the opposite way round from this stack's other answer
delegates and deliberate. Those accept because what is being asked costs nothing to take; this one
stops something the machine is in the middle of, so a machine nobody told how to abort a recovery
cannot abort one, and answering TRUE would tell a host the recovery had stopped when nothing
stopped it. ACKA is a BOOLEAN that arrives WITH a table - unusual twice over - so that reading is
quoted, and the ERRCODE and ERRTEXT beside it are the only place a refusal can say why.

**S10F7 is not ACKC10 2 by another route**, which was the reason it used to be left out and does
not survive reading the row. That code answers a display request; this is a primary with no reply
at all, volunteered before anybody tries - so a host stops sending to terminal 2 without making the
failing request. It needs no IGemTerminal and is not spooled. The machine sends it and does not
answer it: a host telling a machine that one of the HOST's terminals had gone would be a message
nothing here answers, which the Gem README says a host method must not be.

**A form is the machine's where a report is the host's.** SFCD has no table, so which form a code
selects is the machine's to document and this library carries the byte - the treatment HOCMDNAME
got last chapter. So the model declares forms, a host cannot define one with S2F33, a re-establish
does not clear them, and Build() refuses a form naming a variable that does not exist or one that
is a DATA variable, since those rows ask for status. The two rows differ by one item and that is
the whole difference, so one model concept answers both.

**S1F19/F20 is on Objects, not Gem, and it is not a duplicate of S14F1.** Every item it names -
OBJTYPE, OBJID, ATTRID, ATTRDATA - is shared with stream 14, so its vocabulary is E39's and Gem
must not depend on that package; Objects already reaches into stream 2 on the same reasoning. What
makes it worth serving rather than refusing is that **S1F20 can say why**: S14F2 carries no
acknowledgement at all, so an object the other end has not got comes back as an empty list and a
caller cannot tell that from an object with no attributes or from a provider that declined. This
reply carries an ERRCODE and an ERRTEXT. The contrast is asserted, not argued.

**S1F9/F10 stays out**, on two independent reasons. Its items TSIP and TSOP are A[n] with no
tables, named by stream 1 alone - so there is no sibling anywhere to read a reading off, which is
exactly the test the other eight passed. And what it reports is material transfer, a subject this
repository serves properly in stream 3 and in E87: a pass-through of two string lists whose meaning
nobody states would be an API with nothing behind it, beside two packages that have something.

Twenty-four negative controls. Twenty-one bit on the first run and the three that did not each
earned something, two of them a harness change that outlives this chapter:

  - Two controls hung the run instead of failing it, which is the third chapter in a row to meet
    that. The cause is always the same - a handler that throws or answers on the wrong function
    leaves the other end waiting on a T3 the FakeTimeProvider never advances - and the fix is now
    in the harness rather than in the tests: GemPair.AskEquipmentAsync and GemPair.SentAsync bound
    the wait on the real clock, and every hand-written primary in the Gem suite goes through them.
    A control that reports "TIMED OUT" says nothing about which rule broke.
  - One found that nothing watched the wire for ACKA's format. The host's reader tolerates a B[1]
    from a machine that encoded it narrowly - deliberately - so a round-trip reads either spelling
    the same way and only the bytes differ. The test reads the bytes.
  - Two found that nothing asserted S1F20's reason at all: I added the capability and exercised it
    only through the generic completeness test, which ignores the error. That is the whole point of
    the row, so it now has tests of its own including the contrast with S14F1.

**The package smoke test caught what 2,948 tests could not**, for the fourth chapter running: the
consumer asserts the packed assembly declares all of object services, and it still said eleven. A
ProjectReference build cannot see that, because the count lives in the package.

184 of 274 primaries are declared and all 64 definitions remain complete. 2,948 tests across 24
projects, no failures; package smoke test passes on net8.0, net9.0 and net10.0; both sample modes
end OK.

## 52. Stream 14's last two pairs, and the gap that is the message it sits in

`a7ec5a4` - feat(objects)

The gapless streams are finished, so this is the first chapter measuring a stream that has a gap -
and stream 14's is the smallest of any stream with work left: **one undefined name in twenty-eight
rows**. That makes it the worked example of the rule the last chapter could only state, because the
gap decided exactly one of the three rows left.

```text
  S14F11/F12   which objects of a type stand in a relation - a filtered instance namelist
  S14F25/F26   what is wrong with an object
  S14F23/F24   the attribute enable, and the one that stays out
```

**An own gap is read twice**, which is what this stream shows: once for whether the field is
defined, and once for what the field is *to the message*. The normal answer is to carry it
untouched and three packages here do. It does not apply when the undefined field is the one the
message turns on. `ENABLE` is the enable-or-disable flag of S14F23, so carrying it opaquely would
leave this library unable to tell an enable from a disable - the same reason stream 21's S21F19
stays out on CHKSUM, and worse than that one: ENABLE has no dictionary entry at all, so serving
the row would mean inventing its format as well as its meaning. Every other item in it is defined
and already served here, which is what makes the refusal about one name rather than about the row.

**What let S14F11 in is that ATTRRELN arrives with its table** - eight relations, quoted: equal,
not equal, the four orderings, and present and absent, which compare against nothing. The operator
is the verb of the query, so a table for it is the difference between a row that can be served and
one that cannot. What the reference does not say is how two ATTRDATA items stand in one of those
relations, because that item has no format - so the comparison is this library's decision, and it
is tabulated in the package README rather than left in a reader's head: numbers as numbers whatever
widths they arrived in, text ordinally, binaries for equality of their bytes and no ordering, and
anything else matching nothing at all including equality. An attribute the object has not got
matches no value relation, "not equal to" included - an object with no slot count is not an object
whose slot count differs.

IObjectProvider grew two members and broke nobody, because that interface already uses default
implementations and three of its members have them. FindAsync's default answers the query out of
GetInstancesAsync and GetAttributesAsync, so every provider already written gets the capability for
nothing and one with an index over its attributes overrides it; GetErrorAsync's reports none, which
is the honest answer from a provider that keeps no errors.

S14F26 carries the same ERRCODE and ERRTEXT pair S1F20 does, so **the same type comes back from
both** - one item means one thing, and a second type for the same two fields would be two ways to
read one reading.

Twenty negative controls, and **five of them found nothing at once for a single reason worth
recording**: S14F12 carries no acknowledgement, so "I could not read your query" is the same
zero-length list as "nothing matched". Every reader guard in that row is therefore unobservable
through the reply, and a guard that fails open looks exactly like a legitimate empty result. The
tests assert the log instead, and that is not a workaround - the log is where the distinction
lives, because the message has nowhere to put it. Two more controls earned assertions the suite
did not have: the case had to decide a text ordering (every lot in the fixture was upper case, so
folding case changed no answer), and the reply function had to be read off a frame on the *success*
path, because the connection matches a reply by its system bytes and not by its function. One
control still finds nothing and is recorded rather than chased: the reader drops the value for
Present and Absent, and the comparison answers those two before it ever looks at a value.

**And a sample run caught a real design flaw that 2,967 tests did not.** The S14F25 handler decided
"no such object" by asking GetAttributeNamesAsync, which takes an object type as well as a
specification - and what a provider does with an empty type is its own business. A composite over
several providers answered for an object nobody held, so a missing object reported nothing wrong.
It asks GetAttributesAsync now, whose "an empty result means not here" contract is already written
down and already relied on by S14F1. The in-memory provider the unit tests use happened to answer
either way; the sample composes four.

The package smoke test caught the declaration count for the fifth chapter running.

186 of 274 primaries are declared and all 64 definitions remain complete. 2,967 tests across 24
projects, no failures; package smoke test passes on net8.0, net9.0 and net10.0; both sample modes
end OK.

## 53. Stream 6 finished, and one byte that had three names

`ed34e84` - feat(gem)

Stream 6 had seven rows left and four of them go in. The measurement that decided them overturned
a reading made at the end of the last chapter, which had looked only at the primaries: `V` has no
definition anywhere, so the obvious conclusion was that no row carrying it could be served - except
that S6F11 carries `V` too, is a row the reference illustrates in full, and this repository has been
handing it over as the item that arrived since long before this chapter. A gap cannot block a row
when the reference illustrates the gap.

```text
  S6F17/F18   a report with every value identified and its units - what S6F19 cannot say
  S6F27/F28   the read-back of S2F35, which nothing here could do
  S6F9/F10    data the machine pushes with no CEID in the row at all
  S6F7/F8     ... and the same data pulled back by the number it was filed under
```

**The three refusals are two kinds.** S6F21/F22 and S6F29/F30 are the familiar one: `CELLNAME` is
what makes a data cell report a *cell* report rather than the event report it is otherwise identical
to, and `NRED` is the enable-or-disable flag S6F29 exists to carry. Both undefined, both named by
one row, and an own gap is carried untouched only when the field is not the one the message turns
on - S14F23's reason exactly.

**S6F25/F26 is new: not a field but a body.** Its two items are both defined and both already read
here, and it still cannot be served, because the catalogue records *the names a row's table
mentions* and not a nesting. S6F11 is recorded with four items and S6F16 with two, and both carry a
whole event report - this package builds them from one method. So a row's body has always come from
a served sibling, which is fine while the siblings agree; S6F25 is recorded exactly as S6F16 is, so
whether a report list follows cannot be settled, and a body guessed wrong is unparseable rather than
merely uninterpretable. That ranks below an item gap and above nothing, and it is written into
CLAUDE.md as such.

**And the chapter found a defect in a row that shipped chapters ago.** The spool reply's
acknowledgement was read as `RSPACK`, compared against `RSPACK`'s table, and documented as `RSDA` -
while the equipment half of this very package wrote `RSDA` on the wire. One byte, three names, and
a green suite, because `RSPACK`'s table is real: it belongs to S2F44, reset spooling streams, a row
nothing here serves. What S6F24 carries is `SPACK`, which the reference does not define at all. The
codes are unchanged and now grounded on `ACKC6` - stream 6's own acknowledgement, four rows of the
same stream, an identical table - so the correction moves a name and not a byte. The same class of
mistake as the TRACK/TIAACK one two chapters back, found by the same question, and CLAUDE.md now
says to ask it: check the item *name* before the table, because a true table can belong to another
row.

Two measures were sharpened by this. The rival-spelling measure has exactly two textual relations,
anagram and prefix either way, so a definition extending a used name at the *front* is invisible to
it - `SPACK` against `RSPACK` is a suffix pair and the measure reports nothing. And the reserved-code
rule is per site, which turned up a site that had been undriven since it was written: the spool
reply's. It has a drive now, and reverting the name fails it.

Twenty negative controls, nineteen caught. **The one that found nothing found dead code**: the
"is this report defined" branch cannot change S6F18's body, because a report the machine does not
define has no variables and the body comes out as the same empty list either way. It is gone, and
the sibling handler's identical dead branch is documented rather than quietly copied again. Three
controls reported badly before they reported at all - two were malformed substitutions of mine, and
one *hung* instead of failing, because removing a declaration leaves a host request waiting on a T3
the fake clock never advances. That earned the bound on the new host calls and a correction to a
harness method that had been named the wrong way round since chapter 51: `AskEquipmentAsync` sent to
the host, and every one of its callers handed it an equipment primary.

Three smaller things found on the way and fixed: a public member shipping with no XML docs at all
(`NotifyProgramChangedAsync`, whose doc block had come to rest on a property two hundred lines
above), the same doc block leaving the build with three warnings, and the unreachable fallback in
`ReportValues` now stated as unreachable where it had read as behaviour.

190 of 274 primaries are declared and all 64 definitions remain complete. 2,987 tests across 24
projects, no failures; package smoke test passes on net8.0, net9.0 and net10.0; both sample modes
end OK.

## 54. Stream 2 finished, and the end of the rows nobody had argued about

`6e2172d` - feat(gem)

Stream 2 had the most undefined names of any stream in the reference - seven - and ten rows nobody
had ever measured. Nine of the ten go in, which is the opposite of what the gap count suggested, and
the reason is where each gap sits rather than how many there are: six of the rows carry no undefined
name at all, and three carry one that is only the acknowledgement. Three of the seven gaps were
already being carried before the chapter started, by `Barbatos.SecsGem.Objects` on the enhanced
half, so the treatment was precedent rather than proposal.

```text
  S2F1-S2F12   the service program family: send, fetch, run, read the results, list
  S2F27/F28    start processing a named recipe
  S2F39/F40    the multi-block inquire - S6F5 the other way round
  S2F43/F44    reset spooling for named streams and functions
```

**A service program is not a recipe, and two item formats decide it.** `SPD` is an `A[n]` where
stream 7's `PPBODY` is a `B`, so the body is source text and the store takes a string; `SPID` is a
`U4` where `PPID` is an `A[120]`, so it is identified by a number. And it *runs* - S2F7 and S2F9
have no stream 7 equivalent at all, which is why this is a capability of its own with its own
`IGemServiceProgramStore` rather than a second flavour of recipes. Worth contrasting with stream 8,
whose `CPBODY` has no definition and had to be read off `PPBODY`'s slot: here nothing was inferred,
because the reference states the format.

**S2F3 carries no identifier**, only the text, so the `SPID` a program is filed under is the one
from the S2F1 before it - and the grant is consumed rather than held, one send per inquire. That
correlation is the row's and not this library's, which the catalogue test pins by showing S7F3 does
carry its own identifier where S2F3 does not.

**The one refusal is the clearest in the reference.** S2F19's entire body is `RSTC`, a name nobody
wrote down, and `RIACK` is undefined too - the only row in the stream where both halves are gaps.
There is no second field to anchor a reading against, and a reset code is *which* reset, so this is
the ENABLE rule with nothing left over.

**And S2F43 closes a loop from two chapters back.** The spool chapter found that `RSPACK` was being
read at S6F24, whose item is an undefined `SPACK`, and that `RSPACK`'s real table belongs to S2F44 -
a row nothing served. It removed the entry from the guarded table for exactly that reason. S2F44 is
served now, so `RSPACK` is read where it is defined and the entry is back, with `STRACK` beside it.
`GRANT` gained its fourth reader in this repository at the same time, so the three other packages'
remarks about who reads it have been corrected and the member names are asserted name for name.

Two readings had to be invented and both are written down rather than left in a handler. A stream
named with **no functions means the whole stream**, because an entry naming a stream and no
functions would otherwise mean nothing; an **empty request means nothing**, because reading
"everything" into it would invent a meaning the row does not carry. Those are the same rule applied
twice - take the reading that does not leave the data pointless - and they point opposite ways.

Twenty-two negative controls, **all twenty-two caught**, which is a first here - but two of them
only after they found real gaps in the tests rather than in the code. A refused inquire was being
checked against a store that refused the save as well, so nothing could tell which of the two said
no; and the `PPID` trim was unobservable because this library's own host sends an unpadded `A[n]`,
where a real machine's host pads to `A[120]`. Both tests were rewritten to make the claim checkable,
one with a counting store and one with a hand-written padded identifier.

199 of 274 primaries are declared and all 64 definitions remain complete. **Every row of every
stream has now been either served or refused with a reason on the record**, so what a chapter does
from here is re-read a refusal rather than find a row - and two refusals have been overturned that
way already. 3,025 tests across 24 projects, no failures; package smoke test passes on net8.0,
net9.0 and net10.0; both sample modes end OK.

## 55. Streams 19 and 20 re-read, and two refusals argued from the wrong place

`37d10e4` - docs(recipes, catalog)

The first chapter with no row to serve, and it is the shape every chapter from here takes: every row
of every stream is already served or refused, so what is left is re-reading the refusals. Streams 19
and 20 were the largest block of them - 27 primaries - and neither yields anything. **Both stated
reasons were wrong.**

Both were refused as *rootless*: no vocabulary of their own. True of them, and true of five other
streams, and the working agreement already says provenance is not a veto - the same figure swept
stream 15 into this refusal and the item dictionary overturned it. So the figure was never the
reason, and these two had been sitting on it for twelve chapters.

**Stream 19's reason is one name.** `RCPNS`, the recipe namespace, is undefined, has no rival
spelling anywhere in the reference, and addresses every transaction in the stream: nine of its ten
primaries carry it, and the tenth is S19F1, which has no body because it is the request that asks
for the *list* of namespaces - and its reply is a list of `RCPNS`. Stream 19 is not a
worse-documented stream 15; it is a stream whose addressing is missing. (My own first draft of that
test claimed ten of ten and failed on S19F1, which is how the sharper statement was found.)

**Stream 20's reason is that its two serveable rows are already here.** The figure "stream 20: 2"
has been on the Recipes page since it was written and nobody had asked which two. They are:

```text
  S20F17/F18  Recipe Delete       RCPSPEC, RCPID -> RMACK   = S15F13/F14, served
  S20F33/F34  Directory Create    RCPSPEC -> RMACK          = S15F15/F16, served
```

Item for item, in order, with the same names. So this is the stream 18 situation again - one
capability, two stream numbers, serve one or the other - and stream 15's is the firmer because it is
whole: nine pairs against two of seventeen. There is a second reason and it is about what a routing
table *says*: declaring two rows of stream 20 would make the connection answer **S9F5** for the
other fifteen functions - "I do stream 20, but not that function" - where leaving the stream alone
answers **S9F3**, "I do not do stream 20". The first invites a host to keep asking. The guard that
was already asserting no stream 19 route now covers stream 20 as well, which is the decision as a
routing fact rather than a paragraph.

**One finding is new and it is the mirror of one that was not.** The rename being spelled three ways
- `RCPIDNEW`, `NEWRCPID`, and the `RCPNEWID` that only the dictionary uses - was recorded by the
stream 15 chapter as prose and is now asserted. The verify had never been looked at the same way:
`CHECKSUM` in streams 15 and 20, `CKSUM` in 19, `CHKSUM` in 21, and **the reference defines none of
the three**. So unlike the rename there is nothing to be a rival of and nothing to correct - it
simply never says what a recipe checksum is - and all three verify rows are refused under three
names for one reason, which until now was stated once per package and never in one breath.

Ten negative controls, all ten caught, and nine of them perturb the reference data rather than
library code - because that is where the rules this chapter asserts actually live. Defining `RCPNS`
breaks stream 19's refusal; making S20F17 carry one more item breaks the duplication claim; defining
a checksum under any of its three spellings breaks the last finding. The tenth routes S20F17 into
the recipe package and two tests notice.

No public API changed and no row was added: 199 of 274 primaries, all 64 definitions. 3,034 tests
across 24 projects, no failures; package smoke test passes on net8.0, net9.0 and net10.0.

## 56. Stream 17 re-read, confirmed, and the tie-break that was missing

`ea28053` - docs(catalog)

The first re-read that changes nothing, and the first that finds the refusal was already right.
Stream 17 turns out to be the best-argued refusal in the repository: four measurements in
`SecsCatalogTests`, one more in `SecsCatalogStream15Tests`, and the Catalog README arguing it at
length. So this chapter is a confirmation, and the honest report is that it adds three things to a
case that did not need rescuing.

**What the recorded verdict got wrong is its scope, not its conclusion.** "Stream 17 failed both
checks" is a verdict about a stream, and stream 17 is not one thing: four of its seven primaries are
the control job extrapolation those checks are about - `CJID`, `CJACK` and `CJSTATE` undefined while
`CTLJOBID` and `CTLJOBCMD` are defined, carry E94's six commands and are named by no row at all -
and the other three are a data collection plan and two tracing rows, which is E5's own subject and
one this repository serves. The dictionary measure had already found those two trace pairs clean;
what nothing had done was say why they still lose.

**The tie-break.** S17F9 carries S2F23's five items in S2F23's order, so it is the stream 18
situation - one capability, two stream numbers, serve one or the other - and the rule there is that
the firmer source wins. It does: **S2F23 is one of the reference's definitions where S17F9 is one of
its illustrations.** That comparison is new, and it is now the thing the refusal rests on rather
than a bare "it duplicates GEM's trace".

**The row that is not a duplicate, weighed.** S17F13/F14 is the one pair in the stream whose items
do not match a served row. Stopping a trace is still already here - S2F23 asking for no samples,
which `GemHost.StopTraceAsync` sends - so what it would add is a *reason*: `ACKA` arrives with a
table and `ERRCODE` and `ERRTEXT` beside it, where `TIAACK` has two codes and nowhere to put one.
That is the S1F19 argument, and it did let that row in. What differs is the cost of declaring the
stream, which is this chapter's general finding: **a routing table is a claim about the stream, not
about the row.** S1F19 is one row of a stream served almost entirely; this would be one pair of
seven in a stream whose other four primaries this very package documents as somebody else's
invention, and declaring it answers S9F5 for those - "I do stream 17, but not that function" - where
silence answers S9F3 and is true.

**And the last loose end of the TIAACK correction.** That chapter recorded `TRACK` as belonging to
streams 4 and 17 and never said what it is in each. It is a transfer *job* acknowledgement twice in
stream 4 - the half of that stream still refused, and refused on this very item - and a *trace*
acknowledgement once in stream 17, with no table either way. In stream 4 it at least sits beside an
`ERRCODE` and an `ERRTEXT`; in S17F10 it is alone with the trace identifier. So the name GEM reached
for is real and means two other things in two other streams.

The new test file holds only those three findings and names the five tests that already own the
rest, because a third file re-asserting `CJID` would be the duplication this repository avoids - the
first draft did exactly that and four of its seven tests were deleted. `ControlJobs` now has the
stream 17 routing guard that `Recipes` has for streams 19 and 20; it had only an unrelated
`S3F17` check.

Eleven negative controls, all eleven caught, and the distribution is the finding restated: eight are
caught by tests that were already there, and only the `S2F23`-is-a-definition assertion and the
`TRACK` row list needed the new ones. The eleventh routes S17F13 through object services and four
tests notice.

No public API changed and no row was added: 199 of 274 primaries, all 64 definitions. 3,037 tests
across 24 projects, no failures; package smoke test passes on net8.0, net9.0 and net10.0.

## 57. Stream 4's job half, and a refusal that was wrong three times

`218c5e4` - feat(material)

Stream 4 is served whole. Four pairs went in - S4F19 to S4F26 - and the refusal they had been
sitting under was wrong three times over, each time for the same reason: it was argued from the
message rows while the answer sat in the item dictionary.

```text
  given                                                    why it was wrong
  a transfer job has no state model in the reference        TRJOBMS names six states
  only S4F19 can mint a TRLINK                             S4F27 carries one and travels either way
  TRACK                                                    TRACK *is* defined - an A[n] with no values
```

**Untabled is not undefined**, and that distinction is the whole chapter. Every one of the twenty
item names across these four pairs is in the dictionary - no gaps at all, which makes this the only
capability in the package whose rows were clean from the start. The warning in CLAUDE.md that a
refusal's stated reason goes stale had *this* refusal as its worked example; the example went stale,
which is the best argument for the warning there is.

**What stayed true became a design rule.** `TRACK` has no values and `ERRCODE` has none either, so
S4F20 and S4F22 carry no tabled item and a host cannot read a verdict off them. That is a reason to
invent no verdict, not a reason to leave the rows out - carrying an undefined field is what this
repository does for every own gap, and a row is refused for an uninterpretable field only when that
field is the one the message turns on. What S4F19 turns on is its job and its link, and both are
defined.

**And the first draft got that wrong in the other direction.** `MaterialTransferJobResult` shipped
in my working tree with an `IsAccepted` reading nought from `ERRCODE` - which contradicted what this
very package says about the same item at the S4F33 it already serves: "untabled in the reference, so
nothing here interprets it". Re-reading the two remarks against each other is what caught it. All
three fields come back as they arrived now, `ERRCODE` is a **reason and never a verdict**, and the
rule is in CLAUDE.md with both sides of it: read a tabled item where the row has one, as
`GemExceptionAbortResult` does with `ACKA`; hand everything back untouched where it has none.

`MaterialTransferJobs` is a type of its own rather than more rows on `MaterialHandoff`, because
these four pairs are **directional** - three primaries are the host's and S4F23 is the machine's -
where that type's seventeen all travel either way and one list serves both ends. Putting them there
would have cost it the property its own documentation claims. So `AddMaterialTransferJobs` declares
what a machine answers and `AddMaterialTransferJobHost` what a host answers, which is the only such
split in the stream.

S4F25 is served here rather than left to the S2F39 added two chapters ago, because this package does
not depend on `Barbatos.SecsGem.Gem`: a machine doing material handoff and nothing else has no
S2F39 to fall back on. `GRANT` is `MaterialGrant` again - S3F16's enum, already asserted against the
reference's table - so one item still means one thing inside the package.

Eighteen negative controls, all eighteen caught. Two needed a second pass: one was my own
substitution leaving a variable unassigned, and one *hung* instead of failing, because removing
S4F25 from the declaration list left an undeclared primary waiting on a T3 the fake clock never
advances. That earned `MaterialPair.SentAsync` - the same bound `GemPair` grew four chapters ago,
for the same reason, in the second suite to need it.

203 of 274 primaries are declared and all 64 definitions remain complete. **Stream 4 now has
nothing left**, which makes it the eighth stream served whole. 3,055 tests across 24 projects, no
failures; package smoke test passes on net8.0, net9.0 and net10.0; both sample modes end OK.

## 58. Stream 7's command cancel, and the stream where the item list stopped discriminating

`91292f2` - feat(gem)

One of stream 7's six refusals falls and the other five are re-argued, because every one of them had
been stated as though the row's items were the evidence - and in this stream they cannot be.

**Nine of stream 7's rows carry the item list `PPID, PPBODY`, and six of those are served. Seven of
its primaries carry `PPID` alone, and six of those are served.** So "every item in this row is
defined" is true of all six refusals and discriminates none of them. That is new, and it is the
chapter: the measure that decided the other nineteen streams is silent here, and what decides
instead is whether the row's *name* names an action on its fields.

**S7F43/F44 goes in.** The refusal said cancelling "needs a register of commands in flight that
neither this library nor the reference has". The second half is true and the first is a confusion:
*this library* needs no register. S7F43 carries a `PPID` and an `RCMD` - item for item what S7F37
carries, which has been served since the stream 7 sweep - and whether a command can be stopped is
the machine's to answer. An application that starts long-running commands already tracks them,
exactly as it must for S7F37. The same error `TRJOBMS` exposed in stream 4 one chapter ago: an
argument about what an application must track, mistaken for one about what the row carries.

Two decisions in it are worth the lines they cost. It **refuses by default with `CannotPerformNow`
and not `DoesNotExist`**, because a machine tracking nothing in flight is not saying the command
never existed - it is saying it will not stop it, and a host choosing between waiting and giving up
needs those apart. And it does **not** check the command against the model, unlike S7F37's path: a
command withdrawn since it started still has to be cancellable, or a host is stuck with something
running that nothing can stop. It also gets its own handler rather than a flag on S7F37's, because
the item lists are identical and one line of dispatch is the whole difference between stopping a
recipe and starting one.

**The other five are refused better than before.** The matrix family is **write-only** - a send, a
load inquire and a verify, with no request and no directory anywhere in the reference - so a matrix
program could be stored and never read back, under a `PPID` that S7F5 would hand back as a plain
program, because the rows are item for item the plain ones. S7F13 also loses to S7F1 on the stream
17 tie-break: a definition against an illustration. S7F21's shape is six served rows' shape, so the
word "Reference" is all that is left and a handler would get an identifier and no action - S1F9's
position. And S7F35/F36 is a body whose two readings put different bytes on the wire, which is the
rule the stream 6 chapter named and this refusal predates.

Thirteen negative controls, all thirteen caught - but two of them **hung instead of failing**, and
the second one found the trap in the file built to catch exactly this class of mistake:
`GemReservedAcknowledgementTests.DriveAsync` awaited its host call unbounded, so a control that made
a host send the wrong function left the hand-built machine with nothing to answer and the run died
on a T3 with no summary. That is the fourth place this trap has turned up, so CLAUDE.md now carries
it as a rule rather than an anecdote: in a suite on a fake clock every await of a reply needs a
real-clock bound, and a control runner that counts "Failed: 0" must also notice a run with no
summary line. My runner did not, and reported both hangs as "found nothing".

`CMDA` is read at four sites now, which is a line in the drive file rather than a comment. The
declaration count caught the eleventh stream 7 primary, as it has in six of the last eight chapters.

204 of 274 primaries are declared and all 64 definitions remain complete. 3,067 tests across 24
projects, no failures; package smoke test passes on net8.0, net9.0 and net10.0; both sample modes
end OK.

## 59. Stream 15's rename, copy and lock, and the measure that reports a relation

`7c13e85` - feat(recipes)

Four of stream 15's eighteen refusals fall. They were refused on the rival-spelling measure, which
is the firmest kind of evidence this repository has - and the measure records two different things
while the chapter that read it took one of them for a verdict.

**`RivalSpellings` says, per rival, whether the definition being rivalled is one the messages
THEMSELVES use.** Four of the reference's eight rivals are that kind, and in three of those the
definition sits in the same body two positions earlier:

```text
    S15F19  RCPSPEC, RCPID, RCPIDNEW              RCPIDNEW extends the RCPID beside it
    S15F21  RCPSPEC, RCPID, RCPSPECDST, RCPIDDST  each extends the name two earlier
```

A name whose base is live and in the same message is a **modifier, not a misspelling**, and its
format is read off the row rather than chosen. `RCPIDNEW` has both relations at once - it extends
the used `RCPID` and is an exact anagram of the unused `RCPNEWID` - and **both candidates are an
`A[n]`**, so the rivalry puts no byte in doubt. A SECS-II body is positional; item names are
documentation and never travel, so the worst a wrong spelling can do to a rename is mislabel a
comment. The refusal's own fear - "get it backwards and a recipe is written under a name nobody
asked for" - was about a field that cannot be got backwards.

**The statistic it leaned on is measured over a population with one member in common with this
case.** Of the thirty pairs where the dictionary defines a name and that name plus a suffix, only
thirteen keep the format, which is worse than a coin flip and true. But **exactly one of those
thirty is ever named by a single message** - `SV` and `SVNAME`, in S1F8 - and it keeps its format.
The coin flip is about names that never stand beside each other, where a format has to be guessed
from the dictionary instead of read off the row. (The prose said twenty-five and eleven; it was a
count nobody had asserted. The figure is asserted now.)

**The lock is a third argument.** `RCPLOCKID` is a spelling of nothing - no anagram, no stem, no
base in the body, and the longest prefix it shares with any definition is `RCP`, which all
twenty-four recipe definitions share. So nothing is inferred and it travels as the encoded item
that arrived, through a `RecipeLockToken`, which is stream 13's answer rather than stream 8's. That
loses nothing here, and the reason is the rule:

> **An opaque field is safe when the end that must read it is the end that produced it.**

A lock token is minted by the machine in S15F24 and handed back to it in S15F25, so nothing in
between needs to know what it is. S15F49's `RCPOWNER` fails that test and stays out: the host would
choose the format and the machine would parse it, and `RCPOWCODE` is a `BOOLEAN` where a name would
be text. The two bodies needed no guessing either - S15F24 is S15F10's item for item and S15F25 is
S15F7's, both served here already, including what a refusal carries.

**And the measure has a second blind spot, which is what keeps the other fourteen out.** CLAUDE.md
already records that a definition extending a used name at the front is invisible to it
(`SPACK`/`RSPACK`). So is a **tail-divergent twin** - a used name and a definition sharing a long
stem and then parting, neither a prefix of the other. There are **ten**, seven of them recipe names,
and they are refusals rather than readings because the two candidates **differ**: `RCPATTRVAL`
against `RCPATTRDATA` is a list against text, since E39's `ATTRDATA` - which this repository does
serve - is any format at all; `RCPOWNER` against `RCPOWCODE` is text against a BOOLEAN. The
fourteen are now refused one of four ways, row by row in the README: a twin whose format disagrees,
an undefined field that IS the message, a reply whose nesting no served sibling settles, and a
checksum the reference defines under no spelling in any of the three streams that ask for it.
S15F35/F36 moved from the field to the shape - its only gap could be carried untouched, but no
served row here answers a request with a multi-item body carrying no acknowledgement, so there is
no way to read "nothing is selected".

The four new `IRecipeStore` members are **default implementations that refuse**, so a store written
against the nine still compiles - `IObjectProvider`'s arrangement, for the same reason. The
in-memory store's rules go from four to seven: a taken name is not written over, a locked recipe is
not changed, and a lock is released only by the token it was taken with. Everything a lock prevents
is that class's invention, because E5 defines the transaction and never says what it stops.

**Thirty-four negative controls, all thirty-four landing - three only after a fix, and all three
were real.** Two store guards were the same question asked twice, so a control against the second
found nothing: the lock's `ContainsKey` ahead of its `TryAdd` is gone, and the rename's arity guard
turned out to be an index guard rather than a redundancy. The third was a test watching the wrong
end - the equipment's refusal-carries-no-token clamp was masked by the host doing the same thing, so
that test now reads the wire, and a second test covers the host's half with a machine played by
hand.

**`[Fact(Timeout = n)]` is the blanket version of the fake-clock bound**, verified rather than
assumed: xUnit v3 races the test and reports a real failure, and it cancels the test's own token, so
it catches awaits inside the library as well as the ones a test can see. Every test in this
package's project carries it. That is the fifth chapter to meet this trap and the first to have a
measure that does not need remembering at every await site.

Also fixed, all left by earlier chapters: the host sample crashed in socket mode on S1F7, because
stream 1's chapter declared a status form in the in-memory half and not in the equipment sample; an
orphaned doc block in `GemEquipment` from the stream 7 chapter (CS1572); and four analyser warnings
in test projects, one of them a `.cs` file whose MIT header was wrong, which is a non-negotiable.

208 of 274 primaries are declared and all 64 definitions remain complete. 3,105 tests across 24
projects, no failures and no warnings anywhere; package smoke test passes on net8.0, net9.0 and
net10.0; both sample modes end OK.

## 60. Stream 1's last row, and the sweep that found two of three measures do not scale

`c7b75e1` - feat(gem)

Three chapters in a row produced a new measure and applied it to the one stream that produced it.
This is the sweep that applied all three to **every one of the 66 refusals left in the repository**,
and most of what it found is about the measures.

**Two of the three do not scale into verdicts.** `RivalSpellings` reads, because its relations are
exact - an anagram, or a prefix either way. The **tail-divergent twin** does not: it pairs a used
name with any definition sharing a long stem, and run mechanically it calls 27 of the 66 readable.
Half of those pairs are family members rather than spellings of one field - `RCPATTRVAL` against
`RCPATTRID` pairs a value with an identifier, and `RCPATTRNAME` against `RCPATTRDATA` pairs a name
with data. A twin **marks a place to look** and settles nothing, and a chapter that read it the way
this sweep first did would have reopened seven refusals it should not.

**The third does scale, and it explains a standing refusal that had been argued from a count.** No
blocked transfer is implemented here, and the reason on the record was that all seven of the
catalogue's block-transfer items are undefined - true, and equally true of a lock token. What
separates them is the direction: `BLKNUM`, `BLKEND` and `BLKSIZE` are written by the end that is
sending and read by the end that is receiving, which is the one thing an opaque field cannot be.
Stream 20's lock passes that test exactly as stream 15's does, and is refused for what its stream
claims plus an `OWNERID` the host would mint. S21F19's `CHKSUM` fails it the other way round: a
value the receiver must compute and compare cannot be carried untouched at all.

**One refusal falls: S1F9/F10, the material transfer status - and stream 1 is served whole, which
makes all seven gapless streams whole with no exceptions left.** It had two reasons and the sweep
found both wrong.

The first was that `TSIP` and `TSOP` are text with no table, named by stream 1 alone, so there is
no sibling to read a reading off. That is **`TRACK`'s mistake again**: both items are *defined* -
`A[n]` - and untabled is not undefined. Stream 4's job half sat behind the same error for nine
chapters. Carrying a field nobody wrote values for is what this repository does for every own gap.

The second is where the chapter had to think, and it is the better lesson: the subject is material
transfer, which `Barbatos.SecsGem.Material` and `Barbatos.SecsGem.Carriers` serve properly, so two
strings with no vocabulary would be an API with nothing behind it. **It loses to stream 17's
tie-break.** E87's storage port status, S3F21/F22, carries `PORTSTATUS`, which has **no dictionary
entry at all**, and Carriers serves that row by choosing a meaning and saying so. Two rows, one
job, and the firmer source wins - so the repository was serving the weaker of the pair and refusing
the better. **Ask what the row this one duplicates is made of before refusing it as a duplicate.**

So the vocabulary is the machine's, as it is there: `AnswerMaterialTransferStatus` at one end and
`RequestMaterialTransferStatusAsync` at the other, two strings carried untouched. Both empty is the
default and the only "no" the row has, because S1F10 carries no acknowledgement code - and
`IsEmpty` is about the whole answer, since one port named is a machine that said something.

**What the sweep confirmed, which is most of it.** Ten refused rows have no undefined item at all,
and after this chapter none of them is refused on an item: S6F25 and S7F35 on a shape, S7F11/F13/F15
on a family with no request and no directory, S7F21 on a name that names no action, S17F9/F13 on
what a routing table claims, S20F17/F33 on being rows served here under stream 15's numbers. Stream
7 is the extreme case and the reason the rule exists - all twenty-two of its pairs are gap-free, so
"every item in this row is defined" discriminated none of its six refusals. Stream 19's ten stay
out on `RCPNS`, which has no rival of any kind and addresses every transaction in the stream.

Twenty negative controls, all twenty landing - but **the tenth hung the suite instead of failing
it**, and it is the fifth time this repository has met that trap. Remove S1F9 from the equipment's
routing table and the host waits on a T3 the `FakeTimeProvider` never advances, so the run dies
with no summary and reads exactly like a control that found nothing. My own control runner had no
timeout on the test exe either, so it sat for fifty minutes. Both are fixed, and the fix is the one
the stream 15 chapter wrote down: **`[Fact(Timeout = 15_000)]` on every test in the GEM project**,
349 of them, with xUnit1069 suppressed in the `.csproj` and the reason recorded there. Control 10
landed on the first run afterwards. Three earlier chapters paid for this one await at a time.

The figures are pinned in `SecsCatalogMeasureLimitTests`, which is new, and in
`SecsCatalogGaplessTests`, whose S1F9 test now says why the row goes in rather than why it stays
out. `GemPair` gained the hand-played-machine hook `RecipePair` has had since stream 15, which is
the only way to test a reader against a shape this library tolerates and never writes.

209 of 274 primaries are declared - counted off the routing tables rather than carried forward, and
the count agrees with the arithmetic - and all 64 definitions remain complete. 3,116 tests across 24
projects, no failures and no warnings; package smoke test passes on net8.0, net9.0 and net10.0; both
sample modes end OK.

## 61. Stream 6's notification report, and how to break a tie about a body

`6968987` - feat(gem)

The last chapter swept all 66 refusals left in the repository and found that ten of them have no
undefined item at all, so nothing the dictionary can say will ever decide them: each is refused on
a shape, a name, or what a routing table claims. **This is the first of those ten to fall**, and it
is the one refused on a shape - which this repository had exactly two of.

**S6F25/F26, the notification report send.** Two items, `DATAID` and `CEID`, both defined and both
already read here. What was open is whether a report list follows them, because the reference
records this row **exactly as it records S6F16** - and S6F16 is served here carrying a whole event
report. Two served siblings, two shapes, and a body guessed wrong is unparseable rather than merely
uninterpretable. That refusal stood for seven chapters.

**The tie-break is to ask why the sibling's body exceeds its record.** S6F15 is the Event Report
*Request*, and a reply to a request for a report has to carry one: S6F16 is the only row of the
stream served carrying an `RPTID` its own record does not name, and that reason cannot reach a
primary, because nothing asks a primary for anything. Three rows of the stream carry S6F25's
record - F3, F16 and F25 - the only secondary among them is the explained one, and the primary
among them is S6F3, served as exactly those two items since the chapter that measured `DVNAME` and
`DVVAL`. So **compare a row with the sibling that plays the same part in its pair, and make the odd
one explain itself**; where nothing explains it the shape really is open, which is where S7F35
still is.

The second half of the measurement rules out a third reading. `RPTID` is the item that makes a
report list a report list, and this stream names it in seven rows - **S6F28 among them**, which is
S6F25's own family: the Notification Report *Data* row carries report identifiers and the reference
says so outright. A family that names `RPTID` where it means one is a family whose send does not
mean one, and the record that looked like it supported the third reading is the record that refuses
it.

**So the bytes are S6F3's and the row is still its own.** E5 gives the notification report its own
request - S6F27, served here - and its own enable, S6F29, which stays out because `NRED` is the
flag that row exists to carry and nothing defines it. A machine implementing that family announces
with F25 rather than F3, and which form to send is the application's, because the switch that would
choose it is the one message of the family this library cannot carry.
`GemEventReportEventArgs.Function` now separates four rows rather than three, and for the last two
it is the only thing that can: they are identical on the wire down to the item formats. Refusing
the row as a duplicate would have been S1F9's mistake again - ask what the row you are calling a
duplicate is made of.

**A control found a dead condition, and the fix is this class's own answer to one.** The gate was
copied from S6F3: the event must be declared, and the host must not have disabled it. But an event
the model does not hold can never be in the enabled set, because `GemEquipmentModel` answers S2F37
with `UnknownEvent` rather than enabling an identifier it does not know - so the declared half is a
condition that cannot change the answer, which is exactly what
`OnAnnotatedIndividualReportRequest` records about its own sibling a few hundred lines away. One
test here with the line that says why, and two controls in place of the one that found nothing: the
dead clause put in place of the live one, and the model made to call an unknown event enabled.

**And one control cannot land at all.** Renaming the host's S6F26 changes nothing any test can see,
because a message name never travels - no more than an item name does, which this repository has
had written down since the rival-spellings chapter. The equipment's name *is* observable, in the
one place a message has to come back as itself: the spool. So that assertion went in and the name's
control lands at the sending end, while the reply's is reported as what it is rather than left
looking like a weak test.

19 negative controls, 18 landing. 3,122 tests across 24 projects, no failures and no warnings;
package smoke test passes on net8.0, net9.0 and net10.0; both sample modes end OK. 210 of 274
primaries are declared and all 64 definitions remain complete.

## 62. Stream 7's formatted directory, and the item measure that was not spent

`15be471` - feat(gem)

The sweep two chapters ago found ten refusals with no undefined item anywhere in them, and said
nothing the dictionary can say will decide them. **Two of the ten were refused on a shape and both
have now fallen, so that kind of reason is gone from the repository.** The stream 6 chapter broke
the first by asking why a sibling's body exceeds its record. This one breaks the second by asking a
question the sweep had ruled out: not *whether* a row's items are defined, but *which item the row
names*.

**S7F35/F36, the formatted process program directory.** The reference has three directory requests
and they are the same row three times - S7F7, S7F19 and S7F35, each with **no items at all**. Two
of the three replies are recorded as `PPID` and nothing else. The third is recorded as `PPID` and
`PPBODY`. So either the reference abbreviated and a formatted directory is a list of names like its
siblings, or it answers with every formatted program whole - two readings that put different bytes
on the wire, which is what the row was refused for.

**It answers with the programs.** `PPBODY` is named by nine rows of stream 7, seven of them served
here, and in every one of the seven the item is the program itself - never a name, never absent.
Three of the seven are the formatted rows, where this library writes `PPID`, `MDLN`, `SOFTREV` and
a list of `CCODE` commands under that one recorded name, because the formatted half of the stream
is structure by definition. So the record speaks at this row and is silent at its two siblings, and
**the silence is evidence about them, not about a row that speaks.** (`PPBODY` is also *defined* - a
`B` with no length - which the first draft of this chapter had wrong and a test corrected.)

**And the other reading would have refused the row rather than shaped it.** A formatted directory
of identifiers alone does the job S7F20 does; S7F20 is one of the reference's definitions where
this row is one of its illustrations, and the firmer source wins. That tie-break would have thrown
the row away - which is the argument backwards, because the reference wrote the row anyway. **A
reading that makes a row redundant is a reading to doubt.**

The capability is real and was missing. S7F19 is not per-format and is answered for both halves of
stream 7 at once, so until now nothing here let a host ask which of a machine's programs are
structured, let alone fetch them in one message. `ListAsync` and `LoadAsync` were already on
`IGemFormattedProcessProgramStore`; the row needed no new store method, and S7F35 goes in
`FormattedProcessProgramMessages` rather than beside S7F19, which is the one place the two
directories part company.

**This end writes one reading and reads two**, since the nesting is an inference: a machine that
answers with a single unwrapped program is understood too, and that cannot be confused with a
directory of exactly four, because a program's first item is text where a directory's is a list -
`One_unwrapped_program_is_read_too_and_four_wrapped_ones_are_not_mistaken_for_one` drives both.
Entries that read as neither are counted and logged rather than guessed at, because S7F36 carries
no acknowledgement item: a machine using the reading this chapter rejected looks, from here, like
an empty directory and a warning saying how many entries it could not read.

**Two stale citations, both found by grepping the row rather than by looking for them.**
`SecsCatalogStream7Tests` still called S7F43 refused, with the reason the stream 7 chapter had
already overturned - it needs "a register of commands in flight", an argument about what an
application must track. And `IGemFormattedProcessProgramStore`'s remarks still said S7F33 "is not
implemented rather than guessed at" because the reference flags it representative; S7F33 has been
served for chapters, and that reason is exactly the one this chapter needed to be no veto. Both are
rewritten rather than deleted.

**The host sweep earned its keep again.** `The_host_can_send_every_primary_the_equipment_declares`
failed the moment the equipment declared S7F35, with "No GemHost method sends S7F35" - the same way
it caught S1F9 two chapters ago. A sweep written against the declaration rather than against a list
somebody maintains is a sweep that cannot go stale.

18 negative controls, all eighteen landing. 3,130 tests across 24 projects, no failures and no warnings; package smoke test
passes on net8.0, net9.0 and net10.0; both sample modes end OK. 211 of 274 primaries are declared,
stream 7 is at eighteen of its twenty-two, and the four left out are the matrix family and the
reference send.

## 63. Stream 7's matrix family, and the four readers nobody had driven

`a223e64` - feat(gem)

**S7F11, S7F13 and S7F15 - the process program matrix, stream 7's third capability.** Refused for a
dozen chapters on two reasons, and both were answered by one decision. Stream 7 is now twenty-one of
its twenty-two primaries, with S7F21 the only row left out.

**The first reason was that a matrix "could be written and never read".** The family has a send, a
load inquire and a verify, and no request and no directory anywhere in the reference - so a matrix
goes up and nothing brings it back. What that refusal had actually measured was whether any row of
the family has a *name* containing Request or Directory. **S7F15 says Verify, and a verify is a
read**: the host holds the bytes already, so what it needs answered is not "send it back" but "do
you hold these". This library serves exactly that row for the plain half at S7F9 and for the
formatted half at S7F27, and values it in both places. A capability with no read-back at all has
also been here since stream 10, where `IGemTerminal` has one method and nothing reads a terminal.

**The second was that the rows are item for item the plain ones**, so a matrix would be stored under
a `PPID` that S7F5 hands straight back as a plain process program. That is true of a *shared* store
and it is a fact about the store rather than about the rows. The matrix is its own capability now,
with its own interface, its own in-memory store and its own opt-in list - and S7F5, S7F19 and S7F31
have never seen it. `A_matrix_is_in_no_directory_no_availability_answer_and_no_program_request`
makes that objection impossible rather than arguing it would not happen. So **a duplicate body is a
reason to separate the stores, not to refuse the rows** - and once they are separate, S7F13 and
S7F1 no longer do one job, which is what the firmer-source tie-break had been applied to.

Three methods on the interface, because the reference gives the family three transactions. No
`ListAsync` and no `DeleteAsync`: there is no matrix directory and no matrix delete, so a host that
wants one gone sends another.

**A test caught a bug the sibling store had predicted in a comment.** The first draft wrote
`LoadAsync` as `TryGetValue(id, out var body) ? body : null`, whose type is `byte[]` - so the null
takes the implicit conversion to `ReadOnlyMemory<byte>`, becomes an **empty** memory, and is wrapped
in a non-null nullable. "No such matrix" reached S7F15 as "a matrix of zero bytes" and the verify
answered `LengthError` where it owed `NotFound`. `GemInMemoryProcessProgramStore` records that exact
trap at its own `LoadAsync`, in a comment written chapters ago, and this chapter walked into it
anyway: **copying a sibling means copying its fix, not its shape.** The comment is now in both
files.

**And counting the reader sites found four that had never been driven.** Adding two `ACKC7` readers
and one `PPGNT` reader meant recounting, and the count was wrong in the docs as well as in the
suite: `ACKC7` is read at seven sites and three were driven; `PPGNT` at four and one was driven. The
four undriven ones are the plain verify, the formatted verify, the availability question and the
formatted load inquire - each added by a different chapter, each passing every comparison, because a
comparison looks at the enum and the table and not at the call. **None of them was wrong.** What was
missing was the proof, and `GemReservedAcknowledgementTests` now drives all eleven.

**The constructor took a sixth optional capability, and the paragraph that said not to do that has
been rewritten rather than ignored quietly.** It used to say the next one wants a record of
capabilities instead; the reason this chapter appended anyway is that a capabilities record changes
a public constructor - an `[Obsolete]` overload and every caller moved - and riding it along with
three rows of stream 7 would make one change reviewable as neither. The record is now overdue rather
than next, and the remark says so.

Two stale counts in the Gem package's API reference went with it: `ProcessProgramMessages` was
described as ten pairs and has had eleven since the command cancel, and the `ACKC7` site count was
one short of the readers that existed.

21 negative controls, all twenty-one landing. 3,139 tests across 24 projects, no failures and no warnings; package smoke test passes
on net8.0, net9.0 and net10.0; both sample modes end OK. 214 of 274 primaries are declared.

## 64. S7F21 re-read and confirmed, on the dictionary instead of an analogy

`4f45511` - docs(catalog, gem)

The third chapter in a row to re-read a stream 7 refusal, and the first of the three that implements
nothing. **S7F21 stays out, and both halves of the reason it had been given are replaced.** Stream 7
is twenty-one of twenty-two, and the one row left out now has a reason argued from the reference
rather than from a comparison that had gone stale under it.

**The measure was wrong about what the name is missing.** It said S7F21's name "names no action on
the row's fields", where S7F43's does. But the name is *Process Program Reference Send*: the verb is
`Send` and there is nothing wrong with it. What has no second instance anywhere is the **object**.
Of the reference's 524 row names, **exactly two say Reference** - this row and its own
acknowledgement - so there is no sibling row to read the word off, where the matrix family served
last chapter had three rows to read its verb off. So ask whether the name's object has a second
instance, not only whether the name has a verb.

**And the dictionary wrote a name for the idea, then never put it on a wire.** `PDEREF` - a
reference to a process definition element - is defined as text and named by **no message at all**,
one of the 213. The only item whose name contains REF and is actually carried belongs somewhere
else entirely: `REFP` is a wafer map's reference point, in stream 12. So the vocabulary for a recipe
reference exists in the reference and nothing carries it, while the row that says Reference carries
a bare `PPID`.

**The second half of the refusal was a comparison that has since been served.** It ended "the same
position S1F9 is in - a pass-through whose meaning nobody states would be an API with nothing behind
it", and S1F9 went in four chapters ago when somebody read `TRACK` properly. It is not this row's
position, and the difference is what the comparison hid: **S1F10 answers with two items of data**,
so a host sending S1F9 gets content back and the machine reports rather than acts. S7F22 carries one
code.

Which is the rule worth keeping: **a row answered by nothing but an acknowledgement has to name what
it does**, because the acknowledgement is the whole of what the host gets back. Serving S7F21 would
mean answering `ACKC7` 0 - done - to an instruction this library cannot perform, where S9F5 says "I
do not do that function" and is true. That is the same distinction the spool draws between S9F5 and
an `RSDA` of 1.

The company the row keeps is also sharper than it was. Seven of stream 7's primaries carry `PPID`
alone, and splitting them by what answers them puts six into three kinds and S7F21 into none:
**three** are requests whose reply carries the answer, **two** are news the machine sends unprompted,
and **one** is the delete, whose name says what it does to the store. S7F21 is the only one the host
sends that is answered by an acknowledgement alone.

16 negative controls, all sixteen landing. 3,140 tests across 24 projects, no failures and no warnings. Nothing in `src/`
changed except the Gem package's README, so there is no new API and the figures are unmoved: 214 of
274 primaries are declared, and stream 7's last row is refused on the record rather than by
omission.

## 65. Stream 15's current recipe, and the size a shape argument needs

`622818b` - feat(recipes)

Stream 15's fourteen remaining refusals, read row by row rather than as a list. **One falls -
S15F35/F36, the current recipe - and the other thirteen are confirmed**, each against the measures
the last six chapters produced. Fourteen of twenty-seven pairs now, and 215 of 274 primaries in the
repository.

**What it is for is the argument that served S6F27 and S7F35.** The package has served the select
since it shipped and had no way to ask what is selected, so a host that restarts could set a machine
up and never read it back - and sending S15F31 again changes the selection rather than reporting it.
`RecipeInMemoryStore` has cleared its selection on delete since that class was written, with a
comment naming the host that would otherwise be told the machine is set up to run something deleted.
Until this row went in, nothing could be that host; `A_deleted_recipe_stops_being_the_selected_one_where_a_host_can_see_it`
is that comment's first test.

**It was refused on a shape, and a shape argument needs a size.** The refusal had two halves and
both were measured correctly:

- no row this package serves answers a request with a multi-item body carrying no acknowledgement -
  true, and S15F36 is still the only one;
- so there is no row to read a nesting off and no way to read "nothing is selected".

The first half scopes the sibling to the wrong place. A nesting comes from a *served* sibling and
need not be in this package: **S7F6 is an identifier and a second field, flat**, recorded exactly as
this row is, and `Barbatos.SecsGem.Gem` has served it since stream 7 went in. The second half is
answered by five served rows in three packages - **a reply with no acknowledgement item says no with
a zero-length body**, which S7F6, S7F26, S6F16, S6F20 and S6F28 all do. A refusal that says there is
no way to read "no" has to count those first.

Which leaves the rule with a size attached: **a flat body of two items has one reading, where a list
of entries has as many readings as there are nestings.** That is why stream 15's directory and
revision history are still out on their shapes while this went in.

**`RCPVER` is carried untouched, and the direction it travels is worth the line.** The machine writes
a version and the host reads it, which is what keeps S15F49's `RCPOWNER` out - so `RecipeVersion` says
why that is not the same case. An owner is a field the far end must *parse* to act on, and its two
readings put different bytes out. A version is a label: a host prints it or compares it for equality,
and neither needs a format. That is `V`'s position in stream 6, carried untouched in six rows. The
dictionary's one version item, `RCPVERS`, is an `A[n]` that no message names - and S15F45 needs *two*
distinct version formats from it, which is why the revision compare stays out and this does not.

`IRecipeStore` is fourteen methods, the fifth of them defaulted - and the first whose default is not
a refusal, because S15F36 has no code to refuse with. `RecipeInMemoryStore` reports no version at
all, which is honest rather than incomplete: nothing in stream 15 *sets* a recipe's version, so a
store holding only what the wire gave it has none.

**The thirteen confirmed.** Each was re-read against the newest measures and each held: `CHECKSUM`
is defined nowhere under any of its three spellings; `RCPATTRNAME`/`RCPATTRVAL` have unused rivals
saying `A[n]` where E39's served `ATTRDATA` is a list; `RCPSTATE`'s only twin is a `U1[1]` with no
code table, so even taking the spelling there are no states to report; `RCPEXIST`, `SPACEAVAIL`,
`SPACETOTAL` and `AUTOSEL` are each the whole of what their row is for; `VALACK` is an anagram of
`VLAACK`, whose table is real and whose row is S2F46, so reading it imports another row's
vocabulary; `CMPRESULT` is a verdict with no table; and the directory and the history are lists
whose nesting nothing settles.

A paragraph of CLAUDE.md written two chapters ago said **no refusal anywhere rests on a shape any
more**, and that was an overclaim: it was true of the gap-free rows the sweep had measured, and
stream 15 had three shape refusals on rows that carry an item gap as well. It says the narrower
thing now, and names the two that are left.

Two stale counts went with the chapter: the Recipes README said eleven of thirteen replies carry one
`RMACK` where ten of fourteen do, and the store's method count was thirteen in four places.

17 negative controls, all seventeen landing - two of them re-aimed after one broke the build and one matched twice. 3,148 tests across 24 projects, no failures and no warnings; package smoke test
passes on net8.0, net9.0 and net10.0; both sample modes end OK.

## 66. Stream 20 re-read a second time, and two of its own reasons moved

`7c50156` - docs(catalog, recipes)

Stream 20 stays out. **Three of the reasons it was given have changed, and the one it now rests on
is a single argument rather than a mix** - which is the point of re-reading a refusal that has
already been re-read once.

**Its readable rows are three and not two.** S20F17 and S20F33 are item for item the delete and the
namespace create `Barbatos.SecsGem.Recipes` already serves, and that was the finding of the first
re-read. **S20F15 joins them**, and it is readable without being gap-free: `NEWRCPSPEC` and
`NEWRCPID` are each a name the dictionary *does* define with a word in front, sitting in the same
body two positions earlier - which is `RCPIDNEW`'s position exactly, and `RCPIDNEW` has been served
since the chapter that read the rival measure properly. The measure sees neither pair, because its
relations are anagram and prefix and these extend at the **front**: the `RSPACK`-against-`SPACK`
blindness, which means the reading comes from the row and not from the measure.

**And the sentence saying a rival makes a refusal firmer is gone**, because two chapters overturned
it for the identical cases: `RCPIDNEW` is served, and `RCPVER` is carried untouched at S15F36 as of
last chapter. Of stream 20's three rival-spelled gaps only `RCPSTATE` still stands, and for the
other reason - its twin `RCPSTAT` is a `U1[1]` with **no code table**, so the two readings differ
and one of them is a number with no meanings.

**The third row is not a duplicate, and saying so is what makes the refusal honest.** S20F15 carries
two namespaces where S15F19 carries one, so a recipe can change its name *and* its namespace in one
transaction; stream 15 cannot do that in one, because its rename stays inside a namespace and its
copy leaves the original where it was. A host does it as a copy and a delete, both served.

What the single transaction would add is **atomicity** - and that is the one thing its reply cannot
report. `RMACK` has a single refusal code, so a host told `Rejected` cannot learn whether the source
is still there. **The advantage is unobservable on the wire**, which is `ACKC7`'s missing mismatch
code in another stream.

So the verdict rests on the routing table alone: three of seventeen primaries, where declaring the
stream turns an honest S9F3 into an S9F5 for the other fourteen functions and invites a host to keep
asking. **And the gap count decides nothing either way** - eighteen of stream 20's thirty-four rows
carry an undefined name against twenty-two of stream 15's fifty-four, so the stream this repository
serves has *more* gapped rows than the one it refuses. That figure is also a correction: a test name
here said fifteen.

16 negative controls, all sixteen landing - one re-aimed after it broke two of the catalogue's own
invariants instead of the assertion it was aimed at, because the count it attacked is of odd
function numbers and marking a secondary primary does not change one. 3,148 tests across 24
projects, no failures and no warnings; package smoke test passes on net8.0, net9.0 and net10.0.
Nothing in `src/` changed except the Recipes package README, so the figures are unmoved: 215 of 274
primaries are declared.

## 67. The fifty-nine refusals as one partition, measured and pinned

`35a7ec5` - test(catalog)

Seven chapters have each re-read one group of refusals, and the list of what is left had never been
written down in one place. **This is that list, and it is a partition**: every primary this
repository does not serve appears exactly once, under the one measure that decides it. A row with
two reasons is filed under the one that would still refuse it if the other were answered - which is
the lesson of the refusals that fell, because in every one of those the weaker reason was doing the
work.

**215 of the reference's 274 primaries are declared**, both figures measured off the catalogue and
the routing tables rather than carried forward, and the other fifty-nine split seven ways:

| the measure | rows |
| --- | --- |
| the field the row turns on is undefined | 9 |
| the undefined field is written by one end and must be understood by the other | 9 |
| a rival or a twin gives it a second reading, and the two put different bytes out | 4 |
| the body is a list of entries whose nesting no served row settles | 2 |
| the name's object appears nowhere else, and the reply is only an acknowledgement | 1 |
| every field reads, and what keeps it out is what declaring its stream would claim | 24 |
| one undefined name addresses every transaction of the stream | 10 |

**Twenty-five of the fifty-nine carry no field this library cannot read** - the twenty-four stream
claims and S7F21 - so what is left is two kinds of claim and not a backlog. Eleven of the twenty
streams hold them; the other nine are served whole. The gap-free rows among the stream claims are
S17F9, S17F13, S20F17 and S20F33, and S20F15 is readable without being gap-free.

**What each entry carries is the name that decides it**, and that is what makes the table checkable
rather than a set of labels: for the four item measures the test asserts the name is one the
reference never defines *and* that the row it is cited for actually carries it - in the primary or
in the reply, since a reply's gap refuses the pair as surely as a primary's. S21F9's entry was
wrong on the first run and the test said so: the block transfer request carries `BLKSIZE` where its
send carries `BLKNUM`.

**Two controls had to be re-aimed, and what they found is worth the line.** The per-stream lists are
the table against a constant, so renumbering a row cannot break them - only the whole-stream count
ties to the data, which is why the control had to add an eighth primary to stream 17 rather than
move one. And renumbering a served row is caught by the test that checks the GEM layer's
declarations against the catalogue, not by this file: **the declaration half of the partition is
asserted package by package**, where each one already has a test that its own leave-outs reach no
routing table. The class remarks say so rather than leaving it implied.

12 negative controls, all twelve landing. 3,154 tests across 24 projects, no failures and no
warnings; package smoke test passes on net8.0, net9.0 and net10.0; the sample ends OK. Nothing in
`src/` changed except two READMEs, so the figures are unmoved.

## 68. A recipe store that outlives the process, and the rule the spool had no need of

`144cbb5` - feat(recipes)

`RecipeFileStore` is the item the Recipes README had been listing under what is not here yet, and
the second store here that is **durable through an implementation rather than through a snapshot** -
so it gets no `Capture`/`Restore` pair either, which makes that a pattern rather than the GEM
spool's exception. The shape is `GemFileSpool`'s and so are its reasons: one file per recipe rather
than one log, written through, renamed into place, and adopted on the next open.

**What it had to add is a rule the spool had no need of: identity belongs inside the record and not
in the file name.** A spooled message is the machine's own; a recipe is named by the host, and
`RCPID` is an `A[n]` nothing constrains. So a file name is a sequence number and nothing else, and
that buys two separate things. No name a host chose is ever part of a path - `CON`, `NUL.recipe`,
`a/b\c`, `../escape`, `abc` against `ABC`, a single space and `ETCH 7` are eight ordinary recipes in
a test rather than eight defects. And because the name says nothing about which recipe the file
holds, a rename and an overwriting save are each **one atomic rewrite of one file**, so a recipe can
never have two records for a later start to choose between.

**The three rules of "State that outlives the process" apply to a store and not only to a state
machine**, and the one that bites is the second: a download grant is a transaction in flight, so
nothing is written for it and `GrantedCount` is zero on every open - an S15F5 answered and an S15F7
that never came ends the way an interruption ends, and the host asks again. The recipes, the
namespaces, the locks and the selection are all what a host told the machine, so all four come back.
The judgement stays in the reading, too: a lock or a selection naming a recipe that is no longer on
the disk is dropped on adoption, where filtering at the write would have hidden the rule in the
file.

**The lock is written as the encoded item it arrived in**, which `RecipeLockToken.FromEncoded`'s own
remark had already anticipated - "the way back in for a store that wrote its locks to disk". A store
that wrote the text would have chosen a format for a name the reference never defines, which is what
this package refuses to do with `RCPOWNER`. One consequence had to be worked out rather than copied:
the mint counter restarts with the process where the locks do not, so a token of a number alone
would collide with one a host is still holding, and whoever held the first could then release the
second. The recipe is in the token now, and the pair cannot repeat while it is locked.

**And the selection is a record rather than the nullable tuple it wants to be**, because
`CurrentAsync` and `SelectedId` read it without the gate - the questions that only read are meant to
cost nothing here - and two references beside a bool are not read atomically. A torn read could
answer S15F36 with a recipe that is not in the namespace asked about.
`RecipeInMemoryStore.Selected` needs none of that: a `Recipe` is already one reference.

Four ways into one registration now, which is `DeclareSpooling`'s arrangement in the GEM package:
`AddRecipeEquipment()`, `AddRecipeFileEquipment(directory)`, `AddRecipeEquipment<TStore>()` and
`AddRecipeEquipment(store)`. The routes are the same whichever store answered, and a second copy of
`HandledMessages` in a second overload is a list that can fall behind the first.

**The equipment sample seeds through the transactions and asks first**, which a durable store makes
necessary - there is no `Add` back door - and the effect is worth more than the tidiness: a
restarted machine comes back to the state the host sample expects, so a **second** host run against
a restarted equipment ends OK where stream 15's part of it used to report UNEXPECTED. Verified by
hand as well as by the suite: equipment up, host over a socket, equipment killed with
`taskkill /F`, four files on the disk, equipment up again logging "1 recipe(s) in 1 namespace(s)",
host over the socket again, OK.

17 negative controls, all 17 landing, and two of them paid for themselves. **One found a test gap
rather than a bug**: removing the selection clear from `DeleteAsync` failed nothing, because the
adoption guard drops a selection whose recipe is gone - so the durability assertion had been doing
both jobs and therefore neither, and the live store is asserted now. **One had to be re-aimed, and
the re-aiming is the finding**: never writing the namespaces file does not break the wire test,
because a namespace that holds a recipe comes back off the record. Only an *empty* namespace needs
the small file, which is what the other test says.

25 new tests; 143 in the package and 3,179 across 24 projects, no failures and no warnings. Package
smoke test passes on net8.0, net9.0 and net10.0 - with a new check that needs two stores over one
directory, which no in-memory store can be asked for. Coverage is unmoved at 215 of 274 primaries:
this chapter declares no new message.

## 69. The other three transfer stores, and one mechanism under all four

`390e4fb` - feat(controlprograms, datasets, itemtransfer)

Streams 8, 13 and 21 each had a store that said "anything that must survive a restart writes its
own". They have one now - `ControlProgramFileStore`, `DataSetFileStore`, `ItemFileStore` - and the
chapter is mostly about what the four of them share and where each had to differ.

**The mechanism is one compile-linked file, `src/Shared/DurableRecordDirectory.cs`.** Write through
under a temporary name, commit with a rename, name the file by a sequence number and nothing else,
adopt the directory on the next construction. It is **shared source rather than a package because no
one of the four may depend on another**: they sit side by side on Hsms, and the only package all four
could take it from is the transport, which has no business holding a file format -
`SecsSerializationRegistration` is the same arrangement for a related reason. The argument for
sharing rather than copying is not taste: the first draft of `RecipeFileStore.TryDelete` caught
`IOException` where `GemFileSpool`'s catches `UnauthorizedAccessException` too, which is a read-only
file throwing out of a transaction in one store and not the other. **The spool keeps its own copy on
purpose** - it is a queue with a head, a capacity and an overflow policy that never parses a record
to know what it holds, where these four parse every record on the way in because the key is inside
it.

**A record is a list of fields and an optional payload, which is what lets one format serve four
stores.** A control program is an identifier and a revision, a data set a number and a declared
length, a recipe a namespace and an identifier, an item an identifier, a type, a length and any
number of attributes: no fixed header fits all four and a count plus length-prefixed fields fits
each. A field's meaning is its position, which is what a SECS-II body is, so the record mirrors the
message it came out of. The **tail** is the one field written straight from the caller's memory
rather than copied in beside the others, for the large-object-heap reason the spool gives, and
whether a record has one is a byte in the header - which stream 21 needs, because an item that was
listed and described and never sent is a record with **no** payload rather than one with an empty
payload.

**`RecipeFileStore` moved onto it in the same chapter rather than keeping its own copy**, which is
what makes this one mechanism and not two. Its 143 tests and its 17 controls passed unchanged, which
is better evidence for the shared file than three fresh stores with three fresh suites: the
truncation, the duplicate records, the sweep and the identifiers a file system would mangle are all
exercising the shared code now.

**What each store writes down differs, and in every case the question is which end said it.** The
grants - stream 8's single anonymous one, stream 21's per item - and stream 13's open are
transactions in flight, so none is written and all three read zero on every open. Stream 13 is the
sharp case: between an S13F1 and the data there is **a declared length and no data set**, because
S13F3 carries no length, and that number is written *with* the payload or not at all - a record
whose length field disagreed with its own payload would be a machine reporting S13F16 figures it
cannot stand behind. It is also the only store that is deliberately tidier than its in-memory
sibling, in two ways that no host can see: `Count` is what is on the disk, and `CloseAsync` forgets
a declaration the in-memory store keeps for the life of the process with nothing behind it.

**Two of the three found something the stream cannot do.** Stream 8 has **no row that names a
program**: S8F3 is anonymous, so a named control program can only come from the store's own
`AddAsync` and nothing a host sends will ever create one. Stream 21 has no row that sets an
**attribute**: S21F3 only asks. So `AddAsync` on those two is not the convenience `Add` is on an
in-memory store - it is the only door, and a durable store without one could serve only what was
already on the disk. A test pins the sharper consequence of stream 8's gap: **the boot program is
write-only over the wire**, because the only name it has is this library's convention for a slot and
`TryReadId` reads an empty `CPID` as a body that names nothing. The machine has the firmware either
way.

**And one claim in a remark had to be corrected, which is the part worth keeping.** `ItemFileStore`'s
remarks said a store keeping attribute values as live items would hand out a buffer that had gone
back to the pool. Probing it found nothing: a list does dispose its children, but only a *pooled*
payload owns anything to release, so a short attribute survives being put into a reply and disposed.
The remark now says what is true - the hazard needs a value past
`SecsCodecOptions.PooledPayloadThreshold` - the test asserts the property that is actually testable
(a value this store hands out is the caller's to dispose and the next request answers anyway), and
`ItemInMemoryStore.Add` now documents the lifetime it has always required. A remark is part of the
API and has to be as true as the code.

17 negative controls, all 17 landing, and the two that found nothing first are both findings.
**One was the control's aim**: relaxing the record's length check from `==` to `<=` catches nothing,
because a truncation makes the declared tail *longer* than what is there rather than shorter - the
control has to make the reader take what is left. **One was a gap in the tests**: dropping the
boot-program clause from stream 8's capacity check broke nothing, because the limits test never
holds a boot program while it is at capacity, which is the only case the clause exists for. That
case has its own test now, and the control lands on it.

Four ways into each registration and one declaration behind them, which is `DeclareSpooling`'s
arrangement in the GEM package. The equipment sample now keeps all four stores in directories and
seeds through the store API, asking first - so a restarted machine comes back to what the last host
left. Verified by hand as well as by the suite: equipment up, host over a socket (OK), `taskkill /F`,
four directories on the disk, equipment up again adopting 2 programs, 2 data sets, 2 items and 1
recipe, host over the socket again, **OK**.

35 new tests; 3,214 across 24 projects, no failures and no warnings. Package smoke test passes on
net8.0, net9.0 and net10.0, with a new check that needs two stores over one directory per package -
which also proves the shared source reached all four packed assemblies, since a `Compile Include`
that resolved in the repository and not in the package would fail at the first record. Coverage is
unmoved at 215 of 274 primaries: no new message is declared.

## 70. Stream 7's three stores on a disk, and the code nothing ever sent

`dc2f0b3` - feat(gem)

Process programs are the most used transfer in this stack and the one whose stores had no durable
version: `GemInMemoryProcessProgramStore` has said since it was written that real equipment wants
its own, and there are now three - `GemFileProcessProgramStore`,
`GemFileFormattedProcessProgramStore` and `GemFileProcessProgramMatrixStore`. The mechanism is
`src/Shared/DurableRecordDirectory.cs`, which the Gem package links as the **fifth** assembly to do
so, and which makes each of these about rules and framing rather than about files.

**Three things are this stream's own.**

**The grant is computed, not remembered.** S7F1 asks for room and the answer is worked out from what
is held, so stream 7 is the one durable store here with nothing in flight for a restart to end - and
a machine that comes back says `AlreadyHave` for a recipe it still has. That is S7F1 doing its job,
not a fault, which is why the host sample now accepts either answer and says so: insisting on `Ok`
would be insisting the machine forget what it was sent.

**A formatted program is written down as the body S7F23 carries.** The in-memory store's remarks had
said structure would be *easier* to persist than bytes; it came out the other way round - bytes are
one field and a payload, where structure needs a nesting - so the honest format for structure is the
one the standard already defines, written and read by the codec that does it for the wire. The
alternative was a second format for the disk kept in step with the first by hand. A record whose
item is not the shape the codec reads is refused rather than mangled, which is the codec's own rule,
and the refusal now logs *which* of its two it is: a body of the wrong shape and a body carrying a
`CCODE` this version does not represent are different disks, and the second is what a later version
would write.

**The extension is load-bearing.** Records are `.processprogram`, `.formattedprogram` and `.matrix`.
All three are an identifier and a payload and nothing else distinguishes them, so a store pointed at
another's directory would otherwise adopt its programs and answer S7F5 with them - the matrix
chapter's separation, which is about stores, carried onto a disk where the same mistake is available
again and quieter. Two tests pin it from both sides: three stores over one directory keep their
records apart, and a store pointed at the wrong one finds nothing.

**And writing a second implementation found a code nothing in the repository ever sent.** `ACKC7`
code 3 is `MatrixOverflow`, the one code in that table belonging to the matrix rows rather than the
plain ones; the member had been in the enum since the sweep that matched every enum to its table,
and `GemInMemoryProcessProgramMatrixStore` answered the generic `PermissionNotGranted` at capacity,
so nothing sent it. **Both stores answer it now**, the plain store keeps the generic refusal because
code 3 is not about it, and a test drives the matrix one over the wire - a code that is right in an
enum and never sent passes every comparison of an enum against a table. That is the mirror of the
reserved-code rule, and the rule it adds is: compare what a new implementation answers with what its
sibling answers, member by member.

**A delete the disk refuses is a refusal.** `PermissionNotGranted` is the nearest honest code -
`ACKC7` has nothing meaning "I could not" - and the program keeps its place in the index so the
store and the disk agree, where reporting `Accepted` would have the next open quietly bring it back.
Testable rather than merely stated, because holding the record open is enough on Windows.

**The spool's own copy of the mechanism was re-read, since linking the shared file into this package
is what made the old reason stale.** The structural half holds: a spool is a queue with a head and a
capacity that never parses a record, so the keyed-record layer is no use to it. What that never
covered is the atomic write and the directory scan, which are identical and now duplicated inside
one assembly. The measured obstacle is small and real - the spool's partial extension is
`.spooling`, a **public const**, and its partial path *replaces* the record extension where the
shared write *appends* one - so reusing it means parameterising the shared write or changing a
published constant, for no change in behaviour. The duplication stays with that as its reason
instead of the hand-wave, and the note says the move is the parameter and not the constant.

18 new tests; 3,232 across 24 projects, no failures and no warnings. 13 negative controls, all 13
landing, two of them on claims that needed a test written before they could be checked at all.
Package smoke test passes on net8.0, net9.0 and net10.0, with a new check that resolves the three
registrations from the packed assemblies, restarts each store and confirms each finds nothing in the
others' directories - which also proves the shared source reached a fifth package. Both sample modes
end OK, and the equipment sample now keeps all eight of its durable stores in directories: verified
by hand twice over a socket, with `taskkill /F` between the runs and `AlreadyHave` on both halves of
stream 7 afterwards. The host sample sends a plain recipe now as well as a formatted one, because
the chapter's main store had nothing demonstrating it.

## 71. Service programs that outlive the process, and results that do not

`2c90fb2` - feat(gem)

`GemFileServiceProgramStore` was the last store in this repository that kept what a host sent and
lost it on a restart. **Nothing a host sends this library is held only in memory any more**, which is
a claim worth keeping true: the next store added here is the one that breaks it.

The text is easy and the chapter is not about it. `SPD` is an `A[n]` - the reference defines it,
which is why a service program is text here where a control program is bytes - so the record is an
identifier and that text, and the mechanism is `DurableRecordDirectory`'s like the other seven.

**What this store had to decide is what a run is.** The programs come back and the **results of a run
do not**, because a result is what the machine *produced* by running code and a restarted machine
has run nothing: answering S2F9 out of a file would be claiming a run that never happened. The host
sends S2F7 again, and the program is still there to run. The in-memory store already made the
smaller version of that argument - it clears a program's results when the program is replaced,
because they are the output of code that is no longer there - and a restart is the same argument one
step further. `ResultCount` is zero on every open and a test drives the whole round: run, restart,
no results, run again.

Two more things are not durable and for a different reason each. **`Run` is not state**: it is the
machine's own wiring, supplied on every start like the directory, so
`AddGemFileServicePrograms(directory)` leaves it refusing - a machine wired that way holds programs,
hands them back and lists them, and answers S2F7 with an error, exactly as the in-memory store does
by default. And `RunAsync` **reads the text off the disk** rather than from anything it remembers,
so a restarted machine runs the program it actually holds.

The equipment sample now keeps its service programs in a directory and has the runner set `Run`,
which is where that delegate belongs: a container cannot supply it. That also fixed a quieter
problem - the sample had built the store by hand with no logger, so its adoption line went nowhere.
It reads **"1 program(s) and no results"** on the second start now, which is the chapter in one line.

And the host sample's service program section **used to run only in its single-process mode**. It is
in the common path now, so a socket run drives S2F1, S2F3, S2F7, S2F9 and S2F11 against the
equipment sample for the first time - which is where the interesting half shows. One expectation of
mine was wrong there and the code was right: `GemHost` reads an empty S2F10 as `null` rather than as
an empty string, and the distinction is worth having, because a program that ran and printed nothing
answers with an empty one.

10 new tests; 3,242 across 24 projects, no failures and no warnings. 9 negative controls, all 9
landing - including one that makes `_results` static, which is the mistake the durability claim is
actually about, and one that **found a log assertion nothing was really asserting**: deleting the
store's own warning broke no test, because `line.Contains("7")` was being satisfied by the GUID in
the temporary directory's name, which the shared record directory logs beside the file it could not
read. Fixed here and in the data set store's twin, and written down - treat any assertion a stray
hex character could satisfy as no assertion at all. Package smoke test passes on net8.0, net9.0 and net10.0, with the Gem check extended
to all four of that package's durable stores and asserting that a second store over one directory
reports no results. Both sample modes end OK, and the socket pair was driven twice with `taskkill /F`
between the runs.

## 72. The spool takes the shared write, and two reasons are replaced by measurements

`d663c01` - refactor(gem)

Three things, and all three are a reason being corrected rather than a feature being added.

**The spool shares the bottom half of `DurableRecordDirectory` and not the top.** Its own paragraph
said it kept a whole copy because it is structurally a different thing - a queue with an order, a
head, a capacity and an overflow policy that never parses a record to know what it holds, where the
seven keyed stores parse every record on the way in. That is true of the **record format**, which
stays the spool's own: a twenty-four byte header and its own reader, and none of the field-and-tail
framing. It was never true of the **atomic write and the directory scan**, which are identical, and
which the Gem package had been carrying twice since it linked the shared file. The spool now takes
`Records()`, `PathFor`, `Delete` and `WriteAtomicAsync`, and is eighty-three lines shorter. The line
worth drawing: **the disk mechanics are shared, the record format is not.**

The move cost exactly what the previous re-read predicted, which is the argument for writing a
rejected move down rather than deleting it: `GemFileSpool.PartialExtension` is `.spooling` and
**public**, so the shared directory took an optional `partialExtension` parameter instead of the
constant being changed, and `WriteAtomicAsync` takes a `ReadOnlyMemory<byte>` prefix so a caller
framing into a rented buffer can hand over the used part - which is what the spool does, and what
keeps its `ArrayPool` use intact. One consequence is visible on a disk and nowhere else: a partial is
named by appending, so it reads `<sequence>.spool.spooling` where it used to read
`<sequence>.spooling`. Both shapes are swept, because the sweep is a pattern on the extension, and
there is a test for each - the older one being what a directory written by an earlier version
contains. The spool's existing suite passed unchanged throughout, which is the proof the move was
byte-for-byte.

**A capabilities record for `GemEquipment` is no longer called overdue, because the chapter that went
to write one measured it and stopped.** The hazard that paragraph was reaching for - six adjacent
nullable parameters a caller could transpose - **is not there**: they are six different interface
types, so swapping any two is a compile error, and the one caller that passes them positionally is
checked like anybody else. What a record would really buy is that the *next* capability becomes a
property rather than another parameter; what it costs is two constructors for ever, one `[Obsolete]`,
and an ambiguity - the new fourth parameter would be a `GemEquipmentCapabilities?` where the old is a
`TimeProvider?`, so a three-argument call or a literal `null` would not resolve and the capabilities
would have to be required. Not refused; worth doing the day a seventh capability arrives. The remark
says what was measured so the next chapter does not re-derive the part that was wrong.

**And the full-suite run found a flake eight tests in four packages were carrying.** A Recipes wire
test failed once in a 24-project sweep and passed six times alone, and the shape says why: the pair
helpers enqueue `(stream, function)` in the route *before* calling the end under test, so a test that
waits for `Asked.Count > 0` and then asserts a warning is asserting something the handler may not
have written yet. The suite won that race for months. **Wait for the thing the assertion reads** -
every one of those eight waits now has a second after it, on the log's own count. It is the sort of
defect only a loaded full-suite run can surface, since each file passes on its own however often it
is run, and it is written down as a rule.

3,243 tests across 24 projects, no failures and no warnings; one new test (the partial's new shape is
litter too). 6 negative controls, all 6 landing, three of them after being re-aimed at the test that
actually owns the claim. Package smoke test passes on net8.0, net9.0 and net10.0. No public API
changed except `GemFileSpool.PartialExtension`'s documented meaning, which now says where in a
partial's name it appears.

## 73. All 524 rows audited against the reference, and the invariant nobody had pinned

`0fffac8` - test(catalog)

Every row and every dictionary entry compared against the reference the table was
built from: whether the row exists, which way it travels, primary or secondary,
which function answers which, the item list - and each item's type, length, coded
values and the wording of every meaning.

520 of 524 rows and all 375 entries agree. The four that do not are the S6F11
fault already corrected and pinned, plus the S6F1 and S6F2 rows it displaced,
which is one mistake and not four. So the data was right, and the chapter is what
the audit had to compute by hand to find that out.

SecsCatalogPairTests pins three invariants that were guarded nowhere. The sharpest
is that a reply travels the opposite way from its primary, across all 250 pairs:
every direction assertion in the suite had named its own rows, so a control that
reverses one reply failed nothing at all before this file and fails exactly one
test of 213 now. The other two are that a row with no reply is a primary (the
stream 9 test generalised, 24 of them in four streams) and that no row names one
item twice.

Three stated reasons are replaced rather than deleted:

- The S6F11 correction rested on "our code works". It now has a second witness
  that does not: the reference's own dictionary puts SMPLN and STIME in S6F1 and
  ACKC6 in S6F12, and its message table hands out two names twice each. The
  reversed reading leaves two tabled definitions named by no row.

- S6F23's RSDC was left alone as "my reading of E30 against theirs". The reference
  has no reading to be against - its notes say RSDC and RSDA were inferred as
  stream 12 wafer-map fields, row not confirmed, and no row names either. What
  keeps the row is narrower and about the row, not the items.

- TIAACK's two codes were read as a rival reading of E5 that the GEM layer
  overrules. The note on the entry says the meaning was inferred from the item's
  name, and inferred as "Track-In Acknowledge", where S2F24 is Trace Initialize
  Acknowledge. A placeholder, not a rival.

And the audit's own finding, recorded in the Catalog README: the reference hedges
151 of its 375 entries in prose the data file cannot carry, 33 of them while
giving a full table of values. The hedge is deliberately not imported, because a
per-item flag would make the other 224 look verified. Read the note at the source
where a decision rests on one entry.

24 projects, 3247 tests, 0 failures. No packaged file changed shape, so the
package smoke test was not re-run.

## 74. The routing-table measure is retired, and twenty-four rows get a name

`ca91e0d` - refactor(catalog)

"A routing table is a claim about the stream, not about the row" held twenty-four
of the fifty-nine refusals - every primary of streams 17 and 20 - and was the one
measure in the partition that had never been re-read as a measure. Reading its
rows one at a time dissolves it.

Two things killed it. It was true of every partially served stream here:
HsmsConnection picks S9F5 over S9F3 on the stream being known, so a machine
serving stream 15 answers S9F5 for thirteen of its twenty-seven pairs and nobody
calls that a claim. And it could not be stated without a ratio - one row of a
stream served almost entirely against one pair of seven - where a refusal here
states a name.

Every one of the twenty-four has a name now:

- Five of stream 17's turn on CJID: undefined, carried by seven rows of stream 17
  and nothing else, so it addresses every control-job transaction exactly as
  RCPNS addresses stream 19. S17F7's DCID is its whole body. The stream 17 test
  file had been saying this about DCID for chapters while the partition filed the
  same row under its stream.
- Eight have their job done already by a better-documented row here: S17F9 and
  S17F13 against S2F23, and six of stream 20's against the stream 15 rows the
  Recipes package serves - four item for item, and three of those plus an RCPVER
  that S15F36 already carries untouched.
- Ten turn on a name an item measure had already decided: RCPATTRVAL's twin
  three times, a directory that is a list of entries, CHECKSUM, an OWNERID the
  host mints, RCPLOCK, RCPSTATE, NOTIFYENABLE and CHANGETYPE.
- S20F15 is the one row in the repository refused because what it adds cannot be
  seen: a rename that also moves, atomically, where RMACK has one refusal code,
  so a host told Rejected cannot learn whether the source survived.

The row the measure was really carrying is S17F13, and its name is the
acknowledgement. The S1F19 precedent is the same "it can say why" argument and it
did let that row in - because S14F2, the row S1F19 duplicates, carries no
acknowledgement item at all, so ERRCODE and ERRTEXT were the difference between
silence and an answer. S2F24 carries one, and what this repository puts on a wire
for it is E30's six codes with five distinguishable refusals, not the two of a
dictionary entry the reference says it inferred from the item's name. So the
addition is free text over five named refusals.

Three stale figures in the partition file itself, all now measured rather than
stated:

- "Twenty-five of the fifty-nine carry no field this library cannot read"
  counted reason labels and had never been checked against an item. Twenty of
  the twenty-four carry an undefined name; five of the fifty-nine are gap-free,
  and they are S7F21, S17F9, S17F13, S20F17 and S20F33.
- "Four of them are whole" - three streams are refused whole.
- "The gap-free five are S17F9, S17F13, S20F17, S20F33 and S20F15" - S20F15 is
  not gap-free and S7F21 is.

Two measures replace it and the working agreement had already stated both: a
firmer row does the job (8 rows) and the addition is unobservable (1). A measure
the agreement states and the record cannot file is a measure that gets
re-derived, which is how twenty-four rows came to be filed under a stream. Both
new measures are checkable: a firmer-row citation must name a real primary in
another stream that is not itself refused, and an addressing name must reach
every pair this file files under it.

No row is overturned and nothing new is served - every one of the twenty-four
has a reason, and four of them now have a better one.

24 projects, 3249 tests, 0 failures. Five negative controls, each landing on its
own test: a firmer-row citation pointing at a refused row, one pointing into its
own stream, an addressing name cited for a row that does not carry it, a row
moved to a measure whose name it lacks, and S14F2 given an ERRCODE - which
breaks the new argument in three places, one of them a test that already pinned
the same fact.

## 75. The addressing measure held fifteen rows and holds one

`7c00ccd` - refactor(catalog)

"The addressing is missing" became the largest bucket in the partition when the
last chapter moved five rows into it, and it had never been read as a measure.
RCPNS is undefined and addresses all ten of stream 19's pairs; CJID does the
same for stream 17's control-job four. Both facts are true, and neither is a
reason, because each name has a defined item to be read against.

The reference writes SIX ROW NAMES IN BOTH stream 15 and stream 19 - Recipe
Directory Request, Recipe Upload Request, Recipe Download Send, Recipe Verify
Request, Recipe Delete Request, Recipe Validate Request - and in every one of
the six the undefined RCPNS stands in exactly the slot the defined RCPSPEC
stands in. That is how stream 8 read CPBODY's format off PPBODY's slot, and the
working agreement says to check it before inventing anything. Nobody had, for
two chapters - and SecsStreamAnchoring's own remarks had said "it is evidence
and not a verdict", with stream 8 as the example. CJID goes the same way:
CTLJOBID is the dictionary's own control-job identifier, a defined A[n] that no
row names.

Stream 19's ten re-file per row. Four are rows this repository already answers
under stream 15's numbers - S19F1 lists namespaces where S15F1 does, S19F5
uploads where S15F9 does, S19F7 downloads where S15F7 does, S19F11 deletes
where S15F13 does. S19F9 carries the recipe checksum under its third spelling,
CKSUM, which the reference defines under none of its four. S19F17 and S19F19
report the RCPSTATE their rows turn on, as the refused S15F33 does. S19F3,
S19F13 and S19F15 are lists of entries whose nesting no served sibling settles.

Stream 17's control-job four move to a ninth measure that the working agreement
had already stated as the subject-matter check: THE STANDARD IS CONTRADICTED.
The bodies are stream 16's with PJ rewritten to CJ, S17F1 builds a control job
from a PJID where E94 builds one from its material, and the only two
control-job items the dictionary defines are named by no row at all. All three
facts are in the catalogue, so the measure is checkable rather than a reading of
E94 - which is why it is a box and not a paragraph this time. That makes twice
that a rule stated in a README with nowhere to be filed turned into a mis-filed
row.

S17F7 is the one row left on the measure: DCID is its whole body, undefined,
named by stream 17 alone, and no row anywhere else carries either of its row
names, so there is no slot to read it off.

Three reasons withdrawn, all of them this repository's own:

- "A library implementing stream 19 would be choosing the undefined vocabulary
  over the defined one." Item names never travel - a body is positional - so a
  vocabulary is a choice of comment, not of bytes. Read the other way the same
  fact is what retired the refusal.
- "S19F11 is a delete where S15F11 is a verify, so that is a recipe deleted when
  a host asked to check one." The stream number is in every header, so nothing
  in the reference can make a correct router do it. It is a real hazard and an
  implementation one, which RecipeHostingTests already pins shut and
  SecsStreamNameClash states correctly as a library that picked one and guessed.
- "OwnGaps: nothing anywhere to read them against", in six places including the
  public API reference. An own gap means no other stream names it and no
  definition carries it. RCPNS is an own gap with six sibling rows.

Both measures that named a stream rather than a row have now collapsed -
thirty-eight rows between them - so: a measure that names a stream rather than a
row is the one to re-read next.

Nothing new is served. Every one of the fifteen has a reason and fourteen have a
better one. Nine measures, counts asserted: 15, 12, 7, 6, 1, 12, 1, 4, 1.

24 projects, 3251 tests, 0 failures. Five negative controls, each landing on its
own tests; the fourth - renaming stream 19's directory row so it no longer
matches stream 15's - also fails an anchoring test nothing in this chapter
touched, which is the row-name correspondence corroborated from a file written
two chapters before anybody needed it.

## 76. S6F29, because a flag in a defined boolean's slot needs no code table

`f2e0ebe` - feat(gem)

"The field the row turns on" was the largest measure left in the partition at
fifteen rows, and reading it with the question the last two chapters sharpened -
what stands in the gap's SLOT - answers both ways. This is the first chapter here
that takes a row OUT of the refusal table rather than moving it between measures.

S6F29 Enable/Disable Notification Report is served. The reason it was refused is
one true half and one that does not follow: NRED is the flag that row exists to
carry, and nothing defines it - but S6F29 is S2F37 item for item, same order and
same direction, and S2F37 is served here, so NRED stands where the defined
BOOLEAN CEED stands. A flag read as a boolean needs no code table to be told
from its opposite. That is the CPBODY-off-PPBODY's-slot move applied to a flag.

What it buys is a switch this repository had documented as missing. The
notification family had its send and its request and no enable, so
SendNotificationReportAsync's own remarks said "which form to send is the
application's to choose, because the switch that would choose it is the one
message of the family this library cannot carry". A host now disables the
notification form per CEID and that method answers false, while
SendDiscreteVariableDataAsync keeps going. Three gates where there were two.

Every declared event starts notifying. The reference gives no default and there
is no configuration flag for one, so starting empty would have switched off a
capability already served; a control that starts it empty fails eight tests,
seven of them older than this chapter.

And the slot question answers AGAINST the other stream 6 refusal, which is the
sharper half. S6F21 is S6F11 item for item, so CELLNAME's slot is not empty
either - it holds RPTID, a U4, and a U4 is not what a thing called CELLNAME can
be. A slot that contradicts the item's own name has told you nothing. That is the
one place in the repository where this question refuses a row, and the two rows
had been read identically for chapters.

Three more of the fifteen move, none of them served:

- S20F29 to a firmer row, citing S6F29 - the row this chapter served. Its
  NOTIFYENABLE is S2F37's and S6F29's two items with the order swapped.
- S20F31 to a firmer row, citing S6F11. Its CHANGETYPE reads off RMCHGTYPE, the
  RM family's own change type: a defined U1 with four code values that names no
  row. The sweep of the 44 tabled-but-unused definitions had filed that one under
  "capabilities nothing here has", which is circular - nothing here had the
  capability because the row carrying its undefined twin was refused.
- S15F39 to producer and reader. RMSPACE gives SPACEAVAIL and SPACETOTAL a format
  by the CTLJOBID route; what nothing gives them is a UNIT, and that is fatal
  where stream 21's LENGTH was not - there the store reports a count it was
  handed, here the machine mints numbers the host does arithmetic with.

So the partition is 216 declared and 58 refused, nine measures: 11, 13, 7, 6, 1,
14, 1, 4, 1.

Two defects found while implementing, both of the kind this repository has rules
for:

- The new ACKC6 reader was written with a fold boundary of 2, a value
  GemReportAcknowledgement has no member for. ACKC6 names zero and reserves 1 to
  63, so the boundary is 1. This is the FIRST site in the package that reads that
  item - every other ACKC6 here writes one, because the host is the end that
  acknowledges a report - and the per-site rule caught it on a brand new reader
  rather than an old one. GemReservedAcknowledgementTests has its line.
- GemEquipment.HandledMessages was documented as "the twenty-four core pairs" and
  holds thirty-four. The figure had been stale for nine rows because nothing
  asserted it. GemHostTests pins it now: a figure in a document and no figure in a
  test is a figure that goes stale, which this repository knew about its reference
  data and had not applied to its own.

24 projects, 3257 tests, 0 failures. Six negative controls, each landing on its
own tests - and control 6, which removes the route, is also the trap this
repository has found five times: the equipment answers S9F5, the host waits on
T3, and [Fact(Timeout = 15_000)] turns what would have been a hung run into
seven red tests. Both sample modes run; the socket mode skips the in-process
section by design, as it does every other one.

## 77. The recipe attribute pair, because a SECS-II item carries its own format

`004a9f0` - feat(recipes)

"Two readings, different bytes" held seven of the fifty-eight refusals and the
working agreement had already said its basis does not scale into verdicts: a
tail-divergent twin marks a place to look and settles nothing. Reading its rows
one at a time retires it outright.

Its claim was true. RCPATTRVAL is undefined and has two candidate readings that
disagree - the RCP family's own RCPATTRDATA is a defined A[n] and E39's ATTRDATA
a defined L[n] that ten rows name, three of them served here. Text against a
list.

And it decides nothing wherever this library never has to choose, because a
SECS-II item carries its own format. The value a host sets at S15F29 is stored
whole and comes back at S15F27 as the item it was sent as: nothing picks a
reading, and the host that reads an attribute is the host that wrote it. That is
DSDATA's answer in stream 13, ITEMDATA's in stream 21 and this package's own
lock token's. The name beside it needed the other route - RCPATTRNAME reads off
RCPATTRID, a defined A[n] that names no row, which is how CJID was read.

So S15F27/F28 and S15F29/F30 are served, sixteen of stream 15's twenty-seven
pairs:

- IRecipeStore gains GetAttributeAsync and SetAttributeAsync as default-refusing
  methods, so a store written against the old surface still compiles. The value
  crosses the interface as a SecsItem, because a signature taking a string or a
  byte[] would be choosing one of the two readings on the caller's behalf.
- Attributes are part of the recipe: a delete drops them, a rename takes them
  along, a copy gets a copy. The reference says nothing about any of the three,
  so the rule is the store's and is stated rather than left to be found - and it
  is one rule, not three.
- A locked recipe refuses an attribute, like every other mutation here.
- RecipeFileStore puts them INSIDE the recipe's own record: two fields and then a
  name-and-value pair each, so setting one is a single atomic rewrite and a
  restart can never find a recipe without its attributes. The reader takes an
  even count of at least two, so a directory written before attributes existed
  still reads - which a control checks by demanding exactly two again.

Four rows re-filed and the measure is gone:

- S20F5 and S20F7 to a firmer row, now that stream 15's pair is served. S20F7 is
  S15F29 item for item; S20F5 adds an RMACK that S15F28 lacks, and that is not
  the S1F19 difference - S1F20 could say WHY where S14F2 said nothing at all,
  where RMACK has one refusal code and says only THAT, which S15F28 already says
  with a zero-length value.
- S15F51 and S20F1 to producer and reader. A NAMESPACE attribute has no set
  anywhere in the reference, so the machine would be minting a value the host
  must parse - and there the two readings really do have to be chosen between.
  That is RCPOWNER's position at S15F49, the other way round.
- S15F43 to the field the row turns on. VALACK's anagram VLAACK has a real table
  and a real row, S2F46, which Barbatos.SecsGem.Gem serves - so the definition
  belongs to a variable limit acknowledgement. A code with no values is a number
  whatever its format, which is the one kind of gap self-description cannot
  rescue.

Partition: 218 declared, 56 refused, eight measures - 12, 15, 6, 1, 16, 1, 4, 1.
Three chapters have now re-read a measure and all three moved rows out of it;
two stream-level readings collapsed and this one is the first to retire a
row-level measure entirely. The rule it leaves: ask whether anything has to
choose before counting two readings as a reason.

Also replaced, because the chapter made them wrong: S15F39's refusal, which said
SPACEAVAIL and SPACETOTAL have no format - RMSPACE gives them one and nothing
gives them a UNIT; and the Recipes README's "four reasons", which is three now.

24 projects, 3267 tests, 0 failures. Six negative controls, each landing on its
own tests - the first of them forces the value to text on the way out and fails
exactly the test that says a list goes out as a list. Both sample modes run and
the one-process mode prints the finding: OWNER is ASCII, LIMITS is a List of 2.

## 78. The recipe directory, because a nesting comes from a served sibling

`3088c38` - feat(recipes)

The shape measure held six of the fifty-six refusals and now holds none. It had
already lost twice without anybody going at it on purpose - S6F25 and S7F35 were
each refused because no served sibling settled a nesting, and each is served - so
the only question left was which served row plays the same part in the same kind
of pair.

For a recipe directory that row is S7F36, the formatted process program directory:
a list of entries, one per program, each entry being its row's items in order and
ending in a nested list of the group that repeats. S15F4 is that with a recipe's
columns - RCPID, RCPVER, LENGTH and then the attribute pairs - and every one of
its five items was already carried in this package, so the nesting really was the
whole of what was left.

S15F3/F4 is served, seventeen of stream 15's twenty-seven pairs. The attribute
pair inside each entry is written by the same code that writes S15F28, so the two
rows cannot drift apart. RecipeFileStore answers out of its index, which now
carries the body length beside the sequence number: both are facts about one
record, and reading every file to measure one would undo the reason that store
holds no bodies.

Five rows move and the measure is retired:

- S19F3 and S20F3 are S15F3's one item under S15F3's own name, so they join the
  eleven of stream 20 and the seven of stream 19 that a firmer row refuses.
- S19F13 and S19F15 are stream 15's attribute rows under the other of the two
  spellings the dictionary writes - it defines RCPATTRID/RCPATTRDATA and
  RCPPARNM/RCPPARVAL, all four A[n] and all four named by no message. S19F13
  names no parameter, and what it asks for is what S15F4 now carries per recipe.
- S15F47 keeps a reason that is not a shape: S15F48 is three flat items, which is
  S1F12's shape, and what refuses it is the third column - an RCPATTRVAL with no
  RCPATTRNAME beside it, one unnamed value per revision that no row ever sets.

Partition: 219 declared, 55 refused, seven measures. Three have now been retired
outright and all three went the same way, by being read one row at a time.

And writing a second reader of the attribute pair found two real defects in it,
both about who owns a SecsItem:

- RecipeCodec.AttributeBody put the store's own item straight into S15F28, and the
  reply disposed it on the way out - so the first host that read an attribute
  destroyed it.
- TryReadAttributeSet handed the arriving item to the store, which kept it past
  the transaction that owned it, where TryReadRecipeBody two methods away had been
  copying for exactly that reason.

What hid both for a chapter is the format: an A[n] decodes into a string that owns
nothing, and every test of the pair set text. Only an array format above the
codec's 1 KiB pooling threshold borrows a buffer. The new test drives a 4 KiB B[n],
reads it after churning the pool by hand, and sets two values because ArrayPool
keeps one buffer per bucket in the returning thread's own slot.

The package smoke test had also been red since the S6F29 chapter, on a consumer
check that listed stream 6 rows against one end when S6F21 travels from the other.

24 projects, 3281 tests, 0 failures. Ten negative controls, each landing on its
own tests. Both sample modes run; the smoke test passes on net8.0, net9.0 and
net10.0.

## 79. The owner and the namespace attribute, because producer and reader asks who must READ

`6762ae3` - feat(recipes)

The largest measure in the refusal partition read one row at a time. "Producer and reader" held
sixteen - an undefined field may be carried opaquely when the end that must read it is the end
that produced it - and it holds twelve. The rule is right; it was being applied as refusing any
undefined field that crosses from one end to the other, and those two claims come apart wherever
nothing has to read the field at all.

RCPOWNER is named by exactly ONE row in the whole reference. So no message anywhere asks who owns
a recipe and E5 never says what owning one prevents: no parser depends on the format, the store
keeps whichever item arrived - a name, or the BOOLEAN its unused rival RCPOWCODE suggests - and
the application decides what ownership means. That is the recipe lock's own position, where the
standard defines the transaction and leaves its consequences out.

S15F51 was refused because a namespace attribute has no set row, so the machine would be minting
the value. Stream 21's item attributes have no set row either - ATTRDATA appears in one row of
that stream and it is the reply - and Barbatos.SecsGem.ItemTransfer serves the get with the value
coming off its store as an item the application put there. The machine mints nothing.

So stream 15 serves nineteen of twenty-seven pairs, and the eight still out are refused two ways:
five turn on a field nothing defines, and three need a value only the machine could produce - a
checksum it must RECOMPUTE, where stream 7's three verify rows send the whole body and are served;
a quantity with no unit; and S15F48's third column, a value with no name beside it where both
served attribute replies carry the pair. That last line is where the measure now falls.

Stream 20's two moved to a firmer row rather than out, which is the other half of reading a
measure per row: OWNERID is read back at S20F26, so it is not a producer-and-reader field either -
but S20F21 is S15F23 with that one item added and S20F26 is refused for the field it turns on.
The partition is 221 declared, 53 refused, and the largest measure is now a firmer row at
twenty-two.

Two things the implementation had to decide. The owner goes in a side file rather than in the
recipe's record, because a record is two fields and then a pair per attribute - an even count,
which is what lets this version read a directory an earlier one wrote. And a namespace attribute
is NOT written down at all: no row sets one, so it is not what a host told the machine but the
application's own wiring, supplied on every start like the directory path - the reason the service
program store leaves its Run delegate out of its records.

Also found, in a 24-project sweep: SubsystemWireTests had both of its log assertions waiting on
the harness's Asked queue rather than on the log the assertion reads. That package was missed by
the sweep that fixed eight such waits elsewhere, and the race showed up once in twenty-four
parallel runs.

24 projects, 3298 tests, green on net8.0, net9.0 and net10.0. Package smoke test green on all
three. Twelve negative controls, each landing on its own test - and two of them corrected the
tests first: SecsItem.B over an array the test owns borrows nothing however large it is, so only
an item the CODEC decoded can prove a lifetime.

## 80. A store's own ATTRDATA went into S21F4, and a sweep of the other twenty-six

`8dce613` - fix(itemtransfer)

The recipe chapter found two SecsItem ownership defects while writing a second
reader of one pair, so both were looked for in every package here. The reply half
is in exactly one more place: ItemTransferCodec.AttributeBody put the item a store
handed it straight into S21F4, and HsmsConnection disposes a reply once it has
been sent. The same two E39 items, the same hand-off, one package along.

What makes this one worth more than a one-line fix is that the hazard was already
WRITTEN DOWN, and aimed at the wrong party. ItemInMemoryStore.Add's remarks said
an attribute past the pooling threshold "would go back to the pool after the first
S21F3 and be lent out again on the second" and asked the caller not to dispose it
while the store held it - a lifetime no caller could honour, because the reply
doing the disposing belonged to the library. ItemFileStore's remarks said the same
thing and called itself "safer, though the margin is narrower than it looks". So a
stated reason can be right about the bytes and wrong about whose job it is, which
is a second way for one to go stale: not out of date, but mis-addressed from the
start.

The copy goes in the codec and not in the two stores shipped here, because
IItemStore is public. A store an application writes cannot be made to keep bytes,
and the body builder is the one place every store's answer passes through on its
way to a message - the same argument the recipe fix rests on, which is why both
packages now read the item the same way.

Nothing else carries an item it did not make, and the reason is one sentence three
times over: a store that keeps what a host sent keeps BYTES. DataSets has
DataSetPayload, Objects has ObjectAttributeStore - which wrote the rule down first,
and whose EchoListBody already copied the one body that echoes a request -
ControlPrograms copies CPBODY with ToArray, Recipes keeps its lock and version
encoded, and all eight durable stores go through DurableRecordDirectory. Gem
carries items at twelve public surfaces and states at each which end owns what: a
variable's Read returns a fresh item the message takes, a constant's Write is
handed one it must not keep, a remote command's parameters and every received
report, trace sample and unformatted datum are views whose life is the handler,
and TraceRun disposes the group it is filling. Material, WaferMap, Carriers,
Substrates, ControlJobs, ProcessJobs, Subsystems and PerformanceTracking carry no
opaque item at all - every body they build is made of parsed values - which is why
the four object providers on stream 14 are safe without having to say so.

The KEEPING half has no second instance, and not because anything guards it:
stream 21 has no row that sets an attribute, so Add is the only door and nothing a
peer sends ever reaches one. The one thing a peer does send whole is ITEMDATA, and
ItemPayload.From has copied it to bytes since the package was written - there is no
borrowing route for it to take, which is why there is no test here for it.

Two things said in a place a store's author will read them. IItemStore.Attributes-
Async and IRecipeStore.GetAttributeAsync now state the ownership rule themselves:
whatever a store hands back stays the store's, the codec copies it into the reply
and disposes nothing. It was in the codecs' remarks, where nobody implementing an
interface would look - and each interface has two implementations that answer it
differently, one keeping a live item and one decoding fresh, which is fine once the
rule is stated and was a trap while it was not.

And one cost, recorded because it is a consequence rather than a defect: a store
that holds bytes decodes a fresh item per request, the codec copies it, and the
fresh one is read once and dropped, so the rented buffer behind a large attribute
is never handed back. Decoding unpooled would trade that for a plain array and put
a large enough attribute on the Large Object Heap, which is a non-negotiable here.
So the rental is the cheaper reading, it is not observable on a wire - a buffer
nobody returns is never lent out again - and both file stores say so.

24 projects, 3282 tests, 0 failures, on net10.0; the two packages touched also on
net8.0 and net9.0. The host sample's in-process mode runs and prints the attribute
read. Five negative controls:

- the copy reverted -> exactly ItemAttributeOwnershipTests fails, 1 of 73, with
  both values corrupted.
- one attribute instead of two -> still fails, 5 runs of 5. So the sibling test's
  "one large value hides in the returning thread's own slot" does not hold here;
  two costs nothing and is kept.
- the churn removed -> still fails, 3 runs of 3, the value coming back as somebody
  else's HSMS frame. The churn is load-bearing only where the store holds bytes
  and re-decodes the value, which is the recipe pair; a store that holds the item
  has nothing to restore it. Keep the churn and do not trust it.
- a 4 KiB A[n] instead of a B[n], copy reverted -> PASSES. The format claim this
  chapter rests on, driven rather than inherited: text decodes into a string that
  owns nothing.
- the recipe copy reverted -> the recipe test fails and this one stays green, so
  the two packages' guards are independent.

## 81. The recipe version, because a firmer row means the capability and not the body

`fc69ddd` - feat(recipes)

The largest measure in the refusal partition read one row at a time, and it had never been checked
against an item at all - the retired stream measure's fault happening again one measure along. "A
firmer row does the job" held twenty-two and holds twenty. Of the twenty-two, exactly THREE are
item for item the row they cite (S20F17, S20F33, S20F7) and three more differ only by a name the
dictionary spells twice. So the measure means the CAPABILITY, and each row's additions have to be
read on their own: one a host cannot read leaves it standing, one a host CAN read means the cited
row does less.

Two rows went the second way. S20F9 and S20F13 are stream 15's download and upload requests with
an RCPVER added, and a version is readable - carried untouched at S15F36 and in every entry of
S15F4 - so S15F5 and S15F9 do not do their job, they do less. What is true of them is that naming
a version buys nothing a host can see: neither reply echoes it and RMACK has one refusal code, so
both are filed under the unobservable addition now.

And the reading turned up something about this repository rather than about the reference. S19F7
and S20F11 are the ONLY two rows anywhere that carry a recipe version beside a body, so nothing
served sets one - and every RCPVER this library ever sent was a zero-length item whatever the store
held, at both rows that report it. Both shipped stores hold a version now, through their own door:
stream 21's position for an item attribute and stream 8's for a named control program, which is
the third time this package has needed that shape.

RecipeFileStore writes it down where it does not write a namespace attribute, and the line between
them is whether an application could put it back: an attribute is the same every start and comes
from wherever the configuration does, where a version moves when a recipe is downloaded again. It
goes in a versions file beside the owners file, for the parity reason the owner is there - and the
movers now carry both behind one answer, so a rename writes both files or neither.

The other half of the chapter is a citation that was wrong in KIND. S20F31 was refused against
S6F11 because an event report with any reports can carry a recipe change: true of S6F11 and of
every report row in the reference, so it proves too much - by it S7F29, a process program change
notify, would be refused too, and Barbatos.SecsGem.Gem serves that row. What discriminates is the
key: all eighteen rows in the reference that name CEID are event-model rows, and that model is
GEM's here. S7F29 and S7F39 carry no CEID at all. S20F29 cites S2F37 now, the enable it duplicates.

24 projects, 3305 tests, green on net8.0, net9.0 and net10.0. Package smoke test green on all
three. Twelve negative controls, each landing on its own test - and one of them earned its place:
adopting a version whose recipe was gone broke nothing, because that rule was asserted for the
owner and not for the version.

## 82. The two recipe flags, because the reference's own word for a flag is BOOLEAN

`5e34ca8` - feat(recipes)

"The field the row turns on" had been re-read once already - for WHAT STANDS IN THE GAP'S SLOT -
and the question nobody had asked is whether the row turns on the field at all. Of the twelve rows
it held, only THREE carry it alone: RSTC is the whole of S2F19, and RCPSTATE and RCPEXIST are whole
replies. The other nine are one column among several, and each had to be read on its own.

For the two flags among them the reference answers the slot question by itself. Every one of the
fifteen items it defines as a BOOLEAN is a yes-or-no flag, and three of the fifteen are the recipe
family's own that no row names - RCPOWCODE, RCPRENAME, RCPUPDT. So RCPEXIST and AUTOSEL read off a
family the way ACKC8's zero read off eight defined ACKCn siblings, and a boolean needs no code table
to be told from its opposite. That is exactly what S6F29's NRED went in on, reached there by the
narrower route of a slot in a twin row - which these two do not have and did not need.

So stream 15 serves twenty-one of twenty-seven pairs. S15F37 answers the cheap question where S15F3
is the whole directory, out of the index in both stores. S15F41 records a flag whose meaning is the
store's invention, because E5 defines the transaction and never says when an auto-selected recipe
would be selected - the recipe lock's position - so nothing here selects anything because of it and
IsAutomatic is how an application reads it. RecipeFileStore writes it down with no argument needed:
a host sets this one, so the rule applies as written. Three side files move behind one answer from
the mover now, and a test asserts all three after a restart.

Two more rows had their reason replaced rather than removed. S14F23's ENABLE is the same flag and
reads the same way, so the field was never its reason: twenty-four rows of the reference name an
attribute and NOT ONE reports a change, so it enables something nothing can send and its reply is
only an OBJACK. S7F21's position, and it is filed beside it. And S15F43 and S15F45 were refused
because a verdict with no values is a number - while this repository reads an untabled code's zero
off a family four times over, at ACKC8, ACKC21, ABTACK and DELACK. What refuses both is the list of
ATTRIBUTE NAMES beside the verdict, where nothing in the reference declares what a recipe's
attributes are: RCPATTRNAME is a name a host invents at S15F29 and no row lists them.

The partition is 223 declared, 51 refused: the field measure holds nine and a name with no second
instance holds two.

24 projects, 3313 tests, green on net8.0, net9.0 and net10.0. Package smoke test green on all
three. Thirteen negative controls, every one landing on a test of this chapter's.

## 83. The blocked transfer, because stream 21's own family defines every block of it

`2e9c1af` - feat(itemtransfer)

The oldest refusal in this repository, re-read. "No blocked transfer, because BLKNUM, BLKEND and
BLKSIZE are written by the sending end and read by the receiving one - the one thing an opaque
field cannot be." True, and never the question: nothing had to be carried opaquely if the format
could be READ. The measure had stopped at "every block-transfer name is undefined" without asking
whether the reference writes a block vocabulary down somewhere else.

For stream 21 it does, seven definitions deep, every one in that stream's own ITEM family and not
one of them named by any row: ITEMPART a B, ITEMPARTLENGTH a U4[1], ITEMPARTCOUNT and ITEMINDEX and
ITEMLENGTH U4s, ITEMACK a B[1], ITEMERROR a U1. So BLKNUM is ITEMINDEX's format and BLKSIZE is
ITEMPARTLENGTH's, by the route CJID read off CTLJOBID and SPACEAVAIL would have read off RMSPACE.
BLKEND is a flag, which the reference makes a BOOLEAN fifteen times out of fifteen. And ITEMPART
being a B settles the assembly: a block is a byte slice and the whole is one B, where the other
reading - each block an item of its own, the whole a list - is a nesting that definition
contradicts. So the blocked half carries byte strings where S21F7 carries any item, and that is the
dictionary's doing rather than this package's.

S21F9 and S21F11 are served, in both stores. The grant may REDUCE the block size rather than refuse
the transfer, which is the one thing S21F9 adds over S21F5 and the reason its reply carries a second
item. Blocks arrive in order and the first one sets the base: in order is forced, because no row
carries a block's offset, and the base is not chosen because nothing says whether counting starts at
nought or one. A half-received transfer is a transaction in flight, so neither store writes one and
a restart ends it; S21F15 is the only way out of one, and it answers a blocked transfer even though
S21F9 is a grant of its own.

Streams 8 and 13 stay out for having NO such family - the whole of stream 8's CP* vocabulary is an
acknowledgement and two remote-command parameters, stream 13's DS* is an identifier, a name and a
period - so there a block number is a shared gap, a vocabulary the source never wrote down
anywhere, and the rule for those is to leave the rows alone. S8F7 is firmer still and needs no
family argument: it carries no BLKEND and stream 8's own inquire is anonymous, a bare LENGTH, so a
receiver can never learn that the last block has arrived.

S21F13 moves to the field the row turns on. Its other two columns read - BLKNUM off ITEMINDEX,
LENGTH outright - and XFRSTAT is a STATUS, which is the one kind of undefined code with no family:
a flag is a BOOLEAN, an untabled *ACK reads zero off forty-one siblings, and this stream's own
ITEMERROR is an error code rather than a transfer state. So a blocked transfer here reports its
progress to nobody, which is a real loss and an honest one.

The partition is 225 declared, 49 refused: producer and reader holds nine where it held twelve.

24 projects, 3324 tests, green on net8.0, net9.0 and net10.0. Package smoke test green on all
three. Twelve negative controls, each landing on its own test - and one earned its place: breaking
the file store's block-size check broke nothing, because nothing drove its blocked path at all.

## 84. The newline a caller asks for on every machine, and a delete refused in Linux's terms

`a112e10` - fix(json)

The suite had never been run on Linux by anybody reading its output, and it was red there in two
projects while CI has had an ubuntu leg all along. Neither failure was in the code under test's
logic; both were the platform leaking into a result that was meant not to depend on it.

The JSON writer passed Utf8JsonWriter's newline through, and on .NET 8 that writer has no setting
for it: it writes Environment.NewLine and two spaces of indent, full stop. So the committed
conformance fixtures, which are older than this repository's git history, matched only the machine
they were written on - while SecsWriteOptions.NewLine's own remarks said it existed to stop exactly
that, and the SML, XML and INI writers already honoured it. JsonFormatWriter now hands .NET 9 and
later their own NewLine and IndentSize where the runtime accepts the values, and wraps the output
in an internal whitespace translator everywhere else: on .NET 8 always, and on any runtime for a
newline that is neither "\n" nor "\r\n" or an indent outside 0..127. The translator rewrites only
what the writer emits outside a string - JSON escapes every control character inside one, so a
line break in a value is "\n" as six bytes and cannot be mistaken for layout - and rescales leading
spaces by the depth they encode. WriteAsync and WriteAllAsync honour both options now; the static
methods that take a caller's Utf8JsonWriter leave whitespace to that writer, and say so.

Two of the translator's branches are defensive and undriven on Linux, and its remarks say which:
a carriage return arriving from the inner writer happens only where Environment.NewLine is CRLF,
and a newline split across two Advance calls cannot happen because Utf8JsonWriter reserves room for
newline, indent and token together. A control removing either broke nothing here, as predicted.

The file-store test from chapter 70 made the disk refuse a delete by holding the file open with
FileShare.None, which Windows honours and POSIX ignores: unlink succeeds on an open file, the store
reported Accepted, and the test failed asserting PermissionNotGranted. It now asks each platform in
its own terms - an open handle on Windows, a read-only directory elsewhere - probes that the refusal
took, and skips rather than passes where it did not, because root deletes from a read-only
directory and a container usually runs as root. Run as an unprivileged user it passes, and with the
store's after-delete existence check removed it fails, which is the control that says the new
refusal reaches the code path the old one was written for.

CLAUDE.md gets a paragraph beside "run one target framework at a time": run it on Linux as well.

24 projects, 3345 tests, green on net10.0, with one skipped under root; Serialization and Gem green
on net8.0, net9.0 and net10.0. Eight controls on the JSON writer: six land, the two defensive
branches are silent as the remarks predict. The refused-delete control lands as an unprivileged
user.

## 85. The chapter log out of the roadmap, and the prose's figures read back by a test

`66d4744` - docs(chapters)

The handover's first two items, and the second is the one that will matter longer.

The roadmap in README.md had a row per chapter and stopped at 47 while thirty-six more landed. The
handover asked first whether it should still be per chapter, and it should not: rows 0 to 41 each
name something built, 42 onwards each argue a measurement, and a table cell is the wrong shape for
an argument. A row was also a summary somebody had to write, which is why it stopped being written.
So the log moved to CHAPTERS.md. Chapters 0 to 47 are the old rows word for word; from 48 on each
chapter is its commit message, which this repository already writes as the chapter's own account,
with its aligned blocks fenced so they keep their columns and nothing else reworded. Its header says
to read a chapter as what was true when it landed, because most of the later ones overturn a reason
an earlier one gave, and a chapter is never edited to agree with a later one. The roadmap is twelve
groups now, each pointing at the chapters it covers, and the root README is about a quarter of the
size it was. CLAUDE.md says a chapter is not done until CHAPTERS.md has it; its hash cannot be in
its own commit, so the next chapter adds it. The Catalog's API reference had sent a reader to "the
repository roadmap" for chapter 42's argument and points at chapter 42 now.

The second item: CLAUDE.md's figures went stale silently, because the partition test pins the
numbers in code and four files repeat them by hand. SecsCatalogDocumentedFiguresTests reads them
back - CLAUDE.md, the root README, the Catalog README, and the Recipes and Gem READMEs where each
counts its own stream - and computes every expected figure from the partition rather than typing it,
in words or in digits. So a chapter that moves a row fails at every sentence that still says the old
number. A sentence reworded until its anchor no longer matches fails too, because a figure that
vanished from the prose is a decision somebody should make on purpose. The partition's array, its
reason and its record became internal so the second file can compute from them; it is one assembly,
so nothing crosses a boundary.

Writing it found two more stale figures, both about stream 15, on top of the four the handover had
just corrected. CLAUDE.md said the stream ships sixteen pairs of twenty-seven, true at chapter 77
and five pairs short by the time anybody looked. The Catalog README said stream 15 answers S9F5 for
thirteen of its twenty-seven pairs, true at chapter 74 and stale for seven chapters - it is six.
Both read twenty-one and six now, and both are sites in the new file.

24 projects, 3350 tests, green on net10.0 with one skipped under root; Catalog green on net8.0,
net9.0 and net10.0. Package smoke test green on all three. Eleven controls on the figures file, each
landing where it should: a stale word in CLAUDE.md, a misspelt number, a measure's count, the
README's table and its streams sentence, a reworded anchor, the gap-free sentence, the Gem and
Recipes package counts - each failing its own document's test alone - and two that fail several at
once: a row moved in the partition fails the three documents and the partition's own pins together,
and a broken number reader fails five.

## 86. Stream 20's versioned download, because a tie-break needs a firmer row

`0f0f6ad` - feat(recipes)

The handover's next chapter: re-read "a firmer row does the job", the largest measure at twenty
rows, with the four questions that have moved rows before. The one that moved rows here was the
fourth - would this citation refuse rows we serve if it were applied everywhere - asked of the
measure's own tie-break.

A tie-break needs one side to be firmer. Of the twenty rows the measure held, four cite a row the
reference documented: S17F9 and S17F13 against S2F23, S20F29 against S2F37 and S20F31 against
S6F11. The other sixteen cite stream 15, which the reference illustrated end to end exactly as it
illustrated streams 19 and 20. For those the measure is "a served row already does the job", which
is sound wherever the two rows really do one job - and chapter 81 had already found the row where
they do not. S20F11 sets a recipe version a host reads back at S15F4 and S15F36; S15F7 sets none.
Chapter 81 kept it out on the tie-break, "one capability under three stream numbers", and that
sentence is the routing-table measure chapter 74 retired, in other words: stream 15 already answers
S9F5 for six of its twenty-seven pairs and nobody calls that a claim.

So S20F9 and S20F11 are served, at both ends and in both stores - the first stream 20 routes in
this repository, reversing a rule the layering diagram had stated since stream 15 went in and the
handover listed as open. S20F9 came with its send. Chapter 81 had moved it to the unobservable
addition because S20F10 does not echo the version, and that stopped being true once a send was
served: the store binds the version a grant names to the send that must follow it. S20F13, the
versioned upload request, stays there for the old reason - there is no later message to hold its
version to. S19F7, the only other row in the reference that sets a version beside a body, cites
S20F11 now, and there the tie-break does break: S20F11 names its namespace with the defined
RCPSPEC where S19F7 uses the undefined RCPNS.

RecipeCodec reads S20F9 as RCPSPEC, RCPID, RCPVER, LENGTH and S20F11 as RCPSPEC, RCPID, RCPVER,
PPBODY, and refuses fewer than four items, because read generously stream 15's three would put a
LENGTH or a recipe in the version's slot. RecipeEquipment dispatches on the stream before the
function - S20F11 sends where S15F11 verifies and S19F11 deletes. IRecipeStore gains the two as
default members that refuse, the arrangement every member after the first nine has, so a store
written before them compiles and says no. Both stores carry the version on the grant; a send naming
another is refused and the grant kept, as a wrong length is; the two downloads do not cross in
either direction; and a stream 15 send clears a recipe's version, because a version describes the
body it came with and the new body came without one. RecipeFileStore writes the record first and
the versions file after, rolling its map back if that write fails, and writes nothing for a store
that never sees a version. RecipeHost gains RequestDownloadAsync, SendAsync and DownloadAsync
overloads that take a RecipeVersion.

The partition: 227 declared, 47 refused. A firmer row does the job holds nineteen - four citing a
documented row and fifteen a row no better documented than their own, both asserted - and the
addition is unobservable holds two. Stream 20 is no longer refused whole, so two streams are, 17
and 19. The host sample's absent-stream probe moved for the sixth time, from S20F1, which now comes
back as S9F5, to S19F1; its comment had said the probe could not move for free again, and it did
not - it moved because a chapter overturned an argument.

Every sentence that stated a figure the chapter moved failed in SecsCatalogDocumentedFiguresTests,
across CLAUDE.md, the root README and the Catalog README, which is what chapter 85 built it for.
New sentences that state one got a site: stream 20's served and refused counts in three documents,
the fifteen-of-nineteen figure, and "ten of stream 20's seventeen" in the Recipes README, whose
stream 15 sentence now says "stream 15 pairs" because the package has twenty-three. Writing them
found one more stale figure, CLAUDE.md's "stream 15 answers S9F5 for thirteen", which is six and is
a site now. Docs: the layering diagram and a tenth re-read paragraph in CLAUDE.md; the Recipes row,
Coverage and a roadmap row in the root README; the table, a third reading of the measure and
stream 20's figure in the Catalog README; a section on the two rows, the store's rules and the
interface counts in the Recipes README, and its API reference, whose HandledMessages row still said
fourteen pairs where there were twenty-one. Every remark in the package that said a version had no
host's door says which door it has.

RecipeVersionedDownloadTests, nine tests: the version a host sets is what S15F3 and S15F35 report;
a wrong version is refused and the grant stands; the two downloads do not cross; the grant checks
what S15F5 checks; a stream 15 send clears the version; stream 15's three items under stream 20's
numbers are refused and logged; a store written before these members refuses both; and the file
store writes the version only on an accepted send, keeps it across a reopen and loses it to a
stream 15 send on disk too. The hosting, routing and file-store tests count twenty-three routes,
two of them stream 20's, and still assert no stream 19 route.

Two warnings of chapter 84's own went with it: the whitespace tests carried a Timeout they did not
need - they await no reply and no clock - which xUnit1069 flagged on six of them, and the refused-
delete helper's restore lambda called File.SetUnixFileMode where CA1416 cannot see the Windows
branch above it. The solution builds with no warnings.

24 projects, 3359 tests, green on net10.0 with one skipped under root; Recipes and Catalog green on
net8.0, net9.0 and net10.0, and Serialization and Gem on all three for the two warnings. Package
smoke test green on all three - its consumer counts twenty-three recipe routes and drives the
versioned grant and send through the packed store's interface. Both samples print OK, in-process
and over TCP.

Nineteen negative controls, all landing, each on the test written for it: a grant that takes any
version, either direction of the two downloads crossing, and a stream 15 send that keeps the old
version, in each store; the file store not writing the version down; the codec taking three items
for either row; stream 20 dispatched to stream 15's handler; S20F9 dropped from the routing table;
either default member answering Accepted; the host sending S20F11's body under S20F9's number; and
five on the prose - a stale count in CLAUDE.md, the Catalog README twice, the root README and the
Recipes README - each failing its own document's figures test alone. Two of the nineteen first ran
against an anchor that had moved under a line break and reported "not applied" rather than passing,
which is what the runner's match count is for.

## 87. Stream 2's reset, because the dictionary defines both halves under names no row uses

`7198cce` - feat(gem)

The handover's next chapter after the firmer-row measure was the field measure, which held ten
rows before this one and holds nine after it, read with the five questions that have moved rows. The third - does the
reference write the vocabulary down somewhere else - was asked of the row the measure had called
its clearest refusal in the whole reference: S2F19, whose entire body is RSTC, answered by S2F20's
RIACK, both undefined, the only row of stream 2 where both halves are gaps.

The dictionary defines both, under names no row uses: RIC, a B[1] with no table, and RAC, a U1[1]
reading 0 OK and 1 Denied. Nothing else wants them. The reference's other reset and initialize
rows - S2F23, S2F43, S17F13 and their replies - carry defined items of their own, and RAC sits in
the *AC family beside S2F16's EAC. The rival measure saw neither pair, because neither is an
anagram or a prefix of its twin, which is the second time a definition nothing names was found by
reading meanings rather than spellings - the ninth re-reading chapter's ITEM family was the first.

So the gap was a definition the row never named, and what is left once the slot is filled is a code
with no table - which is not the thing the message is for but the machine's own vocabulary, exactly
what S1F5's SFCD has been since stream 1 went in: an untabled B[1] that is the whole body, served by
declaring the codes in the equipment model. The refusal's sentence was true and was not the
reason.

Served at both ends. GemEquipmentModelBuilder.AddReset declares a GemReset: a code, a handler that
decides, an AfterReply that performs, and RequiresRemoteControl, true by default as for a remote
command. The equipment reads the code tolerantly - a B as RIC defines it, or any unsigned integer
that fits a byte - and answers RAC's U1. Every refusal is the one code RAC has, so an undeclared
code, a reset needing remote control off-line, a body that is not a code and a handler that threw
all answer Denied and the log says which. The reset runs only on Ok and only after S2F20 has been
flushed - S6F23's order, because a reset that drops the link first loses the answer - and also when
the host sent S2F19 with the wait bit clear. An AfterReply that throws is logged: the host has been
told yes. GemHost.ResetAsync sends RIC's B and reads a U1 or a B; GemResetAcknowledgement has no
member for a reserved range because RAC reserves nothing, so it is read with COMMACK's plain cast
and a 2 comes back as itself, never as Ok. HandledMessages is thirty-five.

The partition: 228 declared, 46 refused. The field the row turns on holds nine. Ten streams hold the
refusals and the other ten are served whole, stream 2 among them; still five gap-free. Every
sentence that stated a figure the chapter moved failed in SecsCatalogDocumentedFiguresTests, across
CLAUDE.md, the root README and the Catalog README, and was corrected. SecsCatalogStream2Tests
replaces the refusal with three measurements - RIC and RAC as the dictionary defines them, the other
reset rows carrying defined items, and SFCD as the precedent - and the sweep moves RAC from the
definitions nothing implements to the audited ones. GemAcknowledgementsAgreeWithTheReferenceTests
asserts the enum against RAC's table member for member and name for name.

Docs: an eleventh re-read paragraph and the stream 2 paragraph rewritten in CLAUDE.md; Coverage, a
tenth reading and a roadmap row in the root README; the table and a section with RIC and RAC in the
Catalog README; a reset section in the Gem README with its refusal row removed, and the API
reference's HandledMessages table, which was missing six rows served chapters ago while the count
beside it was asserted - S2F27, S2F39, S6F7, S6F17, S6F27, S6F29 - and has all thirty-five now. The
equipment sample declares reset 1 as abandoning the lot, the host sample asks for it in both modes,
and the package smoke consumer checks S2F19 is routed where it used to check it was not.

GemResetTests, thirteen tests: a declared reset is accepted and then performed; an undeclared code
is denied and nothing runs; a handler that refuses is denied and nothing is performed; off-line a
reset needing remote control is denied and one that does not runs; code zero is ordinary; the reset
is performed only after its answer has gone out, read off the wire; a host that does not wait still
gets the reset; B, U1 and U4 codes are all read and answered U1; a body that is not a code is denied
and logged; a handler that throws is denied and logged; a reset that fails after being accepted is
logged and the host was still told yes; the host sends RIC's B and reads either format, a code
outside the table coming back undefined; and the builder refuses a duplicate code and a missing
handler.

Fourteen controls, every one caught: the reset run before its reply, the control-state gate removed,
an undeclared code accepted, the reply written as a B, a handler's exception or an AfterReply's let
through, AfterReply run on Denied, the reset skipped without the wait bit, the route removed, the
host sending a U1, the host folding every code but 1 onto Ok, a duplicate code ignored, a third enum
member, and S2F19 put back in the partition, which failed six partition tests and the figure tests
for all three documents. The first enum control renamed a member and broke the build instead, so it
was replaced. 3,375 tests across 24 projects on net10.0, no failures and one skipped as root; Gem
and Catalog on net8.0, net9.0 and net10.0; the package smoke test on all three; both samples in
both modes.

## 88. Stream 20's lock rows, because a lock state is a flag

`8aa24ce` - feat(recipes)

The handover's next chapter: ask the field measure's other nine rows the question that moved S2F19
one chapter ago - does the reference write the vocabulary down somewhere else? It moved one of the
nine, and two firmer-row citations fell with it.

S20F25 asks whether a recipe is locked and by whom, the one row in the whole reference that does.
It was refused on RCPLOCK, a lock state nobody defines: "a lock status whose lock state is undefined
cannot tell locked from unlocked". That is the sentence RCPEXIST and AUTOSEL were refused on before
the reference's fifteen BOOLEANs were counted and every one turned out to be a yes-or-no flag,
three of them the RCP family's own and named by no row. A lock state is a flag. The reply's other
two columns were cases already served: OWNERID is RCPOWNER's position - the host's own label, read
back only by a host, so kept as the item that arrived - and LOCKID stands in RCPLOCKID's slot of
the same reply shape. So S20F25 is served.

And then S20F3 and S20F21 stop being duplicates. Both had been filed under "a firmer row does the
job" against S15F3 and S15F23, because what each adds - a lock column in every directory entry, an
owner on the lock - was read back only at S20F26, a row the table refused. With S20F25 served both
additions are columns a host can read, so the stream 15 rows do less, which is the measure's own
rule since chapter 81 read it against an item. Neither tie-break had a firmer side either: all four
rows are illustrations.

The other eight answered the question the other way, each for a reason now written beside its row
in the partition. RCPSTATE's rival RCPSTAT is a U1 with no table: a format and no vocabulary, for a
state the HOST has to act on - where RIC's untabled codes are the machine's own, declared by the
machine that performs them. No unused definition names a cell. XFRSTAT's nearest unused family, the
six *RSPSTAT items, gives verdicts rather than transfer states. And RCPATTRID gives RCPATTRNAME a
format that was never in doubt - which leaves S15F43 with a fourth question for the next chapter:
"nothing declares what a recipe's attributes are" would refuse S15F4, which is served and lists
them.

S20F26 hands the token back, and that is a decision rather than a leak. The in-memory store's
remarks had said handing a token to whoever asks would make it worthless; what a token is worth is
naming ONE lock - an unlock with a stale token from an earlier lock is refused - and an HSMS-SS
link has one host. It is the recovery path stream 15 never had: a host that lost its token asks,
and releases. A store may keep it back - a null Token goes out as a zero-length LOCKID - and both
shipped stores disclose it.

Recipes: RecipeHost.LockAsync with an owner (S20F21), RequestLockStatusAsync (S20F25) and
RequestDirectoryWithLocksAsync (S20F3); RecipeLockStatus, a sealed type of three columns;
RecipeDirectoryEntry.IsLocked, null where a store does not say and then sent zero-length;
IRecipeStore gains the owned LockAsync (defaulted: refuses) and GetLockStatusAsync (defaulted: null,
a zero-length body), and S20F3 is ListRecipesAsync with IsLocked read. HandledMessages is
twenty-six. Both stores keep a lock and its owner as one value, because the status is read without a
gate. RecipeFileStore keeps owners in a new LockOwnersFile, each entry naming its lock's token and
adopted only beside a lock holding that token; owners are written before the lock and after the
unlock; a lock whose write fails is rolled back in memory, anonymous ones included now. And one more
rule, found while writing the controls and given its own test: a token's counter starts again with
the process, so a later process can mint the very token a left-behind owner names - while such an
entry may be in the file, the next lock of either kind rewrites it first. ForgetLocksAsync forgets
the owners too. Stale remarks fixed on the way: four places still said no store holds a version,
which stopped being true at chapter 86.

The partition: 231 declared, 43 refused. The field the row turns on holds eight, a firmer row does
the job seventeen - four citing a documented row, thirteen an illustrated one. Stream 20 is five
served and twelve refused; ten streams still hold refusals and five refused rows are still
gap-free. Every sentence stating a moved figure failed in SecsCatalogDocumentedFiguresTests and was
corrected, across CLAUDE.md, the root README, the Catalog README and the Recipes README.

Docs: a twelfth re-read paragraph and a token-disclosure paragraph in CLAUDE.md, with the layering
diagram's Recipes note; Coverage, a reading and a roadmap row in the root README; the table, the
twin bullets and a chapter paragraph in the Catalog README; a lock-rows section in the Recipes
README, with its store counts, reply counts and restart table updated; every new member in the API
reference, which also lost a duplicated SetAttributeAsync row and six stale claims; the hosting
docs and the package description. The host sample takes a lock in an owner's name, reads the status
and the lock column, and releases the lock with the token S20F26 handed back. The smoke consumer
checks the three routes and drives the owned lock, the status and the disclosed token through the
packed store - and it caught the one count this chapter missed, the equipment's twenty-three.

RecipeLockStatusTests, twenty-seven tests: the status as a BOOLEAN with the owner and token beside
it; an unlocked recipe, a missing one and a legacy store; the token the status hands back releasing
a lock whose token was lost; an owned lock's reply under stream 20's spelling, refused for an
unreadable body and never carrying a token on refusal; owner lifetimes in three places, each with a
pooled B[4096] decoded by the codec; the directory's lock column, read only as a BOOLEAN and with
the attributes after it; file-store durability of a lock and its owner, an owner left by another
lock never attached, the same token minted again by a later process, a directory an earlier
version wrote, and ForgetLocksAsync emptying the owners file.

Seventeen controls, every one caught: the owner not copied at the owned lock, at the status reply or
at the host; the owner or the token sent for an unlocked recipe; a lock state read in any format;
the lock column blanked; the attributes read at the stream 15 index; either store's listing never
locked; the status dropping the owner; owners adopted by recipe alone; stale owners not cleared;
ForgetLocksAsync keeping owners; a refused lock carrying a token; the S20F25 route removed; and
S20F25 put back in the partition. 3,402 tests across 24 projects on net10.0, no failures and one
skipped as root; Recipes and Catalog on net8.0, net9.0 and net10.0; the package smoke test on all
three; both samples in both modes.

## 89. Stream 15's validate, because its reason refused rows already served

`87e45be` - feat(recipes)

The handover's next chapter: S15F43, by the fourth question - would this reason refuse a row this
repository already serves? It would have, three times over, and the row is served.

S15F43 asks the machine whether a recipe is valid, and S15F44 answers with VALACK and a list of
RCPATTRNAME. It had been refused twice. First because VALACK is a code with no values, which a later
chapter withdrew: this repository reads an untabled acknowledgement's zero as accepted four times
over - ACKC8 off eight ACKCn siblings, and stream 21's ACKC21, ABTACK and DELACK off the 41 tabled
*ACK items. Then because of the names beside the verdict: "nothing in the reference declares what a
recipe's attributes are, so a machine cannot name one as failing." Every word is true, and it is
exactly as true of S15F4, S15F27 and S15F29 - the directory that lists every recipe's attributes,
the get and the set - all served, and the names a host sets at S15F29 are the names S15F44 would
report. A reason that refuses a served row is not a reason.

VALACK reads as an untabled *ACK, zero valid and anything else not. Its anagram VLAACK is defined at
S2F46 - a B[1], 0 "Accepted, match confirmed", 1 "Mismatch detected" - and Barbatos.SecsGem.Gem
serves that row. The rival tests call the pair probably a collision, and nothing here rests on them
being one item: both readings say the same of zero, so the rivalry puts no byte in doubt. The reply
takes S2F46's shape too, an acknowledgement and then a list of what it is about: L,2 {VALACK B[1],
L,n {RCPATTRNAME A[n]}}, the names written as S15F27 and S15F29 write them.

What makes a recipe valid is defined nowhere, so it is the machine's own, which is the lock's
position in this stream: E5 gives the transaction and leaves out every rule. Both stores take a
Validator - a function from a RecipeValidationContext (the recipe's body, version and attributes)
to a RecipeValidation - and without one the store answers null, which goes out as VALACK 1 with no
names: "not confirmed". That is the line S7F21 is refused on, and it is why this row is not that
one. An acknowledgement saying yes to a judgement the library cannot make would be a claim; "not
confirmed" is true of a machine with no rules. A recipe the store does not have is not validated
and not valid. A locked one is validated like any other, a validate being a read. The file store
calls the validator outside its lock, so a validator may read the store back, and writes nothing:
a validator is the machine's wiring, supplied on every start like the service program store's Run
delegate, and a verdict is computed from what is held.

S15F45, the revision compare, leaned on the same sentence and did not follow S15F43 in. Every field
of it reads now: RCPVER2 extends RCPVER one position earlier in the same body, CMPRESULT stands in
S15F44's VALACK slot, and the names are S15F44's. What the row adds is its operands - a second
revision of one recipe - and no served row creates, lists or fetches one: S15F4 lists one version
beside each recipe, S20F11 replaces the version it carries, and the two rows that would show a
second revision, S15F47's history and S20F13's versioned upload, are refused. S15F46 does not even
echo which two were compared. So it moved from the field measure to the addition is unobservable,
beside S20F13.

Recipes: RecipeHost.ValidateAsync (S15F43), valid only on VALACK 0, a code above 1 logged at
Information because neither reading names it, empty names skipped, a bare code read too, and a
SecsException when the reply carries no VALACK. RecipeValidation and RecipeValidationContext, two
sealed types. IRecipeStore gains ValidateAsync, defaulted to null. Both stores gain Validator and
ValidateAsync; the file store logs a record it cannot read and answers null. The equipment answers
an unreadable body with VALACK 1 and a warning. HandledMessages is twenty-seven: twenty-two of stream
15's pairs and five of stream 20's.

The partition: 232 declared, 42 refused. The field the row turns on holds six - the four RCPSTATE
rows, CELLNAME and XFRSTAT - and the addition is unobservable three. Stream 15 is twenty-two served
and five refused; ten streams still hold refusals and five refused rows are still gap-free. Every
sentence stating a moved figure failed in SecsCatalogDocumentedFiguresTests and was corrected,
across CLAUDE.md, the root README, the Catalog README and the Recipes README; three hard-coded
counts in the partition tests moved with them, and the verdict test now asserts that S2F46, the
row VLAACK is read at, is one Gem serves.

Docs: a thirteenth re-read paragraph in CLAUDE.md, with the layering diagram's Recipes note and the
twelfth paragraph's forward pointer closed; Coverage, a reading and a roadmap row in the root
README; the table, the rival paragraph and a chapter paragraph in the Catalog README; a validate
example, a validator section, store and reply counts, and a refusal table of five rows in the
Recipes README; every new member in the API reference; the hosting docs and the package
description. The host sample validates two recipes against a validator that wants LIMITS and one
the machine does not have; the equipment sample supplies a validator on every start. The smoke
consumer checks the route and drives the default and a validator through the packed store.

RecipeValidationTests, eighteen tests: a valid verdict and the context the validator is handed -
body, version, attributes in name order; names in order, on the wire as B[1] and A[n]; valid with
names; no validator, a missing recipe, a locked recipe and a store written against the old
interface; an unreadable body; a validator that throws; the host reading a code of 2, a U4, a bare
U1 and a reply with no code; the file store writing nothing, calling the validator outside its
lock, declining to validate a record it cannot read, and end to end.

Sixteen controls, fifteen caught on the first run: the verdict always zero; no verdict read as
valid; the names not sent; the host reading any code but 1 as valid, keeping empty names, ignoring
a bare code, reading silence as a verdict and logging a code of 1; the in-memory store asking its
validator about a recipe it does not have and dropping the version; the file store calling its
validator inside its lock - a deadlock the timeout turns red - and asking it about a recipe it does
not have; the equipment ignoring the store's verdict and losing its route; and the partition with
S15F45 filed back under the field. The sixteenth found a hole in the tests rather than the code:
nothing drove the file store's unreadable record, so its warning could be deleted with the suite
green. A test now deletes the record under a live index and asserts no verdict, no validator call
and the store's own words in the log - matched on that sentence and not on an identifier, because
the temporary directory's name can contain one.

Also fixed on the way, because the sweep for this row found them: three partition comments that
had VALACK taking VLAACK's values, where nothing rests on the two being one item; RecipeCodec's
note on the pairs left out, still six and still citing the attribute-name reason; and RMACK's
remarks, which said the enum covered every pair this package implements and that the validate was
among the rows left out.

Recipes and Catalog on net8.0, net9.0 and net10.0; the whole suite on net10.0, 3420 tests and one
skipped as root; the solution builds with no warnings; the package smoke test passes on all three;
both samples print OK in one process and over TCP.

## 90. Stream 20's versioned upload, because its reason refused a grant already served

`8762e2a` - feat(recipes)

The handover's next chapter: S20F13, by the fourth question again - would this reason refuse a row
this repository already serves? It would have, and the row is served.

S20F13 was filed under the unobservable addition because S20F14 does not echo RCPVER, so a host
told Accepted could not learn which version it was getting. Every word of that is true, and it
refused S20F9 as surely: S20F10 is one RMACK and echoes nothing, and S20F9 has been served since
chapter 86 because the store binds the version at the grant and refuses a send that names another.
The same binding answers the upload. Both stores hand the body back Accepted only when the version
named is the version held, so what the host learns about the version is the question it asked; a
refusal carries a zero-length PPBODY, never somebody else's bytes. A mismatch and a missing recipe
are both Rejected, RMACK having one refusal code, and S15F4's version column says which. A lock
does not refuse it: an upload is a read, and S15F9 is not refused for one either.

The decision the handover left open was a recipe holding no version, which a stream 15 send leaves
behind. It went the way S15F4 already answers it: that column reports the absence as a zero-length
item, so a host echoing it back has named the recipe it is looking at. A zero-length RCPVER matches
a recipe holding none and nothing else does - not "whatever is held", which would have made an
empty version a wildcard. RecipeVersion.AreSame is the comparison, public so an application store
can use it: null, no bytes and an empty item of either format are one answer, and otherwise the
encoded bytes decide. A version from FromEncoded without a count is read for emptiness off its
header, which is how the file store's byte-kept versions get the same answer as the in-memory
store's items. The grant's comparison stays Matches, strict, because there the host names one
version twice.

IRecipeStore gains LoadAsync(namespace, id, RecipeVersion) as a default member that refuses, the
arrangement every member after the first nine has - twenty-seven methods now, nine without a body
and eighteen with one. The file store compares the version before it reads the record, so a
mismatch needs nothing off the disk, and logs a record it cannot read in its own words. The codec
writes S20F13 as S15F9's body with the version third and reads it three items or nothing, because
S15F9's two items under S20F13's number would otherwise be an upload of "no version" nobody asked
for; the reply reuses S15F10's body, which S20F14 is item for item. RecipeEquipment declares
twenty-eight routes, dispatches the row on stream 20's own switch, and logs a body it cannot read;
RecipeHost.UploadAsync gains an overload taking the version.

The partition loses S20F13: 233 of 274 primaries declared and forty-one refused, the unobservable
addition down to two - S20F15's atomicity and S15F45's second revision. S15F45's sentence had to be
re-read in the same chapter, as the handover asked: it said S20F13 would make a second revision
visible, which is true only of a store keeping several. Against one version per recipe, which is
what every served row treats a recipe as, the upload fetches the current revision by another key,
so the compare stays where it is and S15F47's history is the row that would list revisions. Stream
20 has six of seventeen served and eleven refused; ten streams still hold the refusals, and five of
the forty-one are still gap-free, S20F13 having carried the undefined RCPVER.

Every figure that moved is read back by SecsCatalogDocumentedFiguresTests, which failed at fourteen
sentences in four documents before they were brought up to date. CLAUDE.md gains the fourteenth
re-read paragraph - when a refusal's reason is a reply that does not echo, ask whether the store can
bind the question instead, since a reply that says yes to a condition is an echo of it - and the
layering diagram names the upload. The Recipes README has a section for the row; the API reference,
the package description, the hosting remarks, the host sample (a versioned upload of the recipe the
sample's own S20F11 set, and a refusal for another version) and the smoke consumer (the route, both
answers through the packed store, and AreSame) all name it. The handover names the next chapter:
S20F15, by the same question a third time, since one RMACK and an atomic store is what S15F19 and
S15F21 are already served on.

Twenty negative controls, all caught on the first run: AreSame treating an empty item as a version,
skipping the header read, and collapsing to Matches; the in-memory store ignoring the version,
reading a recipe with no version as a wildcard, and refusing a locked recipe; the file store
ignoring a held version, logging a mismatch as an unreadable record, and losing its
unreadable-record warning; the codec reading S15F9's two items under S20F13 and writing every
request with an empty version; the equipment replying S20F10, loading without the version, and
losing its warning and its route; the host sending S15F9, swallowing a reply with no RMACK and
handing back a recipe with a refusal; the interface default accepting; and the partition with
S20F13 filed back. One of them found a thin spot rather than a hole: the header read was caught
only by the unit test of AreSame, never through the store that needs it - the file store keeps its
versions as bytes - so a test now has that store hold an A[0] and match an empty list, and the
control fails there as well.

Also fixed on the way, because the sweep for this row found them: a README anchor to "the six pairs
that are not here" that had pointed at nothing since the validate made the heading say five, and
the API reference's equipment row, which still said twelve of stream 15's pairs needed grounds and
twelve of twenty-one lay outside stream 19's range where it is thirteen of twenty-two.

Recipes and Catalog on net8.0, net9.0 and net10.0; the whole suite on net10.0, 3437 tests and one
skipped as root; the solution builds with no warnings; the package smoke test passes on all three;
both samples print OK in one process and over TCP.

## 91. Stream 20's rename that moves, because its reason refused a rename and a copy already served

`494edd7` - feat(recipes)

The handover's next chapter: S20F15, by the fourth question a third time - would this reason
refuse a row this repository already serves? It would have, twice, and the row is served.

S20F15 was filed under the unobservable addition because what it adds over a copy and a delete is
atomicity, and RMACK has one refusal code, so a host told Rejected cannot learn whether the source
survived. Every word of that is true, and it refused S15F19 and S15F21 as surely: S15F20 and S15F22
are the same one code, and a host told Rejected there learns that nothing changed only because the
store renames or copies in one step or not at all. So the guarantee was always the store's, and
both stores give it for the move too. The advantage is visible on a wire after all: a locked recipe
copies with S15F21, because a copy is a read, and refuses the S15F13 that follows - two recipes
where the host meant one - while S20F15 refuses and leaves one. A test drives exactly that.

The two decisions the handover left open went the way the served rows already answer them.
Everything the rename carries moves - attributes, owner, version, auto-select flag and selection -
and a grant for the old name is forgotten. A destination namespace that does not exist is refused,
because S15F15 creates one and a move is not a create. A locked source and a taken destination,
the recipe's own name included, are refused before anything moves. Both stores answer the rename
from the same method now, so a move within one namespace is the rename exactly and the two cannot
drift.

Checking that one step for what it leaves behind when the disk refuses it found a defect in the
file store's rename. The attributes, owner, version and flag were moved in memory before the record
write, because the write reads them, and stayed moved if it threw - so the store filed under the
new name what the disk still held under the old, and the recipe that did exist answered S15F27 with
nothing until a restart. And the index followed the record only after the owner, version and
selection files were written, so a refused side file left the running store and a restart
disagreeing about where the recipe was. A failed record write now puts the side state back, and
the index moves the moment the record is committed. Each has a test that makes the disk refuse in
its own terms - a directory where the temporary file must go, which refuses an administrator too -
and a retry after the first succeeds.

IRecipeStore gains MoveAsync as a default member that refuses, which is honest: Rejected says
nothing changed, and nothing did. Twenty-eight methods now, nine without a body and nineteen with
one. The codec writes S20F15 as S15F21's body under stream 20's names - NEWRCPSPEC and NEWRCPID
each extend a defined name at the front, two positions earlier in the same body, RCPIDNEW's
position with the word on the other side - and reads it with the copy's reader, four items or
nothing, so S15F19's three under S20F15 are refused and logged rather than moved into an invented
namespace. RecipeEquipment declares twenty-nine routes and dispatches the row on stream 20's own
switch; RecipeHost.MoveAsync sends it and throws when S20F16 carries no RMACK.

The partition loses S20F15: 234 of 274 primaries declared and forty refused, and the unobservable
addition holds S15F45 alone - a second revision no served row creates, lists or fetches. Stream 20
has seven of seventeen served and ten refused; ten streams still hold the refusals, and five of the
forty are still gap-free, S20F15 having carried two undefined names. A test pins that the rename,
the copy and the move answer with the same one-code RMACK, and another that all seven served
stream 20 rows carry an undefined name.

Every figure that moved is read back by SecsCatalogDocumentedFiguresTests, which failed at the
stale sentences in four documents before they were brought up to date. CLAUDE.md gains the
fifteenth re-read paragraph - when a refusal says the wire cannot report something, ask what the
wire reports for the rows already served - and the layering diagram names the move. The Recipes
README has a section for the row and the file store's rule about a refused rewrite; the API
reference, the package description, the hosting remarks, the host sample (DEV/ETCH-8 moved to PROD
and found there by its version, a move into a namespace nobody created refused, and the move back)
and the smoke consumer (the route, the move through the packed store's default member, its version
travelling, and a refusal) all name it. The handover names the next chapter: the largest measure,
a firmer row does the job, at seventeen, each body diffed against the row it cites.

Twenty-two negative controls, all caught - two of them only on a second run, after the first
found two holes in the tests rather than in the code. The in-memory store skipping the lock check,
the namespace check and TryAdd, keeping the grant, leaving the attributes and the selection behind;
the file store losing its undo, moving the index after the side files, and skipping the lock,
namespace and taken-name checks; the codec reading S15F19's three items under S20F15 and writing
the source namespace as the destination; the equipment replying S20F14, dispatching to the copy and
losing its route; the host sending S15F21; the interface default accepting; and the partition with
S20F15 filed back. The two that missed first: the in-memory store accepting a move to no name,
which the codec refuses before the store so nothing on the wire could reach it - a test now calls
the store directly, as an application would, for the move and the rename - and the file store
keeping a grant for the old name, which only the in-memory store had a test for. Both are caught
now, and so is a third control added beside them, the file store accepting a move to no name.

Also fixed on the way: a partition comment that still said five stream 20 rows were served, and
the API reference's sentence about stream 19 and 20 duplicates, which still counted twenty-two
firmer-row refusals and called two rows unobservable after chapter 90 had served one of them.

Recipes and Catalog on net8.0, net9.0 and net10.0; the whole suite on net10.0, 3455 tests and one
skipped as root; the solution builds with no warnings; the package smoke test passes on all three;
both samples print OK in one process and over TCP.

## 92. Stream 19's timed directory, because its time per recipe is an addition no served row reports

`68b3364` - feat(recipes)

The handover's next chapter: the largest measure, a firmer row does the job, read a third time -
not for whether its tie-break is firmer, but body by body, every one of its seventeen diffed
against the row it cites and each addition read for whether a host can read it. Nobody had done
that for all of them, and two added a column nobody had read.

Of the seventeen, seven are the row they cite item for item or differ only by a name the
dictionary spells twice; S17F9 shares S2F23's primary and differs in the reply; and seven add
something the partition had already argued about - a lock column, an owner, a second spelling of
a namespace - each with its own comment in the partition now. The two that were never read:

S19F4 is S15F4's directory with RCPREV in RCPVER's slot and a TIME. That TIME is not a gap - it is
defined, an A[16], the item S2F18 carries - and no served row reports one for a recipe: the region
rows that name TIME are S15F48, S19F4 and S19F20, and S15F47 and S19F19 are refused. So S15F3 does
less than S19F3, the citation cannot stand, and S19F3 is served - the first stream 19 route in
this repository, at both ends and in both stores, through a new RecipeTimedDirectoryEntry and
RecipeHost.RequestDirectoryWithTimesAsync, with IRecipeStore unchanged: RecipeDirectoryEntry gains
StoredAt, and S20F3 and S19F3 are the two rows without a member of their own.

S19F6 echoes the version beside the body, so S15F9 did less there too. But S20F13 binds the
version a host names to the version held and answers Accepted only for that one, so what S19F5
adds over S20F13 is a round trip. It stays refused and cites S20F13 now instead of S15F9.

What the time is had to be decided, and it went the way the version went. It is when the body was
stored: every send sets it, S15F7 and S20F11 alike, and so does the in-memory store's Add; a
rename, a move and a copy carry it the way they carry the version; an attribute, an owner, a flag
and SetVersion leave it alone, because none of them is a body; a delete drops it. The file store
keeps it, in an eighth side file, times, as UTC ticks - because it is a fact about a record a host
sent, and the GEM spool's oldest-message timestamp is the precedent. So a restart reports the time
of the send and never the restart's, and a directory written by an earlier version of this library
reports none rather than inventing one. A refused times write puts the old time back in memory, the
way every other side file's undo does. Both stores take a TimeProvider, the file store through a
new constructor overload and the in-memory one through a second constructor, and registration
hands each the container's clock.

On the wire the time goes out as UTC, yyyyMMddHHmmssff, whatever offset a store reports, and a
store that does not say when sends a zero-length A and logs how many. A host reads GEM's three
lengths - sixteen, fourteen and twelve characters - and anything else reads as no time and is
counted in a log, as is an entry that names no recipe. The equipment logs a request it cannot read
as a namespace and a namespace the store does not have, and answers both with an empty body, the
way S15F3 does.

The partition: 274 primaries, 235 declared and thirty-nine refused; a firmer row does the job
holds sixteen, twelve of them citing a served row no better documented than their own; stream 19
has one of ten served and nine refused, six of those as firmer rows; one stream, 17, is refused
whole where there were two; five of the thirty-nine are still gap-free. A new partition test pins
the diff - S19F4's items, TIME's definition, S2F17's reply, the region rows that name TIME, and the
S20F13 citation - and the recipe region test pins S19F4's three items as defined.

Every figure that moved is read back by SecsCatalogDocumentedFiguresTests, with new sites in
CLAUDE.md, the root README and the Recipes README for the stream 19 counts. CLAUDE.md gains the
sixteenth re-read paragraph - a refusal filed as "the same rows under another number" is a claim
about every row's body, and has to be diffed per row - and the layering diagram names stream 19's
one row. The Recipes README has a section for S19F3, the store rule about the time and a row in the
restart table; the API reference, the package description, the hosting remarks, the host sample
(DEV's directory with its times) and the smoke consumer (the route, a stamped Add on the packed
store, and the entry's ToString) all name it. The handover records the diff and names the next
chapter: producer and reader, at nine, asked questions 3 and 4 as a whole.

Thirty-four negative controls, all caught on the first run. The in-memory store not stamping a
send or an Add, reading the system clock instead of the one it was given, listing no time, and
dropping it on a move or a copy; the file store listing or saving no time, never writing the times
file, losing its undo, not adopting the file, adopting a time for a recipe that is gone, skipping
the times file when a rename rewrites the side files, dropping the time on a move or a copy, and
reading the system clock; the codec writing local time, writing fourteen characters, leaving the
time column out, writing an absent time as a list, reading a number as a time, reading sixteen
characters only, not counting what it could not read, and keeping a nameless entry; the equipment
losing its route, answering with S15F4's body, and losing either of its two warnings; the host
sending S15F3 and losing its warning; registration handing the file store the system clock and
building the in-memory store without the container's; and the partition with S19F3 filed back and
S19F5 citing S15F9 again.

Also fixed on the way: the smoke consumer still asserted that no stream 19 route is declared, so
the first smoke run failed on all three runtimes until the assertion said one is, and which; and
the codec's summary still named two streams.

Recipes and Catalog on net8.0, net9.0 and net10.0; the whole suite on net10.0, 3475 tests and one
skipped as root; the solution builds with no warnings; the package smoke test passes on all three;
both samples print OK in one process and over TCP.

## 93. Stream 15's namespace space, because a quantity takes the unit of what it is compared with

`8059233` - feat(recipes)

The second-largest measure in the partition, producer and reader, was asked the two newest
questions as a whole - does the reference write the vocabulary down somewhere else, and would the
reason refuse a row already served? - and one of its nine rows left it.

S15F39, the namespace space, was refused as "a quantity with no unit that a host does arithmetic
with". True, and the refusal named the arithmetic: the host compares the space left with the size
of what it means to send. A comparison has the unit of its other operand, and the other operand is
LENGTH, which this package has read as a PPBODY's byte count since S15F5 was served. Question four
finished it: LENGTH has no unit in the reference either, and every grant this repository serves
compares a declared one with the room a store has - PPGNT's "No space" at S7F2, GRANT's "No space
available" at S8F2 and S21F2, and S15F6 itself - so "nobody sets the unit" refused four served rows.
Question three gave the rest: the RM family's unused RMSPACE is a U4, and its unused RMGRNT names
"Denied - insufficient space", the refusal the figure exists to predict.

So S15F39/F40 is served at both ends and in both stores. RecipeHost.RequestSpaceAsync sends the
namespace and reads S15F40 as a RecipeNamespaceSpace, Available and Total, accepting any unsigned
format clamped to a U4; a zero-length reply is null, and a body that is not two numbers is null and
a warning. RecipeEquipment answers L[2] { U4 SPACEAVAIL, U4 SPACETOTAL }, or a zero-length list
with a warning saying whether the body was unreadable or the store reported nothing.
IRecipeStore.GetSpaceAsync is a default member answering null, so a store written before this row
says nothing rather than something false.

Both stores take an opt-in NamespaceCapacity - null by default, no limit and no account, because a
limit nobody configured would refuse a download that worked before. The space left is the capacity
less the bodies a namespace holds and the lengths granted into it: a grant reserves its length until
the recipe arrives, so a download declaring no more than the space reported is never refused for
want of it, and a second grant for the same recipe replaces the first one's reservation. The grant
at S15F5 and S20F9, the copy at S15F21 and a move into another namespace at S20F15 are checked; a
rename within one namespace adds nothing and is not, and the application's Add is not either - a
namespace it fills past its capacity reports no space left rather than a figure below zero.
MaximumLength stays a limit on one recipe and is not reported. The file store keeps neither the
capacity, which is configuration, nor the reservations, which are grants in flight, so a restart
gives back the space an unfinished download held.

The partition is 236 declared and 38 refused; producer and reader holds eight - three block
numbers, four checksums under four spellings, and S15F48's unnamed column. Stream 15 serves
twenty-three of its twenty-seven pairs and the equipment declares thirty-one routes.

Stale figures found on the way and corrected: SecsCatalogStream15Tests listed fourteen implemented
pairs, nine chapters out of date, and its count of replies with several items and no RMACK; the
Recipes README said twenty-one served rows carry an undefined name where the catalogue gives
twenty-six, and counted fifteen, three and nine of twenty-seven replies where it is sixteen, four
and ten of thirty-one; and the API reference had two of RecipeHost's rows joined on one line since
the previous chapter. ItemTransfer's codec and a test remark said SPACEAVAIL "would have" read off
RMSPACE, which it now does.

Docs: the Recipes README, API reference and package description, the remarks on the equipment, the
store and the codec, the Catalog README's partition table and a paragraph for this re-read, the root
README's coverage figures, package row and roadmap, CLAUDE.md's layering diagram, figures and a
seventeenth re-read paragraph, and HANDOVER. The host sample asks for PROD's space, a namespace that
does not exist, and a download one byte larger than reported; both samples configure a capacity. The
smoke consumer asserts thirty-one routes, the S15F39 route, a null space without a capacity, the
figures and their text with one, and a refused grant one byte past them.

RecipeNamespaceSpaceTests adds thirteen tests: the account with grants, the exact boundary and a
per-namespace count, a grant replacing its own reservation, copy and move refused and a rename
accepted with nothing changed, the reply's two U4s in order, an overfilled namespace reporting
zero, no capacity and a missing namespace answering empty with a log line each, an unreadable
request, a host reading U2 and U8 and clamping, an unreadable reply logged once, and the file store's
account, its restart freeing a reservation, its refusals surviving a reopen, and an end-to-end run.
And a partition test asserts the argument: SPACEAVAIL and SPACETOTAL undefined, RMSPACE a U4 named
by no row, RMGRNT's "insufficient space" named by no row, PPBODY a B and LENGTH untabled, PPGNT's
and GRANT's no-space codes, S7F1 carrying PPID and LENGTH and served by GEM, and S15F39 not refused.

Thirty-four negative controls, every one caught, two of them only after a test was sharpened: the
in-memory store granting regardless of space, not excluding the recipe's own earlier grant,
counting no grants, counting no bodies, counting every namespace, refusing at the boundary,
leaving a move or a copy unchecked, checking a rename, reporting a negative space wrapped round, a
space for a namespace it does not have, and the wrong total; the file store granting regardless,
counting no grants or no bodies, leaving a move or a copy unchecked, reporting a missing namespace,
and not flooring - which nothing caught until the restart test came back with less capacity than
the directory holds; the codec swapping the two figures, writing a U8, writing an empty reply as
something other than a list, reading only a U4, not flagging an unreadable body, flagging an empty
one, and wrapping a wide figure instead of clamping it - which the U2 and U8 reply did not catch,
since only its total was wide, until a second reply made both wide; the equipment losing its route,
its dispatch, either of its two warnings, or answering with the wrong function; the host sending the
wrong function or losing its warning; and the partition with S15F39 filed back.

Recipes and Catalog on net8.0, net9.0 and net10.0; the whole suite on net10.0, 3489 tests and one
skipped as root; the solution builds with no warnings; the package smoke test passes on all three,
after the consumer's new local was renamed off one it already had; both samples print OK in one
process and over TCP, the host reporting 65501 of 65536 bytes free in one process and 16777181 of
16777216 against the equipment sample.

## 94. Stream 8's blocked request, because a block number is an item and not a stream's

`14ed9eb` - feat(controlprograms)

The producer-and-reader measure's block rows were read with question two - what stands in the
gap's slot - and the answer was in another stream. "Streams 8 and 13 have no block family of their
own" kept S8F7, S8F9 and S13F9 out for nine chapters after stream 21's ITEM family let its own
blocked half in. True, and a sentence about a stream where the gap is an item: BLKNUM is one entry
the reference leaves undefined and streams 8, 13 and 21 name, so the U4 that S21F11 reads it as -
ITEMINDEX's - is the reading wherever it is named. One item does not mean two things in one
repository, which is why GRANT is asserted to agree across three packages. BLKEND, named by streams
8 and 21, was never stream 21's either, and reads as a BOOLEAN off the reference's fifteen flags.
CPID and CPBODY read off PPID's and PPBODY's slots as in every other row of the package. So every
field of S8F9/F10 reads.

So S8F9/F10 is served at both ends and in both stores. ControlProgramHost.RequestBlockAsync sends
L[2] { A CPID, U4 BLKNUM } and reads S8F10's L[4] { A CPID, U4 BLKNUM, BOOLEAN BLKEND, B CPBODY } as
a ControlProgramBlock: a zero-length reply is null, a flag that is not a BOOLEAN is a SecsException,
and an echo naming another program or block is logged and returned as it arrived - the S8F6 rule,
so the caller assembling a program decides. IControlProgramStore gains LoadBlockAsync, defaulted to
"no such block", which is true of a store that cuts none, so a store written before it still
compiles and still answers S8F5. The equipment declares seven routes and answers with the block's
own identifier and number, so a store that hands back the wrong block is caught by the host's echo.

The decision the row forced is where counting starts, which S21F11 never needed because a receiver
there appends. Here the host names a block. The shipped stores count from one -
ControlProgramBlock.FirstNumber - because it is the base whose mismatch is loud: a host counting
from nought asks for block nought and is told there is none, where a machine counting from nought
would hand a host that counts from one its second block first and lose the first without a word.
GEM's SMPLN already starts at one. The size is the machine's - BlockSize on both stores, 64 KiB by
default and at most, the largest power of two off the large object heap - and never travels; BLKEND
says when to stop. An empty program is one empty block, the last, and the boot program has none a
host can ask for.

The file store reads only the block off the disk. Its index keeps each program's length beside the
revision, so the block is chosen before the file is opened, and DurableRecordDirectory gains
TryReadTail: positioned reads that walk the header and the fields to one slice of the payload,
refusing a record whose payload is not the length the index expects or does not end the file. A
record that will not yield the block is refused and logged. Reading the whole record per block, as
S8F5 does, would read a four-megabyte program sixty-four times to send it once.

S8F7 and S13F9 stay, refiled on what is theirs. S8F7 on its missing end: no BLKEND, and the inquire
before it names nothing, so a receiver never learns the last block has arrived. S13F9 on DSDATA:
its end is there - S13F13 closes the data set - but blocks of a payload with no format have no
assembly. The partition is 237 declared and 37 refused; producer and reader holds seven, and stream
8 holds one refused row.

The controls found a defect older than the chapter. A control removing the block reader's
empty-identifier guard was missed, and asking what the guard was for found that text is read with
its trailing padding trimmed - CPID sits in PPID's slot, an A[120] that a host writing fixed-width
fields pads. So a CPID of spaces trimmed to the empty identifier, the boot program's slot in both
stores, and S8F5 handed the boot program to any host that sent one - an L[2] with the firmware -
while the README called it write-only over the wire and a test pinned that for a zero-length CPID
alone. TryReadId now refuses a name that trims to nothing, for S8F5, S8F9, S8F13, S8F15 and the
directory, and the three duplicate guards behind it came out.

Stale on the way. The ControlPrograms README counted stream 8's items "five defined and three not"
from the day the package shipped, where the catalogue gives three and five: it had counted the
items of the rows it served and called them the stream's, and a Catalog test pins the count now.
ItemTransfer's peer and codec remarks still said its blocked half was out, ten chapters after it
went in, and that both ends declare six primaries where they declare eight. The DataSets and
ControlPrograms API references listed a durable store as missing. The file store's remarks said a
host asks S8F9 before S8F5, meaning S8F15.

Docs: the ControlPrograms README - the stream table, a section on a program a block at a time with
the host's loop, the base, the size, the echo and the disk read, the store's seven methods, the
codes, the restart table and the padded CPID - its API reference and package description; the
DataSets README, API reference and codec remark on S13F9's real reason; the ItemTransfer README,
package description and remarks; the Catalog README's partition table, gap paragraph and a
paragraph for this re-read, and its API reference; the root README's coverage figures, package row,
a seventeenth re-read sentence and a roadmap row; CLAUDE.md's layering diagram, anchoring paragraph,
partition figures, an eighteenth-chapter paragraph and the sixth instance of the fake-clock trap;
and HANDOVER. Both samples cut four bytes a block, and the host fetches BOOT-A in two blocks,
compares them with S8F5's program, and asks for block nought. The smoke consumer asserts seven
routes, S8F9 in and S8F7 out, two blocks cut from each store and no block nought, the last of them
read off the disk.

ControlProgramBlockTests adds fifteen tests: blocks counted from one with the last flagged, block
nought and one past the end answered at information and not as a warning, an exact multiple ending
on a full block, an empty program's one block, an unknown program and the unnameable boot program,
a 200,000-byte program assembled from the default size and its first block checked after the pool
has churned, a store written before the method, the request's and the reply's formats sent by hand,
a U1 number read with a negative one and a three-item request refused, a flag that is not a BOOLEAN, an
echo naming another block, a store that hands back the next block caught by that echo, BlockSize's
bounds, and ToString. ControlProgramFileStoreTests adds five: a block off the disk after a restart,
both stores cutting every length from nought to nine into the same blocks at five sizes, a record
cut short and a record of another length each refused with a warning, and BlockSize's bounds; the
write-only test asks a block of the boot program and sends a CPID of spaces to S8F5, S8F9, S8F13
and S8F15. A Catalog test pins stream 8's eight items, and the partition test now says why the
block rows are where they are.

Thirty-one negative controls, thirty caught and one kept as a demonstration. Block nought minus one
wrapped round in uint to a number past any program's end, so TrySlice's base guard refused nothing
the arithmetic did not already refuse - the index is a long now and a control removing the guard is
caught, and the same control on the uint form is kept to show it was decorative. Six more landed
only after something was fixed. Three hung: the project carried Timeout on the two newest files
only, and every hang was in an older file whose every-primary sweep calls the new method - so every
test in the project carries it now, the sixth instance of the trap. The equipment echoing the
request instead of the block's own number was missed until a test drove a store that answers the
next block; the file store handing out the boot program's blocks was missed until the write-only
test asked for one; and the empty-identifier guard was missed, which is how the padded CPID was
found, and is replaced by a control on TryReadId's rule that two tests catch.

ControlPrograms, Catalog, ItemTransfer and DataSets pass on net8.0, net9.0 and net10.0; the
whole suite passes on net10.0, 3510 tests with one skipped as root; the solution builds with no
warnings; the package smoke test passes on all three; both samples print OK in one process and
over TCP.

## 95. Stream 8's blocked send, because a declared length is an end given in advance

`754ce1a` - feat(controlprograms)

S8F7's reason was read back the way the eighteenth chapter read its sibling's, and it stopped one
message short. "Nothing tells the receiver the last block has arrived" - no BLKEND, and an inquire
that names nothing - is true of the ROW and not of the TRANSFER: S8F1 told the receiver the
program's length before the first block was sent. Counted over the whole reference the rule is
exact. Four messages carry a block, BLKNUM beside a payload: S8F7, S8F10, S13F9 and S21F11. BLKEND
is named by the two whose receiver was never told a length - S8F9 names a program and nothing else,
and stream 21 negotiates a block SIZE and never a total - and by neither of the two whose receiver
was, S8F7 after S8F1's LENGTH and S13F9 after S13F1's. A declared length is an end given in
advance. And the inquire's own row name is "Boot/Control Program Load Inquire", so the reference did
not mean it for the boot program alone.

So S8F7/F8 is served at both ends and in both stores, and stream 8 is served whole. The host's
SendBlockAsync sends L[3] { A CPID, U4 BLKNUM, B CPBODY } - S8F10's items less its end, the number in
the U4 that S8F9, S8F10 and S21F11 carry - and reads ACKC8; SendProgramInBlocksAsync inquires with
the whole length, numbers blocks from ControlProgramBlock.FirstNumber, sends an empty program as one
empty block and stops at the first refusal. IControlProgramStore gains SaveBlockAsync, defaulted to
a refusal, which is true of a store that takes no blocks. The equipment declares all eight
primaries, and a body it cannot read - not a list of three, a name of padding, a number it cannot
read as unsigned, a body with no bytes in it - is refused with ACKC8 out loud and logged.

The rules, shared by both stores through ControlProgramSendRun so the two cannot drift. The one
outstanding grant binds to the NEXT transfer, an S8F3 or a run of S8F7s, and the run's first block
names the program; a block naming another is a second transfer on one grant and is refused, as S8F3
is while a run is open, and a new grant begins a new transfer and drops the run. The block that
brings what has arrived to the granted length stores the program, and one that would carry it past
is refused. In order, the first block setting the base - S21F11's two rules, for its reasons: the
machine appends, so where a host counts from does not matter here as it did at S8F9 - and the run
counts in a long, so the number after uint.MaxValue does not wrap to nought, and a U8 BLKNUM past
any U4 is clamped rather than wrapped. Capacity is checked at the first block, the first moment a
name is known, and a replacement is not a new program. The empty CPID is the boot program's slot and
takes no block.

A refused block changes nothing - the grant and the blocks already taken stand - which is chapter
91's rule for the rename and the same reason: ACKC8 has one refusal, and "nothing happened" is the
meaning a host can always act on. The file store writes nothing until the last block and then one
atomic record, with the blocks written one after another behind one length - a pieces overload in
DurableRecordDirectory, so a program a host cut small is never joined into one buffer on the large
object heap by its store - and a test pins that record as byte for byte the one AddAsync writes. The
last block is taken only once the record is committed, so a disk that refuses leaves the run waiting
for the same block, and a test makes the disk refuse in its own terms. A run in progress is a
transaction in flight and is not durable: a restart ends it the way an interruption ends, and the
host inquires again.

Two things fell out of serving it. The served S8F13 named a CPID and aborted the anonymous grant
whatever it said: an abort of a NAMED transfer, in a stream whose only named transfer was refused.
It names the run now - Denied for another program's name, Accepted for the run's, and a grant no
block has named still aborts under any name, because an anonymous transfer has no name to check. And
a program sent this way has no revision, because S8F7 carries no SOFTREV: a replacement clears the
one it had, as a stream 15 send clears a recipe's version. Which changed a statement in four
documents - "no row creates a named program" - into the true one: no row gives a program a
revision, and AddAsync is still the only door for that.

The partition is 238 declared and 36 refused; producer and reader holds six, nine streams hold the
refusals and eleven are served whole. A Catalog test counts the four block-carrying messages and
asserts BLKEND sits exactly where no length was declared, so the rule cannot drift into a story.

Docs: the ControlPrograms README - the stream table, a section on a program sent a block at a time
with the host's loop, the binding and the four rules, the store's eight methods, the restart table,
the abort, the atomic record and AddAsync's door - its API reference, package description and the
hosting extension's remarks; the ItemTransfer README, package description and remarks, and the
DataSets README, API reference and codec remark, each of which said S8F7 was out; the Catalog
README's partition table and a paragraph for this re-read with the four rows, and its API
reference; the root README's coverage figures, package row, an eighteenth re-read sentence and a
roadmap row; CLAUDE.md's layering diagram, two revision sentences, the partition figures and a
nineteenth-chapter paragraph; and HANDOVER, whose lead is now S13F9. The host sample sends a named
program in three blocks and fetches it back, and the equipment sample's seeding comment now says why
the store is still the only door for a revision. The smoke consumer asserts eight routes with S8F7
among them, a blocked send into the in-memory store, and one into the file store read back by a
second store over the same directory.

ControlProgramSendBlockTests adds thirty-three tests, every one with a timeout: the end at the
granted length, an overshoot refused and the right block completing after it, an empty program
under a grant of nought, the base set by the first block at four bases, no wrap past uint.MaxValue,
a gap, a repeat and a step back refused with nothing changed, another program's block, S8F3
mid-run, a new grant dropping the run, the abort naming the run and an unbound grant aborting under
any name, a replacement dropping its revision, capacity at the first block, the boot program
untouched and its slot refused, a store written before the method; the file store writing nothing
until the last block and cutting the program as a restart would, the record written in pieces equal
to the one written whole, a restart ending the run, and a refused last write changing nothing; both
stores answering a twenty-one-step script identically; and over the wire a round trip read back
whole and by S8F9, the same into a file store across a restart, an empty program, a refused grant
and a refused block stopping the host, the block size's bounds checked before anything is sent, the
body's three formats, seven unreadable bodies each refused out loud, BLKNUM in U1, U2 and U8, a U8
past any U4 clamped, the host numbering from one and declaring the whole length, the abort over the
wire, and a block sent without the reply bit still taken. Four older tests said S8F7 was out and now
say it is in, and the every-primary sweep sends one.

Forty-one negative controls, forty caught and one kept as the honest limit. One was missed and is
caught now: the file store keeping a run across a new grant, because only the in-memory store had a
new-grant test and the script both stores answer never inquired mid-run - it does now, and a block
numbered as the dropped run's next one has to begin anew in both. Three tests were written so that
a control had something to land on, and each says so: a U8 BLKNUM past any U4 wrapped rather than
clamped, a host numbering from nought - which the stores accept, the first block setting the base,
so only the numbers on the wire show it - and a file store whose index took the last block's length
instead of the whole. The one kept: the file store joining the blocks before it writes. The record
is the same bytes either way and the difference is a large object heap allocation no wire can see,
which is why the pieces overload exists and not something a test can observe. One anchor matched
twice - SendProgramAsync inquires with the same line - and was narrowed.

ControlPrograms, Catalog, ItemTransfer, DataSets, Recipes and Gem pass on net8.0, net9.0 and
net10.0 - the last four because DurableRecordDirectory is compiled into each; the whole suite
passes on net10.0, 3544 tests with one skipped as root; the solution builds with no warnings;
the package smoke test passes on all three; both samples print OK in one process and over TCP, and
a second TCP run over the same directory finds the program the first one sent.

## 96. Stream 13's blocked send, because a block is a piece of the stream's own whole send

`2610dd0` - feat(datasets)

S13F9 was the last block row in the reference still refused, held under producer and reader for
its PAYLOAD: DSDATA is defined nowhere, so two blocks of one could be the bytes of one encoding cut
in two, two items that join into a list, or two items of the whole's format each carrying a run of
its values - and stream 13's DS* family chooses nothing. The question that moved it is the one
that emptied the retired shape measure: which served row plays the same part. The stream's own
S13F3 does. DSDATA is one item there - this package has carried it as the encoded item that
arrived since the stream went in - and one name does not mean two things in one stream, so a
block's DSDATA is an item too, which retires the bytes reading, the one HANDOVER's lead had
proposed and then argued against. And a block is a piece of a whole, so one block must BE the
whole, which retires the list reading: a data set sent in a single block would come back as a list
of one. What is left is a run of the whole's values in the whole's format, and both blocked sends
already served are exactly that at the one format their streams fix - S8F7's CPBODY and S21F11's
block, which ITEMPART makes a B, are runs of a B's bytes. The end needed nothing new: of the
reference's four block messages BLKEND is named by the two whose receiver was never told a length,
S13F1 tells this one, and LENGTH counts values wherever this repository reads it - ItemTransfer
says so outright. So S13F9/F10 is served at both ends and in both stores, stream 13 is served
whole, and the producer-and-reader measure holds no block row.

The host's SendBlockAsync sends L[4] { U4 DSID, U4 DATAID, U4 BLKNUM, DSDATA } and reads ACKC13,
taking the item as SendAsync does; DATAID is a parameter there and nowhere else, because only the
caller knows which run a block belongs to. SendInBlocksAsync cuts a DataSetPayload before it opens
- a list between its elements, an array in whole values, at most 64 KiB of values a block, an
empty data set as one empty block - so a payload that is not one well-formed item is refused before
the equipment is told a length; it then opens with the value count, sends every block under one
DATAID numbered from DataSetBlock.FirstNumber, and stops at the first refusal. IDataSetStore gains
SaveBlockAsync, defaulted to NotAvailable, which is true of a store that takes no blocks and is not
InvalidData, which would blame values nobody looked at. The equipment declares all eight
primaries, and a body that is not four items is refused InvalidData and logged.

The rules both shipped stores keep, each with a test: the first block after an open for send sets
the run's base number, format and DATAID; each later block must carry the next number, the same
format and the same DATAID without taking the value count past LENGTH; the block that reaches
LENGTH stores the data set. A refused block changes nothing - InvalidDataSet when the data set is
not open for send, InvalidData otherwise - the rename's rule from chapter 91 and stream 8's from
chapter 95. S13F3 or a close mid-run is refused InvalidData, because fewer values than were
declared are not the data set; a granted open of either kind abandons the run, stream 13 having no
abort, and a refused open changes nothing. Until the last block the directory, the status and a
read report what was there before.

The stores join blocks at the level of the encoding and never decode one: a run keeps each block's
body, and the last writes one new header with the lengths summed - the minimal number of length
bytes, which a join of 120,000 bytes needs three of. The file store writes the record from the
pieces through the overload chapter 95 added to DurableRecordDirectory, so a run is never copied
into one array on its way to the disk; a write the disk refuses leaves the run waiting for the same
last block and the previous record standing. ReceivedCount and ReceivedCountAsync report a run's
progress to an operator, since nothing on the wire does.

Writing the rules for a second store found a defect in the first, by the rule the stream 7 matrix
chapter wrote down. DataSetInMemoryStore granted an open for read of a data set that had been
declared and never sent - a LENGTH with nothing behind it - where the file store refused it, S13F16
reported no data set, and the in-memory store's own remarks said a declaration is not a data set.
Both refuse it now with NoSpace, and a test drives both, including mid-run, where the refusal must
leave the run to complete.

SecsCatalogRefusalPartitionTests loses S13F9, so 239 of the reference's 274 primaries are declared
and thirty-five refused, producer and reader holds five, and eight streams hold the refusals with
twelve served whole. A new test pairs each of the three block rows with its stream's whole send -
S8F7 and S8F3's CPBODY, S13F9 and S13F3's DSDATA, S21F11 and S21F7's ITEMDATA - and pins that
DSDATA is undefined, that LENGTH is in S13F1 and that S13F9 names no BLKEND. The root README, the
Catalog README and CLAUDE.md carry the figures; CLAUDE.md gains the twentieth chapter's paragraph,
and the layering entry for DataSets says how the blocked send is read. The DataSets README replaces
its leave-out with a section on the blocked send, and corrects a sentence that had a host finding a
data set with S13F13, the close, where it means S13F11; the API reference, the ItemTransfer README
and peer remarks, the Catalog API reference, two catalogue test comments and HANDOVER, whose lead is
now S19F9 - the one checksum the machine mints - follow. The host sample sends a thousand U2s in
four blocks and reads back one U2[1000]; the smoke consumer asserts eight routes with S13F9 among
them, a blocked send into the in-memory store through the interface's default method, and one into
the file store read back by a third store over the same directory.

DataSetSendBlockTests adds thirty-six tests, every one with a timeout, and the project carries
the attribute on every test now: the assembly of an array, a list, text and an empty data set, one
block equal to the whole send; the rules one by one, a run refused at the largest item SECS-II can
encode, and the script both stores answer identically; the file store writing nothing until the
last block, a restart ending the run, a three-byte header and a refused write; and over the wire a
round trip, a list's elements and an array's values never split, a refused open and a refused block
stopping the host, a malformed payload and an out-of-range block size refused before the wire, a
body of three items and one of five refused out loud, BLKNUM in U1, U2 and U8 with a U8 past any U4
clamped, one DATAID per run, and ACKC13 read off its table. Four older tests said S13F9 was out and
now say it is in, and the every-primary sweep sends one.

Fifty-three negative controls, fifty-one caught and two kept. Five were missed on the first run and
are caught now, each by a test written so the control had something to land on: the cap that stops
a run joining into an item larger than three length bytes can describe, a header with no length
bytes - which SECS-II forbids and the codec had been refusing with nothing to show it - a block
size cut by bytes rather than whole values, a five-item body read as its first four, and a U8 block
number wrapped rather than clamped. The two kept: the bound in the codec's skip, which only makes a
truncated element fail where it is rather than at the end, every caller comparing the end with the
length - an equivalent mutant; and the file store joining the blocks before it writes, the same
bytes on the disk and a large object heap allocation no wire can see, which is chapter 95's limit
again.

DataSets, Catalog and ItemTransfer pass on net8.0, net9.0 and net10.0; the whole suite passes on
net10.0, 3581 tests with one skipped as root; the solution builds with no warnings; the package
smoke test passes on all three; both samples print OK in one process and over TCP, and a second TCP
run against an equipment restarted over the same directory lists the data set the first one sent in
blocks.

## 97. S19F9's checksum stays, because a checksum is one function implemented at two ends

`2663ad9` - test(catalog)

The lead the last chapter left was S19F9/F10, the one checksum the machine mints, asked a question
the block rows never needed: what does the reader do with the value? It is the first re-read in
this repository that moved no row, and the reason the four checksum rows share came out of it
sharper rather than weaker.

There were two readings. A host that only compared one CKSUM with an earlier one would need neither
a format nor an algorithm - the lock token's position with the ends swapped. But no other row in
the reference names CKSUM, so the earlier value is the same machine's, and what that host asks is
whether the recipe changed - which S19F3's TIME, served since chapter 92 and set by every send,
already answers. A reading that makes a row redundant is a reading to doubt. The row's name decides
the other reading: the reference has six verify pairs, every primary the host's, and the other five
carry the host's copy for the machine to compare - stream 7's three the whole body, S15F11 and
S20F19 a checksum. A verify compares with the verifier's own copy, and at S19F10 the verifier is the
host, which must recompute the machine's checksum.

So a checksum is one function implemented at two ends, whichever end compares, and the reference
names none: no spelling is defined, no item has SUM in its name, and the unused VERIFY family gives
a type as untabled text, a depth, a verdict and a flag. Question 4 keeps that a reason: every
vocabulary served here as the machine's own is implemented at one end - SFCD and RIC are codes the
host names and the machine performs, the validator a rule only the machine applies - and stream 7's
verifies need no agreement because they compare the body whole, under the identity. A host that
wants S19F9's capability uploads the body at S15F9 or S20F13.

Question 3 found a reading for the reply, and it moves nothing: VFACK is the only undefined verify
acknowledgement, and VERIFYRSPSTAT - a B[1] verdict with OK, Denied and Verification failed that no
row names - fills its slot as RAC fills RIACK's. VERIFYSUCCESS cannot, a BOOLEAN's zero being false.
The checksum in the primary is what refuses S15F11 and S20F19.

All of it is one test in SecsCatalogRefusalPartitionTests, so the reason cannot drift back into a
count, and the partition is unchanged at 239 declared and 35 refused. CLAUDE.md gains the chapter's
paragraph and the rule it leaves - when a refusal survives every question, write down which and
why, because the reading that keeps a row is the half nobody records - and the producer-and-reader
rows it keeps are restated as a checksum both ends compute and a column with no name, the block
number and the quantity having left. The Recipes and Catalog READMEs say the same, and the handover
points the next chapter at the padded-identifier sweep. Two stale figures turned up on the way: the
partition file's own header said thirty-eight refused, and two comments counted four checksum
spellings where there are three in four rows.

Sixteen controls, each breaking one fact the new test pins - a CKSUM in another row, the directory
without its TIME, a defined CKSUM, an item with SUM in its name, S19F9 renamed or carrying a copy,
VERIFYSUCCESS not a BOOLEAN, VERIFYRSPSTAT named by a row or given a fourth code, VERIFYTYPE or SFCD
given a table, stream 7 acknowledging with VFACK, a verify sent by the equipment, TIME of any
length, and S19F9 or S20F19 moved in the partition - and the new test fails under every one alone.

Catalog passes on net8.0, net9.0 and net10.0; the whole suite passes on net10.0, 3582 tests with
one skipped as root; the solution builds with no warnings; the package smoke test passes on all
three.

## 98. A list of n identifiers is n, because only the host's own empty list means every

`d069c71` - fix(gem,objects,itemtransfer)

The lead the last chapter left was the padded-identifier sweep: stream 8's text identifier had been
read trimmed with the empty one meaning a slot, and nobody had asked each other codec what its
empty identifier means. The answer was mostly harmless. A field of spaces trimmed to the empty one
reads as empty, and every package that gives the empty field a meaning gives it the standard's -
ITEMTYPE at S21F1, a reserve with no carrier at E87, a recipe identifier the store treats like any
other - while Gem's stream 7 stores refuse an empty PPID on every write.

What the sweep found instead was one step to the side: list readers that dropped what they could
not read. A zero-length U4, text that is not digits, a number no U4 holds, a PPID or ATTRID that is
not text, a blank name - each was skipped, so a list of one unreadable element became the list of
none, and the list of none is the request for every one. S1F3 answered with every status variable,
S2F37 switched every event, S2F33 deleted the report it was defining, S2F35 unlinked every report
from the event, S7F17 deleted every program - from a list of one empty PPID, one number, or no body
at all - and S2F43 suppressed the whole stream. In Objects, S2F55 to S2F61 handed a provider the
empty list, and S14F1, S14F19 and S1F19 asked every stream 14 provider for every attribute; S21F3
did the same in ItemTransfer. The single-identifier rows had the other half of it: S6F7, S6F15,
S6F17, S6F19 and S6F27 read an absent or unreadable identifier as zero, a real identifier a model
may declare. Two casts wrapped 2^32 onto zero at S2F33 and S2F35, where Objects clamped it onto the
largest U4.

The rule now is that a list of n is n, and only the host's own zero-length list means every. Gem's
ReadIdList keeps one position per element, null where it could not read one, and a bare value is
one position whether or not it reads. A row that changes something refuses the element with the
code it already has for a bad one - ERACK UnknownEvent, DRACK and LRACK InvalidFormat, an oversized
identifier as unknown, ACKC7 LengthError for a delete whose body is not a list of text. A row that
answers keeps the position with a zero-length item, E5's answer for an identifier the machine does
not have: S1F3, S2F13, the four namelists, S5F5 and S2F47. A single-identifier row answers an
unreadable identifier as an unknown one. Objects passes a provider only the readable identifiers,
fills the unreadable positions afterwards and does not ask at all when none could be read; its
attribute name list is refused whole when it holds anything that is not text, which S1F19 can now
say with ERRCODE 1. ItemTransfer keeps a blank ATTRID as a name that matches nothing, and reads a
bare one as a list of one. A zero-length PPID inside S7F17's list is one identifier, asked about
and answered NotFound.

Thirty-nine tests in three new files - GemListPositionTests, ObjectListPositionTests and
ItemListPositionTests - and twenty-four controls, every one caught. One was caught only after a
test for a bare unreadable identifier was added: the first draft drove lists alone, and the bare
branch was the one a control removed with the suite green. CLAUDE.md has the rule as a paragraph:
when a reader skips an element, ask what the shorter list means.

One stale figure turned up on the way: the root README's roadmap row for what is next still said
thirty-six refused primaries where the partition holds thirty-five, in the one sentence
SecsCatalogDocumentedFiguresTests had no site for. It has one now, which failed against the old
text before the text was corrected.

The next lead is the same defect one reader along: S2F41's ReadCommandParameters drops a pair it
cannot read and keeps the last of a repeated name, so a command runs with fewer parameters than
the host sent and HCACK can say it was performed. The partition is unchanged, 239 declared and 35
refused.

Gem, Objects, ItemTransfer and Catalog pass on net8.0, net9.0 and net10.0; the whole suite passes on
net10.0, 3621 tests with one skipped as root; the solution builds with no warnings; the package
smoke test passes on all three.

## 99. A list of n parameters is n, because a command runs with what the host sent or not at all

`f1c2e46` - fix(gem,subsystems,processjobs,wafermap)

Chapter 98 left one lead, the same defect class one reader along: S2F41's parameter list skipped a
pair it could not read - a name with no value, a name that was not text, a list where a pair
belongs - and a repeated name kept the last value, so a command ran with fewer parameters than the
host sent and S2F42 answered Accepted. S7F41 reads the same list through the same reader. Asked of
every package that reads a parameter list, the answer was the same in three more. Subsystems
skipped a short entry at S18F1 and read a value that was not text as the empty string. ProcessJobs
dropped an S16F17 entry, so the reply was shorter than the request and every code after the gap
answered the wrong name. WaferMap skipped a map element that fit none of its three shapes, so a map
of five rows with one malformed came back as four.

And chapter 98's sweep had missed a list reader of its own class, because it looked at the Entries
loops and ProcessJobs reads identifier lists through ReadMaterial, which dropped a blank or a
non-text element. S16F25 with one unreadable MID unbound every piece of material; S16F27 with one
unreadable name read every parameter; S16F1 and S16F15 took less material than the host named;
S16F21 reordered a shorter queue and S16F23 commanded fewer jobs.

The rule is chapter 98's carried to parameters, and each row refuses with the code it already has.
S2F42 answers HCACK 3 with a CPNAME/CPACK entry per refused parameter - 1 for a name that is not
text, echoed as it arrived; 2 for a name given twice; 3 for no value or more than one - and the
handler is never run. S7F42 has no parameter code in CMDA, so it answers CannotPerformNow. S18F2
answers HCACK 3 with the faults, and the store is not asked. S16F18 gives one CPACK per entry sent,
an unreadable one answered where it stood and not applied. S16F2, F16 and F26 answer PJACK 1, S16F22
HCACK 3, S16F24 and S16F28 empty. A map that cannot be read whole is refused the way a body of the
wrong shape is - MDACK Rejected where the equipment sends it, a SecsException where it answers a
request - and nothing is saved. Objects was already strict - S2F49, S14F9 and S14F27 refuse the
whole message - and is the precedent.

Two readings were chosen rather than found, and the docs say which. Gem hands its handler a
dictionary, so a repeated name is refused, since keeping either value would be choosing for the
host; Subsystems hands its store a list, so it keeps both and the store decides. And a blank name
is a name at both ends, where a blank identifier in a list that changes something is refused,
because it names nothing the machine could have.

Forty-one tests in four new files - GemCommandParameterTests, SubsystemParameterTests,
ProcessJobListPositionTests and WaferMapEntryCountTests - and twenty-six negative controls, every
one caught. One was caught only after a second pass, and it was chapter 98's lesson again: the first
draft drove ProcessJobs' material lists as lists, and a control that read a bare number as the list
of none passed until a test sent one bare. The Gem, Subsystems, ProcessJobs and WaferMap READMEs and
API references say what a host gets for a list it sent, and HANDOVER names the host end of the same
reply as the next lead: GemHost returns S2F42's HCACK and drops the parameters the equipment named.

Gem, Subsystems, ProcessJobs and WaferMap pass on net8.0, net9.0 and net10.0; the whole suite passes
on net10.0, 3662 tests with one skipped as root; the solution builds with no warnings; the package
smoke test passes on all three.

## 100. A reply's list of n faults is n, because a refusal nobody can read is a refusal nobody learns of

`80313da` - fix(gem,subsystems)

Chapter 99 taught the equipment to name the parameters it refused - HCACK 3 with each CPNAME and its
CPACK - and nothing at the host could hear it. GemHost.SendCommandAsync returned HCACK and dropped
S2F42's list, so a host told 3 learned which parameter only from a trace. That was the lead chapter
99 left, and it was a public API addition, so it is a result type rather than a changed return.

GemHost.SendHostCommandAsync sends the same S2F41 and returns GemHostCommandResult: the HCACK,
IsAccepted (Accepted or CompletionLater), and a GemCommandParameterFault per entry of the list, in
the order the machine sent them. SendCommandAsync is now that method's Acknowledgement, so the two
cannot drift. GemCommandParameterAcknowledgement is CPACK's third enum in this repository and the
second with no member at zero, because the list carries the parameters that were wrong; it is
asserted against the reference's table and name for name with Subsystems', and the equipment now
writes its codes through it rather than through three private bytes.

Reading the list whole found the same defect one package along. SubsystemHost kept only the S18F2
entries of two with a code it could read, and read a name echoed as a number as the empty string, so
a machine that refused a parameter without a code beside it was reported as having refused the
others alone. Both hosts now keep every entry in order: a CPACK outside the table - zero included -
or a missing one reads as Other, a reserved one is logged, a bare entry is a name with no code, and
a numeric name reads as its digits. A fault list is the machine's answer, and an entry the host
cannot read keeps its place.

The rule is chapter 99's from the other end: a reply's list of n is n at the end that reads it.
CLAUDE.md says so, and says that when an equipment end starts saying something new, the host end
that has to hear it is the next thing to read.

Eight tests - GemHostCommandResultTests, one CPACK agreement test, two cases in
SubsystemParameterTests - and sixteen negative controls, every one caught. One control also failed
an unrelated GemMessageTests test once, in 22 ms; neither the control run alone nor the suite
seventeen times repeated it, and HANDOVER records it as unreproduced. The host sample now sends
START through the new method and a repeated LOTID, printing the fault; the smoke consumer touches
the new types from the packed assembly. The Gem and Subsystems READMEs and API references describe
the result, and the Gem reference's reserved-code table and site counts gain CPACK. HANDOVER names
the next lead: Objects' three S2F49 tolerances - an entry of more than two items read as its first
two, a list CPVAL read as text, and a DATAID read as zero or clamped - and the S2F50 reader at the
other end of that row, which has GemHost's and SubsystemHost's defects together: a zero-length HCACK
reads as Accepted, a reserved one is cast, a fault with a numeric name or no code is skipped, and a
zero-length CPACK reads as Accepted. Neither of Objects' two enums for those items is asserted
against the reference, which makes it the fourth reader of both.

Gem, Subsystems and ProcessJobs pass on net8.0, net9.0 and net10.0; the whole suite passes on
net10.0, 3670 tests with one skipped as root; the solution builds with no warnings; the host sample
prints OK; the package smoke test passes on all three.

## 101. S2F49 runs with what the host sent and S2F50 is read whole, because the last parameter reader and its reply had both defects

`6090feb` - fix(objects)

Chapter 100's lead was Objects' three S2F49 tolerances, and reading the row whole found every
defect chapters 98 to 100 had closed in Gem, in one package. ObjectCodec read an entry of more than
two items as its first two, a CPVAL that was a list or an array as the empty string or its first
value, and a name with no value as a parameter set to nothing; a pair with no name was skipped, so a
command ran with less than the host sent and was answered as if it had all of it. The reader now
hands back every fault: a value this end cannot read names its parameter with CPACK 3, a name that
is a number is named by its digits with CPACK 1, and a pair with nothing to name refuses the command
with nothing to name. S2F49 answers HCACK 3 with the list; S14F9 and S14F27, which share the reader
and have no list to name one in, refuse the whole message. What stays tolerated is what loses
nothing: a flat run of pairs, one number where the catalogue says A, and a name given twice, kept
twice because the handler gets a list.

The identifiers were the clamp HANDOVER said chapter 98 had refused everywhere else. A DATAID that
was not a U4 reached the handler as nought or as 4294967295, an S2F51 report ID that wide was bound
as another report, an S2F63 diagnostic request was answered for a DATAID the host never sent, and
the in-memory provider filed an alarm wider than a U4 under 4294967295, so two of them became one.
Each now refuses with the code it has - HCACK 3, a binding not made, a zero-length DATAID and no
data - and an alarm is filed and reported as itself, as a U8 where a U4 cannot hold it. S2F62 with
an unreadable ALCD or ALID fails the reply rather than reporting alarm nought, and an S2F64 echo the
host cannot read is logged and the data still handed over.

The other end had GemHost's and SubsystemHost's defects together. EnhancedServicesHost.CommandAsync
read a zero-length HCACK as nought, which is success, cast a reserved one, and skipped an S2F50
entry whose name was not text or that had no code. Every entry is kept in order now: a numeric name
reads as its digits, and a missing, unreadable or reserved CPACK reads as Error, the first code E5
reserves, the reserved one logged. An HCACK that cannot be read is no answer and throws, and a
reserved one is the new EnhancedCommandAcknowledgement.Other, at 7. Both enums are asserted against
the reference's tables in EnhancedCodesAgreeWithTheReferenceTests, which makes Objects the fourth
reader of HCACK and CPACK that CLAUDE.md names, and CPACK's zero is this package's own, said beside
ProcessJobs' one.

That sentence had named three readers of each and the fourth was asserted nowhere, so CLAUDE.md now
says a list of the packages that read an item is a claim about every package, checked with a grep.
The same check undid HANDOVER's claim about the clamp: a grep for Math.Min(..., MaxValue) finds
about seventy sites in eleven packages, among them S8F9's block number and S13F1's data set
identifier, and HANDOVER makes classifying them the next chapter's lead.

Thirty-six tests - EnhancedCommandParameterTests and the two agreement tests - and thirty-three
negative controls, every one caught. The equipment-side pair helper takes a host logger, the ragged
S2F50 test now expects the entry with no code in its place, and the test project references the
catalogue for the agreement tests. The host sample's chamber names PPID when it refuses a program it
does not hold, and the host prints the fault; the smoke consumer checks Other is 7 and Error is 4
from the packed assembly. The Objects README and API reference describe both ends, and HANDOVER
records the chapter.

Objects passes on net8.0, net9.0 and net10.0; the whole suite passes on net10.0, 3706 tests with
one skipped as root; the solution builds with no warnings; the host sample prints OK; the package
smoke test passes on all three.

## 102. A number is read as itself or not at all, because a clamp keeps order and loses identity

`8c5a6e5` - fix(transfer)

Chapter 101 found HANDOVER's claim untrue that chapter 98 had refused the clamp onto a type's
maximum everywhere but Objects: a grep for Math.Min(..., MaxValue) under src/ finds sixty-eight
sites in eleven packages. This chapter classified all of them by one question - does this end match
the number, or only order it? - and fixed the four transfer packages.

A clamp keeps order and loses identity. A namespace's free space compared with a LENGTH, a block
size a receiver grants or reduces, a code compared with a table that stops short of 255: each comes
out of every comparison the same at 4294967295 as above it, so those clamps stay. An identifier, a
correlation DATAID, a block number and a length the body is checked against are another number once
clamped. The reason the codecs gave - "dropping the message would hide which data set the sender's
bug is about", stated in stream 13 and copied as "the same rule the other E5 packages keep" - is
defeated by exactly those: the clamp did not hide the data set, it named a different one. S8F9 asked
for block 4294967296 was answered with block 4294967295; S13F1 with a DSID that wide opened another
data set; S21F11's first block that wide began a run at a number the sender never used.

So every matched number in streams 8, 13, 15/20 and 21 is read as itself, and a row that cannot read
one answers with the code it already has for a body it cannot read. ControlPrograms: S8F1's LENGTH
and BLKNUM at S8F7, S8F9 and the host's S8F10. DataSets: every DSID, DATAID, LENGTH and block number
at S13F1, F3, F5, F7, F9, F13 and F15, and at the host's S13F8 and S13F16. ItemTransfer: S21F5's
DATAID and LENGTH, S21F7's and S21F9's DATAID, BLKNUM at S21F11 and the host's S21F12, and S21F15's
DATAID. Recipes: S15F5's and S20F9's LENGTH. A field that is there and unreadable now refuses, where
it used to read as nought - a length of nought grants an empty body, and nought is a correlation
number too; a field that is absent keeps its documented default. The host's S13F12 leaves out an
entry no U4 holds, as it already left out one that was not a number, and now counts both and logs
the count.

Three clamps stay on purpose and say why: Recipes' namespace space, ItemTransfer's BLKSIZE, and the
host-side length columns of S13F2/F6, S21F2 and S15F4/S20F4. The first two are only ordered; the
third is only reported, and a uint property cannot say "unreadable", so that fix is a change to a
public type and is left for a chapter that decides it. Every remaining site is classified in
HANDOVER: twenty-three in Gem for chapter 103, and Subsystems, Material, ProcessJobs, Carriers and
WaferMap for chapter 104 - which starts by re-reading WaferMap's counts, where the rule began.

CLAUDE.md states the rule. Each codec's TryReadU4 or TryReadLength carries it in its remarks, and
the four package READMEs and three API references say what a host now sees. No public member
changed, so the samples and the smoke consumer do not.

Twenty-one tests in four new files - ControlProgramNumberTests, DataSetNumberTests,
ItemTransferNumberTests and RecipeLengthTests - drive each row over the wire with a number one past
any U4, with one that is there and is not a number, and with the largest U4 in a wider format, which
must still be itself. Two older tests asserted the clamp and are restated: S8F7's wide block is
denied and the host's real first block then starts the run, and S13F9's wide block reaches no store.
Forty-three negative controls, one per reading site plus each helper wrapped and saturated, are all
caught; the one that was missed at first - S13F7 with a bare DSID that wide - found a case no test
sent, and has one now.

ControlPrograms, DataSets, ItemTransfer and Recipes pass on net8.0, net9.0 and net10.0; the whole
suite passes on net10.0, 3727 tests with one skipped as root; the solution builds with no warnings;
the host sample prints OK in one process and over TCP against the equipment sample; the package
smoke test passes on all three.

## 103. A matched number is read as itself, and no event is raised for a body it cannot describe

`4710bcd` - fix(gem)

Chapter 102 classified sixty-eight clamps onto a type's maximum and fixed the transfer packages;
this chapter is Gem's twenty-three, at both ends. Reading the sites rather than the plan moved one
of them to another list and found two defects the plan did not name.

The equipment. S2F1, S2F5, S2F7 and S2F9 clamped a SPID onto 4294967295, so S2F5 handed back that
program's text and S2F7 ran it. Each reads the SPID as itself now and refuses one no U4 holds with
the code it already had for a body it cannot read. S2F39 refuses a DATAID no U4 holds as
DuplicateOrInvalid and a DATALENGTH no U4 holds as NoSpace, without asking the delegate - whose
default grants everything, so a clamp asked it about 4294967295 and it said yes. S2F1, S7F1 and
S7F13 clamped a declared length onto an int, and a store whose limit is the largest int granted
it; a length no int holds is NoSpace now without asking the store. The four name-lists, S1F12,
S1F22, S1F24 and S2F30, echo the identifier they were asked about as itself, a U8 where no U4
holds it.

Reading S2F1 found the first defect: an inquire this end could not read left the previous one's
grant standing, so the S2F3 after it was filed under a program the host had not named. Any refused
inquire takes the grant back now.

The host. S6F28 and S2F12 skipped an entry they could not read and clamped a wide one, so a list of
n came back shorter, or naming a report or a program nobody sent. Both throw, chapter 101's S2F62
precedent. Every stream 6 primary the host answers - S6F1, F3, F5, F9, F11, F13 and F25 - reads its
DATAID, TRID and SMPLN as themselves and refuses a body it cannot read whole. And it raises
nothing, which is the second finding: each used to raise its event for a body it could not read,
with the refusal already set and nought where the number was, so a handler that set its own answer
acted on numbers the machine never sent. S6F5 raised a DATALENGTH that was not a number as nought,
with the grant left at Ok, and a host granting whatever fits granted it. S6F11 also skipped a
report it could not read and acknowledged the rest as Accepted - a list reader on the host's
primaries that chapter 98's sweep never reached. The line is what the arguments can say:
ExceptionReceived still fires for an unreadable post, because a string can be empty and a time
null, and S6F1 still raises a group whose time will not parse.

S5F18's ERRCODE was the twenty-third site and keeps its clamp. It is a reason handed to the caller,
neither matched nor ordered here, and ErrorCode is a public uint: the fourth reported number,
beside the three length columns, all waiting on one public-type decision.

31 tests in GemNumberTests, one older test restated - S6F5's, which had asserted the raise - and 44
controls, all caught.

Gem, Objects and Catalog pass on net8.0, net9.0 and net10.0; the whole suite passes on net10.0,
3758 tests with one skipped as root; the solution builds with no warnings; the host sample prints
OK in one process and over TCP against the equipment sample; the package smoke test passes on all
three.

## 104. Streams 3, 4 and 18 read a number as itself, and the event rule reaches streams 5 and 10

`550b3a5` - fix(material)

Chapter 102 classified sixty-eight clamps onto a type's maximum and chapter 103 fixed Gem's; this
chapter is Subsystems' and Material's, at both ends. Reading the sites found five defects the plan
did not name, one of them back in Gem.

Subsystems. An SSID that travels as a number, the VID at S18F5, F6 and F7, S18F11's CEID, S18F13's
ALID and S18F16's STATUS were each clamped onto the field's maximum, so a VID one past any U4 read
or wrote variable 4294967295. Each is read as itself now. The equipment refuses with the code its
row has - HCACK InvalidParameter, SSACK UnknownVariable, and for the two rows with no code the
answer for a subsystem or variable that does not exist - and never asks the store. The host throws
on a reply that echoes one; a STATUS that is there and is text, a list or past 255 fails S18F16,
where an absent or zero-length one is still nought. ListAsync dropped what it could not read - an
entry short of three fields, a flat run with a field left over, an SSID past any U4 - so a machine
with three subsystems was reported as having two; it throws now, and the empty listing is the one
that says none. And a report the host could not read was answered with ReportAcknowledgement,
Accepted by default, and raised with whatever had been read. It is answered Other, the one code in
SSACK's table that claims nothing, and raised to nobody.

Material, stream 3. Every LOC, DESTLOC and MATLSTATUS, and S3F15's DATAID, is read as itself: an
S3F11 to destination 4294967296 used to move the lot to 4294967295. The host answers S3F5, F7, F13
and F35 Denied for a number it cannot read and raises nothing, and S3F2, S3F4 and S3F10 throw for an
entry they cannot read where the entry used to be dropped. QUA and TTC are reported numbers - handed
to the caller and neither matched nor ordered - so they keep their clamp, read through two helpers
named Reported, and a test pins it so the chapter that changes their types fails on purpose.

Material, stream 4. A port no byte holds, an MCINDEX no U4 holds and S4F19's DATAID are refused.
Three defects came with them. S4F1 and S4F17 with no readable port were logged and dropped like the
seven posted steps, so the sender sat out its T3; they answer RSACK InvalidPort and RRACK Denied
now, without asking a delegate. A handoff notice with its HOACK missing read as nought, the
favourable answer, so S4F31, F33, F37 and F41 are not raised without a code that fits a byte. And
chapter 99's parameter sweep had missed this package: S4F21 and S4F29 skipped an entry that was not
two text items, so a command arrived with three of its four parameters. S4F21 now refuses without
asking AnswerCommand, and S4F29 is not raised. S4F25's DATALENGTH is the one number here that is
only ordered, so one past any U4 is NoSpace without asking; a DATAID past any U4, or either field
not a number, is DuplicateOrInvalid. Stream 4's ERRCODE is reported and keeps its clamp.

Gem. Chapter 103's rule - an event is raised only when its arguments can say what was not read - had
stopped at stream 6, and S18F13 is S5F1 re-addressed, which is how it was found. S5F1 without an
ALCD that fits a byte or an ALID that is a number raised alarm nought, cleared, and is answered
ACKC5 1 now; S10F1 without a TID that fits a byte raised a blank message from terminal nought, the
operator's own console, and is answered ACKC10 1; S10F7 reported the main terminal gone, and is only
logged, since the row has no reply.

85 tests in SubsystemNumberTests, MaterialNumberTests and MaterialHandoffNumberTests, and nine in
GemNumberTests; four older tests restated, each of which had asserted a dropped entry or an
unreadable report acknowledged Accepted. 51 controls, every one caught. The READMEs and API
references of all three packages say what each row now does, CLAUDE.md records that the event rule
had stopped a stream short and the two corollaries that came with it, and the handover's section 17
carries chapter 105's lead: ProcessJobs, Carriers and WaferMap.

Subsystems, Material, Gem and Catalog pass on net8.0, net9.0 and net10.0; the whole suite passes on
net10.0, 3852 tests with one skipped as root; the solution builds with no warnings; the host sample
prints OK in one process and over TCP against the equipment sample; the package smoke test passes on
all three.

## 105. Streams 12, 16 and 3 read a number as itself, and nought stops meaning unreadable

`074bb7e` - fix(wafermap)

The clamp's last three packages, WaferMap, ProcessJobs and Carriers, at both ends. WaferMap is where
the clamp was first argued for, and the argument did not hold: its README said a ROWCT of four
billion is clamped because "the clamp is visible in the data". What the data showed was 65535, which
is a row count a machine may send.

The clamp was the smaller half. The same readers gave nought for anything they could not read, and
nought means something in all three streams. S12F19's MAPER 0 is "map correctly received", so a
complaint this end could not read was raised as a confirmation. S16F2's PJACK 0 is a job created,
S16F4's CMDA 0 a command performed and S16F22's HCACK 0 a queue reordered, each on the word of a
machine that had answered in text. JOBSTATE 0 is Queued and QPOSN 0 is not waiting. In Carriers the
absent value played nought's part: a port S3F20 carried and the host could not read was a carrier on
no port, an S3F24 location that could not be read was a carrier the machine does not have, and a
slot map in another format was a map of no slots.

WaferMap: every field of S12F1, F3, F4, F5, F7, F9, F11 and F13 to F18 is read as itself or the body
is refused with the answer it already had. A zero-length field is absent and keeps its default. The
one clamp kept is MLCL at S12F5, which is only ever compared with the room a host has. An unreadable
size there is GRNT1 Other, where it used to be nought and fit anywhere. SDBIN is read only at the
row that carries it. An S12F19 whose code or location cannot be read is logged and not raised. A
body with its pairs left bare is every pair, where only the first was read.

ProcessJobs: the reply lists are n or a SecsException, which is chapter 100's rule at the last host
that had not heard it. S16F8 dropped jobs, S16F24 and S16F18 results, S16F28 parameters, and S16F29
raised a queue one job short and accepted it. In S16F18 and S16F24 an entry with no readable code
keeps its place as Other, because those replies are positional. GetStatusAsync and
GetQueuePositionAsync return null for the empty list alone. HCACK 7 to 63 and CPACK above 4 read as
new members named Other; the queue enum had none "on purpose", for the reason CMDA had and lost. A
JOBSTATE sent as the text "77" was a state no member of the enum is, because Enum.TryParse takes a
number for a name.

Carriers: a port, a location, a slot map and a CARRIERID are read or the body is refused, with
InvalidData at S3F18 and Denied at S3F30 and nothing done. A reservation whose carrier was sent as a
number used to hold the port for nobody in particular. S3F32 is every shelf or no answer. A slot map
sent as U1 is read, being the same bytes.

Fourteen clamp sites are left of the sixty-eight: six only order, three are numbers this end
computed, and five only report, which waits on a public type.

154 tests in three new files, one older one restated, and 130 controls, each caught. One control had
found a gap, bare pairs with a descriptor left over, which has a test now.

WaferMap, ProcessJobs, Carriers, MaterialFlow and Catalog pass on net8.0, net9.0 and net10.0; the
whole suite passes on net10.0, 4006 tests with one skipped as root; the solution builds with no
warnings; the host sample prints OK in one process and over TCP against the equipment sample; the
package smoke test passes on all three.

## 106. A reported number says when it was not read

`86a5a15` - fix

A number this end hands its caller, and neither matches nor orders, is the third case chapter 102
left open. Refusing the body for one throws away an answer over a column nobody acts on, and a plain
uint cannot say "unreadable" - so one past any U4 was clamped, and a word, a list or an empty field
was nought. Nought is an empty recipe, a lot that is finished and, for an ERRCODE, no error.

Nine of them are nullable now, in seven packages: LENGTH at S13F6 (DataSetOpening.Length), S21F2
(Item.Length) and S15F4 and S20F4 (RecipeDirectoryEntry.Length); ERRCODE at S5F18
(GemExceptionAbortResult), S3F18 (CarrierActionResult), S4F20, F22, F23 and F33 (three types in
Material) and S1F20 and S14F26 (ObjectAttributeError.Code); QUA at S3F2 and TTC at S3F4. null is a
number nobody gave or nobody could read. It costs that number and nothing beside it: the entry is
still listed, the refusal stands and the event is raised. A store or a delegate that does not know
leaves it null and it goes out as a zero-length item, and ItemFileStore keeps the difference across
a restart. It is a source break for code that read one into a uint, taken before a version has been
released.

WaferMap's FFROT, PRAXI and MLCL were nullable already and written as nought, a notch at the bottom
and a map with nothing in it. They go out empty.

Objects was not on the list, because the list was made by grepping for a clamp and it has none. Four
defects. S1F20 and S14F26 read a code in a U8, a signed format or text as nought, and nought with no
text is "nothing wrong" - so a fault was reported as none. S2F52 and S2F54, and S2F50's HCACK, cast
whatever arrived to a byte, so a U2 of 256 was accepted; it is no answer now and the host throws.
ObjectAttributeError's constructor was internal, so no provider outside this library could report an
error at all. And CompositeObjectProvider inherited the interface's defaults for GetErrorAsync and
FindAsync, so with two standards registered an error one provider knew about came back as nothing
wrong, and a provider's own comparison was replaced by the default one. It asks each now, and a test
compares it with the interface member by member.

77 more tests in nine files, six older ones restated - each had asserted a clamp or a nought nobody
sent - and 48 controls, every one caught. The READMEs and API references of eight packages say what
each row does, the host sample prints "not given" for a quantity it has none of, and the smoke
consumer holds one of each type with nothing in it. CLAUDE.md records what a reported number does
and the two things the compiler does not say about an interface default. The whole suite passes on
net10.0, 4083 tests with one skipped as root; the touched projects pass on net8.0 and net9.0; the
solution builds with no warnings; both samples run and the package smoke test is green on all three.

## 107. A listing of n is n, or no answer

`4ccf442` - fix

A host compares a directory with its own copy, so an entry left out of it is a claim: the machine
does not hold that recipe. The host then sends it again, or creates the namespace. DataSets,
ItemTransfer, Recipes and ControlPrograms each dropped an entry they could not name and logged the
shortfall, on the ground that a directory missing one row is still a directory, and a caller cannot
branch on a log line. Subsystems, Material, Carriers, ProcessJobs and Objects already threw.

The host throws SecsException now at S8F12, S13F12, S15F2, S15F4, S19F4, S20F4, S21F2 and S21F4 for
an entry whose identity it cannot read: a blank name, a list, a number of several values, a DSID no
U4 holds, an S21F2 entry short of its three fields, or a flat run with fields left over. An
attribute with no name or no value is the same. An empty body in any shape is still a machine with
none.

Two things do not throw. A column that is absent or only reported costs itself, so an S15F4 entry
may still be as short as its name. And S15F44's names are a fault list: the verdict stands without
them, so an unreadable one keeps its place as an empty string, where it used to vanish and a machine
that found two faults was reported as having found one. One name sent bare is read too.

Two misreadings went with it. A U4 of 7, 8 and 9 was read as the one program "7". And an S13F12 that
packs its identifiers into one item was read only as a U4, so a machine that packed them into a U2
was one with no data sets; every unsigned width reads now.

Thirteen tests that pinned the old reading are replaced by a listing suite per package and one is
restated, 46 more tests net. 42 controls, every one caught - three only after a reply that is an
empty item and not an empty list was given a test of its own. The READMEs and API references of the
four packages say what throws, CLAUDE.md records the rule, and HANDOVER names what is left: Gem's
own host listings still skip. The whole suite passes on net10.0, 4129 tests with one skipped as
root; the touched projects pass on net8.0 and net9.0; the solution builds with no warnings; both
samples run and the package smoke test is green on all three.

## 108. GEM's listings are n, or no answer

`46aa6c8` - fix

Chapter 107's rule, in the package with the most listings. Eleven of GemHost's skipped an entry they
could not read: S1F12, S1F22, S1F24, S2F30, S2F48, S5F6, S5F8, S6F18, S7F8, S7F20 and S7F36. The
host throws SecsException for one now, as it already did at S2F12 and S6F28, and for a body that is
not a listing at all. Three of them hid more than a missing row. An alarm whose ALCD could not be
read came back with a code of nought, which is an alarm that had cleared. An event with an
unreadable VID in its list was an event not about that variable. And a limit band this end could not
read, or one upside down, was a band the machine was not watching.

Skipping is right in one place, and this library's own equipment is what showed it. S5F6 answers an
alarm it does not have with a zero-length item where the alarm would be, and S2F48 does the same for
a VID no U4 holds. That entry says "no such thing", so leaving it out says what the machine said -
but only where the host asked by name. A machine listing what it has names each of them, so there it
throws.

S2F44 and S2F46 are fault lists and keep every place, because the verdict stands without a name.
GemSpoolStreamResult.Stream and its Functions, and GemVariableLimitResult.VariableId and its limit
identifiers, are nullable for it - a source break, taken before a version has been released. An
unreadable function used to be dropped, and an empty function list names the whole stream. The enum
for LIMITACK had no member past its table, so a code of 5 was a value with no name; it is Other now.

The limit codec cast both of its identifiers to a uint, so variable 4294967297 came back as variable
1. The clamp chapters did not see it because they grepped for Math.Min.

70 more tests, four older ones restated, and 49 controls, every one caught - two only after a code
one past the boundary and a zero-length entry at S5F8 were given tests. The package's README and API
reference say what throws and what is left out, CLAUDE.md records reading the equipment's writer
before tightening the host's reader, and HANDOVER names the next lead: a null that means "no such
thing" returned for a body that could not be read. The whole suite passes on net10.0, 4199 tests
with one skipped as root; Gem passes on net8.0 and net9.0; the solution builds with no warnings;
both samples run and the package smoke test is green on all three.

## 109. A null that means "no such thing" is the machine's to say

`443b942` - fix

Chapters 107 and 108 decided what a listing says by leaving an entry out. A row that fetches one
thing makes the same claim with a null. None of these rows carries an acknowledgement, so a
zero-length body is how a machine says it does not have the thing - and sixteen host methods in four
packages said it for a body they could not read as well. A formatted recipe in a flavour this end
does not represent was a recipe the machine did not hold, and a host sends one of those. S1F2 in a
shape this host did not know was a machine off-line.

The zero-length body is null, or false at S15F38, and any other body that cannot be read throws
SecsException: S1F2, S1F10, S2F6, S2F10, S7F6 and S7F26 in Gem, S15F28, S15F36, S15F38, S15F40,
S15F52 and S20F26 in Recipes, S8F6 and S8F16 in ControlPrograms, S18F4 and S18F6 in Subsystems. Two
of the Recipes methods documented the old answer as "never throws", because their rows have no code
to complain with. That is why the machine cannot complain, and no reason for the host not to.
ReadClockAsync keeps its null, which is documented as a TIME it could not read.

Listing the bodies that produce each answer found seven neighbours. S18F7 wrote a value it could not
read as the empty string, so a host that sent a float cleared the variable and was told Accepted; it
is ValueOutOfRange now, with the subsystem named. An S8F10 block nobody could read came back empty
and left a hole in the program being assembled. An S15F10 or S20F14 that accepted without a recipe
gave back an empty one, and one that refused with a zero-length list beside the code threw instead of
being a refusal. S3F28 lost a slot map sent without its carrier. S15F36 did not read a recipe named
by a number, which S15F4 does. And a notice a host answered without an ACKC7 was reported as nobody
to tell.

43 more tests, two older ones restated, and 47 controls, every one caught. The five packages' README
and API references say which body is null and which throws, CLAUDE.md records listing the bodies
behind a null, and HANDOVER names the next lead: text this end could not read, read as the empty
string, in a primary that changes something. The whole suite passes on net10.0, 4242 tests with one
skipped as root; the five packages pass on net8.0 and net9.0; the solution builds with no warnings;
both samples run and the package smoke test is green on all three.

## 110. A value nobody could read is not the mildest value

`25fbb6e` - fix

Chapter 109 found S18F7 writing a value nobody could read as the empty string. HANDOVER asked which
other primaries do it, and the first answer is stream 14: an attribute is a name and an item of any
format, and four providers turn that item into something of their own.

The empty string was the smaller half. A lot sent as a number cleared the lot, in Carriers and in
Substrates. A control job's CarrierInputSpec left out every entry that was not a name, so a list of
one number emptied the job of its material - chapter 98's defect in a helper its sweep did not see.
A StartMethod nobody could read was Automatic, so a host that misspelt HostInitiated had a job that
started by itself. A process job's PRPROCESSSTART took any word but 0 as true, NO included, an
undefined recipe method was no tuning, an undefined order was arrival sequence, and a pause event
that was a word was event nought. Each of those had a remark calling it the safe answer, and S14F4
said Successful. A control job create did the same, and one named by a number was named by the
machine.

Every one is OBJACK Error now - and not InvalidAttribute, because the object does have the
attribute. A default belongs to a field nobody sent: a create without a StartMethod is still
Automatic, and an item of nothing still empties a label or a carrier list, because that is a value a
host may set.

The values are read before any is written. Three of the four providers wrote one attribute at a
time, so a refused set left its first half behind: a destination nobody declared was refused after
the lot beside it had changed, and a running process job kept the pause event sent beside a recipe
it refused. Each provider gives its manager one call now, which is taken whole or not at all.

69 more tests, four theory rows of the old reading removed, and 39 controls, every one caught. A
fortieth was missed because it was equivalent: the process job manager already refuses a job with no
recipe, so the second check for it was taken out instead. The whole suite passes on net10.0, 4311
tests with one skipped as root; the four packages pass on net8.0 and net9.0; the solution builds
with no warnings; both samples run and the package smoke test is green on all three. HANDOVER lists
the single text fields still to read, by package and row.

## 111. An empty name is a real name

`28db6c5` - fix

The single text fields of a primary went through a helper that gave the empty string for anything it
could not read, and in most of them the empty string is a name. An empty OBJTYPE is whichever
provider has the object, an empty ITEMTYPE is every item, an empty RCPSPEC is the unnamed namespace
and an empty MID is a wafer nobody has identified. So a delete, a copy or a move whose name nobody
could read was carried out on whatever the empty name stood for, and acknowledged.

A field that is there and is not text is refused now, with the code its row already has: Objects'
OBJSPEC and OBJTYPE in S1F19 and seven rows of stream 14, Recipes' namespace in every body that
carries one and the copy's and the move's destination, S21F1's ITEMTYPE, S18F1's RCMD and S18F15's
TARGETID, and in Material the MID of stream 3 at both ends and of the handoff rows, every text field
of S4F19 and S4F27 and the command of S4F21 and S4F29. An item with nothing in it, of any format, is
still the sender's own empty value.

Two more of the same kind. Four codecs take a name sent as a number as its digits, and read a U4 of
two values as the first of them, which is somebody else's; it is no name now. And S10F3, S10F5 and
S10F9 left out a line that was not text and told the host the message had been displayed: a message
with one answers WillNotDisplay and is not shown. At the host an S10F1 holding a list of blocks
raised the first and accepted the rest, and is raised whole.

What stays as it was is text only shown to somebody: an ERRTEXT, and the job name beside an alert's
identifier. HANDOVER's survey also named ProcessJobs' PPID in S16F1, which was wrong - the manager
already refuses a job with no recipe.

HANDOVER's lead is the other direction now: a name in a reply that this end could not read.

## 112. A name in a reply is read or the reply is not

`f625e9f` - fix

Chapter 111 did the names in a primary and HANDOVER asked the same of a reply's. What decides there
is what the name is for.

A name the other end minted is the only way to address what it has just made. S14F6 saying
Successful beside an OBJID that was a number came back as a success with an empty name, and so did
S4F20 with its TRJOBID. Both throw now. S4F20 has no code in it that says whether there is a job, so
the message carries the TRACK, ERRCODE and ERRTEXT that came beside it; an S14F6 that refuses keeps
its refusal, because a name beside one names nothing.

A name the reply is filed under refuses the reply when it is there and is not a word: S14F2 and
S14F20's OBJSPEC, S8F6, S8F10 and S8F16's CPID, S21F4's ITEMID and S18F16's TARGETID. S18F16's MID
goes with them, since an empty one is a reader that found no code. An empty name, or another one, is
handed over as it was.

A name beside a verdict costs itself: S14F22 and S14F28 are one code per object, so an entry whose
OBJSPEC nobody could read keeps its place and its code. S18F16's CONDITION, and the names and units
GemHost lists, are shown to somebody and stay blank.

HANDOVER's lead is what that leaves: a reply that names something else, handed over with a log line
where what is returned does not carry the name.

## 113. An answer about something else is not an answer

`d5f75e1` - fix

Eleven host rows compared the name in a reply with the one they had asked about, logged a difference
and returned the answer, citing the choice Objects makes about S2F64. That choice is about a DATAID,
this end's own number. What decides for a name is what the method returns.

A program, a block, a data set's status, a command result and a code condition carry the name the
machine wrote, so a caller can compare it, and they are handed over and logged as before. A revision
(S8F16), an item's attributes (S21F4), a data set (S13F8), a subsystem's state (S18F4) and its
variable (S18F6) come back alone, and a caller filed one thing's contents under another's name with
nothing but a log line to say so. They throw now.

Three more had never looked at the name at all, and one of them is the worst here: S7F6's PPID was
not read, so a host asking for RECIPE-7 and answered with RECIPE-8 archived its bytes as RECIPE-7.
S15F28 and S15F52 did the same with an attribute's value.

What still counts as the same name: padding at either end, a CPID this library cut to its field
before sending it, a number written as text or text as a number, and an empty name, which is a
machine that did not say. A DATAID that differs is still only logged.

## 114. Values with no names are as many as were asked for

`ef9ded0` - fix

Chapter 113 asked how a caller learns that an answer belongs to something else. Five replies have no
name to compare: S1F4 and S2F14, and the enhanced S2F56, S2F58 and S2F60, carry values and nothing
else, and the n-th answers the n-th identifier. One value missing puts every later one under the
wrong variable, and nothing in the reply says where the gap is.

EnhancedServicesHost knew that. It logged that the reply "cannot be lined up" and handed it to the
callback, with a test that called this letting the caller decide. GemHost's documentation said the
positions can be trusted and checked nothing. Both throw now when another number of values comes
back than was asked for. An empty list is still an answer, a machine with nothing to say, and so is
whatever comes back when the request asked for everything. This library's own equipment ends always
answer one item per identifier, so nothing that worked between them changes.

HANDOVER's lead was the other kind of list, S14F20's, and it stays as it was: its entries name
themselves, as S14F22's and S16F24's do, so one left out is there to be noticed. What was missing is
the documentation saying so, because "every result is a success" is not "every object was written".

## 115. A trace group is one list, and the host knows how to divide it

`9bee272` - fix

HANDOVER's lead was that nobody counts an S6F1's samples: a group with a value missing was raised
with every later value under the wrong variable. Going to count them found the larger fault. This
library's equipment wrote a list for each sample, and the row has none: S6F1 carries TRID, SMPLN,
STIME and one list of SV, the item S1F4 carries the same way. Both ends of this library wrote and
read the same nesting, so every trace test passed, while a group of two or more samples reached any
other host as variables that hold lists, and any other machine's group was read here as lists that
were not there.

The catalogue could not object, because it records the names a row carries and not how they nest.
Two public implementations write the body out, the secsgem Python package and the SDL file in
Ignition's documentation, and both have one list of SV. Neither is E5, and neither shows a group of
several samples; what decides is that no source has a second level of list and this library had.

The equipment now writes the samples end to end. The message does not say where one ends, so the
host divides it by the number of variables its own StartTraceAsync named. A list that is not whole
samples is refused with ACKC6 1 and raised to nobody. The number is kept when the trace ends or is
stopped, because a spooled group arrives late. Where the host does not know - a trace its previous
run started, or a TRID being given another number of variables at that moment - Samples is null and
the new Values holds the group as it arrived.

This changes a public type: GemTraceDataEventArgs.Samples was a list of items, each a list, and is
now a list of lists that can be null. It also changes what a machine built on this library sends,
so a host that read the old nesting has to be updated with it.

## 116. Eighteen rows are another message to everybody else

`eccb556` - docs



## 117. The catalogue rebuilt on three sources, and a check for the nesting

`e9e750b` - feat!

Chapter 116 found that 18 of the 45 rows it could check were another message to everybody else. The
catalogue had one source, a web page, and secsgem.net now shows how far off it was: of the 383 rows
that page only illustrated, 289 are another message, another reply or another body. The owner
agreed to replace the data and then rewrite what was built on it, public API included. This is the
data.

It comes from three public sources now, secsgem.net for the whole and the secsgem Python package
and Ignition's default SDL file as second opinions. None is SEMI E5, so each of the 512 messages
says whether a second source prints it: 150 do, and in streams 4, 8, 13, 15 and 17 to 21 none does.
102 of the 373 items have a code table, and 49 of those are confirmed the same way.

Every message now has its nesting and not only the names it carries. That is what let S6F1 travel
with a level of list nobody else has until chapter 115, with both ends of this library agreeing
about it. SecsMessageInfo.FindMismatch holds a real message against its row and says what is wrong
and where: "item 3.1 is a U4 where the list {RPTID,{*V}} belongs". The packages will be held to it
as they are rewritten.

The four provenance measures are gone, with the partition of refused rows and the tests that
counted them. They measured one page against itself, very carefully, for most of this repository's
life. Provenance, Anchoring, RivalSpellings, Format, FormatToken and Length leave the public API;
Body, IsConfirmed, Formats, AreCodesConfirmed and ConfirmedCount are new.

Nothing on the wire changes here. Recipes, ControlPrograms, DataSets, ItemTransfer and Subsystems
say at the top of their READMEs not to build on them yet, and the root README has a table of which
packages are right. Three tables in Gem are wrong against the new data and a test says so.
CLAUDE.md, which had grown to 1655 lines of reasons for single rows, is 189 lines of rules.

Two of the seventeen controls were missed at first: nothing sent a list with an element too many,
or a repeated list whose second element was the wrong one. Both are tested now.

## 118. A witness on the wire, and the exceptions of stream 5

`4a1a730` - feat!

Everything the two ends of GEM send each other is now read off the wire by a third party and held
against the catalogue. CatalogueWitness wraps a transport, decodes each frame an end writes and
asks the row; one test drives every method both ends have and compares what did not fit with an
explicit list. The first run found 48 functions that were another message or another body.
The list may only get shorter, and this chapter takes the exceptions and S5F5 off it.

S5F13 is the host asking for a recovery, not the machine announcing one. So
NotifyExceptionRecoveringAsync and the Recovering stage are gone; the host has
RecoverExceptionAsync, and the machine answers through AnswerExceptionRecovery, which refuses until
somebody says how. A post offers the recoveries a host may ask for, a clear carries the type and
text again, and a completed recovery carries how it went rather than a sentence. S5F14, S5F15 and
S5F18 share one body, {EXID,{ACKA,{ERRCODE,ERRTEXT}}}, and one type, GemExceptionRecoveryResult,
which replaces GemExceptionAbortResult.

S5F10, S5F12 and S5F16 are headers. They used to carry an ACKC5, so the event arguments had one to
set; there is nothing to refuse with now, and a notice this end cannot read is confirmed, logged
and raised to nobody. The refusals this library makes itself carry an ERRCODE from the item's
table: 13, 38, 40 and 32770. The default of Refuse is no code, where it was 0, which the table
calls "no error".

S5F5 names its alarms in one item, a vector of ALIDs. The host sends that, and the equipment reads
it as well as the list it used to require. It read a vector as its first value, so a host asking
about two alarms was told about one. Every request that takes identifiers reads a bare vector whole
now, not S5F5 alone.

This breaks the public API: ClearExceptionAsync takes the type and the text,
NotifyExceptionRecoveredAsync became NotifyExceptionRecoveryCompleteAsync, and the old names are
gone rather than obsolete, because the messages they sent were wrong.

One of thirty controls was missed: a negative number inside a vector wrapped round to a large one.
S1F11 echoes the identifier it was asked about, and a test asks it now.

## 119. Limits and spooling, the right way round

`acc86d8` - feat!

S2F43 chooses what is held for a host that is away. This library read it as the list of what not to
hold, both ends of it, so nothing here noticed: a host that asked for its event reports to be kept
lost those and got everything else. ResetSpoolingAsync is SelectSpoolingAsync now, the message is
the whole selection, an empty one turns spooling off, and one stream in error refuses all of it
with the reason per stream. SpooledMessages is what is in force, and SelectSpooledMessages sets it
from the machine's side.

A limit is one threshold and its two numbers are the deadband. It was a window: leaving it was a
crossing and so was coming back a hair inside, which is the wobble a deadband is there to stop. A
value is above once it reaches the upper number and below once it reaches the lower one, and in
between it is where it was. LimitsCrossed says which limits and which way, once per look.

S2F45 changes the limits it names and leaves the others, where it used to replace a variable's whole
set, and one fault refuses the message. S2F46 lists only what was wrong. LIMITACK, LVACK, VLAACK,
STRACK, RSPACK and RSDA have a member for every reason in their tables; the old enums had one or
two, and two of them were another item's. A status variable can document LIMITMIN and LIMITMAX, and
S2F48 has a form for a variable that cannot be watched.

The catalogue has the bodies and says nothing about meaning. An equipment maker's published GEM
manual, which the catalogue was not built from, prints the same bodies and the rules above. The
handover names it for the chapters to come.

S6F25 has been held for an absent host since it was added and was missing from the list of what can
be held, so a host choosing stream 6 whole did not choose it. A test now holds everything that can
be sent without a trace and names what came back.

This breaks the public API, and the old names are gone rather than obsolete: what they asked for was
the opposite, or something else.

One of thirty-nine controls was missed: the test of that list compared it with itself, because what
is not in it is not held. It names the messages now.

## 120. Service programs, resets and S2F27

`d29fbd1` - feat!

The six service program rows were other messages. SPID is a name and this library sent a number; SPD
is binary and it sent text; the send answers with SPAACK and the run with CSAACK, and both went out
as an item no source has. The store takes text and bytes now, a run answers with why it did not
happen - busy, no such program, not one this machine can run - and what it produced is one item in
the format it was produced in, held encoded, so everybody who asks gets one of their own.

An empty program is refused at S2F3. A zero-length SPD is the only way S2F6 has to say it has no
such program, so one that was stored could never be fetched.

The file store writes .spd. The records of the old one named programs by number, and reading four
bytes of number as a name would have made up a program, so those files are left where they are.

S2F27 asks for a program, a place and the material, where this library sent a program alone, and is
answered with CMDA. All three reach the machine or nothing does: a MID that could not be read is a
wafer the host would believe was in process. An empty LOC is no place and not place nought.

RIC, RAC and CMDA are numbers and not binary. RAC, COMMACK and TIAACK have a reserved range each,
which the old catalogue did not have, so a code from it came back as a value with no name. Every
acknowledgement a host reads folds that range onto a member now.

One source prints the service program rows, the reset and S2F27, and the README says so.

This breaks the public API, and the old names are gone rather than obsolete, because the messages
they sent were wrong.

Two of forty-two controls were missed. The results a host is handed were never read after their
message had gone, and nothing changed a program after the store had taken it. Both are asked now.

## 121. Reading back what a host configured

`765113a` - feat!

A host that restarts, or one that takes over from another, had no way to ask a machine what is
defined except by defining it again. S2F51 to S2F64 are that question, seven times: which reports
there are, what is in them, which reports go with an event, which events report, what is spooled,
which traces run and what they were asked for. The equipment answers all seven now and the host
asks them.

None of the replies has a code for "no such thing". An identifier the machine does not have is
answered with the shape and nothing in it, and two of those shapes cannot be mistaken: a report
cannot be defined empty, and a trace of no samples is one that was stopped. An identifier the
machine cannot read keeps its place as a list of nothing, because a shorter list would answer
another question.

Reading a trace teaches the host how many variables a sample of it has, which S6F1 does not say. A
host that restarted could not divide the groups of a trace that was running already. What it reads
does not replace the number of a trace whose start is still unanswered, and a start that was
refused, or never answered, leaves no number behind.

Objects had been sending those seven functions as something else: constants, variables, alarms and
report bindings of one object. No other implementation knows them, and a machine with both packages
could not have served both. They are gone with no replacement on that stream. An object's values are
its attributes, and stream 14 reads those.

Its S2F49 was right, and its S2F50 answered with the wrong item. CEPACK is a number of five codes
and not CPACK's binary of three, and 4 is a name that is known and does not belong there.

DSPER is digits and under a hundred hours. "0001-1" used to be 59 seconds.

One source prints S2F51 to F64, and the README says so. S2F49 and F50 have two.

This breaks the public API: eight types of Objects are gone rather than obsolete, with the methods
that took them.

Three of forty-six controls were missed. The digits of DSPER were tried with a sign that made the
whole period negative, which was refused for another reason, and nothing sent the host a running
trace with no period; both are asked now. The third changed a name that is shown in a log and never
crosses the wire.

## 122. An event report in each of its three forms

`7805f3f` - feat!

An event report has three forms: S6F11 has the values alone, S6F13 puts each one's VID in front of
it, and S6F3 puts its name. A machine chooses one with GemOptions.EventReportForm and every event it
reports goes out that way, disabled and spooled as before. S6F13 could only be received until now,
and its pairs were handed over unread.

S6F3 had been a notification without data, on the strength of a catalogue row that named two items.
It carries named groups of values, and so do S6F8 and S6F9. Besides the linked reports a machine can
send groups it makes up, for results that are no variable of its own, and a host asks for them again
by DATAID. S6F9 is the same without the names and with a form code in front. This library had no
event in it at all.

S6F17 asks for an event's reports with their VIDs, and S6F21 for one report. The second had been
sent as the first, with units that neither row has, and S6F21 was refused as unreadable.

S6F25, F27 and F29 are gone with the switch they worked. S6F25 says that a recipe changed, and S6F27
to F30 report traces that stream 17 defines; both wait for the packages they belong to. What S6F27
was used for, reading back S2F35's links, is S2F55 since the last chapter.

A host reads S6F16 and S6F18 with ReadEventReport and S6F8 with ReadDiscreteData, which tell an
event or a number the machine does not have from a body nobody can read. A report whose values are
not a list is refused now rather than handed over as one value.

S6F7, F8, F11, F15, F16 and F19 to F22 have two sources. S6F3, F9, F13, F17 and F18 have one, and an
equipment maker's manual the catalogue was not built from prints S6F3 and F13 the same.

This breaks the public API: GemReceivedReport.Values is a list, GemAnnotatedValue has no units, and
the methods and events of the removed messages are deleted rather than obsolete.

Fifty-two of fifty-three controls were caught. The other let S6F9 carry an item more than it has;
both messages are sent that way now, and it is caught too.

## 123. A machine says what it takes in a recipe, and checks one

`d65d01b` - feat!

Stream 7 has a part that asks whether a machine will take a formatted recipe. This library had used
those function numbers for other messages, taken from the old catalogue:

- S7F21 asks what the machine takes. S7F22 answers with its command codes, the parameters of each
  with their limits, and how long a recipe may be. Nothing here had served it.
- S7F31 has a recipe checked without the machine keeping it. It had been "do you have this one?".
- S7F27 is sent by the machine and says what the check found, one entry for each error. It had been
  a comparison a host asked for.
- S7F29 is sent by the machine too, and asks whether a long S7F27 may follow. It had been "this
  recipe changed".
- S7F33 asks in which forms a recipe is held, and S7F34 gives a length for each. It had been a load
  inquire.

A machine describes itself with GemProcessCapabilities, and AddGemProcessCapabilities answers S7F21
and has every formatted recipe checked, one that S7F23 stored included. GemCapabilityVerifier is the
check and works at either end, so a host can read S7F22 and check a recipe before it sends it. A
machine with rules of its own implements IGemProcessProgramVerifier. The check runs in the
equipment's own loop after the acknowledgement has gone, so a long one does not hold up the link. A
verifier that throws is reported as an error, because an empty S7F27 would call the recipe good.

The order of the commands and their blocks are carried in S7F22 and not checked.

A formatted recipe changed as well. CCODE is an I2 or a U2 and was written as a U1, so a code above
255 was refused. A parameter may be text, a flag or a number, where only text was taken;
GemProcessParameter keeps the format it came in, and writes the same item back. A list or binary is
still refused, and so is a code no U2 holds.

S7F17, S7F19 and S7F33 are about a recipe of either kind and are declared with either store, so a
machine with formatted recipes alone answers them. They used to come with the unformatted half only.

Removed, with the methods, the events and the handler's ProcessProgramId that belonged to them: the
readings of S7F7, F9, F27, F29, F31, F33, F35, F37, F39, F41 and F43. The catalogue has a matrix
request, large recipes moved as data sets, and other things at those numbers. Selecting a recipe is
the remote command PP-SELECT.

S7F21, S7F22 and S7F27 to F34 are printed by one public source. The README says so.

The Gem README also had one code example whose lines had run together, from chapter 122. It is
repaired.

In the host sample over TCP, the old S7F41 had been restarting the lot that an S2F19 abandons, and
the wait for a wafer map depended on it. The sample now sends S2F41 again.

## 124. Which program is for which material, and a terminal that shows one block

`629d782` - feat!

S7F7 to S7F16 and S7F35 are the matrix of process programs and material: a host says which program
is for which lots, asks which one a lot needs, has the program sent for a lot, and selects how the
machine uses the matrix. This library had S7F11, S7F13 and S7F15 as the upload of a second kind of
recipe, with a grant and a verify, and refused the rest.

**A material has one program**, because S7F8 has room for one. The sources print the bodies and say
little about what they do, so the README lists what the two matrices here decided: an update adds
and moves, a message is taken whole or not at all, one that names no material is refused because it
could mean nothing or everything, and what MMODE means is the machine's own.

**S10F7 says that a terminal cannot show a message of several blocks**, so the host sends the text
again a block at a time. It was sent here as "this terminal cannot be reached", which ACKC10 2
already says.

GemFileProcessMatrix keeps the whole matrix and the selected mode as one record, so a change about
ten programs is on the disk whole or not at all. A record it cannot read is left where it is.

BREAKING: every member named ProcessProgramMatrix is gone, with IGemProcessProgramMatrixStore and
its two stores. In their place are IGemProcessMatrix, GemInMemoryProcessMatrix,
GemFileProcessMatrix, AddGemProcessMatrix, AddGemFileProcessMatrix and six methods on GemHost.
ReportTerminalNotAccessibleAsync is ReportMultiBlockNotAllowedAsync, and the host's event is
MultiBlockNotAllowed. Records with the extension .matrix are not read any more.

With this, everything both ends of Gem send fits its row in the catalogue, and the test that kept
the list of what did not now asks for an empty one. One public source prints these rows, so hold
them against SEMI E5 before relying on them. S7F37 to S7F44 wait for DataSets.

Of 51 negative controls one was missed at first: nothing asked the file matrix for a mode it does
not have. A test does now, and all 51 are caught.

## 125. A wafer map that means what it says

`28ecf5b` - feat!

Stream 12 was the one stream of the higher ones whose bodies had the right shape, so holding the
messages against their rows would have passed it. What was wrong is what the fields and codes mean.

- `IDTYP` 0 is a wafer, 1 a cassette and 2 a film frame. It was none, a wafer, and a wafer with its
  orientation, so every identifier this library sent was called something else.
- `MAPER` 0 is "not found". It was "map correctly received", and a machine told that its wafer was
  unknown raised a confirmation. There is no code for a map that arrived.
- `GRNT1` has seven named codes, of which two were right: 2 is "no space" and was "not interested".
  `MDACK` has four, where this library had one refusal for everything. `SDBIN` 1 asks for the
  positions without their bins, where it was read as leaving out the null ones.
- `MAPFT` was free text, `ORLOC` and `PRAXI` were bare bytes. All three are enums now, one byte of
  binary on the wire.
- `RSINF` is x, y and a direction. It was row, column and step, so a map in rows had its axes
  exchanged for anybody else.
- `FNLOC` is where the notch is and `FFROT` how the film frame is turned, both in degrees. `PRDCT`
  counts die, where it was the name of a product. `MLCL` is the length of the message.
- Bins and the null bin travel as `U1` or as characters, and `BinFormat` says which. They were sent
  as `B`, which the items do not allow. Characters are not trimmed: a space is a bin.
- Positions are written as `I4`, so one past 32767 is sent and no longer refused.
- Every field nobody gave is null and goes out empty. A reserved code in a setup refuses it; in an
  acknowledgement or an error report it reads as `Other`.

The two other shapes that were read for a list of rows are gone. They were guesses at a nesting two
sources now print.

`WaferMapAgainstTheCatalogueTests` drives all nineteen messages through the witness, in both bin
formats, and holds each enum against its item's table. It could not have found the meanings: those
were read, item by item.

## 126. A job is what stream 16 says it is

`9c64a07` - feat!

Stream 16 was built on a page that had most of it wrong. S16F3 creates a job the machine names,
where this library sent a command with it; S16F5 is the command, where it asked for a job's
status; S16F7 and S16F9 are the machine's two reports, where the host listed and dequeued jobs
with them. Nothing sent under those numbers would have been understood by anybody else.
`ProcessJobs` now serves the eleven transactions a host starts and the two a machine starts, each
as its row has it.

- A job names its material by carrier and slot, or by name in one of the fourteen formats of `MF`.
  An empty list of slots is the whole carrier; that reading is ours, and the README says so.
- A refusal carries `ERRCODE` and a text. `ServiceError` and `ServiceErrorCodes` are in `Objects`,
  and the pair is read and written in one shared file, since streams 3, 14, 15 and 17 have it too.
- `ACKA` is read from a `BOOLEAN` and nothing else. In most acknowledgements nought is a yes, so a
  number there could mean either.
- A request for several jobs says which it worked for and why not the others. An empty list is
  refused: taking every job out of a queue is not something to do on a guess.
- Parameters of a command are given to whoever handles them, or the command is refused. Performing
  it would tell the host that they were obeyed.
- Recipe variables and parameters keep their format, and pause events are a list.
- A name in S16F3 has no place, so the machine gives one, and never the same one twice, not even
  after a restart.

A control job does have a message: S16F27, with eight commands, among them "head of queue". The
package used to say that E94 has none. `ControlJobEquipment` and `ControlJobHost` are its two
ends, and every refusal of the manager has a code.

`MaterialFlow` finds the wafers a job means from its carriers and slots, under the name the
carrier bridge gives them.

S16F13 and F14, which duplicate a job, are not served: no public source says what is in them. Two
sources agree on S16F1, F2 and F15 to F20 only. The rest of the stream, S16F27 included, has one.

Of 76 negative controls nine passed unnoticed at first, among them a code past a byte that
narrowed to a known one, and have tests now. Three more could not fail, because another check
caught the same thing, and two of those checks are gone while the third now logs what it refuses.

## 127. A fourth source reads every row

`fea3c2c` - feat

Hume Integration Software publishes the SECS-II messages and data items as tables generated from
their own database. They have 512 of what are now 514 rows, with every layer, where the two sources
that were compared so far had 150 between them. All of them were read, layer by layer.

- 500 of the 514 bodies are now printed the same way by two sources, streams 4, 8, 13, 15 and 17 to
  21 included, which had one. 85 of 109 code tables are, where 49 of 102 were.
- Seven bodies were wrong and are corrected. In four of them the first source's own index of which
  message carries which item already said so: S3F9 equates a MID with an EMID, S13F2 answers with
  ACKC13, S21F3 carries the parts of an item and S21F12 an ITEMACK for each. S13F1 and S13F7 name
  one thing, not any number of them, and S4F27 has eleven entries of which both sources name ten.
- Lists that had a name of their own - STATUSLIST, CONDITIONLIST, MAXNUMBERLIST and the pause events
  of a job - are written as the lists they are, so what is in them is checked as well.
- The refusal codes behind "nought, or an error" are there for RMACK, RPMACK, SVCACK, ITEMACK,
  ACKC15 and nine more. One source has them, so these tables are not marked confirmed.
- PTN may be a U1. That is how E87 writes it according to two sources, and the first had only B.
- S21F19 and F20 are new, and twelve items that appeared in bodies without a format have one.

The README names the fourteen rows the sources do not agree on and why, and a test holds that table
against the data. Two sources that agree are still not SEMI E5: the slip in S4F27 is in both.

The sentences elsewhere that a row had one witness are corrected where two have been found. HANDOVER
names a manufacturer's manual that describes the services of streams 3, 14 and 16 one by one, which
is what the next chapter needs.

All 26 negative controls were caught.

## 128. A carrier the host can speak about

`7a12eea` - feat!

Stream 3 from S3F17 on was nine transactions of this library's own making under E87's numbers. Two
sources print these rows the same way, and a manufacturer's manual says what each action needs, from
which states it is allowed and which code refuses it. `Carriers` is written again on both.

- S3F17 carries what the host knows of a carrier: capacity, count, usage, and for each slot whether
  something is in it, of which lot and which substrate. S3F25 is what is asked of a port, S3F27 who
  loads it, S3F19 takes back every carrier asked out of the buffer, S3F29 and F31 read and write a
  tag. An answer has a CAACK and any number of errors, each with a standard code and a text that
  names the state.
- The machine says what it read, and the manager compares it with what the host said. It used to be
  told by the application whether a label or a slot map was verified, so the comparison E87 is about
  was nobody's. What was not expected waits for the host, with the reason.
- A port can be reserved, and bound to a carrier by name before that carrier is there. A carrier
  nobody could read has no name until the host gives it one. A carrier that has left is forgotten.
- A slot is a CarrierSlotState and not a byte whose meaning is the machine's. The carrier no longer
  has a lot: the content map has one for each slot, since a carrier may hold two.
- After a restart, what a host said comes back and what the machine read does not.

`MaterialFlow` takes the lot of each wafer from its slot, closes the substrates of a carrier that
has left, and remembers how a carrier ended when it leaves before the lot is over.

Not served: S3F21 to F24, port groups, because no public source says what their actions are; and
S3F33 to F36, pods and reticles, which are another standard's.

BREAKING CHANGE: every message type of `Carriers` and most methods of `CarrierManager` and
`CarrierHost` are replaced. The states and the names of the actions stay.

70 of 70 negative controls were caught. One got through at first, and the case it showed - a carrier
that is stopped, leaves, and comes back to be finished for the same lot - has a test now.

## 129. Material is found, lost and handed over

`100f76a` - feat!

Stream 3 from F9 on was another protocol. The rows say that one piece of material has two names
(S3F9), ask what is at a port (S3F11) and tell it (S3F13); this library had used those numbers to
search for material, to order it moved and to announce a new status, and S3F35, which belongs to
reticles, for a movement. Those four are gone, with their types.

What a machine holds is now what S3F2 has room for: one format for the whole message, a code or
words, and for each place a byte, a quantity of one byte and a name. The names travel empty when
there is none, and an empty name in S3F12 or S3F13 is an answer.

A transfer job is one or more movements of twelve entries each. This library sent one movement,
with other names and in text. The machine names the job in one byte and names every movement, and
TRACK is a BOOLEAN with a list of codes and texts beside it, where an uninterpreted string had
been handed to the caller. A role, a direction or a type that is no code of its item refuses the
job: material going some other way is not a default.

S4F27 to F41, what two machines say to each other while they carry a job out, had been put into
the handshake at a port. It has a type and a registration of its own, MaterialTransferPartner.
S4F27 has an eleventh entry that no source names: an empty text is sent there, or what the
application gives, and what arrives is not looked at.

The code tables are the items' own, member by member. RSACK named four refusals and names three,
RRACK named one and names three. MaterialTransferNotice, MaterialGrant and the handoff's steps
keep the function numbers and codes they had.

The error pair comes from Objects, so this package depends on it now, as Carriers does.

Every message both ends send is held against its row by the witness, and every primary of the two
streams is served but those of carriers. 91 controls, each caught; three were missed at first. An
entry nobody names fits anything, so the catalogue could not see the eleventh of S4F27 go, and a
name sent beside a refusal was hidden by the reader that ignores it. Both are read off the wire
now.

Also: the note at the top of Carriers' README had lost its line starts.

## 130. A field that is always empty was never checked

`97adbb0` - feat!

S1F10 carries TSIP and TSOP, what a machine's input port and output port are doing. The catalogue
has had them as binary since chapter 117, and this library sent two strings of the application's
own words. The test that holds everything Gem sends against its row passed it, because the test
left both strings empty and an empty item fits any row. So "every message Gem sends now fits its
row", which chapter 124 wrote, was not true of this one.

They are GemInputPortStatus and GemOutputPortStatus now, a byte each. A port that is not there is
null and an empty item; a machine without either, which is the default, answers with an empty
list. One source of the four prints the values, and the enums say so. A string from the far end
throws.

The witness names what it could not check. NeverFilled lists each field that was empty every time
it crossed, and EmptyInAnotherFormat each that was empty in a format its item does not have. Asked
of the six packages rewritten so far, it named thirteen fields. Two were the ones above. The
bounds of S2F30 that a machine does not document went out as an empty list, and no list is a
format of ECMIN, ECMAX or ECDEF: they are empty text now, and the host reads an empty item of any
format as no bound. The other eight were right and had never been filled; every test fills them
now and asserts that both lists are empty.

The same look at the sources found that the second one prints values for 28 items whose rows here
had no table. The catalogue has them, unconfirmed, which makes 137 tables with 85 confirmed. Most
belong to streams 15, 19 and 20, whose packages come next.

17 controls, each caught. The first run of them printed "missed or broken: 0" having run none,
since the list had not been exported; the runner now counts its results.

## 131. An object is what stream 14 says it is

`7b1f0dd` - feat!

Stream 14 is done over again. From S14F5 up this package had sent nearly every message under
another one's number: S14F5 created an object, S14F7 deleted one, S14F9 told one to act, where the
rows have the list of types, the list of attributes and the create. The first four were the right
messages in another shape. All fourteen pairs, S1F19 and S2F49 fit their rows now, and the witness
holds both ends to it with every field filled.

What the rows can say and the old package could not: a get names several objects, or a condition
that they have to meet; every reply says how it ended and lists its errors with a code and a
sentence; an object can be attached to and commanded with the token that gave; and a service can
answer that it will end later and be completed by a message of its own, from the end that did it.
ObjectAttributeError is gone and ServiceError, which the other packages already use, is in its
place.

What the rows cannot say is gone. There is no message that tells an object to do something by a
word, so a control job is commanded with S16F27 only, and the text names of its commands with it.

ObjectServices settles what is the same for every provider before it asks one: whether a name
means anything, whether the object exists, whether it meets the condition, and the two attributes
that every object has. A provider answers four small questions and refuses the rest unless it is
overridden. The five packages that bring one are changed to that. They take a set whole or not at
all, and give the host the error their manager gives.

An attribute's name and a condition's are looked up before any object is, since a type with no
objects has nobody to miss them. The first run of the controls showed that no test asked for that,
and that a guard beside it did nothing; the test is there now and the guard is not.

The type and attribute names those five put on the wire were guessed as well. A public manual
prints the real ones, and they are the next chapter.

57 controls, each caught.

## 132. The attributes two manuals print

`69d7164` - feat!

What a host reads of a substrate, its location, a control job and a process job over stream 14 had
names this library made up, and states in words. It has the names, formats and codes now that the
manuals of two equipment suites print. The two were written by different makers and agree on nearly
all of it, and the READMEs name where they do not. Neither is a SEMI standard.

A substrate's location is a SubstLoc, its state is a number, and its kind and its usage are codes
too. Nought is a wafer and nought is product, so what nobody said is an empty item. A host may set
the lot, the kind and the usage; the destination and the acquired identifier are read-only in both
manuals, and are here.

A control job had two texts where the manuals print a structure. It says now which process jobs it
runs and under which rules, in what order, in which carriers its material comes, where the
material goes slot by slot or by what became of it, which events pause it and which data
collection plan it uses. A create has to name a process job. Every list is taken whole: one entry
that cannot be read refuses the job, because a job with the other entries is another job. A
machine that knows which process jobs or rules there are objects in CheckProperties.

A process job is read on stream 14 and changed on stream 16, as both manuals have it, so nothing
of it can be set there any more. Its state has two codes that PRSTATE does not: an aborted job
reads 11 where S16F20 can only say that it is complete.

A load port is an object called by its number and a place in the buffer by its name. The longer
identifiers kept two types from clashing, which they cannot now that every request names the type.

A carrier's usage is a word and a substrate's a code, so MaterialFlow translates the words it
knows and leaves the rest unsaid.

E116's module is the next chapter. Its type, states, transitions and task types are all different
in the manuals, which is a change to the state machine and not to its names.

59 controls, each caught.

## 133. E116 in its own codes

`6226090` - feat!

E116 keeps a record of what each module of a machine is doing. This library had its idea and none
of its codes: the object was called EPTModule, its state was the word Executing, and a task type or
a blocked reason was whatever text the machine wrote. Two equipment vendors print the real ones, and
the packages have them now.

The object is an EPTTracker with fifteen attributes. A module is idle, busy or blocked, and came
from no state when the machine came up. Task types are six codes and blocked reasons are nine, each
with the machine's own text beside it. EPTStateTime is how long the state before this one lasted,
because E116 reports a state when it ends. A host may give a module a name and set nothing else.

E116 reports transitions, not states, and has nine of them. Two were missing. A task can follow
another on a busy module in one transition, which finishes the first. A blocked module whose reason
changes makes a transition too, so the event that said so separately is gone. A machine can name the
transitions it does not report; the tracker raises them all and says which those are.

The nine numbers are the one part that is not settled. Both sources count nine, and one says that a
module is blocked after 5, 8 and 9 and after no other. Neither prints what each number is. The
assignment is this library's within that, the README says so, and it is the first thing to compare
with a copy of the standard.

The totals were attributes and are not in either manual, so a machine that wants a host to read them
puts them in status variables. CombinedState works out what the machine as a whole is doing.

PerformanceFlow maps codes now, and a code is coarser than a word: nothing in E116 separates a late
carrier from an unknown fault, or engineering work from production. So it asks a function first,
which is given the machine's text as well, and the table of codes after it.

A bug of the old package went with it: resetting the figures in the middle of a block lost the
blocked time that its task had run up so far.

63 controls, each caught.

## 134. Stream 8 is two questions

`fe8f800` - feat!

Stream 8 is four messages: one end asks for the other's boot program or its executive program, and
gets it. This package served sixteen, with named programs, blocks, a directory, an abort and a
revision, and none of that is SECS-II. It is deleted, with both of its stores.

What is left is one type for both ends, because either may ask. ControlProgramPeer sends S8F1 and
S8F3 and answers them out of an IControlProgramSource. The program goes to a callback while the
reply is alive, because it can be sixteen megabytes and copying it out would double that.

Two things are not in any source. An end that has no program answers with an empty item, and an
empty item is read as none; the README says that this is the library's reading. And a program that
is too long is answered the same way and logged, because the far end is waiting.

Too long turned out to have two meanings. An item holds 16 777 215 bytes, and the link's own limit
starts at 16 MiB for a whole message, thirteen bytes short of that. A reply over the link's limit
was refused as it was encoded and the peer heard nothing until T3. HsmsConnection has
MaxMessageLength now, so a handler can look before it answers.

DurableRecordDirectory loses the partial read that only this package's file store used. The
DataSets, ItemTransfer and Recipes code still compares itself with the old stream 8 in places;
that prose goes when those packages are rewritten.

29 controls, each caught.

## 135. Stream 18 is a carrier ID reader

`4b6500a` - feat!

Stream 18 reads and writes a carrier's tag. SEMI E99 describes the reader, and the sixteen messages
are its identifiers, tag data, attributes and commands, with a wafer's 2D code at the end. This
package had made it GEM addressed to a part of a machine, with variables, events, alarms and a list
of parts, and most of its function numbers meant something else. That is all deleted.

SubsystemHost has a method for each of the eight questions. SubsystemEquipment answers them out of
an ISubsystemService, and SubsystemInMemoryService is one, for simulators and tests. Every question
is the host's: a reader never says that a carrier has come. A refusal is a result, because SSACK
has a code for each kind, and what throws is a reply that cannot be read, a code there is none of,
or a yes from another target.

What the fields hold is in no message table, so it comes from the manual of one maker's reader:
which target is the reader and which are its heads, what each refusal is for, the four commands,
and which of the four texts in STATUS is which. Nothing found explains CONDITION, so it is handed
over as text. The README says which is which.

The same manual settled a row of the catalogue. S18F2 ends with a status list, as one source has it
and the other does not. It is confirmed now, and 501 of the 514 are.

DATA is a text item with any byte in it, and that found a defect in Core. An A item was read and
written as ASCII, so every byte above 7F became a question mark, in both directions and without a
word. The default is Latin-1 now, which is one character to a byte and the same thing below 80.

74 controls, each caught.

## 136. Stream 21 moves files

`5515f6d` - feat!

Stream 21 moves files: process programs, manuals, data dictionaries, logs, of any size and either
way. It is twenty messages, and this package had eight of its own under those numbers, with item
attributes, grants, block numbers and an abort that no source has. They are deleted.

ItemTransferPeer is one type for both ends, because nine of the ten questions go either way. The
tenth deletes, only a host sends it, and an empty list in it means every item of the type. So
DeleteAsync refuses an empty list, DeleteAllAsync is a method of its own, and a machine that finds
one identifier it cannot read deletes nothing.

An item goes whole, in one message, or in parts, a message for each. Whole, it has to fit in a
message of both ends, and one that does not closes the link, so an end says TooLarge when it is
asked. In parts only the item's own size counts. A part that comes twice is one part, a part out
of turn ends the transfer, and an item is kept only when its bytes are as many as were promised.

Two public sources differ about how a transfer in parts ends. One gives ITEMINDEX a value for done
and one for giving up, and the other has neither. This end sends both, takes the answer to done as
part of the result, and can be told not to; it keeps the item when the last part is there, whoever
sends what after that. S21F19 and F20, which say what can be done with a type, are in one source.

An end has an IItemStore, and there are two. The one on the disk keeps only the descriptions in
memory, and reads a file's contents in pieces, so no item of any size becomes one large array.
DurableRecordDirectory can read a record's fields without its payload for that.

96 controls, each caught.

## 137. Whoever wants a data set reads it

`9e09663` - feat!

A data set of stream 13 has a name. The end that wants it opens it under a handle, reads it a block
at a time and closes it, and the end that has it only says so. This package had numbered data sets
that a host sent whole, fetched, listed and asked after, under those same sixteen numbers, and a
machine that never spoke first. No other library's machine would have understood one of them.

- `DataSetPeer` is either end. `ReceiveAsync` opens, reads to the end and closes; `OpenAsync` gives
  a reader, and starts at a checkpoint; `OfferAsync` says that there is a data set, and the other
  end comes for it; `ResetAsync` closes everything. A stream gives as many bytes as were asked for,
  and records come whole with their boundaries.
- S7F37 to F44 are here too: a process program too large for one message is offered or asked for in
  stream 7 and read in stream 13. `Gem` had left them for this.
- `DataTablePeer` is the other half of the stream, S13F11 to F16: rows of items under named
  columns, for a service the machine writes.
- Every code is `ACKC13`'s or `ACKC7`'s own. A name, handle, checkpoint or length that cannot be
  read is refused with the code that is about it, a handle goes back in the format it came in, and
  a reply about another handle or name throws.
- Nothing on the wire says how long a data set is, so a reader has a limit. What the other end has
  open is closed with the link, on a reset, and when it is left alone for a minute; until then it
  does not change under its reader.
- No message tells the end that offered whether its data set was kept. Its `Closed` event says
  whether the reader got to the end, and `Received` tells the end that fetched.
- The chunks of 64 KB that `ItemTransfer` keeps its bytes in are in `src/Shared`, and a data set is
  kept in them as well.

Breaking: `DataSetHost`, `DataSetEquipment`, `DataSetPayload`, `DataSetGrant`, `DataSetStatus` and
all that went with them are gone, and `AddDataSetHost` and `AddDataSetEquipment` are `AddDataSets`
at both ends. Files of the old store are left where they are, and are not read.

What a checkpoint counts, what the record length of a stream is, and how a formatted process
program looks as a data set are in no source found. The README says what this package does about
each.

DataSets has 117 tests on three runtimes. Every message fits its row in the catalogue with every
field filled. 133 controls, each caught.

## 138. A machine takes a recipe, checks it, and uses it

`bcb108b` - feat!

Stream 15 is recipe management: a host downloads a recipe to a machine, has it verified, selects it
and gets it back, and either end can work with the recipe namespaces the other has. This package had
other messages under those numbers, with locks, grants, versions and directories, and more of them
on streams 19 and 20. No other library's machine would have understood one.

- `RecipePeer` is either end, and what it is given decides what it answers. A machine has an
  `IRecipeExecutor`, for S15F27 to F36. An end with namespaces has an `IRecipeNamespaceService`, for
  S15F3 to F26. An end with neither only asks.
- `RecipeStore` is an executor, in memory or with a file for each recipe. What is selected is there
  after a restart. A selected recipe is neither replaced nor deleted, a selection is all of it or
  nothing, and an empty list names no recipe rather than every one.
- A recipe too large for one message goes by name in S15F49 and F51, and its bytes by stream 13. The
  samples have a machine that fetches one, stores it and says so with S15F53.
- S6F25 says that something happened to a recipe. `Gem` had left it for this.
- A body is bytes or text and stays what it was. A request with a field that cannot be read, or a
  command with no name, is refused with the name of the item and reaches nobody. A reply about
  another recipe, request or command throws.
- The package depends on `Objects` now, for the errors of a reply and the parts of a specifier.

Breaking: `RecipeHost`, `RecipeEquipment`, `IRecipeStore` and both of its stores, `RecipeLockToken`,
`RecipeVersion` and all that went with them are gone. `AddRecipeHost` is `AddRecipes`, and
`AddRecipeEquipment` and `AddRecipeFileEquipment` are `AddRecipeExecutor`. Files of the old store
are left where they are, and are not read.

What the services mean is in SEMI E42, and no public source prints it. So there is no implementation
of a namespace here, S15F37 to F48 are not served, and the README says what else that leaves open.

A test that failed was not reported: the runner loses a message with control characters in it,
leaves the test out of its count and says that all passed. The two tests that could do so compare
in another way now, and CLAUDE.md has the rule.

Recipes has 166 tests on three runtimes. Every message fits its row in the catalogue with every
field filled. 106 controls, each caught.

## 139. A trace of whole reports, from one event to another

`016f2f9` - feat

Stream 17 makes data reports, links them to events and deletes them, one request at a time, and has
whole reports sampled on an interval. Nothing here served it, nor S6F27 to F30, which carry what a
trace sampled.

- `AddGemDataReports` serves it at the machine, on the same reports and links that S2F33 and S2F35
  define. Each request has an answer that says why not, from the numbers of `ERRCODE`.
- A trace has a period in seconds, a number of samples or none, a group size, an event that starts
  it and one that ends it. It can delete itself, send only what changed, and be reset. `GemHost`
  raises `TraceReportReceived` for S6F27 and asks with `RequestTraceReportAsync`.
- An unfinished group is sent when a trace ends and dropped when it is reset or deleted. A deleted
  report leaves its traces, and one defined again under the same number is another report.
- `MinTracePeriod` and `MaxTraceGroupSize` bound the traces of S2F23 as well. S6F27 is spooled.

What these messages do is in SEMI E53, which no public source prints. The README lists what the
descriptions of the items say and what is this library's own reading.

Three things beside it were wrong. A `CEED` or `ALED` that could not be read was taken as off, and
with an empty list that switched off every event or alarm; it is refused now. An item with several
numbers was read as its first, for an identifier and for a code. And that a trace does not outlive a
reconnect had no test, because it was thought that the test pair could not be selected again; it
can.

Gem has 888 tests on three runtimes. Every message fits its row in the catalogue with every field
filled. 129 controls, each caught.

## 140. Elements go in containers, and this names the container

`881e134` - feat

Stream 19 has the messages of SEMI E139: a recipe is cut into process definition elements, and a
host lists, fetches, sends, verifies, resolves and deletes them. Nothing here served it.
`Barbatos.SecsGem.ProcessDefinitions` does, at both ends, and depends on `Hsms` alone.

- A directory takes conditions, and `PdeQuery.Answer` applies them to a list. Two values that cannot
  be compared are a bad filter, and not an empty directory.
- Elements go in containers, and stream 13 moves those. This package names the container and says
  what became of each element in it, so an application joins it with `DataSets`; both samples do.
- A machine answers that it was told of a container, reads it, and then reports. Other questions are
  answered meanwhile, also when the library keeps the thread.
- Every element that was asked about has an answer. One identifier that cannot be read refuses the
  whole list, and an answer that leaves an element out throws.

The application has the elements, through `IPdeLibrary` and `IPdeExecutor`. What one looks like is
in E139.1, which no public source prints. The README lists what else is this library's own reading.

Stream 20 stays unserved. Two sources print its names and codes, and neither says what an operation,
an operator session or a recipe space is.

`PDEATTRIBUTEVALUE` had no text among its formats in the catalogue, though the source gives text as
its default. How two items compare moved from `Objects` to `src/Shared`, and both packages use it.

The new package has 44 tests on three runtimes. Every message fits its row in the catalogue with
every field filled. 73 controls, each caught.

## 141. A control job ends when its process jobs do

`f6daf35` - feat

A control job is a list of process jobs, and `ControlJobs` has only their names. Nothing began them,
nothing ended the control job when they were over, and a stop from the host ended the control job
and left them running. `MaterialFlow` has the fourth join now, `ControlJobProcessBridge`.

- `BeginNext` begins the next process job in the order the control job asks for, once its material
  is ready. With E87 on the machine that is when its carriers are verified.
- A cancel, a stop and an abort reach the process jobs, and the control job is over when the last
  one that was running is. Until then `ControlJob.Ending` says what is happening to it.
- A control job may list only process jobs that this machine has, still queued and in no other.
- A pause is not passed on. It holds back the ones that have not started.

Two manuals, Tektronix KIGEM-901-01 and Mitsubishi's for GEM300, print E94's transitions, and
`ControlJobManager` differed from them. These are changes for whoever used it:

- S16F27 has one parameter, `Action`: the process jobs that have not started are kept or removed.
  The package refused it, as it knew of none.
- A cancel is for a queued job only, and a stop or an abort for every job that is not over. A queued
  job that is ended is gone, and only the event says that it was.
- A deselect is for a selected job only, and the job at the head of the queue takes its place.
- A job that was selected or waiting when the process ended comes back aborted, not cancelled.
- `CheckProperties` is asked outside the manager's lock, so it may ask another manager.

The host sample ran its older control job through the new commands, and that found a mistake in the
bridge: a control job whose process jobs do not exist yet was taken as one whose process jobs are
over. One of them has to have ended.

The two packages have 434 tests on three runtimes. 105 controls, each caught.

## 142. A machine asks its host which program a lot needs

`f718194` - feat

The catalogue lets either end send nine messages of stream 7, and here only the host did. In many
fabs the host has the recipes, and a machine with a lot in front of it asks which one to run.

GemEquipment.HostProcessPrograms is the machine asking: which program is for this material (S7F7),
send it (S7F35, or S7F5 and S7F25 by name), and here is the one an operator has changed (S7F1, F3
and F23), with S7F33 and S7F9 beside them. A host answers from stores of its own, which
AddGemHostProcessPrograms, AddGemHostFormattedProcessPrograms and AddGemHostProcessMatrix register;
they are the interfaces a machine's own programs are behind. A host given none declares none of
these messages, so the machine is told S9F5.

What a machine is told when it cannot ask is the part to get right. "The host has no program for
this lot" is null. A machine that is off-line, or has no communication, gets an exception: read as
no program, "nobody to ask" would run a lot on whatever was selected last. Nothing is spooled and
nothing is stored, so what the host sends comes back to the caller.

One class asks for both ends and one answers for both, where GemHost and GemEquipment each had
their own half. The rules for a reply that cannot be read, or that is about something else, are
therefore the same rules at both.

S9F5 ends no transaction, which the first draft of the remarks had wrong: a host that keeps no
programs reports it, and the machine still waits for T3. The README says so.

Found while reading, and next: an off-line machine here answers what GEM has it refuse. HANDOVER
has the manual that prints the rule.

52 controls, each caught.

## 143. A question the far end refuses ends when it says so

`3cec341` - fix

A host asked an off-line machine for a recipe and was told the machine did not have it. GEM has an
off-line machine answer nearly everything with function 0 of the stream, function 0 has no body, and
in many rows of E5 a reply without a body means there is no such thing. Nothing in any package
looked at the function number.

`HsmsConnection.SendAsync` now returns an answer or throws, as soon as it is known that no answer is
coming:

- SxF0 is a `SecsRefusedException`, new in Core, and its `Refusal` is `Aborted`.
- S9F1, S9F3, S9F5, S9F7 and S9F11 carry the header of the message they are about, so the wait for
  that message ends there. It used to go on until T3, 45 seconds later. `Refusal` names the report,
  which tells "not now" from "not ever". The report still goes to its handler.
- A reply whose body does not decode throws `SecsDecodeException`. S9F7 went out for it before, and
  the caller waited out T3 for the reply that had arrived.

A report is matched by stream and function as well as by id. Each end numbers its own messages, so a
report about a reply can carry the number of a question. S9F9 ends nothing: it carries the header of
something its sender sent.

**Two ends with different device ids answered each other's S9F1 for as long as the link held.** The
report about a wrong device id arrives under the other end's id, was itself for another device, and
was reported. A stream 9 message is now heard whatever id it comes under, and one that does not
decode is no longer reported with an S9F7.

In Gem, `AreYouThereAsync` reads S1F0 as it read the zero-length list: `null`, off-line. A report
that the host refuses is dropped and logged, and not spooled: the spool is for a host that was not
there. A spooled one that is refused leaves the spool. Left at the head it would have been refused
again by every S6F23, with everything behind it waiting.

Breaking for a caller that caught `SecsTimeoutException` to learn that the far end does not do
something. Both are `SecsException`.

The host sample asks for a stream nobody has and prints what it gets, in one process and over TCP.

Found while reading, and next: the machine's half. A machine here that is off-line still answers
what GEM has it refuse.

29 controls, each caught.

## 144. An off-line machine takes no part

`ab8a592` - feat!

An off-line machine here answered everything its host asked, went on reporting events and alarms,
and kept them in the spool when the link was down. GEM has it take no part. Two equipment makers'
manuals print the state model, its transition table and the scenarios, and agree.

Off-line, for both off-line states:

- Every primary but S1F13 and S1F17 is answered with function 0 of its stream, S1F1 and S1F15
  included. S1F1 used to get a zero-length list, and S2F25 its echo.
- Nothing is reported and nothing is spooled. The methods that report say so as they do with no
  host.

**The rule is about the machine, so it is kept on the link.** A GEM machine also serves carriers,
wafer maps and recipes, from packages that do not know GEM. `HsmsConnection.PrimaryGate` decides
which primaries cross, in either direction, and `GemEquipment` puts its own there. It is asked when
a message has its turn: an S1F15 and the question right behind it are answered in that order. A
report that was waiting for the link when the machine went off-line does not leave.

**Control is not communication.** Losing the link took the machine off-line and finding it again put
it back on-line, so an operator's off-line lasted until the next reconnection. The control state now
starts as `DefaultControlState` and is moved by the operator and the host alone. A machine that was
on-line stays so and spools.

**The machine reports its own control state.** `AddControlStateEvents` names three events, and the
equipment triggers them: the state the first host finds, each change between local and remote, and
going off-line. The last is the one report an off-line machine sends. It goes behind the S1F16, so
an application could not have sent it. `ControlStateChanged` is raised behind that answer too.

- `GoOnline` moves between local and remote directly, with or without a host. It went through
  ATTEMPT ON-LINE, which is an off-line state.
- S1F17 brings back whichever of the two the operator last chose, and goes there directly.
- An S1F13 from the host is answered before anything follows from it.
- `GemControlState` has the numbers of `CONTROLSTATE`, 1 to 5. They were 0 to 4.

Breaking for a host that polled an off-line machine: it gets `SecsRefusedException` with `Aborted`.
Breaking for an application that waited for the control state to follow the link.

The host sample sends a machine off-line, is refused its loopback, and fetches it back, in one
process and over TCP. The smoke test does it to a machine that also serves S2F49.

The sample's last step over TCP read a program before the machine had fetched it, when the machine's
tick fell between a start and the reset after it. It waits for the program now.

Not done, and next: going on-line is still a decision here where GEM has the machine ask, with S1F1.

42 controls, each caught.

## 145. A machine asks before it goes on-line

`b4edc87` - feat!

An operator's on-line switch here put the machine on-line at once. GEM has the machine ask: it
goes to ATTEMPT ON-LINE, sends S1F1, and is on-line when its host answers S1F2.

`GemEquipment.GoOnlineAsync` replaces `GoOnline`:

- From `EquipmentOffline` it asks. S1F0, any other refusal, T3, a link that is lost and a host
  that is not there all end the attempt in `GemOptions.FailedOnlineControlState`, and the call
  returns `false`. The default is `HostOffline`, where the host may still bring the machine
  on-line with S1F17. The other choice is `EquipmentOffline`, where the operator has to ask again.
- From `HostOffline` it asks nothing. The transition table has no such row: the operator wants the
  machine on-line there already, and the host has not agreed.
- On-line it moves between local and remote, as before, with or without a host.
- What it last said of local and remote is remembered in every state, the attempt included.

`GoOffline` does nothing while the question waits for its answer, which T3 bounds. The caller can
give the attempt up by cancelling it. An attempt that fails is no event: the machine was off-line
all along.

A machine may start in any of the five control states. The validator used to refuse two of them.
`HostOffline` leaves it to the host. `AttemptOnline` asks the first host there is; until there is
one, nothing has been asked and the operator can still go off-line. The sources do not say how
long a machine waits there, so that part is this library's reading.

`GemHost` raises `OnlineRequested` on S1F1 and answers S1F0 when a handler says no. It used to let
every machine on-line, with no way to say otherwise.

The sources are the three manuals of chapter 144. Two places in them differ, and HANDOVER names
both.

Not done, and next: a host answers S1F2, S1F13 and S1F14 with a model name of its own, where E5
has it send a list of nothing.

38 controls, each caught.

## 146. A host has no model name

`66b9288` - fix!

A host here answered S1F2 with a model name and a software revision of its own, and sent them in
S1F13 and S1F14 as well. Both are a machine's. E5 has a host send a list of nothing in their place,
and the message tables of KIGEM-901 (section 7) and of GPD Global's manual (section 7.1) print that
for all three. A machine that reads the body strictly, or files the name it is given, was told
something the standard never says.

`GemHostOptions.ModelName` and `SoftwareRevision` had no other use and are gone. So is
`GemHostOptionsValidator`, which checked nothing else. What is left to set is
`AcceptCommunications`.

The catalogue could not have shown this. It has one body for each row, the machine's, and an empty
list fits any row.

5 controls, each caught.

## 147. A machine asks its host for the time

`3dff37f` - feat!

S2F17 may travel either way: the host asks the machine what time it is, or the machine asks the host
and sets its own clock by the S2F18. KIGEM-901 marks the message H<->E, and GPD Global's manual
prints the second scenario in 4.12.3.1. This library had the first only. A machine here could not
send it, and a host here answered one with S9F5.

`GemEquipment.SynchronizeClockAsync` asks, and `GemHost` answers with the time of the `TimeProvider`
it was given. When to ask is the application's: after a restart, for one, since the offset a host's
time gives is not kept. An answer without a readable time leaves the clock as it was and returns
false, as does having nobody to ask. `AcceptHostClockSet` is about a host that was not asked, so it
has no say here.

13 controls, each caught.

## 148. A spool keeps the order

`d068858` - feat!

E30 makes a spool active when the host is lost and keeps it active until the host has asked with
S6F23 and had the last message. Until then everything new goes behind what is held, or is dropped,
with the host back or not. This library sent new reports straight to a host that had come back, so
that host read today's event before yesterday's. KIGEM-901 (section 3) and GPD Global's manual (3.5
and 4.13) print the same rule.

It holds for the whole link: the gate that keeps an off-line machine quiet now also refuses the
primaries of other packages while the spool holds, stream 1 excepted. A host has to send S6F23 after
it has established communications, or the machine will not report to it again. The sample does.

Also as the manuals have it:

- Losing the host starts the spool, and not the first report that finds it gone. SpoolStartTime is
  that moment.
- Full lasts until the spool is empty. Room that a transmit made was used before, which left a gap
  in the middle of what the host got. SpoolCountTotal counts what there was no room for.
- A report that runs into T3 while the link is there is not held. GEM calls that a fault and not a
  failure, and holding it would silence the machine for a host with no reason to ask.
- Three events, declared with AddSpoolEvents: spooling began, which is the first message in the
  spool; it ended; a transmit failed.

One rule is ours. A host that comes back to an active spool with nothing in it finds it inactive,
because S6F23 could only be answered "nothing spooled".

Two threads could disagree before about where a report goes. One lock now decides that and changes
the spool, and it is not held while a message is on its way. With DiscardOldest, a report held while
the oldest was being sent dropped that one, and the machine then removed the next one unsent. It
stays now.

One thing has two guards, so no control can catch it: a trace report sent past the spool is refused
by the gate and held all the same.

33 controls, each caught.

## 149. The variables GEM names

`a15abe5` - feat

GEM asks a machine for some status variables by name and leaves their numbers to it. An application
had to write a delegate for each, and the sample kept a copy of the control state in a field of its
own to have something to report.

AddStandardVariable takes a number and one of twelve: the clock, the control state and the one
before it, the alarms and events that are enabled, the alarms that are set, how many messages the
spool holds and was given, when it began and when it filled up, MDLN and SOFTREV. The equipment
reads them from itself. PreviousControlState is a property as well.

The formats are those KIGEM-901 (section 4) and GPD Global's manual both print. SpoolState is not
among them: one numbers it 1 and 2, the other adds flags up, and there is no third to ask.

The two times of the spool are kept when it ends, so that the host can read them with the event that
says so. They are by the clock the host may have set, as Clock is, so the difference between them is
a length of time.

The sample had a race that this chapter ran into once: a trace that deletes itself does so on the
equipment's own loop, and a host that deletes it at the same moment may be first. Either is fine.

25 controls, each caught.

## 150. A refused S2F15 changes nothing

`282fed0` - fix

A host sets any number of equipment constants with one S2F15. E5 answers for all of them at once:
with an EAC that is not 0, no constant in the message has changed. KIGEM-901 (S2F16) and GPD
Global's manual (7.2.3) both print it. Here a value that was out of range left the ones before it
changed, with a comment saying that nobody promised otherwise, while the remark on GemHost's own
WriteConstantsAsync said the opposite.

What was written before the refusal is now written back, last first, with what Read gave before. The
same goes for a delegate that throws. If a constant does not take its old value, the log says which.

For a setpoint that a chamber starts to follow, a moment is too long. GemEquipmentConstant.Check
says whether Write would take a value, and is asked for every constant in the message before any is
written. It is optional.

The remark on a read-only constant said EAC 3. The answer has always been 1, and now it says so.

8 controls, each caught.

## 151. The constants GEM names

`077629d` - feat!

GEM has names for the equipment constants that are about GEM itself: how long a machine waits before
it asks for a host again, how many held messages one S6F23 sends, what a full spool does, whether
spooling is on at all, and the W bits of streams 5 and 6. Here they were options, and a host could
not reach them. AddStandardConstant gives one a number, as AddStandardVariable does for a variable,
and S2F13, S2F15 and S2F29 do the rest. Setting one changes the GemOptions the machine was given.

The formats and the ranges are those of KIGEM-901 (section 4) and GPD Global's manual (8.4). They
differ in three places. The switches are U1 in the first and BOOLEAN in the second: BOOLEAN is sent
and both are taken. An interval of 0 means no attempts in the first, so it is refused. And switching
the spool off ends one that is active in the first, and leaves it running in the second. This
follows the second, because the other would strand what is held, or lose it.

Breaking: IGemSpool has a new member, Overflow, which can be read and set. It has no default
implementation, because a spool around another that forgot it would refuse a host's setting in
silence. A model with one of the three constants about the spool is refused by a machine without
one.

A full spool that has refused a message holds nothing more until it is empty. If a host then sets
OverWriteSpool it has asked for the newest, and gets them.

GemEquipment.ConstantsChanged says which constants a host has set, before it is answered. A restart
starts from the options again, so that is where to save them.

28 controls, each caught.

## 152. What an operator does is an event

`73812ff` - feat

GEM has a machine tell its host three things that somebody does at it: they have read the host's
message, they have changed an equipment constant, or they have created, edited or deleted a process
program. An application could trigger an event of its own for each. What it could not do well is say
which constant or which program, because a report reads its variables when it is built, and two
changes close together could both be reported as the second.

RecognizeMessageAsync, ReportConstantChangeAsync and ReportProcessProgramChangeAsync report the
events that AddMessageRecognitionEvent, AddConstantChangeEvent and AddProcessProgramChangeEvent
declare, the last two with their data variables. Each report is about its own change.

UnrecognizedMessages holds what a terminal accepted and nobody has recognised: one for each
terminal, since a new text takes the place of the one before it, and a broadcast takes the place of
all. Both manuals print the first rule. The one for a broadcast is ours, because neither has S10F9.

The names, the formats and the numbers of PPChangeStatus are those of KIGEM-901 and GPD Global's
manual. They differ on the name of the first variable, ECIDChange in one and ECID in the other, and
on those of the events. A host's own S2F15, S7F3 and S7F17 are not reported to it.

24 controls, each caught.

## 153. The form of the time

`ce77cc9` - feat

GEM has an equipment constant that says how a machine writes a time, and both manuals print it: 0
for twelve characters, 1 for sixteen. GPD Global's has 2 for the extended form, which names its
zone, and Keithley's describes that one beside the times it applies to. Here a machine wrote sixteen
whatever a host asked for, and could not read the extended form from a host that sent it.

GemStandardConstant.TimeFormat is that constant, and GemOptions.TimeFormat what it sets. S2F18, the
clock and the spool's two times, the time of an exception and that of a trace follow it. Every
reader of a time in Gem, on either end, takes all three.

SecsTime, in Core, writes and reads them, for Gem and for the two other packages that send a time:
ProcessJobEquipment and PerformanceTracker each have a TimeFormat of their own, because neither
knows of GEM. ProcessJobs could read the extended form already, except with more than seven decimals
of a second, and the form has room for eleven.

The extended form is written in UTC. A host that set the clock to its own local time in one of the
forms that name no zone will read that time with a Z behind it. The documentation says so.

25 controls, each caught.

## 154. A process job goes where E40 says

`bdaf423` - feat!

E40 prints its process job as a numbered table, and two equipment vendors' manuals print that
table: Keithley's KIGEM-901 and Mitsubishi's. They have the same eighteen transitions. This library
had been working from its own reading, which said so, and it was wrong in five places.

- A job can be paused while it is being set up or is waiting for a start, not only while it
  processes. E40 calls the three together executing.
- A resume goes back to where the pause was asked for. A job held while its recipe went down came
  back as Processing, without ever having been started. It is taken from Pausing as well as from
  Paused.
- A stop and an abort work from the moment the machine takes a job up. They were refused until it
  processed, and a cancel was offered in their place; a cancel is for a job in the queue.
- A job that is taken out of the queue is gone, whichever of cancel, stop, abort and S16F17 did it.
  A cancelled job used to stay in the list as ProcessComplete.
- S16F7's milestone Processing Complete is the material being done, and Job Complete is the job
  being gone. The first was not sent by itself and the second was sent in its place.

ProcessJobManager.JobStateChanged is raised for a job that is created and for one that is gone,
with Previous or Current null, and says in Transition which of the eighteen it is, so that an
application with a collection event for each needs no table of its own. ProcessJob.PausedFrom says
where a resume goes, and is in the snapshot. After a restart everything the machine had taken up is
Aborted, and a job recorded as Cancelled does not come back.

In MaterialFlow, a stop or an abort of a control job stops or aborts the process jobs that are
being set up, where it cancelled them, and a job taken out of the queue leaves its wafers alone.
They were skipped, which is final, and the same job sent again with another recipe could not
process them.

The manuals differ about one thing: whether a job that was stopped or aborted is gone at once, or
is kept until its material has left. The library keeps it, as Mitsubishi's does.

Breaking: Previous and Current are nullable, Cancel is refused once a job is being set up, a
cancelled job is not in the list, and the milestone of a job whose material is done is another one.

30 controls, each caught.

## 155. A control job goes where E94 says

`df2a202` - feat!

E94 prints its control job as a numbered table too, and the two manuals of chapter 154 have the same
thirteen transitions. The states and the commands here were right already. What was missing is what
a machine says about them, and what it may do with its queue.

ControlJobManager.JobStateChanged is raised for a job that is created and for one that is gone, with
Previous or Current null, and says in Transition which of the thirteen it is. Completing is one pair
of states and three numbers: ten for a job whose process jobs are done, eleven for a stop and twelve
for an abort. A job that is ended while it is queued went to Completed for as long as its event
lasted, a state it never reaches; it is gone, which is two.

- Only the job at the head of the queue can be selected. The queue is what a host was told, and a
  machine that runs another job first had nothing that said so. SelectNext takes whichever it is.
- MovedToHead is raised when a job is put at the head. It is no transition. KIGEM-901 has a
  collection event for it, because nothing else says that the order has changed.
- QueueSpace says how many jobs the queue holds, and AvailableQueueSpace how many more it takes, the
  variable both manuals print. A create is refused with Busy while the queue is full. A restart
  turns away none of the jobs a host had queued.
- A queued job can be deleted, which calls it off. The Mitsubishi manual has S14F11 do that, and a
  queued job owns no material.

Not done: more than one control job at a time, and a job that is deleted by itself when its material
has left.

Breaking: Previous and Current are nullable, a job that ended while queued has no Completed event,
its State stays Queued, and Select refuses a job that is not at the head of the queue.

30 controls, each caught.

## 156. A carrier goes where E87 says

`269f5bb` - feat!

E87 has a numbered table for each of its state machines, and the two manuals of chapter 154 print
the same twenty-one transitions for a carrier and twenty for a load port. The states were right
already. What was missing is which transition a move is, and the moves a machine could not say.

CarrierManager.CarrierStateChanged says in Transition which of the numbers it is, and in Reason why
a label or a slot map waits for the host, or was refused by it. A carrier that begins raises the
three states it begins in, after CarrierCreated, with Previous null: numbers 2 to 5, 12 and 17. A
port says its numbers in Transitions, and there are two of them where E87's model has a state in
between: into service is 2 and 4, and a transfer that failed is 10 and 5.

- BeginTransfer blocks a port when a carrier sets out, as E87 has it, and FailTransfer makes it
  ready again. Until now a port was blocked when the carrier was there, and a transfer that did not
  happen could not be said at all.
- A port may have no reader. SetIdReaderAvailable says so, and BypassReadId, which is E87's constant
  BypassReadID, lets the carrier through that the port was bound to. Without it the host is asked.
- CarrierIdReadFailed and UnknownCarrierId tell a host of a carrier nobody can name, at a port that
  expected nobody. The documentation asked the application to do that by itself.
- DuplicateCarrierId is raised when a label is refused because its name is here already.
- CarrierLocationChanged is raised when a carrier goes from one place in the machine to another.
- A load port has the attribute CarrierIDReaderStatus.

Not done: the events that are only the machine's to know, such as a clamp or a door. There is no
state here that they change, so an application sends them itself, and the README says so.

Breaking: Previous is nullable on both events, AddPort raises the four states a port begins in, and
CarrierSlotMapReason is CarrierReason, with two more members.

48 controls, each caught.

## 157. A wafer goes where E90 says

`6d62da4` - feat!

Two manuals print the same moves of a substrate, and one of them numbers the fourteen. The tracker
had most of the states' moves and refused four that both print. It also could not say which move an
event was about, or that a substrate had begun or ended at all.

SubstrateTracker.SubstrateStateChanged says in Transition which of the numbers it is. A substrate
begins with two of them, 1 and 10, and Previous is null; it ends with one, 7 or 9, and Current is
null. A move from one place in the machine to another is transition 4, which was silent. A location
says 1 when it fills up and 2 when it empties.

- A substrate at its destination can be picked up again. It was refused, as one the machine had let
  go of.
- An empty destination is the source, as both manuals print. A wafer nobody gave a destination could
  never reach one, so it could never be forgotten either.
- A wafer that goes back where it came from is at its destination when its work is over, and at its
  source when it is not. One put back with nothing done used to be called finished with, if its slot
  was named as its destination, and the MaterialFlow bridge names it.
- EndProcessing takes NeedsProcessing, for work in more steps than one, and Skip takes a wafer whose
  work has begun.
- AcknowledgeRemoval forgets a wafer from anywhere, because somebody says that it is gone, and
  AcknowledgeAtSource says that one at its destination is at its source again.
- A carrier that leaves takes every wafer in its slots along. The bridge kept the ones nobody had
  worked on, and then refused to open a carrier of that name for as long as it had them.

Kept, and said to be this library's own: a wafer cannot be moved while it is worked on.

Breaking: Lose is refused for a wafer whose work is over, because "lost" written over "processed"
tells a host that it never was. Previous and Current are nullable. A move between a source and a
destination is two transitions, through work.

41 controls, each caught.

## 158. A wafer knows where it has been

`4c1805f` - feat

E90 has a substrate keep the places it has been, and both manuals print them as SubstHistory: a list
of three for each place, with its name, the time in and the time out. The README said that an
application could build one from the events. Every one that did would have had to agree with the
tracker about when a wafer is where, and a host that asked for the attribute was told there is none.

- Substrate.History has them, from where the wafer was found to where it is. The last has no time
  out, as both manuals print it, and a wafer that is lost has left the last place it was seen at.
- A host reads it as SubstHistory. SubstrateTracker.FormatTime is how a time in it is written: UTC
  in sixteen characters, until a machine with GEM says that its clock or its form is another. This
  package does not know GEM, and that is why it has to be told.
- The tracker takes a TimeProvider, and AddSubstrateTracking gives it the container's.
- HistoryCapacity is 256 places. A filler that lives in the machine is moved for as long as the
  machine runs, and when its history is full the oldest place but the first goes.
- Capture has the history in it, and Restore brings it back, because it is a record of what has
  happened. A snapshot from before this chapter has none, and one begins at the next move.

22 controls, each caught.

## 159. A host may register a wafer

`7c5db5d` - feat

E90 has two services beside its state model. A host may register a substrate, with S14F9, and say
that one is gone, with S14F11. This package answered both with UnsupportedOption, whatever the
machine.

- SubstrateTracker.AllowsHostRegistration turns both on. It is off by default, because it is a
  host's word for a wafer that the machine has not seen.
- One that is registered begins like any other, with transitions 1 and 10, and has its labels by
  the time they are raised. It needs a name and a place, and the place has to be there and empty.
- What a substrate cannot begin as is refused: a state other than at its source with everything to
  do, a source that is another place, a history with places in it. One manual says that its machine
  takes the places of a history and drops their times. This one was not there, and refuses.
- One that a host says is gone is gone, from whatever state it was in: that is AcknowledgeRemoval.
- CarrierSubstrateBridge held a carrier open for ever when one of its wafers had been said to be
  gone by somebody else, an operator included. Close now counts such a wafer among those forgotten.

One manual has both services. The other prints both messages and says in its table of what E90 asks
for that its machine does neither, and it reads the attributes of an S14F11 as a condition: they
have to match the object, or it stays. This library does not look at them yet.

31 controls, each caught.

## 160. A host says which object it means

`b260e12` - feat!

KIGEM-901 has the attributes of an S14F11 as a condition: the object has them, with those values,
or it is not deleted. This library read them, handed them to the provider, and every provider it
has left them alone. A host that said "the wafer of lot 7" had the wafer of lot 9 deleted, and was
told that it was done.

- The end that answers compares them before it asks its provider. A value that is not the object's
  is ParametersImproperlySpecified, as an ObjID that is not already was, and an attribute that the
  type does not have is UnknownAttributeName. Nothing is deleted, and everything that was wrong is
  said.
- A number is the same number in another format. What cannot be compared is not the same.
- The Mitsubishi manual says that its machine ignores the values and refuses a name it does not
  know. So a host cannot rely on another machine for this, and DeleteAsync says so.
- A provider that took the attributes of a delete for something else, a reason for example, has
  them refused before it is asked. That is what breaks here.

9 controls, each caught.

## 161. Is it the wafer it was taken for?

`7f9e2cf` - feat

A slot map says that there is a wafer, and what is scribed on it says which. E90 has a third state
of a substrate for that, SubstIDStatus, and this package did not track it.

- SubstrateTracker.HasIdReader is for a machine that reads the identifiers off its wafers. It is
  off by default, and then there is no such state and no event: a host reads an empty item, because
  nought is "not confirmed".
- ReportId says what was read. The wafer's own name confirms it. Another, or none, waits for the
  host, whose answers are Proceed and Cancel.
- There is no work on a wafer that waits or that the host said no to. That rule is this library's.
- SetIdReaderAvailable and IdReaderChanged are for the two events E90 wants of a machine with a
  reader.
- What is known of an identifier comes back after a restart. Whether there is a reader is the
  machine's to say and not the snapshot's, and what differs is in the report's Adjusted.

This stands on less than the rest of the package. One manual has the states, their codes and the
six transitions. The other has the names of the state and of the host's two services, and says that
its machine does neither. Neither numbers the transitions, so 15 to 20 are this library's, and so
is what sets 17 and 18 apart. Neither prints a message for the host's answers.

30 controls, each caught.

## 162. A host may silence a place

`0ca6652` - feat

E90 has an attribute of a location that says whether its events are reported, DisableEvents. One
manual has a host set it, and the other shows it in a variable. This package had neither: a host
that wanted to hear nothing of an aligner could only disable the collection event for every place
at once.

- SubstrateLocation.AreEventsDisabled is the state, SubstrateTracker.SetEventsDisabled sets it, and
  a host sets the same with S14F3. It is the one thing a host may set of a location.
- LocationChanged is not raised for a silent location. An application that reports that event obeys
  the host without knowing that there is such a thing. The substrate's own events are raised all
  the same.
- What a host said of a place comes back after a restart, over whatever the machine says when it
  starts. A place the snapshot has never heard of is as the machine declared it.

17 controls, each caught.

## 163. A place that holds several

`f3cb8fb` - feat

A furnace has a boat, and E90 calls such a place a batch location: an object of its own, with a
state, a list of who is at which position, and one event when the first wafer comes and one when
the last leaves. This package knew only places that hold one wafer, so a boat of a hundred was a
hundred substrate locations and two hundred events.

- SubstrateTracker.AddBatchLocation declares one. Its positions are locations like any other to the
  tracker, called BOAT.1 and on, as E90 writes one in a history. To a host they are none: the wafer
  has an empty SubstLocID, and its BatchLocID and SubstPosInBatch say where it is.
- BatchLoc has BatchLocState, BatchSubstIDMap and DisableEvents. The map has an entry for each
  position, so the place in the list is the position.
- BatchLocationChanged is raised when the first substrate comes and when the last leaves, and not
  for one that moves from one position to another.
- S14F9 takes a substrate at SubstLocID or at the pair, and refuses all three. An empty SubstLocID
  is now a missing one, with that code: it is what the object says of itself when it stands in a
  batch.
- A batch location comes back after a restart. A wafer at a position the machine no longer has
  stands at a location of that name, and the report says so.

One manual has all of it. That positions are numbered from one is this library's, and wants
checking against E90.

38 controls, each caught.

## 164. The next lot while this one runs

`9fc9ddb` - feat

E94 selects the next control job while the last one still runs, so that its carriers are there when
it starts. This manager refused to: a job could not be selected while another was selected, waiting
or running, and a machine had to stand still between two lots. One manual has a setting for how
many jobs run at a time and lets as many again be selected. The other has an event for the last
selected job having started, so that more can be.

- ControlJobManager.ConcurrentJobs says how many run, one unless set, and as many again can be
  selected. CurrentJobs has them all, those that run first, and Current is the first of them.
- MaterialReady is accepted for a job there is no room for. It stays Selected with IsMaterialReady,
  and goes on by itself when another one is over.
- The two joins with E87 and E40 tell a carrier or a process job to the jobs that name it, and not
  to one job. Each job has its own memory of what has left.
- ReleaseCarriers leaves a carrier in access that another job names which is not over, because E87
  gives a carrier one access and the other job is for other wafers in it.

A machine that never selected early sees no difference. One that relied on Select being refused
while a job ran has to look at CurrentJobs.

30 controls, each caught.

## 165. A lot that is over goes with its material

`0c470c1` - feat

E94 has a machine delete a control job by itself once it is over and its material has left. Both
manuals print that as the thirteenth transition. Here somebody had to call Delete, and a machine
whose host did not kept every lot it had ever run.

- An attached ControlJobCarrierBridge deletes a job that is over when the last of its carriers
  leaves: those it came in, and those MtrlOutSpec sends it to. JobStateChanged raises the
  transition as for any other deletion.
- Forget is the same by hand, and names the carriers that are still here. It is for a job that ends
  after its carriers have gone, which this bridge cannot hear without listening to both managers.
- ForgetsWhenCarriersLeave turns it off, for a machine that keeps its jobs for a host that asks
  late.

A job that names no carrier is still the application's to delete.

18 controls, each caught.

## 166. What the build machines had been saying

4ecd1f4

CI had failed on every push to main since chapter 117, and nobody had looked, because everything
passed here. One test failed on Windows each time. Six more failed now and then, and four of those
had found a defect.

- A checkout on Windows ends the lines of the catalogue's data file in CRLF. The library reads
  lines and did not mind; the test that compares the file with what is read from it did. The file
  now has the same bytes everywhere, and so has the assembly that it is embedded in.
- T6 could end a wait whose answer had arrived. The connection published Selected before it handed
  the answer over, so a StateChanged handler that took longer than T6 dropped a link that was
  working. The answer goes first now, and one that is here counts for T3 and T6 even where the
  timer is handed over before it.
- A report that was deleted while a trace read its values was still in that sample.
- A spool that ended while the machine was off-line was reported if the machine had gone on-line
  before its loop came to the event. It is not reported now, and still begins and ends the traces
  that wait for it.
- One test asked a machine something before it had a host, and lost when the host was quick. The
  sixth had been mended by chapter 144.

HANDOVER says to look at CI after each push.

11 controls, each caught.

## 167. A host tells a machine about a wafer

feat - `b5b9d77`

E90 has a service beside its state model with which a host moves a substrate, labels it, or begins
one that the machine does not have: `UpdateSubstrateObject`, an S14F19. Page 7-48 of KIGEM-901
prints the request and the answer, and the README had it among what this package does not do.

- SubstrateTracker.AllowsHostUpdates turns it on. It is off by default, like a host's registration,
  and separate from it. S14F25 and S14F27 list the service where it is on.
- SubstrateObjectProvider.UpdateRequest writes the request for a host.
- A state in it is compared and not written: with where the substrate is once it has been moved,
  and with how far its work is. The one state a host may change is of a substrate with everything
  to do, which it may call skipped. The manual does not say this. It is the library's rule, because
  a host's word for work that a machine has not done is worth nothing.
- It is done whole or not at all, and the answer has what the substrate has now for each attribute
  that was given.
- A substrate has a MaterialStatus, in the machine's own numbers. E94 sends material on by it. It
  is in the snapshot, and Describe sets it.
- IObjectProvider.CreatesWithServiceAsync is new. Object services refused a request about an object
  that is not there before any provider saw it, so no service could make one. The default is that
  none does.

CI is green on both legs for the first time since chapter 117.

39 controls, each caught.

## 168. Where a wafer goes when it is done

feat - `568a964`

A host says in E94 where material goes when it is done, in two attributes of a control job. They
were read, kept and reported, and nothing acted on them. E90 has a destination for each wafer, and
it was always the slot it came out of.

- ControlJobSubstrateBridge is the fifth join in MaterialFlow. MtrlOutSpec is followed slot for
  slot when the job starts, and for a carrier that comes in while it is running or paused.
- MtrlOutByStatus is by how a wafer came out, which only the machine knows. Grade says it, and the
  wafer gets the first slot in the host's order that no other wafer is in or on its way to.
- Slots that are left out are all of the carrier's, or the same ones as the source. A destination
  that is left out is one the host has not said yet: it is reported, and the wafer keeps what it
  had.
- An output that cannot be followed is refused when the job is created or changed. Three of the
  four rules are printed by the Mitsubishi manual. That a slot is named once is the library's.
- CarrierSubstrateBridge forgot a wafer with the carrier it came in, wherever it was, and the
  carrier it had gone to left without it being forgotten. A wafer belongs to the one it is in.

The README argued that such a join would repeat two that exist. It does not: neither of them knows
where a host wants a wafer.

The package smoke test found the join doing nothing while nobody listened to its event: a call after
"?." does not evaluate its arguments without a listener, and every test had one.

CI runs two test projects at a time. On Windows a slow disk had tests run into their 15 seconds.

63 controls, each caught.

## 169. A job stops at the event its host named

feat - `f0d8187`

A host may name collection events that a control job or a process job is to pause at: PauseEvent of
E94, and PRPAUSEEVENT of E40. Both were read, kept and reported, and nothing ever paused. The
packages of the jobs see no collection event, and GemEquipment told nobody of one.

- GemEquipment.EventOccurred is raised for each collection event of the machine, whether or not a
  host is told: disabled, off-line, or with nobody there. It comes after the values of the report
  are read and before the report goes out, because a machine that is to stop cannot wait for a host
  to answer.
- PauseOnEvent of both job managers pauses the jobs that name the event and are running. A process
  job goes to Pausing, and the machine says when it has got there.
- KnowsEvent of both says which events the machine has. One it has not is refused, with the codes
  that the Mitsubishi manual prints for each: 9 for a control job, where a number given twice is 9
  as well, and 12 for a process job. Without it any number is taken, as before.

The packages stay apart. Joining them is two lines of the application's, and the READMEs have them.

33 controls, each caught.

## 170. A control job says how far its process jobs are

feat - `171f6e0`

Two attributes of a control job are about its process jobs, and this library left both out because
ControlJobs has no process jobs: CurrentPRJob, the ones that are running, and PRJobStatusList, how
far each of them is.

- ControlJobManager.ProcessJobStatus is where a machine says what becomes of a process job. With it
  a control job has both attributes, read only. Without it they are unknown names, as before,
  because an empty list would tell a host that nothing runs.
- ControlJobProcessBridge.Status is that answer for a machine with MaterialFlow, and the
  registration sets it where nothing is there.
- A process job that the machine does not have is left out, as the Mitsubishi manual says. So is
  one that a finished control job let go of, which may be running for another by now.
- ProcessJob.StateCode is the number the attribute PRJobState has, which the object provider kept
  to itself.

The Mitsubishi manual prints both attributes, with the state in U1. Keithley's prints
PRJobStatusList alone, with the state in I4; U1 is what both print for PRJobState itself.

18 controls, each caught.

## 171. A control job can be changed until it runs

feat - `1add6ce`

Describe, and S14F3 through it, changed a control job only while it was queued. The Mitsubishi
manual prints for each attribute when a host can no longer set it: once the job is executing, or
complete. And MtrlOutSpec may be set while it is executing, where a destination was left empty.

- A job can be changed until it runs, and again while it is paused. One that is over or being ended
  cannot.
- From its start on, its output takes a destination that was left empty and no other change. The
  error is 9, as the manual has it. Before the start any output is taken, which is wider than the
  manual: nothing has been sent anywhere yet.
- Once its material is there, a job starts the way it said and loses no carrier. That is this
  library's own. A selected job that is given a new carrier waits for MaterialReady again.
- JobChanged says that it happened and what was said. ControlJobSubstrateBridge listens to it, so a
  wafer that nobody had a place for goes when the host names one.
- ControlJobProcessBridge.Check takes a paused job's process jobs as far as they are, and refuses
  to let go of one that is running.

41 controls, each caught.

## 172. An event says what it is about

feat - `52c05ff`

A data variable was read from the machine when its report was made. "Which carrier" is not a thing
a machine can be asked then. The packages beside this one raise their events inside a lock and tell
an application to queue them with what they are about, and there was nowhere to put that: an event
that waited, or happened beside another, went out with whatever the machine was at by then.

- TriggerEventAsync takes values by VID, for this one report. They go before what the variables
  read, in all three forms of a report, and a spooled report has them.
- The host still decides what is in the report: a value for a variable it did not link is not read.
- A VID that the model does not have throws, whether or not a host is there to be told.
- AddDataVariable without a reader is a variable that has a value only with its event. Outside it,
  it is an empty list.

14 controls, each caught.

## 173. The variables E87 and E94 name

feat - `b5fda8c`

A host asks a machine where its carriers are and what its ports do with status variables that E87
names, and which jobs wait with two that E94 names. This library had what they are made of and left
the nesting to each application.

- CarrierVariables makes CarrierLocationMatrix, the lists of the ports' states, PortStateInfoList
  and CarrierOutQueue, each read at one moment. ControlJobVariables makes QueuedCJobs and
  QueueAvailableSpace. Each method is a reader for AddStatusVariable, and the VIDs are the
  machine's.
- A carrier is in the matrix where it is: not while it is announced or bound and has not come, and
  not while nobody can name it.
- Two vendors print PortStateInfo in opposite orders. The association state is first here, as in
  two manuals of one of them, and TransferStateFirst turns it round.
- PortList, PortAccessModeList and CarrierOutQueue are printed by one vendor only. The variables of
  a buffer's partitions are not here, because a buffer has no partitions in this library.

22 controls, each caught.

## 174. An item that has given its memory back says so

fix - `9ec45ca`

An array that arrives in a message and is 1024 bytes or more is in memory borrowed from a pool.
When the message is disposed the memory goes back, and an item that somebody kept went on pointing
into it. A read gave whatever was there by then: another message's values, under this item's name,
with nothing to say so.

- A read of an item whose memory went back throws ObjectDisposedException. Its format and its
  length stay, because they are its own.
- The memory goes back once, however many threads dispose the item. Twice would lend one buffer to
  two messages at a time.
- An item that borrowed nothing is read as before.
- Every suite ran once with a threshold of 1, so that every array was borrowed. Nothing in this
  library read one too late. The README says how an application runs its own tests that way.

14 controls, each caught.

## 175. What a first release needs

build - `0b32bb8`

The packages could be built and could not be released. No workflow published them, the packages had
no icon, 83 links in their pages went nowhere on nuget.org, and the README was a list of chapters.

Publishing. barbatos-secsgem-cd-nuget.yml runs when a GitHub Release is published. The tag, the
version in Directory.Build.props and a dated section of CHANGELOG.md have to agree, then it
restores, builds, runs every test, packs, checks the packages and only then asks nuget.org for a
key by Trusted Publishing. Started by hand it does all of that and never pushes, so it can be
rehearsed. The strong-name key is in a secret. A build without it is unsigned and says nothing, so
the check refuses an assembly without a strong name there.

Packages.
- The smoke test opens each package first: README, icon, licence and notices inside, no relative
  link in the README, symbols beside it, and with -RequireSigned a strong name on every assembly.
- EnablePackageValidation compares the three frameworks of a package with each other. From the
  second version on it can compare with the first as well.
- The actions in the workflows are on versions that run on a Node GitHub still supports.

Documents.
- README.md is a page to land on: what it is, a machine, a host, the packages by what they are for,
  and the coverage table as it was. The table of chapters is in ROADMAP.md, word for word.
- CHANGELOG.md and CONTRIBUTING.md are new. Every package README pointed at the roadmap for its
  status and points at the changelog now.
- Two sentences that called another library worse are gone. Nobody had checked them.

.claude, after the example of Barbatos.i18n.
- CLAUDE.md keeps what holds everywhere. What holds for a part of the code is in seven rules that
  load with that part's files, moved as they stood.
- Four skills for work on this repository, with a runner that notices a test project that ended
  without a summary.
- Six skills for applications that use the packages: setup, equipment, host, messages, GEM 300 and
  troubleshooting; and seven prompts with what a right answer contains.

A script compiles the 29 C# examples of the README and those skills, and CI runs it. Compiling was
not enough. Running them found four sentences that were wrong: TryGetSpan<T> does not check an
item's format, FirstValue<T> of another format throws IndexOutOfRangeException or answers a wrong
number, and a load port begins out of service and is not ready when it is put in.

No code of a library changed. The whole suite passed on all three frameworks against assemblies
signed with a key made for the test. The publishing workflow itself has not run: it needs the key
and the policy, which are the owner's.

8 controls, each caught: a relative link, a missing icon, missing symbols and an unsigned assembly
in a package; a renamed member in the README and in two skills; and a test host that ends before
its summary.

## 176. Three decisions before the first release

chore - `ad063f4`

The owner decided the three questions that chapter 175 left open.

- The first version targets .NET 8, 9 and 10. 8 and 9 have been out of support since 2026-11-10,
  and a fab keeps a runtime for long. Adding .NET 11 later breaks nobody, where dropping a
  framework would.
- The icon in build/ stays.
- init-barbatos-secsgem.ps1 is gone. It made the first twenty-two projects and knew nothing of the
  rest, and with -Force it wrote over files that were changed since. Nothing referred to it. It is
  in the history.

HANDOVER.md has the first two as decided, and what is left before the release is the owner's.

## 177. Five questions before SecsGemStudio

chore - `455de8e`

SecsGemStudio will be a Windows application that shows how a host and its machines talk: the
factory from above, the messages on their links, and a graph that says what happens when. The owner
decided that it lives here, under apps/, on the libraries' projects instead of their packages, so
nothing has to be released first; that Nodify draws the graph; and that the MCP server is inside the
application. Before it is designed in detail, five questions that could have changed the design. The
code under apps/SecsGemStudio/spikes answers them and is thrown away afterwards.

Nothing under apps/ is packed, and nothing under src/ may refer to it. It has a solution and a
workflow of its own. The libraries' solution and workflow do not know of it.

- A host and its machines run in one process, each HSMS session in a container of its own, over a
  cable in memory. Five machines with eight branches each go through S1F13, defining and linking
  reports, a remote command and its event. A cable that is cut with a request on it is noticed at
  both ends and nowhere else, and after it is mended there is one new link. 20 machines with 16
  branches pass too. One clock for all of them runs up to 200 times as fast. At 500 the links break,
  because T6 is ten milliseconds then.
- A trace at the cable knows which node sent a frame and which request a reply answers. A connection
  flushes once for each frame, on the flow of whoever sends, so an AsyncLocal is enough.
- Viewport3D with 50 machines and 128 messages takes 0.3 ms of the window's thread for a frame,
  where 8 were allowed. The frame rate is not settled: the build machine, which has no graphics
  card, draws 45 to 52 frames a second. It has to be measured on an office machine.
- An agent reaches the server in the running application through a named pipe and a bridge that
  knows nothing of the protocol. Claude Code called the tool through it.
- Nodify carries 200 nodes with typed ports, 3 ms for a frame while 25 of them move. Opening them
  takes about a second.

The controls broke one rule each, and two were not noticed at first. Matching a reply without its
direction, or without its cable, passed, because a connection here begins its system bytes at a
random number and two of them hardly ever use the same one. A check with equal numbers catches both.
A node kept in a shared field and a cut that does not cut were caught as they were.

The pointer checks failed on the build machine, the only Windows this has run on, for three reasons.
Nodify documents a Tuple for a completed connection and passes a ValueTuple, so the handler did
nothing. The window was wider than that screen and stood partly beside it, where the pointer cannot
go. And by default the first click moves the view to the first node, by 159 pixels there, which only
showed once the window fitted.

Found in Core and left as it is: MessageHeader is an inline array, and the runtime refuses to
compare or to hash one. Equals and GetHashCode throw, and so does a record that has a header in it.
Nothing in the packages does either. It wants equality of its own, which is an addition to the
public API and the owner's to decide.

## 178. A header can be compared

feat - `9856e95`

MessageHeader is an inline array, and the runtime refuses to compare or to hash one: Equals and
GetHashCode threw NotSupportedException. So did a dictionary with a header as its key, and a record
that has a header in it, where nothing in the source says that a hash is wanted. Nothing in the
packages did either, and no test asked. Chapter 177 met it in the first trace it kept and left it
to the owner, who agreed to the addition.

It is IEquatable now, with == and !=. Two headers are equal when their ten bytes are, the bit above
the device id included. That is a question about the header. Whether two frames belong to one
transaction is asked of the system bytes, the cable and the direction, and the remarks say so.

Four controls, each caught by a test that changes one byte at a time or by the plain comparison:
nine bytes compared, two bytes left out of the hash, != that says what == says, and the runtime's
own Equals back.

The table of MessageHeader in Core's API-REFERENCE.md was wrong beside it, and is put right. The
properties are init and not set, the W bit and the stream leave each other alone in either order,
and the text of a header is S6F11 W [0x00000001].

## 179. The design of SecsGemStudio

docs - `2dbdf05`

The document that phase 0 was agreed on, with what phase 0 found, as
apps/SecsGemStudio/DESIGN.md. It is in Vietnamese, because that is what it was written and agreed
in; the README beside it is in English and says how to build and what there is.

It has the layers and which project may see which, the data of a project and its files, the scene
with its camera and its budget, the kinds of node, what an agent may do and what it may not, the
risks, and the plan in phases with what each has to show. The owner's five answers are at its end.
Phase 1 is agreed.

The rules for documentation have a fourth reader now: somebody who changes an application.

## 180. A project of SecsGemStudio

feat - `b079ec0`

Phase 1 of the application: a project can be made, changed, taken back, saved and opened again.
Nothing runs a scenario yet and nothing shows one.

The project is a tree of records that never change. A change makes another tree that shares what
stayed the same, so taking a step back is exact, a run can keep the project it began with, and any
thread may read it.

There is one way to change it, for the window and for an agent. A batch is made as a whole or not at
all, and is one step to take back. A batch can say which revision it was made for, and is refused
when the project moved on. The design kept the revision in the project; it belongs to the session
now and is not saved. In the file it would have changed with every node that was moved, and two
people would have met in it each time.

What is refused is what would leave the project pointing at nothing. What only cannot run yet, a
machine with two links or a wait with no way out, is for the validator, because somebody in the
middle of the work passes through it. It knows 26 things that can be wrong, and a test fails when
one of them has no case.

45 kinds of node say their ports and their fields. How they run is the engine's, which is phase 2.
The nodes that make a link fail come with the customers' profiles.

A project is a folder of text files, one for each machine, scenario and message. A file is written
only when what it says has changed; other line ends are no change, and what somebody laid out by
hand stays as it is. What somebody else changed since it was read is not written over unasked. A
name that nobody knows is refused, with the line, because the next save would lose it.

310 tests, and a table of which project may refer to which, where a project without a row fails. 43
controls broke one rule each. One was not noticed: nothing had asked whether other line ends after
opening count as somebody's change, and a test does now. Reading the design again found a warning
too many: a trace has a field in seconds as a wait has, and was taken for one.

## 181. Changes to a project that nobody would think of

fix - `000c278`

The tests of chapter 180 change a project the way their author thought of. This one makes three
hundred changes at random, sixteen times over, mostly about what is there and now and then about
what is not. Whatever is accepted has to be saved, read again as the same, and taken back to exactly
what it was, and leaves no edge that could not be drawn. The number of a case is its seed, so one
that fails fails again.

The first run of it, before it was a test, found a message that did not come back as it was saved.
It began with the mark that some editors put in front of a text. The reader takes that mark off, as
it should, and the message kept it. It belongs to the file it was copied from, so a message does not
take it any more. Three million changes later nothing else had come up.

The owner has settled what was open in the design. When an office machine does not reach 60 frames a
second, the messages are drawn by a flat layer over the scene, and the scene stays a Viewport3D.

## 182. An SML message on one line keeps its body

fix - `ac030bd`

The reader took the first line of a message for its header, whole. Of `S6F11 W <L <U4 101>> .` it
read the stream, the function and the W, and dropped the body without a word. With a quoted text in
the body it failed instead, and complained about the header. And a full stop at the end of a header
line did not end the message: of `S1F1 W .` and `S1F3 W .` on two lines, the second was taken for
the body of the first and was never seen. People write short messages that way, and logs are full
of them.

The header now ends at the first `<`, or at a full stop that has nothing or a space after it,
wherever that is. Both count only behind a stream and a function, so that a message name with a
full stop in it, or a comment that says `<all>`, is still what it was. The reader that takes one
message after another out of a file uses the same rule. A W in the body does not ask for a reply
any more.

Found by the test of a node in SecsGemStudio, where somebody types an answer on one line. All 446
tests of the formats pass on the three frameworks, and each part of the rule was broken once to see
its test fail.

## 183. SecsGemStudio runs a scenario

feat - `ff5d2f9`

Phase 2, still without a window. A scenario goes through its graph, and what its nodes do is done
by the hosts and machines of these packages, over a cable that exists in memory.

The engine knows no SECS. It follows the ways through the graph, each with what its own nodes put
out, and has a clock that stands still, goes one node at a time, or runs up to twenty times as
fast. Every timer of the protocol goes by that clock. The nodes that make a host or a machine talk
come from a kit, and the protocol is one of them. It cannot see the window or the project's files,
and a test holds that it stays so.

A wait looks back to the last thing its own way asked. A machine may send its event before the host
has read the answer to its command, and a wait that only looks forward would miss it now and then.
An event is taken once on each way. A port that means trouble and leads nowhere fails the run and
says so, because somebody forgot to draw it. A port that means nothing special just ends its way.

The trace is taken at the cable. Every frame has its link, its direction, the node that sent it and
the frame it answers. A run says how it ended with a code and its arguments, and the sentence is
for the window to make, in its language.

The sample "Lot Start" runs in all four of its ways: the machine starts the lot, refuses it, says
nothing until the time is up, or raises an alarm. All forty-five kinds of node run. A link that
leads out of Studio is refused until phase 6.

Now and then a frame arrived early on a link with a delay: its time began after the trace had shown
it, and a test that saw it there moved the clock first. Its time now begins before anybody can see
it. Fifty-six rules were broken one at a time. Eleven of them no test noticed at first, and nine
have one now. The two that are left only save the clock a needless call.

## 184. SecsGemStudio has a window

feat - `93e5b25`

Phase 3. A scenario is drawn on a canvas, run, and read as a trace, in English or in Vietnamese,
and the language can be changed while it runs.

Everything that is on the screen is in a project that knows no WPF: what the canvas shows, what a
field takes, which line of the trace belongs to which step, and all texts. The design did not have
it. It is there because a view model in a WPF project can be tested on Windows only, and these
tests run anywhere. The two projects of WPF have the pictures, and what only WPF knows: a drag, a
key, the place that is in sight.

A field offers what the machine has: its commands and their parameters, its events, its variables.
What does not fit is said at the field, and a line that does not go where it is held says why before
it is let go. Every change can be taken back, a drag of twenty steps too, and the button says what
it would be. The messages of the standards come with an example of each that can be sent as it is.

Studio can look at itself. With `--self-check` it opens the sample, runs it, keeps a picture of each
page and ends with 0 when the scenario passed and its log has no error. The workflow does that on
Windows in both languages. It found what no test could: a frame around some steps was bound the
wrong way round, and the exception ended in the log while half of the window stayed empty. On the
way out it found that WPF disposes its container at once, which two services did not allow, so
that every run of Studio would have ended with an error that nobody saw.

A list of the project compares by what is in it, and `==` still asked whether it was the same list.
A table took what somebody had just typed for a change from elsewhere, and made the row anew under
the keyboard. The operator now says what `Equals` says.

The end of a run was shown by asking the run whether it is over, and now and then it had not said so
yet when its last line came. The window then said "Running" for good. It goes by the line now.

56 tests of what is on the screen, 552 in all. 26 rules were broken one at a time. Three were not
noticed, and each of them has a test now.

## 185. SecsGemStudio shows the factory from above

feat - `b318492`

Phase 4. Over the scenario is now the factory: the host and its machines from above, a lamp on each that
says how it is, and every message going along its link.

What is seen is a replay of the trace and never the run itself. A message takes 600 ms, however fast it was.
An answer goes when its question has arrived, and a lamp changes when the message before it is there, so
what is seen is always in the order in which it happened. Where some wait they hurry, up to three times as fast.
Where more than forty do, they become one with a number on it.

Where everything is, what is on its way and what the camera sees is in Presentation, without WPF, and has its
tests there. Presentation.TopDown only draws it: one Viewport3D without a hit test, shapes and paints that are
shared and frozen, places for messages that are used again, and pictures only while something moves. The names
are texts over it, put there by the projection that phase 0 compared with WPF's.

Each link has a lane of its own. Fifty of them do not lie on each other, do not cross, and go through no
machine. Pointing at a message selects its line in the trace and the step that sent it, and the other way round.
A machine is moved with the mouse, as one step that can be taken back, or all are put in rows. A new machine
stands where nobody is; before, the second one would have been put into the first.

`--measure` runs a factory with fifty machines on the real engine and writes down how many pictures a second
this computer draws. It replaces the trial of phase 0 for the number that is still open, and it found two things
that no test had. Where only a few messages can be drawn, the first links had all the room, and the lamps of
the others stood still: now who has waited longest is first. And links to the rows in the middle lay on each
other. Without any graphics card, on four processors, it draws about 50 pictures a second.

Not as designed: the lamp of a machine that is connected and has not said hello is steady and does not blink,
because a lamp that blinks has the window drawing for good. And a run cannot be kept in a file yet.

22 rules were broken one at a time in a copy, and each was noticed.

## 186. SecsGemStudio lets an agent in

feat - `247e453`

Phase 5. Studio is an MCP server for as long as it is open: on a named pipe that only the same user of the same
computer can open, with a small bridge program that Claude Code starts. Eleven tools read the project, look up
the kinds of steps and the messages, change the project, run a scenario and read its trace.

An agent changes a project as the window does, through the same bus. A batch is all or nothing and one step to
take back, with the name of the agent on it. It can be tried first, and one that was written for an older
revision is refused, so that nobody's work is overwritten. The steps it touched are lit for four seconds. It is
not asked where things stand, because it does not see the canvas: what is new finds a place, and what is there
keeps its own.

What it may do is a person's to say, on a page of the window: nothing, read, or change and run. The page also
lists what each agent asked for, what was refused as well. A link that leaves Studio cannot be made by a tool
at all, and a run that a person started is theirs to stop.

The tools are written by hand and not made from methods. The SDK tells an agent only that something failed when
an argument does not fit, and an agent that is not told why tries the same again. Here each tool takes a
record, says what it takes from that same record, and answers with what was wrong. A name that means nothing is
refused, where leaving it out would let the agent think that it was heard. The records are those of the project
files, compiled into both, so that what is read can be written back and changes nothing.

A test plays the agent. From an empty project it builds "Lot Start" with nothing but tools and JSON, is told
about an edge that leads nowhere, puts it right, runs, reads in the trace where the lot number stands, corrects
the path and passes. The Windows bridge was also driven by hand into an open window.

Not done: no model has used the tools yet, and there is no chat inside the window.

19 rules were broken one at a time in a copy, and each was noticed.

## 187. SecsGemStudio says what an agent only tried

fix - `9d6c136`

An agent tries a batch of changes before it makes them, under the same label. On the page that lists what the
agents did, the two looked the same: two changes, where there had been one. Now a trial says that it was one, in
both languages, and one that was refused still says so as well.

It was found by driving the bridge by hand and looking at the page, and by no test. Two tests hold it now.

## 188. SecsGemStudio knows what is different for a customer

feat - `93cd2b3`

A factory runs the same scenario for several customers, and each of them has something of their own: the end of
a process is event 1001 for one and 30021 for the other, one waits 120 seconds for an answer, one wants the name
of the operator with each command. A project now has customers. Each is a layer of what is different, in a file
of its own that holds nothing else, and no copy: a scenario that is made better is better for all of them.

For everything that reads it, the project of a customer is an ordinary project. The validator, the engine and
the tools of the agent take it as they take any other, and none of them learned what a customer is. A number
that is different is different wherever the machine is meant: in what the machine has, and in each field of a
step that names an event, a variable, a constant, a report, an alarm or a command. What stands inside SML is the
writer's and stays.

A change can be written against the project of a customer. It is compared with what the customer had, and each
part goes where it belongs: numbers, timers, fields of a step and whether it is passed over stay with the
customer; names, places, edges and what is new are for all. A field that is put back to what all have is no
difference any more. Two things that would get one number are refused, because nobody could say afterwards which
of them the others know.

The rule behind it is that a customer sees exactly what was written. A test makes 300 changes that nobody would
think of for a customer, and the same ones to a copy that knows no customers, and the two have to be the same
each time. It found that a field which is empty for one customer could not be saved.

An agent gives any tool the name of a customer and works as before. There is no tool of its own for differences.
The window does not show customers yet.

One project ran for two customers in one test, over the protocol: with another command name, CEID and VID,
and with one more parameter. 26 rules were broken one at a time in a copy. 24 were noticed at once, and the two
others after their tests had been made to look closer.

## 189. SecsGemStudio makes a link fail on purpose

feat - `fcc7cc9`

Whoever writes the software of a host wants to know what it does when a machine does not answer, answers too
late, sends something that nobody can read, or goes silent in the middle of a message. A real machine does that
once a year and at night. Five kinds of steps do it now when a scenario says so: no reply, a late reply, content
that is spoiled, a message that stops halfway, and a cable that is cut.

A step says what is to happen to which message, how often, and goes on. It happens when that message is sent, on
the wire between the two ends, which are the library as it is and know of nothing. So what comes of it is what
the library makes of it: T3 for an answer that does not come, S9F7 for content that is no SECS-II, T8 for half a
message, and a new connection after T5.

A cable can be cut in two ways. Both ends know at once, as when a switch goes down; or nobody notices, as when a
plug comes loose somewhere between them. Then it takes Linktest or T3 to find out, and if the cable is back in
time nothing is lost, because TCP sends again what did not get through.

The trace has a line for each fault, and a message that was held back or that stopped halfway is not among those
that were sent. An answer that cannot be read is no yes: the step goes on at "refused", and says why.

The chapter before had a defect, and its own test found it as soon as it met other nodes. Where two numbers of a
customer change places and one of the two things is gone, adding a third went round in a circle for ever. The
test was then run 2,000 times over with 300 changes each. That showed one more: a machine that becomes a host
taught its customers numbers of things that it does not have any more.

20 rules were broken one at a time in a copy. Two of them needed a closer look by their tests, and one turned out
to be no rule at all and is gone.

## 190. Closing a TCP connection sends what was written to it first

fix - `de9f8a9`

Whoever posted a message and closed the connection right after lost it, 9 times in 10: 446 of 500 on the
loopback address with a message of 50 bytes, 500 of 500 with one of 60,000, of which 4 arrived in part. The
sender was told nothing. For PostAsync a message has been sent when it is in the pipe, and closing cancelled the
loop that carries it from there to the socket.

Closing now tells the send loop to take what is there, send it and end, and waits for that. It does not complete
the writer, because somebody may be writing at this moment, and what they get has to stay a SecsException. A
peer that takes nothing more is given T8, by the clock of the connection, for which TcpSecsTransport has a
second constructor with a TimeProvider. After that the rest is dropped, as before.

SecsGemStudio found it. A scenario there says goodbye with a Separate.req and hangs up, and over TCP nobody
would have heard it.

Five rules were broken one at a time in a copy, and each was noticed.

## 191. SecsGemStudio reaches a real machine over TCP

feat - `7101448`

A link over TCP was refused until now. It works, with a machine of somebody else at the other end, or an MES, or
with both ends in Studio. A host of Studio selects the link to the sample machine of these libraries, answers its
S1F13, defines a report, starts a lot and waits for its end. That was one of the two things phase 6 is to reach.

What is outside is not made. A session has one end or two, and what the outside one sends is written down when it
arrives, cut into frames by their length, before the library can have all of it. So the trace is as complete as
it is inside: which question an answer belongs to, and what is in it. What Studio sends goes over the same wire
as inside, so a fault strikes there as well, and a cable to a real machine can be cut on purpose.

A step that somebody outside would have to do is an error when it is drawn, SGS2015. A run that leaves Studio has
a real clock: its speed is 1, and it goes on while the scenario is paused, because T3 at the other end does too.
When the run is over the other end gets a Separate.req, and a second caller is refused at once.

An order that goes to a real machine by mistake is an accident. So nothing leaves Studio until a person turns a
switch on. It is off at every start, it is written down nowhere, and turning it off stops what is out there. An
agent has no tool for it, cannot make such a link, and cannot start a scenario that uses one even while the
switch is on: whoever turned it on did so for what they are doing. The window does not have the switch yet.

Some tests of links, of this chapter and the one before, moved the clock while a slow computer was still
connecting, and failed when they ran alone. They wait for what they are about now. Every test of the links was run
by itself as well, six of them at a time.

26 rules were broken one at a time in a copy. Three went unnoticed at first, and their tests look closer now.

## 192. A call that nobody answers is not one that nobody made

fix - `2fa88c6`

The chapter before passed on Linux and failed on Windows, in two tests that are about one difference: at a port
where nobody listens, Linux refuses a call at once and Windows after two seconds.

One of them showed something that was wrong in the program. When the time to connect was over and the call was
still out, the trace said "nobody came", which is what is true for an end that waits. It says "nobody answered"
now for one that calls. That is what somebody sees whose machine is behind a firewall, which refuses nothing and is
only silent, and it sends them to the address and not to the other end's settings.

The other test tried a call twenty times to see that it is refused, and that took forty seconds there. Once is
enough, because it waits now until the port is open, or until the connection that closes it is there.

## 193. SecsGemStudio goes into one file, and runs without its window

feat - `b8f07d9`

A project is a folder, which is right for working in and wrong for giving away. A package (.sgspkg) is the same
files in one zip. It has the project as whoever gets it has it: for a customer it is their numbers and values,
and no customer is in it any more, not even by name. The same project is the same bytes, whenever it is written,
so that two packages can be compared.

What comes from somebody else is read with care. Only the files that a project has are looked at, into memory and
never to the disk, so that no name in a package can lead out of a folder. There is a most for how large it may
become and for how many files it may have, and a file that is there twice is refused.

The Bridge runs scenarios for a build server: `run <folder or package>`, one scenario or all, for one customer or
for each of them. It ends with 0 if none failed, with 1 if one did and with 2 if nothing could be run, and writes
a report as JUnit does, with the trace and the messages in SML for whatever failed. A scenario that another one
calls is not run by itself. One that leads outside is left out and said to be, and fails when somebody asks for
it by name: a build server never sends a command to a real machine, and an architecture test holds the Bridge
to that.

A test that had passed since chapter 191 failed when it was run often. The machine of the samples keeps on its
disk what it could not report when it was stopped, and on a build server the disk is new each time. It is the
machine that is right: with a spool that is not empty no event comes before a host has asked for the old ones. So the
test throws that away before it starts the machine.

17 rules of the program without a window and 10 of the package were broken in a copy, and a test noticed each. Two
of the 17 were noticed at first by nothing but the test with the machine of the samples, which fails when three
copies want the same port. There are stricter tests for those two now.

## 194. SecsGemStudio shows customers, packages and real machines

feat - `4c54bbb`

Phase 6 had everything but a window. Now a list on the bar says as which customer the project is shown, and all of
the window follows it: the canvas, the inspector, the floor, what is wrong, and the run. What is changed goes to the
customer or to all, each part where it belongs, and a line above says so for as long as it is like that. What is
theirs has a mark, and a page has all of it in a table with what everybody else has beside it. The sample has two
customers, and its scenario passes for both.

The way out to a real machine was a yes to everything. Now it is a yes to places. Whoever turns the switch on reads
every address that would be reached, and another address, which an agent may have written there a minute later, is a
new question. So is another project, and so is the same project opened again, because a folder can be a copy.

A package leaves Studio only when a person has said where to. An agent can ask for one: the dialog names the agent,
there is one question at a time, and the agent is told whether it was written.

What goes wrong on purpose is seen on the floor. Before, a test of T3 was a picture in which nothing happened.

42 rules were broken in a copy. A test noticed 37, and 5 have stricter tests now. The window was tried at 1440 and at
1024 points, where the table of a customer had no room at all: the sentence beside a button had taken it.

## 195. A link that closes under a handler is no error of the handler

fix - `ff7fb5c`

SecsGemStudio's own check failed now and then: its log had an error, and nothing was wrong. One of
its samples cuts the cable while a lot is worked on. The host had just taken an S6F11 and wanted to
answer it, and the log said that its handler threw.

So it does with every link that drops while reports come in, which is when links drop. Whoever reads
that log looks for a mistake in a handler that has none. It is a warning now, and it says that the
link closed. It no longer says either that the peer will wait out T3, because there is no peer. What
a handler throws on a link that is there is an error as before.

Three things say that a link is over, and any of them can be the first: the session is no longer the
current one, it was cancelled, or a send finds that nobody reads what it wrote. The third was known
only to that send, and now it is known to whoever asks.

A test of the events of a machine failed once on the way, and it was the test. It listened while the
event of the control state was still coming. With that event made late in a copy, the old test fails
and the new one does not.

## 196. SecsGemStudio teaches itself, with three samples and a guide for each

feat - `e151e69`

Whoever opened Studio saw one sample and had to know what to do with it. Now there are three. A lot
on one machine, a lot through two of them with an alarm in the middle, and what happens when the
line fails: nothing answers, a message is spoiled, the cable is cut. A guide goes with each. It says
what to do, shows where, and notices by itself that it was done, from the project, the run and what
is selected. It never does the work and never holds anybody up.

A guide is wrong as soon as the window changes, and nobody notices. So the tests do what each one
says, word for word and in both languages, and a word in bold has to be a word of the window. The
first time they did, the guide asked for a T3 of 3 seconds, which Studio refuses because T6 is
longer.

The owner found the questions of Studio ugly, and they were: message boxes of Windows, with buttons
in the language of Windows. They are Studio's own now. A button says what it does, the red one is
never what Enter gives, and Esc changes nothing. A sample that nobody has changed no longer asks to
be saved.

22 rules were broken in a copy. A test noticed 17, and 5 have stricter tests now. The window was
tried at 1440 and at 1024 points. The check of Studio runs all three samples.

## 197. SecsGemStudio has an installer, and a .zip for where nothing may be installed

feat - `538c806`

To try Studio somebody needed the .NET SDK and this repository. Now one script makes an installer in
English and Vietnamese and a .zip with the same program. .NET is in both. The installer needs no
administrator, Studio speaks the language that was chosen in it, and a double click on a package
opens it. Removing takes the program and its logs, and leaves the projects and what somebody has
set.

A newer Studio is installed over one that is open, and that found a defect. When Windows tells a
program to end, WPF closes the window without waiting for an answer, and what was not saved was
gone, at every shutdown as well. Studio says no now, asks, and closes by itself if it may. Tried
with the message that Windows sends: the old one ended, the new one asked.

The bridge said of a name that is written wrong that a file is missing in the project. It says that
nothing is there.

Every push makes both on Windows, installs, uses and removes them, and keeps them for two weeks.
What Studio brings from others is in a list with the licenses, and the script stops when a package
is not in it. Neither file is signed, so Windows warns of them, and nothing is published: a release
of this repository pushes the NuGet packages.

Changes under `src/` build and test Studio as well from now on. Nine rules were broken in a copy,
and a test noticed each.

## 198. SecsGemStudio has a manual in English and Vietnamese, and F1 opens it

feat - `375028a`

Whoever got Studio had the guides of its samples and nobody to ask after them. There is a manual
now, thirteen pages in each language: installing, the first ten minutes, the window and its keys, a
scenario drawn from nothing, what a machine has, a link that fails, customers, real machines, a
build server, an AI agent, every code and the words of SECS/GEM. A code in the list of issues opens
what it means and what to do about it.

The texts are Markdown in docs/, and the build of Studio makes pages of them that lie beside the
program. They have no script and need no network, because a computer in a factory often has none.
Where nothing can show a page, Studio says where the pages are.

A manual that is wrong is worse than none, so tests hold it against Studio. One does what the page
about drawing says, until the scenario passes and until it fails as the page says. The others
compare the messages, the keys, the codes, the options of the bridge and every bold word with what
there is, and one language with the other. That found two samples under names that they do not have,
in the README too. Reading it beside the code found a switch that is only there when it is needed,
which the page did not say.

The self-check draws the pictures of the manual as well, on a screen as large as one in an office.
They come from the next run on Windows.

Fourteen rules were broken in a copy, and a test noticed each.

## 199. A skill for the agent that works in SecsGemStudio

feat - `5653f94`

An agent finds its way in Studio with the tools alone, but the tools cannot say what a good scenario
is. The skill `secsgem-studio` does: from an empty project to a lot that passes, an alarm in the
middle of it, an answer that is lost, a customer with other numbers, where a failure mostly comes
from, and what only the user can do.

An agent follows a skill as surely when it is wrong. So every block in it is what goes to a tool,
and together they are one session: a test sends them to a Studio in their order and compares what
comes back. Each row of the table "what you see, what it mostly is" that is about a message is made
to happen as well. That found three sentences that sounded right and were not:

- A command that nobody listens for is not refused. The machine takes it with HCACK 0, and nothing
  comes of it.
- A body that is not as the message has to be gets an HCACK and no S9F7. S9F7 is for one that nobody
  can read.
- A machine of Studio begins on-line, so S2F0 does not come from a request that is missing.

The skill goes with Studio, in a folder beside the program, and is therefore of the same day as the
tools. The page "AI agent" has a second command, which copies it to where Claude Code looks. Studio
does not put it there by itself: every agent of the user reads that folder.

All blocks were also sent through the bridge to the window itself, under Wine. No model has used the
skill yet. Five requests with what a right answer to each contains are in `.claude/evals`.

The pictures of the last run on Windows showed that a heading in the tables of a machine was cut
off, "Numbe". A column is now as wide as its heading at least.

Twelve rules were broken in a copy, and a test noticed each but one: how a run ended, as the trace
has it for an agent. There is a test for that now, and it was broken again.

## 200. The manual of SecsGemStudio has its pictures

docs - `382b4ce`

Five in each language: the window, a run that has just passed, the page of a machine, the floor
after a message was kept back, and what is different for a customer. They are of Studio on Windows,
from the self-check of the run before, and the README says how to take them again.

With pictures in it the manual showed two things that it had hidden without them. What a picture
says of itself, for whoever does not see it, stood above it as the text of a link. And with 256
colours chosen by how often each is used, the red of an alarm in the legend was orange. They are
chosen now by how far they are from each other.

A test holds that every picture is shown, opens in its full size and says what is on it. Three
breaks in a copy were noticed.

## 201. SecsGemStudio has a logo of its own

feat - `fbf3a92`

The program and its installer had the logo of the libraries, on a dark square. It said nothing of
Studio, and at 16 pixels it was two grey lines.

The new one is what Studio shows: a cable from the host to a machine, in the shape of an S, with a
message on its way in the middle. It is blue like the libraries' logo, and the message is yellow so
that it is found at once.

An icon that is only made smaller is not readable. So there are three drawings: one from 48 pixels
up, one for 32, 24 and 20 in which the two ends have no hole, and one for 16 that is the S and the
message. Each was looked at in its real size, on light and on dark.

The installer has it on its side and in its corner, twice as large as Inno Setup asks for, so that
it stays sharp on a screen that enlarges. The drawings are in the repository beside what is made of
them.

## 202. SecsGemStudio is packaged as every application of Barbatos is

feat - `8c5c9bc`

Studio had an Inno Setup script of its own. `barbatos-pack`, the packaging engine of Barbatos Labs,
makes the installer now, from a file that says what Studio is:
`packaging/Barbatos.SecsGemStudio.json`. The engine has learned for it what the script could do:
open a package on a double click, tell Studio the language that was chosen, install for one user or
for all, refuse an older Windows, and take the logs along when Studio goes. Everything that makes a
package is in one folder, `packaging`.

What is different for whoever installs it:

- Studio is under "Barbatos Labs", in the start menu and on the disk.
- The settings are in a folder with the identity of Studio and not with its name. A renamed Studio
  finds them again, and another program with the same name does not.
- An installer that finds a Studio asks whether to install over it or to remove it.

The engine is in a private feed. This repository is public, so the build does without it: whoever
has no token gets the .zip, made as the engine would make it, and a line that says what is missing.
CI is in the same position until the secret is there. `check.ps1` then looks at the .zip alone.

Whose work is in Studio went into the package by a script. Now publishing it puts the notices there,
whoever publishes it.

Tried under Wine, with the engine fetched from a feed as in CI: installed in Vietnamese, over that
in English and back, run, checked by itself, removed with its logs gone and its settings there, and
the same for everybody with /ALLUSERS. On Windows it has not been tried.

Tests hold that the file for the engine and Studio say the same: the version, who it is, the kind of
file, the language file, the logs. Thirteen breaks in a copy were noticed.

## 203. SecsGemStudio is laid out as the other applications of Barbatos Labs are

refactor - `17971c9`

Chapter 202 put everything that makes a package into one folder, scripts and tools as well. The other
applications have it in three places, and somebody who knows one of them should find the same here:

- `packaging` has what goes into the installer: the file that says what Studio is, who it is, the
  pictures and the translation. Nothing in it runs.
- `eng` has the two scripts, `Build-Installer.ps1` and `Test-Installer.ps1`.
- `.config` and `nuget.config` are at the top of Studio, with the version of the engine and where it
  comes from. `dotnet tool restore` and `barbatos-pack validate` now work there as they are.

The notices of others' work moved to the top as well: they are for whoever reads the source too.

The private feed was in a file that only the script named, for fear that somebody who builds Studio
would be asked for a token. It is in `nuget.config` now, and nobody is: the engine is the one package
that is mapped to it, and only nuget.org is asked for what is known to be vulnerable. A restore of the
whole solution from nothing sent that feed no request. In return, a computer that is set up for
another application needs no token here: the script uses what the user's own NuGet settings have. A
token in the environment still works, and it is in no file and in no command line.

The first attempt had `nuget.config` beside the scripts. The tool never read it, and asked nuget.org
for a package of that name: NuGet looks beside `.config` and not in the folder that it is called from.

Tried with a feed on this computer that wants a password: the right token, a wrong one, none, and the
user's own settings. The installer it made was installed and removed under Wine. Two tests hold what
belongs where, and noticed five breaks in a copy.

## 204. SecsGemStudio is in the solution of the repository

build - `58353e0`

Somebody who opened `Barbatos.SecsGem.slnx` did not find Studio in it. It had a solution of its own and
the other one did not mention it, so that the packages would not depend on it. That is right for
publishing and wrong for whoever opens the repository. Its projects are in the folder `apps` of the one
solution now, with its profile, its scripts and its documents. Its own solution stays, for whoever wants
Studio alone.

The first attempt kept Studio out of a build in Release, which is how the packages are published. That
is a trap: in an editor that is set to Release, Studio is skipped and nothing says so. It is built like
everything else now, as in the other repositories of Barbatos Labs. What publishes packages should take
the applications out of the solution first. It does not yet, and `HANDOVER.md` says so.

`global.json` is gone. It asked for an SDK from 8.0.0 on and took the newest, which is what `dotnet`
does without it, and it read as if the packages needed that SDK or were for that version. They are for
.NET 8, 9 and 10, and building them needs the SDK of .NET 10 or later. All it did was to pass over
previews. The folder of the workflows in the solution lists all three.

The whole solution was built, packed and tested in Release as CI does it: 28 packages and none of
Studio, and 16,010 tests. A test compares the projects of Studio with those in the solution, and noticed
one that was taken out.

## 205. SecsGemStudio gives an agent its skill over MCP

feat - `e671e6b`

The skill that shows an agent how to work with Studio lay in a folder beside the program, and the page
"AI agent" had a second command that copied it to the user's own skills. That was a step to forget, and
one to do again after every update. A copy that was not renewed described another Studio than the one
that was open.

Studio's MCP server gives it to whoever connects now, by the skills extension of MCP. The files are
inside the assembly that has the tools, so the two cannot be of different days. The page has one command
left. Claude Code takes a skill from a server from version 2.1.331 on. A client that knows nothing of
skills sees a resource, and the instructions of the server say where it is. The folder is still there for
a client that takes skills from a folder only.

A reading of it has a line on the page like everything else an agent asks for. It is given whatever agents
may do, since there is nothing of the project in it.

`ModelContextProtocol.Extensions.Skills` is used at 2.4.1 and not at the newest. It wants exactly the same
version of the MCP packages, `Barbatos.Wpf.Core` brings 2.4.1, and 2.5.0 would bring `Microsoft.Extensions`
11 with it. All of its API is marked as an experiment, and one project knows of it.

The client of the SDK lists the skill, reads each file and holds it against its digest. A client written by
hand did the same through the Bridge, and sent all the examples of the skill to the window under Wine. Five
rules were broken in a copy, and each was noticed. No Claude Code has loaded it yet.

## 206. The installer of SecsGemStudio is made and tried on Windows

docs - `ef81558`

`barbatos-pack` 1.2.0 is released, so the job `setup` has what it waited for. Nothing in Studio changed: the
run of chapter 205 was red for want of that version, and the same commit is green with it.

It makes the installer and the .zip, 53.6 and 75.3 MB, on a Windows Server 2025 that has never seen Studio.
There the installer installs for one user and in Vietnamese, a package is run without a window, and a
double click opens one. It is installed once more over a Studio that is open. After it is removed nothing of
the program is left. The .zip runs as well. Until now all of that had been seen under Wine alone.

It is not signed, and nothing of it is published. `HANDOVER.md` says what is still open.

## 207. Publishing the packages leaves the applications out

ci - `87cdd22`

SecsGemStudio is in the solution of the repository since chapter 204, and the workflow that publishes the
packages restores, builds, tests and packs that solution. Nothing of Studio was packed, and still a fault in
it would have held up a release of the libraries.

The job takes every folder below `/apps/` out of its own copy of the solution before it restores. The file
in the repository stays as it is, and `ci.yml` goes on building and testing both together. The job stops if
a project of an application is left, and also if anything else went with them: the packing takes what it
finds, so a package that is missing from the solution would be missing from the release without a word. A
test says that all of Studio is in such folders, so that this is noticed long before a release.

The step was run word for word in a copy, and with it what comes after it but the signing and the push,
while a source file of Studio did not compile: 28 packages, 15,177 tests and the smoke test passed. With a
folder of Studio elsewhere, and with the packages in a folder below `/apps/`, the step stopped. The workflow
itself has not run on GitHub yet. Started by hand it is the rehearsal, and it needs the key.

## 208. SecsGemStudio has a plan for its second round

docs - `e8ab895`

The owner has used the first Studio on a real Windows and named eight things: panels that cannot be moved,
hardly any quick way to do something, a trace that begins at zero, selections that are hard to see, a delay
that shows no time, a guide that does not point, no way to learn of a new version, and samples that run one
lot and stop.

The code was read for the cause of each before anything was planned. Most are simple: there is no context
menu at all, one place to drag from and one to drop on, and the border of what is selected has the colour of
what is running. One is not. The variables of a scenario are shared by all that runs in it, so two lots at
the same time would write over each other, and a machine that never stops needs another shape than a drawing
that is run once.

Seven phases, 8 to 14, are in `DESIGN.md`, 5.12, each with what it has to reach. The owner agreed to them, to
AvalonDock and ZXing.Net, and to releases of Studio in this repository under tags of their own, `app-v` and
the version. The check for a new version comes before the first of those tags: whoever has a Studio without it
is never told that there is a newer one.

Nothing of the program has changed yet.

## 209. SecsGemStudio shows what is selected, what waits and when something was

feat - `238775c`

The first of the seven phases of the second round. What is under the pointer, what is selected, which
scenario is open and what goes on were hard to tell apart, because the border of a selected step had the
colour of a running one, the list knew only what is selected, and the pointer was an arrow nearly everywhere.
Each of the four has a sign of its own now, and none of them is a colour alone.

A step that waits counts down above its card, and is read from far away too: the badge and the frames grow
as the canvas shrinks. The engine had written the end of every wait into the trace all along. On the floor
the machine at work has a bar. A delay belongs to nobody in a project, so the way is followed back to whoever
acted last: after what a machine does it is the machine's time, and after what the host does it is nobody's.
Lines can be selected and deleted, and those that were just taken have arrows running along them. The canvas
fits itself to a window that changes, until somebody has moved it.

The trace has the time of day, in three ways that a right click chooses between. A run begins at the time on
the wall and has a clock of its own from then on, so the window says "simulated time" when the two are no
longer the same. Each column puts the lines in its order, and a line that arrives later goes where it
belongs. An agent still gets seconds, and `startedAt` with them, so that it can say the same time as the
window does.

The tests found two faults before anybody met them. A line that nobody sent was sorted before all others,
because its key was one blank. And in a run with much to do the arrows on a line never came to rest: each
line that was taken set the timer anew. Twenty-seven rules were broken in a copy. Four of them went
unnoticed at first, and the tests say more since.

Seen under Wine, the hand of a tab was the pointer over everything in the tab: a `TabItem` is asked for the
cursor of its content too. No test sees that, and the design says it for the next one.

## 210. SecsGemStudio keeps the name of a working machine in sight

fix - `8d1fea5`

The pictures that the self-check takes on Windows showed two things of chapter 209 that a smaller font under
Wine had hidden. The bar of a machine at work made its label higher, and the name went under the buttons of
the floor. The bar hangs over the machine now, and the name stays where it is. The small map covered the step
that somebody had just gone to wherever the canvas is low. It is there from 320 pixels on, so in a window as
large as a screen and not in the one that Studio begins with.

The tab of the machine page has the name of the machine that it shows, as the one of the scenario does.

## 211. Time in a test of SecsGemStudio goes on when nobody is at work

test - `aa6c3aa`

A test of the guides failed on Windows, once: a scenario in which the host asks again after an answer that
never came did not pass. The tests let time pass a hundredth of a second after every ten turns through the
thread pool. Ten seconds of it, which is T3 in that sample, were over in 130 ms, so a computer that held up the
one thread that was sending an answer had the timer run out. In a copy, a thread held up for 60 ms changed
nothing, and one held up for 120 ms failed the same assertion every time.

Time goes on now when the thread pool has nothing to do and nothing waits for the window. The same thread may be
held up for a whole second, and with twelve programs on four cores the guides pass eighteen times out of eighteen,
where four out of twenty-four were over their thirty seconds before. On a computer with nothing else to do all
175 tests take 2.7 seconds, as they did. Studio itself is as it was.

## 212. The manual of SecsGemStudio shows what waits

docs - `8b8dc69`

Its pictures are those of the window as it is since chapter 209, taken by the self-check on Windows, and there is
one more in each language: a scenario that runs, with the time that is left at the two steps that wait.

`eng/make-pictures.py` puts them into the manual now. How to reduce them to 256 colours was a sentence in the
README, and done by hand it gave the greys, which are nearly all of a picture, a tint of brown and green. The
colours are still chosen by how far they are from each other, so that the red of an alarm stays red, and are then
moved to the middle of what they stand for: in the picture of the whole window they are off by 0.4 of 255 on
average, and were by 3.

## 213. A scenario of SecsGemStudio has notes, and its frames a colour

feat - `fc67e55`

The first part of phase 9, below the window: what a note is, and what can be done with it. A note has a text, one
of six colours, a place and a size, and may be about a node. Then it goes where that node goes, whoever moves it.
When the node is taken away the note stays, because what somebody wrote may be worth more than the node was. A
frame has a colour now, and can be folded to its title. Nothing of a run knows of either.

The files are of schema 2 for it. A project of schema 1 opens as before and is of schema 2 when it is saved, and
the fixture for each is written by hand and not by the program that is tested with it. An agent has `putNote` and
`removeNote`: Studio puts a new one over its node, or over everything, where it covers nothing.

Sixteen breaks in a copy were noticed. Three of them proved nothing at first: the copy had no folder for the
skill, so every test of the agent's tools failed there with or without a break. The runner now sees the copy pass
before it breaks anything.

## 214. Notes and frames are on the canvas of SecsGemStudio

feat - `02dd55b`

The second part of phase 9: what chapter 213 put in the files can be drawn. N puts a note where the mouse is, and over
a step it is about that step. It is written where it stands, and goes along while the step is being dragged. A frame is
taken by its title or its line with all that is in it, a step that is dropped in it belongs to it, and folded up it is a
card. The card says how many steps are in there, and in a run it says the most urgent of what they do. The samples have
colours for what the host does, what the machine does and what an alarm does, and the first one has a note that says
what to try.

A frame is where its steps are, so one that lost the last of them was nowhere: nobody saw it, and nobody could throw it
away. It goes with that step now, in the domain and not in the window, because an agent can take steps away too.

Nodify moves steps faster if it says where they are only at the end. Then a frame stood still while its steps left it.
That is switched off. With 207 steps the thread of the window takes 4 to 11 ms for each move of the mouse with one step,
20 with a frame and 27 with everything. What a graphics card has to do could not be measured, for there is none.

Thirty-three breaks in a copy were noticed. One was not at first: every note could be told to the project again with
each drag, and then a dropped note was not tied to a step as soon as there were two. The test has a second note now.

## 215. What a list of SecsGemStudio shows can be dragged onto the drawing

feat - `9397e20`

The third part of phase 9. A step, a message of the standards or of the project, a row of a machine's tables, a line of
the trace, a machine, another scenario and a note can be dragged onto the canvas. Where something is let go says what
becomes of it: a new step, one that goes into a line, one that is joined to a port, or a value in a field of the step
that is there. Words beside the pointer say it before, and where there is a choice a menu asks. A step without lines goes
into a line, Ctrl leaves the original and puts a copy, and a line that is drawn finds its port anywhere on a step. The
tables of a machine take rows of each other, and a project is opened by dropping its folder on the window.

A list says only what it holds. What that can become is known in one place, which knows no window, so the tests drop
things without a mouse and a new list needs a single line. A step that goes into a line moves what is behind it, and
what would be covered by that, in one change: one Undo takes all of it back.

A message of the trace knows more than one of the standard: its link, its body, and the event or the command that it was
about. That number is the one on the wire. With a customer who has other numbers the field stays empty, because a wrong
event in a step is worse than none.

Seen only in the real window: the canvas ran away when something merely crossed its edge on the way in, so it waits half
a second now. Ports took what was meant for their step when the drawing was small. A list selected each row that the
pointer passed, and the canvas then flew to the step of that row while somebody was aiming.

Of 37 breaks in a copy six were not noticed at first. Two were rules that something else kept already, and those lines
are gone. For the other four the tests were missing, and one of them would have moved the note of a dragged step twice.

## 216. A run of SecsGemStudio takes something that is done by hand

feat - `09dc9b9`

An event of a machine, an alarm, a command of the host, a cable that is cut: until now each of them had to be drawn before
it could happen. ISimulationRun.DoAsync does it at once, beside what the scenario does and with the variables that it has
at that moment. IRunControl is the one way there for the window and for an agent, whose tool is run_do. The menus on the
machines come with the next chapter.

A deed is written as a node, and only a kind of node that does something by itself can be one. What waits, listens or
leads somewhere means nothing alone. It is looked at as a step would be, and the same things are wrong with it. What goes
wrong while it is done is told to whoever asked, and is not why the scenario failed. The trace has a line of its own for
it, and its messages come from no step, so that nobody who reads it later takes it for a part of the scenario.

A deed can end the run: the event that everybody waited for comes, the scenario passes, and the deed is still waiting for
its answer. That was told as too late at first, which was wrong. It was done, and only what came of it is not known.
The example in the skill found that, because it is sent to a Studio with each test.

An agent does nothing in a run that reaches a real machine, whoever has started it.

Eighteen breaks in a copy. Three were not noticed: one was a line that something else made unnecessary, and is gone, and
two had no test. One of the two was the refusal for a real machine.

## 217. A right click in SecsGemStudio offers what can be done there

feat - `49e715b`

There was a menu on the head of one column, and nowhere else. Now there is one on every step, note, frame, line and port
of the drawing, on scenarios, machines and links, on the floor, on the rows of a machine, on messages, on the trace and on
issues, and in every text box. It selects what it is about, says the key of what has one, and opens by Shift+F10 too. A
drag with the right button still moves the drawing and tilts the floor.

A menu is a list of lines, each with its words and what it does. A class in Presentation/Menus makes it, and the XAML only
says which one. So all of them look alike, and a test chooses a line by its words, without a window.

While a scenario runs, the menus of machines, links and steps have a hand in it: an event, an alarm, a command, a cable
that is cut. What cannot be done now is still there and says why, such as that the machine is outside Studio.

New besides: duplicate and rename for scenarios and machines, a name of its own for a kept message, steps in line or with
as much room between them, a step taken away with the gap closed, all that comes after a step, a machine where the floor
was clicked, and a message copied as SML or JSON.

Duplicating was made in the window at first, of many small edits, and that was wrong. The window may show the project as
one customer has it: their numbers would have become everybody's, and what is different for the others was lost. It is an
edit of the engine now, copyEndpoint and copyScenario for an agent. Each customer finds in the copy what they have in the
first one, and a link over TCP gets the next port that no one has. Another name for a message is one too, renameMessage,
because the steps and the customers that speak of it have to follow. An agent makes no copy of a machine that is reached
from outside Studio, as it makes no such link.

Nodify keeps the right button to itself until it is told that there is a menu. Only a look at the running window showed
that: every test had passed.

Fifty-three breaks in a copy. Four were not noticed at first, and have a test now. One line did nothing, and is gone.

## 218. A run of SecsGemStudio pauses where somebody wants to look

feat - `bd37dd3`

Whoever wanted to see how things are at one step had to press F10 until the run was there. Now F9 puts a breakpoint at the
selected steps, a red dot, and every run pauses before them, each time round a loop. Ctrl+F10 runs to the selected step
once, or starts a run that does. The step has a yellow frame and says that the run is stopped there, the top bar names it,
and the canvas goes along, into another scenario too. When the run is over the canvas comes back to the scenario that was
run, so that the next F5 runs the same one, unless it failed: then it stays where that was.

A run pauses before a node and never in one. Every node goes through one gate, and those that listen do so now too. So
breakpoints, single steps and "run to here" are one rule. Where two ways stand at the gate, a step lets the one go that
came first, and the clock goes on until that node is done. Before it was whichever thread woke up first.

Breakpoints belong to whoever looks for something, and not to the project. No file has them, nobody else gets them, and
there is nothing to undo. A step that is deleted and comes back has its own again.

An agent can do the same: until for run_start, and run_breakpoints, run_pause and run_continue. run_wait comes back as soon
as the run pauses, and says before which nodes. The user sees the dots of an agent and it sees theirs. It pauses and
continues only runs of its own, and sets no breakpoint while a run reaches a real system: to stand still in front of a
real machine is to do something there.

CI was red on Windows for the last chapter, and the fault was in a test. It killed the sample machine as soon as the run
was over, and sometimes that was before the machine had written that it heard so. It waits for that line now.

Fifty-one breaks in a copy. Six were not noticed at first: two lines did nothing and are gone, and tests notice the rest
now.

## 219. Find anything with Ctrl+K, and move, cut and push without a menu

feat - `94406f9`

SecsGemStudio could do more and more things quickly, and nobody could know where. This is the second half
of phase 9e: one field that knows everything, keys for what only the mouse could do, and one move of the
mouse for what took many.

**Ctrl+K opens one field for everything**: a step, a note, a frame, a scenario, a machine, an event by its
name or its number, one of the 514 messages, a kind of step to add, a page, a customer, a language, and
whatever can be done now with its key beside it. Each source gives a list of what it has (IFindSource), and
the field knows nothing of what is behind it. What is called exactly so comes first, then what begins so,
then its words, its kind and its number ("102 event"), and last what is only said beside its name. Nobody
has to type the marks of Vietnamese letters. The five last things done are at the top while nothing is
typed. What cannot be done is not there, unlike in a menu: whoever has typed its name has no use for a row
that does nothing.

**Ctrl+F looks in the drawing, and F3 goes on.** It finds what the steps hold: a CEID, a value, the name of
a machine. The order is the one in which somebody reads, a frame after the one above it, and from left to
right in each. By place alone, a step of the third row came before the second one of the first.

**Keys**: the arrows move what is selected, with Shift five times as far; with Ctrl they go to the step
beside it, where the same row counts twice; Ctrl+Tab goes to the next scenario; ? shows all of them on one
sheet with what the mouse does. The sheet, the field and a test read one list (StudioKeys). The test holds it
against the code of the window and the drawing and against the manual in both languages, so no key can work
without anybody being told, and none can be written down that does nothing.

**Alt and a drag cut every line on the way, Shift and a drag push everything beyond aside.** Each is one
change and one Undo, and so is an arrow that is held down: the drawing moves at once, and the project hears
of it when the key comes up or the keyboard goes elsewhere. A frame that is folded up is pushed as a whole or
not at all, because nobody sees which of its steps are beyond the line.

**Find it in the trace** is in the menu of a step: only its lines are left, and the ones about steps are
turned on if it sends nothing.

CI was red on Ubuntu for the chapter before: a test wanted to read exactly "Paused" where the window says
since then where the run stands. It was the test, and Windows had only been slower.

Tests: 21 new ones. Sixty rules were broken one at a time in a copy. Seven were not noticed at first, and tests notice
them now. Seen under Wine:
the field, the sheet, the search in the drawing, the arrows, three lines cut at once and one Undo, and a
frame that grows while what is in it is pushed.

## 220. A lot in SecsGemStudio is drawn by dragging alone, which ends phase 9

feat - `c9cc1db`

Phase 9 was to be done when somebody can draw "Lot Start" without choosing in a field or joining a line. A
test does that now, in both languages: a new project, one machine, and then the link, two messages, a variable,
two events and two commands, each let go on the step before it. The lot passes, and the host has heard which one
it was. How long a delay is and why a scenario fails are all that is left to write.

Two things were missing, and nobody had noticed before the test was written:

**A link can be dragged.** Nearly every scenario begins with Connect, and nothing in any list became it. A link
becomes Connect, and also Disconnect, Linktest, Deselect or a cable that is cut, each about the machine at its
end. Its menu has "Connect it in" the scenario that is shown.

**An event is linked to the reports that are about it.** Dragged into "Link event reports" it had none, and an
event without a report says that something has happened and not to which lot. Now it takes the reports that the
scenario defines for that machine with a variable of that event.

The manual tells the same way, eight drags from an empty project. Its pictures are new: taken on Windows by the
run of CI for the chapter before.

Eight rules were broken one at a time in a copy. One was not noticed, because the sample has a single machine and
Studio fills that in by itself; the test has a second one now. Seen under Wine: the link dragged onto Start, and
what it can become.

## 221. A test of the data sets waits for what is said after the answer

test - `f959d66`

CI of `main` was red on Linux after chapter 220, in a test that has nothing to do with it: "it can be read a
piece at a time and gone on with" found that nothing had been closed yet.

The library is right. `DataSetPeer` answers a close and raises `Closed` afterwards, because that event is the
place to delete a file that somebody has just collected, and an answer that failed would then be about a file
that is gone. The one who asked has the answer a moment before the event, and three tests looked in that moment.
They wait for the event now, as two others already did.

Seen in a copy whose event comes 60 ms late: six cases of the old tests fail, among them the one from CI, and
none of the new.

## 222. The panels of SecsGemStudio are where somebody wants them

feat - `d761d4f`

The window was a fixed grid: nothing in it could be moved, and nothing closed. Now each of its twelve panels has a
name to take it by. It goes beside another, shares a place with it, or gets a window of its own for a second
screen, and those at the sides can leave only their names at the edge. The new menu **View** opens what is closed,
has three layouts that are ready, keeps those that somebody makes, and goes back to the default. When Studio is
closed and opened again, all of it is where it was.

**A layout is data of Studio and no file of AvalonDock.** `Arrangement` is a small tree in `Presentation`, which
knows no WPF, so its tests run anywhere. `Presentation.Docking` is new. It makes AvalonDock's tree out of that one
and reads it back, and is the only project that knows AvalonDock. What was written is mended before it is used: a
panel that is there twice or not at all, a window with nothing in it, sizes that make no sense. A file that cannot
be read is the default layout and no error, and a panel of a later version has a place beside its neighbour.
A closed panel keeps its place, also over a restart.

**A panel's window is still Studio.** Its keys work there, a step can be dragged out of it onto the drawing, a
project can be dropped on it, and it goes when the main window goes.

Three things had to be put right around AvalonDock: what is on top of a column at the left went to the top edge and
not to the left one, a window that was torn off could reach over the edge of the screen, and the windows of panels
stayed for two seconds after Studio was gone.

**A fault of chapter 209 was found on the way.** Opened again with a panel in a window of its own, the drawing had no
lines. The small map in the corner made the ports of every step as well, and those said that they are at the
corner of the canvas, after the real ones had said where they are. The order in which WPF loads things had hidden
that. The map draws only colours now.

The self-check goes through all three layouts and through tearing off, closing, opening, putting back and
tucking away. After each it writes the layout, reads it, compares, and asks whether every line knows where it ends.

Twenty-nine rules were broken one at a time in a copy. One was not noticed, the name that is proposed for a layout
when that name is taken, and a test has it now. With the old map the self-check ends with an error: twelve steps
do not know where their lines end.

Seen under Wine: every kind of drop, the menus, a layout kept under a name, a run started from the
trace's own window, and Studio opened again with that window.

## 223. The manual of SecsGemStudio shows panels that were moved, which ends phase 10

docs - `5d4a822`

The pictures of the manual are new, taken on Windows by the run of CI for the chapter before: all of them have the
heads of the panels and the menu **View**. One was added, the layout **Watch production** with the lists on the left
tucked away.

Phase 10 was to be done when Studio is closed and opened again with the same layout. On Windows the self-check
does the same with each of the three layouts and with a panel in a window of its own, in both languages, and every
line of the drawing knows where it ends.

## 224. SecsGemStudio finds a newer version of itself, shows what is new and installs it

feat - `00b285e`

Whoever has Studio had no way to learn of another one, and whoever published one would have pushed the NuGet
packages with it. Both have to be settled before the first tag: a Studio without this is never told of anything.

- **A green dot beside the version** at the top right says that there is a newer one. A click shows all of them: the
  list on the left, what is new on the right, in the language of the reader, as a text that can be copied. Nothing
  opens by itself and nothing asks.
- **It asks GitHub once a day at the most**, can be told not to, and says nothing of the user, the project or the
  Studio. Without a network it is quiet and tries again in an hour. Whoever asks is told why there is no answer.
- **The button fetches, compares, installs and opens again.** A file is taken only from the releases of this
  repository, has to have the size and the SHA-256 that GitHub names, and is compared once more, while nobody can
  change it, before it is started. What is not saved is asked about first. Windows closes Studio for the installer
  and opens it again with the project.
- **A Studio from the .zip** has no installer that it came from, so its button opens the page.

`Updates` is a project of its own and the only one that asks anybody outside for anything. The notes of a version are
`release-notes/<version>.md` in both languages, and a test compares the two.

In the repository a release with the tag `app-v0.1.0` starts `secsgemstudio-release.yml`, which makes the installer,
tries it, tries an update, and puts the files on that release. The workflow that pushes the packages runs for tags
that begin with `v` only. It would have stopped at its first check before, and red is no way to say "not mine".

`Test-Update.ps1` is the acceptance of this phase, and CI runs it on a Windows that has never seen Studio: GitHub is a
program on that computer, and everything between the two buttons and the Studio that opens again is what somebody has.

Of 42 rules that were broken in a copy 40 were noticed at once. The two that were not have a test now: the limit on a
download that never ends, and the notes after the language was changed on a day that both languages write alike.

## 225. The update of SecsGemStudio is tried on Windows from the button to the Studio that opens again

fix - `55f4dd1`

The first run on Windows says that it works. Studio said by itself that there was a newer one, fetched and compared it,
was closed by the installer after 14 seconds, and opened again with its project. Restart Manager asks for a minute of
running before it opens a program again after a crash, and an installer that closes one is no crash.

What was red was beside it:

- `Test-Update.ps1` ended with an error while it put its own little GitHub away. What that was asked is written down
  before each answer now, because nothing of a question is left afterwards.
- Two tests had a date as Linux writes it for Vietnam. Windows writes 15/01/2027. They ask the culture now, as the
  window does.

## 226. The manual of SecsGemStudio shows where a newer version is, which ends phase 11

docs - `0e4ba7a`

The pictures of the manual are from the run on Windows, as before. There is one more: the list of versions, with what
is new in the newest one. The others show the version at the top right of the window.

On Windows the whole way was gone by a script: the first version is installed, opens a project and says by itself that
there is a newer one. It fetches that, is closed by the installer after sixteen seconds and opens again with the
project. Nothing is left once it is uninstalled.

- A canvas that is narrow had letters of its hint left over at its edges. The hint has a second line now.

## 227. SecsGemStudio runs a line that makes lot after lot

feat - `07a84aa`

Until now Run played one scenario once, with one lot. A machine in a factory is never done. A project can say now
what it makes, and then a run is a shift and not a message sequence.

**What is made is data of the project.** A product has the pattern of its lots' numbers, the pattern of the code on
each unit, how many there are in a lot, and a route: steps, each with the machines that can do it, the scenario
that is played with each lot, the one that makes a machine ready, a recipe, how long it takes, how many go bad, and
the reels or the wire that is used up. The plan says how often a lot is let in, how many are in the line at the
most, how many are in a hurry and which chance it is. Each product is a file of its own, all of it can be edited and
undone like the rest of a project, and the validator has six new codes for what does not go together.

**The line is played with the same scenarios and the same messages.** `Line` gives each free machine the lot that
has waited longest, the ones in a hurry first, carries it there, plays the scenario of the step with that machine,
and takes what came of it. A lot whose scenario fails is held where it is and the others go on, as in a factory;
somebody releases it and it does the step again. In a field `{lot.id}`, `{unit.code}`, `{step.recipe}` and the like
are filled in for the lot, and a code can be drawn as a QR code or a Data Matrix and read back.

**Days go by in minutes.** A shift in real time helps nobody, so a run goes up to a thousand times as fast. A clock
that only ran faster would let T3 run out while the other end still thinks. This one stops at every timer that is
due, and waits while somebody has something to do: a message on its way, an answer that is asked for, a step that is
at work. Eight hours of a small line took 34 seconds here, with 56,795 lines of trace, 478 lots, and none held. The
trace keeps its last part only, so that a night needs as much memory as an hour; it was 8 MB.

The same seed gives the same lots, the same times and the same bad units. Two lots that come to a machine at the same
moment may still go in either order.

An agent has it too: `product_get`, `line_get`, `lot_release`, three edits, and a trace that can be asked for one lot
or one machine. Without a window the bridge runs a line with `--line`, and says at the end which lots did not come
through. Nothing of it is in the window yet; that is the next chapter.

Fifty negative controls. Three did not fail at first: two wanted a test, which is there now, and one had broken
nothing. A test about a cable that is put
back in time moved its clock before both branches waited, which went wrong once in a busy hour. It waits for both now;
in a copy whose delay begins 60 ms late the old one fails each time and the new one never.

## 228. The window of SecsGemStudio shows a line at work

feat - `5e2cea4`

Chapter 227 had the engine of a line, and nobody could see it. Now somebody draws a product, presses Run, and
watches the lots go through.

**What is made has a page, and what is being made has a panel.** On Production there are the products, the route of
each with the machines, the scenarios, the times and the reels of a step, and the plan, in tables like those of a
machine. Machines and scenarios can be dropped on a step. The panel Lots has a row for each lot with where it is and how far it
is, and below it what somebody would look up in a MES: where it has been and when, which reels went in, each unit
with its code as a Data Matrix or a QR code, and why a bad one is bad. A lot that is held can be released from
there, one or all of them. Run asks now what is to run: the line, or the scenario that is open.

**A lot is the same lot everywhere.** To select it in the panel lights it on the floor, where it is a small box that waits
beside a machine, rides to the next one or lies on it. The canvas shows the steps of that lot, and says which one it
is; without a choice it stays with one until that is done, because to and fro between ten of them nobody sees
anything. The trace has a column for the lot and can be held to one. Ctrl+K finds products and lots.

**What the window showed wrong in the engine.** A unit was bad from the moment the lot arrived, before anybody had looked
at it. A machine that had lost its link took one lot after the other and held them all; it is made ready again now,
and only then, because a machine that never lost its link remembers its reports and refuses to define them twice.
That it is made ready was noted as if it were about the lot that had found out. And a reader that had told the
clock when somebody was at work made no difference in two hours of a busy line, so it is gone.

**What only looking found.** The plan of a new project was written into the page and never into the project. Work that
is over in less than the messages take to be drawn was never seen, so a machine seemed to do nothing in a short
scenario; it is shown for at least a moment now, and what comes after it waits. Names of machines were cut when
they changed. Two parts of a page lay on top of each other until somebody moved the window.

The self-check runs a line too, in both languages: it makes a product, a route and a plan with the commands that
the buttons have, waits until four lots are done, and then says by name what is missing instead of only failing.

Thirty negative controls. Five were not caught at first: four wanted a test, and one showed that a few lines did what was
done already, and they are gone. One test of the engine measured thousandths of a second on a computer that had nine
test projects to run. It asks for what has to hold now, and lets a few be late.

The manual, the design and the skill follow in the next chapter, with which this phase ends.

## 229. A step of SecsGemStudio is for the machine of the route, and phase 12 is done

feat - `d9f51f6`

The manual was written last, and found what nine test projects had not. A scenario that a route plays
with every lot has steps without a machine: they are about the one that has the lot, and so one scenario
does for all bonders. An agent could say that, and a file. In the window there was no way to: every step
that was dropped took a machine, and the field had only names. Now "The machine of the route" is the first
choice of that field where a route leads to the scenario, it is in the menu of a step, and a step that is
dropped there begins with it. The card says it, and its events and commands have their names, from the
first machine that the route brings. A step about one of several such machines has a warning, SGS6007,
because the lots on the others never reach what it waits for.

The manual has a page about the line in both languages, from the first product to a lot that is held, and
the pages about the window and the words speak of lots. It has no pictures yet: those are made with the
samples of phase 13. The skill for agents has a part about a line, and a test sends every example in it.
request about a line with many lots is among those for a real agent, which are eight now. README, design,
hand-over and the notes of the first version say what phase 12 is.

CI was red on chapter 228, and rightly: the installer was refused because nobody had said whose ZXing.Net is.
Only the job that makes the installer looked, and it runs on Windows alone. THIRD-PARTY-NOTICES.txt names
it, and a test now compares that file with every package that a project asks for, before anything is pushed.

Looked at under Wine with a cable that was pulled out while a lot was being bonded. The lot is held after
its ten minutes, is red beside its machine, and says why; the others go on past it. In a narrow panel
the line above the lots was cut off just before the number on hold, so that number is the first now. Wine
itself ended once, with an X error of its OpenGL driver when a list was closed. Studio's log had nothing of
it, and the same steps went through the second time.

Ten controls break a rule each. One was not caught: a warning for every step that names a machine, also
one that no route brings. The case in the test had one machine in its route and so could not tell. It has
two now.

## 230. Closing a link in memory leaves its memory alone

fix - `f389b30`

CI of `main` was red on chapter 229, on Linux alone, in a test that chapter had not touched: T6 is over when the
answer is there, and the connection was never Selected. It had passed hundreds of times.

Looking for the reason found a defect in the library. A `Pipe` of which both ends are completed gives its
memory back to the pool, and that pool is the one of the whole process. `InMemorySecsTransport` completed
both ends when it was disposed, while somebody could still be writing a frame: what is sent while a connection
closes is a race that the library has a test for. The rest of that frame then went into memory that had been
given to somebody else since. In a process with several links that is another link, which loses a message or
reads one that nobody sent, far from where the fault is.

Measured with a pool that looks: it fills what comes back, and looks later whether somebody wrote there. One
of a hundred and seventy-five runs of the suite had a frame in it, `0000000A 0007 0101`. Now the readers are
never completed. Who reads gets what was sent and then the end, and who waits for room is told that nothing
goes out any more. A connection takes such an answer for what it is, and says that the link closed instead
of treating the message as sent. Whoever writes a transport finds the rule on `ISecsTransportConnection`.

**Whether this was what CI saw is likely and not proven.** Both tests ran in one process there, and a lost
Select looks like exactly that. But eight hundred and forty runs of the old suite, and both tests side by
side for more than an hour, did not show the failure again. So the test says more now: when it waits in vain
it writes down what the connection had logged, and the next time there is something to read.

The same runs found another one, in two of eight hundred and forty: the writer of a TCP link that is closed
by its own side could be told of a fault of the socket, "Operation canceled", as if the far end had
failed. The loops took only an `OperationCanceledException` for closing. Any fault that comes while they are
closed is that now.

Three controls: both ends completed, nobody told who waits, and a cancelled flush taken for sent. Each was
caught. The TCP case was checked against the old code with a fault that is forced, which fails there and
passes here.

All twenty-five test projects ran on all three frameworks: 75 of 75 runs passed, 15,189 tests.

## 231. SecsGemStudio has three factories that never stop, and runs them as they are again

feat - its hash is added by the next chapter

The owner had tried the samples and said that they were not like a factory: a machine ran one lot and was
done. Phase 12 made a line that goes on, and these are the three that Studio begins with. Chip packaging has
eleven machines, two products and nine steps from back grinding to final test, and each chip has a code and
ends up in a bin. A corner of a wafer fab has two layers over the same eight machines, so that lots come back
to a scanner that all of them wait for, and a measurement holds one until somebody decides. A board line has seven
machines, and a guide that goes from a bad reel to the boards that have its parts. Each has a guide, in both languages, that
finds out by itself what somebody has done. They speak GEM alone and are short versions, and say so in
their first step. The three short samples stay as lessons, and the first page has both.

What a guide speaks of has to happen soon. Seeds and rhythms were chosen by running a whole shift again and
again: a wire breaks in minute 13, a line is too wide in minute 25, and the lot that was held for that comes through when it is let
go. A shift takes about a minute at a thousand times the speed, and not half of one: that was true
before the clock waited for answers to be read, and was said in six places.

Running them that often found four defects of phase 12. When the computer was busy for a few milliseconds
all links of a line went down at once: the fast clock was careful until an answer was sent, and not until whoever
had asked had read it, and at that speed five milliseconds are T6. A link that went down and came back by
itself was noticed by nobody, and a machine that has lost its link has forgotten its reports, so every lot
after that was held. The line now knows on which connection a machine was made ready. The same seed broke wires in
other lots, depending on which bonder was free first. And a line went on behind the next project that was
opened, also one that an agent had begun a moment before the window had heard of it.

In the window eleven machines stand close together. What is written over one is as long as there is room
up to the next, and whole for the one that somebody points at. Linktests of eleven links covered floor and
trace, and are hidden there until somebody asks for them. A project opens at the scenario that a lot meets
first. The number of a reel or of a unit finds its lot.

Thirty-one controls break a rule each. Three were not caught at first. A queue before the scanner and a lot in a hurry
were in no assertion any more since chance had stopped to depend on the machine: the guide of the wafers waits for both, and its
test is what looks. And a machine that is connected again was made ready in the test because its lot was
held, and not for the reason that was broken: the cable now comes out while the machine stands still. Another
test was wrong about what has to happen when a cable is out for a moment, and failed once under load.
