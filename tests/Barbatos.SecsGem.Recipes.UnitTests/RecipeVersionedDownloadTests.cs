// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text;
using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Recipes.UnitTests;

/// <summary>
/// S20F9/F10 and S20F11/F12 - the download that sets a version, and the first rows this package
/// answers outside stream 15.
/// </summary>
/// <remarks>
/// <para>
/// <strong>Refused for being a firmer row's job, when the firmer row does less.</strong> S20F11 is
/// S15F7 with <c>RCPVER</c> added, and the refusal said stream 15's download does the job and wins
/// the tie-break. Neither half holds. A version is readable - S15F4 reports it for every recipe and
/// S15F36 for the selected one, both served - so the chapter that read this measure one row at a
/// time had already written the rule that undoes it: an addition a host can read means the cited
/// row does <em>less</em>. And the tie-break needs one row to be firmer than the other, where
/// S15F7 and S20F11 are both illustrations and name the same defined namespace item. What was left
/// holding the row out was the sentence about S9F3 for a whole stream, which is the routing-table
/// measure, retired chapters ago.
/// </para>
/// <para>
/// S20F9 comes with it, because a send needs its grant in its own stream, and the store binds the
/// version to the grant - so the two downloads cannot cross, and a stream 15 send leaves a recipe
/// with no version because a version describes the body it came with.
/// </para>
/// </remarks>
public class RecipeVersionedDownloadTests
{
    private static readonly byte[] Body = Encoding.ASCII.GetBytes("STEP 1: pump down\nSTEP 2: etch 40s\n");
    private static readonly byte[] Other = Encoding.ASCII.GetBytes("STEP 1: pump down\nSTEP 2: etch 60s\n");

    private static CancellationToken Token => RecipePair.Token;

    private static RecipeDownloadRequest Request(string space, string id, byte[] body)
        => new() { Namespace = space, Id = id, Length = (uint)body.Length };

    // ----------------------------------------------------- what a host gets for it

    [Fact(Timeout = 15_000)]
    public async Task A_stream_20_download_sets_the_version_stream_15_reports()
    {
        await using var pair = RecipePair.Start();

        pair.Store.AddNamespace("PROD");
        await pair.OpenAsync();

        var (grant, acknowledgement) = await pair.Host.DownloadAsync(
            "PROD",
            "ETCH-7",
            RecipeVersion.FromText("2.0.1"),
            Body,
            Token);

        Assert.Equal(RecipeAcknowledgement.Accepted, grant);
        Assert.Equal(RecipeAcknowledgement.Accepted, acknowledgement);

        // Over stream 20's numbers and no other: the grant and the send, in that order.
        Assert.Equal<(byte, byte)[]>([(20, 9), (20, 11)], [.. pair.Asked]);

        Assert.Equal(Body, pair.Store.Find("PROD", "ETCH-7")!.Body.ToArray());
        Assert.Equal("2.0.1", pair.Store.Version("PROD", "ETCH-7")?.ToString());

        // And readable where a host reads versions - which is the whole of why this row is served
        // and not refused: until it was, nothing a host sent could put a version there.
        var directory = await pair.Host.RequestDirectoryAsync("PROD", Token);

        Assert.Equal("2.0.1", Assert.Single(directory).Version?.ToString());

        Assert.Equal(RecipeAcknowledgement.Accepted, await pair.Host.SelectAsync("PROD", "ETCH-7", Token));
        Assert.Equal("2.0.1", (await pair.Host.RequestCurrentRecipeAsync("PROD", Token))?.Version?.ToString());
    }

    [Fact(Timeout = 15_000)]
    public async Task The_version_comes_back_as_the_item_it_was_sent_as()
    {
        await using var pair = RecipePair.Start();

        pair.Store.AddNamespace("PROD");
        await pair.OpenAsync();

        // RCPVER is undefined, so nothing here chooses its format: a host that versions its recipes
        // with a number gets a number back.
        using var asNumber = SecsItem.U4(201u);

        var (_, acknowledgement) = await pair.Host.DownloadAsync(
            "PROD",
            "ETCH-7",
            RecipeVersion.From(asNumber),
            Body,
            Token);

        Assert.Equal(RecipeAcknowledgement.Accepted, acknowledgement);

        var reported = Assert.Single(await pair.Host.RequestDirectoryAsync("PROD", Token)).Version;

        Assert.Equal(SecsFormat.U4, reported!.Format);
        Assert.Equal(201u, reported.Decode()!.GetSpan<uint>()[0]);
    }

