// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;
using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.Recipes.UnitTests;

/// <summary>Recipe namespaces that write down what they were asked, and answer with every field filled.</summary>
internal sealed class Namespaces : IRecipeNamespaceService
{
    public ConcurrentQueue<string> Seen { get; } = new();

    /// <summary>Gets or sets how everything goes.</summary>
    public RecipeReply Reply { get; set; } = RecipeReply.Successful;

    public bool Fails { get; set; }

    public RecipeContents? Contents { get; set; }

    public IReadOnlyList<IReadOnlyList<RecipeDescriptor>> Descriptors { get; set; } = [];

    public ValueTask<RecipeReply> ChangeNamespaceAsync(string recipeNamespace, RecipeNamespaceCommand command, CancellationToken cancellationToken)
        => Answer($"{command} {recipeNamespace}", Reply);

    public ValueTask<RecipeReply> RenameNamespaceAsync(string recipeNamespace, string newName, CancellationToken cancellationToken)
        => Answer($"{recipeNamespace} is {newName}", Reply);

    public ValueTask<RecipeSpace> GetSpaceAsync(string objectSpecification, CancellationToken cancellationToken)
        => Answer($"space of {objectSpecification}", new RecipeSpace { Bytes = 5_000_000_000, Reply = Reply });

    public ValueTask<RecipeStatusResult> GetStatusAsync(string recipe, CancellationToken cancellationToken)
        => Answer($"status of {recipe}", new RecipeStatusResult { Status = RecipeStatus.Protected, Version = "3", Reply = Reply });

    public ValueTask<RecipeVersionResult> GetVersionAsync(string recipeNamespace, string recipeClass, string name, string agent, CancellationToken cancellationToken)
        => Answer($"version of {recipeNamespace} {recipeClass} {name} for {agent}", new RecipeVersionResult { Agent = agent, Version = "4", Reply = Reply });

    public ValueTask<RecipeReply> SaveAsync(Recipe recipe, bool isUpdate, CancellationToken cancellationToken)
        => Answer($"{(isUpdate ? "update" : "create")} {recipe.Print()}", Reply);

    public ValueTask<RecipeStoreResult> StoreAsync(string recipe, RecipeSectionCode sections, RecipeContents contents, CancellationToken cancellationToken)
        => Answer($"store {sections} of {recipe}: {contents.Print()}", new RecipeStoreResult { Sections = sections, Reply = Reply });

    public ValueTask<RecipeRetrieval> RetrieveAsync(string recipe, RecipeSectionCode sections, CancellationToken cancellationToken)
        => Answer($"retrieve {sections} of {recipe}", new RecipeRetrieval { Contents = Contents, Reply = Reply });

    public ValueTask<RecipeReply> RenameAsync(string recipe, string newId, bool isCopy, CancellationToken cancellationToken)
        => Answer($"{(isCopy ? "copy" : "rename")} {recipe} to {newId}", Reply);

    public ValueTask<RecipeActionResult> ActAsync(RecipeAction action, CancellationToken cancellationToken)
        => Answer(
            $"{action.Command} {string.Join(',', action.RecipeIds)} of {action.Namespace} for {action.Agent} as {action.OperationId}",
            new RecipeActionResult { Agent = action.Agent, LinkId = action.OperationId, Reply = Reply });

    public ValueTask<RecipeDescriptions> DescribeAsync(string objectSpecification, IReadOnlyList<string> recipeIds, CancellationToken cancellationToken)
        => Answer($"describe {string.Join(',', recipeIds)} of {objectSpecification}", new RecipeDescriptions { Recipes = Descriptors, Reply = Reply });

    public ValueTask<RecipeReply> UpdateParametersAsync(string recipeNamespace, string agent, IReadOnlyList<RecipeParameter> parameters, CancellationToken cancellationToken)
        => Answer($"parameters of {recipeNamespace} for {agent}: {string.Join(',', parameters.Select(static one => $"{one.Print()} {one.Rule}"))}", Reply);

    private ValueTask<T> Answer<T>(string asked, T answer)
    {
        Seen.Enqueue(asked);

        return Fails ? throw new InvalidOperationException("Broken.") : ValueTask.FromResult(answer);
    }
}

/// <summary>A machine that writes down what it was asked, and answers with every field filled.</summary>
internal sealed class Machine : IRecipeExecutor, ILargeRecipeService
{
    public ConcurrentQueue<string> Seen { get; } = new();

    public RecipeReply Reply { get; set; } = RecipeReply.Successful;

    public bool Fails { get; set; }

    public LargeRecipeAcknowledgement LargeReply { get; set; } = LargeRecipeAcknowledgement.WillBePerformed;

    public ValueTask<RecipeDownloadResult> DownloadAsync(Recipe recipe, bool mayOverwrite, CancellationToken cancellationToken)
        => Answer(
            $"download {recipe.Print()}{(mayOverwrite ? " over" : string.Empty)}",
            new RecipeDownloadResult { RecipeId = "M1", Attributes = [new RecipeAttribute("Slot", SecsItem.U1(4))], Reply = Reply });

    public ValueTask<RecipeVerification> VerifyAsync(RecipeVerifyRequest request, CancellationToken cancellationToken)
        => Answer(
            $"verify {string.Join(',', request.RecipeIds)} on {request.Executor} as {request.OperationId}",
            new RecipeVerification
            {
                LinkId = request.OperationId,
                RecipeId = request.RecipeIds[^1],
                Attributes = [new RecipeAttribute("Steps", SecsItem.U1(9))],
                Reply = Reply,
            });

    public ValueTask<RecipeUploadResult> UploadAsync(string recipe, CancellationToken cancellationToken)
        => Answer(
            $"upload {recipe}",
            new RecipeUploadResult
            {
                Recipe = new Recipe { Specification = "another name", Attributes = [new RecipeAttribute("Author", "me")], Body = RecipeBody.From([1, 2, 3]) },
                Reply = Reply,
            });

    public ValueTask<RecipeReply> SelectAsync(string executor, IReadOnlyList<RecipeSelection> selections, CancellationToken cancellationToken)
        => Answer($"select {string.Join(',', selections.Select(static one => one.Print()))} on {executor}", Reply);

    public ValueTask<RecipeReply> RemoveAsync(string executor, RecipeRemoval removal, IReadOnlyList<string> recipeIds, CancellationToken cancellationToken)
        => Answer($"{removal} {string.Join(',', recipeIds)} on {executor}", Reply);

    public ValueTask<LargeRecipeAcknowledgement> OfferAsync(string name, bool mayOverwrite, CancellationToken cancellationToken)
        => Answer($"offer {name}{(mayOverwrite ? " over" : string.Empty)}", LargeReply);

    public ValueTask<LargeRecipeAcknowledgement> RequestAsync(string name, CancellationToken cancellationToken)
        => Answer($"request {name}", LargeReply);

    private ValueTask<T> Answer<T>(string asked, T answer)
    {
        Seen.Enqueue(asked);

        return Fails ? throw new InvalidOperationException("Broken.") : ValueTask.FromResult(answer);
    }
}
