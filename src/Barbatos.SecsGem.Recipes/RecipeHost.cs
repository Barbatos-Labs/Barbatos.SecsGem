// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGem.Recipes;

/// <summary>
/// The host's end of stream 15, of seven rows of stream 20 and of one of stream 19: it asks, and
/// nothing ever arrives unasked.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="HandledMessages"/> is <strong>empty</strong> and <c>AddRecipeHost</c> declares no
/// route, because every one of stream 15's twenty-seven primaries is this end's, and so are all
/// seven of the stream 20 rows this package sends - the directory with a lock column, the download
/// that carries a version, the upload that names one, the rename that moves, the lock that names
/// an owner, and the lock status - and so is stream 19's one, the directory with a time per
/// recipe. Stream 15 is the third one-way stream here, after 13 and 8, and the three packages
/// serving them are the only ones in this repository whose host half answers nothing at all.
/// </para>
/// <para>
/// <strong>Most methods return a <see cref="RecipeAcknowledgement"/> and it is quoted</strong> -
/// <c>RMACK</c> is defined, with 0 accepted, 1 rejected and 2 to 63 reserved. After three chapters
/// of acknowledgements with no table, this one needs no inference; what it still cannot do is say
/// <em>why</em> a transaction was rejected, because there is one refusal code. The one reply in
/// the stream that carries a reason is S15F44, and its reason is about a recipe's contents rather
/// than a refused transaction - see <see cref="ValidateAsync"/>.
/// </para>
/// </remarks>
public sealed class RecipeHost
{
    private readonly HsmsConnection _connection;
    private readonly ILogger _logger;

