# Barbatos.SecsGem.Recipes - API reference

Namespace `Barbatos.SecsGem.Recipes`, except where noted. Concepts and worked examples live in
[`README.md`](README.md); this page is member-by-member.

- [`RecipePeer`](#recipepeer)
- [Recipes](#recipes)
- [Codes](#codes)
- [Results](#results)
- [Events](#events)
- [`IRecipeExecutor` and `ILargeRecipeService`](#irecipeexecutor-and-ilargerecipeservice)
- [`RecipeStore`](#recipestore)
- [`IRecipeNamespaceService`](#irecipenamespaceservice)
- [Registration](#registration)

## `RecipePeer`

`sealed class RecipePeer` - either end.

| Member | |
| --- | --- |
| `RecipePeer(HsmsConnection connection, IRecipeNamespaceService? namespaces = null, IRecipeExecutor? executor = null, ILargeRecipeService? large = null, ILogger<RecipePeer>? logger = null)` | What it is given decides what it answers. |
| `static IReadOnlyList<(byte Stream, byte Function)> HandledMessages` | S6F25, S15F1 and S15F53, which every end answers. |
| `static IReadOnlyList<(byte Stream, byte Function)> NamespaceMessages` | The odd functions from S15F3 to F25. |
| `static IReadOnlyList<(byte Stream, byte Function)> ExecutorMessages` | The odd functions from S15F27 to F35, with F49 and F51. |
| `event EventHandler<RecipeNotifiedEventArgs>? Notified` | S6F25. The other end is told that it failed when a handler throws. |
| `event EventHandler<RecipeVerifiedEventArgs>? Verified` | S15F53. |
| `ValueTask HandleAsync(SecsTransaction transaction, CancellationToken cancellationToken = default)` | Answers one of the messages above. Throws `InvalidOperationException` for one that needs a service this end was made without. |

What it asks. Every method has a `CancellationToken cancellationToken = default` at the end, and
throws `SecsException` for a reply that cannot be read or is about something else.

| Member | |
| --- | --- |
| `ValueTask<RecipeDownloadResult> DownloadAsync(Recipe recipe, bool mayOverwrite)` | S15F27. |
| `ValueTask<RecipeVerification> VerifyAsync(RecipeVerifyRequest request)` | S15F29. |
| `ValueTask<RecipeUploadResult> UploadAsync(string recipe)` | S15F31. |
| `ValueTask<RecipeReply> SelectAsync(string executor, IReadOnlyList<RecipeSelection> selections)` | S15F33. |
| `ValueTask<RecipeReply> RemoveAsync(string executor, RecipeRemoval removal, IReadOnlyList<string> recipeIds)` | S15F35. |
| `ValueTask<LargeRecipeAcknowledgement> OfferLargeAsync(string name, bool mayOverwrite)` | S15F49. |
| `ValueTask<LargeRecipeAcknowledgement> RequestLargeAsync(string name)` | S15F51. |
| `ValueTask SendVerificationAsync(string recipe, string recipeId, RecipeReply result)` | S15F53, from the machine. |
| `ValueTask<bool> NotifyAsync(RecipeNotification notification)` | S6F25. Whether the other end took it. |
| `ValueTask<RecipeGrant> InquireAsync(string recipe, ulong length)` | S15F1. HSMS does not need it. |
| `ValueTask<RecipeReply> ChangeNamespaceAsync(string recipeNamespace, RecipeNamespaceCommand command)` | S15F3. |
| `ValueTask<RecipeReply> RenameNamespaceAsync(string recipeNamespace, string newName)` | S15F5. |
| `ValueTask<RecipeSpace> GetSpaceAsync(string objectSpecification)` | S15F7. |
| `ValueTask<RecipeStatusResult> GetStatusAsync(string recipe)` | S15F9. |
| `ValueTask<RecipeVersionResult> GetVersionAsync(string recipeNamespace, string recipeClass, string name, string agent = "")` | S15F11. |
| `ValueTask<RecipeReply> SaveAsync(Recipe recipe, bool isUpdate)` | S15F13. |
| `ValueTask<RecipeStoreResult> StoreAsync(string recipe, RecipeSectionCode sections, RecipeContents contents)` | S15F15. Throws `ArgumentException` when `contents` does not have the parts that `sections` names. |
| `ValueTask<RecipeRetrieval> RetrieveAsync(string recipe, RecipeSectionCode sections)` | S15F17. |
| `ValueTask<RecipeReply> RenameAsync(string recipe, string newId, bool isCopy)` | S15F19. |
| `ValueTask<RecipeActionResult> ActAsync(RecipeAction action)` | S15F21. |
| `ValueTask<RecipeDescriptions> DescribeAsync(string objectSpecification, IReadOnlyList<string> recipeIds)` | S15F23. Throws `SecsException` for another number of recipes than was asked about. |
| `ValueTask<RecipeReply> UpdateParametersAsync(string recipeNamespace, string agent, IReadOnlyList<RecipeParameter> parameters)` | S15F25. |

## Recipes

| Member | |
| --- | --- |
| `sealed class Recipe` | `required string Specification` (`RCPSPEC`), `IReadOnlyList<RecipeAttribute> Attributes`, `required RecipeBody Body`, `string Id` (`RCPID`: the last object of the specification, or all of it when it is not a specifier) |
| `sealed class RecipeAttribute` | `RecipeAttribute(string name, SecsItem value)`, or with a `string value`; `Name`, `SecsItem CreateValue()`. The value is copied, and may be a list. |
| `sealed class RecipeParameter` | `RecipeParameter(string name, SecsItem value)`, or with a `string value`; `Name`, `string Rule` (`RCPPARRULE`, S15F25 only), `SecsItem CreateValue()`. Throws `ArgumentException` for a list. |
| `sealed class RecipeSelection` | `required string RecipeId`, `IReadOnlyList<RecipeParameter> Parameters` |
| `sealed class RecipeSection` | `required string Name` (`RCPSECNM`), `IReadOnlyList<RecipeAttribute> Attributes` |
| `sealed class RecipeContents` | `RecipeSection? Generic`, `RecipeBody? Body`, `IReadOnlyList<RecipeSection>? AgentSpecific`. `null` is a part that is not there. |

`sealed class RecipeBody` - what a recipe says, in chunks. It does not change.

| Member | |
| --- | --- |
| `static RecipeBody Empty` | |
| `bool IsText` | Whether it goes as ASCII and not as binary. |
| `long Length`, `IReadOnlyList<ReadOnlyMemory<byte>> Chunks` | |
| `static RecipeBody From(ReadOnlySpan<byte> bytes)` | A binary one. |
| `static RecipeBody FromText(string text)` | One of text. Throws `ArgumentException` for a character above U+00FF. |
| `static ValueTask<RecipeBody> ReadFromAsync(Stream source, CancellationToken cancellationToken = default)` | A binary one. |
| `ValueTask WriteToAsync(Stream destination, CancellationToken cancellationToken = default)` | |
| `void CopyTo(Span<byte> destination)` | Throws `ArgumentException` when it does not fit. |
| `string GetText()` | Text as it is, and bytes read as UTF-8. |

## Codes

| Enum | Item | Members |
| --- | --- | --- |
| `RecipeAcknowledgement : byte` | `RMACK` | `Successful` 0, `CannotPerform` 1, `PerformedWithErrors` 2, `WillBePerformed` 3, `NoSuchRequest` 4 |
| `RecipeGrant : byte` | `RMGRNT` | `Granted` 0, `NotNow` 1, `NoSpace` 2, `OnHold` 3 |
| `RecipeNamespaceCommand : byte` | `RMNSCMD` | `Create` 1, `Delete` 5 |
| `RecipeStatus : byte` | `RCPSTAT` | `DoesNotExist` 0, `Unprotected` 8, `Protected` 9 |
| `RecipeCommand : byte` | `RCPCMD` | `Delete` 5, `Unprotect` 8, `Protect` 9, `Verify` 10, `Link` 11, `Unlink` 12, `Certify` 13, `Decertify` 14, `Download` 15, `Upload` 16 |
| `RecipeSectionCode : byte` | `RCPSECCODE` | `Generic` 1, `GenericAndBody` 3, `EveryAgent` 4, `All` 7, `OneAgent` 8, `GenericBodyAndOneAgent` 11 |
| `RecipeRemoval : byte` | `RCPDEL` | `Delete` 0, `Deselect` 1 |
| `RecipeChange : uint` | `RMCHGSTAT` | `None` 0, `Created` 1, `Updated` 2, `Stored` 3, `Replaced` 4, `Deleted` 5, `Copied` 6, `Renamed` 7, `Unprotected` 8, `Protected` 9, `Verified` 10, `Linked` 11, `Unlinked` 12, `Certified` 13, `Decertified` 14, `Selected` 15, `Deselected` 16 |
| `LargeRecipeAcknowledgement : byte` | `ACKC15` | `Accepted` 0, `WillBePerformed` 1, `NotFound` 2, `PermissionNotGranted` 3, `Unspecified` 4 |

## Results

`sealed class RecipeReply` - `RMACK` and the errors with it.

| Member | |
| --- | --- |
| `static RecipeReply Successful` | |
| `static RecipeReply Refused(params ServiceError[] errors)` | `CannotPerform`. |
| `required RecipeAcknowledgement Acknowledgement` | |
| `IReadOnlyList<ServiceError> Errors` | From `Barbatos.SecsGem.Objects`, whose `ServiceErrorCodes` has the numbers. |
| `bool IsSuccessful` | `Successful` and nothing else: a service that will be performed is not done. |

Each of these has a `required RecipeReply Reply` as well. A number is `null` when nobody gave it.

| Type | |
| --- | --- |
| `RecipeDownloadResult` | `string RecipeId`, which is what the machine calls it; `Attributes` |
| `RecipeVerification` | `uint LinkId`, `string RecipeId`, `Attributes` |
| `RecipeUploadResult` | `Recipe? Recipe` |
| `RecipeSpace` | `ulong? Bytes` |
| `RecipeStatusResult` | `RecipeStatus? Status`, `string Version` |
| `RecipeVersionResult` | `string Agent`, `string Version` |
| `RecipeStoreResult` | `RecipeSectionCode? Sections` |
| `RecipeRetrieval` | `RecipeContents? Contents` |
| `RecipeActionResult` | `string Agent`, `uint LinkId` |
| `RecipeDescriptions` | `IReadOnlyList<IReadOnlyList<RecipeDescriptor>> Recipes`, one list for each recipe, in the order they were asked about |

What a request holds:

| Type | |
| --- | --- |
| `RecipeVerifyRequest` | `uint OperationId`, `string Executor` (`RESPEC`), `required IReadOnlyList<string> RecipeIds` |
| `RecipeAction` | `required RecipeCommand Command`, `required string Namespace`, `uint OperationId`, `string Agent`, `required IReadOnlyList<string> RecipeIds` |
| `RecipeDescriptor` | `required string Name`, `string Time`, `ulong? Length` |
| `RecipeNotification` | `uint OperationId`, `uint LinkId`, `required string Specification`, `required RecipeChange Change`, `Attributes`, `RecipeReply Reply` |

## Events

| Type | |
| --- | --- |
| `RecipeNotifiedEventArgs(RecipeNotification notification)` | `Notification` |
| `RecipeVerifiedEventArgs(string specification, string recipeId, RecipeReply reply)` | `Specification`, `RecipeId`, `Reply` |

## `IRecipeExecutor` and `ILargeRecipeService`

What a machine does with S15F27 to F36. Every method has a `CancellationToken cancellationToken` at
the end. One that throws is answered for as a failure.

| Member | |
| --- | --- |
| `ValueTask<RecipeDownloadResult> DownloadAsync(Recipe recipe, bool mayOverwrite)` | The recipe can be kept. |
| `ValueTask<RecipeVerification> VerifyAsync(RecipeVerifyRequest request)` | |
| `ValueTask<RecipeUploadResult> UploadAsync(string recipe)` | It goes out under the name it was asked for by. |
| `ValueTask<RecipeReply> SelectAsync(string executor, IReadOnlyList<RecipeSelection> selections)` | |
| `ValueTask<RecipeReply> RemoveAsync(string executor, RecipeRemoval removal, IReadOnlyList<string> recipeIds)` | |

`ILargeRecipeService` has the two that give only a name:

| Member | |
| --- | --- |
| `ValueTask<LargeRecipeAcknowledgement> OfferAsync(string name, bool mayOverwrite, CancellationToken cancellationToken)` | S15F49. The host has a data set of that name to read. |
| `ValueTask<LargeRecipeAcknowledgement> RequestAsync(string name, CancellationToken cancellationToken)` | S15F51. The host wants one. |

## `RecipeStore`

`sealed class RecipeStore : IRecipeExecutor, IDisposable` - in memory or in a directory.

| Member | |
| --- | --- |
| `RecipeStore()` | In memory. |
| `RecipeStore(string directory, ILogger<RecipeStore>? logger = null)` | Takes up what is in the directory. One store to a directory. |
| `const string RecordExtension` | `.recipe`. |
| `string? Executor` | What uses the recipes. A request that names another is refused, and `null` takes any name. |
| `RecipeVerifier? Verifier` | `delegate ValueTask<IReadOnlyList<ServiceError>> RecipeVerifier(Recipe recipe, CancellationToken cancellationToken)`. S15F29 is refused without one. |
| `RecipeSelectionCheck? SelectionCheck` | The same with the parameters after the recipe. It must not ask the store, which is waiting for it. |
| `int MaximumRecipes`, `int MaximumLength` | 1000, and 134 217 728 bytes. Both throw `ArgumentOutOfRangeException` for nought and less. |
| `string? Directory` | The full path, or `null` in memory. |
| `IReadOnlyList<RecipeSelection> Selected` | In the order they were selected. It does not change once you have it. |
| `ValueTask<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken = default)` | The specifications, in the order of the identifiers. |
| `ValueTask<Recipe?> FindAsync(string recipe, CancellationToken cancellationToken = default)` | By specification or by identifier. |
| the five of `IRecipeExecutor` | A step that the disk refuses leaves everything as it was, and throws or says so. |

## `IRecipeNamespaceService`

What an end with recipe namespaces does with S15F3 to F26. Its twelve methods have the names and
arguments of `RecipePeer`'s, with a `CancellationToken cancellationToken` at the end:
`ChangeNamespaceAsync`, `RenameNamespaceAsync`, `GetSpaceAsync`, `GetStatusAsync`,
`GetVersionAsync`, `SaveAsync`, `StoreAsync`, `RetrieveAsync`, `RenameAsync`, `ActAsync`,
`DescribeAsync` and `UpdateParametersAsync`. The package has no implementation of it.

## Registration

Namespace `Microsoft.Extensions.DependencyInjection`, on `ISecsGemBuilder`.

| Member | |
| --- | --- |
| `AddRecipes()` | An end that asks, and answers `HandledMessages`. |
| `AddRecipeExecutor(IRecipeExecutor executor)`, or with a `Func<IServiceProvider, IRecipeExecutor>` | A machine. It answers `ExecutorMessages` too, with the `ILargeRecipeService` of the container if there is one. |
| `AddRecipeNamespaces(IRecipeNamespaceService namespaces)`, or with a `Func<IServiceProvider, IRecipeNamespaceService>` | An end with namespaces. It answers `NamespaceMessages` too. |

They go together on one builder, and each registers `RecipePeer`. An instance that was handed over
is disposed by whoever made it, and one that a function made by the container.