    // ----------------------------------------------------- the grant binds the version

    [Fact(Timeout = 15_000)]
    public async Task A_send_naming_another_version_than_its_grant_is_refused_and_the_grant_stands()
    {
        await using var pair = RecipePair.Start();

        pair.Store.AddNamespace("PROD");
        await pair.OpenAsync();

        Assert.Equal(
            RecipeAcknowledgement.Accepted,
            await pair.Host.RequestDownloadAsync(Request("PROD", "ETCH-7", Body), RecipeVersion.FromText("2.0.1"), Token));

        // The namespace's rule, applied to the one thing S20F9 adds: checked at the grant and at
        // the send. RMACK has one refusal code, so the host learns only THAT - which is every
        // refusal in this stream.
        Assert.Equal(
            RecipeAcknowledgement.Rejected,
            await pair.Host.SendAsync("PROD", "ETCH-7", RecipeVersion.FromText("2.0.2"), Body, Token));

        Assert.Equal(1, pair.Store.GrantedCount);
        Assert.Null(pair.Store.Find("PROD", "ETCH-7"));

        // Kept, like a grant whose length disagreed: the host sent the wrong thing under a grant
        // that still stands, and can send the right one.
        Assert.Equal(
            RecipeAcknowledgement.Accepted,
            await pair.Host.SendAsync("PROD", "ETCH-7", RecipeVersion.FromText("2.0.1"), Body, Token));

        Assert.Equal(0, pair.Store.GrantedCount);
        Assert.Equal("2.0.1", pair.Store.Version("PROD", "ETCH-7")?.ToString());
    }

    [Fact(Timeout = 15_000)]
    public async Task The_two_downloads_do_not_cross()
    {
        await using var pair = RecipePair.Start();

        pair.Store.AddNamespace("PROD");
        await pair.OpenAsync();

        // A stream 15 grant and a stream 20 send: the send would set a version the grant never
        // named.
        Assert.Equal(
            RecipeAcknowledgement.Accepted,
            await pair.Host.RequestDownloadAsync(Request("PROD", "ETCH-7", Body), Token));

        Assert.Equal(
            RecipeAcknowledgement.Rejected,
            await pair.Host.SendAsync("PROD", "ETCH-7", RecipeVersion.FromText("2.0.1"), Body, Token));

        // And the other way round: a stream 20 grant and a stream 15 send, which would name a
        // version and set none.
        Assert.Equal(
            RecipeAcknowledgement.Accepted,
            await pair.Host.RequestDownloadAsync(Request("PROD", "CLEAN-1", Body), RecipeVersion.FromText("1.0"), Token));

        Assert.Equal(
            RecipeAcknowledgement.Rejected,
            await pair.Host.SendAsync("PROD", "CLEAN-1", Body, Token));

        Assert.Equal(0, pair.Store.Count);
        Assert.Equal(2, pair.Store.GrantedCount);
    }

    [Fact(Timeout = 15_000)]
    public async Task The_grant_refuses_what_the_stream_15_grant_refuses()
    {
        await using var pair = RecipePair.Start();

        pair.Store.AddNamespace("PROD");
        pair.Store.MaximumLength = 8;
        await pair.OpenAsync();

        var version = RecipeVersion.FromText("2.0.1");

        // A namespace nobody created, and a recipe larger than the store takes: the cheap place to
        // say no is the same place for both downloads.
        Assert.Equal(
            RecipeAcknowledgement.Rejected,
            await pair.Host.RequestDownloadAsync(Request("NOPE", "ETCH-7", [1, 2]), version, Token));

        Assert.Equal(
            RecipeAcknowledgement.Rejected,
            await pair.Host.RequestDownloadAsync(Request("PROD", "ETCH-7", Body), version, Token));

        Assert.Equal(0, pair.Store.GrantedCount);
    }

