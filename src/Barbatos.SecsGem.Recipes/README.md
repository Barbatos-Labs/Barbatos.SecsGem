# Barbatos.SecsGem.Recipes

Recipe management - SECS-II stream 15, seven rows of stream 20 and one of stream 19 - for **.NET 8,
9 and 10**: the namespace list, create and delete, the recipe directory with or without a lock column
or a time per recipe, the download
in its two transactions with or without a version, the upload with or without one, the delete, the rename, the copy,
the rename that moves, the lock with or without an owner, the unlock, the question of who holds a lock, the attribute get and
set, the select, the current recipe, the space a namespace has left and the operation abort.

> Part of **[Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem)** - a modern, allocation-conscious SECS-II / HSMS-SS / GEM stack
> for .NET 8, 9 and 10.

> **Do not build on this package yet: it is being rewritten.** Its messages were read from a
> reference that turned out to be wrong about stream 15, stream 19 and stream 20, and most of
> these function numbers mean something else in SECS-II: S15F1 is a multi-block inquire, S15F13
> creates a recipe and S15F21 performs an action on one, and stream 20 is the recipe management of
> SEMI E170. Two ends built on this package understand each other and nothing else will. See [what
> the catalogue replaced](../Barbatos.SecsGem.Catalog/README.md#what-it-replaced).

## Install

```
dotnet add package Barbatos.SecsGem.Recipes
```

It depends on `Barbatos.SecsGem.Hsms` and **not** on `Barbatos.SecsGem.Gem`. Stream 15 is E5 and no
part of E30, so a controller that manages recipes over a SECS link without implementing GEM can use
this on its own. A machine that does both adds it beside `AddGemEquipment`, which answers stream 7 -
and that pairing is worth knowing about, because stream 7 is where this stream's recipe body comes
from.

## **Read this first: which "Recipe Management" this is**

The reference contains **two streams called Recipe Management**, 15 and 19 - the only name collision
among its twenty streams. They use **all twenty of the same function numbers** and they mean
different transactions:

| | stream 15 | stream 19 |
| --- | --- | --- |
| F11 | Recipe **Verify** Request | Recipe **Delete** Request |
| F13 | Recipe **Delete** Request | Recipe Parameter Request |

**This package implements stream 15, seven rows of stream 20 and one of stream 19.** The one is
S19F3, the directory with a time per recipe - [below](#stream-19s-timed-directory-s19f3) - and the
equipment declares no other stream 19 route, nor the host any at all, which a test asserts rather
than leaving it to the eye. If a tool's manual says
"recipe management", check the stream number before wiring anything up: the hazard is picking the
wrong standard from a document, not an ambiguity in flight - S15F11 and S19F11 are different
messages on the wire and nothing can confuse them there. The same holds for stream 20, whose F11 is
a **download send**: the equipment dispatches on the stream before the function, so S20F11 can never
reach the verify that S15F11 is refused as.

Fourteen of this package's twenty-three stream 15 pairs - the copy, the lock, the unlock, the two
attribute rows, the select, the current recipe, the existence question, the auto-select flag, the
namespace space, the validate, the owner, the namespace attribute and the operation abort, F21, F23,
F25, F27, F29, F31, F35, F37, F39, F41, F43, F49, F51 and F53 - lie outside the range stream 19
reaches at all, because stream 19 stops at F20. It was two of nine until the rename and the copy
went in.

## Why stream 15 is here when stream 19 was refused

The previous chapter of this repository refused stream 19 and swept stream 15 in with it on a figure
the two share: **108 rows across streams 15, 19 and 20, not one of them a definition.** That figure
is provenance, and the working agreement says provenance is not a veto - stream 21 has the same zero
and ships.

The measure that decides is the item dictionary, and there the two streams are nothing alike:

| | rows | pairs needing **no** inference | rows with every field defined |
| --- | --- | --- | --- |
| **stream 15** | 54 | **9** | 31 |
| stream 20 | 34 | 2 | 15 |
| stream 17 | 14 | 2 | 4 |
| stream 19 | 20 | **0** | 3 |

A pair needs no inference when every field of the primary **and** every field of the reply is a
defined data item. Nine is three times what `Barbatos.SecsGem.ItemTransfer` shipped on, and those
nine lean on five items. **Four more pairs are served on top of them** - the rename, the copy, the
lock and the unlock - each carrying exactly one undefined name; the section below gives the grounds
for each. The five the nine lean on:

```
RCPSPEC   A[n]  defined, the namespace - streams 15 and 20
RCPID     A[n]  defined, the recipe    - streams 15, 19 and 20
LENGTH    U4    defined, named by eight streams, three of its carriers definitions
PPBODY    B     defined, STREAM 7'S OWN - four of its fifteen carriers are definitions
RMACK     B[1]  defined, WITH A TABLE: 0 accepted, 1 rejected, 2-63 reserved
```

Every figure on this page is asserted in `SecsCatalogStream15Tests`, so a refresh of the catalogue
data has to walk past them rather than quietly make the page wrong.

### What stream 20's readable pairs turned out to be

The table above has said "stream 20: 2" since this page was written, and nobody had asked **which
two**. A later chapter did; a later one again found a **third** that is readable without being
gap-free. The first two are not served and the third is - and the third is the only one of the
three among the seven rows of stream 20 served here, which is worth knowing before reading on:

| stream 20 | items | the stream 15 row it is | already served |
| --- | --- | --- | --- |
| S20F17/F18 Recipe Delete | `RCPSPEC, RCPID` → `RMACK` | S15F13/F14 Recipe Delete | yes |
| S20F33/F34 Directory Create | `RCPSPEC` → `RMACK` | S15F15/F16 Namespace Create | yes |
| S20F15/F16 Rename/Move | `RCPSPEC, RCPID, NEWRCPSPEC, NEWRCPID` → `RMACK` | S15F19's rename **and** S15F21's copy | [served](#the-rename-that-moves-s20f15), in one transaction |

The first two are **item for item, in order, with the same names**: not two rows this package is
missing but two it already has, under different numbers.

**The third is readable because of the chapter that served stream 15's rename**, and this page said
otherwise for several chapters. `NEWRCPSPEC` and `NEWRCPID` are undefined - and each is a name the
dictionary *does* define with a word in front, sitting in the same body two positions earlier, which
is `RCPIDNEW`'s position exactly. The rival measure cannot see either pair, because its relations
are anagram and prefix and these extend at the **front**; that is the blindness `RSPACK` against
`SPACK` recorded, and it means the reading comes from the row rather than from the measure.

**And it is not a duplicate**, which is worth saying because the other two are: S20F15 carries two
namespaces where S15F19 carries one, so a recipe can change its name *and* its namespace in one
transaction. Stream 15 cannot do that in one - the rename stays inside a namespace and the copy
leaves the original where it was - so a host does it as a copy and a delete.

What the single transaction adds over those two is **atomicity**, and it was refused because its
reply cannot report it: `RMACK` has a single refusal code, so a host told `Rejected` cannot learn
whether the source is still there. That is as true of the rename and the copy, which answer with the
same one code and are served - so it was never the reason, and
[S20F15 is served](#the-rename-that-moves-s20f15).

So the first two are one capability under a second stream number - the position
`Barbatos.SecsGem.Subsystems` describes for stream 18, **serve one or the other**.

That used to be argued from the **routing table** as well: declaring three rows of stream 20 would
make the connection answer S9F5 for the other fourteen functions where silence answers S9F3. A later
chapter retired that reading, because it is true of stream 15 too - this package serves twenty-three
of twenty-seven pairs, so a host asking for the other four gets S9F5 from a machine running this
very code, and nobody calls that a claim. What is left is per row, and it is enough: **eight** of
stream 20's seventeen are rows this repository already answers - six under stream 15's numbers and
the two event rows under GEM's - two more carry a name that decides them, and the last seven are
served, below.
`RecipeHostingTests.Nothing_in_this_package_claims_stream_19_and_seven_rows_of_stream_20_are_all_it_claims_there`
is the decision as a routing fact, `SecsCatalogRecipeRegionTests` holds the measurement, and
`SecsCatalogRefusalPartitionTests` files each row under the measure that decides it.

### The versioned download, S20F9 and S20F11

**S20F9 and S20F11 are stream 15's download with a version beside it**, and they were refused for
the opposite of what they are. The refusal said S15F5 and S15F7 already do the job, and that where
two rows do one job the better-documented one wins. Neither half held:

- **S15F7 does less.** S20F11 *sets* a recipe version, which S15F4 and S15F36 report; S15F7 carries
  none. In the whole reference only two rows put a version beside a body - S20F11 and stream 19's
  S19F7 - so until this, no host could ever set the version this package's directory reports.
- **Nothing is firmer.** A tie-break needs one of the two rows to be better documented, and S15F7 and
  S20F11 are both illustrations, naming the same defined `RCPSPEC`. Of the twenty rows "a firmer row
  does the job" held, only four cite a row the reference documented. What was left against these
  two was "one capability under three stream numbers" - the routing-table reading above, retired.

S20F9 comes with S20F11 because a send needs its grant in its own stream: it is S15F5 with the
version named, and it had been filed as an addition a host cannot see because its reply does not
echo the version. That stopped being true when the send was served - **the store binds the version
a grant names to the send that follows it**, so a send carrying any other version is refused and the
grant stands. S20F13, the versioned *upload*, stayed out on exactly the old reason for four more
chapters - S20F14 does not echo the version either - until somebody noticed that S20F10 echoes
nothing at all. [It is served now](#the-versioned-upload-s20f13), for the reason this pair is.

```csharp
// host, recipe and token as in "The host" below.
var version = RecipeVersion.FromText("2.0.1");

var grant = await host.RequestDownloadAsync(                       // S20F9
    new RecipeDownloadRequest { Namespace = "PROD", Id = "ETCH-7", Length = (uint)recipe.Length },
    version,
    token);

var acknowledgement = await host.SendAsync("PROD", "ETCH-7", version, recipe, token);   // S20F11

// Or both, as with stream 15's pair:
var (granted, sent) = await host.DownloadAsync("PROD", "ETCH-7", version, recipe, token);
```

Four rules come with it, all tested - the first three the store's and the last the codec's:

- **The send must carry the version its grant named**, compared byte for byte, since `RCPVER` has
  no defined format to compare in any other way. A mismatch is refused and leaves the grant
  standing, so the host can send again.
- **The two downloads do not cross.** A stream 15 grant does not take a versioned send, and a
  versioned grant does not take a stream 15 one - otherwise a version named at the grant could be
  dropped at the send, or one never named could appear there.
- **A stream 15 download clears the version.** A version describes the body it came with, and the
  new body came without one; reporting the old version beside it would be the directory lying.
- **A body with stream 15's three items under stream 20's number is refused**, `RMACK` 1, and
  logged. Read generously, S15F5's `LENGTH` would be taken for a version and S15F7's recipe for one
  too.

`IRecipeStore` gains the two as **default members that refuse**, the arrangement every member after
the first nine has: a store written before them still compiles, and answers `Rejected` - the one
refusal code `RMACK` has - which is true of a store that keeps no versions. Both stores here
implement them, and `RecipeFileStore` writes the version down only once the send is accepted.

### The versioned upload, S20F13

**S20F13 is stream 15's upload with a version named**, and it was refused because S20F14 - which is
S15F10's body, `RMACK` and `PPBODY` - does not echo the version it hands back, so a host told
Accepted could not learn which version it was getting. Every word of that is true, and it refused
S20F9 as surely: S20F10 is one `RMACK` and echoes nothing, and S20F9 is served because the store
binds the version and refuses a send that names another. The same move answers this row:

- **Accepted means the version named is the version held.** Both stores compare the two and hand
  the body over only when they agree, so the host learns the version from the question it asked -
  and a refusal carries a zero-length `PPBODY`, never somebody else's bytes.
- **A recipe holding no version is matched by an empty `RCPVER`, and by nothing else.** A stream 15
  send leaves a recipe with none, and S15F4 reports that absence as a zero-length item - so a host
  echoing the directory's column has named the recipe it is looking at. `RecipeVersion.AreSame` is
  the comparison: null, no bytes and an empty item of either format are one answer; otherwise the
  encoded bytes decide. The grant's comparison stays strict, because there the host names one
  version twice.
- **A mismatch and a missing recipe are both Rejected**, because `RMACK` has one refusal code.
  S15F4's version column is where a host learns which.
- **A lock does not refuse it.** An upload is a read, and S15F9 is not refused for a lock either.

```csharp
var (acknowledgement, held) = await host.UploadAsync(                // S20F13
    "PROD", "ETCH-7", RecipeVersion.FromText("2.0.1"), token);

// A recipe a stream 15 send left without a version:
var (unversioned, _) = await host.UploadAsync(
    "PROD", "ETCH-9", RecipeVersion.FromEncoded(ReadOnlyMemory<byte>.Empty), token);
```

**What it does not do is show a second revision**, which is why the revision compare
[stays out](#the-five-pairs-that-are-not-here-row-by-row). Every store here holds one version per
recipe, so this fetches the current revision by another key; an application store that keeps
history may answer it for an older one, and no served row would tell the host which labels exist.
`IRecipeStore` gains it as a default member that refuses, so a store written before it says no -
true of a store that keeps no versions.

### The rename that moves, S20F15

**S20F15 renames a recipe and moves it to another namespace in one transaction**, where stream 15
needs two - its rename cannot leave a namespace and its copy leaves the original behind, so a host
copies and then deletes. It was refused because what one transaction adds over two is
**atomicity**, and `RMACK` has one refusal code, so "a host told `Rejected` cannot learn whether the
source survived". Every word of that is true, and it refused S15F19 and S15F21 as surely: S15F20
and S15F22 are the same one code, and a host told `Rejected` there learns that nothing changed only
because the store renames or copies in one step or not at all. So the guarantee was always the
store's, and both stores here give it for the move too:

- **Accepted means the recipe has the new name and not the old one; Rejected means nothing
  changed.** Every refusal is decided before anything moves.
- **What travels is what travels at a rename**: the attributes, the owner, the version, the
  auto-select flag and the selection. A grant for the old name is forgotten.
- **What refuses it is what refuses the rename and the copy between them**: a lock on the source, a
  destination name that is taken - including the one the recipe already has - and a destination
  namespace that does not exist, which S15F15 creates and a move never does.
- **A move that stays in its namespace is the rename exactly**, and both stores answer the two from
  one method, so they cannot come to disagree about what travels.

And the advantage shows on a wire after all, which is the test that matters: a **locked** recipe
copied with S15F21 goes through, because a copy is a read, and the S15F13 that follows is refused -
two recipes where the host meant one. Moved with S20F15 it is refused, and stays one.

```csharp
var moved = await host.MoveAsync("PROD", "ETCH-7", "DEV", "ETCH-8", token);   // S20F15
```

The body is S15F21's item for item: `NEWRCPSPEC` and `NEWRCPID` are undefined, and each extends a
defined name **at the front**, two positions earlier in the same body - `RCPIDNEW`'s position with
the word on the other side, which is why the rival measure sees neither. A body of S15F19's three
items under this number is refused, `RMACK` 1, and logged. In `RecipeFileStore` the move is the
rename's **one atomic rewrite** with the namespace rewritten too, because both are inside the record
- identity inside the record is what made this row cost nothing there. `IRecipeStore` gains it as a
default member that refuses, which is the honest answer of a store that does not implement it:
Rejected says nothing changed, and nothing did.

### The lock rows, S20F3, S20F21 and S20F25

**S20F25 is the row stream 15 never had: it asks whether a recipe is locked, and by whom.** It was
refused for the field it turns on, `RCPLOCK`, a lock state nobody defines - and "cannot tell locked
from unlocked" is the sentence the existence question and the auto-select flag were refused on,
before the reference's fifteen `BOOLEAN`s were counted and turned out to be fifteen yes-or-no flags.
A lock state is a flag, so it reads off the same family [they did](#the-five-pairs-that-are-not-here-row-by-row).
The reply's other two columns are cases this package already serves:

- **`OWNERID` is the host's own label**, written at S20F21 and read back only here, by a host. That
  is `RCPOWNER`'s position exactly, so the store keeps the item that arrived and nothing here
  chooses a format for it.
- **`LOCKID` is `RCPLOCKID` under another spelling**, in the same slot of the same reply shape, so it
  is a `RecipeLockToken` and an S15F25 releases what an S20F21 took.

And then **S20F3 and S20F21 stop being duplicates**. Both had been filed against stream 15 rows -
S15F3, S15F23 - because what each adds, the lock column and the owner, was read back only at the
row this package refused. With that row served both additions are columns a host can read, so the
stream 15 rows do *less*, which is the measure's own rule.

```csharp
// The lock, in an owner's name: S20F21. The owner is any item - text here.
var (locked, lockToken) = await host.LockAsync("PROD", "ETCH-7", SecsItem.A("mes-7"), token);

// Who holds it: S20F25. null is a recipe the machine does not have, or a store that will not say.
if (await host.RequestLockStatusAsync("PROD", "ETCH-7", token) is { IsLocked: true } status)
{
    Console.WriteLine(status);                        // locked by ASCII[5]
    var lost = status.Token;                          // a store may disclose it - see below
}

// The directory with a lock column: S20F3.
foreach (var entry in await host.RequestDirectoryWithLocksAsync("PROD", token))
{
    Console.WriteLine(entry);                         // ETCH-7 (12 bytes, 0 attribute(s), locked)
}
```

**S20F26 hands the token back, and that is the row's design rather than a leak.** It is the
recovery path the lock never had: a host that lost the token it was given has, in stream 15, no way
to release the lock but an operator. What a token is worth is naming *one* lock - an unlock with a
stale token from an earlier lock is refused - and on an HSMS-SS link there is one host to tell. A
store that would rather not answers `IsLocked` with no `Token` and the reply carries a zero-length
`LOCKID`; both stores here disclose it.

Three rules come with it, all tested:

- **A lock and its owner are one value** in both stores, because the lock status is read without a
  gate: a reader can never see a lock with somebody else's owner.
- **An anonymous lock has no owner**, and S20F26 says so with a zero-length `OWNERID`. S15F23 and
  S20F21 take one kind of lock and S15F25 releases either; S20F23, stream 20's unlock, is S15F25
  item for item and stays out as the duplicate it is.
- **S20F3's lock column is zero-length** for a recipe whose store does not say, rather than a guess:
  `IsLocked` is `null` on a store written before this row, and the reply logs how many it left out.

`IRecipeStore` gains the two as default members, like every member after the first nine: the owned
`LockAsync` refuses, and `GetLockStatusAsync` answers `null`, which is the zero-length body. S20F3
needs no member of its own - it is `ListRecipesAsync` again, reading `IsLocked`.

### Stream 19's timed directory, S19F3

**S19F4 is S15F4's directory with one column S15F4 does not have: `TIME`, when each recipe was
stored.** It was refused as a duplicate of S15F3, the stream 19 rows having been filed as stream 15
spelled differently since `RCPNS` was read off `RCPSPEC`'s slot - and that is a claim about every
row's *body*, which nobody had diffed. Diffed, the reply is `RCPID`, then `RCPREV` where S15F4 has
`RCPVER`, then a `TIME` - and `TIME` is no gap: it is defined, an `A[16]`, the item GEM's clock row
S2F18 carries. No served row of the three recipe streams reports one for a recipe, so S15F3 does
*less*, which is the firmer-row measure's own rule, and S19F3 is served.

```csharp
// S19F3. One entry per recipe: its identifier, its version and when its body was stored.
foreach (var entry in await host.RequestDirectoryWithTimesAsync("PROD", token))
{
    Console.WriteLine(entry);          // ETCH-7 (2.0.1, 2026-12-16 09:30:15 UTC)
}
```

What the time is, decided once for both stores:

- **When the body was stored.** Every send sets it - S15F7 and S20F11 alike - and so does the
  in-memory store's `Add`. It is the version's companion: a version describes a body, and this
  says when that body arrived.
- **A rename, a move and a copy carry it**, exactly as they carry the version, because none of them
  stores a new body. Setting an attribute, an owner, a flag or a version does not touch it, and a
  delete takes it with the recipe.
- **It goes out in UTC, in the sixteen characters GEM writes** - `yyyyMMddHHmmssff` - and a host
  reads that form and GEM's fourteen and twelve. Text in any other form is reported as no time and
  counted in a warning; this end does not guess at a moment a host may compare with another.
- **A store that does not say sends a zero-length `TIME`** - an `A`, because `TIME` is defined as
  one, where the undefined version column goes out as an empty list - and the equipment logs how
  many it left out. `RecipeDirectoryEntry.StoredAt` is the store's door, so a store written before
  this row serves it unchanged.

Both stores take a `TimeProvider`, and the hosting methods hand them the container's, so a test
on a fake clock reads back the times it set. The file store keeps the time, in a file of its own:
[below](#what-a-restart-keeps-and-what-it-ends).

### Stream 19's refusal, restated

Refused twice on the wrong ground, and the second time was this package's own.

It was refused as *rootless* first, which was true of it and of six other streams. Then the reason
was restated as one name - **`RCPNS`, the recipe namespace, which the reference never defines and
which nothing else in the reference names** - addressing all ten of its pairs, nine in the request
and the tenth, S19F1, in the reply that lists the namespaces. Every word of that is still true. It
is still not the reason.

**The reference writes six row names in both stream 15 and stream 19, and in every one of the six
`RCPNS` stands exactly where the defined `RCPSPEC` stands.** Recipe Directory Request, Recipe Upload
Request, Recipe Download Send, Recipe Verify Request, Recipe Delete Request, Recipe Validate
Request: the same name twice, the namespace in slot zero both times, an `A[n]` on the defined side.
That is how stream 8 read `CPBODY`'s format off `PPBODY`'s slot, and the working agreement says to
check it before inventing anything. Nobody had checked. And a SECS-II body is positional - item
names never travel - so the spelling the dictionary declines to define mislabels a comment and
puts no byte in doubt.

So stream 19 is a worse-*named* stream 15 and not a worse-documented one, and what keeps its rows
out is per row - which is how one of them came to be served: its directory is
[above](#stream-19s-timed-directory-s19f3). **Six of the ten are rows this package already
answers**: S19F1 lists namespaces where S15F1 does, S19F5 uploads where S20F13 does - its reply
echoes the version, which S15F10 does not and S20F13 need not, binding it at the question - S19F7
downloads where S20F11 does, and S19F11 deletes where S15F13 does - and the two parameter
rows are this package's attribute rows under the other of the two spellings the dictionary writes.
It records both families: `RCPATTRID` and `RCPATTRDATA` on one side, `RCPPARNM` and `RCPPARVAL` on
the other, all four defined `A[n]` and all four named by no message. S19F15 is S15F29 item for
item; S19F13 names no parameter, so what it asks for is every one the recipe has - which is what
S15F4 now carries per recipe. Of the three left, S19F9 carries the recipe checksum under its third
spelling, `CKSUM`, which the reference defines under none of them, and S19F17 and S19F19 report
`RCPSTATE`, the state their rows turn on, exactly as the refused S15F33 does.

### The recipe body needs no inference at all

This has not been true in this repository before. Stream 15 carries its recipe in **`PPBODY`** -
stream 7's own process-program body - in a row whose stream 7 siblings S7F3, S7F6, S7F23 and S7F26
the reference **documented**. So:

```csharp
// stream 15 and stream 8: bytes that are the recipe, or the program
Recipe? recipe = (await host.UploadAsync("PROD", "ETCH-7", token)).Recipe;
await File.WriteAllBytesAsync("etch-7.rcp", recipe!.Body.ToArray(), token);

// streams 13 and 21: bytes that are an encoded SecsItem, header and all
using var item = payload.Decode();
```

Stream 8 had to read `CPBODY` off `PPBODY`'s **slot** because stream 8 is stream 7's design for
firmware; streams 13 and 21 had no slot to read and carry the encoded item that arrived. Here the
item **is** `PPBODY`. Four packages, three different answers, and the difference is how much the
reference wrote down.

### And `LENGTH` can be checked against what arrives

Because `PPBODY` is a `B` and therefore has a byte count. `RecipeInMemoryStore` compares the
declared length with the recipe that turns up and refuses a mismatch -
`Barbatos.SecsGem.ControlPrograms` does the same for the same reason, and
`Barbatos.SecsGem.DataSets` and `Barbatos.SecsGem.ItemTransfer` document that they cannot.

## The vocabulary the reference wrote down and never used

**The reference defines twenty-four items whose names begin `RCP`. Its messages use two of them.**
The other twenty-two are defined, with formats and in two cases with code tables, and no message in
the whole reference names them. Every row this package once left out reaches for a name the
dictionary does **not** define while a near-twin of it sits there unused:

| the row uses | the dictionary defines | relation | the definition is |
| --- | --- | --- | --- |
| `RCPIDNEW` (S15F19, rename) | `RCPNEWID` `A[n]` | **exact anagram** | used by nothing |
| `RCPIDNEW` (S15F19, rename) | `RCPID` `A[n]` | extends it | **in the same body** |
| `RCPSPECDST` (S15F21, copy) | `RCPSPEC` `A[n]` | extends it | **in the same body** |
| `RCPIDDST` (S15F21, copy) | `RCPID` `A[n]` | extends it | **in the same body** |
| `NEWRCPID` (stream 20) | `RCPNEWID` `A[n]` | **exact anagram** | used by nothing |
| `RCPSTATE` (S15F33) | `RCPSTAT` `U1[1]` | extends it | used by nothing |
| `RCPVER` (S15F4, F36, F45) | `RCPVERS` `A[n]` | its stem | used by nothing |
| `VALACK` (S15F44, validate) | `VLAACK` `B[1]` | **exact anagram** | used by **S2F46** |
| `RCPATTRNAME` (S15F27, F29) | `RCPATTRID` `A[n]` | its stem | used by nothing |
| `RCPATTRVAL` (S15F28, F29) | `RCPATTRDATA` `A[n]` | its stem | used by nothing |

Across the whole reference, **74** names are used by a message and defined nowhere, and exactly
**three** of those are an anagram of something the dictionary defines. **Two of the three are
recipe names.** The same concept is spelled `RCPIDNEW` by stream 15, `NEWRCPID` by stream 20, and
`RCPNEWID` by the definition neither of them uses.

## Why the rename, the copy and the lock are in after all

**That table's last column is the chapter nobody had read.** For six chapters this package served
nine pairs, and the four above it were refused on the ground that a library picking a spelling would
be correcting the source. The premise is true. What does not follow is that anything changes on the
wire:

- **A SECS-II body is positional.** Item names are documentation; they never travel. The worst a
  wrong spelling can do to a rename is mislabel a comment.
- **Both readings of `RCPIDNEW` are an `A[n]`** - the live `RCPID` it extends and the unused
  `RCPNEWID` it is an anagram of. There is nothing to get backwards.
- **`RCPSPECDST` and `RCPIDDST` have no competing definition at all.** Each extends a name that is
  in the same body two positions earlier, carrying the same kind of value: source namespace, source
  identifier, destination namespace, destination identifier. That makes the copy the **firmest**
  of this package's three inferences, firmer than the rename.
- **A rename carries one `RCPSPEC` and a copy carries two.** So the rows themselves say a rename
  stays inside its namespace and a copy may cross - and a reading where `RCPSPECDST` were anything
  else would leave the copy unable to do the one thing the rename cannot, which is backwards.

**The statistic the refusal leaned on is measured over a different population.** Of the thirty pairs
where the dictionary defines both a name and that name plus a suffix, only **thirteen** keep the
format - worse than a coin flip, and the counter-example is inside this vocabulary, where `RCPBODYA`
is an `A[n]` and `RCPBODY` is a `B[n]`. But of those thirty pairs, **exactly one is ever named by a
single message** - `SV` and `SVNAME`, in S1F8 - **and it keeps its format.** The coin flip is about
names that never stand beside each other, where a format has to be guessed from the dictionary
rather than read off the row. All three of stream 15's cases stand beside their base.

### And the lock, which is a different argument

`RCPLOCKID` is **a spelling of nothing**: no anagram, no stem, no base in the body, and the longest
prefix it shares with any definition in the reference is `RCP` itself, which all twenty-four share.
So nothing is inferred and it travels as the **encoded item that arrived** - stream 13's answer
rather than stream 8's, through a `RecipeLockToken`.

That loses nothing *here*, and the reason is the clearest case of a rule this package leans on
several times:

> **An opaque field is safe when the end that must read it is the end that produced it.**

A lock identifier is minted by the machine in S15F24 and handed straight back to it in S15F25, so
nothing in between needs to know what it is - the same shape as `DSDATA` and `ITEMDATA`, which are
the sender's own data stored whole.

**This used to end with the owner on the other side of the line, and that was the wrong side.** An
owner does travel the other way: the host chooses the format and the nearest definition,
`RCPOWCODE`, is a `BOOLEAN` where a name would be text. What the reading missed is the question the
rule actually asks - *which end must read it* - because **`RCPOWNER` is named by exactly one row in
the whole reference**. There is no message that asks who owns a recipe, and E5 never says what
owning one prevents, so no parser anywhere depends on the format. The store keeps the item that
arrived and the application decides what ownership means, which is the recipe lock's own position:
a transaction the standard defines and whose consequences it leaves out. S15F49 is served, and
`RecipeInMemoryStore.Owner` is the read-back the stream does not have.

The two bodies need no guessing either, because **served siblings give them**: S15F24 is S15F10's
body item for item - a code and then a payload the dictionary does not define - and S15F25 is
S15F7's. Both of those this package already reads and writes, including the case the catalogue's
item list cannot show, which is what a refusal carries.

## Stream 15 runs one way

All twenty-seven primaries are the host's and all twenty-seven replies the equipment's. So
`RecipeHost.HandledMessages` is **empty** and `AddRecipeHost` adds no route; `RecipeEquipment`
accordingly takes **no connection**. Streams 8 and 13 are the other two like this, and those three
packages are the only ones here whose host half answers nothing at all.

Nothing in this stream ever arrives at a host unasked - there is no message saying a machine's
recipes changed.

## The host

```csharp
services
    .AddSecsGem(configure: link =>
    {
        link.DeviceId = 0;
        link.Mode = HsmsConnectionMode.Active;
    })
    .UseTcpTransport("192.168.0.30", 5000)
    .AddRecipeHost();
```

What is there, and what is in it:

```csharp
var host = provider.GetRequiredService<RecipeHost>();

foreach (var space in await host.ListNamespacesAsync(token))      // S15F1
{
    Console.WriteLine(space);

    foreach (var entry in await host.RequestDirectoryAsync(space, token))   // S15F3
    {
        // RCPID, RCPVER, LENGTH and the attribute pairs, one entry per recipe.
        Console.WriteLine($"  {entry.Id} - {entry.Length} bytes, {entry.Attributes.Count} attribute(s)");
    }
}

await host.CreateNamespaceAsync("DEV", token);                     // S15F15

var space = await host.RequestSpaceAsync("PROD", token);           // S15F39 - null if not kept
```

**The directory is the one question S15F1 could not answer.** A host could ask which namespaces a
machine had and then had to be told the recipes' identifiers out of band; S15F3 lists them with
their sizes and their attributes. An **empty** answer covers three things, because S15F4 carries no
acknowledgement item: a namespace with none, a namespace the machine does not have, and a machine
whose store serves no directory. The equipment logs which of the three it answered.

A namespace has attributes of its own, and a recipe has an owner:

```csharp
// S15F51. The value comes back as the item the machine holds - text here, but a U4 or a list if
// that is what the application set, because a SECS-II item carries its own format.
using var description = await host.RequestNamespaceAttributeAsync("PROD", "DESCRIPTION", token);

Console.WriteLine(description?.GetString() ?? "(none)");

// S15F49. RCPOWNER has two candidate readings in the reference - a name, or the BOOLEAN its
// rival RCPOWCODE suggests - and this library picks neither: send whichever the far end expects.
using var owner = SecsItem.A("mes-7");

await host.SetOwnerAsync("PROD", "ETCH-7", owner, token);
```

**Both halves of those two are not on the wire.** Nothing in stream 15 sets a namespace attribute,
so the machine's side of S15F51 is `RecipeInMemoryStore.SetNamespaceAttribute`; and nothing reads an
owner back, so the host's only confirmation is S15F50's single acceptance code and the machine's own
`Owner`. Each is half a capability in the standard and whole here, which is stream 21's position for
item attributes and stream 8's for a named control program.

Sending is two transactions, and this package keeps them two:

```csharp
var recipe = await File.ReadAllBytesAsync("etch-7.rcp", token);

var grant = await host.RequestDownloadAsync(                       // S15F5
    new RecipeDownloadRequest { Namespace = "PROD", Id = "ETCH-7", Length = (uint)recipe.Length },
    token);

if (grant == RecipeAcknowledgement.Accepted)
{
    var acknowledgement = await host.SendAsync("PROD", "ETCH-7", recipe, token);   // S15F7
}
```

`RequestDownloadAsync` and `SendAsync` are separate because a host that wants to see the grant
before committing megabytes is the entire reason the request exists. `DownloadAsync` does both for
a caller with nothing to decide in between:

```csharp
var (grant, acknowledgement) = await host.DownloadAsync("PROD", "ETCH-7", recipe, token);

// acknowledgement is null when the grant was refused: there was no S15F7, so there is no second RMACK.
```

**Unlike stream 8's load inquire, this request names what is coming.** S8F1 carries only a length,
because a machine has one boot program and it is anonymous; a recipe has a namespace and an
identifier.

Fetching is one transaction, and **the machine can say no**:

```csharp
var (acknowledgement, recipe) = await host.UploadAsync("PROD", "ETCH-7", token);   // S15F9

// recipe is null when the machine refused - and it CAN refuse, because S15F10 carries RMACK
// and PPBODY together. Stream 8's S8F6 has no code at all, which is why
// Barbatos.SecsGem.ControlPrograms has to advise asking the revision first.

// Or only if it is the version you expect - S20F13, refused for any other:
var (same, current) = await host.UploadAsync("PROD", "ETCH-7", RecipeVersion.FromText("2.0.1"), token);
```

Moving one about, which needs no transfer at all:

```csharp
await host.RenameAsync("PROD", "ETCH-7", "ETCH-8", token);            // S15F19 - stays in PROD
await host.CopyAsync("PROD", "ETCH-8", "DEV", "ETCH-8", token);       // S15F21 - may cross
```

**A rename stays inside its namespace and a copy may cross**, because S15F19 carries one `RCPSPEC`
and S15F21 carries two. Moving a recipe between namespaces in stream 15 is a copy and then a
delete; stream 20 does it in one transaction, and Rejected there means nothing changed:

```csharp
await host.MoveAsync("DEV", "ETCH-8", "ARCHIVE", "ETCH-8-2024", token); // S20F15 - name and namespace
```

And holding one still while you work on it:

```csharp
var (locked, token2) = await host.LockAsync("PROD", "ETCH-8", token);  // S15F23

if (locked == RecipeAcknowledgement.Accepted)
{
    // ... and S15F25 is the only way back. Keep the token: stream 15 has no message that asks
    // what locks a machine is holding - stream 20's S20F25 does, below.
    await host.UnlockAsync("PROD", "ETCH-8", token2!, token);          // S15F25
}
```

**What a lock prevents is the machine's business.** E5 defines the transaction and says nothing
about what it stops - `RecipeInMemoryStore` refuses a download, a delete and a rename while a recipe
is locked, and another machine may not. Nothing on the wire says which.

And asking what the machine is set up to run, which is the one read-back this stream has:

```csharp
await host.SelectAsync("PROD", "ETCH-7", token);                        // S15F31

if (await host.RequestCurrentRecipeAsync("PROD", token) is { } current)  // S15F35
{
    Console.WriteLine($"{current.RecipeId} {current.Version}");          // ETCH-7
}
```

**`null` is nothing selected**, and it is the only answer S15F36 has for it: that reply carries no
`RMACK`, so a zero-length body is how the row says no - the convention S7F6, S7F26, S6F16, S6F20 and
S6F28 all use, and S15F28, S15F38, S15F40, S15F52 and S20F26 beside it. **Only that body means it.**
One that says something this end cannot read throws `SecsException` at all six, where it used to
come back as the same `null` or `false`: a host told a recipe is not there sends it, and one told
nothing is locked takes the lock. So do S15F28 and S15F52 naming another attribute than the one
asked for, because the value comes back alone.

**The version is `RCPVER`, carried untouched**, because the reference never defines it - see
[`RecipeVersion`](API-REFERENCE.md#recipeversion). A `null` version is a machine that keeps none,
which is a different fact from nothing being selected and arrives as a different body.

**A host sets one with S20F11**, the versioned download [above](#the-versioned-download-s20f9-and-s20f11),
and an application with the store's own door. S15F4 and S15F36 both carry `RCPVER` and nothing in
stream 15 sets it: the two rows in the reference that do are S19F7 and S20F11, and until a chapter
read the firmer-row measure one row at a time, every `RCPVER` this package sent was a zero-length
item whatever the store held. The store's door came first and stays, for what an application knows
that no host sent:

```csharp
// The machine's side, set wherever the application knows: the in-memory store takes it directly,
// and RecipeFileStore writes it down, because a version moves when a recipe is downloaded again
// and a start-up cannot put it back the way it puts configuration back.
machineRecipes.SetVersion("PROD", "ETCH-7", RecipeVersion.FromText("1.4.2"));

await fileRecipes.SetVersionAsync("PROD", "ETCH-7", RecipeVersion.FromText("1.4.2"), token);
```

It takes a `RecipeVersion` and not a string for the reason the owner takes a `SecsItem`: the item
goes out as whatever came in, so a version set as a `U4` reads back as a `U4`. `FromText` is the
shortest way in and is the reading the dictionary's unused `RCPVERS` would give.

Asking whether a recipe is valid, which is the machine's judgement and never this package's:

```csharp
var validation = await host.ValidateAsync("PROD", "ETCH-7", token);    // S15F43

if (!validation.IsValid)
{
    // The names are the machine's reason - usually the attributes it found fault with.
    Console.WriteLine($"ETCH-7 is {validation}");                     // not valid: TIME, PRESSURE
}
```

**Valid means the machine confirmed it, and nothing else does.** `VALACK` is undefined, and an
untabled acknowledgement reads zero as accepted off the reference's tabled `*ACK` items - `ACKC8`'s
reading in stream 8, `ACKC21`'s in stream 21. Its anagram `VLAACK` is defined at S2F46, which
`Barbatos.SecsGem.Gem` serves, with 0 "match confirmed" and 1 "mismatch detected" - and whether that
is the same item or a collision, it says the same about zero, so the rivalry puts no byte in doubt.
A machine with no rules, or no such recipe, sends 1 and no names: a host cannot tell those from a
recipe that failed, and should not try, because none of the three is a confirmation. The shape is
S2F46's too: an acknowledgement and then a list of what it is about.

And the rest:

```csharp
await host.AbortAsync("PROD", "ETCH-7", token);          // S15F53 - aborting is not deleting
await host.DeleteAsync("PROD", "ETCH-7", token);         // S15F13
await host.DeleteNamespaceAsync("PROD", token);          // S15F17 - the dangerous one
```

## The equipment

```csharp
services
    .AddSecsGem(configure: link => link.Mode = HsmsConnectionMode.Passive)
    .UseTcpTransport(listenPort: 5000)
    .AddRecipeEquipment();          // in memory; see the three ways in below
```

Three ways in, one declaration behind them:

| call | the store |
| --- | --- |
| `AddRecipeEquipment()` | `RecipeInMemoryStore` - a simulator, a test, a controller that passes recipes straight on |
| `AddRecipeFileEquipment(directory)` | `RecipeFileStore` - a recipe survives the restart |
| `AddRecipeEquipment<MyStore>()` / `AddRecipeEquipment(store)` | yours, by type or already built |

`IRecipeStore` is twenty-nine methods, one per pair but two: `ListNamespacesAsync`, `ListRecipesAsync`,
`CreateNamespaceAsync`, `DeleteNamespaceAsync`, `RequestDownloadAsync`, `SaveAsync`, `LoadAsync`,
`DeleteAsync`, `SelectAsync`, `AbortAsync`, `RenameAsync`, `CopyAsync`, `LockAsync`,
`UnlockAsync`, `CurrentAsync`, `GetAttributeAsync`, `SetAttributeAsync`, `SetOwnerAsync`,
`GetNamespaceAttributeAsync`, `ExistsAsync`, `SetAutoSelectAsync`, `GetSpaceAsync` and
`ValidateAsync` - and stream
20's six: an
overload each of `RequestDownloadAsync`, `SaveAsync` and `LoadAsync` that takes a `RecipeVersion`,
`MoveAsync`, an overload of `LockAsync` that takes an owner, and `GetLockStatusAsync`. S20F3 and
S19F3 are the two without a member of their own, being `ListRecipesAsync` with its `IsLocked` or its
`StoredAt` read. Each is awaited inside the
transaction the host is waiting on, so none should be slow - writing a recipe to flash while a host
holds its T3 open is how a download times out.

**Nine of the twenty-nine have no body and twenty do**, and the line between them is when they arrived
rather than what they do. The nine shipped with this interface; everything from the rename onwards
came later, so they are default implementations and **a store written against the nine still
compiles**. For twelve of the twenty the default is `Rejected`, which is also the honest answer: a machine that
will not rename a recipe says so with the one refusal code S15F20 has, and E5 has no code for "I do
not implement this". Seven answer rows that carry no acknowledgement at all, so their
defaults are the other shape those rows have: `CurrentAsync` says nothing is selected,
`GetAttributeAsync` and `GetNamespaceAttributeAsync` say the attribute is unset, `ListRecipesAsync`
says there is no such namespace, `GetLockStatusAsync` says nothing about the lock, `GetSpaceAsync`
says the store keeps no account of space - one zero-length body each - and `ExistsAsync` says the recipe is not there, which is the only answer a single
`BOOLEAN` has. And `ValidateAsync` gives no verdict, which goes out as `VALACK` 1 - not confirmed.

**The validate has its rules in the application and not in the store**, because E5 never says
what a valid recipe is. Both shipped stores take a `Validator` - a function from a
`RecipeValidationContext`, holding the recipe's body, version and attributes, to a
`RecipeValidation` - and without one answer `null`:

```csharp
machineRecipes.Validator = context => context.Recipe.Body.Length > 0
    ? new RecipeValidation { IsValid = true }
    : new RecipeValidation { IsValid = false, AttributeNames = ["PPBODY"] };
```

It is asked only for a recipe the store holds, outside any lock, so it may read the store back; a
locked recipe is validated like any other, a validate being a read. `RecipeFileStore` does not
write it down - it is the machine's wiring, supplied on every start like the directory - and a
verdict is computed from what is held, so nothing about a validate outlives the process.

**Two of them have their other half in the store's API and not in the stream.** No row sets
a namespace attribute, so `RecipeInMemoryStore.SetNamespaceAttribute` is the only door there is -
`ItemStore.Add`'s position in stream 21 and `ControlProgramStore.Add`'s in stream 8. And no row
*reads* a recipe's owner, so `Owner` is the mirror: the write is on the wire and the read is not.
A recipe's version used to be the third, reported by two rows and set by none this package served;
the versioned `SaveAsync` is its door on the wire now, and `SetVersion` stays beside it.

A recipe read off the wire is **copied** before it reaches the store, because the item it arrived in
borrows pooled memory and is released with its message.

### Stream 15's namespace space, S15F39

**S15F40 reports how much recipe body a namespace can still take, and how much it can take at all -
in bytes, because that is the unit of the number it is compared with.** A host asks so it can
compare the space left with the `LENGTH` it is about to declare at S15F5, and this package reads
`LENGTH` as the byte count of a `PPBODY`. `SPACEAVAIL` and `SPACETOTAL` are undefined; their format
is `RMSPACE`'s, a `U4` the dictionary defines and no row names, and why the row is served at all is
[below](#the-four-pairs-that-are-not-here-row-by-row).

```csharp
// The machine: a budget per namespace, off until it is set.
var machineRecipes = new RecipeInMemoryStore { NamespaceCapacity = 64 * 1024 * 1024 };

// The host: S15F39, then a download that cannot be refused for want of room.
if (await host.RequestSpaceAsync("PROD", token) is { } space)
{
    Console.WriteLine(space);                          // 54 of 100 bytes free

    if ((uint)recipe.Length <= space.Available)
    {
        await host.DownloadAsync("PROD", "ETCH-9", recipe, token);
    }
}
```

What the space is, decided once for both stores:

- **The capacity, less the bodies the namespace holds and the lengths granted into it.** A grant
  **reserves** its length until the recipe arrives, so a download declaring no more than the space
  reported is never refused for want of it - which is the whole of what the figure is for. A second
  grant for the same recipe replaces the first one's reservation rather than adding to it.
- **Every row that adds bytes to a namespace is checked against it**: the grant at S15F5 and S20F9,
  the copy at S15F21, and the move at S20F15 into another namespace. A rename within one adds
  nothing and is not checked. A recipe sent over another is counted at its old size until the new
  one arrives, which refuses a little early rather than late.
- **`MaximumLength` is not a space** and is not reported: it limits one recipe, so a namespace with
  ten megabytes free still refuses a recipe of two if that is one - with the one refusal code every
  other reason here shares.
- **Off by default.** Without a `NamespaceCapacity` nothing is checked - a limit nobody configured
  would refuse a download that worked before this existed - and S15F40 goes out as a zero-length
  list, as it does for a namespace the machine does not have. The equipment logs which of the two
  it answered. One figure serves every namespace; a machine that budgets them differently writes an
  `IRecipeStore` whose `GetSpaceAsync` says so.
- **The application's door is not checked.** `Add` puts a recipe where the application says, and a
  namespace it fills past its capacity reports no space left rather than a figure below zero.
- **A host reads any unsigned format** and clamps it to a `U4`, because a machine with more than
  four gigabytes free is not lying; a body that is not two numbers comes back as `null`, and a
  warning says so. The clamp is right here where it was wrong for a declared length: a clamp
  keeps order and loses identity, and a space is only ever compared with a `LENGTH`, which is a
  `U4` - every comparison comes out the same. (The directory's length column keeps one too, for
  another reason: this end only reports it, and `RecipeDirectoryEntry.Length` cannot say
  "unreadable".)

`RecipeFileStore` takes the same property and does **not** write it down: it is configuration,
supplied on every start like the directory. What it is measured against is durable already, and the
reservations are not, so a restart gives back the space an unfinished download had held -
[below](#what-a-restart-keeps-and-what-it-ends).

### Whose item is it

An attribute's value is a `SecsItem`, which is the whole point - a SECS-II item carries its own
format, so nothing here chooses between the two readings `RCPATTRVAL` has. It does mean the question
of **who owns it** has an answer at every hand-off, and two of those answers were wrong for a
chapter:

- **A store keeps what it is given.** The equipment copies the value out of the arriving S15F29
  before calling `SetAttributeAsync`, because a payload of a kilobyte or more borrows a buffer the
  codec hands back to its pool when the message is disposed - the same reason a recipe body is
  copied. An application calling the store directly hands over an item it must not then dispose.
- **A reply is built from fresh items.** `RecipeCodec` decodes a new item out of the stored bytes
  for S15F28 and for every entry of S15F4, because an item handed to a `SecsMessage` is disposed
  with it - so a reply carrying a store's own value straight out would destroy it on the way.
- **`RecipeHost` hands back copies.** `RequestAttributeAsync`, `RequestNamespaceAttributeAsync` and
  `RequestDirectoryAsync` all decode fresh items, so what they return outlives the reply; those are
  the caller's to dispose.

Neither mistake could be seen with a text attribute: an `A[n]` decodes into a string, which owns
nothing. Only an array format above the codec's pooling threshold borrows anything, and
`RecipeDirectoryTests` drives a 4 KiB `B[n]` for that reason.

And the `B[n]` has to come from the **codec**: `SecsItem.B(someArray)` borrows nothing however large
it is, so a test that hands a store one of those proves nothing about a reply that disposes it. A
namespace attribute can only reach a store from an application, there being no row that sets one, so
`RecipeOwnerTests` decodes its two values by hand to get the pooled kind.

All three answers hold for the **owner** and for a **namespace attribute** as well, because both are
`SecsItem` values for the same reason an attribute is: `RCPOWNER`'s two readings are a name and a
`BOOLEAN`, and nothing here picks one. `RecipeOwnerTests` drives two 4 KiB owners rather than one,
because `ArrayPool` keeps a single buffer per bucket in the returning thread's own slot and the
thread that disposes a message is never the test's.

Both mistakes were then looked for in every other package here, and **the reply half was found once
more** - `Barbatos.SecsGem.ItemTransfer` put a store's own `ATTRDATA` straight into S21F4, which is
the same hand-off of the same two E39 items. Nothing else carries an item it did not make:
`Barbatos.SecsGem.DataSets` and `Barbatos.SecsGem.Objects` both hold encoded bytes and decode fresh,
and `Barbatos.SecsGem.Gem` states at every delegate which end owns what. `IRecipeStore` now says the
ownership rule on `GetAttributeAsync` itself, because it was in `RecipeCodec`'s remarks and nowhere a
store's author would read it.

### Seven rules `RecipeInMemoryStore` makes up

Sixteen of the thirty-one replies carry one `RMACK` and nothing else, and four more carry one beside
a payload - so every refusal looks like every other on the wire. One carries a verdict of its own,
S15F44's `VALACK`, whose rules are the application's. The remaining ten carry no
acknowledgement at all: S15F2 is a list of namespaces, S15F4, S19F4 and S20F4 directories, S15F28 a
recipe's attribute, S15F52 a namespace's, S15F36 the current recipe, S15F38 one `BOOLEAN`, S15F40
two numbers and S20F26 a lock status. Those figures read fifteen, three and nine of twenty-seven
for several chapters after they had stopped being true, and are counted off the catalogue now. Each of these is therefore tested
against the store, where the *reason* can be pinned:

- **A download must be granted before it is sent**, and the grant is keyed on the namespace *and*
  the identifier - a recipe granted for `DEV` must not land in `PROD`.
- **`LENGTH` is compared with what arrives**, as an equality: a recipe shorter than declared is as
  wrong as one longer.
- **A namespace must exist**, checked at the grant *and again* at the send. Two transactions mean
  the machine's state can change in between, and without the second check a recipe would land in a
  namespace S15F2 does not list.
- **A namespace that still holds recipes is not deleted.** S15F17 names no recipe, so one message
  could otherwise take a whole directory with it. The host has to delete the recipes first.
- **A name that is taken is not written over** - not by a rename, not by a move, not by a copy, not
  by a namespace create. A host that got an acceptance would believe both recipes still existed.
- **A locked recipe is not changed:** not sent over, not deleted, not renamed or moved, and its
  owner is not set. The download is refused at the **grant** and again at the send, for the same reason the
  namespace is checked twice.
- **A lock is released only by the token it was taken with**, compared byte for byte - there is no
  canonical form to compare, because `RCPLOCKID` has no defined format.
- **A lock taken in an owner's name keeps the owner beside it**, as one value, and reports both and
  the token to an S20F25.

The third and fourth have no counterpart in streams 8, 13 or 21, because stream 15 is the only one
of the four with a **two-level space**: it can create and delete the container as well as the
contents. The last two have no counterpart anywhere in this repository, because stream 15 is the
only stream here with a lock - and since E5 defines the transaction without saying what a lock
prevents, **everything the lock actually stops is this class's invention**. A rename also carries
one rule of its own that a delete does not: **the selection follows the recipe**, where a delete
clears it, because the machine is still set up to run the same bytes. And stream 20's download
brings three more of the store's, given [with it](#the-versioned-download-s20f9-and-s20f11): the
version is bound to the grant, the two downloads do not cross, and a body sent without a version
clears the one held. Its lock rows bring [one](#the-lock-rows-s20f3-s20f21-and-s20f25): a lock
taken in an owner's name reports that owner, and the token that releases it, to whoever asks. And
stream 19's directory brings [one](#stream-19s-timed-directory-s19f3): a recipe's time is when its
body was stored, so a send sets it and a rename, a move or a copy carries it. And the namespace
space brings [one](#stream-15s-namespace-space-s15f39), the only one that is off until it is
configured: with a `NamespaceCapacity`, nothing a host sends puts a namespace past it.

There is no snapshot pair, for the reason the other transfer packages give: a recipe is not state a
machine claims about itself, so it survives a restart through an implementation. That
implementation is the next section.

## A store that outlives the process

```csharp
services
    .AddSecsGem(configure: link => link.Mode = HsmsConnectionMode.Passive)
    .UseTcpTransport(listenPort: 5000)
    .AddRecipeFileEquipment(Path.Combine(AppContext.BaseDirectory, "recipes"));
```

`RecipeFileStore` keeps each recipe in a file and adopts whatever is in the directory when it is
constructed. The shape is `GemFileSpool`'s, and so are its reasons: **one file per recipe rather
than one log**, because a log needs a durable cursor, compaction and a checksum to find the record a
power cut caught halfway, where a file per recipe replaces all three with a rename - the record is
written under a temporary name, and `File.Move` within one directory is atomic. Writes go through
`FileOptions.WriteThrough`, which is a disk round trip per recipe and is the point: a buffered write
the operating system has not flushed is exactly what a power cut takes.

The mechanism itself lives in `src/Shared/DurableRecordDirectory.cs` and is **compiled into all four
transfer packages** - streams 8, 13, 15 and 21 - because what they share is a mechanism and not a
rule, and no one of the four may depend on another. Each store keeps its own framing and its own
rules; a recipe's record is two fields and a payload. The GEM spool deliberately keeps its own copy,
being a queue with a head and a capacity that never parses a record to know what it holds.

**A file name carries nothing but a sequence number**, and the namespace and identifier live inside
the record. Both halves of that matter:

- Identity inside the record is what lets a store adopt a directory it has never seen - and it
  means **no name a host chose is ever part of a path**. `RCPID` is an `A[n]` and nothing in E5
  stops a host sending `CON`, `../escape` or two identifiers differing only in case; none of those
  can escape a directory, collide with a Windows device name or become one recipe here.
- And because the file name says nothing about which recipe it holds, a **rename**, a **move** to
  another namespace and an overwriting **save** are each a single atomic rewrite of one file. A
  recipe never has two records, so no interruption can leave a duplicate for the next start to
  choose between.
- **A rewrite the disk refuses leaves the store as it was.** A rename or a move carries the
  recipe's attributes, owner, version and flag across in memory before the record is written,
  because the write reads them; if the write throws they go back, so the store never files under
  the new name what the disk still holds under the old - the host gets no reply and asks again.
  Once the record is written the index follows it at once, before the side files, so a refused
  side file cannot leave the running store and a restart disagreeing about where the recipe is.
  Both were defects in the rename until S20F15 made somebody check what one step leaves behind.

The index is in memory and the files are the durable copy, so listing, locking and refusing cost no
directory scan. Unlike the spool the bodies are **not** held: a machine with a hundred recipes of a
megabyte should not carry a hundred megabytes to answer S15F9.

### What a restart keeps, and what it ends

| | survives | why |
| --- | --- | --- |
| namespaces | yes | what a host asked for - and an empty one is in the small file, since it has no record to be read off |
| recipes | yes | what a host sent |
| locks | yes | what a host took, as the **encoded item** it minted, so the token that took it still releases it |
| lock owners | yes | what a host named - in a small file of their own, each entry naming its lock's token, so an owner comes back only beside the lock it was written for |
| the selection | yes | what a host chose |
| when each recipe was stored | yes | a fact about a record a host sent, as the spool's `SpoolStartTime` is the oldest held message's own timestamp - so a restart is not a send and reports the send's time, and a directory written before this file existed reports **no** time rather than the restart's |
| download grants | **no** | a transaction in flight: the S15F5 was answered, the S15F7 never came - so the space each grant reserved comes back too |
| the namespace capacity | **no** | configuration, supplied on every start like the directory - and what it is measured against, the bodies, is on the disk already |

That is the rule every state machine in this repository keeps - **what a host told the machine comes
back, what was in progress ends the way an interruption ends** - and the grant is the one line of it
this package has to make a choice about. `GrantedCount` is zero on every open, so a host that was
cut off mid-download asks again.

There is still **no `Capture` and no `Restore`**, and that is deliberate rather than missing: this
is durable through an implementation, like the GEM spool, and a snapshot pair here would be a third
mechanism over two.

A lock therefore **outlives the host that took it**, and that consequence is E5's and not this
class's: nothing in E5 forces a lock open. Stream 15 has no message that asks which recipes are
locked either; stream 20's S20F25 does, and it hands the token back, so a host that lost one can ask
and release. `ForgetLocksAsync()` is the door the standard does not give at all, for the operator
who has to get the machine working again - deliberately not reachable from the wire, and logged as
something nobody asked for.

### A directory somebody else has been in

Four things can be found in a directory that this store did not put there, and each has an answer
rather than a crash:

- An **unfinished write** (`*.writing`) is deleted. The rename never happened, so nothing was ever
  told the recipe arrived.
- A file whose name is **not a sequence number** is left alone: this store did not write it.
- A record this version **cannot read** is left alone too, not deleted - a downgrade should not
  throw away a fab's recipes - and counted in the opening log line.
- A **truncated** record is refused rather than handed over short, because the body's length is in
  the header as well as implied by the file's. That is the check S15F7's own `LENGTH` makes on the
  wire, made again against the disk.

And two records holding one recipe - which this layout cannot produce, so somebody copied files in -
keeps the higher sequence and deletes the other, because leaving both would make the answer depend
on the order the file system happened to enumerate them in.

## What can be refused, and what cannot

Nearly every acknowledgement in this package is an `RMACK`, which is **defined** - and that is a change from the
last three chapters, where `ACKC8`, `ACKC21`, `ABTACK` and `DELACK` had no tables at all and a zero
had to be read off a family of siblings. Here the table is quoted: 0 accepted, 1 rejected, 2 to 63
reserved.

So `RecipeAcknowledgement` has **three members** and the third is honest, where
`ItemAcknowledgement` deliberately has two: a named reserved range means the reference anticipated
codes it did not define, which is the same shape `GRANT` has. A code in that range reads as `Other`
and goes to the log.

**A namespace nobody could read is one of the refusals.** A machine with a single unnamed namespace
is an ordinary machine and the empty string is how a host names it, so an `RCPSPEC` that arrived as
a list or a float used to be read as that one - and the delete, the copy or the rename was carried
out there. Only an item with nothing in it means the unnamed namespace now. And an identifier sent
as several numbers is no longer the recipe the first of them names.

What the acknowledgement still cannot do is say **why**. There is one refusal code, and the verify
data's `VFACK`, which would have carried a reason, is among the four left out. The one reply that
carries a reason is S15F44, and its reason is about a recipe's contents rather than a refused
transaction: `VALACK` and then the attribute names the machine found fault with. `VALACK` has no
table, so it is read the way every untabled acknowledgement here is - zero accepted, anything else
not - and its anagram `VLAACK` agrees about zero.

An `RMACK` item carrying **no value** throws rather than falling through to a zero. Zero means
accepted, so a machine that sent `B,0` said nothing, and nothing is not yes.

**A `LENGTH` is read as itself or not at all.** S15F5's and S20F9's - what the store reserves and
what S15F7's body is checked against - refuse the request when no `U4` holds them, or when they are
there and are not a number, where they used to be clamped onto 4294967295 or read as nought. A clamp
keeps order and loses identity, and a declared length is matched as well as ordered. S15F40's space
is the one number in the package a clamp is right for, because a host only ever orders it against a
`LENGTH` - see [the namespace space](#stream-15s-namespace-space-s15f39).

**A directory of n is n, or no answer.** S15F2, S15F4, S20F4 and S19F4 are compared with what a host
holds, so a recipe or a namespace missing from one is one the machine does not have - and a host
sends it again. An entry that named nothing used to be left out and logged, on the reading S15F36
gives an empty `RCPID`; that row answers one question about one recipe, and these answer for every
recipe there is. The host throws `SecsException` for it now, and for an attribute with no name or no
value. A column that is only absent costs that column: an entry may still be as short as its name.

**The length in a directory is reported**, handed to the caller and neither matched nor ordered, so
`RecipeDirectoryEntry.Length` is a `uint?`. An S15F4 or S20F4 entry whose length is empty, is not a
number or is past any `U4` still lists its recipe, with `null` where nought used to say the recipe
was empty; a store that does not know leaves it `null`, and the field goes out zero-length.

## The four pairs that are not here, row by row

**Three** reasons now - **one** row turns on a field nothing defines, **two** need a value only
the machine could produce, and **one** adds something no host can see - and it was four reasons
until the attribute pair retired one and the directory retired another, then three until the owner
and the namespace attribute went in, then two until the validate did, and the middle one held a
third row until [the namespace space](#stream-15s-namespace-space-s15f39) went in. **Not one of the
four is refused for being undefined**, which was the shape of the old list and was never the
argument: three packages here carry an undefined field untouched, and twenty-six rows this one
serves - primaries and replies, in all three of its streams - carry an undefined name. That figure
read twenty-one for several chapters after it had stopped being true; it is counted off the
catalogue, and the namespace space's reply is one of the twenty-six.

It was thirteen until the attribute pair went in, and that one is worth its own paragraph because
the measure it was refused on is **retired**. S15F27 and S15F29 carry `RCPATTRVAL`, which has two
candidate readings that disagree - the RCP family's own `RCPATTRDATA` is an `A[n]` and E39's
`ATTRDATA` is an `L[n]` - and the refusal was that the two put different bytes out. True, and it
decides nothing: **a SECS-II item carries its own format**. The value a host sets comes back as the
item it was sent as, so nothing here chooses, and the host that reads one is the host that wrote it.
That is `DSDATA`'s answer in stream 13, `ITEMDATA`'s in stream 21 and this package's own lock
token's. `RCPATTRNAME` beside it read off `RCPATTRID`, a defined `A[n]` the messages never name.

That paragraph used to end by naming two rows the measure **was** right about - S15F51, the
namespace attribute, and S15F49, the owner - and both are served now, which is the next section.

It was fourteen until the current recipe went in, and that row is worth a paragraph here for what it
was refused over. **A shape needs a size.** S15F36 is two items and no acknowledgement, and the
refusal said no served row of this package had that shape - true, and the sibling a nesting comes
from need not be in this package: S7F6 is an identifier and a second field, flat, recorded exactly
as this row is. The other half, that there was no way to read "nothing is selected", is answered by
five served rows in three packages - **a reply with no acknowledgement item says no with a
zero-length body**.

It was eleven until the **directory** went in, and that row is where the shape measure ran out. The
refusal was right that a flat body of two items has one reading where a list of entries has as many
as there are nestings - and the sibling that settles this one had been served two chapters earlier.
**S7F36** is the formatted process program directory: a list of entries, one per program, each entry
being its row's items in order and ending in a nested list of the group that repeats. S15F4 is that
with a recipe's columns, and the pair at the end of each entry is written by the same code that
writes S15F28, so the two rows cannot drift apart. The other reading - one attribute pair per entry,
and a recipe repeated once per attribute - is the kind a served row teaches you to doubt.

So **nothing here is refused for its shape any more**, and the revision history, which was the sixth
row on that measure, keeps a reason about a field instead: S15F48 is three flat items and the third
of them is a value with no name beside it, which no row of the stream ever sets.

It was eight until the **existence question** and the **auto-select flag** went in, and those two
are where *the field the row turns on* was read one row at a time. That measure had been re-read
once, for what stands in the gap's slot; what nobody had asked is whether the row turns on the field
at all. Of the twelve it held, only **three** carry it alone - and for the two flags, the reference
answers the slot question by itself:

> **The reference's own vocabulary for a flag is a `BOOLEAN`, fifteen times out of fifteen.**

Every item it defines as a `BOOLEAN` is a yes-or-no flag, and three of the fifteen are the recipe
family's own that no row names - `RCPOWCODE`, `RCPRENAME` and `RCPUPDT`. So `RCPEXIST` and `AUTOSEL`
read off a family, the way `ACKC8`'s zero read off eight defined `ACKCn` siblings, and a boolean
needs no code table to be told from its opposite. That is exactly what S6F29's `NRED` went in on,
reached there by the narrower route of a slot in a twin row - which these two do not have and did
not need.

What the auto-select flag *means* is this store's invention, because E5 defines the transaction and
never says when an auto-selected recipe would be selected. So the store records it, nothing in this
package selects anything because of it, and `IsAutomatic` is how an application reads it and decides
- the recipe lock's position, where the standard gives the transaction and leaves out every
consequence. `RecipeFileStore` writes it down with no argument needed: **a host** sets this one, so
the rule applies as written.

It was ten until the **owner** and the **namespace attribute** went in, and those two are where
*producer and reader* was read one row at a time. The rule is right and had been applied past its
edge:

> **An opaque field is safe when the end that must read it is the end that produced it.**

Both rows cross from one end to the other, so both looked refused. But the rule asks *which end
must read it*, and for these two the answer is **neither**:

- **`RCPOWNER` is named by exactly one row in the whole reference.** Nothing asks who owns a recipe
  and E5 never says what owning one prevents, so no parser depends on the format and the store
  keeps whichever item arrived - a name or the `BOOLEAN` its rival `RCPOWCODE` suggests. What
  ownership *means* is the application's, which is the lock's own position in this stream.
- **A namespace attribute has no set row, and that is stream 21's position exactly.** The refusal
  had been that the machine would therefore be minting the value; stream 21's item attributes have
  no set row either - `ATTRDATA` appears in one row of the stream and that row is the reply - and
  `Barbatos.SecsGem.ItemTransfer` serves the get with the value coming off its store as an item the
  application put there. The machine mints nothing; the application hands it over.

What survives the re-read is the two rows where some code must *act* on the value rather than
carry it: `CHECKSUM`, which the machine has to **recompute** to answer at all; and S15F48's third
column, a value with **no name beside it**, where both served attribute replies carry the pair. It
was three until the namespace space went in - two numbers a host does arithmetic with in a unit
nobody states, which turned out to be stated by the arithmetic itself. Stream 7 shows what the
alternative to a checksum looks like - its three verify rows send the whole body and compare bytes,
and all three are served in `Barbatos.SecsGem.Gem`.

It was six until the **validate** went in, and that one fell to a question none of the others had
been asked: **would this reason refuse a row the package already serves?** S15F43 was kept for the
list of names beside its verdict, because "nothing in the reference declares what a recipe's
attributes are" - and S15F4, served since the directory went in, lists every recipe's attributes,
while S15F27 and S15F29 get and set them. The verdict was never the reason either, `VALACK` being
an untabled acknowledgement read the way `ACKC8` is. So the row is served, and what makes a recipe
valid is the machine's own: a validator the application supplies, or "not confirmed" without one -
the lock's position again, where E5 gives the transaction and leaves out every rule.

The **revision compare** leaned on the same sentence, and its verdict now stands in a served slot:
S15F46 is S15F44 with `CMPRESULT` where `VALACK` is. Every field of it reads. What it adds is a
**second revision**, and no host can see one - every row this package serves addresses a recipe by
namespace and identifier alone, S15F4 lists one version beside each, and S20F11 replaces the
version it carries rather than adding one. S15F47's history, the row that would list revisions, is
refused, and S20F13's upload by version - served since - fetches the one revision a store here
holds, so the compare would report on operands nothing on the wire can show. It sits under the
unobservable addition, which it shared with S20F13 until the next chapter served that row.

It was five until the **namespace space** went in, and that one fell to reading the refusal's own
words back. It said the host compares the space left "against the size of what it means to send" -
which names the arithmetic, and **a comparison has the unit of its other operand**. The other
operand is `LENGTH`, and this package already reads `LENGTH` as the byte count of a `PPBODY` it can
check against what arrives. The reference has no unit for `LENGTH` either, and four grants in this
repository compare one with the room a store has left anyway - `PPGNT`'s "No space" at S7F2,
`GRANT`'s "No space available" at S8F2 and S21F2, and this package's own S15F6 - so "nobody sets the
unit" would have refused every one of them. The family says the same thing twice in definitions no
row names: `RMSPACE`, a `U4`, is the format, and `RMGRNT`'s code 1 is "Denied - insufficient
space", the very refusal the comparison exists to predict. So the figures count bytes of recipe
body, and [the section above](#stream-15s-namespace-space-s15f39) says what the store does with
them.

| | the reason | and what it is |
| --- | --- | --- |
| **S15F11/F12** verify | **nobody defines the computation** | `CHECKSUM` is defined nowhere under any spelling - see the line below - and it is not a field that could be carried untouched either, because the machine has to **recompute** it over the body it holds to answer at all: one function, implemented at both ends, and the reference names none. Stream 7's three verify rows send the whole body instead and are served. The reply is not the obstacle - `VERIFYRSPSTAT` reads into `VFACK`'s slot |
| **S15F33/F34** execution status | **the field is the message** | `RCPSTATE` is the whole reply, and its only twin `RCPSTAT` is a `U1[1]` **with no code table**, so even taking the spelling as a misprint there are no states to report. This is the place the lock status went the other way: a lock state is a yes-or-no flag and reads as a `BOOLEAN` off fifteen of them, where an execution state has as many values as a machine has, and the end that must act on them is the host, which did not write the codes |
| **S15F45/F46** revision compare | **nobody can see a second revision** | Every field reads: `RCPVER2` extends `RCPVER` one position earlier in the same body, `CMPRESULT` stands where S15F44's `VALACK` stands, and the names are S15F44's. What the row adds is its operands - two revisions of one recipe - and every served row treats a recipe as one: S15F4 lists one version beside it and S20F11 replaces the version it sends. S15F47, the row that would list revisions, is refused; S20F13, served, fetches the one revision a store here holds; and S15F46 does not even echo which two were compared |
| **S15F47/F48** revision history | **nobody names the value** | Not a shape: S15F48 is three flat items, which is `S1F12`'s shape and `S2F30`'s. `RCPVER` is carried untouched at S15F36 and `TIME` is defined - but the third column is an `RCPATTRVAL` with **no `RCPATTRNAME` beside it**, one unnamed value per revision, and no row of stream 15 sets one. Both served attribute replies carry the pair, so a host there knows what it is holding; here the machine would mint a value only it understands |

The nesting of every row here came from a served sibling and never from the catalogue's item list,
which records the names a row's table mentions and is not a
description of the message. **A body guessed wrong is unparseable rather than merely
uninterpretable**, which ranks it below an item gap and above nothing.

**The verify is one refusal wearing three names**, which is worth a line of its own: S15F11 carries
`CHECKSUM`, S19F10 carries `CKSUM` and S21F19 carries `CHKSUM`, and the reference defines **none of
the three**. No spelling is a misspelling of something written down elsewhere - it simply never says
what a recipe checksum is - so there is nothing to carry and nothing to compare.
`SecsCatalogRecipeRegionTests` asserts all three in one breath rather than once per package.

**S19F9 was re-read for the one thing that sets it apart, and it stayed.** It is the only checksum
the machine *mints*, so a host that only compared one `CKSUM` with an earlier one would need no
algorithm at all. But no other row carries the name, so that host is asking whether a recipe has
changed - which [S19F3's time](#stream-19s-timed-directory-s19f3) already answers, set by every
send - and the row's name is the one the reference gives S15F11 and S20F19. Of its six verify
pairs, the other five carry the host's copy for the machine to compare, so a verify compares with
the verifier's own copy, and at S19F10 the verifier is the host. A checksum is **one function
implemented at two ends** whichever end compares, and the reference names no function, where every
vocabulary this repository serves as the machine's own is implemented at one end. A host that means
to check the machine's copy against its own can upload it - S15F9, or S20F13 by version - and
compare the bytes, under the one function both ends share. And S15F12's reply would read: `VFACK`
is undefined, and the dictionary's `VERIFYRSPSTAT` - a `B[1]` with OK, Denied and Verification
failed, named by no row - fills its slot the way `RAC` fills S2F20's. The checksum in the primary
is what keeps the row out.

## What is not here yet

- A recipe's **revision history**. A host can set a version now, at S20F11, but each set replaces
  the last: one body per recipe, one version beside it. S15F47 would report a list of revisions and
  nothing anywhere creates one. Its third column is the part that keeps it
  out - see the row-by-row table above - and the revision compare waits on the same absence.
  S20F13's upload by version is served, and against a store that keeps one version it fetches the
  current one; an application store that keeps history can answer it for older ones too.
- **What makes a recipe valid.** S15F43 is served and the rules are not: neither store invents
  one, and a machine whose application supplies no `Validator` answers every validate "not
  confirmed". That is the honest answer and the useless one, so a machine that has rules should
  hand them over.
- **What a recipe's owner means.** S15F49 records one and no row in the reference reads it back, so
  this package stores the item and blocks nothing with it. An application that wants ownership
  enforced reads `Owner` and decides for itself - the same arrangement the lock has, where E5
  defines the transaction and never says what it prevents.
- **A namespace attribute that survives a restart.** `RecipeFileStore` writes down everything a
  host sent it and a namespace attribute is not that: no row sets one, so it reaches the store the
  way the directory path and the logger do, on every start. The service program store leaves its
  `Run` delegate out of its records for the identical reason. An application that wants them
  durable keeps them wherever it keeps the rest of its configuration and sets them at start-up.
- **A space per namespace.** `NamespaceCapacity` is one figure for every namespace, which is what a
  machine with one disk has; a machine that budgets `PROD` and `DEV` differently writes an
  `IRecipeStore` and answers `GetSpaceAsync` itself. Nor is the capacity written down - it is
  configuration, for the namespace attribute's reason.

## Documentation

- Concepts and worked examples: this file.
- Member-by-member reference: [`API-REFERENCE.md`](API-REFERENCE.md).
- Repository overview: [Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem).

## Status

Version 0.1.0 - the public surface is still settling. See the roadmap in the
[repository README](https://github.com/Barbatos-Labs/Barbatos.SecsGem#roadmap).
