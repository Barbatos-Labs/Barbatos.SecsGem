// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.Recipes;

/// <summary>How a service of stream 15 went, and what was wrong - <c>RMACK</c> and the errors.</summary>
public sealed class RecipeReply
{
    /// <summary>Gets the reply of a service that was done.</summary>
    public static RecipeReply Successful { get; } = new() { Acknowledgement = RecipeAcknowledgement.Successful };

    /// <summary>How it went - <c>RMACK</c>.</summary>
    public required RecipeAcknowledgement Acknowledgement { get; init; }

    /// <summary>What was wrong - <c>ERRCODE</c> and <c>ERRTEXT</c>. See <see cref="ServiceErrorCodes"/>.</summary>
    public IReadOnlyList<ServiceError> Errors { get; init; } = [];

    /// <summary>Gets a value indicating whether it was done, all of it, and now.</summary>
    public bool IsSuccessful => Acknowledgement is RecipeAcknowledgement.Successful;

    /// <summary>Says that it was not done.</summary>
    /// <param name="errors">Why.</param>
    /// <returns>The reply.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="errors"/> is <see langword="null"/>.</exception>
    public static RecipeReply Refused(params ServiceError[] errors)
    {
        ArgumentNullException.ThrowIfNull(errors);

        return new RecipeReply { Acknowledgement = RecipeAcknowledgement.CannotPerform, Errors = errors };
    }

    /// <summary>Returns the code and the errors.</summary>
    /// <returns>For example <c>CannotPerform: 3 no such recipe</c>.</returns>
    public override string ToString()
        => Errors.Count == 0 ? Acknowledgement.ToString() : $"{Acknowledgement}: {string.Join("; ", Errors)}";
}

/// <summary>How much room there is - S15F8.</summary>
public sealed class RecipeSpace
{
    /// <summary>How many bytes there is room for - <c>RMSPACE</c>. <see langword="null"/> when none was given.</summary>
    public ulong? Bytes { get; init; }

    /// <summary>How the question went.</summary>
    public required RecipeReply Reply { get; init; }
}

/// <summary>Whether a recipe is there - S15F10.</summary>
public sealed class RecipeStatusResult
{
    /// <summary>Whether it is there, and whether it can be changed. <see langword="null"/> when nobody said.</summary>
    public RecipeStatus? Status { get; init; }

    /// <summary>Its version - <c>RCPVERS</c>.</summary>
    public string Version { get; init; } = string.Empty;

    /// <summary>How the question went.</summary>
    public required RecipeReply Reply { get; init; }
}

/// <summary>Which version of a recipe there is - S15F12.</summary>
public sealed class RecipeVersionResult
{
    /// <summary>The agent the answer is for - <c>AGENT</c>.</summary>
    public string Agent { get; init; } = string.Empty;

    /// <summary>The version - <c>RCPVERS</c>.</summary>
    public string Version { get; init; } = string.Empty;

    /// <summary>How the question went.</summary>
    public required RecipeReply Reply { get; init; }
}

/// <summary>What was stored of a managed recipe - S15F16.</summary>
public sealed class RecipeStoreResult
{
    /// <summary>Which parts the answer is about - <c>RCPSECCODE</c>. <see langword="null"/> when nobody said.</summary>
    public RecipeSectionCode? Sections { get; init; }

    /// <summary>How it went.</summary>
    public required RecipeReply Reply { get; init; }
}

/// <summary>A managed recipe that was asked for - S15F18.</summary>
public sealed class RecipeRetrieval
{
    /// <summary>The parts that came. <see langword="null"/> when none did.</summary>
    public RecipeContents? Contents { get; init; }

    /// <summary>How the question went.</summary>
    public required RecipeReply Reply { get; init; }
}

/// <summary>Something to be done with managed recipes - S15F21.</summary>
public sealed class RecipeAction
{
    /// <summary>What - <c>RCPCMD</c>.</summary>
    public required RecipeCommand Command { get; init; }

    /// <summary>The namespace the recipes are in - <c>RMNSSPEC</c>.</summary>
    public required string Namespace { get; init; }

    /// <summary>The number that says which request a later message belongs to - <c>OPID</c>.</summary>
    public uint OperationId { get; init; }

    /// <summary>Who it is to be done for - <c>AGENT</c>.</summary>
    public string Agent { get; init; } = string.Empty;

    /// <summary>The recipes - <c>RCPID</c>.</summary>
    public required IReadOnlyList<string> RecipeIds { get; init; }
}

/// <summary>What came of an action - S15F22.</summary>
public sealed class RecipeActionResult
{
    /// <summary>Who it was done for - <c>AGENT</c>.</summary>
    public string Agent { get; init; } = string.Empty;

    /// <summary>The request that later messages will belong to - <c>LINKID</c>. Nought when none will come.</summary>
    public uint LinkId { get; init; }

    /// <summary>How it went.</summary>
    public required RecipeReply Reply { get; init; }
}

/// <summary>One part of a managed recipe, described and not sent.</summary>
public sealed class RecipeDescriptor
{
    /// <summary>What the part is - <c>RCPDESCNM</c>.</summary>
    /// <remarks>One of the two sources gives <c>GenDesc</c>, <c>BodyDesc</c> and <c>ASDesc</c>. The other gives no names.</remarks>
    public required string Name { get; init; }