    // ----------------------------------------------------- a version describes a body

    [Fact(Timeout = 15_000)]
    public async Task A_stream_15_download_leaves_the_recipe_with_no_version()
    {
        await using var pair = RecipePair.Start();

        pair.Store.AddNamespace("PROD");
        await pair.OpenAsync();

        await pair.Host.DownloadAsync("PROD", "ETCH-7", RecipeVersion.FromText("2.0.1"), Body, Token);

        Assert.Equal("2.0.1", pair.Store.Version("PROD", "ETCH-7")?.ToString());

        // The same recipe sent again over stream 15, which carries no version. Keeping 2.0.1 would
        // report a version for bytes that are not that version, and nothing in the stream could
        // ask which.
        var (_, acknowledgement) = await pair.Host.DownloadAsync("PROD", "ETCH-7", Other, Token);

        Assert.Equal(RecipeAcknowledgement.Accepted, acknowledgement);
        Assert.Null(pair.Store.Version("PROD", "ETCH-7"));
        Assert.Null(Assert.Single(await pair.Host.RequestDirectoryAsync("PROD", Token)).Version);
    }

    // ----------------------------------------------------- what this end will not read

    [Fact(Timeout = 15_000)]
    public async Task A_stream_20_body_of_stream_15s_shape_is_refused_rather_than_misread()
    {
        await using var pair = RecipePair.Start();

        pair.Store.AddNamespace("PROD");
        await pair.OpenAsync();

        // S15F5's three items sent under S20F9's number. Read generously, the LENGTH would be taken
        // for a version and the grant would be for a recipe of nought bytes.
        using var grantReply = await pair.HostLink.SendAsync(
            new SecsMessage(20, 9, replyExpected: true)
            {
                Item = SecsItem.L(SecsItem.A("PROD"), SecsItem.A("ETCH-7"), SecsItem.U4((uint)Body.Length)),
            },
            Token);

        Assert.Equal(20, grantReply.S);
        Assert.Equal(10, grantReply.F);
        Assert.Equal((byte)RecipeAcknowledgement.Rejected, grantReply.Item!.FirstValueOrDefault<byte>());

        // And S15F7's three under S20F11's: the recipe would be taken for a version.
        using var sendReply = await pair.HostLink.SendAsync(
            new SecsMessage(20, 11, replyExpected: true)
            {
                Item = SecsItem.L(SecsItem.A("PROD"), SecsItem.A("ETCH-7"), SecsItem.B(Body)),
            },
            Token);

        Assert.Equal(12, sendReply.F);
        Assert.Equal((byte)RecipeAcknowledgement.Rejected, sendReply.Item!.FirstValueOrDefault<byte>());

        Assert.Equal(0, pair.Store.GrantedCount);
        Assert.Equal(0, pair.Store.Count);

        await RecipePair.WaitUntilAsync(
            () => pair.EquipmentLog.From(LogLevel.Warning).Count >= 2,
            "both refusals to be logged");

        Assert.Contains(pair.EquipmentLog.From(LogLevel.Warning), line => line.Contains("S20F9 arrived", StringComparison.Ordinal));
        Assert.Contains(pair.EquipmentLog.From(LogLevel.Warning), line => line.Contains("S20F11 arrived", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_store_written_before_the_row_was_served_refuses_at_the_grant()
    {
        var store = new StreamFifteenStore();

        await using var pair = RecipePair.Start(store: store);
        await pair.OpenAsync();

        // The interface's defaults refuse, so an application's own store that predates stream 20
        // says no before the recipe crosses the wire - not after, which granting and then refusing
        // the send would do.
        Assert.Equal(
            RecipeAcknowledgement.Rejected,
            await pair.Host.RequestDownloadAsync(Request("PROD", "ETCH-7", Body), RecipeVersion.FromText("2.0.1"), Token));

        Assert.Equal(
            RecipeAcknowledgement.Rejected,
            await pair.Host.SendAsync("PROD", "ETCH-7", RecipeVersion.FromText("2.0.1"), Body, Token));

        // And its stream 15 download still works, untouched by the new members.
        Assert.Equal(
            RecipeAcknowledgement.Accepted,
            (await pair.Host.DownloadAsync("PROD", "ETCH-7", Body, Token)).Acknowledgement);

        Assert.Equal(1, store.Saved);
    }

    // ----------------------------------------------------- on a disk

    [Fact(Timeout = 15_000)]
    public async Task A_file_store_writes_the_version_down_and_a_stream_15_send_takes_it_away()
    {
        using var temporary = new TempDirectory();

        var store = new RecipeFileStore(temporary.Path);
        var version = RecipeVersion.FromText("2.0.1");

        Assert.Equal(RecipeAcknowledgement.Accepted, await store.CreateNamespaceAsync("PROD", Token));
        Assert.Equal(RecipeAcknowledgement.Accepted, await store.RequestDownloadAsync(Request("PROD", "ETCH-7", Body), version, Token));

        // The file store binds it too, and writes the version file only once the send is taken.
        Assert.Equal(
            RecipeAcknowledgement.Rejected,
            await store.SaveAsync("PROD", "ETCH-7", RecipeVersion.FromText("9.9"), Body, Token));

        Assert.False(File.Exists(Path.Combine(temporary.Path, RecipeFileStore.VersionsFile)));
        Assert.Equal(RecipeAcknowledgement.Accepted, await store.SaveAsync("PROD", "ETCH-7", version, Body, Token));

        // What a host told the machine comes back: the body and the version it came with.
        var reopened = new RecipeFileStore(temporary.Path);

        Assert.Equal("2.0.1", Assert.Single((await reopened.ListRecipesAsync("PROD", Token))!).Version?.ToString());

        // And a stream 15 send takes the version away on the disk as well as in memory, so the
        // next start does not bring back a version for a body that is not that version.
        Assert.Equal(RecipeAcknowledgement.Accepted, await reopened.RequestDownloadAsync(Request("PROD", "ETCH-7", Other), Token));
        Assert.Equal(RecipeAcknowledgement.Accepted, await reopened.SaveAsync("PROD", "ETCH-7", Other, Token));

        Assert.Null(Assert.Single((await reopened.ListRecipesAsync("PROD", Token))!).Version);

        var third = new RecipeFileStore(temporary.Path);
        var entry = Assert.Single((await third.ListRecipesAsync("PROD", Token))!);

        Assert.Null(entry.Version);
        Assert.Equal((uint)Other.Length, entry.Length);
    }

    /// <summary>An application's store from before stream 20 was served: stream 15 and nothing else.</summary>
    private sealed class StreamFifteenStore : IRecipeStore
    {
        public int Saved { get; private set; }

        public ValueTask<IReadOnlyList<string>> ListNamespacesAsync(CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<string>>(["PROD"]);

        public ValueTask<RecipeAcknowledgement> CreateNamespaceAsync(string recipeNamespace, CancellationToken cancellationToken)
            => ValueTask.FromResult(RecipeAcknowledgement.Accepted);

        public ValueTask<RecipeAcknowledgement> DeleteNamespaceAsync(string recipeNamespace, CancellationToken cancellationToken)
            => ValueTask.FromResult(RecipeAcknowledgement.Accepted);

        public ValueTask<RecipeAcknowledgement> RequestDownloadAsync(RecipeDownloadRequest request, CancellationToken cancellationToken)
            => ValueTask.FromResult(RecipeAcknowledgement.Accepted);

        public ValueTask<RecipeAcknowledgement> SaveAsync(string recipeNamespace, string recipeId, ReadOnlyMemory<byte> body, CancellationToken cancellationToken)
        {
            Saved++;
            return ValueTask.FromResult(RecipeAcknowledgement.Accepted);
        }

        public ValueTask<(RecipeAcknowledgement Acknowledgement, ReadOnlyMemory<byte> Body)> LoadAsync(string recipeNamespace, string recipeId, CancellationToken cancellationToken)
            => ValueTask.FromResult((RecipeAcknowledgement.Rejected, default(ReadOnlyMemory<byte>)));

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
