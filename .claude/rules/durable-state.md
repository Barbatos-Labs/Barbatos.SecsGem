---
paths:
  - "src/Shared/**"
  - "src/**/*Snapshot*.cs"
  - "src/**/*Store*.cs"
  - "src/**/*Spool*.cs"
  - "src/**/*Manager*.cs"
  - "src/**/*Tracker*.cs"
  - "src/**/*Bridge*.cs"
---

# State that outlives the process

Every state machine here has `Capture()` and `Restore()`. A new one keeps these rules:

- **The snapshot is faithful; the judgement is in `Restore`.** Filtering in `Capture` would hide the
  rules in the file instead of in testable code.
- **What a host told the machine comes back; what the machine observed does not.** The one exception
  is E90's wafer positions, because nothing can re-sense them.
- A snapshot does not invent hardware; anything in progress ends the way an interruption ends; and
  `Restore` raises nothing. What was not restored as recorded is in the report's `Adjusted`.

**A store is durable through an implementation and gets no snapshot pair.** The seven keyed stores
share `src/Shared/DurableRecordDirectory.cs`; `GemFileSpool` shares its disk half and keeps its own
record format. The rules they share:

- Write under a temporary name and commit with a rename. The file name is a sequence number and
  nothing else: identity goes **inside** the record, so no name a host chose is part of a path and a
  rename is one atomic rewrite.
- A transaction in flight - a grant, an open - is never written. Neither is what the machine
  produced by running something: a restarted machine has run nothing.
- A step that the disk refuses leaves memory, index and disk as they were.
- **A store keeps bytes, never a `SecsItem` it was handed.** An item given to a `SecsMessage` is
  disposed with it, and an item that arrived belongs to its transaction. A test of this needs an
  array format over 1024 bytes that the codec decoded - text owns nothing and hides the defect. A
  released one throws when it is read. `PooledPayloadThreshold = 1` pools every array.
