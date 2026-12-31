---
paths:
  - "tests/**"
  - "samples/**"
  - "apps/*/tests/**"
---

# Tests

Run one target framework at a time, and run on Linux as well as Windows: CI has a leg on each. A
test that needs a refusal from the platform asks for it in the platform's own terms, probes that it
got one, and skips rather than passes where it cannot.

- **Every new test carries `[Fact(Timeout = 15_000)]`.** The suites run on a `FakeTimeProvider`, so
  a reply that never comes hangs instead of failing. A runner has to notice a run with no summary
  line.
- **Wait for what the assertion reads**, not for the harness's record of the message that caused it.
- **A clock that a loop moves goes on when nobody is at work**, not after a number of turns or a while. Ten
  seconds of it were over in 130 ms, and a computer that held one thread up for as long had T3 run out.
- **An assertion that prints control characters can fail in silence**: the runner loses the message,
  leaves the test out of its count and says "Passed!". Compare bytes, or `Assert.True` with a plain
  text.
- **Match a log line on the store's own words**, not on a short identifier the temporary directory's
  name could contain.
- **Negative controls are part of the change.** Break each new rule singly in a copy, check that the
  patch matched exactly once and which test failed, and rebuild afterwards: a control run leaves its
  last output behind, and the catalogue's data is embedded.
- Some files are CRLF. A multi-line patch matches nothing until the patch text is converted.

Which suites a change needs, how to run them a few at a time and how to write a control run are in the skill
[`barbatos-dev-verify`](../skills/barbatos-dev-verify/SKILL.md).
