// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGem.Recipes;

/// <summary>
/// The machine's end of stream 15, of seven rows of stream 20 and of one of stream 19: it answers,
/// and it never asks.
/// </summary>
/// <remarks>
/// <para>
/// <strong>Takes no connection</strong>, because stream 15 gives the equipment no primary to send.
/// All twenty-seven primaries are the host's and all twenty-seven replies are this end's, which
/// makes stream 15 the <strong>third one-way stream</strong> in this repository after 8 and 13 -
/// and like those two, nothing here ever arrives at a host unasked. There is no message that says
/// a machine's recipes changed. Stream 20's rows travel the same way, and so does stream 19's one,
/// the directory with a time per recipe.
/// </para>
/// <para>
/// <strong>Twenty-three of the stream's twenty-seven pairs.</strong> Nine are every pair whose
/// primary and reply are made entirely of defined items. The other fourteen each carry a name the
/// reference never defines, and each is here for <em>where</em> that name sits - which is the
/// measurement this package is made of:
/// </para>
/// <list type="bullet">
/// <item><description>
/// <c>RCPIDNEW</c>, <c>RCPSPECDST</c> and <c>RCPIDDST</c> extend a defined name standing two
/// positions earlier in the same body, so the format is read off the row - the rename and the copy.
/// </description></item>
/// <item><description>
/// <c>RCPLOCKID</c> is a token this end mints and this end reads back, so nothing in between has
/// to know what it is - the lock and the unlock.
/// </description></item>
/// <item><description>
/// <c>RCPATTRVAL</c> and <c>RCPOWNER</c> are values a SECS-II item carries the format of, so
/// neither of their two rival readings is ever chosen - the attribute pair, the namespace
/// attribute and the owner.
/// </description></item>
/// <item><description>
/// <c>RCPVER</c> is a label a host prints, carried untouched - the current recipe and the
/// directory, which also reads its nesting off S7F36.
/// </description></item>
/// <item><description>
/// <c>RCPEXIST</c> and <c>AUTOSEL</c> are <strong>flags</strong>, and the reference's own
/// vocabulary for a flag is a <c>BOOLEAN</c> - fifteen times out of fifteen, three of them the
/// recipe family's own that no row names. A boolean needs no code table to be told from its
/// opposite, which is S6F29's finding reached by a family instead of by a slot.
/// </description></item>
/// <item><description>
/// <c>VALACK</c> is an untabled acknowledgement, read the way <c>ACKC8</c> is, and its anagram
/// <c>VLAACK</c>, defined at S2F46 and served, puts the same byte on the wire - the validate, whose
/// rules are the machine's own. See <see cref="IRecipeStore.ValidateAsync"/>.
/// </description></item>
/// <item><description>
/// <c>SPACEAVAIL</c> and <c>SPACETOTAL</c> are quantities, formatted as the unused <c>RMSPACE</c>
/// is, and a quantity compared with another takes its unit: a host compares the space left with the
/// <c>LENGTH</c> it is about to declare, which is bytes here and which every grant in this
/// repository already compares with the room a store has - the namespace space. See
/// <see cref="RecipeNamespaceSpace"/>.
/// </description></item>
/// </list>
/// <para>
/// <strong>And seven pairs of stream 20.</strong> S20F9 and S20F11 are stream 15's download with a
/// <c>RCPVER</c> beside it, which is the one place a host sets a recipe's version. They were
/// refused against S15F5 and S15F7 on a tie-break that needed a firmer row, where all four are
/// illustrations naming the same defined <c>RCPSPEC</c> - and S15F7 sets no version, so it never
/// did S20F11's job. The two streams are dispatched apart, never on the function number alone,
/// because S20F11 sends where S15F11 verifies and S19F11 deletes.
/// </para>
/// <para>
/// <strong>S20F13 is the upload by version</strong>, refused because S20F14 does not echo the
/// version it hands back - which is true of S20F10 as well, and S20F9 is served because the store
/// binds the version and refuses a send that names another. The same binding answers this row: the
/// body comes back Accepted only when the version named is the version held, so the question the
/// host asked is what tells it which version it got.
/// </para>
/// <para>
/// <strong>S20F15 renames and moves in one step</strong>, refused because what it adds over
/// stream 15's copy and delete is atomicity and <c>RMACK</c> has one refusal code, so "a host told
/// Rejected cannot learn whether the source survived". S15F20 and S15F22 are the same one code, and
/// a host told Rejected there learns that nothing changed only because the store renames or copies
/// in one step or not at all - so the guarantee was always the store's, and both shipped stores give
/// it: see <see cref="IRecipeStore.MoveAsync"/>. The body is S15F21's item for item, and a move
/// that stays in its namespace is S15F19 exactly, answered by the same store method.
/// </para>
/// <para>
/// <strong>The other three are the lock's</strong>, and they went in together on one item:
/// <c>RCPLOCK</c>, a lock state the reference never defines. It is a flag, and a flag reads as a
/// <c>BOOLEAN</c> off the RCP family exactly as <c>RCPEXIST</c> and <c>AUTOSEL</c> do - so S20F25
/// asks it, S20F3 lists it beside every recipe, and S20F21's <c>OWNERID</c> stopped being an
/// addition nothing reads, which is what had kept it a duplicate of S15F23. S20F23 is still one:
/// S15F25 item for item, so a lock taken at S20F21 is released there.
/// </para>
/// <para>
/// See <c>RecipeCodec</c> and <see cref="RecipeLockToken"/> for each measurement at its row, and
/// the package README for the four pairs of stream 15 still out, row by row.
/// </para>
/// </remarks>
public sealed class RecipeEquipment
{
    private readonly IRecipeStore _store;
    private readonly ILogger _logger;

