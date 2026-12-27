// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.DataSets;
using Barbatos.SecsGem.Objects;
using Barbatos.SecsGem.Recipes;

namespace Barbatos.SecsGem.Samples;

/// <summary>
/// How the machine moves a recipe too large for one message: S15F49 and F51 give its name, and stream 13 moves
/// it.
/// </summary>
/// <remarks>
/// Compiled into the host sample as well, whose loopback needs a machine. The two peers come as functions,
/// because the recipe peer is made with this service and this service needs the peer.
/// </remarks>
internal sealed class LargeRecipes(
    IRecipeExecutor recipes,
    IDataSetStore dataSets,
    Func<DataSetPeer> dataSetPeer,
    Func<RecipePeer> recipePeer) : ILargeRecipeService
{
    /// <summary>What this machine wants of a recipe: that there is a step in it.</summary>
    /// <param name="recipe">The recipe to verify.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What is wrong with it.</returns>
    public static ValueTask<IReadOnlyList<ServiceError>> ChecksSteps(Recipe recipe, CancellationToken cancellationToken)
        => ValueTask.FromResult<IReadOnlyList<ServiceError>>(
            recipe.Body.GetText().StartsWith("STEP", StringComparison.Ordinal)
                ? []
                : [new ServiceError(ServiceErrorCodes.RecipeSpecificationError, $"Recipe {recipe.Id} has no step.")]);

    /// <inheritdoc/>
    /// <remarks>
    /// Answers first and reads afterwards: the host waits for this answer only as long as T3, and a large recipe
    /// can take longer.
    /// </remarks>
    public ValueTask<LargeRecipeAcknowledgement> OfferAsync(string name, bool mayOverwrite, CancellationToken cancellationToken)
    {
        _ = Task.Run(() => FetchAsync(name, mayOverwrite), CancellationToken.None);

        return ValueTask.FromResult(LargeRecipeAcknowledgement.WillBePerformed);
    }

    /// <inheritdoc/>
    public async ValueTask<LargeRecipeAcknowledgement> RequestAsync(string name, CancellationToken cancellationToken)
    {
        if ((await recipes.UploadAsync(name, cancellationToken)).Recipe is not { } recipe)
        {
            return LargeRecipeAcknowledgement.NotFound;
        }

        using var body = new MemoryStream();
        await recipe.Body.WriteToAsync(body, cancellationToken);
        body.Position = 0;

        // Now the host can read it.
        await dataSets.SaveAsync(
            new DataSet { Name = name, Content = await DataSetContent.ReadFromAsync(body, cancellationToken) },
            cancellationToken);

        return LargeRecipeAcknowledgement.Accepted;
    }

    private async Task FetchAsync(string name, bool mayOverwrite)
    {
        try
        {
            var received = await dataSetPeer().ReceiveAsync(name);
            var result = new RecipeDownloadResult
            {
                RecipeId = name,
                Reply = RecipeReply.Refused(new ServiceError(ServiceErrorCodes.FailedDueToErrors, $"The data set could not be read: {received.Acknowledgement}.")),
            };

            if (received.DataSet is { } dataSet)
            {
                using var body = new MemoryStream();
                await dataSet.Content.WriteToAsync(body);
                body.Position = 0;

                result = await recipes.DownloadAsync(
                    new Recipe { Specification = name, Body = await RecipeBody.ReadFromAsync(body) },
                    mayOverwrite,
                    CancellationToken.None);
            }

            await recipePeer().SendVerificationAsync(name, result.RecipeId, result.Reply);
        }
        catch (Exception exception)
        {
            // Nobody waits for this task, and a link that was lost on the way ends it.
            Console.WriteLine($"   [equipment] {name} did not come: {exception.Message}");
        }
    }
}
