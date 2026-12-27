// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Recipes;

/// <content>S15F3 to F26: the services of an end that has recipe namespaces.</content>
public sealed partial class RecipePeer
{
    /// <summary>Makes a namespace at the other end, or deletes one - S15F3, answered by S15F4.</summary>
    /// <param name="recipeNamespace">Which - <c>RMNSSPEC</c>.</param>
    /// <param name="command">What to do.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it went.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="recipeNamespace"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<RecipeReply> ChangeNamespaceAsync(
        string recipeNamespace,
        RecipeNamespaceCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);

        return AskForReplyAsync(
            3,
            "RecipeNamespaceActionRequest",
            SecsItem.L(RecipeCodec.Text(recipeNamespace, "RMNSSPEC"), SecsItem.U1((byte)command).Named("RMNSCMD")),
            cancellationToken);
    }

    /// <summary>Gives a namespace another name - S15F5, answered by S15F6.</summary>
    /// <param name="recipeNamespace">Which - <c>RMNSSPEC</c>.</param>
    /// <param name="newName">What it is to be called - <c>RMNEWNS</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it went.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<RecipeReply> RenameNamespaceAsync(
        string recipeNamespace,
        string newName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(newName);

        return AskForReplyAsync(
            5,
            "RecipeNamespaceRenameRequest",
            SecsItem.L(RecipeCodec.Text(recipeNamespace, "RMNSSPEC"), RecipeCodec.Text(newName, "RMNEWNS")),
            cancellationToken);
    }

    /// <summary>Asks how much room there is - S15F7, answered by S15F8.</summary>
    /// <param name="objectSpecification">Where - <c>OBJSPEC</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The number of bytes.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="objectSpecification"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<RecipeSpace> GetSpaceAsync(string objectSpecification, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(objectSpecification);

        using var reply = await AskAsync(7, "RecipeSpaceRequest", RecipeCodec.Text(objectSpecification, "OBJSPEC"), cancellationToken).ConfigureAwait(false);

        var fields = new RecipeFields(reply.Item, 2);
        var space = new RecipeSpace { Bytes = fields.Size(0, "RMSPACE"), Reply = fields.Reply(1) };

        RequireRead(fields, 8);

        return space;
    }

    /// <summary>Asks whether a recipe is there, and whether it can be changed - S15F9, answered by S15F10.</summary>
    /// <param name="recipe">Which - <c>RCPSPEC</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The status and the version.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="recipe"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<RecipeStatusResult> GetStatusAsync(string recipe, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipe);

        using var reply = await AskAsync(9, "RecipeStatusRequest", RecipeCodec.Text(recipe, "RCPSPEC"), cancellationToken).ConfigureAwait(false);

        var fields = new RecipeFields(reply.Item, 3);

        // Read only where there is one: an end that refused has no status to give.
        var isGiven = reply.Item is { IsList: true, Count: 3 } body && body[0] is not { IsList: false, Count: 0 };

        var result = new RecipeStatusResult
        {
            Status = isGiven ? (RecipeStatus)fields.Code(0, "RCPSTAT") : null,
            Version = fields.Text(1, "RCPVERS"),
            Reply = fields.Reply(2),
        };

        RequireRead(fields, 10);

        return result.Status is not null || !result.Reply.IsSuccessful ? result : throw Unreadable(10, "RCPSTAT");
    }

    /// <summary>Asks which version of a recipe to use - S15F11, answered by S15F12.</summary>
    /// <param name="recipeNamespace">Where - <c>RMNSSPEC</c>.</param>
    /// <param name="recipeClass">The class of the recipe - <c>RCPCLASS</c>.</param>
    /// <param name="name">Its name - <c>RCPNAME</c>.</param>
    /// <param name="agent">Who wants to know - <c>AGENT</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The version, and the agent it is for.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<RecipeVersionResult> GetVersionAsync(
        string recipeNamespace,
        string recipeClass,
        string name,
        string agent = "",
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeClass);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(agent);

        using var reply = await AskAsync(
            11,
            "RecipeVersionRequest",
            SecsItem.L(
                RecipeCodec.Text(recipeNamespace, "RMNSSPEC"),
                RecipeCodec.Text(recipeClass, "RCPCLASS"),
                RecipeCodec.Text(name, "RCPNAME"),
                RecipeCodec.Text(agent, "AGENT")),
            cancellationToken).ConfigureAwait(false);

        var fields = new RecipeFields(reply.Item, 3);
        var result = new RecipeVersionResult { Agent = fields.Text(0, "AGENT"), Version = fields.Text(1, "RCPVERS"), Reply = fields.Reply(2) };

        RequireRead(fields, 12);

        return result;
    }

    /// <summary>Makes a recipe at the other end, or changes one - S15F13, answered by S15F14.</summary>
    /// <param name="recipe">The recipe.</param>
    /// <param name="isUpdate">Whether there is one already, and it is to be changed - <c>RCPUPDT</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it went.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="recipe"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<RecipeReply> SaveAsync(Recipe recipe, bool isUpdate, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipe);

        return AskForReplyAsync(13, "RecipeCreateRequest", Write(recipe, isUpdate, "RCPUPDT"), cancellationToken);
    }

    /// <summary>Stores parts of a recipe at the other end - S15F15, answered by S15F16.</summary>
    /// <param name="recipe">Which - <c>RCPSPEC</c>.</param>
    /// <param name="sections">Which parts - <c>RCPSECCODE</c>.</param>
    /// <param name="contents">The parts.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it went, and which parts the answer is about.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="recipe"/> or <paramref name="contents"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="contents"/> does not have the parts that <paramref name="sections"/> names, or has others.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<RecipeStoreResult> StoreAsync(
        string recipe,
        RecipeSectionCode sections,
        RecipeContents contents,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(contents);

        if (contents.FindMismatch(sections) is not null)
        {
            throw new ArgumentException($"These are not the parts that {sections} names.", nameof(contents));
        }

        using var reply = await AskAsync(
            15,
            "RecipeStoreRequest",
            SecsItem.L(RecipeCodec.DataId(), RecipeCodec.Text(recipe, "RCPSPEC"), Write(sections), RecipeCodec.Contents(contents)),
            cancellationToken).ConfigureAwait(false);

        var fields = new RecipeFields(reply.Item, 2);
        var isGiven = reply.Item is { IsList: true, Count: 2 } body && body[0] is not { IsList: false, Count: 0 };

        var result = new RecipeStoreResult
        {
            Sections = isGiven ? (RecipeSectionCode)fields.Code(0, "RCPSECCODE") : null,
            Reply = fields.Reply(1),
        };

        RequireRead(fields, 16);

        return result;
    }

    /// <summary>Asks for parts of a recipe - S15F17, answered by S15F18.</summary>
    /// <param name="recipe">Which - <c>RCPSPEC</c>.</param>
    /// <param name="sections">Which parts - <c>RCPSECCODE</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The parts that came, which can be fewer than were asked for.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="recipe"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<RecipeRetrieval> RetrieveAsync(string recipe, RecipeSectionCode sections, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipe);

        using var reply = await AskAsync(
            17,
            "RecipeRetrieveRequest",
            SecsItem.L(RecipeCodec.Text(recipe, "RCPSPEC"), Write(sections)),
            cancellationToken).ConfigureAwait(false);

        var fields = new RecipeFields(reply.Item, 2);
        var contents = fields.Read(0, "RCPSECNM", item => RecipeCodec.ReadContents(item, sections));
        var answer = fields.Reply(1);

        RequireRead(fields, 18);

        // A refusal has the list and nothing in it, and an empty body beside a refusal is not a recipe's.
        var isEmpty = contents is { Generic: null, AgentSpecific: null, Body: null or { Length: 0 } };

        return new RecipeRetrieval { Contents = !answer.IsSuccessful && isEmpty ? null : contents, Reply = answer };
    }

    /// <summary>Gives a recipe another identifier, or copies it under one - S15F19, answered by S15F20.</summary>
    /// <param name="recipe">Which - <c>RCPSPEC</c>.</param>
    /// <param name="newId">The identifier - <c>RCPNEWID</c>.</param>
    /// <param name="isCopy">Whether the old one stays - <c>RCPRENAME</c>, which is <c>FALSE</c> for a copy.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it went.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="recipe"/> or <paramref name="newId"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<RecipeReply> RenameAsync(string recipe, string newId, bool isCopy, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(newId);

        return AskForReplyAsync(
            19,
            "RecipeRenameRequest",
            SecsItem.L(RecipeCodec.Text(recipe, "RCPSPEC"), SecsItem.Boolean(!isCopy).Named("RCPRENAME"), RecipeCodec.Text(newId, "RCPNEWID")),
            cancellationToken);
    }

    /// <summary>Has something done with recipes - S15F21, answered by S15F22.</summary>
    /// <param name="action">What, and with which.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it went. <see cref="Notified"/> says the rest when it takes longer.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="action"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read, or is about something else.</exception>
    public async ValueTask<RecipeActionResult> ActAsync(RecipeAction action, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);

        using var reply = await AskAsync(
            21,
            "RecipeActionRequest",
            SecsItem.L(
                RecipeCodec.DataId(),
                SecsItem.U1((byte)action.Command).Named("RCPCMD"),
                RecipeCodec.Text(action.Namespace, "RMNSSPEC"),
                RecipeCodec.Number(action.OperationId, "OPID"),
                RecipeCodec.Text(action.Agent, "AGENT"),
                RecipeCodec.Texts(action.RecipeIds, "RCPID")),
            cancellationToken).ConfigureAwait(false);

        var fields = new RecipeFields(reply.Item, 4);
        var answer = fields.Reply(3);

        RequireRead(fields, 22);

        var command = fields.Code(2, "RCPCMD");
        var result = new RecipeActionResult { Agent = fields.Text(0, "AGENT"), LinkId = ReadLink(reply.Item!, 1, answer, fields), Reply = answer };

        RequireRead(fields, 22);

        return command == (byte)action.Command
            ? result
            : throw new SecsException($"S15F22 is about command {command}, and the request was {(byte)action.Command}.");
    }

    /// <summary>Asks what recipes consist of - S15F23, answered by S15F24.</summary>
    /// <param name="objectSpecification">Where they are - <c>OBJSPEC</c>.</param>
    /// <param name="recipeIds">Which - <c>RCPID</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The parts of each.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">
    /// The reply could not be read, or is about another number of recipes. Each recipe is told by its place and by
    /// nothing else, so a list of another length says nothing about any of them.
    /// </exception>
    public async ValueTask<RecipeDescriptions> DescribeAsync(
        string objectSpecification,
        IReadOnlyList<string> recipeIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(objectSpecification);
        ArgumentNullException.ThrowIfNull(recipeIds);

        using var reply = await AskAsync(
            23,
            "RecipeDescriptorRequest",
            SecsItem.L(RecipeCodec.DataId(), RecipeCodec.Text(objectSpecification, "OBJSPEC"), RecipeCodec.Texts(recipeIds, "RCPID")),
            cancellationToken).ConfigureAwait(false);

        var fields = new RecipeFields(reply.Item, 2);
        var recipes = fields.List(0, "RCPDESCNM", RecipeCodec.ReadDescriptors);
        var answer = fields.Reply(1);

        RequireRead(fields, 24);

        return recipes.Count == recipeIds.Count || (recipes.Count == 0 && !answer.IsSuccessful)
            ? new RecipeDescriptions { Recipes = recipes, Reply = answer }
            : throw new SecsException($"S15F24 describes {recipes.Count} recipe(s), and the question was about {recipeIds.Count}.");
    }

    /// <summary>Changes the variables that a namespace's recipes have for an agent - S15F25, answered by S15F26.</summary>
    /// <param name="recipeNamespace">Which namespace - <c>RMNSSPEC</c>.</param>
    /// <param name="agent">Which agent - <c>AGENT</c>.</param>
    /// <param name="parameters">The variables, each with its <see cref="RecipeParameter.Rule"/>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it went.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<RecipeReply> UpdateParametersAsync(
        string recipeNamespace,
        string agent,
        IReadOnlyList<RecipeParameter> parameters,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(agent);
        ArgumentNullException.ThrowIfNull(parameters);

        return AskForReplyAsync(
            25,
            "RecipeParameterUpdateRequest",
            SecsItem.L(
                RecipeCodec.DataId(),
                RecipeCodec.Text(recipeNamespace, "RMNSSPEC"),
                RecipeCodec.Text(agent, "AGENT"),
                RecipeCodec.Rules(parameters)),
            cancellationToken);
    }

    // ------------------------------------------------------------------ answering

    private ValueTask<SecsItem> AnswerNamespaceAsync(
        IRecipeNamespaceService service,
        byte function,
        SecsItem? body,
        CancellationToken token)
    {
        return function switch
        {
            3 => ChangeNamespace(),
            5 => RenameNamespace(),
            7 => GetSpace(),
            9 => GetStatus(),
            11 => GetVersion(),
            13 => Save(),
            15 => Store(),
            17 => Retrieve(),
            19 => Rename(),
            21 => Act(),
            23 => Describe(),
            _ => UpdateParameters(),
        };

        ValueTask<SecsItem> ChangeNamespace()
        {
            var fields = new RecipeFields(body, 2);
            var (where, command) = (fields.Text(0, "RMNSSPEC"), fields.Command<RecipeNamespaceCommand>(1, "RMNSCMD"));

            return Reply(fields, () => service.ChangeNamespaceAsync(where, command, token));
        }

        ValueTask<SecsItem> RenameNamespace()
        {
            var fields = new RecipeFields(body, 2);
            var (where, name) = (fields.Text(0, "RMNSSPEC"), fields.Text(1, "RMNEWNS"));

            return Reply(fields, () => service.RenameNamespaceAsync(where, name, token));
        }

        ValueTask<SecsItem> GetSpace()
        {
            var fields = RecipeFields.OfText(body, "OBJSPEC", out var where);

            return AnswerAsync(
                fields,
                () => service.GetSpaceAsync(where, token),
                static reply => new RecipeSpace { Reply = reply },
                static space => SecsItem.L(RecipeCodec.Size(space.Bytes, "RMSPACE"), RecipeCodec.Reply(space.Reply)),
                token);
        }

        ValueTask<SecsItem> GetStatus()
        {
            var fields = RecipeFields.OfText(body, "RCPSPEC", out var recipe);

            return AnswerAsync(
                fields,
                () => service.GetStatusAsync(recipe, token),
                static reply => new RecipeStatusResult { Reply = reply },
                static result => SecsItem.L(
                    (result.Status is { } status ? SecsItem.U1((byte)status) : SecsItem.U1()).Named("RCPSTAT"),
                    RecipeCodec.Text(result.Version, "RCPVERS"),
                    RecipeCodec.Reply(result.Reply)),
                token);
        }

        ValueTask<SecsItem> GetVersion()
        {
            var fields = new RecipeFields(body, 4);
            var (where, recipeClass) = (fields.Text(0, "RMNSSPEC"), fields.Text(1, "RCPCLASS"));
            var (name, agent) = (fields.Text(2, "RCPNAME"), fields.Text(3, "AGENT"));

            return AnswerAsync(
                fields,
                () => service.GetVersionAsync(where, recipeClass, name, agent, token),
                reply => new RecipeVersionResult { Agent = agent, Reply = reply },
                static result => SecsItem.L(
                    RecipeCodec.Text(result.Agent, "AGENT"),
                    RecipeCodec.Text(result.Version, "RCPVERS"),
                    RecipeCodec.Reply(result.Reply)),
                token);
        }

        ValueTask<SecsItem> Save()
        {
            var fields = new RecipeFields(body, 5);
            var (recipe, isUpdate) = Read(fields, "RCPUPDT");

            return Reply(fields, () => service.SaveAsync(recipe, isUpdate, token));
        }

        ValueTask<SecsItem> Store()
        {
            var fields = new RecipeFields(body, 4);
            var (recipe, sections) = (fields.Text(1, "RCPSPEC"), fields.Command<RecipeSectionCode>(2, "RCPSECCODE"));
            var contents = fields.Read(3, "RCPSECNM", item => RecipeCodec.ReadContents(item, sections)) ?? new RecipeContents();

            if (contents.FindMismatch(sections) is { } item)
            {
                fields.Refuse(item);
            }

            return AnswerAsync(
                fields,
                () => service.StoreAsync(recipe, sections, contents, token),
                reply => new RecipeStoreResult { Sections = sections == 0 ? null : sections, Reply = reply },
                static result => SecsItem.L(
                    result.Sections is { } done ? Write(done) : SecsItem.B().Named("RCPSECCODE"),
                    RecipeCodec.Reply(result.Reply)),
                token);
        }

        ValueTask<SecsItem> Retrieve()
        {
            var fields = new RecipeFields(body, 2);
            var (recipe, sections) = (fields.Text(0, "RCPSPEC"), fields.Command<RecipeSectionCode>(1, "RCPSECCODE"));

            return AnswerAsync(
                fields,
                () => service.RetrieveAsync(recipe, sections, token),
                static reply => new RecipeRetrieval { Reply = reply },
                static result => SecsItem.L(RecipeCodec.Contents(result.Contents), RecipeCodec.Reply(result.Reply)),
                token);
        }

        ValueTask<SecsItem> Rename()
        {
            var fields = new RecipeFields(body, 3);
            var (recipe, isRename, newId) = (fields.Text(0, "RCPSPEC"), fields.Flag(1, "RCPRENAME"), fields.Text(2, "RCPNEWID"));

            return Reply(fields, () => service.RenameAsync(recipe, newId, !isRename, token));
        }

        ValueTask<SecsItem> Act()
        {
            var fields = new RecipeFields(body, 6);

            var action = new RecipeAction
            {
                Command = fields.Command<RecipeCommand>(1, "RCPCMD"),
                Namespace = fields.Text(2, "RMNSSPEC"),
                OperationId = fields.Identifier(3, "OPID"),
                Agent = fields.Text(4, "AGENT"),
                RecipeIds = fields.Texts(5, "RCPID"),
            };

            return AnswerAsync(
                fields,
                () => service.ActAsync(action, token),
                reply => new RecipeActionResult { Agent = action.Agent, Reply = reply },
                result => SecsItem.L(
                    RecipeCodec.Text(result.Agent, "AGENT"),
                    RecipeCodec.Number(result.LinkId, "LINKID"),

                    // What was asked, a command there is no name for included.
                    (body is { IsList: true, Count: 6 } && RecipeCodec.ReadCode(body[1]) is { } asked ? SecsItem.U1(asked) : SecsItem.U1()).Named("RCPCMD"),
                    RecipeCodec.Reply(result.Reply)),
                token);
        }

        ValueTask<SecsItem> Describe()
        {
            var fields = new RecipeFields(body, 3);
            var (where, ids) = (fields.Text(1, "OBJSPEC"), fields.Texts(2, "RCPID"));

            return AnswerAsync(
                fields,
                () => service.DescribeAsync(where, ids, token),
                static reply => new RecipeDescriptions { Reply = reply },
                static result => SecsItem.L(RecipeCodec.Descriptors(result.Recipes), RecipeCodec.Reply(result.Reply)),
                token);
        }

        ValueTask<SecsItem> UpdateParameters()
        {
            var fields = new RecipeFields(body, 4);
            var (where, agent) = (fields.Text(1, "RMNSSPEC"), fields.Text(2, "AGENT"));
            var parameters = fields.List(3, "RCPPARNM", static item => RecipeCodec.ReadParameter(item, 3));

            return Reply(fields, () => service.UpdateParametersAsync(where, agent, parameters, token));
        }

        ValueTask<SecsItem> Reply(RecipeFields fields, Func<ValueTask<RecipeReply>> ask)
            => AnswerAsync(fields, ask, static reply => reply, RecipeCodec.Reply, token);
    }

    private static SecsItem Write(RecipeSectionCode sections) => SecsItem.B((byte)sections).Named("RCPSECCODE");

    /// <summary>Writes S15F13 and S15F27, which are the same but for what the flag means.</summary>
    private static SecsItem Write(Recipe recipe, bool flag, string name)
        => SecsItem.L(
            RecipeCodec.DataId(),
            SecsItem.Boolean(flag).Named(name),
            RecipeCodec.Text(recipe.Specification, "RCPSPEC"),
            RecipeCodec.Attributes(recipe.Attributes),
            RecipeCodec.Body(recipe.Body));

    /// <summary>Reads what <see cref="Write(Recipe, bool, string)"/> writes.</summary>
    private static (Recipe Recipe, bool Flag) Read(RecipeFields fields, string name)
    {
        var flag = fields.Flag(1, name);

        return (new Recipe { Specification = fields.Text(2, "RCPSPEC"), Attributes = fields.Attributes(3), Body = fields.Body(4) }, flag);
    }
}