    /// <summary>When it was changed last - <c>RCPDESCTIME</c>, as it came: <c>YYYYMMDDhhmmsscc</c>.</summary>
    public string Time { get; init; } = string.Empty;

    /// <summary>How many bytes it has - <c>RCPDESCLTH</c>. <see langword="null"/> when nobody said.</summary>
    public ulong? Length { get; init; }
}

/// <summary>What some managed recipes consist of - S15F24.</summary>
public sealed class RecipeDescriptions
{
    /// <summary>The parts of each recipe, in the order the recipes were asked for.</summary>
    public IReadOnlyList<IReadOnlyList<RecipeDescriptor>> Recipes { get; init; } = [];

    /// <summary>How the question went.</summary>
    public required RecipeReply Reply { get; init; }
}

/// <summary>What a machine made of a recipe it was sent - S15F28.</summary>
public sealed class RecipeDownloadResult
{
    /// <summary>What the machine calls it - <c>RCPID</c>.</summary>
    public string RecipeId { get; init; } = string.Empty;

    /// <summary>What the machine says about it.</summary>
    public IReadOnlyList<RecipeAttribute> Attributes { get; init; } = [];

    /// <summary>How it went.</summary>
    public required RecipeReply Reply { get; init; }
}

/// <summary>A request that a machine check recipes it has - S15F29.</summary>
public sealed class RecipeVerifyRequest
{
    /// <summary>The number that says which request a later message belongs to - <c>OPID</c>.</summary>
    public uint OperationId { get; init; }

    /// <summary>What is to check them - <c>RESPEC</c>, the recipe executor.</summary>
    public string Executor { get; init; } = string.Empty;

    /// <summary>The recipes - <c>RCPID</c>.</summary>
    public required IReadOnlyList<string> RecipeIds { get; init; }
}

/// <summary>What a machine found when it checked a recipe - S15F30.</summary>
/// <remarks>
/// The request can name several recipes and this answers for one. A machine that takes several says the rest in
/// S6F25, with <see cref="LinkId"/> to tell which request they belong to.
/// </remarks>
public sealed class RecipeVerification
{
    /// <summary>The request that later messages will belong to - <c>LINKID</c>. Nought when none will come.</summary>
    public uint LinkId { get; init; }

    /// <summary>Which recipe - <c>RCPID</c>.</summary>
    public string RecipeId { get; init; } = string.Empty;

    /// <summary>What the machine says about it.</summary>
    public IReadOnlyList<RecipeAttribute> Attributes { get; init; } = [];

    /// <summary>How it went, and what is wrong with the recipe.</summary>
    public required RecipeReply Reply { get; init; }
}

/// <summary>A recipe that a machine was asked for - S15F32.</summary>
public sealed class RecipeUploadResult
{
    /// <summary>The recipe. <see langword="null"/> when it was refused.</summary>
    public Recipe? Recipe { get; init; }

    /// <summary>How the question went.</summary>
    public required RecipeReply Reply { get; init; }
}

/// <summary>Something that has happened to a recipe - S6F25.</summary>
/// <remarks>
/// It says that something asked for earlier is done, or that something changed that nobody asked for. A request
/// that goes in steps has one of these for each.
/// </remarks>
public sealed class RecipeNotification
{
    /// <summary>This end's own number for what was done - <c>OPID</c>.</summary>
    public uint OperationId { get; init; }

    /// <summary>The <c>OPID</c> of the request this belongs to - <c>LINKID</c>. Nought in the last message of a request.</summary>
    public uint LinkId { get; init; }

    /// <summary>Which recipe - <c>RCPSPEC</c>.</summary>
    public required string Specification { get; init; }

    /// <summary>What has happened - <c>RMCHGSTAT</c>.</summary>
    public required RecipeChange Change { get; init; }

    /// <summary>What is said about it.</summary>
    public IReadOnlyList<RecipeAttribute> Attributes { get; init; } = [];

    /// <summary>How it went.</summary>
    public RecipeReply Reply { get; init; } = RecipeReply.Successful;
}

/// <summary>Says what has happened to a recipe at the other end.</summary>
/// <param name="notification">What.</param>
public sealed class RecipeNotifiedEventArgs(RecipeNotification notification) : EventArgs
{
    /// <summary>Gets what has happened.</summary>
    public RecipeNotification Notification { get; } = notification ?? throw new ArgumentNullException(nameof(notification));
}

/// <summary>Says what a machine found in a recipe it fetched - S15F53.</summary>
/// <param name="specification">What the host called it.</param>
/// <param name="recipeId">What the machine calls it.</param>
/// <param name="reply">What was wrong with it, if anything.</param>
public sealed class RecipeVerifiedEventArgs(string specification, string recipeId, RecipeReply reply) : EventArgs
{
    /// <summary>Gets what the host called it - <c>RCPSPEC</c>.</summary>
    public string Specification { get; } = specification ?? throw new ArgumentNullException(nameof(specification));

    /// <summary>Gets what the machine calls it - <c>RCPID</c>.</summary>
    public string RecipeId { get; } = recipeId ?? throw new ArgumentNullException(nameof(recipeId));

    /// <summary>Gets how it went, and what is wrong with the recipe.</summary>
    public RecipeReply Reply { get; } = reply ?? throw new ArgumentNullException(nameof(reply));
}
