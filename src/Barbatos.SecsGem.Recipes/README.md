# Barbatos.SecsGem.Recipes

Recipe management - SECS-II **stream 15**, with the notification of S6F25 - for **.NET 8, 9 and
10**: a host downloads a recipe to a machine, has it verified, selects it, and gets it back; and
either end works with the recipe namespaces the other has.

> Part of **[Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem)** - a modern,
> allocation-conscious SECS-II / HSMS-SS / GEM stack for .NET 8, 9 and 10.

> **Check this against the other end before you use it.** The messages are those of the
> [catalogue](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.Catalog/README.md), which is not SEMI E5. Two public sources
> print the body of each but one, S15F18. What the services mean is in SEMI E42, which SEMI lists as
> inactive and which no public source prints. [The last section](#what-the-messages-do-not-say)
> says what that leaves open.

## Install

```
dotnet add package Barbatos.SecsGem.Recipes
```

Depends on `Barbatos.SecsGem.Hsms` and `Barbatos.SecsGem.Objects`, whose service errors a refusal
carries, and **not on GEM**.

**Most machines do not use this.** Process programs are stream 7's, which is part of GEM and in
`Barbatos.SecsGem.Gem`. A machine that has stream 15 says so in its manual. The two can go side by
side.

## Downloading and selecting

```csharp
// The machine. Every recipe is a file, and what is selected is there again after a restart.
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddRecipeExecutor(provider => new RecipeStore(
        "/var/lib/etcher/recipes",
        provider.GetService<ILogger<RecipeStore>>())
    {
        Verifier = (recipe, _) => ValueTask.FromResult(Etcher.FindMistakes(recipe.Body.GetText())),
    })
    .RunAsHostedService();

// The host.
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddRecipes()
    .RunAsHostedService();
```

```csharp
var recipes = provider.GetRequiredService<RecipePeer>();

var taken = await recipes.DownloadAsync(
    new Recipe
    {
        Specification = "PROD>ETCH-7>",
        Attributes = [new RecipeAttribute("Author", "night shift")],
        Body = RecipeBody.FromText("STEP 1: pump down\nSTEP 2: etch 40s\n"),
    },
    mayOverwrite: false);

if (!taken.Reply.IsSuccessful)
{
    Console.WriteLine(taken.Reply);     // CannotPerform: 11 There is a recipe ETCH-7 already.
}

var verified = await recipes.VerifyAsync(new RecipeVerifyRequest { RecipeIds = [taken.RecipeId] });

await recipes.SelectAsync(
    "",
    [
        new RecipeSelection
        {
            RecipeId = "ETCH-7",
            Parameters = [new RecipeParameter("EtchTime", SecsItem.U2(50))],
        },
    ]);

var back = await recipes.UploadAsync("PROD>ETCH-7>");
```

| Out | In | What | Method of `RecipePeer` |
| --- | --- | --- | --- |
| S15F27 | S15F28 | here is a recipe | `DownloadAsync` |
| S15F29 | S15F30 | is it a good one | `VerifyAsync` |
| S15F31 | S15F32 | give me one | `UploadAsync` |
| S15F33 | S15F34 | use these | `SelectAsync` |
| S15F35 | S15F36 | stop using these, or delete them | `RemoveAsync` |
| S15F49 | S15F50 | I have a large one for you | `OfferLargeAsync` |
| S15F51 | S15F52 | have a large one ready for me | `RequestLargeAsync` |

**A refusal is a result, not an exception.** Every answer has a `RecipeReply`: `RMACK` as
`RecipeAcknowledgement`, and the errors with their codes and texts. `PerformedWithErrors` means that
some of it was done, and the errors say what was not. What throws `SecsException` is a reply that
cannot be read, or one about another recipe or request than was asked for.

## What a recipe is

A `Recipe` has a specification, attributes and a body.

- **The specification** - `RCPSPEC` - is an E39 object specifier: `PROD>ETCH-7>` is the recipe
  `ETCH-7` in the namespace `PROD`. `Recipe.Id` is the last part of it, which is what `RCPID` holds
  in the messages that name a recipe that way. How E42 forms an identifier is in no public source,
  so nothing here takes one apart.
- **The body** is bytes or text, and goes as binary or as ASCII. `RecipeBody.IsText` says which, and
  a recipe comes back from the store as it came in. A body of numbers is refused. It is kept in
  chunks, so a recipe of megabytes is not one large array.
- **Attributes** and **parameters** hold a value of any format, as a copy. `CreateValue` makes an
  item of it, which is yours to dispose.

## The store

`RecipeStore` is an `IRecipeExecutor` for a machine that keeps its recipes: `new RecipeStore()` in
memory, `new RecipeStore(directory)` on the disk.

- **On the disk before the host hears that it was taken.** Each recipe is a file, written under a
  temporary name and renamed, so that a power cut leaves the old recipe or the new one. The name of
  a file is a number: a name that a host chose is never part of a path. Bodies are read when
  somebody asks. Files of the earlier version of this package are left alone.
- **One recipe has one identifier.** Selecting and deleting name nothing else, so `DEV>ETCH-7>`
  takes the place of `PROD>ETCH-7>` if it may overwrite, and is refused if not.
- **A recipe that is selected stays as it is.** It is neither replaced nor deleted until it is
  deselected.
- **Selecting is all or nothing, and adds.** One recipe that is not there, and nothing is selected.
  S15F35 deselects.
- **Deleting goes as far as it can**, and says which recipes are left.
- **An empty list names no recipe.** It is refused, and does not mean every one.

`Verifier` checks a recipe for S15F29, which is refused without one. `SelectionCheck` can refuse a
selection for what its parameters are. `MaximumRecipes` is 1000 and `MaximumLength` 128 MiB unless
you set them.

```csharp
foreach (var selection in store.Selected)
{
    var recipe = await store.FindAsync(selection.RecipeId);
}
```

A machine that keeps its recipes somewhere else implements `IRecipeExecutor` itself, which has five
methods.

## Large recipes

An item holds 16 777 215 bytes, and many links take less. For a recipe that does not fit, stream 15
moves the name and [stream 13](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.DataSets/README.md) the bytes, as a data set
whose name is the recipe's specification. Register an `ILargeRecipeService` beside the executor:

```csharp
public ValueTask<LargeRecipeAcknowledgement> OfferAsync(
    string name, bool mayOverwrite, CancellationToken token)
{
    _ = Task.Run(async () =>
    {
        var data = await dataSets.ReceiveAsync(name);                       // S13F3, F5 and F7
        var result = await StoreAsync(name, data, mayOverwrite);

        await recipes.SendVerificationAsync(name, result.RecipeId, result.Reply);       // S15F53
    });

    return ValueTask.FromResult(LargeRecipeAcknowledgement.WillBePerformed);
}
```

Answer first and move it afterwards, because the host waits for the answer no longer than T3. The
host hears how it went from its own `Verified` event. A whole one is in the samples, as
[`LargeRecipes`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/samples/Barbatos.SecsGem.Samples.Equipment/LargeRecipes.cs). Without a
service both messages are answered `Unspecified`.

## Namespaces

S15F3 to F26 are for an end that manages recipes: usually the host or a recipe management system,
and then it is the machine that asks. Implement `IRecipeNamespaceService` for it and register it
with `AddRecipeNamespaces`.

| Out | In | What | Method of `RecipePeer` |
| --- | --- | --- | --- |
| S15F3 | S15F4 | make or delete a namespace | `ChangeNamespaceAsync` |
| S15F5 | S15F6 | rename one | `RenameNamespaceAsync` |
| S15F7 | S15F8 | how much room is there | `GetSpaceAsync` |
| S15F9 | S15F10 | is this recipe there, and protected | `GetStatusAsync` |
| S15F11 | S15F12 | which version should I use | `GetVersionAsync` |
| S15F13 | S15F14 | make a recipe, or change one | `SaveAsync` |
| S15F15 | S15F16 | store these parts of one | `StoreAsync` |
| S15F17 | S15F18 | give me these parts of one | `RetrieveAsync` |
| S15F19 | S15F20 | rename or copy one | `RenameAsync` |
| S15F21 | S15F22 | delete, protect, verify, link, certify, move | `ActAsync` |
| S15F23 | S15F24 | what do these consist of | `DescribeAsync` |
| S15F25 | S15F26 | change an agent's variables | `UpdateParametersAsync` |

**No implementation comes with the package.** What makes a new version, and what linking or
certifying a recipe does, is in SEMI E42 and in no public source, so a namespace made up here would
be one that nothing else understands.

A namespace can answer S15F21 with `WillBePerformed` and say later how each recipe went:

```csharp
await recipes.NotifyAsync(new RecipeNotification
{
    OperationId = action.OperationId,
    LinkId = 0,                                 // nought when it is the last
    Specification = "PROD>ETCH-7>",
    Change = RecipeChange.Certified,
});                                             // S6F25, which raises Notified at the other end
```

## What is refused for you

- **A field that cannot be read.** The request is answered `CannotPerform` with error 12 and the
  name of the item, and does not reach your service: a list of recipes that could not be read must
  not become an empty one. `S6F25` is refused with its own code.
- **A command that has no name here.** A number of `RMNSCMD`, `RCPCMD`, `RCPSECCODE` or `RCPDEL`
  that the item's table does not have is refused in the same way. In a reply such a number is handed
  over as it came.
- **A service that throws.** The answer is `CannotPerform` with error 32770, and the exception is
  logged and not sent.
- **S15F1** is answered from the link: `NoSpace` when the message would be larger than the link
  takes. HSMS has no blocks, so nobody needs to ask.

## What the messages do not say

- **What S15F37 to F48 are for.** They keep one namespace in several places. Their bodies are known,
  and nothing public says what an approval or a rebuild does. They are not served.
- **How an identifier is formed**, with its class, name and version. See
  [above](#what-a-recipe-is).
- **Whether selecting replaces what was selected.** Here it adds, because there is a message for
  deselecting.
- **Whether part of a selection can succeed.** Here it cannot.
- **Who may delete a selected recipe.** Here nobody.
- **What a link identifier is on a refusal.** It is sent as nought, and an empty one is taken from
  the other end when it refuses.
- **What to call a recipe when the other end calls it something else.** S15F28 says what the machine
  calls it, and `RecipeDownloadResult.RecipeId` is that.

## Documentation

- Concepts and worked examples: this file.
- Member-by-member reference: [`API-REFERENCE.md`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.Recipes/API-REFERENCE.md).
- Repository overview: [Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem).

## Status

The public API may still change while the version is 0.x. What each version brings is in the
[changelog](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/CHANGELOG.md).
