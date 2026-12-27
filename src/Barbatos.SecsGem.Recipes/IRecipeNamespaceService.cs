// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.Recipes;

/// <summary>Recipe namespaces, and the managed recipes in them: what S15F3 to F26 ask of an end that has some.</summary>
/// <remarks>
/// <para>
/// Usually the host has them, or a recipe management system beside it, and a machine asks. The messages go
/// either way.
/// </para>
/// <para>
/// There is no implementation of this here. What makes a version, what linking or certifying a recipe does and
/// who may do it is in SEMI E42 and in no public source, so it is for whoever has namespaces to say.
/// </para>
/// <para>
/// One that throws is answered for as a failure. Say what is wrong in the reply instead, with the codes of
/// <see cref="ServiceErrorCodes"/>.
/// </para>
/// </remarks>
public interface IRecipeNamespaceService
{
    /// <summary>Makes a namespace or deletes one - S15F3.</summary>
    /// <param name="recipeNamespace">Which - <c>RMNSSPEC</c>.</param>
    /// <param name="command">What to do.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it went.</returns>
    ValueTask<RecipeReply> ChangeNamespaceAsync(string recipeNamespace, RecipeNamespaceCommand command, CancellationToken cancellationToken);

    /// <summary>Gives a namespace another name - S15F5.</summary>
    /// <param name="recipeNamespace">Which - <c>RMNSSPEC</c>.</param>
    /// <param name="newName">What it is to be called - <c>RMNEWNS</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it went.</returns>
    ValueTask<RecipeReply> RenameNamespaceAsync(string recipeNamespace, string newName, CancellationToken cancellationToken);

    /// <summary>Says how much room there is - S15F7.</summary>
    /// <param name="objectSpecification">Where - <c>OBJSPEC</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The number of bytes.</returns>
    ValueTask<RecipeSpace> GetSpaceAsync(string objectSpecification, CancellationToken cancellationToken);

    /// <summary>Says whether a recipe is there, and whether it can be changed - S15F9.</summary>
    /// <param name="recipe">Which - <c>RCPSPEC</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The status. A recipe that is not there is an answer and not an error.</returns>
    ValueTask<RecipeStatusResult> GetStatusAsync(string recipe, CancellationToken cancellationToken);

    /// <summary>Says which version of a recipe to use - S15F11.</summary>
    /// <param name="recipeNamespace">Where - <c>RMNSSPEC</c>.</param>
    /// <param name="recipeClass">The class of the recipe - <c>RCPCLASS</c>.</param>
    /// <param name="name">Its name - <c>RCPNAME</c>.</param>
    /// <param name="agent">Who wants to know - <c>AGENT</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The version.</returns>
    ValueTask<RecipeVersionResult> GetVersionAsync(string recipeNamespace, string recipeClass, string name, string agent, CancellationToken cancellationToken);

    /// <summary>Makes a recipe, or changes one - S15F13.</summary>
    /// <param name="recipe">The recipe.</param>
    /// <param name="isUpdate">Whether there is one already, and it is to be changed - <c>RCPUPDT</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it went.</returns>
    ValueTask<RecipeReply> SaveAsync(Recipe recipe, bool isUpdate, CancellationToken cancellationToken);

    /// <summary>Stores parts of a recipe - S15F15.</summary>
    /// <param name="recipe">Which - <c>RCPSPEC</c>.</param>
    /// <param name="sections">Which parts - <c>RCPSECCODE</c>.</param>
    /// <param name="contents">The parts. It has those that <paramref name="sections"/> names, and no other.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it went.</returns>
    ValueTask<RecipeStoreResult> StoreAsync(string recipe, RecipeSectionCode sections, RecipeContents contents, CancellationToken cancellationToken);

    /// <summary>Gives parts of a recipe - S15F17.</summary>
    /// <param name="recipe">Which - <c>RCPSPEC</c>.</param>
    /// <param name="sections">Which parts - <c>RCPSECCODE</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The parts.</returns>
    ValueTask<RecipeRetrieval> RetrieveAsync(string recipe, RecipeSectionCode sections, CancellationToken cancellationToken);

    /// <summary>Gives a recipe another identifier, or copies it under one - S15F19.</summary>
    /// <param name="recipe">Which - <c>RCPSPEC</c>.</param>
    /// <param name="newId">The identifier - <c>RCPNEWID</c>.</param>
    /// <param name="isCopy">Whether the old one stays - <c>RCPRENAME</c>, which is <c>FALSE</c> for a copy.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it went.</returns>
    ValueTask<RecipeReply> RenameAsync(string recipe, string newId, bool isCopy, CancellationToken cancellationToken);

    /// <summary>Does something with recipes - S15F21.</summary>
    /// <param name="action">What, and with which.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it went.</returns>
    ValueTask<RecipeActionResult> ActAsync(RecipeAction action, CancellationToken cancellationToken);

    /// <summary>Says what recipes consist of - S15F23.</summary>
    /// <param name="objectSpecification">Where they are - <c>OBJSPEC</c>.</param>
    /// <param name="recipeIds">Which - <c>RCPID</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The parts of each, in the order of <paramref name="recipeIds"/>: a recipe has no other name in the answer.</returns>
    ValueTask<RecipeDescriptions> DescribeAsync(string objectSpecification, IReadOnlyList<string> recipeIds, CancellationToken cancellationToken);

    /// <summary>Changes the variables that a namespace's recipes have for an agent - S15F25.</summary>
    /// <param name="recipeNamespace">Which namespace - <c>RMNSSPEC</c>.</param>
    /// <param name="agent">Which agent - <c>AGENT</c>.</param>
    /// <param name="parameters">The variables, each with its <see cref="RecipeParameter.Rule"/>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it went.</returns>
    ValueTask<RecipeReply> UpdateParametersAsync(string recipeNamespace, string agent, IReadOnlyList<RecipeParameter> parameters, CancellationToken cancellationToken);
}
