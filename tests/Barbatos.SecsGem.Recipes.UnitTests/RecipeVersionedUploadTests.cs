// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Recipes.UnitTests;

/// <summary>
/// S20F13/F14 - the upload by version, served once its reason was found to refuse a row already
/// served.
/// </summary>
/// <remarks>
/// <para>
/// <strong>Refused because S20F14 does not echo the version it hands back.</strong> True, and true
/// of S20F10 as well, which is one <c>RMACK</c> and echoes nothing - and S20F9 is served, because
/// the store binds the version and refuses a send that names another. The same binding answers this
/// row: Accepted only when the version named is the version held, so what the host learns about
/// the version is the question it asked.
/// </para>
/// <para>
/// What had to be decided is a recipe holding <em>no</em> version, which a stream 15 send leaves
/// behind and S15F4 reports as a zero-length item: a host echoing that column back is asking for
/// that recipe, so "nothing" and "an empty item" are one answer - <see cref="RecipeVersion.AreSame"/>.
/// What this does not do is show a second revision, which is why S15F45 stays out.
/// </para>
/// </remarks>
public class RecipeVersionedUploadTests
{
    private static readonly byte[] Body = Encoding.ASCII.GetBytes("STEP 1: pump down\nSTEP 2: etch 40s\n");
    private static readonly byte[] Other = Encoding.ASCII.GetBytes("STEP 1: pump down\nSTEP 2: etch 60s\n");

    private static CancellationToken Token => RecipePair.Token;

    private static RecipeDownloadRequest Request(string space, string id, byte[] body)
        => new() { Namespace = space, Id = id, Length = (uint)body.Length };

    // ----------------------------------------------------- what a host gets for it

