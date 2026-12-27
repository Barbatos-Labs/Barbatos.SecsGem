// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Internal;
using Barbatos.SecsGem.Objects;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGem.Recipes;

/// <summary>Checks a recipe a machine has - S15F29.</summary>
/// <param name="recipe">The recipe.</param>
/// <param name="cancellationToken">Cancels the work.</param>
/// <returns>What is wrong with it. None when nothing is.</returns>
public delegate ValueTask<IReadOnlyList<ServiceError>> RecipeVerifier(Recipe recipe, CancellationToken cancellationToken);

/// <summary>Says whether a machine can use a recipe with these values for its variables - S15F33.</summary>
/// <param name="recipe">The recipe.</param>
/// <param name="parameters">What its variables are to be.</param>
/// <param name="cancellationToken">Cancels the work.</param>
/// <returns>Why it cannot. None when it can.</returns>
public delegate ValueTask<IReadOnlyList<ServiceError>> RecipeSelectionCheck(
    Recipe recipe,
    IReadOnlyList<RecipeParameter> parameters,
    CancellationToken cancellationToken);

/// <summary>The recipes a machine has, and which of them are selected: in memory, or in a directory.</summary>
/// <remarks>
/// <para>
/// <strong>In a directory each recipe is a file</strong>, on the disk before the host is told that it was taken.
/// It is written under a temporary name and renamed, so a file is a whole recipe or there is none. The name of
/// the file is a number: the recipe's own name came from the host and is kept inside, so it can never become part
/// of a path. Bodies stay on the disk until somebody asks. What is selected is there again after a restart too,
/// because the host was told that it is.
/// </para>
/// <para>
/// <strong>A recipe is told from the others by its <see cref="Recipe.Id"/>.</strong> Selecting and deleting name
/// nothing else, so there cannot be two with one identifier from different namespaces.
/// </para>
/// <para>
/// A recipe that is selected is not replaced and not deleted until it is deselected. Selecting adds to what is
/// selected: stream 15 has a message for deselecting.
/// </para>
/// <para>One store to a directory. Two would give two recipes one number.</para>
/// </remarks>
public sealed class RecipeStore : IRecipeExecutor, IDisposable
{
    /// <summary>The extension the file of a recipe has.</summary>
    public const string RecordExtension = ".recipe";

    /// <summary>The first field of a record, which says how to read the rest.</summary>
    /// <remarks>The records of before had no such field and were about something else. They are left alone.</remarks>
    private const string Layout = "recipe-2";

    private const string SelectionFile = "selected";

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly SortedDictionary<string, Held> _recipes = new(StringComparer.Ordinal);
    private readonly DurableRecordDirectory? _records;
    private readonly ILogger _logger;
    private List<RecipeSelection> _selected = [];
    private long _next;

    /// <summary>Makes a store that is in memory, and empty.</summary>
    public RecipeStore() => _logger = NullLogger.Instance;

    /// <summary>Opens a store over a directory and takes up what is in it.</summary>
    /// <param name="directory">Where the recipes are. It is created when it is not there.</param>
    /// <param name="logger">Diagnostics. <see langword="null"/> discards them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="directory"/> is <see langword="null"/>.</exception>
    /// <exception cref="IOException">The directory cannot be created or read.</exception>
    /// <remarks>A file this version cannot read is left where it is.</remarks>
    public RecipeStore(string directory, ILogger<RecipeStore>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(directory);

        _logger = logger ?? NullLogger<RecipeStore>.Instance;
        _records = new DurableRecordDirectory(directory, RecordExtension, _logger);

        foreach (var (sequence, path) in _records.Records())
        {
            _next = sequence + 1;

            if (Read(sequence, path) is not { } held)
            {
                _logger.LogWarning("The file {Path} is not a recipe this version can read. It was left alone.", path);
                continue;
            }

            var id = Recipe.GetId(held.Specification);

            if (_recipes.TryGetValue(id, out var older))
            {
                _logger.LogWarning("Two files are recipe {Recipe}. The older, number {Number}, is deleted.", id, older.Sequence);
                _records.Delete(older.Sequence);
            }

            _recipes[id] = held;
        }

        foreach (var selection in ReadSelected(_records.ReadEntries(SelectionFile)))
        {
            if (_recipes.ContainsKey(selection.RecipeId))
            {
                _selected.Add(selection);
            }
            else
            {
                _logger.LogWarning("Recipe {Recipe} was selected and is not here. It is no longer selected.", selection.RecipeId);
            }
        }
    }