    /// <summary>Initialises the host's end over a connection.</summary>
    /// <param name="connection">The link.</param>
    /// <param name="logger">Diagnostics. <see langword="null"/> discards them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
    public RecipeHost(HsmsConnection connection, ILogger<RecipeHost>? logger = null)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _logger = logger ?? NullLogger<RecipeHost>.Instance;
    }

    /// <summary>Every primary this end answers, which is none of them.</summary>
    /// <remarks>
    /// Public so the claim can be asserted rather than left in a comment - a test does, and so
    /// does the package smoke test.
    /// </remarks>
    public static IReadOnlyList<(byte Stream, byte Function)> HandledMessages { get; } = [];

    /// <summary>Asks what namespaces the machine has - S15F1, answered by S15F2.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Them. Empty when the machine has none.</returns>
    /// <exception cref="SecsException">
    /// An entry named no namespace this end could read. A list without it would say the machine
    /// does not have that namespace.
    /// </exception>
    /// <remarks>
    /// The only primary in this package with no body at all, and the way a host finds out what is
    /// there: stream 15 has no message announcing a namespace or a recipe.
    /// </remarks>
    public async ValueTask<IReadOnlyList<string>> ListNamespacesAsync(
        CancellationToken cancellationToken = default)
    {
        using var reply = await ExchangeAsync(
            new SecsMessage(15, 1, replyExpected: true)
            {
                Name = "RecipeNamespaceRequest",
                Item = SecsItem.L(),
            },
            cancellationToken).ConfigureAwait(false);

        if (!RecipeCodec.TryReadNamespaceList(reply.Item, out var namespaces))
        {
            throw new SecsException("S15F2 listed an entry with no RCPSPEC this end could read.");
        }

        return namespaces;
    }

    /// <summary>Creates a namespace - S15F15, answered by S15F16.</summary>
    /// <param name="recipeNamespace">What to call it.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was created.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="recipeNamespace"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply carried no <c>RMACK</c>.</exception>
    public ValueTask<RecipeAcknowledgement> CreateNamespaceAsync(
        string recipeNamespace,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);

        return AcknowledgedAsync(
            15,
            "RecipeNamespaceCreateRequest",
            RecipeCodec.NamespaceBody(recipeNamespace),
            "S15F16",
            cancellationToken);
    }

    /// <summary>Deletes a namespace - S15F17, answered by S15F18.</summary>
    /// <param name="recipeNamespace">Which one.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was deleted.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="recipeNamespace"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply carried no <c>RMACK</c>.</exception>
    /// <remarks>
    /// <strong>The most destructive message in this package</strong>, because it names no recipe:
    /// one message could take a whole directory with it. <see cref="RecipeInMemoryStore"/> refuses
    /// a namespace that still holds recipes, which is that class's choice and not E5's - a machine
    /// of somebody else's may not.
    /// </remarks>
    public ValueTask<RecipeAcknowledgement> DeleteNamespaceAsync(
        string recipeNamespace,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);

        return AcknowledgedAsync(
            17,
            "RecipeNamespaceDeleteRequest",
            RecipeCodec.NamespaceBody(recipeNamespace),
            "S15F18",
            cancellationToken);
    }

    /// <summary>Asks permission to send a recipe - S15F5, answered by S15F6.</summary>
    /// <param name="request">Which namespace, what it will be called, and how large it is.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the machine will take it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="request"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply carried no <c>RMACK</c>.</exception>
    /// <remarks>
    /// Worth doing before a large recipe rather than after - and unlike stream 8's load inquire,
    /// this one names what is coming, because a recipe has a namespace and an identifier where a
    /// boot program is anonymous.
    /// </remarks>
    public ValueTask<RecipeAcknowledgement> RequestDownloadAsync(
        RecipeDownloadRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        return AcknowledgedAsync(
            5,
            "RecipeDownloadRequest",
            RecipeCodec.DownloadRequestBody(request),
            "S15F6",
            cancellationToken);
    }

    /// <summary>Sends a recipe - S15F7, answered by S15F8.</summary>
    /// <param name="recipeNamespace">Which namespace.</param>
    /// <param name="recipeId">What it is called.</param>
    /// <param name="body">The recipe. Plain bytes, because <c>PPBODY</c> is a defined <c>B</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the machine took it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="recipeNamespace"/> or <paramref name="recipeId"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply carried no <c>RMACK</c>.</exception>
    public ValueTask<RecipeAcknowledgement> SendAsync(
        string recipeNamespace,
        string recipeId,
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);

        return AcknowledgedAsync(
            7,
            "RecipeDownloadSend",
            RecipeCodec.DownloadSendBody(recipeNamespace, recipeId, body),
            "S15F8",
            cancellationToken);
    }

    /// <summary>Asks for the grant and then sends - S15F5 then S15F7.</summary>
    /// <param name="recipeNamespace">Which namespace.</param>
    /// <param name="recipeId">What it will be called.</param>
    /// <param name="body">The recipe.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>
    /// The grant, and the acknowledgement when there was one to get - <see langword="null"/> when
    /// the grant was refused, because there was no S15F7 and so no second <c>RMACK</c>.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="recipeNamespace"/> or <paramref name="recipeId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// For a caller with the whole recipe in hand and nothing to decide in between. Keep the two
    /// apart when the point is to see the grant before committing megabytes, which is what the
    /// request exists for - the same split <c>Barbatos.SecsGem.ControlPrograms</c> makes.
    /// </remarks>
    public async ValueTask<(RecipeAcknowledgement Grant, RecipeAcknowledgement? Acknowledgement)> DownloadAsync(
        string recipeNamespace,
        string recipeId,
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);

        var grant = await RequestDownloadAsync(
            new RecipeDownloadRequest
            {
                Namespace = recipeNamespace,
                Id = recipeId,
                Length = (uint)body.Length,
            },
            cancellationToken).ConfigureAwait(false);

        if (grant != RecipeAcknowledgement.Accepted)
        {
            return (grant, null);
        }

        return (grant, await SendAsync(recipeNamespace, recipeId, body, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>Asks permission to send a recipe with a version - S20F9, answered by S20F10.</summary>
    /// <param name="request">Which namespace, what it will be called, and how large it is.</param>
    /// <param name="version">The version it will be sent as - <c>RCPVER</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the machine will take it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="request"/> or <paramref name="version"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply carried no <c>RMACK</c>.</exception>
    /// <remarks>
    /// <para>
    /// <strong>Stream 20's grant</strong>, sent because its send is the only download here that
    /// sets a version - S15F7 carries none. A machine of this package's binds the version to the
    /// grant, so the send has to name the same one; send it with
    /// <see cref="SendAsync(string, string, RecipeVersion, ReadOnlyMemory{byte}, CancellationToken)"/>
    /// and not with the stream 15 send, which that grant refuses.
    /// </para>
    /// <para>
    /// A machine that does not serve stream 20 answers S9F5 and this throws on the timeout or the
    /// abort like any other unanswered primary - which is the cost of the row being another
    /// stream's number. A machine of this package's with a store written before the row was served
    /// answers Rejected here, because the store's default does.
    /// </para>
    /// </remarks>
    public ValueTask<RecipeAcknowledgement> RequestDownloadAsync(
        RecipeDownloadRequest request,
        RecipeVersion version,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(version);

        return AcknowledgedAsync(
            20,
            9,
            "RecipeDownloadRequest",
            RecipeCodec.VersionedDownloadRequestBody(request, version),
            "S20F10",
            cancellationToken);
    }

    /// <summary>Sends a recipe with a version - S20F11, answered by S20F12.</summary>
    /// <param name="recipeNamespace">Which namespace.</param>
    /// <param name="recipeId">What it is called.</param>
    /// <param name="version">The version - <c>RCPVER</c>. Goes on the wire as the item it decodes to.</param>
    /// <param name="body">The recipe.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the machine took it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="recipeNamespace"/>, <paramref name="recipeId"/> or <paramref name="version"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply carried no <c>RMACK</c>.</exception>
    /// <remarks>
    /// What a host gets for it is readable: S15F3 reports the version for every recipe and S15F35
    /// for the selected one, as the item this sent.
    /// </remarks>
    public ValueTask<RecipeAcknowledgement> SendAsync(
        string recipeNamespace,
        string recipeId,
        RecipeVersion version,
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);
        ArgumentNullException.ThrowIfNull(version);

        return AcknowledgedAsync(
            20,
            11,
            "RecipeDownloadSend",
            RecipeCodec.VersionedDownloadSendBody(recipeNamespace, recipeId, version, body),
            "S20F12",
            cancellationToken);
    }

    /// <summary>Asks for the grant and then sends, with a version - S20F9 then S20F11.</summary>
    /// <param name="recipeNamespace">Which namespace.</param>
    /// <param name="recipeId">What it will be called.</param>
    /// <param name="version">The version - <c>RCPVER</c>.</param>
    /// <param name="body">The recipe.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>
    /// The grant, and the acknowledgement when there was one to get - <see langword="null"/> when
    /// the grant was refused.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="recipeNamespace"/>, <paramref name="recipeId"/> or <paramref name="version"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <see cref="DownloadAsync(string, string, ReadOnlyMemory{byte}, CancellationToken)"/> with a
    /// version, in stream 20's two transactions instead of stream 15's.
    /// </remarks>
    public async ValueTask<(RecipeAcknowledgement Grant, RecipeAcknowledgement? Acknowledgement)> DownloadAsync(
        string recipeNamespace,
        string recipeId,
        RecipeVersion version,
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);
        ArgumentNullException.ThrowIfNull(version);

        var grant = await RequestDownloadAsync(
            new RecipeDownloadRequest
            {
                Namespace = recipeNamespace,
                Id = recipeId,
                Length = (uint)body.Length,
            },
            version,
            cancellationToken).ConfigureAwait(false);

        if (grant != RecipeAcknowledgement.Accepted)
        {
            return (grant, null);
        }

        return (grant, await SendAsync(recipeNamespace, recipeId, version, body, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>Fetches a recipe - S15F9, answered by S15F10.</summary>
    /// <param name="recipeNamespace">Which namespace.</param>
    /// <param name="recipeId">Which recipe.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>
    /// The acknowledgement and the recipe. The recipe is <see langword="null"/> when the machine
    /// refused, which <strong>it can say</strong> - S15F10 carries a code as well as a body.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="recipeNamespace"/> or <paramref name="recipeId"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">
    /// The reply carried no <c>RMACK</c>, or accepted and carried no recipe this end could read.
    /// </exception>
    /// <remarks>
    /// The contrast with stream 8 is the point: S8F6 has no acknowledgement code, so a control
    /// program the machine does not have looks exactly like a present one with an empty body and
    /// <c>Barbatos.SecsGem.ControlPrograms</c> has to advise asking the revision first. Here the
    /// machine says so.
    /// </remarks>
    public async ValueTask<(RecipeAcknowledgement Acknowledgement, Recipe? Recipe)> UploadAsync(
        string recipeNamespace,
        string recipeId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);

        using var reply = await ExchangeAsync(
            new SecsMessage(15, 9, replyExpected: true)
            {
                Name = "RecipeUploadRequest",
                Item = RecipeCodec.RecipeNameBody(recipeNamespace, recipeId),
            },
            cancellationToken).ConfigureAwait(false);

        if (!RecipeCodec.TryReadUpload(reply.Item, out var code, out var body) || code is null)
        {
            throw new SecsException("S15F10 carried no RMACK, or accepted without a recipe this end could read.");
        }

        var acknowledgement = Read(code.Value, "S15F10");

        return acknowledgement == RecipeAcknowledgement.Accepted
            ? (acknowledgement, new Recipe { Namespace = recipeNamespace, Id = recipeId, Body = body })
            : (acknowledgement, null);
    }

    /// <summary>Fetches a recipe if it is the version named - S20F13, answered by S20F14.</summary>
    /// <param name="recipeNamespace">Which namespace.</param>
    /// <param name="recipeId">Which recipe.</param>
    /// <param name="version">
    /// The version wanted - <c>RCPVER</c>. One whose bytes are empty goes out as a zero-length list,
    /// which is how a recipe with no version is asked for.
    /// </param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>
    /// The acknowledgement and the recipe, which is <see langword="null"/> when the machine refused.
    /// </returns>
    /// <exception cref="ArgumentNullException">Any argument is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">
    /// The reply carried no <c>RMACK</c>, or accepted and carried no recipe this end could read.
    /// </exception>
    /// <remarks>
    /// <para>
    /// <strong>Accepted is what says the version matched</strong>, because S20F14 is S15F10's body
    /// and does not echo the version back. Both stores in this package hand the recipe over only
    /// when the version they hold is the one named - see
    /// <see cref="IRecipeStore.LoadAsync(string, string, RecipeVersion, CancellationToken)"/> - so
    /// a refusal means the recipe is missing <em>or</em> holds another version, and <c>RMACK</c>'s
    /// one refusal code cannot say which. S15F4's version column can.
    /// </para>
    /// <para>
    /// The same question as <see cref="UploadAsync(string, string, CancellationToken)"/> with one
    /// more condition on the answer, which is the point of asking it: a host that downloaded
    /// version 2 and wants to know the machine still runs version 2 learns that and gets the bytes
    /// in one transaction.
    /// </para>
    /// </remarks>
    public async ValueTask<(RecipeAcknowledgement Acknowledgement, Recipe? Recipe)> UploadAsync(
        string recipeNamespace,
        string recipeId,
        RecipeVersion version,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);
        ArgumentNullException.ThrowIfNull(version);

        using var reply = await ExchangeAsync(
            new SecsMessage(20, 13, replyExpected: true)
            {
                Name = "RecipeUploadRequest",
                Item = RecipeCodec.VersionedUploadRequestBody(recipeNamespace, recipeId, version),
            },
            cancellationToken).ConfigureAwait(false);

        if (!RecipeCodec.TryReadUpload(reply.Item, out var code, out var body) || code is null)
        {
            throw new SecsException("S20F14 carried no RMACK, or accepted without a recipe this end could read.");
        }

        var acknowledgement = Read(code.Value, "S20F14");

        return acknowledgement == RecipeAcknowledgement.Accepted
            ? (acknowledgement, new Recipe { Namespace = recipeNamespace, Id = recipeId, Body = body })
            : (acknowledgement, null);
    }

    /// <summary>Deletes a recipe - S15F13, answered by S15F14.</summary>
    /// <param name="recipeNamespace">Which namespace.</param>
    /// <param name="recipeId">Which recipe.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was deleted.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="recipeNamespace"/> or <paramref name="recipeId"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply carried no <c>RMACK</c>.</exception>
    public ValueTask<RecipeAcknowledgement> DeleteAsync(
        string recipeNamespace,
        string recipeId,
        CancellationToken cancellationToken = default)
        => NamedAsync(13, "RecipeDeleteRequest", "S15F14", recipeNamespace, recipeId, cancellationToken);

    /// <summary>Renames a recipe - S15F19, answered by S15F20.</summary>
    /// <param name="recipeNamespace">Which namespace. A rename stays inside it.</param>
    /// <param name="recipeId">What it is called now.</param>
    /// <param name="newRecipeId">What to call it - <c>RCPIDNEW</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was renamed.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply carried no <c>RMACK</c>.</exception>
    /// <remarks>
    /// <para>
    /// <strong>One namespace, two identifiers</strong>, because S15F19 carries one <c>RCPSPEC</c>
    /// where S15F21 carries two. Moving a recipe between namespaces in stream 15 is
    /// <see cref="CopyAsync"/> and then <see cref="DeleteAsync"/>, two transactions; stream 20 does it
    /// in one, at <see cref="MoveAsync"/>.
    /// </para>
    /// <para>
    /// <c>RCPIDNEW</c> is undefined and this package carries it anyway, because its two readings
    /// agree: it extends the <c>RCPID</c> beside it in the body, and it is an exact anagram of the
    /// dictionary's unused <c>RCPNEWID</c>, and <strong>both are an <c>A[n]</c></strong>. The
    /// refusal this replaced said a library choosing a spelling would be correcting the source -
    /// true, and it puts no byte in doubt, because a SECS-II body is positional and the names
    /// never travel.
    /// </para>
    /// </remarks>
    public ValueTask<RecipeAcknowledgement> RenameAsync(
        string recipeNamespace,
        string recipeId,
        string newRecipeId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);
        ArgumentNullException.ThrowIfNull(newRecipeId);

        return AcknowledgedAsync(
            19,
            "RecipeRenameRequest",
            RecipeCodec.RenameBody(recipeNamespace, recipeId, newRecipeId),
            "S15F20",
            cancellationToken);
    }

    /// <summary>Copies a recipe - S15F21, answered by S15F22.</summary>
    /// <param name="sourceNamespace">Which namespace to copy from - <c>RCPSPEC</c>.</param>
    /// <param name="sourceId">Which recipe - <c>RCPID</c>.</param>
    /// <param name="destinationNamespace">Which namespace to copy into - <c>RCPSPECDST</c>. May be the source's.</param>
    /// <param name="destinationId">What to call the copy - <c>RCPIDDST</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was copied.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply carried no <c>RMACK</c>.</exception>
    /// <remarks>
    /// <para>
    /// <strong>The copy never leaves the machine</strong>, which is the point of having it: a host
    /// that wanted a second copy of a ten-megabyte recipe in another namespace would otherwise
    /// upload it and download it again.
    /// </para>
    /// <para>
    /// Both undefined names here extend a defined name two positions earlier in the same body, and
    /// <strong>neither has a competing definition anywhere in the reference</strong> - which makes
    /// this the firmest of this package's three inferences, firmer than the rename, where an unused
    /// anagram at least exists to argue with.
    /// </para>
    /// </remarks>
    public ValueTask<RecipeAcknowledgement> CopyAsync(
        string sourceNamespace,
        string sourceId,
        string destinationNamespace,
        string destinationId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sourceNamespace);
        ArgumentNullException.ThrowIfNull(sourceId);
        ArgumentNullException.ThrowIfNull(destinationNamespace);
        ArgumentNullException.ThrowIfNull(destinationId);

        return AcknowledgedAsync(
            21,
            "RecipeCopyRequest",
            RecipeCodec.CopyBody(sourceNamespace, sourceId, destinationNamespace, destinationId),
            "S15F22",
            cancellationToken);
    }

    /// <summary>Renames a recipe and moves it to another namespace, in one step - S20F15, answered by S20F16.</summary>
    /// <param name="sourceNamespace">Which namespace it is in - <c>RCPSPEC</c>.</param>
    /// <param name="sourceId">What it is called - <c>RCPID</c>.</param>
    /// <param name="destinationNamespace">Which namespace it goes to - <c>NEWRCPSPEC</c>. May be the source's.</param>
    /// <param name="destinationId">What it will be called - <c>NEWRCPID</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was moved.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply carried no <c>RMACK</c>.</exception>
    /// <remarks>
    /// <para>
    /// <strong>What this buys over <see cref="CopyAsync"/> and <see cref="DeleteAsync"/> is one
    /// answer.</strong> Two transactions can stop halfway - a locked recipe copies, because a copy
    /// is a read, and then refuses the delete - and leave the host holding two recipes it meant to
    /// be one. Here <see cref="RecipeAcknowledgement.Accepted"/> means the recipe has the new name
    /// and not the old, and <see cref="RecipeAcknowledgement.Rejected"/> means nothing changed:
    /// against a machine of this package's that is a guarantee, because both shipped stores move in
    /// one step or not at all, exactly as they rename.
    /// </para>
    /// <para>
    /// <c>RMACK</c> still has one refusal code, so a refusal does not say <em>why</em> - a lock, a
    /// taken name and a destination namespace that does not exist all answer Rejected, as they do
    /// at S15F20 and S15F22. A host that needs to know asks S20F25 for the lock and S15F3 for the
    /// names.
    /// </para>
    /// <para>
    /// A machine that does not serve stream 20 answers S9F5 and this throws on the timeout or the
    /// abort; one of this package's with a store written before the row was served answers
    /// Rejected, the store's default.
    /// </para>
    /// </remarks>
    public ValueTask<RecipeAcknowledgement> MoveAsync(
        string sourceNamespace,
        string sourceId,
        string destinationNamespace,
        string destinationId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sourceNamespace);
        ArgumentNullException.ThrowIfNull(sourceId);
        ArgumentNullException.ThrowIfNull(destinationNamespace);
        ArgumentNullException.ThrowIfNull(destinationId);

        return AcknowledgedAsync(
            20,
            15,
            "RecipeRenameMoveRequest",
            RecipeCodec.MoveBody(sourceNamespace, sourceId, destinationNamespace, destinationId),
            "S20F16",
            cancellationToken);
    }

    /// <summary>Locks a recipe - S15F23, answered by S15F24.</summary>
    /// <param name="recipeNamespace">Which namespace.</param>
    /// <param name="recipeId">Which recipe.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>
    /// Whether it was locked, and the token to release it with. The token is
    /// <see langword="null"/> when the machine refused, and - with a warning in the log - when it
    /// accepted and sent none.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="recipeNamespace"/> or <paramref name="recipeId"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply carried no <c>RMACK</c>.</exception>
    /// <remarks>
    /// <para>
    /// <strong>Keep the token.</strong> S15F25 is the only way to release the lock and it has to
    /// carry the token back. Stream 15 has no message that asks what locks a machine is holding;
    /// stream 20 has one, <see cref="RequestLockStatusAsync"/>, and its reply carries the token - so
    /// a host that lost one can ask a machine that serves S20F25. One that does not answers S9F5,
    /// and the recipe stays locked until somebody walks over to it.
    /// </para>
    /// <para>
    /// <strong>What a lock prevents is the machine's business.</strong> E5 defines the transaction
    /// and says nothing about what it stops; <see cref="RecipeInMemoryStore"/> refuses a download,
    /// a delete and a rename while a recipe is locked, and another machine may not. There is
    /// nothing on the wire that says which.
    /// </para>
    /// </remarks>
    public async ValueTask<(RecipeAcknowledgement Acknowledgement, RecipeLockToken? Token)> LockAsync(
        string recipeNamespace,
        string recipeId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);

        using var reply = await ExchangeAsync(
            new SecsMessage(15, 23, replyExpected: true)
            {
                Name = "RecipeLockRequest",
                Item = RecipeCodec.RecipeNameBody(recipeNamespace, recipeId),
            },
            cancellationToken).ConfigureAwait(false);

        if (!RecipeCodec.TryReadLockReply(reply.Item, out var code, out var token) || code is null)
        {
            throw new SecsException("S15F24 carried no RMACK.");
        }

        var acknowledgement = Read(code.Value, "S15F24");

        if (acknowledgement != RecipeAcknowledgement.Accepted)
        {
            return (acknowledgement, null);
        }

        if (token is null)
        {
            _logger.LogWarning(
                "S15F24 accepted the lock on {Namespace}/{Id} and carried no RCPLOCKID, so there is nothing to release it with.",
                recipeNamespace,
                recipeId);
        }

        // The token is already copied out of the reply - RecipeLockToken keeps its own bytes -
        // so it outlives the message this using block is about to release.
        return (acknowledgement, token);
    }

    /// <summary>Releases a lock - S15F25, answered by S15F26.</summary>
    /// <param name="recipeNamespace">Which namespace.</param>
    /// <param name="recipeId">Which recipe.</param>
    /// <param name="token">The token either <c>LockAsync</c> handed back - S15F24's or S20F22's, which are one kind of token.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was released.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply carried no <c>RMACK</c>.</exception>
    /// <remarks>
    /// The token goes back out as the item it came in, which is what makes carrying an undefined
    /// name safe here: the machine that minted it is the only end that has to understand it. There
    /// is no code for "wrong token" - S15F26 carries one <c>RMACK</c> - so a refusal here is a
    /// plain no.
    /// </remarks>
    public ValueTask<RecipeAcknowledgement> UnlockAsync(
        string recipeNamespace,
        string recipeId,
        RecipeLockToken token,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);
        ArgumentNullException.ThrowIfNull(token);

        return AcknowledgedAsync(
            25,
            "RecipeUnlockRequest",
            RecipeCodec.UnlockBody(recipeNamespace, recipeId, token),
            "S15F26",
            cancellationToken);
    }

    /// <summary>Locks a recipe and says who is taking the lock - S20F21, answered by S20F22.</summary>
    /// <param name="recipeNamespace">Which namespace - <c>RCPSPEC</c>.</param>
    /// <param name="recipeId">Which recipe - <c>RCPID</c>.</param>
    /// <param name="owner">Who - <c>OWNERID</c>, sent as the item it is given as.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>
    /// Whether it was locked, and the token to release it with - <see langword="null"/> when the
    /// machine refused, as <see cref="LockAsync(string, string, CancellationToken)"/>'s is.
    /// </returns>
    /// <exception cref="ArgumentNullException">Any argument is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply carried no <c>RMACK</c>.</exception>
    /// <remarks>
    /// <para>
    /// <strong>S15F23 with a name on it</strong>, and the name is what makes it a different row:
    /// <see cref="RequestLockStatusAsync"/> reads it back, so a host - this one after a restart, or
    /// another one - can see whose lock it is. <c>OWNERID</c> is undefined and this method picks no
    /// reading of it: send whichever item the far end expects, and the machine stores what arrives.
    /// </para>
    /// <para>
    /// <strong>Release it with <see cref="UnlockAsync"/></strong>, which is S15F25. Stream 20's own
    /// unlock, S20F23, is S15F25 item for item and is not served here - one transaction, one row.
    /// </para>
    /// </remarks>
    public async ValueTask<(RecipeAcknowledgement Acknowledgement, RecipeLockToken? Token)> LockAsync(
        string recipeNamespace,
        string recipeId,
        SecsItem owner,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);
        ArgumentNullException.ThrowIfNull(owner);

        using var reply = await ExchangeAsync(
            new SecsMessage(20, 21, replyExpected: true)
            {
                Name = "RecipeLockRequest",
                Item = RecipeCodec.OwnedLockBody(recipeNamespace, recipeId, owner),
            },
            cancellationToken).ConfigureAwait(false);

        if (!RecipeCodec.TryReadLockReply(reply.Item, out var code, out var token) || code is null)
        {
            throw new SecsException("S20F22 carried no RMACK.");
        }

        var acknowledgement = Read(code.Value, "S20F22");

        if (acknowledgement != RecipeAcknowledgement.Accepted)
        {
            return (acknowledgement, null);
        }

        if (token is null)
        {
            _logger.LogWarning(
                "S20F22 accepted the lock on {Namespace}/{Id} and carried no LOCKID, so there is nothing to release it with.",
                recipeNamespace,
                recipeId);
        }

        return (acknowledgement, token);
    }

    /// <summary>Asks whether a recipe is locked, by whom and with what - S20F25, answered by S20F26.</summary>
    /// <param name="recipeNamespace">Which namespace - <c>RCPSPEC</c>.</param>
    /// <param name="recipeId">Which recipe - <c>RCPID</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>
    /// The status, or <see langword="null"/> when the machine has no such recipe, keeps no locks it
    /// will report, or could not read the request - S20F26 has no acknowledgement item, so the
    /// three are one zero-length body. Its <see cref="RecipeLockStatus.Owner"/> is a copy and the
    /// caller's to dispose.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="recipeNamespace"/> or <paramref name="recipeId"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply carried something, and it did not start with a <c>BOOLEAN</c>.</exception>
    /// <remarks>
    /// <para>
    /// <strong>The question stream 15 never asks</strong>, and the way back from a lost token: the
    /// reply carries <c>LOCKID</c>, which <see cref="UnlockAsync"/> takes as it is. A host that
    /// restarted holding a lock asks here, checks the owner is its own, and releases it.
    /// </para>
    /// <para>
    /// <c>RCPLOCK</c> is read as a <c>BOOLEAN</c>, the RCP family's format for a flag - and only
    /// as one: a first item of any other format is not a lock state this library will choose a
    /// meaning for, and it is not a machine without the recipe either, so it throws.
    /// </para>
    /// </remarks>
    public async ValueTask<RecipeLockStatus?> RequestLockStatusAsync(
        string recipeNamespace,
        string recipeId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);

        using var reply = await ExchangeAsync(
            new SecsMessage(20, 25, replyExpected: true)
            {
                Name = "RecipeLockStatusRequest",
                Item = RecipeCodec.RecipeNameBody(recipeNamespace, recipeId),
            },
            cancellationToken).ConfigureAwait(false);

        if (reply.Item is null or { Count: 0 })
        {
            return null;
        }

        return RecipeCodec.ReadLockStatus(reply.Item)
            ?? throw new SecsException("S20F26 did not start with a RCPLOCK this end could read.");
    }

    /// <summary>Selects a recipe for the next run - S15F31, answered by S15F32.</summary>
    /// <param name="recipeNamespace">Which namespace.</param>
    /// <param name="recipeId">Which recipe.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was selected.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="recipeNamespace"/> or <paramref name="recipeId"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply carried no <c>RMACK</c>.</exception>
    /// <remarks>
    /// One of the two pairs here outside the function range stream 19 shares with this stream, so
    /// one of the two a reader cannot get wrong by picking the wrong standard.
    /// </remarks>
    public ValueTask<RecipeAcknowledgement> SelectAsync(
        string recipeNamespace,
        string recipeId,
        CancellationToken cancellationToken = default)
        => NamedAsync(31, "RecipeSelectRequest", "S15F32", recipeNamespace, recipeId, cancellationToken);

    /// <summary>Asks which recipe of a namespace is selected - S15F35, answered by S15F36.</summary>
    /// <param name="recipeNamespace">Which namespace - <c>RCPSPEC</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>
    /// The selected recipe's identifier and its version, or <see langword="null"/> when nothing is
    /// selected in that namespace.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="recipeNamespace"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply carried something, and no <c>RCPID</c> this end could read.</exception>
    /// <remarks>
    /// <para>
    /// <strong>The read-back of <see cref="SelectAsync"/>, and the only one this stream has.</strong>
    /// A host that restarts has no record of what the machine is set up to run, and sending S15F31
    /// again would change the selection rather than report it - the argument that served S6F27 for
    /// S2F35's link table and S7F35 for the formatted programs' directory.
    /// </para>
    /// <para>
    /// <strong>No exception for a body that carries nothing</strong>: S15F36 has no <c>RMACK</c> to be missing, so a zero-length body is an answer rather
    /// than a fault - it is how the row says nothing is selected. A machine that could not read the
    /// request answers the same way and logs it at its own end, which is the shape of every reply
    /// in this repository with no acknowledgement item in it.
    /// </para>
    /// <para>
    /// The version comes back as <see cref="RecipeVersion"/>: <c>RCPVER</c> is undefined and is
    /// carried untouched. <see langword="null"/> means the machine sent none, which a store that
    /// keeps no versions does - a different fact from nothing being selected, and a different body.
    /// </para>
    /// </remarks>
    public async ValueTask<(string RecipeId, RecipeVersion? Version)?> RequestCurrentRecipeAsync(
        string recipeNamespace,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);

        using var reply = await ExchangeAsync(
            new SecsMessage(15, 35, replyExpected: true)
            {
                Name = "CurrentRecipeRequest",
                Item = SecsItem.A(recipeNamespace).Named("RCPSPEC"),
            },
            cancellationToken).ConfigureAwait(false);

        if (reply.Item is null or { Count: 0 })
        {
            return null;
        }

        if (!RecipeCodec.TryReadCurrentReply(reply.Item, out var recipeId, out var version) || recipeId is null)
        {
            throw new SecsException("S15F36 did not start with a RCPID this end could read.");
        }

        if (recipeId.Length == 0)
        {
            // An identifier that is there and empty is a machine saying something this row has no
            // way to mean. Logged rather than returned as a selection called "", because a host
            // acting on that would ask about a recipe nobody has.
            _logger.LogWarning("S15F36 carried an empty RCPID, which is neither a selection nor nothing selected.");

            return null;
        }

        return (recipeId, version);
    }

    /// <summary>Asks which recipes a namespace holds - S15F3, answered by S15F4.</summary>
    /// <param name="recipeNamespace">Which namespace - <c>RCPSPEC</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>One entry per recipe, which is empty when the namespace is unknown or has none.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="recipeNamespace"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">
    /// The reply was not a directory, or an entry in it named no recipe, or an attribute of it had no name or no value. A directory without it
    /// would say the namespace does not hold that recipe, and nobody said so.
    /// </exception>
    /// <remarks>
    /// <para>
    /// <strong>Empty covers three answers</strong>, because S15F4 carries no acknowledgement item:
    /// a namespace with no recipes, a namespace the machine does not have, and a machine that
    /// serves no directory at all. <see cref="ListNamespacesAsync"/> is what tells a host which
    /// namespaces exist, and the equipment logs which of the three it answered.
    /// </para>
    /// <para>
    /// <strong>The entries outlive the reply, and that costs a copy per attribute value.</strong>
    /// A payload of <see cref="SecsCodecOptions.PooledPayloadThreshold"/> bytes or more is decoded
    /// into a buffer the codec hands back to its pool when the message is disposed, so an item read
    /// straight out of a reply is only safe while the reply is. A directory is a thing to hold, so
    /// every value here is decoded afresh and is the caller's to dispose.
    /// </para>
    /// </remarks>
    public async ValueTask<IReadOnlyList<RecipeDirectoryEntry>> RequestDirectoryAsync(
        string recipeNamespace,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);

        using var reply = await ExchangeAsync(
            new SecsMessage(15, 3, replyExpected: true)
            {
                Name = "RecipeDirectoryRequest",
                Item = RecipeCodec.NamespaceBody(recipeNamespace),
            },
            cancellationToken).ConfigureAwait(false);

        if (!RecipeCodec.TryReadDirectoryReply(reply.Item, out var entries))
        {
            throw new SecsException("S15F4 listed an entry this end could not read, or was not a directory.");
        }

        return entries;
    }

    /// <summary>Asks which recipes a namespace holds and whether each is locked - S20F3, answered by S20F4.</summary>
    /// <param name="recipeNamespace">Which namespace - <c>RCPSPEC</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>
    /// One entry per recipe, with <see cref="RecipeDirectoryEntry.IsLocked"/> filled in where the
    /// machine said. Empty under the same three conditions as <see cref="RequestDirectoryAsync"/>.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="recipeNamespace"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">Under the same conditions as <see cref="RequestDirectoryAsync"/>.</exception>
    /// <remarks>
    /// <para>
    /// <see cref="RequestDirectoryAsync"/> with <c>RCPLOCK</c> after the length, and nothing else -
    /// the same request, the same nesting, the same copies. Use this one where the machine serves
    /// stream 20: a whole namespace's locks in one transaction, where
    /// <see cref="RequestLockStatusAsync"/> asks one recipe and says whose lock it is.
    /// </para>
    /// <para>
    /// <see cref="RecipeDirectoryEntry.IsLocked"/> is <see langword="null"/> for a row whose flag
    /// was zero-length or not a <c>BOOLEAN</c> - a machine that did not say, which is not the
    /// same as <see langword="false"/>.
    /// </para>
    /// </remarks>
    public async ValueTask<IReadOnlyList<RecipeDirectoryEntry>> RequestDirectoryWithLocksAsync(
        string recipeNamespace,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);

        using var reply = await ExchangeAsync(
            new SecsMessage(20, 3, replyExpected: true)
            {
                Name = "RecipeDirectoryRequest",
                Item = RecipeCodec.NamespaceBody(recipeNamespace),
            },
            cancellationToken).ConfigureAwait(false);

        if (!RecipeCodec.TryReadDirectoryReply(reply.Item, out var entries, withLock: true))
        {
            throw new SecsException("S20F4 listed an entry this end could not read, or was not a directory.");
        }

        return entries;
    }

    /// <summary>Asks which recipes a namespace holds and when each body was stored - S19F3, answered by S19F4.</summary>
    /// <param name="recipeNamespace">Which namespace - <c>RCPNS</c>, written as <c>RCPSPEC</c> is.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>
    /// One entry per recipe, with its version and its time where the machine said. Empty under the
    /// same three conditions as <see cref="RequestDirectoryAsync"/>, because S19F4 carries no
    /// acknowledgement item either.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="recipeNamespace"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">
    /// The reply was not a directory, or an entry in it named no recipe. A directory without it
    /// would say the namespace does not hold that recipe, and nobody said so.
    /// </exception>
    /// <remarks>
    /// <para>
    /// <strong>The one stream 19 row this package sends</strong>, and the only directory in the
    /// reference with a time per recipe - which is why it is here: it was refused as a duplicate of
    /// S15F3, and S15F4 has no time to report. It carries no length and no attributes, so it is
    /// not a replacement for <see cref="RequestDirectoryAsync"/> and the entries are a type of
    /// their own; see <see cref="RecipeTimedDirectoryEntry"/>.
    /// </para>
    /// <para>
    /// A machine that does not serve stream 19 answers S9F5, which throws on this side. A
    /// <c>TIME</c> in none of the forms this end reads is logged and comes back
    /// <see langword="null"/>, as one the machine did not send does.
    /// </para>
    /// </remarks>
    public async ValueTask<IReadOnlyList<RecipeTimedDirectoryEntry>> RequestDirectoryWithTimesAsync(
        string recipeNamespace,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);

        using var reply = await ExchangeAsync(
            new SecsMessage(19, 3, replyExpected: true)
            {
                Name = "RecipeDirectoryRequest",
                Item = RecipeCodec.NamespaceBody(recipeNamespace).Named("RCPNS"),
            },
            cancellationToken).ConfigureAwait(false);

        if (!RecipeCodec.TryReadTimedDirectoryReply(reply.Item, out var entries, out var unreadableTimes))
        {
            throw new SecsException("S19F4 listed an entry this end could not read, or was not a directory.");
        }

        if (unreadableTimes > 0)
        {
            _logger.LogWarning(
                "S19F4 carried {Count} TIME value(s) in no form this end reads; those recipes are reported with no time.",
                unreadableTimes);
        }

        return entries;
    }

    /// <summary>Reads one attribute of a recipe - S15F27, answered by S15F28.</summary>
    /// <param name="recipeNamespace">Which namespace - <c>RCPSPEC</c>.</param>
    /// <param name="recipeId">Which recipe - <c>RCPID</c>.</param>
    /// <param name="attributeName">Which attribute - <c>RCPATTRNAME</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>
    /// The value as a copy of the item it arrived as, or <see langword="null"/> when there is none.
    /// The item is the caller's to dispose.
    /// </returns>
    /// <exception cref="ArgumentNullException">Any argument is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply carried something, and it was not a name and a value, or it was another attribute's.</exception>
    /// <remarks>
    /// <para>
    /// The value is handed back as the <see cref="SecsItem"/> that arrived, because that is what
    /// let the row be served at all: <c>RCPATTRVAL</c> has two candidate readings - an <c>A[n]</c>
    /// from the RCP family's own <c>RCPATTRDATA</c> and an <c>L[n]</c> from E39's <c>ATTRDATA</c> -
    /// and a SECS-II item carries its own format, so neither has to be chosen.
    /// </para>
    /// <para>
    /// A zero-length value is how S15F28 says there is no such attribute, since the row carries no
    /// acknowledgement item. This method reports that as <see langword="null"/> rather than as an
    /// empty list, so a host can tell "nothing set" from "set to an empty list" - which a host
    /// that set one would otherwise have no way to do.
    /// </para>
    /// </remarks>
    public async ValueTask<SecsItem?> RequestAttributeAsync(
        string recipeNamespace,
        string recipeId,
        string attributeName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);
        ArgumentNullException.ThrowIfNull(attributeName);

        using var reply = await ExchangeAsync(
            new SecsMessage(15, 27, replyExpected: true)
            {
                Name = "RecipeAttributeGetRequest",
                Item = RecipeCodec.AttributeGetBody(recipeNamespace, recipeId, attributeName),
            },
            cancellationToken).ConfigureAwait(false);

        return ReadAttribute(reply, "S15F28", attributeName);
    }

    /// <summary>Sets one attribute of a recipe - S15F29, answered by S15F30.</summary>
    /// <param name="recipeNamespace">Which namespace - <c>RCPSPEC</c>.</param>
    /// <param name="recipeId">Which recipe - <c>RCPID</c>.</param>
    /// <param name="attributeName">Which attribute - <c>RCPATTRNAME</c>.</param>
    /// <param name="value">The value - <c>RCPATTRVAL</c>, sent as the item it is given as.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was set.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply carried no <c>RMACK</c>.</exception>
    public async ValueTask<RecipeAcknowledgement> SetAttributeAsync(
        string recipeNamespace,
        string recipeId,
        string attributeName,
        SecsItem value,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);
        ArgumentNullException.ThrowIfNull(attributeName);
        ArgumentNullException.ThrowIfNull(value);

        using var reply = await ExchangeAsync(
            new SecsMessage(15, 29, replyExpected: true)
            {
                Name = "RecipeAttributeSetRequest",
                Item = RecipeCodec.AttributeSetBody(recipeNamespace, recipeId, attributeName, value),
            },
            cancellationToken).ConfigureAwait(false);

        var code = RecipeCodec.ReadCode(reply.Item)
            ?? throw new SecsException("S15F30 carried no RMACK.");

        return Read(code, "S15F30");
    }

    /// <summary>Asks whether a recipe is there - S15F37, answered by S15F38.</summary>
    /// <param name="recipeNamespace">Which namespace - <c>RCPSPEC</c>.</param>
    /// <param name="recipeId">Which recipe - <c>RCPID</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the machine says it has it.</returns>
    /// <exception cref="ArgumentNullException">Either argument is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply carried something, and it was not a <c>BOOLEAN</c>.</exception>
    /// <remarks>
    /// <para>
    /// The cheap question where S15F3 is the whole directory. <c>RCPEXIST</c> is undefined and goes
    /// out as a <c>BOOLEAN</c>, read off the fifteen the reference defines - every one of them a
    /// yes-or-no flag, three of them the recipe family's own that no row names.
    /// </para>
    /// <para>
    /// <see langword="false"/> is the machine saying so, or saying nothing at all. A body that is
    /// there and is not a <c>BOOLEAN</c> used to be <see langword="false"/> too, and a host told a
    /// recipe is not there sends it.
    /// </para>
    /// </remarks>
    public async ValueTask<bool> RequestExistenceAsync(
        string recipeNamespace,
        string recipeId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);

        using var reply = await ExchangeAsync(
            new SecsMessage(15, 37, replyExpected: true)
            {
                Name = "RecipeExistenceRequest",
                Item = RecipeCodec.RecipeNameBody(recipeNamespace, recipeId),
            },
            cancellationToken).ConfigureAwait(false);

        return RecipeCodec.ReadExistenceReply(reply.Item)
            ?? throw new SecsException("S15F38 did not carry a RCPEXIST this end could read.");
    }

    /// <summary>Asks how much recipe a namespace can still take - S15F39, answered by S15F40.</summary>
    /// <param name="recipeNamespace">Which namespace - <c>RCPSPEC</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>
    /// The space, or <see langword="null"/> when the machine reported none - a namespace it does not
    /// have, or a store keeping no account of space.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="recipeNamespace"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply carried something, and it was not two numbers.</exception>
    /// <remarks>
    /// <para>
    /// <strong>Both figures count bytes of recipe body, which is what <c>LENGTH</c> counts</strong>,
    /// so <see cref="RecipeNamespaceSpace.Available"/> is compared with the length about to be
    /// declared to <see cref="DownloadAsync(string, string, ReadOnlyMemory{byte}, CancellationToken)"/>.
    /// A machine running either store this package ships grants a download no larger than that, unless it refuses
    /// for another reason - and <c>RMACK</c> cannot say which, so a refused download that fitted was
    /// refused for something else.
    /// </para>
    /// <para>
    /// <see langword="null"/> is the zero-length body and nothing else. A body in no shape this end
    /// reads throws, because the machine did report a space.
    /// </para>
    /// </remarks>
    public async ValueTask<RecipeNamespaceSpace?> RequestSpaceAsync(
        string recipeNamespace,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);

        using var reply = await ExchangeAsync(
            new SecsMessage(15, 39, replyExpected: true)
            {
                Name = "RecipeNamespaceSpaceRequest",
                Item = RecipeCodec.NamespaceBody(recipeNamespace),
            },
            cancellationToken).ConfigureAwait(false);

        var space = RecipeCodec.ReadSpaceReply(reply.Item, out var unreadable);

        if (unreadable)
        {
            throw new SecsException("S15F40 did not carry two numbers.");
        }

        return space;
    }

    /// <summary>Sets whether a recipe is selected automatically - S15F41, answered by S15F42.</summary>
    /// <param name="recipeNamespace">Which namespace - <c>RCPSPEC</c>.</param>
    /// <param name="recipeId">Which recipe - <c>RCPID</c>.</param>
    /// <param name="automatic">The flag - <c>AUTOSEL</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was set.</returns>
    /// <exception cref="ArgumentNullException">Either identifier is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply carried no <c>RMACK</c>.</exception>
    /// <remarks>
    /// <c>AUTOSEL</c> is <c>RCPEXIST</c>'s case and goes out the same way. <strong>What the flag
    /// means is the machine's own business</strong>: E5 defines the transaction and never says when
    /// an auto-selected recipe would be selected, so a store records it and nothing in this package
    /// acts on it - the recipe lock's position, where every consequence is the store's invention.
    /// </remarks>
    public async ValueTask<RecipeAcknowledgement> SetAutoSelectAsync(
        string recipeNamespace,
        string recipeId,
        bool automatic,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);

        using var reply = await ExchangeAsync(
            new SecsMessage(15, 41, replyExpected: true)
            {
                Name = "RecipeAutoSelectRequest",
                Item = RecipeCodec.AutoSelectBody(recipeNamespace, recipeId, automatic),
            },
            cancellationToken).ConfigureAwait(false);

        var code = RecipeCodec.ReadCode(reply.Item)
            ?? throw new SecsException("S15F42 carried no RMACK.");

        return Read(code, "S15F42");
    }

    /// <summary>Asks the machine whether a recipe is valid - S15F43, answered by S15F44.</summary>
    /// <param name="recipeNamespace">Which namespace - <c>RCPSPEC</c>.</param>
    /// <param name="recipeId">Which recipe - <c>RCPID</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The verdict, and the attributes the machine named beside it.</returns>
    /// <exception cref="ArgumentNullException">Either argument is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply carried no <c>VALACK</c>.</exception>
    /// <remarks>
    /// <para>
    /// <strong>Valid means the machine confirmed it, and nothing else does.</strong>
    /// <c>VALACK</c> is undefined, and an untabled acknowledgement reads zero as accepted off the
    /// reference's tabled <c>*ACK</c> items; its anagram <c>VLAACK</c>, defined at S2F46 with 0
    /// "match confirmed" and 1 "mismatch detected", says the same about zero. So that is
    /// <see cref="RecipeValidation.IsValid"/>, and a machine with no rules - or no such recipe -
    /// sends 1 and no names. A host cannot tell those from a recipe that failed, and should not
    /// try: neither is a confirmation.
    /// </para>
    /// <para>
    /// What validation checks is the machine's own and the names are its reason, so read them as a
    /// message for whoever fixes the recipe rather than as a vocabulary - this package sends what
    /// the machine's validator gave it and checks none of them against the recipe's attributes.
    /// </para>
    /// </remarks>
    public async ValueTask<RecipeValidation> ValidateAsync(
        string recipeNamespace,
        string recipeId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);

        using var reply = await ExchangeAsync(
            new SecsMessage(15, 43, replyExpected: true)
            {
                Name = "RecipeValidateRequest",
                Item = RecipeCodec.RecipeNameBody(recipeNamespace, recipeId),
            },
            cancellationToken).ConfigureAwait(false);

        var validation = RecipeCodec.ReadValidationReply(reply.Item, out var code)
            ?? throw new SecsException("S15F44 carried no VALACK.");

        if (code > 1)
        {
            // Neither route names it: VLAACK's table stops at 1, and the family says only that it
            // is not zero. Not valid, and the code goes to the log.
            _logger.LogInformation(
                "S15F44 for {Namespace}/{Id} carried VALACK {Code}, which neither reading names; taken as not valid.",
                recipeNamespace,
                recipeId,
                code);
        }

        return validation;
    }

    /// <summary>Records who owns a recipe - S15F49, answered by S15F50.</summary>
    /// <param name="recipeNamespace">Which namespace - <c>RCPSPEC</c>.</param>
    /// <param name="recipeId">Which recipe - <c>RCPID</c>.</param>
    /// <param name="owner">Who - <c>RCPOWNER</c>, sent as the item it is given as.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was recorded.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply carried no <c>RMACK</c>.</exception>
    /// <remarks>
    /// <para>
    /// The owner is a <see cref="SecsItem"/> and not a string on purpose. <c>RCPOWNER</c> is
    /// undefined and its only rival is <c>RCPOWCODE</c>, a defined <c>BOOLEAN[1]</c> that no row
    /// names - so the reference can be read as wanting a name or as wanting a flag, and this
    /// method takes neither side: send <c>SecsItem.A("mes-7")</c> or
    /// <c>SecsItem.Boolean(true)</c>, and the machine stores what arrives.
    /// </para>
    /// <para>
    /// <strong>Nothing reads it back.</strong> No row in the reference asks who owns a recipe, so a
    /// host that wants to confirm one has only S15F50's single acceptance code to go on. That is
    /// stream 21's attributes the other way round - a read with no write - and it is why
    /// <c>RecipeInMemoryStore.Owner</c> exists at all.
    /// </para>
    /// </remarks>
    public async ValueTask<RecipeAcknowledgement> SetOwnerAsync(
        string recipeNamespace,
        string recipeId,
        SecsItem owner,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);
        ArgumentNullException.ThrowIfNull(owner);

        using var reply = await ExchangeAsync(
            new SecsMessage(15, 49, replyExpected: true)
            {
                Name = "RecipeOwnerSetRequest",
                Item = RecipeCodec.OwnerSetBody(recipeNamespace, recipeId, owner),
            },
            cancellationToken).ConfigureAwait(false);

        var code = RecipeCodec.ReadCode(reply.Item)
            ?? throw new SecsException("S15F50 carried no RMACK.");

        return Read(code, "S15F50");
    }

    /// <summary>Reads one attribute of a namespace - S15F51, answered by S15F52.</summary>
    /// <param name="recipeNamespace">Which namespace - <c>RCPSPEC</c>.</param>
    /// <param name="attributeName">Which attribute - <c>RCPATTRNAME</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The value, or <see langword="null"/> when the machine has none.</returns>
    /// <exception cref="ArgumentNullException">Either argument is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply carried something, and it was not a name and a value, or it was another attribute's.</exception>
    /// <remarks>
    /// <para>
    /// <see cref="RequestAttributeAsync"/> without the recipe, which is what the row is. There is
    /// no acknowledgement item in S15F52, so a namespace that is not there and an attribute nobody
    /// set are one answer - <see langword="null"/>.
    /// </para>
    /// <para>
    /// The item is <strong>the caller's to dispose</strong> and is decoded afresh, for the reason
    /// <see cref="RequestAttributeAsync"/> gives: a payload of
    /// <see cref="SecsCodecOptions.PooledPayloadThreshold"/> bytes or more is decoded into a buffer
    /// that goes back to its pool when the reply is disposed.
    /// </para>
    /// </remarks>
    public async ValueTask<SecsItem?> RequestNamespaceAttributeAsync(
        string recipeNamespace,
        string attributeName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(attributeName);

        using var reply = await ExchangeAsync(
            new SecsMessage(15, 51, replyExpected: true)
            {
                Name = "RecipeNamespaceAttributeRequest",
                Item = RecipeCodec.NamespaceAttributeGetBody(recipeNamespace, attributeName),
            },
            cancellationToken).ConfigureAwait(false);

        return ReadAttribute(reply, "S15F52", attributeName);
    }

    /// <summary>Reads the value S15F28 or S15F52 carries, which comes back without its name.</summary>
    /// <exception cref="SecsException">There was no reading it, or it is another attribute's.</exception>
    private static SecsItem? ReadAttribute(SecsMessage reply, string what, string attributeName)
    {
        if (!RecipeCodec.TryReadAttributeReply(reply.Item, out var name, out var value))
        {
            throw new SecsException($"{what} did not carry a RCPATTRNAME and a RCPATTRVAL.");
        }

        if (name.Length > 0 && !string.Equals(name, attributeName.TrimEnd(), StringComparison.Ordinal))
        {
            value?.Dispose();
            throw new SecsException($"{what} carried attribute '{name}' for a request about '{attributeName}'.");
        }

        return value;
    }

    /// <summary>Aborts a recipe operation - S15F53, answered by S15F54.</summary>
    /// <param name="recipeNamespace">Which namespace.</param>
    /// <param name="recipeId">Which recipe.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether anything was aborted.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="recipeNamespace"/> or <paramref name="recipeId"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply carried no <c>RMACK</c>.</exception>
    public ValueTask<RecipeAcknowledgement> AbortAsync(
        string recipeNamespace,
        string recipeId,
        CancellationToken cancellationToken = default)
        => NamedAsync(53, "RecipeOperationAbortRequest", "S15F54", recipeNamespace, recipeId, cancellationToken);

    // ---------------------------------------------------------------- the pieces

    private ValueTask<RecipeAcknowledgement> NamedAsync(
        byte function,
        string name,
        string what,
        string recipeNamespace,
        string recipeId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);

        return AcknowledgedAsync(
            function,
            name,
            RecipeCodec.RecipeNameBody(recipeNamespace, recipeId),
            what,
            cancellationToken);
    }

    private ValueTask<RecipeAcknowledgement> AcknowledgedAsync(
        byte function,
        string name,
        SecsItem body,
        string what,
        CancellationToken cancellationToken)
        => AcknowledgedAsync(15, function, name, body, what, cancellationToken);

    private async ValueTask<RecipeAcknowledgement> AcknowledgedAsync(
        byte stream,
        byte function,
        string name,
        SecsItem body,
        string what,
        CancellationToken cancellationToken)
    {
        using var reply = await ExchangeAsync(
            new SecsMessage(stream, function, replyExpected: true) { Name = name, Item = body },
            cancellationToken).ConfigureAwait(false);

        var code = RecipeCodec.ReadCode(reply.Item)
            ?? throw new SecsException($"{what} carried no RMACK.");

        return Read(code, what);
    }

    private RecipeAcknowledgement Read(byte code, string what)
    {
        if (code < (byte)RecipeAcknowledgement.Other)
        {
            return (RecipeAcknowledgement)code;
        }

        // The table names 2 to 63 as reserved, so a code in that range is something this reference
        // anticipated and did not define - a refusal with no reason, and the code goes to the log.
        _logger.LogInformation(
            "{What} carried RMACK {Code}, which the table reserves and does not name.",
            what,
            code);

        return RecipeAcknowledgement.Other;
    }

    private async ValueTask<SecsMessage> ExchangeAsync(SecsMessage primary, CancellationToken cancellationToken)
    {
        // The primary is built by the caller and of no use afterwards, so it is disposed here. The
        // reply belongs to whoever reads it, which is this class in every case.
        using (primary)
        {
            return await _connection.SendAsync(primary, cancellationToken).ConfigureAwait(false);
        }
    }
}