    [Fact(Timeout = 15_000)]
    public async Task An_upload_naming_the_version_held_hands_the_recipe_back()
    {
        await using var pair = RecipePair.Start();

        pair.Store.AddNamespace("PROD");
        await pair.OpenAsync();

        await pair.Host.DownloadAsync("PROD", "ETCH-7", RecipeVersion.FromText("2.0.1"), Body, Token);

        var (acknowledgement, recipe) = await pair.Host.UploadAsync(
            "PROD",
            "ETCH-7",
            RecipeVersion.FromText("2.0.1"),
            Token);

        Assert.Equal(RecipeAcknowledgement.Accepted, acknowledgement);
        Assert.Equal(Body, recipe!.Body.ToArray());
        Assert.Equal("PROD", recipe.Namespace);
        Assert.Equal("ETCH-7", recipe.Id);

        // Over stream 20's numbers and no other - the download's two, then this one.
        Assert.Equal<(byte, byte)[]>([(20, 9), (20, 11), (20, 13)], [.. pair.Asked]);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_upload_naming_another_version_is_refused_and_hands_back_nothing()
    {
        await using var pair = RecipePair.Start();

        pair.Store.AddNamespace("PROD");
        await pair.OpenAsync();

        await pair.Host.DownloadAsync("PROD", "ETCH-7", RecipeVersion.FromText("2.0.1"), Body, Token);

        // This is the row's whole meaning: S20F14 does not say which version it carries, so an
        // Accepted here would hand version 2.0.1's bytes to a host that asked for 2.0.2.
        var (acknowledgement, recipe) = await pair.Host.UploadAsync(
            "PROD",
            "ETCH-7",
            RecipeVersion.FromText("2.0.2"),
            Token);

        Assert.Equal(RecipeAcknowledgement.Rejected, acknowledgement);
        Assert.Null(recipe);

        // And the bytes really do stay home: the refusal carries a zero-length PPBODY.
        using var reply = await pair.HostLink.SendAsync(
            new SecsMessage(20, 13, replyExpected: true)
            {
                Item = SecsItem.L(SecsItem.A("PROD"), SecsItem.A("ETCH-7"), SecsItem.A("2.0.2")),
            },
            Token);

        Assert.Equal(2, reply.Item!.Count);
        Assert.Equal((byte)RecipeAcknowledgement.Rejected, reply.Item.Items[0].FirstValueOrDefault<byte>());
        Assert.Equal(0, reply.Item.Items[1].Count);

        // A version is a label and the comparison is the bytes: the same text under another
        // format is another version.
        Assert.Equal(
            RecipeAcknowledgement.Rejected,
            (await pair.Host.UploadAsync("PROD", "ETCH-7", RecipeVersion.From(SecsItem.J("2.0.1")), Token)).Acknowledgement);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_upload_of_a_recipe_that_is_not_there_is_refused()
    {
        await using var pair = RecipePair.Start();

        pair.Store.AddNamespace("PROD");
        await pair.OpenAsync();

        Assert.Equal(
            RecipeAcknowledgement.Rejected,
            (await pair.Host.UploadAsync("PROD", "ETCH-7", RecipeVersion.FromText("2.0.1"), Token)).Acknowledgement);

        // Nor for "no version", which is the answer a recipe with none gives - not a wildcard.
        Assert.Equal(
            RecipeAcknowledgement.Rejected,
            (await pair.Host.UploadAsync("PROD", "ETCH-7", RecipeVersion.FromText(string.Empty), Token)).Acknowledgement);
    }

    [Fact(Timeout = 15_000)]
    public async Task The_reply_is_S20F14_and_carries_the_code_and_the_body()
    {
        await using var pair = RecipePair.Start();

        pair.Store.AddNamespace("PROD");
        await pair.OpenAsync();

        await pair.Host.DownloadAsync("PROD", "ETCH-7", RecipeVersion.FromText("2.0.1"), Body, Token);

        using var reply = await pair.HostLink.SendAsync(
            new SecsMessage(20, 13, replyExpected: true)
            {
                Item = SecsItem.L(SecsItem.A("PROD"), SecsItem.A("ETCH-7"), SecsItem.A("2.0.1")),
            },
            Token);

        // S15F10's body under stream 20's numbers: RMACK, then PPBODY as a B.
        Assert.Equal(20, reply.S);
        Assert.Equal(14, reply.F);
        Assert.Equal(2, reply.Item!.Count);
        Assert.Equal(SecsFormat.Binary, reply.Item.Items[0].Format);
        Assert.Equal((byte)RecipeAcknowledgement.Accepted, reply.Item.Items[0].FirstValueOrDefault<byte>());
        Assert.Equal(SecsFormat.Binary, reply.Item.Items[1].Format);
        Assert.True(reply.Item.Items[1].TryGetSpan<byte>(out var bytes));
        Assert.Equal(Body, bytes.ToArray());
    }

    // ----------------------------------------------------- a recipe with no version

    [Fact(Timeout = 15_000)]
    public async Task A_recipe_with_no_version_is_matched_by_an_empty_one_and_by_nothing_else()
    {
        await using var pair = RecipePair.Start();

        pair.Store.Add("PROD", "ETCH-7", Body);
        await pair.OpenAsync();

        Assert.Null(pair.Store.Version("PROD", "ETCH-7"));

        // What S15F4 reports for it is a zero-length item, so that is what a host echoing the
        // directory's column sends - as a list, which is what this end writes, or as empty text.
        using (var reply = await pair.HostLink.SendAsync(
            new SecsMessage(20, 13, replyExpected: true)
            {
                Item = SecsItem.L(SecsItem.A("PROD"), SecsItem.A("ETCH-7"), SecsItem.L()),
            },
            Token))
        {
            Assert.Equal((byte)RecipeAcknowledgement.Accepted, reply.Item!.Items[0].FirstValueOrDefault<byte>());
        }

        Assert.Equal(
            RecipeAcknowledgement.Accepted,
            (await pair.Host.UploadAsync("PROD", "ETCH-7", RecipeVersion.FromText(string.Empty), Token)).Acknowledgement);

        // A version built from no bytes at all goes out as the empty list, and matches too.
        var (acknowledgement, recipe) = await pair.Host.UploadAsync(
            "PROD",
            "ETCH-7",
            RecipeVersion.FromEncoded(ReadOnlyMemory<byte>.Empty),
            Token);

        Assert.Equal(RecipeAcknowledgement.Accepted, acknowledgement);
        Assert.Equal(Body, recipe!.Body.ToArray());

        // And any version with a value in it is a version this recipe does not have.
        Assert.Equal(
            RecipeAcknowledgement.Rejected,
            (await pair.Host.UploadAsync("PROD", "ETCH-7", RecipeVersion.FromText("1"), Token)).Acknowledgement);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_stream_15_send_takes_away_the_version_the_upload_was_matching()
    {
        await using var pair = RecipePair.Start();

        pair.Store.AddNamespace("PROD");
        await pair.OpenAsync();

        await pair.Host.DownloadAsync("PROD", "ETCH-7", RecipeVersion.FromText("2.0.1"), Body, Token);
        await pair.Host.DownloadAsync("PROD", "ETCH-7", Other, Token);

        // The bytes are not 2.0.1 any more, so asking for 2.0.1 must not hand them over.
        Assert.Equal(
            RecipeAcknowledgement.Rejected,
            (await pair.Host.UploadAsync("PROD", "ETCH-7", RecipeVersion.FromText("2.0.1"), Token)).Acknowledgement);

        var (acknowledgement, recipe) = await pair.Host.UploadAsync(
            "PROD",
            "ETCH-7",
            RecipeVersion.FromText(string.Empty),
            Token);

        Assert.Equal(RecipeAcknowledgement.Accepted, acknowledgement);
        Assert.Equal(Other, recipe!.Body.ToArray());
    }

    [Fact(Timeout = 15_000)]
    public async Task An_empty_version_set_by_a_send_matches_an_empty_item_of_any_format()
    {
        await using var pair = RecipePair.Start();

        pair.Store.AddNamespace("PROD");
        await pair.OpenAsync();

        // S20F11 with a zero-length A: the store keeps it, and it is still "no version".
        await pair.Host.DownloadAsync("PROD", "ETCH-7", RecipeVersion.FromText(string.Empty), Body, Token);

        Assert.NotNull(pair.Store.Version("PROD", "ETCH-7"));

        using var reply = await pair.HostLink.SendAsync(
            new SecsMessage(20, 13, replyExpected: true)
            {
                Item = SecsItem.L(SecsItem.A("PROD"), SecsItem.A("ETCH-7"), SecsItem.L()),
            },
            Token);

        Assert.Equal((byte)RecipeAcknowledgement.Accepted, reply.Item!.Items[0].FirstValueOrDefault<byte>());
    }

    [Fact(Timeout = 15_000)]
    public void Two_versions_are_the_same_when_both_say_none_or_their_bytes_agree()
    {
        var text = RecipeVersion.FromText("2.0.1");
        var emptyText = RecipeVersion.FromText(string.Empty);

        using var list = SecsItem.L();
        var emptyList = RecipeVersion.From(list);

        // "None" four ways - null, no bytes, and an empty item of either format - is one answer.
        Assert.True(RecipeVersion.AreSame(null, null));
        Assert.True(RecipeVersion.AreSame(null, emptyText));
        Assert.True(RecipeVersion.AreSame(emptyList, emptyText));
        Assert.True(RecipeVersion.AreSame(RecipeVersion.FromEncoded(ReadOnlyMemory<byte>.Empty), emptyList));

        // Including a version kept as bytes with no count, which is read off the header - a format
        // byte and length bytes that are all zero.
        Assert.True(RecipeVersion.AreSame(RecipeVersion.FromEncoded(emptyText.Encoded), null));
        Assert.True(RecipeVersion.AreSame(RecipeVersion.FromEncoded(emptyList.Encoded), emptyText));

        // And otherwise the bytes are the comparison.
        Assert.True(RecipeVersion.AreSame(text, RecipeVersion.FromText("2.0.1")));
        Assert.True(RecipeVersion.AreSame(RecipeVersion.FromEncoded(text.Encoded), text));
        Assert.False(RecipeVersion.AreSame(text, RecipeVersion.FromText("2.0.2")));
        Assert.False(RecipeVersion.AreSame(text, null));
        Assert.False(RecipeVersion.AreSame(emptyText, text));
        Assert.False(RecipeVersion.AreSame(RecipeVersion.FromEncoded(text.Encoded), null));

        // Where Matches stays strict: no version never matches, and two empty items differ by format.
        Assert.False(emptyList.Matches(emptyText));
        Assert.False(text.Matches(null));
    }

    // ----------------------------------------------------- a read, not a write

    [Fact(Timeout = 15_000)]
    public async Task A_locked_recipe_still_uploads_by_version()
    {
        await using var pair = RecipePair.Start();

        pair.Store.AddNamespace("PROD");
        await pair.OpenAsync();

        await pair.Host.DownloadAsync("PROD", "ETCH-7", RecipeVersion.FromText("2.0.1"), Body, Token);

        var (locked, _) = await pair.Host.LockAsync("PROD", "ETCH-7", Token);

        Assert.Equal(RecipeAcknowledgement.Accepted, locked);

        // A lock keeps a recipe from changing; reading it changes nothing - S15F9 is not refused
        // either.
        var (acknowledgement, recipe) = await pair.Host.UploadAsync(
            "PROD",
            "ETCH-7",
            RecipeVersion.FromText("2.0.1"),
            Token);

        Assert.Equal(RecipeAcknowledgement.Accepted, acknowledgement);
        Assert.Equal(Body, recipe!.Body.ToArray());
    }

    // ----------------------------------------------------- what this end will not read

    [Fact(Timeout = 15_000)]
    public async Task A_stream_20_upload_of_stream_15s_shape_is_refused_rather_than_misread()
    {
        await using var pair = RecipePair.Start();

        pair.Store.Add("PROD", "ETCH-7", Body);
        await pair.OpenAsync();

        // S15F9's two items under S20F13's number. Read as "no version", it would hand back a
        // recipe the host never asked for by version - and this recipe has none, so it would match.
        using var reply = await pair.HostLink.SendAsync(
            new SecsMessage(20, 13, replyExpected: true)
            {
                Item = SecsItem.L(SecsItem.A("PROD"), SecsItem.A("ETCH-7")),
            },
            Token);

        Assert.Equal(20, reply.S);
        Assert.Equal(14, reply.F);
        Assert.Equal((byte)RecipeAcknowledgement.Rejected, reply.Item!.Items[0].FirstValueOrDefault<byte>());
        Assert.Equal(0, reply.Item.Items[1].Count);

        await RecipePair.WaitUntilAsync(
            () => pair.EquipmentLog.From(LogLevel.Warning).Count >= 1,
            "the refusal to be logged");

        Assert.Contains(
            pair.EquipmentLog.From(LogLevel.Warning),
            line => line.Contains("S20F13 arrived with a body this end could not read", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task The_request_carries_the_version_third_and_an_empty_one_as_an_empty_list()
    {
        var seen = new System.Collections.Concurrent.ConcurrentQueue<(int Count, SecsFormat Format, int Values, string Text)>();

        await using var pair = RecipePair.Start(answerEquipment: transaction =>
        {
            var body = transaction.Message.Item!;
            var version = body.Items[2];

            seen.Enqueue((body.Count, version.Format, version.Count, version.Format == SecsFormat.ASCII ? version.GetString() : string.Empty));

            return new SecsMessage(20, 14, replyExpected: false)
            {
                Item = SecsItem.L(SecsItem.B(1), SecsItem.B()),
            };
        });

        await pair.OpenAsync();

        await pair.Host.UploadAsync("PROD", "ETCH-7", RecipeVersion.FromText("2.0.1"), Token);
        await pair.Host.UploadAsync("PROD", "ETCH-7", RecipeVersion.FromEncoded(ReadOnlyMemory<byte>.Empty), Token);

        var items = seen.ToArray();

        Assert.Equal(2, items.Length);
        Assert.Equal((3, SecsFormat.ASCII, 5, "2.0.1"), items[0]);
        Assert.Equal((3, SecsFormat.List, 0, string.Empty), items[1]);
        Assert.Equal<(byte, byte)[]>([(20, 13), (20, 13)], [.. pair.Asked]);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_upload_by_version_with_no_acknowledgement_throws()
    {
        await using var pair = RecipePair.Start(answerEquipment: _ => new SecsMessage(20, 14, replyExpected: false)
        {
            Item = SecsItem.L(),
        });

        await pair.OpenAsync();

        var thrown = await Assert.ThrowsAsync<SecsException>(
            () => pair.Host.UploadAsync("PROD", "ETCH-7", RecipeVersion.FromText("2.0.1"), Token).AsTask());

        Assert.Contains("S20F14", thrown.Message, StringComparison.Ordinal);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_store_written_before_the_row_was_served_refuses_it()
    {
        var store = new StreamFifteenStore();

        await using var pair = RecipePair.Start(store: store);
        await pair.OpenAsync();

        // The interface's default refuses, so a store that never heard of versions does not hand
        // over a recipe as a version it cannot vouch for.
        Assert.Equal(
            RecipeAcknowledgement.Rejected,
            (await pair.Host.UploadAsync("PROD", "ETCH-7", RecipeVersion.FromText("2.0.1"), Token)).Acknowledgement);

        Assert.Equal(
            RecipeAcknowledgement.Rejected,
            (await pair.Host.UploadAsync("PROD", "ETCH-7", RecipeVersion.FromText(string.Empty), Token)).Acknowledgement);

        // And its stream 15 upload is untouched.
        var (acknowledgement, recipe) = await pair.Host.UploadAsync("PROD", "ETCH-7", Token);

        Assert.Equal(RecipeAcknowledgement.Accepted, acknowledgement);
        Assert.Equal(Body, recipe!.Body.ToArray());
    }

    // ----------------------------------------------------- on a disk

    [Fact(Timeout = 15_000)]
    public async Task A_file_store_answers_by_the_version_it_wrote_down_across_a_restart()
    {
        using var temporary = new TempDirectory();

        var store = new RecipeFileStore(temporary.Path);
        var version = RecipeVersion.FromText("2.0.1");

        Assert.Equal(RecipeAcknowledgement.Accepted, await store.CreateNamespaceAsync("PROD", Token));
        Assert.Equal(RecipeAcknowledgement.Accepted, await store.RequestDownloadAsync(Request("PROD", "ETCH-7", Body), version, Token));
        Assert.Equal(RecipeAcknowledgement.Accepted, await store.SaveAsync("PROD", "ETCH-7", version, Body, Token));

        var (accepted, body) = await store.LoadAsync("PROD", "ETCH-7", RecipeVersion.FromText("2.0.1"), Token);

        Assert.Equal(RecipeAcknowledgement.Accepted, accepted);
        Assert.Equal(Body, body.ToArray());
        Assert.Equal(RecipeAcknowledgement.Rejected, (await store.LoadAsync("PROD", "ETCH-7", RecipeVersion.FromText("2.0.2"), Token)).Acknowledgement);
        Assert.Equal(RecipeAcknowledgement.Rejected, (await store.LoadAsync("PROD", "ETCH-9", version, Token)).Acknowledgement);

        // What a host told the machine comes back, and so the same question gets the same answer.
        var reopened = new RecipeFileStore(temporary.Path);

        Assert.Equal(RecipeAcknowledgement.Accepted, (await reopened.LoadAsync("PROD", "ETCH-7", version, Token)).Acknowledgement);
        Assert.Equal(RecipeAcknowledgement.Rejected, (await reopened.LoadAsync("PROD", "ETCH-7", RecipeVersion.FromText(string.Empty), Token)).Acknowledgement);

        // A stream 15 send takes the version away, on the disk as well.
        Assert.Equal(RecipeAcknowledgement.Accepted, await reopened.RequestDownloadAsync(Request("PROD", "ETCH-7", Other), Token));
        Assert.Equal(RecipeAcknowledgement.Accepted, await reopened.SaveAsync("PROD", "ETCH-7", Other, Token));

        var third = new RecipeFileStore(temporary.Path);
        var (none, other) = await third.LoadAsync("PROD", "ETCH-7", RecipeVersion.FromText(string.Empty), Token);

        Assert.Equal(RecipeAcknowledgement.Accepted, none);
        Assert.Equal(Other, other.ToArray());
        Assert.Equal(RecipeAcknowledgement.Rejected, (await third.LoadAsync("PROD", "ETCH-7", version, Token)).Acknowledgement);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_file_store_keeping_an_empty_version_as_bytes_matches_an_empty_item_of_another_format()
    {
        using var temporary = new TempDirectory();

        var store = new RecipeFileStore(temporary.Path);
        var emptyText = RecipeVersion.FromText(string.Empty);

        Assert.Equal(RecipeAcknowledgement.Accepted, await store.CreateNamespaceAsync("PROD", Token));
        Assert.Equal(RecipeAcknowledgement.Accepted, await store.RequestDownloadAsync(Request("PROD", "ETCH-7", Body), emptyText, Token));
        Assert.Equal(RecipeAcknowledgement.Accepted, await store.SaveAsync("PROD", "ETCH-7", emptyText, Body, Token));

        // This store keeps a version as its encoded bytes and wraps them without a count, so
        // whether the A[0] it holds is "no version" is read off the item's header. An empty list
        // is the item S15F4 writes for that absence, and it has to match.
        using var list = SecsItem.L();

        Assert.Equal(RecipeAcknowledgement.Accepted, (await store.LoadAsync("PROD", "ETCH-7", RecipeVersion.From(list), Token)).Acknowledgement);
        Assert.Equal(RecipeAcknowledgement.Rejected, (await store.LoadAsync("PROD", "ETCH-7", RecipeVersion.FromText("1"), Token)).Acknowledgement);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_file_store_that_cannot_read_the_record_refuses_the_upload_and_says_so()
    {
        using var temporary = new TempDirectory();
        var logger = new RecordingLogger<RecipeFileStore>();
        var store = new RecipeFileStore(temporary.Path, logger);
        var version = RecipeVersion.FromText("2.0.1");

        Assert.Equal(RecipeAcknowledgement.Accepted, await store.CreateNamespaceAsync("PROD", Token));
        Assert.Equal(RecipeAcknowledgement.Accepted, await store.RequestDownloadAsync(Request("PROD", "ETCH-7", Body), version, Token));
        Assert.Equal(RecipeAcknowledgement.Accepted, await store.SaveAsync("PROD", "ETCH-7", version, Body, Token));

        // The index still names the recipe and the disk no longer holds it.
        File.Delete(Assert.Single(Directory.GetFiles(temporary.Path, "*" + RecipeFileStore.RecordExtension)));

        // A mismatch needs nothing off the disk, so it is refused without a word: the version is
        // compared before the record is read.
        Assert.Equal(RecipeAcknowledgement.Rejected, (await store.LoadAsync("PROD", "ETCH-7", RecipeVersion.FromText("9.9"), Token)).Acknowledgement);
        Assert.Empty(logger.From(LogLevel.Warning));

        var (acknowledgement, body) = await store.LoadAsync("PROD", "ETCH-7", version, Token);

        Assert.Equal(RecipeAcknowledgement.Rejected, acknowledgement);
        Assert.True(body.IsEmpty);

        // Matched on the store's own words, never on an identifier the temporary directory's name
        // could contain.
        Assert.Contains(
            logger.From(LogLevel.Warning),
            line => line.Contains("The record for PROD/ETCH-7 could not be read, so the versioned upload was refused.", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_file_store_serves_the_row_end_to_end()
    {
        using var temporary = new TempDirectory();

        var store = new RecipeFileStore(temporary.Path);

        Assert.Equal(RecipeAcknowledgement.Accepted, await store.CreateNamespaceAsync("PROD", Token));

        await using var pair = RecipePair.Start(store: store);
        await pair.OpenAsync();

        await pair.Host.DownloadAsync("PROD", "ETCH-7", RecipeVersion.FromText("2.0.1"), Body, Token);

        var (acknowledgement, recipe) = await pair.Host.UploadAsync(
            "PROD",
            "ETCH-7",
            RecipeVersion.FromText("2.0.1"),
            Token);

        Assert.Equal(RecipeAcknowledgement.Accepted, acknowledgement);
        Assert.Equal(Body, recipe!.Body.ToArray());

        Assert.Equal(
            RecipeAcknowledgement.Rejected,
            (await pair.Host.UploadAsync("PROD", "ETCH-7", RecipeVersion.FromText("2.0.0"), Token)).Acknowledgement);
    }

    /// <summary>An application's store from before stream 20 was served: stream 15 and nothing else.</summary>
    private sealed class StreamFifteenStore : IRecipeStore
    {
        public ValueTask<IReadOnlyList<string>> ListNamespacesAsync(CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<string>>(["PROD"]);

        public ValueTask<RecipeAcknowledgement> CreateNamespaceAsync(string recipeNamespace, CancellationToken cancellationToken)
            => ValueTask.FromResult(RecipeAcknowledgement.Accepted);

        public ValueTask<RecipeAcknowledgement> DeleteNamespaceAsync(string recipeNamespace, CancellationToken cancellationToken)
            => ValueTask.FromResult(RecipeAcknowledgement.Accepted);

        public ValueTask<RecipeAcknowledgement> RequestDownloadAsync(RecipeDownloadRequest request, CancellationToken cancellationToken)
            => ValueTask.FromResult(RecipeAcknowledgement.Accepted);

        public ValueTask<RecipeAcknowledgement> SaveAsync(string recipeNamespace, string recipeId, ReadOnlyMemory<byte> body, CancellationToken cancellationToken)
            => ValueTask.FromResult(RecipeAcknowledgement.Accepted);

        public ValueTask<(RecipeAcknowledgement Acknowledgement, ReadOnlyMemory<byte> Body)> LoadAsync(string recipeNamespace, string recipeId, CancellationToken cancellationToken)
            => ValueTask.FromResult((RecipeAcknowledgement.Accepted, new ReadOnlyMemory<byte>(Body)));

        public ValueTask<RecipeAcknowledgement> DeleteAsync(string recipeNamespace, string recipeId, CancellationToken cancellationToken)
            => ValueTask.FromResult(RecipeAcknowledgement.Accepted);

        public ValueTask<RecipeAcknowledgement> SelectAsync(string recipeNamespace, string recipeId, CancellationToken cancellationToken)
            => ValueTask.FromResult(RecipeAcknowledgement.Accepted);

        public ValueTask<RecipeAcknowledgement> AbortAsync(string recipeNamespace, string recipeId, CancellationToken cancellationToken)
            => ValueTask.FromResult(RecipeAcknowledgement.Accepted);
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