    /// <summary>Initialises the machine's end over a store.</summary>
    /// <param name="store">The recipes this machine has.</param>
    /// <param name="logger">Diagnostics. <see langword="null"/> discards them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="store"/> is <see langword="null"/>.</exception>
    public RecipeEquipment(IRecipeStore store, ILogger<RecipeEquipment>? logger = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _logger = logger ?? NullLogger<RecipeEquipment>.Instance;
    }

    /// <summary>Every primary this end answers.</summary>
    /// <remarks>
    /// <para>
    /// Twenty-three of stream 15's twenty-seven pairs. <strong>Fourteen of the twenty-three</strong> -
    /// the copy, the lock, the unlock, the two attribute rows, the select, the current recipe, the
    /// existence question, the namespace space, the auto-select flag, the validate, the owner, the
    /// namespace attribute and the operation abort - lie outside the function range stream 19 reaches at all, since stream 19
    /// stops at F20; it was two of nine before the rename and the copy went in. Worth knowing when
    /// reading a tool's manual: see the package README on the name clash.
    /// </para>
    /// <para>
    /// And seven of stream 20's seventeen - the directory, the versioned download and upload, the
    /// rename and move, the owned lock and the lock status - and then one of stream 19's ten, its
    /// directory with a time per recipe, so a router that declared these routes from the list alone
    /// gets stream 20's S9F5 for the other ten and stream 19's for the other nine. That one was
    /// refused as a duplicate of S15F3 until its reply was diffed against S15F4's: it carries a
    /// <c>TIME</c>, which is defined, and which no served row reports for a recipe.
    /// </para>
    /// </remarks>
    public static IReadOnlyList<(byte Stream, byte Function)> HandledMessages { get; } =
    [
        (15, 1),    // Recipe Namespace Request
        (15, 3),    // Recipe Directory Request
        (15, 5),    // Recipe Download Request
        (15, 7),    // Recipe Download Send
        (15, 9),    // Recipe Upload Request
        (15, 13),   // Recipe Delete Request
        (15, 15),   // Recipe Namespace Create Request
        (15, 17),   // Recipe Namespace Delete Request
        (15, 19),   // Recipe Rename Request
        (15, 21),   // Recipe Copy Request
        (15, 23),   // Recipe Lock Request
        (15, 25),   // Recipe Unlock Request
        (15, 27),   // Recipe Attribute Get Request
        (15, 29),   // Recipe Attribute Set Request
        (15, 31),   // Recipe Select Request
        (15, 35),   // Current Recipe Request
        (15, 37),   // Recipe Existence Request
        (15, 39),   // Recipe Namespace Space Request
        (15, 41),   // Recipe Auto-Select Request
        (15, 43),   // Recipe Validate Request
        (15, 49),   // Recipe Owner Set Request
        (15, 51),   // Recipe Namespace Attribute Request
        (15, 53),   // Recipe Operation Abort Request
        (20, 3),    // Recipe Directory Request, with a lock column
        (20, 9),    // Recipe Download Request, with a version
        (20, 11),   // Recipe Download Send, with a version
        (20, 13),   // Recipe Upload Request, by version
        (20, 15),   // Recipe Rename/Move Request
        (20, 21),   // Recipe Lock Request, with an owner
        (20, 25),   // Recipe Lock Status Request
        (19, 3),    // Recipe Directory Request, with a time per recipe
    ];

