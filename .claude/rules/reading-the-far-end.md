---
paths:
  - "src/**/*.cs"
---

# Rules for reading what the far end sent

Each of these was a defect in several packages at once.

- **A list of n is n.** An element that cannot be read keeps its place or refuses the row; it is
  never skipped, because a shorter list means something else - often *every*, or *less than asked*.
  Drive a bare value as well as a list.
- **Absent and unreadable are different answers.** A default belongs to a field nobody sent. A field
  that arrived and could not be read refuses the row with the code it already has, and a remark
  calling a default "safe" was judged for the machine while the host was told it had been obeyed.
- **A clamp keeps order and loses identity.** Clamp only a number that is compared; one that is
  matched - an identifier, a correlation, a block number - is read as itself or refused. A cast
  narrows too: grep for `(uint)` as well as `Math.Min`.
- **An empty name is a real name in most fields**, and nought is a real value in most codes. Neither
  may stand for "could not be read". A reported number nobody gave is `null`.
- **`null` for "no such thing" is the machine's to say**: only the zero-length body produces it, and
  anything else unreadable throws.
- **A listing throws when an entry's identity cannot be read**, and leaves out only an entry the
  machine itself answered with nothing. A fault list keeps the entry's place.
- **Where the place is the only name, the count is the echo**: a reply matched by position with
  another length throws. A bare value returned for an echo naming something else throws.
- **Raise an event only when its arguments can say what was not read.** Otherwise refuse, log, and
  raise nothing. A primary that has a reply always gets one.
- **No work in the arguments of `?.Invoke`**: they are not evaluated while nobody listens, and a test
  that listens cannot see it.
- **An interface's default members need an override in every composite**, and a type an interface
  returns needs a public constructor. Neither omission fails to compile.
- **A sentence that says *every* or *everywhere* is checked with a grep** before it is written, and
  again before it is believed. Sweep for what the code does, not for the shape of the first
  instance.
