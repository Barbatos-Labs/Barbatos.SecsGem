# Barbatos.SecsGem.Recipes - API reference

Namespace `Barbatos.SecsGem.Recipes`, except where noted. Concepts and worked examples live in
[`README.md`](README.md); this page is member-by-member.

- [The two ends](#the-two-ends)
  - [`RecipeHost`](#recipehost)
  - [`RecipeEquipment`](#recipeequipment)
- [The store](#the-store)
  - [`IRecipeStore`](#irecipestore)
  - [`RecipeInMemoryStore`](#recipeinmemorystore)
  - [`RecipeFileStore`](#recipefilestore)
- [The recipe](#the-recipe)
  - [`Recipe`](#recipe)
  - [`RecipeDownloadRequest`](#recipedownloadrequest)
  - [`RecipeDirectoryEntry`](#recipedirectoryentry)
  - [`RecipeTimedDirectoryEntry`](#recipetimeddirectoryentry)
  - [`RecipeAttribute`](#recipeattribute)
  - [`RecipeLockToken`](#recipelocktoken)
  - [`RecipeLockStatus`](#recipelockstatus)
  - [`RecipeNamespaceSpace`](#recipenamespacespace)
  - [`RecipeVersion`](#recipeversion)
  - [`RecipeValidation`](#recipevalidation)
  - [`RecipeValidationContext`](#recipevalidationcontext)
- [Codes](#codes)
  - [`RecipeAcknowledgement`](#recipeacknowledgement)
- [Registration](#registration)
- [What is not here](#what-is-not-here)

## The two ends

Stream 15 runs one way: the host sends all twenty-seven primaries and the equipment sends all
twenty-seven replies, and stream 20's seven rows and stream 19's one here travel the same way. **This
package implements stream 15, seven rows of stream 20 - the versioned download and upload, the rename
that moves and the three lock rows - and one of stream 19, the directory with a time per recipe, and
declares no other stream 19 route**: see the README on the name collision between them.

### `RecipeHost`

`sealed class RecipeHost`

| Member | Notes |
| --- | --- |
| `RecipeHost(HsmsConnection connection, ILogger<RecipeHost>? logger = null)` | Throws `ArgumentNullException` for a null connection. |
| `static IReadOnlyList<(byte Stream, byte Function)> HandledMessages` | **Empty.** Nothing in stream 15, in stream 20's seven rows or in stream 19's one arrives at a host unasked; public so the claim can be asserted. |
| `ValueTask<IReadOnlyList<string>> ListNamespacesAsync(CancellationToken = default)` | S15F1. The one primary here with no body at all. **Throws `SecsException`** for an entry that names no namespace. |
| `ValueTask<IReadOnlyList<RecipeDirectoryEntry>> RequestDirectoryAsync(string recipeNamespace, CancellationToken = default)` | S15F3. One entry per recipe, with its version, its byte count and its attributes. **Empty covers three answers** - a namespace with no recipes, one the machine does not have, and a machine whose store serves no directory - because S15F4 carries no acknowledgement item; the equipment logs which. **Throws `SecsException`** for an entry that names no recipe, or an attribute with no name or no value; a missing or unreadable length, version or lock costs that column alone. The attribute values are **copies** decoded out of the reply and are the caller's to dispose, since a payload of `PooledPayloadThreshold` bytes or more arrives in a buffer the codec reclaims when the message is disposed. |
| `ValueTask<IReadOnlyList<RecipeDirectoryEntry>> RequestDirectoryWithLocksAsync(string recipeNamespace, CancellationToken = default)` | **S20F3**: S15F3 with a lock column, `RCPLOCK`, after each entry's length - a `BOOLEAN`, read off the fifteen the reference defines. Each entry's `IsLocked` is what the machine said, and `null` where it sent the column zero-length, which is how a store that does not say answers. Everything else, empty answers, attribute copies and what it throws for included, as `RequestDirectoryAsync`. |
| `ValueTask<IReadOnlyList<RecipeTimedDirectoryEntry>> RequestDirectoryWithTimesAsync(string recipeNamespace, CancellationToken = default)` | **S19F3**, the one stream 19 row here: one entry per recipe with its version and **when its body was stored** - `RCPID`, `RCPREV` read as `RCPVER`, and `TIME`, which no served row reports for a recipe. The namespace goes out as `RCPNS` in the slot S15F3's `RCPSPEC` stands in. A `TIME` is read in this stack's sixteen characters and GEM's fourteen and twelve, all as UTC; zero-length is `null`, and text in any other form is `null` too and **counted in a warning**, never guessed at. An entry with no identifier throws `SecsException`. Empty covers the same three answers S15F3's does. The versions are copies. |
| `ValueTask<RecipeAcknowledgement> CreateNamespaceAsync(string recipeNamespace, CancellationToken = default)` | S15F15. |
| `ValueTask<RecipeNamespaceSpace?> RequestSpaceAsync(string recipeNamespace, CancellationToken = default)` | **S15F39**: how much recipe body the namespace can still take and how much it can take at all, in **bytes** - `LENGTH`'s unit, because a host compares the space left with the length it is about to declare. `null` is a zero-length reply, which covers a namespace the machine does not have and a machine that keeps no account of space; the equipment logs which. Each figure is read in **any unsigned format** and clamped to a `U4`, and a body that is there and is not two numbers throws `SecsException`. Throws `ArgumentNullException` for a null namespace. |
| `ValueTask<RecipeAcknowledgement> DeleteNamespaceAsync(string recipeNamespace, CancellationToken = default)` | S15F17. **The most destructive message here**: it names no recipe. |
| `ValueTask<RecipeAcknowledgement> RequestDownloadAsync(RecipeDownloadRequest request, CancellationToken = default)` | S15F5. Unlike stream 8's inquire, it **names** what is coming. |
| `ValueTask<RecipeAcknowledgement> SendAsync(string recipeNamespace, string recipeId, ReadOnlyMemory<byte> body, CancellationToken = default)` | S15F7. Written as a `B` - **plain bytes, not an encoded item.** |
| `ValueTask<(RecipeAcknowledgement Grant, RecipeAcknowledgement? Acknowledgement)> DownloadAsync(string recipeNamespace, string recipeId, ReadOnlyMemory<byte> body, CancellationToken = default)` | S15F5 then S15F7. The acknowledgement is `null` when the grant was refused - there was no S15F7, so there is no second `RMACK`. |
| `ValueTask<RecipeAcknowledgement> RequestDownloadAsync(RecipeDownloadRequest request, RecipeVersion version, CancellationToken = default)` | **S20F9**: S15F5 with the version named. A machine that keeps the version binds it to the grant, so follow it with the versioned `SendAsync` and the same version - a stream 15 send is refused against this grant, and the other way round. Throws `ArgumentNullException` for a null request or version. |
| `ValueTask<RecipeAcknowledgement> SendAsync(string recipeNamespace, string recipeId, RecipeVersion version, ReadOnlyMemory<byte> body, CancellationToken = default)` | **S20F11**: S15F7 with a version beside the body - **the one row a host sets a version with**, and what S15F4 and S15F36 then report. The version goes as the item it was built from. |
| `ValueTask<(RecipeAcknowledgement Grant, RecipeAcknowledgement? Acknowledgement)> DownloadAsync(string recipeNamespace, string recipeId, RecipeVersion version, ReadOnlyMemory<byte> body, CancellationToken = default)` | S20F9 then S20F11, with one version for both. The acknowledgement is `null` when the grant was refused, as with stream 15's pair. A machine that does not serve stream 20 answers S9F5, which throws on this side. |
| `ValueTask<(RecipeAcknowledgement Acknowledgement, Recipe? Recipe)> UploadAsync(string recipeNamespace, string recipeId, CancellationToken = default)` | S15F9. The recipe is `null` when the machine refused, **which it can say**: S15F10 carries a code and a body together. A refusal stands whatever is beside it; an acceptance with no recipe this end can read throws `SecsException`, rather than hand back an empty one. |
| `ValueTask<(RecipeAcknowledgement Acknowledgement, Recipe? Recipe)> UploadAsync(string recipeNamespace, string recipeId, RecipeVersion version, CancellationToken = default)` | **S20F13**: S15F9 with the version named, answered by S20F14 - S15F10's body, which does not echo it. **Accepted is what says it matched**: both stores here hand the body over only for the version they hold, so a refusal is a missing recipe or another version, and S15F4's column says which. A version with no bytes goes out as a zero-length list, which is how a recipe holding none is asked for. Throws `ArgumentNullException` for any null argument and `SecsException` when S20F14 carries no `RMACK`. |
| `ValueTask<RecipeAcknowledgement> DeleteAsync(string recipeNamespace, string recipeId, CancellationToken = default)` | S15F13. |
| `ValueTask<RecipeAcknowledgement> SelectAsync(string recipeNamespace, string recipeId, CancellationToken = default)` | S15F31. Selecting is not running - stream 15 has no message that starts a process. |
| `ValueTask<RecipeAcknowledgement> AbortAsync(string recipeNamespace, string recipeId, CancellationToken = default)` | S15F53. Aborting is not deleting. |
| `ValueTask<RecipeAcknowledgement> RenameAsync(string recipeNamespace, string recipeId, string newRecipeId, CancellationToken = default)` | S15F19. **One namespace, two identifiers**, because the row carries one `RCPSPEC` where the copy carries two - so a rename stays where the recipe is. `RCPIDNEW` is undefined and carried anyway: both of its readings are an `A[n]`, the live `RCPID` beside it in the body and the unused `RCPNEWID` it is an anagram of, so the rivalry puts no byte in doubt. |
| `ValueTask<RecipeAcknowledgement> CopyAsync(string sourceNamespace, string sourceId, string destinationNamespace, string destinationId, CancellationToken = default)` | S15F21. Never leaves the machine, which is the point of having it. `RCPSPECDST` and `RCPIDDST` each extend a defined name two positions earlier in the same body and **neither has a competing definition anywhere**, which makes this the firmest of the package's three inferences. |
| `ValueTask<RecipeAcknowledgement> MoveAsync(string sourceNamespace, string sourceId, string destinationNamespace, string destinationId, CancellationToken = default)` | **S20F15**: the rename that also moves, in one transaction - S15F21's body item for item under stream 20's number, where stream 15 takes a copy and then a delete. `NEWRCPSPEC` and `NEWRCPID` each extend a defined name at the front, two positions earlier in the same body. **Rejected means nothing changed** at both stores here: a locked recipe, a taken destination name and a missing destination namespace are each refused before anything moves, where a copy of a locked recipe goes through and its delete does not. A move within one namespace is the rename. Throws `ArgumentNullException` for any null argument and `SecsException` when S20F16 carries no `RMACK`; a machine that does not serve the row answers S9F5. |
| `ValueTask<(RecipeAcknowledgement Acknowledgement, RecipeLockToken? Token)> LockAsync(string recipeNamespace, string recipeId, CancellationToken = default)` | S15F23. The token is `null` when the machine refused, and - **with a warning in the log** - when it accepted and sent none, which leaves a host holding a lock it cannot release. **Keep the token:** S15F25 is the only way back, and stream 15 has no message that asks what locks a machine holds - stream 20's S20F25 does, `RequestLockStatusAsync`, and a machine that discloses the token hands it back there. |
| `ValueTask<(RecipeAcknowledgement Acknowledgement, RecipeLockToken? Token)> LockAsync(string recipeNamespace, string recipeId, SecsItem owner, CancellationToken = default)` | **S20F21**: the same lock in an owner's name. `OWNERID` is the host's own label - written here and read back only at S20F26, by a host - so it is sent as the item given, `RCPOWNER`'s arrangement. The token is the same kind S15F23's is, so `UnlockAsync` releases it. `null` token and the warning as above. Throws `ArgumentNullException` for a null owner, and `SecsException` when S20F22 carried no `RMACK`. |
| `ValueTask<RecipeLockStatus?> RequestLockStatusAsync(string recipeNamespace, string recipeId, CancellationToken = default)` | **S20F25**: whether the recipe is locked, by whom and with what - **the question stream 15 never had a row for**. `null` is a zero-length reply, which is a recipe the machine does not have or a store that will not say; a non-empty reply that does not open with a `BOOLEAN` throws `SecsException`, because that is neither. The owner is a **copy**, the caller's to dispose. |
| `ValueTask<SecsItem?> RequestAttributeAsync(string recipeNamespace, string recipeId, string attributeName, CancellationToken = default)` | S15F27. **The value comes back as a copy of the item it arrived as** - the caller's to dispose, because a payload of `PooledPayloadThreshold` bytes or more is decoded into a buffer the codec reclaims when the reply is disposed - which is what let this row be served: `RCPATTRVAL` has two candidate readings that disagree - `RCPATTRDATA` is an `A[n]` and E39's `ATTRDATA` an `L[n]` - and a SECS-II item carries its own format, so neither has to be chosen. `null` is "no such attribute", which S15F28 says with a zero-length value because the row carries no `RMACK`; it is reported as `null` rather than as an empty list so a host can tell it from an attribute set to one. A reply that is there and is not a name and a value throws `SecsException`, and so does one naming another attribute, because the value comes back alone. |
| `ValueTask<RecipeAcknowledgement> SetAttributeAsync(string recipeNamespace, string recipeId, string attributeName, SecsItem value, CancellationToken = default)` | S15F29. One attribute per message, because the row carries one name and one value. The item is sent as given: a method taking a `string` or a `byte[]` would be choosing one of the two readings on the caller's behalf. |
| `ValueTask<SecsItem?> RequestNamespaceAttributeAsync(string recipeNamespace, string attributeName, CancellationToken = default)` | S15F51 - `RequestAttributeAsync` without the recipe, and a **copy** of the item for the same reason. `null` covers a namespace the machine does not have as well as an attribute nobody set, because S15F52 carries no acknowledgement item; any other body it cannot read, and another attribute's value, throws `SecsException`. Served although the reference gives a namespace attribute no set row anywhere: that is stream 21's position for an item attribute, where the value reaches the store from the application and the machine mints nothing. |
| `ValueTask<bool> RequestExistenceAsync(string recipeNamespace, string recipeId, CancellationToken = default)` | S15F37 - the cheap question where S15F3 is the whole directory. `RCPEXIST` is undefined and goes out as a `BOOLEAN`, read off the fifteen the reference defines: every one of them is a yes-or-no flag, three of them the recipe family's own that no row names. `false` is the machine saying so, or a reply with nothing in it; anything else that is not a `BOOLEAN` throws `SecsException`, because a host told a recipe is not there sends it. |
| `ValueTask<RecipeAcknowledgement> SetAutoSelectAsync(string recipeNamespace, string recipeId, bool automatic, CancellationToken = default)` | S15F41, the same flag read the same way. **What it means is the machine's own business**: E5 defines the transaction and never says when an auto-selected recipe would be selected, so a store records it and nothing in this package acts on it - the recipe lock's position. |
| `ValueTask<RecipeValidation> ValidateAsync(string recipeNamespace, string recipeId, CancellationToken = default)` | **S15F43**: whether the machine holds the recipe valid, and the attribute names it gave as its reason. **Valid only on `VALACK` 0** - undefined and untabled, so read as an acknowledgement is, and its anagram `VLAACK` at S2F46 says the same about zero; anything else is not valid, and a code above 1 is logged at Information because neither reading names it. A name this end cannot read keeps its place as an empty one, so the count is the machine's. A bare code with no list is read too, and one name sent bare is a list of one. Throws `SecsException` when the reply carried no `VALACK`. **Not valid covers three answers** - a recipe that failed, one the machine does not have, and a machine with no rules - because none of them is a confirmation. |
| `ValueTask<RecipeAcknowledgement> SetOwnerAsync(string recipeNamespace, string recipeId, SecsItem owner, CancellationToken = default)` | S15F49. The owner is a `SecsItem` because `RCPOWNER`'s two candidate readings disagree about every byte - a name, against the `BOOLEAN` its unused rival `RCPOWCODE` suggests - and nothing here chooses: send `SecsItem.A("mes-7")` or `SecsItem.Boolean(true)`. **No row reads an owner back**, so S15F50's single acceptance code is the only confirmation on the wire; `RecipeInMemoryStore.Owner` and `RecipeFileStore.Owner` are the other half. |
| `ValueTask<(string RecipeId, RecipeVersion? Version)?> RequestCurrentRecipeAsync(string recipeNamespace, CancellationToken = default)` | S15F35. **The read-back of `SelectAsync`, and the only one this stream has**: a host that restarts has no record of what the machine is set up to run, and sending S15F31 again would change the selection rather than report it. `null` is nothing selected, which S15F36 says with a zero-length body because it carries no `RMACK` - so a body with nothing in it is an answer. One with something in it and no `RCPID` this end can read throws `SecsException`. A `Version` of `null` means the machine sent none, which is a different fact and a different body. |
| `ValueTask<RecipeAcknowledgement> UnlockAsync(string recipeNamespace, string recipeId, RecipeLockToken token, CancellationToken = default)` | S15F25. The token goes back out as the item it came in, which is what makes an undefined name safe here: the machine that minted it is the only end that has to understand it. No code for "wrong token" - S15F26 carries one `RMACK`. |

Every method throws `SecsException` when the reply carried no `RMACK`, including when the item
arrived with no value in it - zero means accepted, so silence must not read as a yes. `ValidateAsync`
does the same for its `VALACK`, for the same reason.

An `RMACK` in the reserved range 2 to 63 reads as `Other` and the code goes to the log. A code of
exactly 1 is the refusal the table names, so nothing is logged for it.

### `RecipeEquipment`

`sealed class RecipeEquipment`

Takes **no connection**: it has no primary to send.

| Member | Notes |
| --- | --- |
| `RecipeEquipment(IRecipeStore store, ILogger<RecipeEquipment>? logger = null)` | Throws `ArgumentNullException` for a null store. |
| `static IReadOnlyList<(byte Stream, byte Function)> HandledMessages` | S15F1, F3, F5, F7, F9, F13, F15, F17, F19, F21, F23, F25, F27, F29, F31, F35, F37, F39, F41, F43, F49, F51 and F53 - **twenty-three** of stream 15's twenty-seven pairs - then **S20F3, F9, F11, F13, F15, F21 and F25**, seven of stream 20's seventeen - then **S19F3**, one of stream 19's ten. Nine of stream 15's are made entirely of defined items; the README gives the grounds for the other fourteen. **Fourteen of the twenty-three lie outside the function range stream 19 reaches at all**, where it was two of nine before the rename and the copy went in. |
| `ValueTask HandleAsync(SecsTransaction transaction, CancellationToken = default)` | Answers one of the thirty-one, **dispatching on the stream before the function** - S20F11 sends where S15F11 verifies, and S19F3 answers with stream 19's columns where S15F3 answers with stream 15's. An S19F3 whose body is not a namespace, or names one the store does not have, is answered with a zero-length body and logged; a store that leaves a recipe's `StoredAt` unset sends that `TIME` zero-length and the equipment logs how many. An S15F39 whose body is not a namespace is answered with a zero-length body and logged, and so is one the store reports no space for - the log says it was no such namespace or no account kept, which S15F40 cannot. The store is asked **before** the reply bit is looked at, so a recipe sent without it is still stored. A stream 20 body carrying stream 15's shape is answered `Rejected` and logged, because read generously its `LENGTH` or its recipe would be taken for a version - and S15F9's two items under S20F13 would be an upload of "no version" nobody asked for. S15F19's three items under S20F15 are refused the same way: a move needs a destination namespace, and inventing one would move the recipe nowhere a host said. |

A body this end cannot read is answered `Rejected` **and logged**. The log is the only place the
distinction lives: `RMACK` has one refusal code, so "I could not read that" and "no" come back as
the same byte. An `RCPSPEC` that is there and is not a word is such a body: an empty one names the
unnamed namespace, a real place to delete from or copy into, so only an item with nothing in it is
read as that. A name sent as one number is its digits, and one sent as several is no name. S15F43 is
the one exception to the code and not to the rule: an unreadable validate
is answered `VALACK` 1 with no names, and logged.

## The store

### `IRecipeStore`

**Twenty-nine** methods, one per pair except S20F3 and S19F3, which are `ListRecipesAsync` with its
`IsLocked` or its `StoredAt` read. Each is awaited inside the transaction the host is waiting on.

**Nine have no body and twenty do**, and the line between them is when they arrived rather than
what they do: the nine shipped with this interface, and everything from the rename onwards is a
default implementation, so a store written against the nine still compiles. Twelve of the twenty
refuse; seven answer rows with no acknowledgement item, and say nothing the way those rows do; and
`ValidateAsync` gives no verdict, which goes out as "not confirmed". `IObjectProvider` in `Barbatos.SecsGem.Objects` is the same arrangement for the same reason.

| Member | Notes |
| --- | --- |
| `ValueTask<IReadOnlyList<string>> ListNamespacesAsync(CancellationToken)` | S15F1. `RCPSPEC` has no vocabulary in the reference, so what a namespace is called is the two ends' own business. |
| `ValueTask<IReadOnlyList<RecipeDirectoryEntry>?> ListRecipesAsync(string recipeNamespace, CancellationToken)` | S15F3. **Defaulted: answers `null`** - and not a refusal, because S15F4 has no code to refuse with, so a store written against an earlier version of this interface serves no directory and the row still answers. `null` is "no such namespace" and an empty list is "none in it"; a host cannot tell them apart and a direct caller can. Both stores sort by identifier, and each recipe's attributes by name, so two answers can be diffed. **S20F3 reads the same listing** and puts each entry's `IsLocked` in its lock column: both stores set it, and a store that leaves it `null` gets a zero-length column and a log line saying how many. **S19F3 reads it once more** and puts each entry's `StoredAt` in its `TIME` column, with the same rule for a store that does not say. |
| `ValueTask<RecipeAcknowledgement> CreateNamespaceAsync(string recipeNamespace, CancellationToken)` | S15F15. |
| `ValueTask<RecipeAcknowledgement> DeleteNamespaceAsync(string recipeNamespace, CancellationToken)` | S15F17. |
| `ValueTask<RecipeAcknowledgement> RequestDownloadAsync(RecipeDownloadRequest request, CancellationToken)` | S15F5. The cheap place to say no. |
| `ValueTask<RecipeAcknowledgement> SaveAsync(string recipeNamespace, string recipeId, ReadOnlyMemory<byte> body, CancellationToken)` | S15F7. The body is already copied out of the arriving message. Both stores here **clear the recipe's version** on it: a version describes the body it came with. |
| `ValueTask<RecipeAcknowledgement> RequestDownloadAsync(RecipeDownloadRequest request, RecipeVersion version, CancellationToken)` | S20F9. **Defaulted: refuses**, which is true of a store that keeps no versions. Both stores here check what S15F5 checks and bind the version to the grant; a later stream 15 send is refused against it. |
| `ValueTask<RecipeAcknowledgement> SaveAsync(string recipeNamespace, string recipeId, RecipeVersion version, ReadOnlyMemory<byte> body, CancellationToken)` | S20F11. **Defaulted: refuses.** Both stores here refuse a version other than the one granted, compared byte for byte, and keep the grant so the host can send again; on acceptance the body and the version are stored together. `RecipeFileStore` writes the version down only once the record is. |
| `ValueTask<(RecipeAcknowledgement Acknowledgement, ReadOnlyMemory<byte> Body)> LoadAsync(string recipeNamespace, string recipeId, CancellationToken)` | S15F9. **The one reply here carrying a code and data together.** |
| `ValueTask<(RecipeAcknowledgement Acknowledgement, ReadOnlyMemory<byte> Body)> LoadAsync(string recipeNamespace, string recipeId, RecipeVersion version, CancellationToken)` | S20F13. **Defaulted: refuses**, which is true of a store that keeps no versions. Both stores here answer Accepted and the body only when `RecipeVersion.AreSame` says the version held is the one named - so a recipe holding none answers a zero-length `RCPVER` - and do not check a lock, an upload being a read. `RecipeFileStore` compares the version before reading the record, and logs a record it cannot read. Against one version per recipe this fetches the current revision by another key; it shows no second one, which is why S15F45 stays out. |
| `ValueTask<RecipeAcknowledgement> DeleteAsync(string recipeNamespace, string recipeId, CancellationToken)` | S15F13. |
| `ValueTask<RecipeAcknowledgement> SelectAsync(string recipeNamespace, string recipeId, CancellationToken)` | S15F31. |
| `ValueTask<RecipeAcknowledgement> RenameAsync(string recipeNamespace, string recipeId, string newRecipeId, CancellationToken)` | S15F19. **Defaulted: refuses.** The rename stays inside `recipeNamespace`, because the row carries one `RCPSPEC`. |
| `ValueTask<RecipeAcknowledgement> CopyAsync(string sourceNamespace, string sourceId, string destinationNamespace, string destinationId, CancellationToken)` | S15F21. **Defaulted: refuses.** |
| `ValueTask<RecipeAcknowledgement> MoveAsync(string sourceNamespace, string sourceId, string destinationNamespace, string destinationId, CancellationToken)` | S20F15. **Defaulted: refuses** - which is honest, because `Rejected` says nothing changed and nothing did. **Accepted must mean the recipe has the new name and not the old one, and Rejected that nothing changed**: `RMACK` has one refusal code, so that guarantee is what the row is worth, and it is the one S15F19 and S15F21 already rest on. Both stores refuse a locked source, a taken destination - the recipe's own name included - and a destination namespace that does not exist, which a move never creates; carry the attributes, owner, version, flag and selection across; forget a grant for the old name; and answer the rename from this same method, so the two cannot drift. In `RecipeFileStore` it is the rename's one atomic rewrite with the namespace rewritten too. |
| `ValueTask<(RecipeAcknowledgement Acknowledgement, RecipeLockToken? Token)> LockAsync(string recipeNamespace, string recipeId, CancellationToken)` | S15F23. **Defaulted: refuses.** A store that accepts and returns no token leaves S15F24 carrying a code and an empty item, which a host reads as a lock it cannot release - return one or refuse. What a lock *means* is the store's too: nothing in stream 15 says a locked recipe cannot be deleted. |
| `ValueTask<(RecipeAcknowledgement Acknowledgement, RecipeLockToken? Token)> LockAsync(string recipeNamespace, string recipeId, SecsItem owner, CancellationToken)` | S20F21. **Defaulted: refuses.** The owner is **the store's** from here on, for `SetOwnerAsync`'s reason; the equipment copies it out of the arriving message first. Both stores keep the lock and its owner as **one value**, because `GetLockStatusAsync` reads without a gate and must never pair a lock with somebody else's owner. In `RecipeFileStore` the owner goes in `LockOwnersFile`, written before the lock. |
| `ValueTask<RecipeLockStatus?> GetLockStatusAsync(string recipeNamespace, string recipeId, CancellationToken)` | S20F25. **Defaulted: answers `null`** - and not a refusal, because S20F26 has no code to refuse with; `null` goes out as a zero-length body. Both stores answer `null` for a recipe they do not have, `IsLocked` false for one nobody locked, and otherwise the owner (none for a lock S15F23 took) and **the token**: S20F26 carries it, and it is how a host that lost one gets it back. A store that would rather not leaves `Token` `null`. |
| `ValueTask<SecsItem?> GetAttributeAsync(string recipeNamespace, string recipeId, string attributeName, CancellationToken)` | S15F27. **Defaulted: answers `null`** - and not a refusal, because S15F28 has no code to refuse with. `RecipeInMemoryStore` hands out its own `SecsItem`; `RecipeFileStore` keeps the encoded bytes and decodes fresh per request, so two hosts asking at once never share one item. Either way the codec copies the value into the reply, because an item handed to a message is disposed with it. |
| `ValueTask<RecipeAcknowledgement> SetAttributeAsync(string recipeNamespace, string recipeId, string attributeName, SecsItem value, CancellationToken)` | S15F29. **Defaulted: refuses.** The value is **the store's** from here on: the equipment copies it out of the arriving message first, because a payload of a kilobyte or more borrows a buffer the codec reclaims when that message is disposed. An application calling this directly hands over an item it must not then dispose. Refused for a recipe that is not there and for one that is locked, like every other mutation here. In `RecipeFileStore` the attribute goes **inside the recipe's own record**, so setting one is a single atomic rewrite and a restart can never find a recipe without its attributes. |
| `ValueTask<RecipeAcknowledgement> SetOwnerAsync(string recipeNamespace, string recipeId, SecsItem owner, CancellationToken)` | S15F49. **Defaulted: refuses.** The owner is **the store's** from here on, as a value set at S15F29 is, and for the same pooling reason. Refused for a recipe that is not there and for one that is locked. In `RecipeFileStore` it goes in the `owners` file rather than in the record, because a record's fields are two and then a pair per attribute - an **even** count, which is what lets this version read a directory an earlier one wrote. |
| `ValueTask<bool> ExistsAsync(string recipeNamespace, string recipeId, CancellationToken)` | S15F37. **Defaulted: says it has nothing** - not a refusal, because S15F38 is one `BOOLEAN` with no acknowledgement and no third value. Both stores answer out of their index. |
| `ValueTask<RecipeAcknowledgement> SetAutoSelectAsync(string recipeNamespace, string recipeId, bool automatic, CancellationToken)` | S15F41. **Defaulted: refuses.** Refused for a recipe that is not there and for one that is locked. `RecipeFileStore` writes it down with no argument needed - a host sets this one, so "what a host told the machine comes back" applies as written. |
| `ValueTask<RecipeValidation?> ValidateAsync(string recipeNamespace, string recipeId, CancellationToken)` | S15F43. **Defaulted: answers `null`**, which goes out as `VALACK` 1 and no names - not confirmed, the one honest answer from a store with no rules, because E5 defines the transaction and never says what makes a recipe valid. Both stores here answer `null` without a `Validator` and for a recipe they do not have, and otherwise ask the validator - outside any lock, so it may read the store back. A locked recipe is validated like any other: a validate is a read. Nothing about a validate is written down. |
| `ValueTask<SecsItem?> GetNamespaceAttributeAsync(string recipeNamespace, string attributeName, CancellationToken)` | S15F51. **Defaulted: answers `null`** - and not a refusal, because S15F52 has no code to refuse with. The value reaches a store through `SetNamespaceAttribute`, which is **the only door**: no row in the reference sets a namespace attribute, so this is `ItemStore.Add`'s position in stream 21. |
| `ValueTask<RecipeNamespaceSpace?> GetSpaceAsync(string recipeNamespace, CancellationToken)` | S15F39. **Defaulted: answers `null`** - and not a refusal, because S15F40 has no code to refuse with; `null` goes out as a zero-length list, so a store written before this row says nothing rather than something false. Both figures are bytes of recipe body. A store that answers should make the comparison a host makes true: **grant a download whose length is no more than the space it reported**, unless it refuses for another reason. Both stores here answer `null` without a `NamespaceCapacity` and for a namespace they do not have, and otherwise the capacity less the bodies held and the lengths granted. |
| `ValueTask<(string RecipeId, RecipeVersion? Version)?> CurrentAsync(string recipeNamespace, CancellationToken)` | S15F35. **Defaulted: answers `null`** - and not a refusal, because S15F36 has no code to refuse with. Per namespace, since S15F35 carries one `RCPSPEC` and asks about it: a selection somewhere else is not this namespace's answer. Both stores report the version a host set at S20F11 or the application set through the store's own door, and `null` for a recipe that has none - which a recipe sent at S15F7 has not, since nothing in stream 15 *sets* a version. |
| `ValueTask<RecipeAcknowledgement> UnlockAsync(string recipeNamespace, string recipeId, RecipeLockToken token, CancellationToken)` | S15F25. **Defaulted: refuses.** The token comes back as the item it went out as, so compare it with `RecipeLockToken.Matches` or against whatever the store keeps beside its own locks. |
| `ValueTask<RecipeAcknowledgement> AbortAsync(string recipeNamespace, string recipeId, CancellationToken)` | S15F53. |

### `RecipeInMemoryStore`

`sealed class RecipeInMemoryStore : IRecipeStore`

| Member | Notes |
| --- | --- |
| `uint MaximumLength { get; set; }` | The largest recipe it will take. Default one mebibyte. A declared length beyond it is refused at S15F5. A limit on one recipe and **not a space**, so S15F40 does not report it. |
| `uint? NamespaceCapacity { get; set; }` | How many bytes of recipe body each namespace holds at most - what S15F40 reports as its total - or `null`, the default: **no limit and no account**, and S15F40 goes out empty. The space left is this less the bodies held and the lengths granted into the namespace: **a grant reserves its length** until the recipe arrives, and a second grant for the same recipe replaces the first one's. Checked at the grant (S15F5, S20F9), the copy (S15F21) and a move into another namespace (S20F15); a rename within one is not. `Add` is not checked, and a namespace it fills past this reports no space left rather than a figure below zero. One figure for every namespace. |
| `int Count { get; }` | How many recipes are held, across every namespace. |
| `int GrantedCount { get; }` | How many downloads have been granted and not yet sent. |
| `Recipe? Selected { get; }` | The recipe most recently selected, or `null`. Observable because selecting is the one operation here whose whole effect is a change of state. |
| `void AddNamespace(string recipeNamespace)` | Adds a namespace without a transaction. |
| `RecipeInMemoryStore()` | On the system clock. |
| `RecipeInMemoryStore(TimeProvider timeProvider)` | On the clock given, which is where each recipe's `StoredAt` comes from. `AddRecipeEquipment()` hands it the container's, so a test on a fake clock reads back the times it set. Throws `ArgumentNullException` for a null clock. |
| `void Add(string recipeNamespace, string recipeId, ReadOnlyMemory<byte> body)` | Puts a recipe in without a transaction, **creating the namespace** if it is not there - how a simulator offers a recipe a host can fetch, since stream 15 has no message announcing one. The recipe is stored **now**, as far as S19F4 is concerned. |
| `Recipe? Find(string recipeNamespace, string recipeId)` | `null` when there is none. |
| `bool HasNamespace(string recipeNamespace)` | Whether it is there. |
| `int LockedCount { get; }` | How many recipes are locked. Observable for the reason `GrantedCount` is: a lock is state kept between two transactions, and S15F24 and S15F26 each carry one code, so a test reading only the wire could not tell a lock that was taken from one that was refused. |
| `bool IsLocked(string recipeNamespace, string recipeId)` | Whether it is. Who holds it and what releases it are `GetLockStatusAsync`'s, which is what S20F25 asks. |
| `SecsItem? Owner(string recipeNamespace, string recipeId)` | What a host set at S15F49, or `null`. **The read-back the stream does not have**: `RCPOWNER` is named by exactly one row in the reference, so nothing asks who owns a recipe. The item is the store's; copy it before keeping it past the next set. |
| `bool SetVersion(string recipeNamespace, string recipeId, RecipeVersion version)` | Sets what S15F4 and S15F36 report; `false` when the recipe is not there. **The application's door**, beside the host's at S20F11: no row of stream 15 sets a version, and until this existed every `RCPVER` this package sent was a zero-length item. Stays for what an application knows that no host sent. |
| `RecipeVersion? Version(string recipeNamespace, string recipeId)` | It, or `null`. Readable from the wire as well, at S15F4 and S15F36, which is the difference from `Owner`. |
| `void SetNamespaceAttribute(string recipeNamespace, string attributeName, SecsItem value)` | Sets what S15F51 reads, **creating the namespace** if it is not there. Not a convenience like `SetAttribute`: no row sets a namespace attribute, so without this a store could answer only with nothing. |
| `bool SetAttribute(string recipeNamespace, string recipeId, string attributeName, SecsItem value)` | Sets a recipe's attribute without a transaction; `false` when the recipe is not there. A convenience, since S15F29 exists. |
| `bool IsAutomatic(string recipeNamespace, string recipeId)` | Whether a host set the auto-select flag at S15F41. **The read-back the stream does not have**, and the only reader there is: nothing in this package acts on the flag, because E5 never says what acting on it would be. |
| `Func<RecipeValidationContext, RecipeValidation>? Validator { get; set; }` | What makes a recipe valid on this machine, asked at S15F43; `null` answers every validate "not confirmed". Handed the store's own attribute items, which are the store's: read them inside the call and copy any you keep. An exception it throws propagates out of the transaction. |

Four of its rules are **its own choices, not E5's** - see the README. Each is tested against the
store, because on the wire every refusal looks like every other.

No `Capture`/`Restore` pair, on purpose: a recipe is not state a machine claims about itself.

### `RecipeFileStore`

`sealed class RecipeFileStore : IRecipeStore`

One file per recipe, written through and renamed into place, adopting whatever is in the directory
when it is constructed - `GemFileSpool`'s shape, for `GemFileSpool`'s reasons. **One store per
directory**: two over the same one would fight over the sequence numbers. The mechanism is
`DurableRecordDirectory`, shared as source with `ControlProgramFileStore`, `DataSetFileStore` and
`ItemFileStore`; what is this store's own is the framing (a namespace, an identifier and the body)
and the rules.

| Member | Notes |
| --- | --- |
| `RecipeFileStore(string directory, ILogger<RecipeFileStore>? logger = null)` | Creates and scans the directory **here** rather than on first use, so a wrong path fails at start-up. An unfinished write is swept; a file that is not this store's, and a record this version cannot read, are left alone and counted in the opening log line. On the system clock. |
| `RecipeFileStore(string directory, TimeProvider timeProvider, ILogger<RecipeFileStore>? logger = null)` | The same, on the clock given - where each send's `StoredAt` comes from. `AddRecipeFileEquipment` hands it the container's. A time already on the disk is the send's and not this clock's. |
| `string Directory { get; }` | Where the records live, as a full path. |
| `uint MaximumLength { get; set; }` | As the in-memory store's, and **not durable**: it is this machine's configuration, not anything a host said. |
| `uint? NamespaceCapacity { get; set; }` | As the in-memory store's, measured against the record lengths in the index, and **not durable** for `MaximumLength`'s reason. The reservations are not durable either, being grants, so a restart gives back the space an unfinished download held. |
| `int Count { get; }` | How many recipes are held, across every namespace. |
| `int GrantedCount { get; }` | How many downloads have been granted and not yet sent. **Zero on every open** - a grant is a transaction in flight, so a restart ends it. |
| `int LockedCount { get; }` | How many recipes are locked. Restored, because a lock is what a host took. |
| `(string Namespace, string Id)? SelectedId { get; }` | What is selected, where `RecipeInMemoryStore.Selected` is a whole `Recipe` - the body is in a file, and a property that read a megabyte off a disk would be a trap. |
| `bool HasNamespace(string recipeNamespace)` | Whether it is there. |
| `bool IsLocked(string recipeNamespace, string recipeId)` | Whether it is. |
| `ValueTask<int> ForgetLocksAsync(CancellationToken cancellationToken = default)` | Forgets every lock, and every lock's owner, and says how many. **The door E5 does not give** - nothing in it forces a lock open. S20F25 asks which recipes are locked and hands the token back, but a host that crashed holding one has nobody left to ask, and the recipe would otherwise stay locked for as long as the store lasts. Not reachable from the wire, and logged as something nobody asked for. |
| `const string RecordExtension` | `.recipe` - what a finished record carries. |
| `const string PartialExtension` | `.writing` - appended to any file while it is being written. |
| `SecsItem? Owner(string recipeNamespace, string recipeId)` | What a host set at S15F49, **decoded fresh** out of what was written down, so two callers never share one item - `GetAttributeAsync`'s rule, and the one difference from the in-memory store. |
| `ValueTask<bool> SetVersionAsync(string recipeNamespace, string recipeId, RecipeVersion version, CancellationToken = default)` | As the in-memory store's `SetVersion`, writing the same file S20F11 does, and **durable**: a version tracks a body a host sent, so a start-up cannot put it back the way it puts configuration back. Rolled back in memory if the write fails, as an attribute set is. |
| `bool IsAutomatic(string recipeNamespace, string recipeId)` | As the in-memory store's, and durable: a host sets the flag, so it comes back. |
| `Func<RecipeValidationContext, RecipeValidation>? Validator { get; set; }` | As the in-memory store's, and **not durable**: it is the machine's wiring, supplied on every start like the directory - the service program store's `Run` delegate. Called after the store's lock is released, with the body read off the disk and attribute items **decoded fresh**, so the caller owns them. A record that cannot be read is logged and answered `null`. |
| `RecipeVersion? Version(string recipeNamespace, string recipeId)` | It, or `null`, rebuilt by **decoding** what was written down rather than through `RecipeVersion.FromEncoded` - the bytes and the wire are identical either way, but `Format`, `Count` and `ToString` answer "unknown" without the decode, and `ToString` is what an operator reads in a log. The lock token keeps `FromEncoded` because nothing prints a lock. |
| `void SetNamespaceAttribute(string recipeNamespace, string attributeName, SecsItem value)` | As the in-memory store's, and **not durable**. A namespace attribute is set by no row in the reference, so it is not what a host told the machine: it is configuration, reaching the store the way the directory path does. This is the one place this store answers a host differently after a restart, and the README says so. |
| `const string NamespacesFile`, `LocksFile`, `SelectedFile`, `OwnersFile`, `VersionsFile`, `TimesFile`, `AutoSelectFile` | Seven of the eight small files, each rewritten whole and renamed into place. An owner, a version, a time or a flag naming a recipe that is no longer there is dropped on adoption, which is the locks' rule and `Restore`'s. A rename, a move, a copy and a delete rewrite **all four** of the last ones, because the mover answers about any of them. |
| `const string TimesFile` | `times`: when each recipe's body was stored, eight bytes of UTC ticks per recipe. **Durable**, because it is a fact about a record a host sent - the GEM spool's `SpoolStartTime` is the oldest held message's own timestamp for the same reason - so a restart reports the send's time and never its own. Written on every send after the record, and put back in memory if the write is refused, as a version is. A directory written before this file existed reports **no** time, a zero-length `TIME`, rather than the restart's; an entry that is not eight bytes of ticks in range is dropped. |
| `const string LockOwnersFile` | The eighth: whom each lock taken at S20F21 was taken for. **An entry names its lock's token**, and is adopted only beside a lock holding that token - two files cannot be written in one step, so a stale owner left by an interrupted write must never attach to the next lock on the same recipe. Written before the lock on the way in and after it on the way out, so the only thing an interruption can leave is an owner nothing adopts - and while one may be there, the next lock of either kind rewrites the file first, because a later process restarts the counter and can mint the token it names. |

A file name is **a sequence number and nothing else**; the namespace and the identifier are inside
the record. So no name a host chose is ever part of a path, and a rename - or a move to another namespace,
S20F15 - is one atomic rewrite of one file rather than two operations with a window between them: a
recipe never has two records. **A rewrite the disk refuses leaves the store as it was**: what
travels with the recipe goes back if the record write throws, and once the record is written the
index follows it before any side file, so a refused side file cannot leave the running store and a
restart disagreeing about where the recipe is.

No `Capture`/`Restore` pair here either, and for a second reason on top of the first: this is
durable through an implementation, so a snapshot would be a third mechanism over two. The README's
table says what a restart keeps and what it ends.

## The recipe

### `Recipe`

`sealed class Recipe`

| Member | Notes |
| --- | --- |
| `required string Namespace { get; init; }` | `RCPSPEC`, an `A[n]` - stream 15's own vocabulary, named by one other stream. |
| `required string Id { get; init; }` | `RCPID`, an `A[n]`. |
| `ReadOnlyMemory<byte> Body { get; init; }` | `PPBODY`, **stream 7's own defined `B`**. Plain bytes, not an encoded item. |
| `bool IsEmpty { get; }` | True when there are no bytes. An honest question here, unlike in `ItemPayload`: the bytes *are* the recipe. |

### `RecipeDownloadRequest`

`sealed class RecipeDownloadRequest`

| Member | Notes |
| --- | --- |
| `required string Namespace { get; init; }` | Which namespace it is going into. |
| `required string Id { get; init; }` | What it will be called. |
| `uint Length { get; init; }` | How large the host says it is - **and this one can be checked against what arrives**, because `PPBODY` is a `B`. A request that left it off reads as zero. |

### `RecipeDirectoryEntry`

`sealed class RecipeDirectoryEntry`

One recipe's row in S15F4. **The shape came from a served sibling**: S7F36, the formatted process
program directory, is a list of entries, one per program, each entry being its row's items in order
and ending in a nested list of the group that repeats. This is that with a recipe's columns, which
is what let the row be served after six chapters on a shape - every item of S15F4 was already
carried here, so the nesting was the whole of what was left.

| Member | Notes |
| --- | --- |
| `required string Id { get; init; }` | `RCPID`. Never empty on the way in: an entry that named no recipe is a reply this end cannot read. |
| `RecipeVersion? Version { get; init; }` | `RCPVER`, carried untouched. `null` sends a zero-length item, which is what a recipe has until a host sets a version at S20F11 or an application through the store's door - nothing in stream 15 sets one. |
| `uint? Length { get; init; }` | `LENGTH`, in **bytes** - no inference needed, since `PPBODY` is a defined `B`. The same quantity S15F5 declares. `null` when no length was given or none could be read, and sent as a zero-length item; both stores here always know. |
| `IReadOnlyList<RecipeAttribute> Attributes { get; init; }` | The attribute pairs, sorted by name by both stores. Empty is a zero-length list. |
| `bool? IsLocked { get; init; }` | `RCPLOCK`, the column S20F4 adds and S15F4 does not carry: a `BOOLEAN`, read off the fifteen the reference defines. `null` when the store does not say - a store written before S20F3 - and then the column goes out zero-length. Both stores here set it. |
| `DateTimeOffset? StoredAt { get; init; }` | `TIME`, the column S19F4 has and S15F4 and S20F4 do not: **when the body was stored**. Set by every send and by the in-memory store's `Add`, carried by a rename, a move and a copy as the version is, left alone by an attribute, an owner, a flag or a version, and gone with the recipe. `null` when the store does not say, and then `TIME` goes out zero-length. Both stores here set it; a host's S15F3 and S20F3 leave it `null`, those replies having no column for it. |
| `override string ToString()` | The identifier, the size and how many attributes it has, and `locked` when it is. |

### `RecipeTimedDirectoryEntry`

`sealed class RecipeTimedDirectoryEntry`

One recipe's row in S19F4. **A type of its own because S19F4 carries less than S15F4 as well as
more**: a time, and no `LENGTH` and no attributes - a `RecipeDirectoryEntry` filled from it would
report every recipe as zero bytes long. The nesting is S15F4's, which is S7F36's, with no repeating
group at the end.

| Member | Notes |
| --- | --- |
| `required string Id { get; init; }` | `RCPID`. Never empty on the way in, as above. |
| `RecipeVersion? Version { get; init; }` | `RCPREV`, which is undefined and stands exactly where `RCPVER` stands in S15F4, so it is read as the version - a copy decoded out of the reply. `null` for a zero-length item. |
| `DateTimeOffset? StoredAt { get; init; }` | `TIME`, a defined `A[16]`, written in UTC as `yyyyMMddHHmmssff` - what the GEM package writes for its clock - and read in that form and GEM's fourteen and twelve. `null` when the machine sent it zero-length or in any other form. |
| `override string ToString()` | The identifier, the version or `no version`, and the time in UTC or `stored at an unknown time`. |

### `RecipeAttribute`

`sealed class RecipeAttribute`

| Member | Notes |
| --- | --- |
| `required string Name { get; init; }` | `RCPATTRNAME`, whose format reads off the defined-but-unused `RCPATTRID`. |
| `required SecsItem Value { get; init; }` | `RCPATTRVAL`, **as the item it was set with** - never a chosen reading of it. Whose item it is to dispose depends on where the pair came from: a store hands out its own, `RecipeHost.RequestDirectoryAsync` hands out copies. |
| `override string ToString()` | The name, and the value's format and length - a value can be a list, and this has to be one line either way. |

### `RecipeLockToken`

`sealed class RecipeLockToken`

A lock on a recipe - `RCPLOCKID` - as the **encoded item that carried it**. The same shape
`DataSetPayload` and `ItemPayload` have, and for a stronger reason than either: `RCPLOCKID` is a
spelling of nothing at all. The longest prefix it shares with any definition in the reference is
`RCP`, which all twenty-four recipe definitions share, so there is no sibling, no anagram and no
stem to read a format off.

**Carrying it opaquely loses nothing, which is the whole argument for serving the lock.** The
machine mints the token in S15F24 and reads it back in S15F25 - *the end that must read it is the
end that wrote it* - so nothing in between needs to know what it is. S20F22's `LOCKID` is the same
token under stream 20's spelling, in the same slot of the same reply shape, so one type serves both
and either lock is released at S15F25. S20F26 hands it back to whoever asks, which is the recovery
path the lock never had; see [`RecipeLockStatus`](#recipelockstatus).

| Member | Notes |
| --- | --- |
| `ReadOnlyMemory<byte> Encoded { get; }` | The encoded item: header and payload, as it crossed the wire. Empty for a lock reply that carried no token. |
| `SecsFormat? Format { get; }` | The format that arrived, when it is known. `null` only for a token built by `FromEncoded` without one being given. |
| `int? Count { get; }` | How many values the item carried, when known. |
| `bool IsEmpty { get; }` | No bytes, or an item carrying no values. **Not the same as having no bytes**: an encoded empty item still has a format byte and a length byte in front of it. |
| `static RecipeLockToken From(SecsItem item)` | Keeps an item by encoding it - one copy, because the item borrows pooled memory and is released with its message. The item stays the caller's to dispose. |
| `static RecipeLockToken FromEncoded(ReadOnlyMemory<byte> encoded, SecsFormat? format = null, int? count = null)` | Wraps bytes that are already an encoded item, without copying. The way back in for a store that wrote its locks to disk. |
| `static RecipeLockToken FromText(string token)` | Mints one as an `A[n]`. **Text is the store's choice and not the reference's**; nothing in this package depends on the format. |
| `SecsItem? Decode()` | A fresh item, the caller's to dispose, or `null` when there are no bytes. |
| `bool Matches(RecipeLockToken? other)` | Whether the encoded bytes are identical. **The bytes are the whole comparison**, because there is no defined format to canonicalise: a host that hands back the item it was given matches, and one that re-encoded the value in another format does not - which is the right answer, since nothing says the two mean the same thing. |

### `RecipeVersion`

`sealed class RecipeVersion`

A recipe's version - `RCPVER` - as the **encoded item that carried it**, which is
`RecipeLockToken`'s shape and deliberately a second type rather than a shared one: a lock and a
version are different things to a host, and a type called a lock carrying a version would be worse
than two that each say what they hold.

**`RCPVER` is undefined and its only rival is shared.** The dictionary has one version item,
`RCPVERS`, an `A[n]` that no message names - and S15F45 needs *two* distinct version formats from
it, which is why the revision compare stays out. Here there is one version, so a format could be
read off that rival; the item is carried untouched anyway, because a version is the machine's own
string and nothing in this library has a use for its value.

**Carried opaquely although it travels the way an owner does**, which is worth stating because that
direction once kept S15F49 out, on the reading that an owner is a field the far end must *parse* to
act on. Nothing in the reference reads an owner back, so it went in on the same ground as this: a
version is a label, and a host prints it or compares it with `Matches`, and neither needs a format. That is `V`'s position in stream 6, which
`Barbatos.SecsGem.Gem` carries untouched in six rows.

| Member | Notes |
| --- | --- |
| `ReadOnlyMemory<byte> Encoded { get; }` | The encoded item, as it crossed the wire. |
| `SecsFormat? Format { get; }` | The format that arrived, when known. |
| `int? Count { get; }` | How many values the item carried, when known. |
| `bool IsEmpty { get; }` | No bytes, or an item carrying no values - the second of which is what a machine keeping no version puts on the wire. |
| `static RecipeVersion From(SecsItem item)` | Keeps an item by encoding it. One copy; the item stays the caller's to dispose. |
| `static RecipeVersion FromEncoded(ReadOnlyMemory<byte> encoded, SecsFormat? format = null, int? count = null)` | Wraps bytes that are already an encoded item, without copying. |
| `static RecipeVersion FromText(string version)` | Keeps one as an `A[n]` - the reading `RCPVERS` would give, which makes it a small choice rather than a free one. |
| `SecsItem? Decode()` | A fresh item, the caller's to dispose, or `null` when there are no bytes. |
| `bool Matches(RecipeVersion? other)` | Whether the encoded bytes are identical. `null` never matches - the strict comparison a grant and its send are held to, where the host names one version twice. |
| `static bool AreSame(RecipeVersion? first, RecipeVersion? second)` | Whether two versions name the same thing, **counting "no version" as one answer**: `null`, no bytes and an empty item of either format are equal to one another, and otherwise the encoded bytes decide. The comparison S20F13 is answered by, because a recipe a stream 15 send left without a version is reported at S15F4 as a zero-length item, and a host echoing that column has named it. A version from `FromEncoded` without a count is read for emptiness off its header. |
| `string ToString()` | **The text, when it arrived as text** - unlike a lock token, a version is something a person reads. Otherwise the format and the encoded length. |

### `RecipeLockStatus`

`sealed class RecipeLockStatus`

Whether a recipe is locked, who took the lock and what releases it - **S20F26**, the reply to the
one row in the reference that asks which recipes are locked. Each of its three columns is read
without a choice: `RCPLOCK` is a flag, and every flag the reference defines is a `BOOLEAN`;
`OWNERID` is the host's own label, kept as the item it arrived as; `LOCKID` is `RCPLOCKID` under
another spelling.

| Member | Notes |
| --- | --- |
| `required bool IsLocked { get; init; }` | `RCPLOCK`. |
| `SecsItem? Owner { get; init; }` | `OWNERID` as the item it was taken with, or `null` for a lock S15F23 took - stream 15's lock has no owner. On the wire `null` is a zero-length list. A store hands out its own item, or a fresh one; `RecipeHost` hands out a copy, the caller's to dispose. Not sent when `IsLocked` is false. |
| `RecipeLockToken? Token { get; init; }` | The token that releases the lock, or `null` - for an unlocked recipe, and for a store that keeps it back, in which case `LOCKID` goes out zero-length. **Both stores here disclose it**: a token's worth is naming one lock rather than being secret from the one host an HSMS-SS link has, and this is how a host that lost one gets it back. |
| `override string ToString()` | `not locked`, `locked`, or `locked by` and the owner's format and count. |

### `RecipeNamespaceSpace`

`sealed class RecipeNamespaceSpace`

How much recipe a namespace can still take, and how much it can take at all - **S15F40**, the reply
to S15F39. `SPACEAVAIL` and `SPACETOTAL` are undefined: the format is `RMSPACE`'s, a `U4` the
dictionary defines and no row names, and the unit is **bytes of recipe body** - `LENGTH`'s, because
what a host does with the figure is compare it with the `LENGTH` it is about to declare at S15F5,
and this package reads `LENGTH` as a `PPBODY`'s byte count. That comparison is what every grant in
this repository already makes, and it is why the row is served.

| Member | Notes |
| --- | --- |
| `required uint Available { get; init; }` | `SPACEAVAIL`: the bytes a download into the namespace may still declare. Never more than `Total` from the stores here; zero for a namespace filled past its capacity through the application's door. |
| `required uint Total { get; init; }` | `SPACETOTAL`: the namespace's capacity. |
| `override string ToString()` | `54 of 100 bytes free`, culture-invariant. |

On the wire it is `L[2] { U4 Available, U4 Total }`, and `null` is a zero-length list.

### `RecipeValidation`

`sealed class RecipeValidation`

The machine's verdict on a recipe - **S15F44**, the one reply in the stream that carries a reason.

| Member | Notes |
| --- | --- |
| `required bool IsValid { get; init; }` | `VALACK` zero. On the wire `true` is 0 and `false` is 1. |
| `IReadOnlyList<string> AttributeNames { get; init; }` | The reason, as attribute names - usually the attributes found at fault, and allowed beside a valid verdict too, since the row does not forbid it. Empty by default. Each goes out as an `A[n]`, which is `RCPATTRNAME`'s format at S15F27 and S15F29. |
| `override string ToString()` | `valid`, `not valid`, or either followed by the names. |

`VALACK` is defined nowhere, so it is read the way this library reads every untabled acknowledgement
- `ACKC8`, `ACKC21`: zero accepted, off the reference's 41 tabled `*ACK` items - and its anagram
`VLAACK`, defined with 0 "match confirmed" and 1 "mismatch detected" at S2F46, agrees whichever of
the two it turns out to be. The shape is S2F46's: an acknowledgement and a list of what it is about.

### `RecipeValidationContext`

`sealed class RecipeValidationContext`

What a validator is handed: the recipe as the store holds it.

| Member | Notes |
| --- | --- |
| `required Recipe Recipe { get; init; }` | Namespace, identifier and body. |
| `RecipeVersion? Version { get; init; }` | What a host set at S20F11 or the application at `SetVersion`, or `null`. |
| `IReadOnlyList<RecipeAttribute> Attributes { get; init; }` | Every attribute the recipe has, ordered by name - S15F4's column. The in-memory store hands its own items; the file store fresh ones. |
| `override string ToString()` | The recipe and how many attributes it has. |

## Codes

### `RecipeAcknowledgement`

`enum RecipeAcknowledgement : byte` - `RMACK`, **quoted from a defined table**.

| Member | Value | Notes |
| --- | --- | --- |
| `Accepted` | 0 | |
| `Rejected` | 1 | The only refusal, with no way to say why. |
| `Other` | 2 | Everything in the reserved range 2 to 63, logged. |

**Three members, and the third is honest here** where `ItemAcknowledgement` deliberately has two:
`RMACK` has a table and that table names a reserved range, so a code this library cannot interpret
is a distinction the source makes. The value is 2 because that is where the reserved range starts.

## Registration

Namespace `Microsoft.Extensions.DependencyInjection`.

| Member | Notes |
| --- | --- |
| `ISecsGemBuilder AddRecipeEquipment(this ISecsGemBuilder builder)` | Backed by `RecipeInMemoryStore`, on the container's `TimeProvider`. |
| `ISecsGemBuilder AddRecipeFileEquipment(this ISecsGemBuilder builder, string directory)` | Backed by `RecipeFileStore`, which outlives the process, on the container's `TimeProvider` - the system clock when there is none. The directory is a parameter and not an option because this package has no options type - stream 15 has no timer and no limit of its own. |
| `ISecsGemBuilder AddRecipeEquipment<TStore>(this ISecsGemBuilder builder) where TStore : class, IRecipeStore` | Backed by a store of your own. The store goes in with `TryAdd`, so one already in the container wins. |
| `ISecsGemBuilder AddRecipeEquipment(this ISecsGemBuilder builder, IRecipeStore store)` | Backed by a store you have already built - a `RecipeFileStore` with a `MaximumLength` of its own, say. |
| `ISecsGemBuilder AddRecipeHost(this ISecsGemBuilder builder)` | Registers `RecipeHost` and **nothing else** - no route, because every primary is the host's. |

Four ways in and **one declaration** behind them, which is `DeclareSpooling`'s arrangement in the
GEM package: the routes and the end are the same whichever store answered, and a second copy of
`RecipeEquipment.HandledMessages` in a second overload is a list that can fall behind the first.

No deferred factory on the equipment side, because that end takes no `HsmsConnection`: there is no
cycle between the end, the connection and the router to break. The three one-way streams - 8, 13
and 15 - are the only registrations here that can be written that way.

## What is not here

**Four pairs**, and the README gives them row by row with which of three reasons refuses each - it
was four reasons until the attribute pair retired one and the directory retired another, three until
the owner and the namespace attribute went in, two since the existence question and the auto-select
flag did, and three again since the validate went in and moved the revision compare. It was five
pairs until the namespace space went in. In brief:

- **S15F33/F34**: an undefined field that **is** the message, so carrying it untouched leaves the
  row uninterpretable - `RCPSTATE` is the whole reply.
- **S15F45/F46**: every field reads - `CMPRESULT` stands where the served `VALACK` stands - and what
  the row adds is a **second revision** of one recipe, which no served row creates, lists or fetches.
  It used to be refused beside S15F43 on "nothing declares what a recipe's attributes are", which
  S15F4, S15F27 and S15F29 contradicted from the day they were served; the validate went in on that.
A recipe's **version** is set by a host at **S20F11**, which is where reading the firmer-row measure
a second time left it: S15F4 and S15F36 carry `RCPVER`, no row of stream 15 sets one, and of the two
in the reference that do, S20F11 was refused against a stream 15 row no better documented than
itself and doing less. S19F7, the other, cites it now.

And the two **flags** are served, which is where reading "the field the row turns on" left it: the
reference defines fifteen items as `BOOLEAN`, every one of them a yes-or-no flag and three of them
the recipe family's own that no row names, so `RCPEXIST` and `AUTOSEL` read off a family rather than
off a slot.

- **S15F11/F12 and S15F47/F48**: a value only the machine could produce, and it would have to
  produce it for a host to act on. A checksum is a **computation** nobody specifies - and stream 7's
  three verify rows send the whole body instead, which is why all three are served; and S15F48's
  third column is a value with **no name beside it**, where both served attribute replies carry the
  pair. The namespace space was the third until its refusal's own words were read back: it said a
  host compares the space with what it means to send, and **a comparison has the unit of its other
  operand** - `LENGTH`, bytes here, and compared with the room left by every grant this repository
  already serves. See [`RecipeNamespaceSpace`](#recipenamespacespace).
- The owner and the namespace attribute were in that third group until the measure was read one row
  at a time. Both cross from one end to the other and **neither has a reader**: `RCPOWNER` is named
  by exactly one row in the whole reference, and a namespace attribute's value comes from the
  application rather than from the machine, which is stream 21's position for an item attribute.
- **Stream 19 and stream 20**, which are the same capability under other numbers. Six of stream
  19's ten pairs and eight of stream 20's seventeen are rows this package already answers - and
  the measure means the *capability*, not the body: only three of its rows are item for item the
  row they cite. Stream 19's directory was the seventh until its body was diffed against S15F4's:
  it carries a time per recipe no served row reports, so it is served. The two stream 20 rows that were refused as an addition a host cannot see
  are both served - the upload by version because the store binds the version it hands back, and
  the rename that moves because the store does it in one step, so Rejected means nothing changed.

And **no row here is refused for its shape**, which is a change: the directory was the last one, and
its nesting came from S7F36 the way every body in this library comes from a served sibling.