    /// <summary>Gets what uses the recipes - <c>RESPEC</c>. A request that names another is refused.</summary>
    /// <remarks><see langword="null"/>, which it is unless it is set, takes any name.</remarks>
    public string? Executor { get; init; }

    /// <summary>Gets what checks a recipe. Without it S15F29 is refused.</summary>
    public RecipeVerifier? Verifier { get; init; }

    /// <summary>Gets what says whether a recipe can be selected. Without it any that is here can.</summary>
    /// <remarks>It is given what it needs. One that asks the store waits for ever, because the store waits for it.</remarks>
    public RecipeSelectionCheck? SelectionCheck { get; init; }

    /// <summary>Gets how many recipes it takes. 1000 unless it is set.</summary>
    /// <remarks>A directory that already has more keeps them all, and takes no new one.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The value is not positive.</exception>
    public int MaximumRecipes
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            field = value;
        }
    } = 1000;

    /// <summary>Gets how many bytes the body of a recipe may have. 128 MiB unless it is set.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not positive.</exception>
    public int MaximumLength
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            field = value;
        }
    } = 128 * 1024 * 1024;

    /// <summary>Gets the directory, as a full path. <see langword="null"/> for a store that is in memory.</summary>
    public string? Directory => _records?.Path;

    /// <summary>Gets the recipes that are selected, in the order they were, with what their variables are to be.</summary>
    /// <remarks>What there was when it was asked. It does not change afterwards.</remarks>
    public IReadOnlyList<RecipeSelection> Selected => Volatile.Read(ref _selected);

    /// <summary>Says which recipes are here - <c>RCPSPEC</c>, in the order of their identifiers.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The specifications they came with.</returns>
    public async ValueTask<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            return [.. _recipes.Values.Select(static held => held.Specification)];
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Gives a recipe.</summary>
    /// <param name="recipe">Its identifier, or its whole specification.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The recipe, or <see langword="null"/> when it is not here.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="recipe"/> is <see langword="null"/>.</exception>
    /// <exception cref="IOException">It is here and could not be read.</exception>
    public async ValueTask<Recipe?> FindAsync(string recipe, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipe);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            return Find(recipe) is { } held ? await LoadAsync(held, cancellationToken).ConfigureAwait(false) : null;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc/>
    /// <exception cref="IOException">The recipe could not be written. The store is as it was.</exception>
    public async ValueTask<RecipeDownloadResult> DownloadAsync(Recipe recipe, bool mayOverwrite, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipe);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            var id = recipe.Id;
            _recipes.TryGetValue(id, out var held);

            if (Refuse() is { } error)
            {
                return new RecipeDownloadResult { RecipeId = id, Reply = RecipeReply.Refused(error) };
            }

            // A recipe that is replaced keeps its number, so the rename that puts the new one there is what takes
            // the old one away.
            var sequence = held?.Sequence ?? _next;

            _recipes[id] = _records is null
                ? new Held(sequence, recipe.Specification, recipe.Attributes, recipe.Body, 0, 0, recipe.Body.IsText)
                : await WriteAsync(_records, sequence, recipe, cancellationToken).ConfigureAwait(false);

            _next = Math.Max(_next, sequence + 1);

            return new RecipeDownloadResult { RecipeId = id, Reply = RecipeReply.Successful };

            ServiceError? Refuse()
                => held is not null && !mayOverwrite
                    ? new ServiceError(ServiceErrorCodes.ObjectIdentifierInUse, $"There is a recipe {id} already.")
                    : IsSelected(id)
                    ? new ServiceError(ServiceErrorCodes.CannotChangeSelectedRecipe, $"Recipe {id} is selected.")
                    : recipe.Body.Length > MaximumLength
                    ? new ServiceError(ServiceErrorCodes.InvalidParameter, $"A recipe can have {MaximumLength} bytes, and this one has {recipe.Body.Length}.")
                    : held is null && _recipes.Count >= MaximumRecipes
                    ? new ServiceError(ServiceErrorCodes.CannotPerformNow, $"There are {_recipes.Count} recipes and no room for another.")
                    : null;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// One recipe to a request. The answer has room for one, and a list of errors that does not say which recipe
    /// each belongs to is no answer.
    /// </remarks>
    public async ValueTask<RecipeVerification> VerifyAsync(RecipeVerifyRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (RefuseExecutor(request.Executor) is { } another)
        {
            return Refused(another);
        }

        if (Verifier is not { } verify)
        {
            return Refused(new ServiceError(ServiceErrorCodes.UnsupportedOption, "Recipes are not verified here."));
        }

        if (request.RecipeIds is not [var id])
        {
            return Refused(new ServiceError(ServiceErrorCodes.ParametersImproperlySpecified, "Recipes are verified one at a time here."));
        }

        if (await FindAsync(id, cancellationToken).ConfigureAwait(false) is not { } recipe)
        {
            return Refused(Unknown(id));
        }

        var errors = await verify(recipe, cancellationToken).ConfigureAwait(false);

        return new RecipeVerification
        {
            RecipeId = id,
            Reply = errors.Count == 0
                ? RecipeReply.Successful
                : new RecipeReply { Acknowledgement = RecipeAcknowledgement.PerformedWithErrors, Errors = errors },
        };

        static RecipeVerification Refused(ServiceError error) => new() { Reply = RecipeReply.Refused(error) };
    }

    /// <inheritdoc/>
    /// <exception cref="IOException">The recipe is here and could not be read.</exception>
    public async ValueTask<RecipeUploadResult> UploadAsync(string recipe, CancellationToken cancellationToken = default)
        => await FindAsync(recipe, cancellationToken).ConfigureAwait(false) is { } found
            ? new RecipeUploadResult { Recipe = found, Reply = RecipeReply.Successful }
            : new RecipeUploadResult { Reply = RecipeReply.Refused(Unknown(recipe)) };

    /// <inheritdoc/>
    /// <remarks>
    /// All of them or none. One that is selected already is selected again with the new values, and one that sets
    /// no variable has the values that are in the recipe.
    /// </remarks>
    /// <exception cref="IOException">What is selected could not be written, or a recipe not read. The store is as it was.</exception>
    public async ValueTask<RecipeReply> SelectAsync(
        string executor,
        IReadOnlyList<RecipeSelection> selections,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(executor);
        ArgumentNullException.ThrowIfNull(selections);

        if (RefuseExecutor(executor) is { } another)
        {
            return RecipeReply.Refused(another);
        }

        if (selections.Count == 0)
        {
            return RecipeReply.Refused(NoneNamed());
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            List<RecipeSelection> selected = [.. _selected];
            HashSet<string> named = new(StringComparer.Ordinal);
            List<ServiceError> errors = [];

            foreach (var selection in selections)
            {
                if (Find(selection.RecipeId) is not { } held)
                {
                    errors.Add(Unknown(selection.RecipeId));
                    continue;
                }

                var id = Recipe.GetId(held.Specification);

                if (!named.Add(id))
                {
                    errors.Add(new ServiceError(ServiceErrorCodes.ParametersImproperlySpecified, $"Recipe {id} is named twice."));
                    continue;
                }

                if (SelectionCheck is { } check)
                {
                    errors.AddRange(await check(
                        await LoadAsync(held, cancellationToken).ConfigureAwait(false),
                        selection.Parameters,
                        cancellationToken).ConfigureAwait(false));
                }

                selected.RemoveAll(one => one.RecipeId == id);
                selected.Add(new RecipeSelection { RecipeId = id, Parameters = selection.Parameters });
            }

            if (errors.Count > 0)
            {
                return RecipeReply.Refused([.. errors]);
            }

            await KeepSelectedAsync(selected, cancellationToken).ConfigureAwait(false);

            return RecipeReply.Successful;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// What can be done is done, and the errors say what could not. A request that names no recipe is refused:
    /// it does not mean every one.
    /// </remarks>
    /// <exception cref="IOException">What is selected could not be written. The store is as it was.</exception>
    public async ValueTask<RecipeReply> RemoveAsync(
        string executor,
        RecipeRemoval removal,
        IReadOnlyList<string> recipeIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(executor);
        ArgumentNullException.ThrowIfNull(recipeIds);

        if (RefuseExecutor(executor) is { } another)
        {
            return RecipeReply.Refused(another);
        }

        if (recipeIds.Count == 0)
        {
            return RecipeReply.Refused(NoneNamed());
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            List<RecipeSelection> selected = [.. _selected];
            List<ServiceError> errors = [];

            foreach (var name in recipeIds)
            {
                if ((Find(name) is { } held
                    ? removal is RecipeRemoval.Delete ? Delete(held) : Deselect(Recipe.GetId(held.Specification))
                    : Unknown(name)) is { } error)
                {
                    errors.Add(error);
                }
            }

            if (selected.Count != _selected.Count)
            {
                await KeepSelectedAsync(selected, cancellationToken).ConfigureAwait(false);
            }

            return errors.Count == 0 ? RecipeReply.Successful
                : errors.Count == recipeIds.Count ? RecipeReply.Refused([.. errors])
                : new RecipeReply { Acknowledgement = RecipeAcknowledgement.PerformedWithErrors, Errors = errors };

            ServiceError? Deselect(string id)
                => selected.RemoveAll(one => one.RecipeId == id) > 0
                    ? null
                    : new ServiceError(ServiceErrorCodes.CommandNotValidForState, $"Recipe {id} is not selected.");
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Releases the store. What is on the disk stays there.</summary>
    public void Dispose() => _gate.Dispose();

    private static ServiceError Unknown(string recipe)
        => new(ServiceErrorCodes.UnknownObjectInstance, $"There is no recipe {recipe.TrimEnd()}.");

    private static ServiceError NoneNamed()
        => new(ServiceErrorCodes.InsufficientParameters, "No recipe is named.");

    private ServiceError? RefuseExecutor(string executor)
        => Executor is null || Executor.TrimEnd() == executor.TrimEnd()
            ? null
            : new ServiceError(ServiceErrorCodes.UnknownObjectInSpecifier, $"There is no recipe executor {executor.TrimEnd()}.");

    /// <summary>Finds a recipe by its identifier alone, or by all of its specification.</summary>
    /// <remarks>One that is asked for in another namespace is not this one.</remarks>
    private Held? Find(string recipe)
        => _recipes.TryGetValue(Recipe.GetId(recipe), out var held)
            && (!recipe.Contains('>', StringComparison.Ordinal) || Whole(recipe) == Whole(held.Specification))
                ? held
                : null;

    /// <summary>Gives a specification without the last <c>&gt;</c>, which may be left out.</summary>
    private static string Whole(string specification)
    {
        var text = specification.TrimEnd();

        return text.EndsWith('>') ? text[..^1] : text;
    }

    private bool IsSelected(string id) => _selected.Exists(one => one.RecipeId == id);

    private ServiceError? Delete(Held held)
    {
        var id = Recipe.GetId(held.Specification);

        if (IsSelected(id))
        {
            return new ServiceError(ServiceErrorCodes.CannotChangeSelectedRecipe, $"Recipe {id} is selected.");
        }

        if (_records is not null)
        {
            _records.Delete(held.Sequence);

            // A recipe said to be gone and still on the disk would be back after a restart.
            if (File.Exists(_records.PathFor(held.Sequence)))
            {
                _logger.LogError("Recipe {Recipe} could not be deleted from the disk, and is still here.", id);

                return new ServiceError(ServiceErrorCodes.FailedDueToErrors, $"Recipe {id} could not be deleted from the disk.");
            }
        }

        _recipes.Remove(id);

        return null;
    }

    private async ValueTask<Recipe> LoadAsync(Held held, CancellationToken cancellationToken)
        => new()
        {
            Specification = held.Specification,
            Attributes = held.Attributes,
            Body = held.Body ?? new RecipeBody(
                new ChunkedBytes(await _records!.ReadTailAsync(
                    held.Sequence,
                    held.Offset,
                    held.Length,
                    ChunkedBytes.ChunkSize,
                    cancellationToken).ConfigureAwait(false)),
                held.IsText),
        };

    // ------------------------------------------------------------------ on the disk

    private async ValueTask<Held> WriteAsync(DurableRecordDirectory records, long sequence, Recipe recipe, CancellationToken cancellationToken)
    {
        List<ReadOnlyMemory<byte>> fields =
        [
            DurableRecordDirectory.Bytes(Layout),
            DurableRecordDirectory.Bytes(recipe.Specification),
            DurableRecordDirectory.Bytes(recipe.Body.IsText ? 1u : 0u),
        ];

        foreach (var attribute in recipe.Attributes)
        {
            fields.Add(DurableRecordDirectory.Bytes(attribute.Name));
            fields.Add(attribute.Bytes);
        }

        await records.WriteRecordAsync(sequence, fields, recipe.Body.Chunks, cancellationToken).ConfigureAwait(false);

        return Read(sequence, records.PathFor(sequence))
            ?? throw new IOException($"Recipe {recipe.Id} was written and could not be read back.");
    }

    private Held? Read(long sequence, string path)
    {
        if (_records!.TryReadFields(path) is not ({ Count: >= 3 } fields, { } length, var offset)
            || fields.Count % 2 == 0
            || DurableRecordDirectory.Text(fields[0]) != Layout)
        {
            return null;
        }

        List<RecipeAttribute> attributes = [];

        for (var i = 3; i < fields.Count; i += 2)
        {
            attributes.Add(new RecipeAttribute(DurableRecordDirectory.Text(fields[i]), fields[i + 1]));
        }

        return new Held(
            sequence,
            DurableRecordDirectory.Text(fields[1]),
            attributes,
            Body: null,
            offset,
            length,
            DurableRecordDirectory.Number(fields[2]) == 1);
    }

    /// <summary>Puts what is selected on the disk, and then in memory.</summary>
    private async ValueTask KeepSelectedAsync(List<RecipeSelection> selected, CancellationToken cancellationToken)
    {
        if (_records is not null)
        {
            List<ReadOnlyMemory<byte>> entries = [];

            foreach (var selection in selected)
            {
                entries.Add(DurableRecordDirectory.Bytes(selection.RecipeId));
                entries.Add(DurableRecordDirectory.Bytes((uint)selection.Parameters.Count));

                foreach (var parameter in selection.Parameters)
                {
                    entries.Add(DurableRecordDirectory.Bytes(parameter.Name));
                    entries.Add(parameter.Bytes);
                }
            }

            await _records.WriteEntriesAsync(SelectionFile, entries, cancellationToken).ConfigureAwait(false);
        }

        Volatile.Write(ref _selected, selected);
    }

    private List<RecipeSelection> ReadSelected(IReadOnlyList<byte[]> entries)
    {
        List<RecipeSelection> selected = [];

        for (var at = 0; at < entries.Count;)
        {
            if (at + 1 >= entries.Count
                || DurableRecordDirectory.Number(entries[at + 1]) is not { } count
                || at + 2 + (2L * count) > entries.Count)
            {
                _logger.LogWarning("What was selected could be read only in part: {Read} recipe(s).", selected.Count);
                break;
            }

            List<RecipeParameter> parameters = [];

            for (var i = 0; i < count; i++)
            {
                parameters.Add(new RecipeParameter(DurableRecordDirectory.Text(entries[at + 2 + (2 * i)]), entries[at + 3 + (2 * i)]));
            }

            selected.Add(new RecipeSelection { RecipeId = DurableRecordDirectory.Text(entries[at]), Parameters = parameters });
            at += 2 + (2 * (int)count);
        }

        return selected;
    }

    private sealed record Held(
        long Sequence,
        string Specification,
        IReadOnlyList<RecipeAttribute> Attributes,
        RecipeBody? Body,
        long Offset,
        int Length,
        bool IsText);
}
