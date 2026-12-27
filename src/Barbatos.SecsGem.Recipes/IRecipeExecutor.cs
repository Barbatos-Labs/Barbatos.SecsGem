// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.Recipes;

/// <summary>What a machine does with the recipes a host sends it: S15F27 to F36.</summary>
/// <remarks>
/// <para><see cref="RecipeStore"/> is one, and enough for a machine that keeps its recipes and uses them.</para>
/// <para>
/// One that throws is answered for as a failure. Say what is wrong in the reply instead, with the codes of
/// <see cref="ServiceErrorCodes"/>.
/// </para>
/// </remarks>
public interface IRecipeExecutor
{
    /// <summary>Takes a recipe - S15F27.</summary>
    /// <param name="recipe">The recipe. It can be kept.</param>
    /// <param name="mayOverwrite">Whether it may take the place of one with the same identifier - <c>RCPOWCODE</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What the machine calls it, and whether it was taken.</returns>
    ValueTask<RecipeDownloadResult> DownloadAsync(Recipe recipe, bool mayOverwrite, CancellationToken cancellationToken);

    /// <summary>Checks recipes - S15F29.</summary>
    /// <param name="request">Which.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What was found.</returns>
    ValueTask<RecipeVerification> VerifyAsync(RecipeVerifyRequest request, CancellationToken cancellationToken);

    /// <summary>Gives a recipe - S15F31.</summary>
    /// <param name="recipe">Which - <c>RCPSPEC</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The recipe. It goes out under the name it was asked for by.</returns>
    ValueTask<RecipeUploadResult> UploadAsync(string recipe, CancellationToken cancellationToken);

    /// <summary>Selects recipes for use - S15F33.</summary>
    /// <param name="executor">What is to use them - <c>RESPEC</c>.</param>
    /// <param name="selections">The recipes, and what their variables are to be.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it went.</returns>
    ValueTask<RecipeReply> SelectAsync(string executor, IReadOnlyList<RecipeSelection> selections, CancellationToken cancellationToken);

    /// <summary>Deletes recipes, or stops using them - S15F35.</summary>
    /// <param name="executor">What has them - <c>RESPEC</c>.</param>
    /// <param name="removal">Which of the two.</param>
    /// <param name="recipeIds">The recipes - <c>RCPID</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it went.</returns>
    ValueTask<RecipeReply> RemoveAsync(string executor, RecipeRemoval removal, IReadOnlyList<string> recipeIds, CancellationToken cancellationToken);
}

/// <summary>What a machine does with recipes too large for one message: S15F49 and F51.</summary>
/// <remarks>
/// <para>
/// Only the name goes in stream 15. The recipe itself is a data set and goes in stream 13, which
/// <c>Barbatos.SecsGem.DataSets</c> has, and whoever wants it reads it. <c>DSNAME</c> is the recipe's
/// <c>RCPSPEC</c>.
/// </para>
/// <para>
/// Moving one can take longer than the host waits for an answer. Say
/// <see cref="LargeRecipeAcknowledgement.WillBePerformed"/>, move it afterwards, and then say how it went with
/// <see cref="RecipePeer.SendVerificationAsync"/>.
/// </para>
/// </remarks>
public interface ILargeRecipeService
{
    /// <summary>Is told that the host has a recipe for the machine to read - S15F49.</summary>
    /// <param name="name">The name of the data set, which is the recipe's <c>RCPSPEC</c>.</param>
    /// <param name="mayOverwrite">Whether it may take the place of one the machine has - <c>RCPOWCODE</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the machine will read it.</returns>
    ValueTask<LargeRecipeAcknowledgement> OfferAsync(string name, bool mayOverwrite, CancellationToken cancellationToken);

    /// <summary>Is asked to send the host a recipe - S15F51.</summary>
    /// <param name="name">The name of the data set, which is the recipe's <c>RCPSPEC</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the machine will send it.</returns>
    ValueTask<LargeRecipeAcknowledgement> RequestAsync(string name, CancellationToken cancellationToken);
}