    /// <summary>Answers one of the primaries in <see cref="HandledMessages"/>.</summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once the reply is on the wire.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="transaction"/> is <see langword="null"/>.</exception>
    /// <remarks>The store is asked before the reply bit is looked at, so a recipe sent without it is still stored.</remarks>
    public async ValueTask HandleAsync(SecsTransaction transaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        var reply = transaction.S switch
        {
            15 => await BuildReplyAsync(transaction, cancellationToken).ConfigureAwait(false),
            20 => await BuildStream20ReplyAsync(transaction, cancellationToken).ConfigureAwait(false),
            19 => await BuildStream19ReplyAsync(transaction, cancellationToken).ConfigureAwait(false),
            _ => null,
        };

        if (reply is null)
        {
            _logger.LogWarning(
                "S{S}F{F} reached the recipe handler with nothing to answer it.",
                transaction.S,
                transaction.F);

            return;
        }

        using (reply)
        {
            if (transaction.ReplyExpected)
            {
                await transaction.ReplyAsync(reply, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private async ValueTask<SecsMessage?> BuildReplyAsync(
        SecsTransaction transaction,
        CancellationToken cancellationToken)
        => transaction.F switch
        {
            1 => await OnNamespacesAsync(cancellationToken).ConfigureAwait(false),
            3 => await OnDirectoryAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            5 => await OnDownloadRequestAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            7 => await OnDownloadSendAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            9 => await OnUploadAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            13 => await OnDeleteAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            15 => await OnCreateNamespaceAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            17 => await OnDeleteNamespaceAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            19 => await OnRenameAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            21 => await OnCopyAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            23 => await OnLockAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            25 => await OnUnlockAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            27 => await OnAttributeGetAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            29 => await OnAttributeSetAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            31 => await OnSelectAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            35 => await OnCurrentAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            37 => await OnExistenceAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            39 => await OnSpaceAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            41 => await OnAutoSelectAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            43 => await OnValidateAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            49 => await OnOwnerSetAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            51 => await OnNamespaceAttributeAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            53 => await OnAbortAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            _ => null,
        };

    // Stream 20 is dispatched on its own, never by the function number alone: S20F11 sends where
    // S15F11 verifies and S19F11 deletes, and a switch that met all three with one case would be
    // the hazard the name clash is.
    private async ValueTask<SecsMessage?> BuildStream20ReplyAsync(
        SecsTransaction transaction,
        CancellationToken cancellationToken)
        => transaction.F switch
        {
            3 => await OnLockDirectoryAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            9 => await OnVersionedDownloadRequestAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            11 => await OnVersionedDownloadSendAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            13 => await OnVersionedUploadAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            15 => await OnMoveAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            21 => await OnOwnedLockAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            25 => await OnLockStatusAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            _ => null,
        };

    // And stream 19 on its own switch for the same reason, with the sharpest clash of the three:
    // S19F11 deletes a recipe where S15F11 verifies one. One row of stream 19 is served, and the
    // switch exists so that the next one cannot be added to the wrong stream by its number.
    private async ValueTask<SecsMessage?> BuildStream19ReplyAsync(
        SecsTransaction transaction,
        CancellationToken cancellationToken)
        => transaction.F switch
        {
            3 => await OnTimedDirectoryAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            _ => null,
        };

    private async ValueTask<SecsMessage> OnNamespacesAsync(CancellationToken cancellationToken)
    {
        // S15F1 carries no items at all, so there is nothing to misread and nothing to refuse.
        // The one pair in this package with no request body.
        var namespaces = await _store.ListNamespacesAsync(cancellationToken).ConfigureAwait(false);

        return Reply(2, "RecipeNamespaceData", RecipeCodec.NamespaceListBody(namespaces));
    }

    private async ValueTask<SecsMessage> OnDownloadRequestAsync(
        SecsMessage message,
        CancellationToken cancellationToken)
    {
        if (!RecipeCodec.TryReadDownloadRequest(message.Item, out var request) || request is null)
        {
            return Refuse(6, "RecipeDownloadGrant", "S15F5");
        }

        var acknowledgement = await _store.RequestDownloadAsync(request, cancellationToken).ConfigureAwait(false);

        return Reply(6, "RecipeDownloadGrant", RecipeCodec.CodeItem(acknowledgement));
    }

    private async ValueTask<SecsMessage> OnDownloadSendAsync(
        SecsMessage message,
        CancellationToken cancellationToken)
    {
        if (!RecipeCodec.TryReadDownloadSend(
            message.Item,
            out var recipeNamespace,
            out var recipeId,
            out var body))
        {
            return Refuse(8, "RecipeDownloadAcknowledge", "S15F7");
        }

        var acknowledgement = await _store
            .SaveAsync(recipeNamespace, recipeId, body, cancellationToken)
            .ConfigureAwait(false);

        return Reply(8, "RecipeDownloadAcknowledge", RecipeCodec.CodeItem(acknowledgement));
    }

    private async ValueTask<SecsMessage> OnVersionedDownloadRequestAsync(
        SecsMessage message,
        CancellationToken cancellationToken)
    {
        if (!RecipeCodec.TryReadVersionedDownloadRequest(message.Item, out var request, out var version)
            || request is null
            || version is null)
        {
            return Refuse(20, 10, "RecipeDownloadGrant", "S20F9");
        }

        var acknowledgement = await _store
            .RequestDownloadAsync(request, version, cancellationToken)
            .ConfigureAwait(false);

        return Reply(20, 10, "RecipeDownloadGrant", RecipeCodec.CodeItem(acknowledgement));
    }

    private async ValueTask<SecsMessage> OnVersionedDownloadSendAsync(
        SecsMessage message,
        CancellationToken cancellationToken)
    {
        if (!RecipeCodec.TryReadVersionedDownloadSend(
            message.Item,
            out var recipeNamespace,
            out var recipeId,
            out var version,
            out var body)
            || version is null)
        {
            return Refuse(20, 12, "RecipeDownloadAcknowledge", "S20F11");
        }

        var acknowledgement = await _store
            .SaveAsync(recipeNamespace, recipeId, version, body, cancellationToken)
            .ConfigureAwait(false);

        return Reply(20, 12, "RecipeDownloadAcknowledge", RecipeCodec.CodeItem(acknowledgement));
    }

    private async ValueTask<SecsMessage> OnUploadAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        if (!RecipeCodec.TryReadRecipeName(message.Item, out var recipeNamespace, out var recipeId))
        {
            _logger.LogWarning("S15F9 arrived with a body this end could not read; answering RMACK Rejected.");

            return Reply(
                10,
                "RecipeUploadData",
                RecipeCodec.UploadBody(RecipeAcknowledgement.Rejected, default));
        }

        var (acknowledgement, body) = await _store
            .LoadAsync(recipeNamespace, recipeId, cancellationToken)
            .ConfigureAwait(false);

        // The code and the body travel together, which is what makes this the one pair here whose
        // refusal a host cannot mistake for an empty recipe.
        return Reply(10, "RecipeUploadData", RecipeCodec.UploadBody(acknowledgement, body));
    }

    private async ValueTask<SecsMessage> OnVersionedUploadAsync(
        SecsMessage message,
        CancellationToken cancellationToken)
    {
        if (!RecipeCodec.TryReadVersionedUploadRequest(
            message.Item,
            out var recipeNamespace,
            out var recipeId,
            out var version)
            || version is null)
        {
            _logger.LogWarning("S20F13 arrived with a body this end could not read; answering RMACK Rejected.");

            return Reply(
                20,
                14,
                "RecipeUploadData",
                RecipeCodec.UploadBody(RecipeAcknowledgement.Rejected, default));
        }

        var (acknowledgement, body) = await _store
            .LoadAsync(recipeNamespace, recipeId, version, cancellationToken)
            .ConfigureAwait(false);

        // S15F10's body under stream 20's numbers. Accepted is the whole of what the host learns
        // about the version, because S20F14 does not echo it - so a store that answered Accepted
        // for a version it does not hold would be handing over the wrong bytes under the right name.
        return Reply(20, 14, "RecipeUploadData", RecipeCodec.UploadBody(acknowledgement, body));
    }

    private async ValueTask<SecsMessage> OnDeleteAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        if (!RecipeCodec.TryReadRecipeName(message.Item, out var recipeNamespace, out var recipeId))
        {
            return Refuse(14, "RecipeDeleteAcknowledge", "S15F13");
        }

        var acknowledgement = await _store
            .DeleteAsync(recipeNamespace, recipeId, cancellationToken)
            .ConfigureAwait(false);

        return Reply(14, "RecipeDeleteAcknowledge", RecipeCodec.CodeItem(acknowledgement));
    }

    private async ValueTask<SecsMessage> OnCreateNamespaceAsync(
        SecsMessage message,
        CancellationToken cancellationToken)
    {
        if (!RecipeCodec.TryReadNamespace(message.Item, out var recipeNamespace))
        {
            return Refuse(16, "RecipeNamespaceCreateAcknowledge", "S15F15");
        }

        var acknowledgement = await _store
            .CreateNamespaceAsync(recipeNamespace, cancellationToken)
            .ConfigureAwait(false);

        return Reply(16, "RecipeNamespaceCreateAcknowledge", RecipeCodec.CodeItem(acknowledgement));
    }

    private async ValueTask<SecsMessage> OnDeleteNamespaceAsync(
        SecsMessage message,
        CancellationToken cancellationToken)
    {
        if (!RecipeCodec.TryReadNamespace(message.Item, out var recipeNamespace))
        {
            return Refuse(18, "RecipeNamespaceDeleteAcknowledge", "S15F17");
        }

        var acknowledgement = await _store
            .DeleteNamespaceAsync(recipeNamespace, cancellationToken)
            .ConfigureAwait(false);

        return Reply(18, "RecipeNamespaceDeleteAcknowledge", RecipeCodec.CodeItem(acknowledgement));
    }

    private async ValueTask<SecsMessage> OnRenameAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        if (!RecipeCodec.TryReadRename(
            message.Item,
            out var recipeNamespace,
            out var recipeId,
            out var newRecipeId))
        {
            return Refuse(20, "RecipeRenameAcknowledge", "S15F19");
        }

        var acknowledgement = await _store
            .RenameAsync(recipeNamespace, recipeId, newRecipeId, cancellationToken)
            .ConfigureAwait(false);

        return Reply(20, "RecipeRenameAcknowledge", RecipeCodec.CodeItem(acknowledgement));
    }

    private async ValueTask<SecsMessage> OnCopyAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        if (!RecipeCodec.TryReadCopy(
            message.Item,
            out var sourceNamespace,
            out var sourceId,
            out var destinationNamespace,
            out var destinationId))
        {
            return Refuse(22, "RecipeCopyAcknowledge", "S15F21");
        }

        var acknowledgement = await _store
            .CopyAsync(sourceNamespace, sourceId, destinationNamespace, destinationId, cancellationToken)
            .ConfigureAwait(false);

        return Reply(22, "RecipeCopyAcknowledge", RecipeCodec.CodeItem(acknowledgement));
    }

