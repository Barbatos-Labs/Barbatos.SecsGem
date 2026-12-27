// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Recipes;

/// <content>S15F27 to F36 and F49 to F54: what a host has a machine do with recipes.</content>
public sealed partial class RecipePeer
{
    /// <summary>Sends a machine a recipe - S15F27, answered by S15F28. For a host.</summary>
    /// <param name="recipe">The recipe.</param>
    /// <param name="mayOverwrite">Whether it may take the place of one with the same identifier - <c>RCPOWCODE</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What the machine calls it, and whether it was taken.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="recipe"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<RecipeDownloadResult> DownloadAsync(Recipe recipe, bool mayOverwrite, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipe);

        using var reply = await AskAsync(27, "RecipeDownloadRequest", Write(recipe, mayOverwrite, "RCPOWCODE"), cancellationToken).ConfigureAwait(false);

        var fields = new RecipeFields(reply.Item, 3);
        var result = new RecipeDownloadResult { RecipeId = fields.Text(0, "RCPID"), Attributes = fields.Attributes(1), Reply = fields.Reply(2) };

        RequireRead(fields, 28);

        return result;
    }

    /// <summary>Has a machine check recipes it has - S15F29, answered by S15F30. For a host.</summary>
    /// <param name="request">Which.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What was found. <see cref="Notified"/> says the rest when it takes longer.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="request"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read, or is about another request or a recipe that was not in it.</exception>
    public async ValueTask<RecipeVerification> VerifyAsync(RecipeVerifyRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        using var reply = await AskAsync(
            29,
            "RecipeVerifyRequest",
            SecsItem.L(
                RecipeCodec.DataId(),
                RecipeCodec.Number(request.OperationId, "OPID"),
                RecipeCodec.Text(request.Executor, "RESPEC"),
                RecipeCodec.Texts(request.RecipeIds, "RCPID")),
            cancellationToken).ConfigureAwait(false);

        var fields = new RecipeFields(reply.Item, 5);
        var answer = fields.Reply(4);

        RequireRead(fields, 30);

        var operation = fields.Identifier(0, "OPID");

        var result = new RecipeVerification
        {
            LinkId = ReadLink(reply.Item!, 1, answer, fields),
            RecipeId = fields.Text(2, "RCPID"),
            Attributes = fields.Attributes(3),
            Reply = answer,
        };

        RequireRead(fields, 30);

        if (operation != request.OperationId)
        {
            throw new SecsException($"S15F30 is about operation {operation}, and the request was {request.OperationId}.");
        }

        // An answer about none of them: a machine that refused, or that will say so later.
        return result.RecipeId.Length == 0 || request.RecipeIds.Any(id => id.TrimEnd() == result.RecipeId.TrimEnd())
            ? result
            : throw new SecsException($"S15F30 is about '{result.RecipeId}', which the request did not name.");
    }

    /// <summary>Asks a machine for a recipe - S15F31, answered by S15F32. For a host.</summary>
    /// <param name="recipe">Which - <c>RCPSPEC</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The recipe.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="recipe"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read, or is about another recipe.</exception>
    public async ValueTask<RecipeUploadResult> UploadAsync(string recipe, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipe);

        using var reply = await AskAsync(31, "RecipeUploadRequest", RecipeCodec.Text(recipe, "RCPSPEC"), cancellationToken).ConfigureAwait(false);

        var fields = new RecipeFields(reply.Item, 4);
        var read = new Recipe { Specification = fields.Text(0, "RCPSPEC"), Attributes = fields.Attributes(1), Body = fields.Body(2) };
        var answer = fields.Reply(3);

        RequireRead(fields, 32);
        RequireSame(recipe, read.Specification, answer, 32);

        // One that was done with errors has a recipe, and one that was not done has an empty body in its place.
        var isGiven = answer.Acknowledgement is RecipeAcknowledgement.Successful or RecipeAcknowledgement.PerformedWithErrors;

        return new RecipeUploadResult { Recipe = isGiven ? read : null, Reply = answer };
    }

    /// <summary>Has a machine use recipes it has - S15F33, answered by S15F34. For a host.</summary>
    /// <param name="executor">What is to use them - <c>RESPEC</c>.</param>
    /// <param name="selections">The recipes, and what their variables are to be.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it went.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<RecipeReply> SelectAsync(
        string executor,
        IReadOnlyList<RecipeSelection> selections,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(executor);
        ArgumentNullException.ThrowIfNull(selections);

        return AskForReplyAsync(
            33,
            "RecipeSelectRequest",
            SecsItem.L(RecipeCodec.DataId(), RecipeCodec.Text(executor, "RESPEC"), RecipeCodec.Selections(selections)),
            cancellationToken);
    }

    /// <summary>Has a machine delete recipes, or stop using them - S15F35, answered by S15F36. For a host.</summary>
    /// <param name="executor">What has them - <c>RESPEC</c>.</param>
    /// <param name="removal">Which of the two.</param>
    /// <param name="recipeIds">The recipes - <c>RCPID</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it went.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="executor"/> or <paramref name="recipeIds"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<RecipeReply> RemoveAsync(
        string executor,
        RecipeRemoval removal,
        IReadOnlyList<string> recipeIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(executor);
        ArgumentNullException.ThrowIfNull(recipeIds);

        return AskForReplyAsync(
            35,
            "RecipeDeleteRequest",
            SecsItem.L(
                RecipeCodec.DataId(),
                RecipeCodec.Text(executor, "RESPEC"),
                SecsItem.U1((byte)removal).Named("RCPDEL"),
                RecipeCodec.Texts(recipeIds, "RCPID")),
            cancellationToken);
    }

    /// <summary>Tells a machine that there is a large recipe for it to read - S15F49, answered by S15F50. For a host.</summary>
    /// <param name="name">The name of the data set, which is the recipe's <c>RCPSPEC</c>. It has to be there by now.</param>
    /// <param name="mayOverwrite">Whether it may take the place of one the machine has - <c>RCPOWCODE</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the machine will read it. <see cref="Verified"/> says what came of it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<LargeRecipeAcknowledgement> OfferLargeAsync(string name, bool mayOverwrite, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(name);

        using var reply = await AskAsync(
            49,
            "LargeRecipeDownloadRequest",
            SecsItem.L(RecipeCodec.Text(name, "DSNAME"), SecsItem.Boolean(mayOverwrite).Named("RCPOWCODE")),
            cancellationToken).ConfigureAwait(false);

        return (LargeRecipeAcknowledgement)ReadCode(reply.Item, 50);
    }

    /// <summary>Asks a machine to send a large recipe - S15F51, answered by S15F52. For a host.</summary>
    /// <param name="name">The name of the data set, which is the recipe's <c>RCPSPEC</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the machine will send it. It offers the data set in stream 13, and the host reads it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<LargeRecipeAcknowledgement> RequestLargeAsync(string name, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(name);

        using var reply = await AskAsync(51, "LargeRecipeUploadRequest", RecipeCodec.Text(name, "DSNAME"), cancellationToken).ConfigureAwait(false);

        return (LargeRecipeAcknowledgement)ReadCode(reply.Item, 52);
    }

    /// <summary>Tells the host what was found in a recipe that was read - S15F53, answered by S15F54. For a machine.</summary>
    /// <param name="recipe">What the host called it - <c>RCPSPEC</c>.</param>
    /// <param name="recipeId">What the machine calls it - <c>RCPID</c>.</param>
    /// <param name="result">How it went, and what is wrong with the recipe.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once the host has answered. The answer says nothing.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public async ValueTask SendVerificationAsync(
        string recipe,
        string recipeId,
        RecipeReply result,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(recipeId);
        ArgumentNullException.ThrowIfNull(result);

        using var reply = await AskAsync(
            53,
            "RecipeVerificationSend",
            SecsItem.L(RecipeCodec.Text(recipe, "RCPSPEC"), RecipeCodec.Text(recipeId, "RCPID"), RecipeCodec.Reply(result)),
            cancellationToken).ConfigureAwait(false);
    }

    // ------------------------------------------------------------------ answering

    private ValueTask<SecsItem> AnswerExecutorAsync(
        IRecipeExecutor executor,
        byte function,
        SecsItem? body,
        CancellationToken token)
    {
        return function switch
        {
            27 => Download(),
            29 => Verify(),
            31 => Upload(),
            33 => Select(),
            35 => Remove(),
            49 => Offer(),
            _ => Request(),
        };

        ValueTask<SecsItem> Download()
        {
            var fields = new RecipeFields(body, 5);
            var (recipe, mayOverwrite) = Read(fields, "RCPOWCODE");

            return AnswerAsync(
                fields,
                () => executor.DownloadAsync(recipe, mayOverwrite, token),
                static reply => new RecipeDownloadResult { Reply = reply },
                static result => SecsItem.L(
                    RecipeCodec.Text(result.RecipeId, "RCPID"),
                    RecipeCodec.Attributes(result.Attributes),
                    RecipeCodec.Reply(result.Reply)),
                token);
        }

        ValueTask<SecsItem> Verify()
        {
            var fields = new RecipeFields(body, 4);

            var request = new RecipeVerifyRequest
            {
                OperationId = fields.Identifier(1, "OPID"),
                Executor = fields.Text(2, "RESPEC"),
                RecipeIds = fields.Texts(3, "RCPID"),
            };

            return AnswerAsync(
                fields,
                () => executor.VerifyAsync(request, token),
                static reply => new RecipeVerification { Reply = reply },
                result => SecsItem.L(
                    RecipeCodec.Number(request.OperationId, "OPID"),
                    RecipeCodec.Number(result.LinkId, "LINKID"),
                    RecipeCodec.Text(result.RecipeId, "RCPID"),
                    RecipeCodec.Attributes(result.Attributes),
                    RecipeCodec.Reply(result.Reply)),
                token);
        }

        ValueTask<SecsItem> Upload()
        {
            var fields = RecipeFields.OfText(body, "RCPSPEC", out var recipe);

            // Under the name it was asked for by, which is what the other end holds the answer against.
            return AnswerAsync(
                fields,
                () => executor.UploadAsync(recipe, token),
                static reply => new RecipeUploadResult { Reply = reply },
                result => SecsItem.L(
                    RecipeCodec.Text(recipe, "RCPSPEC"),
                    RecipeCodec.Attributes(result.Recipe?.Attributes ?? []),
                    RecipeCodec.Body(result.Recipe?.Body ?? RecipeBody.Empty),
                    RecipeCodec.Reply(result.Reply)),
                token);
        }

        ValueTask<SecsItem> Select()
        {
            var fields = new RecipeFields(body, 3);
            var (what, selections) = (fields.Text(1, "RESPEC"), fields.List(2, "RCPID", RecipeCodec.ReadSelection));

            return AnswerAsync(fields, () => executor.SelectAsync(what, selections, token), static reply => reply, RecipeCodec.Reply, token);
        }

        ValueTask<SecsItem> Remove()
        {
            var fields = new RecipeFields(body, 4);
            var (what, removal) = (fields.Text(1, "RESPEC"), fields.Command<RecipeRemoval>(2, "RCPDEL"));
            var ids = fields.Texts(3, "RCPID");

            return AnswerAsync(fields, () => executor.RemoveAsync(what, removal, ids, token), static reply => reply, RecipeCodec.Reply, token);
        }

        ValueTask<SecsItem> Offer()
        {
            var fields = new RecipeFields(body, 2);
            var (name, mayOverwrite) = (fields.Text(0, "DSNAME"), fields.Flag(1, "RCPOWCODE"));

            return AskLarge(fields, large => large.OfferAsync(name, mayOverwrite, token));
        }

        ValueTask<SecsItem> Request()
        {
            var fields = RecipeFields.OfText(body, "DSNAME", out var name);

            return AskLarge(fields, large => large.RequestAsync(name, token));
        }

        // ACKC15 has no list of errors beside it, so whatever is wrong is one code.
        ValueTask<SecsItem> AskLarge(RecipeFields fields, Func<ILargeRecipeService, ValueTask<LargeRecipeAcknowledgement>> ask)
            => AnswerAsync(
                fields,
                () => _large is null ? ValueTask.FromResult(LargeRecipeAcknowledgement.Unspecified) : ask(_large),
                static _ => LargeRecipeAcknowledgement.Unspecified,
                static code => SecsItem.B((byte)code).Named("ACKC15"),
                token);
    }
}
