// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Recipes.UnitTests;

/// <summary>
/// The recipe validate, S15F43 answered by S15F44, driven end to end.
/// </summary>
/// <remarks>
/// <para>
/// <strong>Refused on a sentence this package already contradicted.</strong> The reply names
/// attributes beside its verdict, and the row was kept out because "nothing declares what a
/// recipe's attributes are" - while S15F4 lists every recipe's attributes and S15F27 and S15F29 get
/// and set them, all three served. The verdict reads off two routes that agree: <c>VALACK</c>'s
/// defined anagram <c>VLAACK</c> at S2F46, and the tabled <c>*ACK</c> family, both of which make
/// zero the confirmation.
/// </para>
/// <para>
/// What makes a recipe valid is the machine's own, so neither store invents a rule. Each asks a
/// validator the application supplies, and without one the host is told 1 - not confirmed.
/// </para>
/// </remarks>
public sealed class RecipeValidationTests
{
    private static readonly byte[] Body = Encoding.ASCII.GetBytes("STEP 1: pump down\n");

    private static CancellationToken Token => RecipePair.Token;

    // -------------------------------------------------------------- the verdict

    [Fact(Timeout = 15_000)]
    public async Task A_recipe_the_validator_passes_is_valid_and_the_validator_saw_everything_the_store_holds()
    {
        await using var pair = RecipePair.Start();

        pair.Store.Add("PROD", "ETCH-7", Body);
        Assert.True(pair.Store.SetVersion("PROD", "ETCH-7", RecipeVersion.FromText("2.1")));
        Assert.True(pair.Store.SetAttribute("PROD", "ETCH-7", "PRESSURE", SecsItem.F4(1.5f)));
        Assert.True(pair.Store.SetAttribute("PROD", "ETCH-7", "CHAMBER", SecsItem.A("PM2")));

        RecipeValidationContext? seen = null;

        pair.Store.Validator = context =>
        {
            seen = context;
            return new RecipeValidation { IsValid = true };
        };

        await pair.OpenAsync();

        var validation = await pair.Host.ValidateAsync("PROD", "ETCH-7", Token);

        Assert.True(validation.IsValid);
        Assert.Empty(validation.AttributeNames);
        Assert.Equal("valid", validation.ToString());

        Assert.NotNull(seen);
        Assert.Equal("PROD", seen!.Recipe.Namespace);
        Assert.Equal("ETCH-7", seen.Recipe.Id);
        Assert.Equal(Body, seen.Recipe.Body.ToArray());
        Assert.True(RecipeVersion.FromText("2.1").Matches(seen.Version));

        // In the directory's order, which is by name, so a validator and S15F4 agree.
        Assert.Equal<string[]>(["CHAMBER", "PRESSURE"], [.. seen.Attributes.Select(attribute => attribute.Name)]);
        Assert.Equal("PM2", seen.Attributes[0].Value.GetString());
        Assert.Equal("PROD/ETCH-7 (18 bytes) with 2 attribute(s)", seen.ToString());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_recipe_the_validator_fails_is_not_valid_and_the_names_come_back_in_its_order()
    {
        await using var pair = RecipePair.Start();

        pair.Store.Add("PROD", "ETCH-7", Body);
        pair.Store.Validator = _ => new RecipeValidation { IsValid = false, AttributeNames = ["TIME", "PRESSURE"] };

        await pair.OpenAsync();

        var validation = await pair.Host.ValidateAsync("PROD", "ETCH-7", Token);

        Assert.False(validation.IsValid);
        Assert.Equal<string[]>(["TIME", "PRESSURE"], [.. validation.AttributeNames]);
        Assert.Equal("not valid: TIME, PRESSURE", validation.ToString());
    }

    [Fact(Timeout = 15_000)]
    public async Task The_reply_is_S2F46s_shape_an_acknowledgement_and_then_a_list_of_names()
    {
        await using var pair = RecipePair.Start();

        pair.Store.Add("PROD", "ETCH-7", Body);
        pair.Store.Validator = _ => new RecipeValidation { IsValid = false, AttributeNames = ["TIME"] };

        await pair.OpenAsync();

        using var reply = await pair.HostLink.SendAsync(
            new SecsMessage(15, 43, replyExpected: true) { Item = Name("PROD", "ETCH-7") },
            Token);

        Assert.Equal((byte)44, reply.F);

        var body = reply.Item!;

        Assert.True(body.IsList);
        Assert.Equal(2, body.Count);

        // VALACK as VLAACK is defined: a B[1].
        Assert.Equal(SecsFormat.Binary, body.Items[0].Format);
        Assert.Equal(1, body.Items[0].Count);
        Assert.Equal((byte)1, body.Items[0].FirstValueOrDefault<byte>());

        // And RCPATTRNAME as an A[n], as at S15F27 and in S15F4.
        Assert.True(body.Items[1].IsList);
        Assert.Equal(1, body.Items[1].Count);
        Assert.Equal(SecsFormat.ASCII, body.Items[1].Items[0].Format);
        Assert.Equal("TIME", body.Items[1].Items[0].GetString());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_valid_recipe_is_VALACK_zero_on_the_wire_and_nothing_else_is()
    {
        await using var pair = RecipePair.Start();

        pair.Store.Add("PROD", "ETCH-7", Body);
        pair.Store.Validator = _ => new RecipeValidation { IsValid = true, AttributeNames = ["NOTE"] };

        await pair.OpenAsync();

        using var reply = await pair.HostLink.SendAsync(
            new SecsMessage(15, 43, replyExpected: true) { Item = Name("PROD", "ETCH-7") },
            Token);

        Assert.Equal((byte)0, reply.Item!.Items[0].FirstValueOrDefault<byte>());

        // A valid verdict may carry names too - they are the reason, never the verdict - and the
        // host reads both.
        var validation = await pair.Host.ValidateAsync("PROD", "ETCH-7", Token);

        Assert.True(validation.IsValid);
        Assert.Equal<string[]>(["NOTE"], [.. validation.AttributeNames]);
        Assert.Equal("valid: NOTE", validation.ToString());
    }

    // -------------------------------------------------------------- no verdict

    [Fact(Timeout = 15_000)]
    public async Task With_no_validator_the_answer_is_not_confirmed_and_names_nothing()
    {
        await using var pair = RecipePair.Start();

        pair.Store.Add("PROD", "ETCH-7", Body);

        await pair.OpenAsync();

        // The store has no rules, so it invents none: zero is a confirmation, and only a machine
        // that checked can give one.
        Assert.Null(await pair.Store.ValidateAsync("PROD", "ETCH-7", Token));

        using var reply = await pair.HostLink.SendAsync(
            new SecsMessage(15, 43, replyExpected: true) { Item = Name("PROD", "ETCH-7") },
            Token);

        Assert.Equal((byte)1, reply.Item!.Items[0].FirstValueOrDefault<byte>());
        Assert.Equal(0, reply.Item.Items[1].Count);

        var validation = await pair.Host.ValidateAsync("PROD", "ETCH-7", Token);

        Assert.False(validation.IsValid);
        Assert.Empty(validation.AttributeNames);
        Assert.Equal("not valid", validation.ToString());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_recipe_that_is_not_there_is_not_valid_and_the_validator_is_not_asked()
    {
        await using var pair = RecipePair.Start();

        var asked = 0;

        pair.Store.AddNamespace("PROD");
        pair.Store.Validator = _ =>
        {
            asked++;
            return new RecipeValidation { IsValid = true };
        };

        await pair.OpenAsync();

        var validation = await pair.Host.ValidateAsync("PROD", "NOBODY", Token);

        Assert.False(validation.IsValid);
        Assert.Equal(0, asked);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_locked_recipe_is_validated_like_any_other_because_a_validate_is_a_read()
    {
        await using var pair = RecipePair.Start();

        pair.Store.Add("PROD", "ETCH-7", Body);
        pair.Store.Validator = _ => new RecipeValidation { IsValid = true };

        await pair.OpenAsync();

        var (acknowledgement, _) = await pair.Host.LockAsync("PROD", "ETCH-7", Token);

        Assert.Equal(RecipeAcknowledgement.Accepted, acknowledgement);
        Assert.True((await pair.Host.ValidateAsync("PROD", "ETCH-7", Token)).IsValid);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_store_written_before_this_row_answers_not_confirmed()
    {
        await using var pair = RecipePair.Start(store: new MinimalStore());

        await pair.OpenAsync();

        // ValidateAsync is a default on the interface, so an older store compiles and answers -
        // with no verdict, which goes out as VALACK 1.
        var validation = await pair.Host.ValidateAsync("PROD", "ETCH-7", Token);

        Assert.False(validation.IsValid);
        Assert.Empty(validation.AttributeNames);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_body_the_machine_cannot_read_is_answered_not_confirmed_and_logged()
    {
        await using var pair = RecipePair.Start();

        pair.Store.Add("PROD", "ETCH-7", Body);
        pair.Store.Validator = _ => new RecipeValidation { IsValid = true };

        await pair.OpenAsync();

        using var reply = await pair.HostLink.SendAsync(
            new SecsMessage(15, 43, replyExpected: true) { Item = SecsItem.U4(7) },
            Token);

        Assert.Equal((byte)44, reply.F);
        Assert.Equal((byte)1, reply.Item!.Items[0].FirstValueOrDefault<byte>());
        Assert.Equal(0, reply.Item.Items[1].Count);

        Assert.Contains(
            pair.EquipmentLog.From(LogLevel.Warning),
            line => line.Contains("S15F43 arrived with a body", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task An_exception_from_the_validator_comes_out_of_the_store()
    {
        var store = new RecipeInMemoryStore();

        store.Add("PROD", "ETCH-7", Body);
        store.Validator = _ => throw new InvalidOperationException("rules unavailable");

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await store.ValidateAsync("PROD", "ETCH-7", Token));

        Assert.Equal("rules unavailable", thrown.Message);
    }

    // -------------------------------------------------------------- what the host reads

    [Fact(Timeout = 15_000)]
    public async Task Any_code_but_zero_is_not_valid_and_one_neither_reading_names_is_logged()
    {
        await using var pair = RecipePair.Start(answerEquipment: transaction => new SecsMessage(15, 44, replyExpected: false)
        {
            Item = SecsItem.L(SecsItem.B(2), SecsItem.L(SecsItem.A(""), SecsItem.A("PRESSURE"), SecsItem.U4(7))),
        });

        await pair.OpenAsync();

        var validation = await pair.Host.ValidateAsync("PROD", "ETCH-7", Token);

        Assert.False(validation.IsValid);

        // A name this end cannot read keeps its place as an empty one, because the machine found
        // fault with three; a number is read as its digits, the way every identifier here is.
        Assert.Equal<string[]>([string.Empty, "PRESSURE", "7"], [.. validation.AttributeNames]);

        Assert.Contains(
            pair.HostLog.From(LogLevel.Information),
            line => line.Contains("VALACK 2", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_code_of_one_is_not_logged_because_VLAACK_names_it()
    {
        await using var pair = RecipePair.Start(answerEquipment: transaction => new SecsMessage(15, 44, replyExpected: false)
        {
            Item = SecsItem.L(SecsItem.B(1), SecsItem.L()),
        });

        await pair.OpenAsync();

        Assert.False((await pair.Host.ValidateAsync("PROD", "ETCH-7", Token)).IsValid);
        Assert.DoesNotContain(
            pair.HostLog.From(LogLevel.Information),
            line => line.Contains("VALACK", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_bare_code_is_a_verdict_with_no_names()
    {
        await using var pair = RecipePair.Start(answerEquipment: transaction => new SecsMessage(15, 44, replyExpected: false)
        {
            Item = SecsItem.U1(0),
        });

        await pair.OpenAsync();

        var validation = await pair.Host.ValidateAsync("PROD", "ETCH-7", Token);

        Assert.True(validation.IsValid);
        Assert.Empty(validation.AttributeNames);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_reply_with_no_code_in_it_throws_rather_than_reading_silence_as_a_verdict()
    {
        await using var pair = RecipePair.Start(answerEquipment: transaction => new SecsMessage(15, 44, replyExpected: false)
        {
            Item = SecsItem.L(SecsItem.B(), SecsItem.L(SecsItem.A("TIME"))),
        });

        await pair.OpenAsync();

        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.ValidateAsync("PROD", "ETCH-7", Token));
    }

    // -------------------------------------------------------------- on a disk

    [Fact(Timeout = 15_000)]
    public async Task A_file_store_validates_through_its_validator_and_writes_nothing_down()
    {
        using var temporary = new TempDirectory();

        var store = new RecipeFileStore(temporary.Path);

        await SeedAsync(store);
        Assert.True(await store.SetVersionAsync("PROD", "ETCH-7", RecipeVersion.FromText("2.1"), Token));
        Assert.Equal(
            RecipeAcknowledgement.Accepted,
            await store.SetAttributeAsync("PROD", "ETCH-7", "CHAMBER", SecsItem.A("PM2"), Token));

        // No validator, no verdict - the same as the in-memory store.
        Assert.Null(await store.ValidateAsync("PROD", "ETCH-7", Token));

        RecipeValidationContext? seen = null;

        store.Validator = context =>
        {
            seen = context;
            return new RecipeValidation { IsValid = false, AttributeNames = ["CHAMBER"] };
        };

        var files = Directory.GetFiles(temporary.Path).Select(path => (path, File.GetLastWriteTimeUtc(path))).ToArray();

        var validation = await store.ValidateAsync("PROD", "ETCH-7", Token);

        Assert.False(validation!.IsValid);
        Assert.Equal<string[]>(["CHAMBER"], [.. validation.AttributeNames]);

        // The body read off the disk, and the version and attributes the store keeps.
        Assert.Equal(Body, seen!.Recipe.Body.ToArray());
        Assert.True(RecipeVersion.FromText("2.1").Matches(seen.Version));
        Assert.Equal("PM2", Assert.Single(seen.Attributes).Value.GetString());

        // A verdict is computed, not remembered: nothing was written for it.
        Assert.Equal(
            files,
            Directory.GetFiles(temporary.Path).Select(path => (path, File.GetLastWriteTimeUtc(path))).ToArray());

        // And the validator is wiring rather than state, so a reopened store has none.
        var reopened = new RecipeFileStore(temporary.Path);

        Assert.Null(reopened.Validator);
        Assert.Null(await reopened.ValidateAsync("PROD", "ETCH-7", Token));
        Assert.Null(await store.ValidateAsync("PROD", "NOBODY", Token));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_file_store_asks_its_validator_outside_the_gate_so_the_validator_may_read_the_store()
    {
        using var temporary = new TempDirectory();

        var store = new RecipeFileStore(temporary.Path);

        await SeedAsync(store);

        // A validator that reads the store back, synchronously - which a SemaphoreSlim held around
        // the call would turn into a deadlock, and the test's timeout into a failure.
        store.Validator = context =>
        {
            var (acknowledgement, body) = store.LoadAsync(context.Recipe.Namespace, context.Recipe.Id, Token)
                .AsTask()
                .GetAwaiter()
                .GetResult();

            return new RecipeValidation
            {
                IsValid = acknowledgement == RecipeAcknowledgement.Accepted && body.Span.SequenceEqual(Body),
            };
        };

        var validation = await store.ValidateAsync("PROD", "ETCH-7", Token);

        Assert.True(validation!.IsValid);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_file_store_that_cannot_read_the_record_does_not_validate_it_and_says_so()
    {
        using var temporary = new TempDirectory();
        var logger = new RecordingLogger<RecipeFileStore>();
        var store = new RecipeFileStore(temporary.Path, logger);

        await SeedAsync(store);

        var asked = 0;
        store.Validator = _ =>
        {
            asked++;
            return new RecipeValidation { IsValid = true };
        };

        // The index still names the recipe and the disk no longer holds it, which is the one way a
        // validate can fail inside the store. A validator handed nothing would be asked about a
        // recipe nobody can see, and "valid" would then be a claim about bytes that are not there -
        // so the store answers no verdict, and the log is where the reason lives.
        File.Delete(Assert.Single(Directory.GetFiles(temporary.Path, "*" + RecipeFileStore.RecordExtension)));

        Assert.Null(await store.ValidateAsync("PROD", "ETCH-7", Token));
        Assert.Equal(0, asked);

        // Matched on the store's own words, never on an identifier the temporary directory's name
        // could contain.
        Assert.Contains(
            logger.From(LogLevel.Warning),
            line => line.Contains("The record for PROD/ETCH-7 could not be read, so it was not validated.", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_file_store_serves_the_row_end_to_end()
    {
        using var temporary = new TempDirectory();

        var store = new RecipeFileStore(temporary.Path);

        await SeedAsync(store);
        store.Validator = context => new RecipeValidation
        {
            IsValid = context.Recipe.Body.Length > 0,
            AttributeNames = context.Recipe.Body.Length > 0 ? [] : ["PPBODY"],
        };

        await using var pair = RecipePair.Start(store: store);

        await pair.OpenAsync();

        Assert.True((await pair.Host.ValidateAsync("PROD", "ETCH-7", Token)).IsValid);
        Assert.False((await pair.Host.ValidateAsync("PROD", "NOBODY", Token)).IsValid);
    }

    // -------------------------------------------------------------- the pieces

    private static async Task SeedAsync(RecipeFileStore store)
    {
        Assert.Equal(RecipeAcknowledgement.Accepted, await store.CreateNamespaceAsync("PROD", Token));
        Assert.Equal(
            RecipeAcknowledgement.Accepted,
            await store.RequestDownloadAsync(
                new RecipeDownloadRequest { Namespace = "PROD", Id = "ETCH-7", Length = (uint)Body.Length },
                Token));
        Assert.Equal(RecipeAcknowledgement.Accepted, await store.SaveAsync("PROD", "ETCH-7", Body, Token));
    }

    private static SecsItem Name(string recipeNamespace, string recipeId)
        => SecsItem.L(SecsItem.A(recipeNamespace), SecsItem.A(recipeId));

    /// <summary>A store with only the members the interface has no default for.</summary>
    private sealed class MinimalStore : IRecipeStore
    {
        public ValueTask<IReadOnlyList<string>> ListNamespacesAsync(CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<string>>(["PROD"]);

        public ValueTask<RecipeAcknowledgement> CreateNamespaceAsync(string recipeNamespace, CancellationToken cancellationToken)
            => ValueTask.FromResult(RecipeAcknowledgement.Rejected);

        public ValueTask<RecipeAcknowledgement> DeleteNamespaceAsync(string recipeNamespace, CancellationToken cancellationToken)
            => ValueTask.FromResult(RecipeAcknowledgement.Rejected);

        public ValueTask<RecipeAcknowledgement> RequestDownloadAsync(RecipeDownloadRequest request, CancellationToken cancellationToken)
            => ValueTask.FromResult(RecipeAcknowledgement.Rejected);

        public ValueTask<RecipeAcknowledgement> SaveAsync(string recipeNamespace, string recipeId, ReadOnlyMemory<byte> body, CancellationToken cancellationToken)
            => ValueTask.FromResult(RecipeAcknowledgement.Rejected);

        public ValueTask<(RecipeAcknowledgement Acknowledgement, ReadOnlyMemory<byte> Body)> LoadAsync(string recipeNamespace, string recipeId, CancellationToken cancellationToken)
            => ValueTask.FromResult((RecipeAcknowledgement.Rejected, default(ReadOnlyMemory<byte>)));

        public ValueTask<RecipeAcknowledgement> DeleteAsync(string recipeNamespace, string recipeId, CancellationToken cancellationToken)
            => ValueTask.FromResult(RecipeAcknowledgement.Rejected);

        public ValueTask<RecipeAcknowledgement> SelectAsync(string recipeNamespace, string recipeId, CancellationToken cancellationToken)
            => ValueTask.FromResult(RecipeAcknowledgement.Rejected);

        public ValueTask<RecipeAcknowledgement> AbortAsync(string recipeNamespace, string recipeId, CancellationToken cancellationToken)
            => ValueTask.FromResult(RecipeAcknowledgement.Rejected);
    }

    private sealed class TempDirectory : IDisposable
    {
        public TempDirectory()
            => Path = Directory.CreateDirectory(System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "barbatos-recipes-" + Guid.NewGuid().ToString("N"))).FullName;

        public string Path { get; }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Path, recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // A test that cannot clean up after itself should not fail for it.
            }
        }
    }
}