    private async ValueTask<SecsMessage> OnMoveAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        if (!RecipeCodec.TryReadMove(
            message.Item,
            out var sourceNamespace,
            out var sourceId,
            out var destinationNamespace,
            out var destinationId))
        {
            return Refuse(20, 16, "RecipeRenameMoveAcknowledge", "S20F15");
        }

        // One store call and one RMACK. What makes Rejected mean "nothing changed" is the store's
        // one step, as it is at S15F20 - which is why the row could be served at all.
        var acknowledgement = await _store
            .MoveAsync(sourceNamespace, sourceId, destinationNamespace, destinationId, cancellationToken)
            .ConfigureAwait(false);

        return Reply(20, 16, "RecipeRenameMoveAcknowledge", RecipeCodec.CodeItem(acknowledgement));
    }

    private async ValueTask<SecsMessage> OnAttributeGetAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        if (!RecipeCodec.TryReadAttributeGet(message.Item, out var recipeNamespace, out var recipeId, out var name))
        {
            // S15F28 has no acknowledgement item, so a body this reader cannot use is answered the
            // only way the row can answer anything: the attribute it asked for, with nothing in it.
            // The name comes back even when it could not be read, as an empty one.
            return Reply(28, "RecipeAttributeData", RecipeCodec.AttributeBody(string.Empty, null));
        }

        var value = await _store
            .GetAttributeAsync(recipeNamespace, recipeId, name, cancellationToken)
            .ConfigureAwait(false);

        return Reply(28, "RecipeAttributeData", RecipeCodec.AttributeBody(name, value));
    }

    private async ValueTask<SecsMessage> OnAttributeSetAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        if (!RecipeCodec.TryReadAttributeSet(
            message.Item,
            out var recipeNamespace,
            out var recipeId,
            out var name,
            out var value))
        {
            return Refuse(30, "RecipeAttributeSetAcknowledge", "S15F29");
        }

        var acknowledgement = await _store
            .SetAttributeAsync(recipeNamespace, recipeId, name, value, cancellationToken)
            .ConfigureAwait(false);

        return Reply(30, "RecipeAttributeSetAcknowledge", RecipeCodec.CodeItem(acknowledgement));
    }

    private async ValueTask<SecsMessage> OnExistenceAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        if (!RecipeCodec.TryReadRecipeName(message.Item, out var recipeNamespace, out var recipeId))
        {
            // S15F38 is one BOOLEAN and nothing else - no acknowledgement, and no zero-length
            // convention that could mean a third thing - so a body this end cannot read is
            // answered the only way the row can answer: it does not have that recipe.
            _logger.LogWarning("S15F37 arrived with a body this end could not read; answering RCPEXIST false.");

            return Reply(38, "RecipeExistenceData", RecipeCodec.ExistenceReplyBody(exists: false));
        }

        var exists = await _store
            .ExistsAsync(recipeNamespace, recipeId, cancellationToken)
            .ConfigureAwait(false);

        return Reply(38, "RecipeExistenceData", RecipeCodec.ExistenceReplyBody(exists));
    }

    /// <summary>Answers S15F39 with how much recipe a namespace can still take.</summary>
    /// <remarks>
    /// No acknowledgement item, so a request this end could not read and a store with nothing to
    /// report are the zero-length body and a log line, as at S15F4. The store's two reasons for
    /// reporting nothing - no such namespace, or no account of space kept - share one body because
    /// the row has one; the log says which this end can tell.
    /// </remarks>
    private async ValueTask<SecsMessage> OnSpaceAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        if (!RecipeCodec.TryReadNamespace(message.Item, out var recipeNamespace))
        {
            _logger.LogWarning(
                "S15F39 arrived with a body this end could not read as a namespace; answering an empty body.");

            return Reply(40, "RecipeNamespaceSpaceData", RecipeCodec.SpaceReplyBody(null));
        }

        var space = await _store.GetSpaceAsync(recipeNamespace, cancellationToken).ConfigureAwait(false);

        if (space is null)
        {
            _logger.LogWarning(
                "S15F39 asked for the space of namespace {Namespace} and the store reported none - no such namespace, "
                + "or no account of space kept; answering an empty body.",
                recipeNamespace);
        }

        return Reply(40, "RecipeNamespaceSpaceData", RecipeCodec.SpaceReplyBody(space));
    }

    private async ValueTask<SecsMessage> OnAutoSelectAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        if (!RecipeCodec.TryReadAutoSelect(
            message.Item,
            out var recipeNamespace,
            out var recipeId,
            out var automatic))
        {
            return Refuse(42, "RecipeAutoSelectAcknowledge", "S15F41");
        }

        var acknowledgement = await _store
            .SetAutoSelectAsync(recipeNamespace, recipeId, automatic, cancellationToken)
            .ConfigureAwait(false);

        return Reply(42, "RecipeAutoSelectAcknowledge", RecipeCodec.CodeItem(acknowledgement));
    }

    private async ValueTask<SecsMessage> OnValidateAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        if (!RecipeCodec.TryReadRecipeName(message.Item, out var recipeNamespace, out var recipeId))
        {
            // VALACK 1 and no names, which is what a store with no verdict sends too: nothing was
            // validated, and zero is a confirmation. The log is where the two differ.
            _logger.LogWarning("S15F43 arrived with a body this end could not read; answering VALACK 1.");

            return Reply(44, "RecipeValidateData", RecipeCodec.ValidationReplyBody(null));
        }

        var validation = await _store
            .ValidateAsync(recipeNamespace, recipeId, cancellationToken)
            .ConfigureAwait(false);

        return Reply(44, "RecipeValidateData", RecipeCodec.ValidationReplyBody(validation));
    }

    private async ValueTask<SecsMessage> OnOwnerSetAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        if (!RecipeCodec.TryReadOwnerSet(message.Item, out var recipeNamespace, out var recipeId, out var owner))
        {
            return Refuse(50, "RecipeOwnerSetAcknowledge", "S15F49");
        }

        var acknowledgement = await _store
            .SetOwnerAsync(recipeNamespace, recipeId, owner, cancellationToken)
            .ConfigureAwait(false);

        return Reply(50, "RecipeOwnerSetAcknowledge", RecipeCodec.CodeItem(acknowledgement));
    }

    private async ValueTask<SecsMessage> OnNamespaceAttributeAsync(
        SecsMessage message,
        CancellationToken cancellationToken)
    {
        if (!RecipeCodec.TryReadNamespaceAttributeGet(message.Item, out var recipeNamespace, out var name))
        {
            // S15F52 is S15F28's body and answers the same way: it has no acknowledgement item, so
            // a body this reader cannot use comes back as the attribute it asked for with nothing
            // in it, and an empty name where the name could not be read.
            return Reply(52, "RecipeNamespaceAttributeData", RecipeCodec.AttributeBody(string.Empty, null));
        }

        var value = await _store
            .GetNamespaceAttributeAsync(recipeNamespace, name, cancellationToken)
            .ConfigureAwait(false);

        return Reply(52, "RecipeNamespaceAttributeData", RecipeCodec.AttributeBody(name, value));
    }

    private async ValueTask<SecsMessage> OnLockAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        if (!RecipeCodec.TryReadRecipeName(message.Item, out var recipeNamespace, out var recipeId))
        {
            _logger.LogWarning("S15F23 arrived with a body this end could not read; answering RMACK Rejected.");

            return Reply(
                24,
                "RecipeLockAcknowledge",
                RecipeCodec.LockReplyBody(RecipeAcknowledgement.Rejected, token: null));
        }

        var (acknowledgement, token) = await _store
            .LockAsync(recipeNamespace, recipeId, cancellationToken)
            .ConfigureAwait(false);

        return LockReply(15, "S15F23", "RCPLOCKID", recipeNamespace, recipeId, acknowledgement, token);
    }

    /// <summary>Answers S20F21, S15F23 with an owner, with S20F22.</summary>
    /// <remarks>
    /// The same lock and the same reply under stream 20's spelling - <c>LOCKID</c> for
    /// <c>RCPLOCKID</c> - with the owner handed to the store as a copy of the item that arrived.
    /// A body this end could not read is refused with no token, as S15F23's is.
    /// </remarks>
    private async ValueTask<SecsMessage> OnOwnedLockAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        if (!RecipeCodec.TryReadOwnedLock(message.Item, out var recipeNamespace, out var recipeId, out var owner))
        {
            _logger.LogWarning("S20F21 arrived with a body this end could not read; answering RMACK Rejected.");

            return Reply(
                20,
                22,
                "RecipeLockAcknowledge",
                RecipeCodec.LockReplyBody(RecipeAcknowledgement.Rejected, token: null, tokenName: "LOCKID"));
        }

        var (acknowledgement, token) = await _store
            .LockAsync(recipeNamespace, recipeId, owner, cancellationToken)
            .ConfigureAwait(false);

        return LockReply(20, "S20F21", "LOCKID", recipeNamespace, recipeId, acknowledgement, token);
    }

    private SecsMessage LockReply(
        byte stream,
        string primary,
        string tokenName,
        string recipeNamespace,
        string recipeId,
        RecipeAcknowledgement acknowledgement,
        RecipeLockToken? token)
    {
        var granted = acknowledgement == RecipeAcknowledgement.Accepted;

        if (granted && token is null)
        {
            // Worth saying out loud, because the wire cannot: the reply would go out with a code
            // meaning yes and an empty item, and a host would hold a lock with nothing to release
            // it. The store's contract says to return a token or refuse.
            _logger.LogWarning(
                "A store accepted {Primary} for {Namespace}/{Id} and minted no token, so the reply "
                + "carries a lock nothing can release.",
                primary,
                recipeNamespace,
                recipeId);
        }

        // The token goes out only with an acceptance. A refused lock that carried one would hand
        // a host something that looks like a lock it has, which is worse than the plain no that
        // the reply's single refusal code is for.
        return Reply(
            stream,
            stream == 15 ? (byte)24 : (byte)22,
            "RecipeLockAcknowledge",
            RecipeCodec.LockReplyBody(acknowledgement, granted ? token : null, tokenName));
    }

    /// <summary>Answers S20F25 with whether one recipe is locked, by whom and with what.</summary>
    /// <remarks>
    /// <para>
    /// <strong>The third reply in this package with no acknowledgement item</strong>, so a recipe
    /// that is not there, a store that reports no locks and a request this end could not read are
    /// one zero-length body and three log lines - S15F35's and S15F3's shape.
    /// </para>
    /// <para>
    /// A recipe that is there and not locked is <em>not</em> that body: it is
    /// <c>RCPLOCK</c> false with nothing beside it, which a host can tell apart.
    /// </para>
    /// </remarks>
    private async ValueTask<SecsMessage> OnLockStatusAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        if (!RecipeCodec.TryReadRecipeName(message.Item, out var recipeNamespace, out var recipeId))
        {
            _logger.LogWarning("S20F25 arrived with a body this end could not read; answering an empty body.");

            return Reply(20, 26, "RecipeLockStatusData", SecsItem.L());
        }

        var status = await _store
            .GetLockStatusAsync(recipeNamespace, recipeId, cancellationToken)
            .ConfigureAwait(false);

        if (status is null)
        {
            _logger.LogWarning(
                "S20F25 asked about {Namespace}/{Id}, which this store does not have or reports no lock for; answering an empty body.",
                recipeNamespace,
                recipeId);
        }

        return Reply(20, 26, "RecipeLockStatusData", RecipeCodec.LockStatusBody(status));
    }

    /// <summary>Answers S20F3 with the recipes in one namespace, and whether each is locked.</summary>
    /// <remarks>
    /// <para>
    /// <strong>S15F3 with one more column</strong>, answered from the same
    /// <see cref="IRecipeStore.ListRecipesAsync"/> and written by the same codec, so the two
    /// directories cannot disagree about anything but <c>RCPLOCK</c>. It was refused as S15F3's
    /// duplicate for as long as that column was unreadable; read as a <c>BOOLEAN</c> it is an
    /// addition a host can see, and that makes S15F3 the row that does less.
    /// </para>
    /// <para>
    /// A store that leaves <see cref="RecipeDirectoryEntry.IsLocked"/> unset still answers, with a
    /// zero-length item in that slot - logged here, because the wire cannot tell "not said" from
    /// a store that has no locks to say anything about.
    /// </para>
    /// </remarks>
    private async ValueTask<SecsMessage> OnLockDirectoryAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        if (!RecipeCodec.TryReadNamespace(message.Item, out var recipeNamespace))
        {
            _logger.LogWarning(
                "S20F3 arrived with a body this end could not read as a namespace; answering an empty body.");

            return Reply(20, 4, "RecipeDirectoryData", SecsItem.L());
        }

        var entries = await _store.ListRecipesAsync(recipeNamespace, cancellationToken).ConfigureAwait(false);

        if (entries is null)
        {
            _logger.LogWarning(
                "S20F3 asked for namespace {Namespace}, which this store does not have; answering an empty body.",
                recipeNamespace);
        }
        else if (entries.Count(entry => entry.IsLocked is null) is > 0 and var unsaid)
        {
            _logger.LogWarning(
                "S20F3 listed namespace {Namespace} and the store said nothing about the lock on {Count} recipe(s); "
                + "their RCPLOCK goes out zero-length.",
                recipeNamespace,
                unsaid);
        }

        return Reply(20, 4, "RecipeDirectoryData", RecipeCodec.DirectoryReplyBody(entries, withLock: true));
    }

    private async ValueTask<SecsMessage> OnUnlockAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        if (!RecipeCodec.TryReadUnlock(message.Item, out var recipeNamespace, out var recipeId, out var token)
            || token is null)
        {
            return Refuse(26, "RecipeUnlockAcknowledge", "S15F25");
        }

        var acknowledgement = await _store
            .UnlockAsync(recipeNamespace, recipeId, token, cancellationToken)
            .ConfigureAwait(false);

        return Reply(26, "RecipeUnlockAcknowledge", RecipeCodec.CodeItem(acknowledgement));
    }

    private async ValueTask<SecsMessage> OnSelectAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        if (!RecipeCodec.TryReadRecipeName(message.Item, out var recipeNamespace, out var recipeId))
        {
            return Refuse(32, "RecipeSelectAcknowledge", "S15F31");
        }

        var acknowledgement = await _store
            .SelectAsync(recipeNamespace, recipeId, cancellationToken)
            .ConfigureAwait(false);

        return Reply(32, "RecipeSelectAcknowledge", RecipeCodec.CodeItem(acknowledgement));
    }

    /// <summary>Answers S19F3 with the recipes in one namespace and when each body was stored.</summary>
    /// <remarks>
    /// <para>
    /// <strong>The first stream 19 row this package serves</strong>, and it reads the same listing
    /// S15F3 and S20F3 do: <see cref="RecipeDirectoryEntry.StoredAt"/> goes in the <c>TIME</c>
    /// column, and the version in <c>RCPREV</c>, which stands where <c>RCPVER</c> stands in S15F4.
    /// The request is a bare <c>RCPNS</c> - undefined, and standing where the defined
    /// <c>RCPSPEC</c> stands in every row name streams 15 and 19 share - so it is read by the
    /// method that reads S15F3's.
    /// </para>
    /// <para>
    /// No acknowledgement item, so a namespace that is not there and a request this end could not
    /// read are the zero-length body and a log line, as at S15F4. A store that leaves the time
    /// unset still answers, with a zero-length <c>TIME</c> - logged here, because a host cannot
    /// tell "not said" from a machine that keeps no times.
    /// </para>
    /// </remarks>
    private async ValueTask<SecsMessage> OnTimedDirectoryAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        if (!RecipeCodec.TryReadNamespace(message.Item, out var recipeNamespace))
        {
            _logger.LogWarning(
                "S19F3 arrived with a body this end could not read as a namespace; answering an empty body.");

            return Reply(19, 4, "RecipeDirectoryData", SecsItem.L());
        }

        var entries = await _store.ListRecipesAsync(recipeNamespace, cancellationToken).ConfigureAwait(false);

        if (entries is null)
        {
            _logger.LogWarning(
                "S19F3 asked for namespace {Namespace}, which this store does not have; answering an empty body.",
                recipeNamespace);
        }
        else if (entries.Count(entry => entry.StoredAt is null) is > 0 and var unsaid)
        {
            _logger.LogWarning(
                "S19F3 listed namespace {Namespace} and the store said nothing about when {Count} recipe(s) were stored; "
                + "their TIME goes out zero-length.",
                recipeNamespace,
                unsaid);
        }

        return Reply(19, 4, "RecipeDirectoryData", RecipeCodec.TimedDirectoryReplyBody(entries));
    }

    /// <summary>Answers S15F3 with the recipes in one namespace.</summary>
    /// <remarks>
    /// <para>
    /// <strong>The second reply in this package with no acknowledgement item</strong>, and it is
    /// what made the first one's argument reusable: a reply that cannot say no in a code says it
    /// with a zero-length body. A namespace that is not there, a store that serves no directory and
    /// a request this end could not read are therefore one body and three log lines.
    /// </para>
    /// <para>
    /// The nesting is S7F36's - see <see cref="RecipeDirectoryEntry"/> - and the request is a bare
    /// <c>RCPSPEC</c>, read by the same method that reads S15F15, S15F17 and S15F35.
    /// </para>
    /// </remarks>
    private async ValueTask<SecsMessage> OnDirectoryAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        if (!RecipeCodec.TryReadNamespace(message.Item, out var recipeNamespace))
        {
            _logger.LogWarning(
                "S15F3 arrived with a body this end could not read as a namespace; answering an empty body.");

            return Reply(4, "RecipeDirectoryData", SecsItem.L());
        }

        var entries = await _store.ListRecipesAsync(recipeNamespace, cancellationToken).ConfigureAwait(false);

        if (entries is null)
        {
            _logger.LogWarning(
                "S15F3 asked for namespace {Namespace}, which this store does not have; answering an empty body.",
                recipeNamespace);
        }

        return Reply(4, "RecipeDirectoryData", RecipeCodec.DirectoryReplyBody(entries));
    }

    /// <summary>Answers S15F35 with the selected recipe of one namespace, or with nothing.</summary>
    /// <remarks>
    /// <para>
    /// <strong>The first reply in this package with no acknowledgement item</strong>, which is why
    /// the row was refused for a dozen chapters and what the refusal got wrong. A reply that cannot say
    /// "no" in a code says it with a zero-length body, and five served rows of this repository
    /// already do - S7F6, S7F26, S6F16, S6F20 and S6F28. The nesting is S7F6's: an identifier and
    /// a second field, flat, which is how the reference records both.
    /// </para>
    /// <para>
    /// A request this end could not read is answered the same way, because the row has no code to
    /// tell it from nothing being selected. The log is where the two differ, which is the shape
    /// every reply without an acknowledgement is in.
    /// </para>
    /// </remarks>
    private async ValueTask<SecsMessage> OnCurrentAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        if (!RecipeCodec.TryReadNamespace(message.Item, out var recipeNamespace))
        {
            _logger.LogWarning(
                "S15F35 arrived with a body this end could not read as a namespace; answering an empty body.");

            return Reply(36, "CurrentRecipeData", SecsItem.L());
        }

        var selected = await _store.CurrentAsync(recipeNamespace, cancellationToken).ConfigureAwait(false);

        return selected is { } current
            ? Reply(36, "CurrentRecipeData", RecipeCodec.CurrentReplyBody(current.RecipeId, current.Version))
            : Reply(36, "CurrentRecipeData", SecsItem.L());
    }

    private async ValueTask<SecsMessage> OnAbortAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        if (!RecipeCodec.TryReadRecipeName(message.Item, out var recipeNamespace, out var recipeId))
        {
            return Refuse(54, "RecipeOperationAbortAcknowledge", "S15F53");
        }

        var acknowledgement = await _store
            .AbortAsync(recipeNamespace, recipeId, cancellationToken)
            .ConfigureAwait(false);

        return Reply(54, "RecipeOperationAbortAcknowledge", RecipeCodec.CodeItem(acknowledgement));
    }

    // ---------------------------------------------------------------- the pieces

    private static SecsMessage Reply(byte function, string name, SecsItem body)
        => Reply(15, function, name, body);

    private static SecsMessage Reply(byte stream, byte function, string name, SecsItem body)
        => new(stream, function, replyExpected: false) { Name = name, Item = body };

    private SecsMessage Refuse(byte function, string name, string primary)
        => Refuse(15, function, name, primary);

    private SecsMessage Refuse(byte stream, byte function, string name, string primary)
    {
        _logger.LogWarning(
            "{Primary} arrived with a body this end could not read; answering RMACK Rejected.",
            primary);

        return Reply(stream, function, name, RecipeCodec.CodeItem(RecipeAcknowledgement.Rejected));
    }
}
