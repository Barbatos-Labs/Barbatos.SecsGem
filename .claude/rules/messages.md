---
paths:
  - "src/**/*Codec*.cs"
  - "src/**/*Host*.cs"
  - "src/**/*Equipment*.cs"
  - "src/**/*Messages*.cs"
  - "src/Barbatos.SecsGem.Gem/**/*.cs"
  - "src/Barbatos.SecsGem.Catalog/**"
  - "tests/**/*Codec*.cs"
  - "tests/**/*Catalog*.cs"
---

# Where a message's shape comes from

**The catalogue, and the catalogue says how firm each row is.** `Barbatos.SecsGem.Catalog` has every
message with its nesting, compiled from four public sources; `IsConfirmed` is true where a second
one prints the same layers, which is all but thirteen. It is not SEMI E5.

- **Before writing a message, read its row**: `SecsCatalog.TryGetMessage(s, f, out var row)`, then
  `row.Body` and `row.IsConfirmed`. If nobody confirms it, the package's README says so.
- **Two ends of one library agree with each other whatever they write.** A round trip through this
  repository's own host and equipment proves nothing about the nesting. Hold every message a package
  sends against its row, in a test: `row.FindMismatch(message)`. **An empty item fits every row**, so
  fill every field at least once: the witness's `NeverFilled` and `EmptyInAnotherFormat` are empty in
  a test that did.
- **One source agreeing with itself is not evidence.** For 116 chapters this repository measured one
  web page against itself, and that page was wrong about 289 of its 383 illustrated rows. When a row
  is served or refused, ask what a second source prints.
- **A package not yet rewritten says so at the top of its README**, and some prose in it still
  argues from the old catalogue. Do not extend it; rewrite it against the new rows. HANDOVER has the
  list.
- Compare enums with the item's own code table, member by member, in every package that reads the
  item. `AreCodesConfirmed` says whether the table itself had a second witness. An item with a
  reserved range needs a member at the first reserved code, and the reader folds the range onto it
  rather than casting.
