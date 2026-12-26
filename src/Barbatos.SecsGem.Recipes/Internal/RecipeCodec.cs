// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using System.Text;

namespace Barbatos.SecsGem.Recipes;

/// <summary>
/// Every stream 15, stream 20 and stream 19 body this package sends or reads, in one place.
/// </summary>
/// <remarks>
/// <para>
/// <strong>What the provenance is.</strong> Not one of stream 15's fifty-four rows is a definition,
/// which is the figure that swept it into the previous chapter's refusal of stream 19 - and it is
/// not a veto, because stream 21 has the same zero. The dictionary is what decides, and there the
/// two streams are nothing alike: <strong>nine of stream 15's twenty-seven pairs have every field
/// of the primary and every field of the reply defined</strong>, against none of stream 19's ten.
/// </para>
/// <para>
/// Those nine lean on five items, and for them nothing in this file infers anything:
/// </para>
/// <code>
/// RCPSPEC   A[n]  defined, the namespace - streams 15 and 20
/// RCPID     A[n]  defined, the recipe    - streams 15, 19 and 20
/// LENGTH    U4    defined, named by eight streams, three of its carriers definitions
/// PPBODY    B     defined, STREAM 7'S OWN - four of its fifteen carriers are definitions
/// RMACK     B[1]  defined, WITH A TABLE: 0 accepted, 1 rejected, 2-63 reserved
/// </code>
/// <para>
/// <strong>The body needs no inference at all</strong>, which has not been true here before.
/// Stream 8 read <c>CPBODY</c> off <c>PPBODY</c>'s slot because stream 8 is stream 7's design;
/// streams 13 and 21 had no slot to read and carry an encoded item. Stream 15 names
/// <c>PPBODY</c> itself, in a row whose stream 7 siblings - S7F3, S7F6, S7F23, S7F26 - the
/// reference documented. So a recipe body is a <c>B</c> because the reference says so.
/// </para>
/// <para>
/// <strong>And four more pairs that carry one undefined name each</strong> - the rename, the copy,
/// the lock and the unlock. These were refused for six chapters on the ground that the names they
/// reach for are rival spellings of definitions nothing uses, so a library picking a spelling
/// would be correcting the source. <strong>The measure that said so reports two different
/// things.</strong> Of the eight rival spellings in the whole reference, four are a used name
/// against a definition <em>nothing</em> names - <c>RCPSTATE</c> against <c>RCPSTAT</c>,
/// <c>RCPVER</c> against <c>RCPVERS</c> - and four are a used name against a definition the
/// messages <strong>also use</strong>. Three of those four are here, and in all three the
/// definition is in the same body:
/// </para>
/// <code>
/// S15F19  RCPSPEC, RCPID, RCPIDNEW       RCPIDNEW extends RCPID, two positions earlier
/// S15F21  RCPSPEC, RCPID, RCPSPECDST, RCPIDDST    each extends the name two earlier
/// </code>
/// <para>
/// A name whose base is in the same message is a <strong>modifier, not a misspelling</strong>, and
/// its format is read off an item in the row rather than off a sibling row or a rival definition.
/// <c>RCPIDNEW</c> has both relations at once - it extends the used <c>RCPID</c> and is an exact
/// anagram of the unused <c>RCPNEWID</c> - and <strong>both readings are an <c>A[n]</c></strong>,
/// so the rivalry puts no byte in doubt. Item names do not travel: a SECS-II body is positional,
/// and the thing a wrong spelling could get wrong here is a comment.
/// </para>
/// <para>
/// <c>RCPLOCKID</c> is a third case again - no base, no anagram, no stem anywhere - so it is
/// carried as the item it arrived in. See <see cref="RecipeLockToken"/> for why that loses nothing
/// at a lock; it loses nothing at S15F49's owner either, which is a sentence this paragraph used
/// to end the other way round.
/// </para>
/// <para>
/// <strong>What keeps the other four pairs out</strong> is one of three things now, and the
/// package README gives them row by row: an undefined name that <em>is</em> the message, so
/// carrying it untouched leaves the row uninterpretable (<c>RCPSTATE</c>); a value the machine
/// must mint for a host to act on, which is <c>CHECKSUM</c> - never defined under any spelling in
/// any of the three streams that ask for it, and a computation rather than a field, since the
/// machine has to reproduce what the host produced - and S15F48's third column, a value with no
/// name beside it; or, for the revision compare, an
/// addition no host can see - a second revision no served row creates, lists or fetches. The
/// verdict beside a list of attribute names is no longer among them: S15F4, S15F27 and S15F29 list,
/// get and set those names, so "nothing declares them" refused served rows, and S15F43 is in. Nor
/// is a quantity with no unit: <c>SPACEAVAIL</c> is compared with a <c>LENGTH</c>, so it counts
/// what <c>LENGTH</c> counts, and S15F39 is in.
/// </para>
/// <para>
/// <strong>A name whose two readings are different formats is no longer one of them.</strong> That
/// measure held <c>RCPATTRVAL</c> against the unused <c>RCPATTRDATA</c> and <c>RCPOWNER</c>
/// against <c>RCPOWCODE</c> - text against a list, a name against a flag - and it decides nothing
/// wherever nothing has to choose, because a SECS-II item carries its own format. The attribute
/// pair went in on that, then the namespace attribute and the owner.
/// </para>
/// <para>
/// <strong>Nesting is the one thing a flat item list cannot pin down</strong>, so the readers are
/// more generous than the writers.
/// </para>
/// </remarks>
internal static class RecipeCodec
{
    // ------------------------------------------------------------------ the namespaces

    /// <summary>S15F2 - <c>L,n { RCPSPEC }</c>.</summary>
    internal static SecsItem NamespaceListBody(IReadOnlyList<string>? namespaces)
    {
        if (namespaces is null || namespaces.Count == 0)
        {
            return SecsItem.L();
        }

        var entries = new SecsItem[namespaces.Count];

        for (var i = 0; i < namespaces.Count; i++)
        {
            entries[i] = SecsItem.A(namespaces[i]).Named("RCPSPEC");
        }

        return SecsItem.L(entries);
    }

    /// <summary>Reads S15F2, as a list or as one bare specification.</summary>
    /// <returns><see langword="false"/> when an entry names no namespace this end can read.</returns>
    /// <remarks>
    /// <strong>A list of n is n, or no answer</strong>, which is the rule for every directory this
    /// host reads. A blank specification, and a list of two where a specification belongs, used to
    /// be dropped - and a namespace the list leaves out is one the machine does not have, which a
    /// host would then create.
    /// </remarks>
    internal static bool TryReadNamespaceList(SecsItem? body, out List<string> namespaces)
    {
        namespaces = [];

        if (body is null || body.Count == 0)
        {
            return true;
        }

        // One namespace, not bothered to wrap it, carries the same answer as a list of one - and so
        // does a machine that wrapped each specification in a list of its own.
        foreach (var entry in body.IsList ? body.Items : [body])
        {
            if (Name(entry is { IsList: true, Count: 1 } ? entry.Items[0] : entry) is not { } read)
            {
                namespaces = [];
                return false;
            }

            namespaces.Add(read);
        }

        return true;
    }

    /// <summary>S15F15, S15F17 and S15F39 - a bare <c>RCPSPEC</c>.</summary>
    internal static SecsItem NamespaceBody(string recipeNamespace)
        => SecsItem.A(recipeNamespace).Named("RCPSPEC");

    /// <summary>Reads a bare <c>RCPSPEC</c>, descending into a list of one.</summary>
    internal static bool TryReadNamespace(SecsItem? item, out string recipeNamespace)
    {
        recipeNamespace = string.Empty;

        if (item is null)
        {
            return false;
        }

        if (item.IsList)
        {
            return item.Count == 1 && TryReadNamespace(item.Items[0], out recipeNamespace);
        }

        recipeNamespace = Word(item);
        return recipeNamespace.Length > 0;
    }

    // --------------------------------------------------------------------- the recipe

    /// <summary>
    /// S15F9, S15F13, S15F23, S15F31, S15F37, S15F43, S15F53 and S20F25 -
    /// <c>L,2 { RCPSPEC, RCPID }</c>.
    /// </summary>
    /// <remarks>
    /// Eight pairs share this body, distinguished only by the stream and the function number - the
    /// upload request, the delete, the lock, the select, the existence question, the validate, the
    /// operation abort and stream 20's lock status. Worth naming once: a reader that went by shape
    /// rather than by function would answer any of them with any other.
    /// </remarks>
    internal static SecsItem RecipeNameBody(string recipeNamespace, string recipeId)
        => SecsItem.L(
            SecsItem.A(recipeNamespace).Named("RCPSPEC"),
            SecsItem.A(recipeId).Named("RCPID"));

    /// <summary>Reads a namespace-and-identifier body.</summary>
    internal static bool TryReadRecipeName(SecsItem? body, out string recipeNamespace, out string recipeId)
    {
        recipeNamespace = string.Empty;
        recipeId = string.Empty;

        if (body is null || !body.IsList || body.Count < 2)
        {
            return false;
        }

        recipeId = Word(body.Items[1]);

        // The identifier has to be there; the namespace may be empty, because a machine with one
        // unnamed namespace is the shape S15F1 would report as a single blank specification. The
        // store decides whether it knows that namespace - which is why one that is there and is not
        // a word is refused: read as empty, it named the unnamed one.
        return TryReadWord(body.Items[0], out recipeNamespace) && recipeId.Length > 0;
    }

    /// <summary>S15F5 - <c>L,3 { RCPSPEC, RCPID, LENGTH }</c>.</summary>
    internal static SecsItem DownloadRequestBody(RecipeDownloadRequest request)
        => SecsItem.L(
            SecsItem.A(request.Namespace).Named("RCPSPEC"),
            SecsItem.A(request.Id).Named("RCPID"),
            SecsItem.U4(request.Length).Named("LENGTH"));

    /// <summary>Reads S15F5. A body short of its length reads as a length of zero.</summary>
    /// <remarks>
    /// A length that is there is read as itself or refuses the request: it is what the store
    /// reserves and what S15F7's body is checked against, so one read as nought or clamped would
    /// grant a download the host never described.
    /// </remarks>
    internal static bool TryReadDownloadRequest(SecsItem? body, out RecipeDownloadRequest? request)
    {
        request = null;
        var length = 0u;

        if (!TryReadRecipeName(body, out var recipeNamespace, out var recipeId)
            || (body!.Count > 2 && !TryReadLength(body.Items[2], out length)))
        {
            return false;
        }

        request = new RecipeDownloadRequest
        {
            Namespace = recipeNamespace,
            Id = recipeId,
            Length = length,
        };

        return true;
    }

    /// <summary>S15F7 - <c>L,3 { RCPSPEC, RCPID, PPBODY }</c>.</summary>
    internal static SecsItem DownloadSendBody(string recipeNamespace, string recipeId, ReadOnlyMemory<byte> body)
        => SecsItem.L(
            SecsItem.A(recipeNamespace).Named("RCPSPEC"),
            SecsItem.A(recipeId).Named("RCPID"),
            BodyItem(body));

    /// <summary>Reads S15F7.</summary>
    /// <remarks>
    /// Exactly three items, and deliberately no tolerance for two: the third is the recipe, and a
    /// body of two could be a name with no recipe or a namespace-less recipe. Guessing would store
    /// an identifier as somebody's process.
    /// </remarks>
    internal static bool TryReadDownloadSend(
        SecsItem? body,
        out string recipeNamespace,
        out string recipeId,
        out ReadOnlyMemory<byte> recipe)
    {
        recipe = default;

        if (!TryReadRecipeName(body, out recipeNamespace, out recipeId) || body!.Count < 3)
        {
            return false;
        }

        return TryReadRecipeBody(body.Items[2], out recipe);
    }

    // ------------------------------------------------------------------ stream 20's download

    /// <summary>S20F9 - <c>L,4 { RCPSPEC, RCPID, RCPVER, LENGTH }</c>.</summary>
    /// <remarks>S15F5's body with the version third, where stream 20 puts it.</remarks>
    internal static SecsItem VersionedDownloadRequestBody(RecipeDownloadRequest request, RecipeVersion version)
        => SecsItem.L(
            SecsItem.A(request.Namespace).Named("RCPSPEC"),
            SecsItem.A(request.Id).Named("RCPID"),
            (version.Decode() ?? SecsItem.L()).Named("RCPVER"),
            SecsItem.U4(request.Length).Named("LENGTH"));

    /// <summary>Reads S20F9.</summary>
    /// <remarks>
    /// <strong>Four items or nothing</strong>, where S15F5's reader takes a body short of its
    /// length. A body of three is S15F5's shape, and reading its <c>LENGTH</c> as a version would
    /// grant a download of nought bytes for a version nobody named - so the generosity the stream
    /// 15 reader can afford is exactly the one this one cannot.
    /// </remarks>
    internal static bool TryReadVersionedDownloadRequest(
        SecsItem? body,
        out RecipeDownloadRequest? request,
        out RecipeVersion? version)
    {
        request = null;
        version = null;

        // The length reads the way S15F5's does - as itself, or not at all - so the two grants
        // cannot disagree about a body both of them would describe.
        if (!TryReadRecipeName(body, out var recipeNamespace, out var recipeId)
            || body!.Count < 4
            || !TryReadLength(body.Items[3], out var length))
        {
            return false;
        }

        version = RecipeVersion.From(body.Items[2]);
        request = new RecipeDownloadRequest { Namespace = recipeNamespace, Id = recipeId, Length = length };

        return true;
    }

    /// <summary>S20F11 - <c>L,4 { RCPSPEC, RCPID, RCPVER, PPBODY }</c>.</summary>
    /// <remarks>S15F7's body with the version third - the only row in the reference besides S19F7 that sets one.</remarks>
    internal static SecsItem VersionedDownloadSendBody(
        string recipeNamespace,
        string recipeId,
        RecipeVersion version,
        ReadOnlyMemory<byte> body)
        => SecsItem.L(
            SecsItem.A(recipeNamespace).Named("RCPSPEC"),
            SecsItem.A(recipeId).Named("RCPID"),
            (version.Decode() ?? SecsItem.L()).Named("RCPVER"),
            BodyItem(body));

    /// <summary>Reads S20F11.</summary>
    /// <remarks>
    /// Four items, for S15F7's reason: the fourth is the recipe and a body of three is S15F7's,
    /// whose third item is a recipe this reader would take for a version. The version is copied
    /// out by <see cref="RecipeVersion.From"/>, which encodes it - so nothing the store keeps is
    /// the arriving message's, the rule every other body in this package keeps.
    /// </remarks>
    internal static bool TryReadVersionedDownloadSend(
        SecsItem? body,
        out string recipeNamespace,
        out string recipeId,
        out RecipeVersion? version,
        out ReadOnlyMemory<byte> recipe)
    {
        version = null;
        recipe = default;

        if (!TryReadRecipeName(body, out recipeNamespace, out recipeId) || body!.Count < 4)
        {
            return false;
        }

        if (!TryReadRecipeBody(body.Items[3], out recipe))
        {
            return false;
        }

        version = RecipeVersion.From(body.Items[2]);

        return true;
    }

    /// <summary>S20F13 - <c>L,3 { RCPSPEC, RCPID, RCPVER }</c>.</summary>
    /// <remarks>
    /// S15F9's body with the version third, where stream 20 puts it. A recipe holding no version is
    /// asked for with a zero-length list, the item S15F4 reports for it.
    /// </remarks>
    internal static SecsItem VersionedUploadRequestBody(string recipeNamespace, string recipeId, RecipeVersion version)
        => SecsItem.L(
            SecsItem.A(recipeNamespace).Named("RCPSPEC"),
            SecsItem.A(recipeId).Named("RCPID"),
            (version.Decode() ?? SecsItem.L()).Named("RCPVER"));

    /// <summary>Reads S20F13.</summary>
    /// <remarks>
    /// <strong>Three items or nothing</strong>, for S20F9's reason: a body of two is S15F9's, and
    /// reading it as an upload of "no version" would hand back a recipe the host never asked for
    /// by version. The version is copied out by <see cref="RecipeVersion.From"/>.
    /// </remarks>
    internal static bool TryReadVersionedUploadRequest(
        SecsItem? body,
        out string recipeNamespace,
        out string recipeId,
        out RecipeVersion? version)
    {
        version = null;

        if (!TryReadRecipeName(body, out recipeNamespace, out recipeId) || body!.Count < 3)
        {
            return false;
        }

        version = RecipeVersion.From(body.Items[2]);

        return true;
    }

    /// <summary>S15F10 and S20F14 - <c>L,2 { RMACK, PPBODY }</c>.</summary>
    /// <remarks>
    /// <strong>The one reply in this package that carries both a code and data</strong>, which is
    /// what lets an upload be refused. Stream 8's S8F6 carries a body and no code at all, so a
    /// control program the machine does not have looks exactly like an empty one - this stream
    /// does not have that problem.
    /// </remarks>
    internal static SecsItem UploadBody(RecipeAcknowledgement acknowledgement, ReadOnlyMemory<byte> body)
        => SecsItem.L(
            CodeItem(acknowledgement),
            BodyItem(body));

    /// <summary>Reads S15F10 and S20F14.</summary>
    internal static bool TryReadUpload(
        SecsItem? body,
        out byte? code,
        out ReadOnlyMemory<byte> recipe)
    {
        code = null;
        recipe = default;

        if (body is null || !body.IsList || body.Count == 0)
        {
            return false;
        }

        code = ReadCode(body.Items[0]);

        if (code is null)
        {
            return false;
        }

        // A refusal stands whatever is beside it: a machine that sent only the code has answered,
        // and so has one that put a zero-length list where the recipe would be. An acceptance needs
        // its recipe, because without one the host would be handed an empty one.
        return code != 0 || (body.Count > 1 && TryReadRecipeBody(body.Items[1], out recipe));
    }

    // ------------------------------------------- the rename, the copy and the move

    /// <summary>S15F19 - <c>L,3 { RCPSPEC, RCPID, RCPIDNEW }</c>.</summary>
    /// <remarks>
    /// One namespace and two identifiers, which is the row rather than a reading: S15F21 carries
    /// two namespaces where this carries one, so a rename stays where the recipe is.
    /// </remarks>
    internal static SecsItem RenameBody(string recipeNamespace, string recipeId, string newRecipeId)
        => SecsItem.L(
            SecsItem.A(recipeNamespace).Named("RCPSPEC"),
            SecsItem.A(recipeId).Named("RCPID"),
            SecsItem.A(newRecipeId).Named("RCPIDNEW"));

    /// <summary>Reads S15F19.</summary>
    /// <remarks>
    /// Exactly three items, with no tolerance for two: two is the delete's body, and a rename read
    /// out of it would be a rename to nothing - which this reader refuses rather than reporting as
    /// an empty new name.
    /// </remarks>
    internal static bool TryReadRename(
        SecsItem? body,
        out string recipeNamespace,
        out string recipeId,
        out string newRecipeId)
    {
        newRecipeId = string.Empty;

        if (!TryReadRecipeName(body, out recipeNamespace, out recipeId) || body!.Count < 3)
        {
            return false;
        }

        newRecipeId = Word(body.Items[2]);

        return newRecipeId.Length > 0;
    }

    /// <summary>S15F21 - <c>L,4 { RCPSPEC, RCPID, RCPSPECDST, RCPIDDST }</c>.</summary>
    /// <remarks>
    /// The source pair then the destination pair, each in the order the four other rows put
    /// <c>RCPSPEC</c> and <c>RCPID</c> in. Nothing here is a choice: each undefined name extends
    /// the defined one two positions earlier.
    /// </remarks>
    internal static SecsItem CopyBody(
        string sourceNamespace,
        string sourceId,
        string destinationNamespace,
        string destinationId)
        => SecsItem.L(
            SecsItem.A(sourceNamespace).Named("RCPSPEC"),
            SecsItem.A(sourceId).Named("RCPID"),
            SecsItem.A(destinationNamespace).Named("RCPSPECDST"),
            SecsItem.A(destinationId).Named("RCPIDDST"));

    /// <summary>Reads S15F21.</summary>
    /// <remarks>
    /// Exactly four items. A destination namespace may be blank for the reason a source one may -
    /// a machine with one unnamed namespace - but a destination identifier may not, because there
    /// would be nothing to call the copy.
    /// </remarks>
    internal static bool TryReadCopy(
        SecsItem? body,
        out string sourceNamespace,
        out string sourceId,
        out string destinationNamespace,
        out string destinationId)
    {
        destinationNamespace = string.Empty;
        destinationId = string.Empty;

        if (!TryReadRecipeName(body, out sourceNamespace, out sourceId) || body!.Count < 4)
        {
            return false;
        }

        destinationId = Word(body.Items[3]);

        return TryReadWord(body.Items[2], out destinationNamespace) && destinationId.Length > 0;
    }

    /// <summary>S20F15 - <c>L,4 { RCPSPEC, RCPID, NEWRCPSPEC, NEWRCPID }</c>.</summary>
    /// <remarks>
    /// <strong>S15F21's body item for item</strong>, under the names stream 20 gives the second
    /// pair. <c>NEWRCPSPEC</c> and <c>NEWRCPID</c> are undefined and each extends, at the front, the
    /// defined name two positions earlier in the same body - <c>RCPIDNEW</c>'s position with the
    /// word on the other side, which is why the rival measure sees neither. The positions are what
    /// travel, so the bytes are the copy's.
    /// </remarks>
    internal static SecsItem MoveBody(
        string sourceNamespace,
        string sourceId,
        string destinationNamespace,
        string destinationId)
        => SecsItem.L(
            SecsItem.A(sourceNamespace).Named("RCPSPEC"),
            SecsItem.A(sourceId).Named("RCPID"),
            SecsItem.A(destinationNamespace).Named("NEWRCPSPEC"),
            SecsItem.A(destinationId).Named("NEWRCPID"));

    /// <summary>Reads S20F15.</summary>
    /// <remarks>
    /// The copy's reader, because the body is the copy's: four items, a destination namespace that
    /// may be blank and a destination identifier that may not.
    /// </remarks>
    internal static bool TryReadMove(
        SecsItem? body,
        out string sourceNamespace,
        out string sourceId,
        out string destinationNamespace,
        out string destinationId)
        => TryReadCopy(body, out sourceNamespace, out sourceId, out destinationNamespace, out destinationId);

    // ------------------------------------------------------------------- the lock

    /// <summary>S15F24 - <c>L,2 { RMACK, RCPLOCKID }</c>.</summary>
    /// <remarks>
    /// <strong>S15F10's body, item for item</strong> - a code and then a payload the dictionary
    /// does not define - which is what settles the nesting here rather than leaving it a guess.
    /// This package already writes and reads that pair, including the case the catalogue's item
    /// list cannot show: a refusal that carries no payload at all.
    /// </remarks>
    /// <param name="acknowledgement">The code.</param>
    /// <param name="token">The token, written only by the caller's choice - the equipment passes one with an acceptance alone.</param>
    /// <param name="tokenName">
    /// <c>RCPLOCKID</c> for S15F24 and <c>LOCKID</c> for S20F22, which is the same slot under
    /// stream 20's spelling: a code and then the token, in both rows.
    /// </param>
    internal static SecsItem LockReplyBody(
        RecipeAcknowledgement acknowledgement,
        RecipeLockToken? token,
        string tokenName = "RCPLOCKID")
        => SecsItem.L(
            CodeItem(acknowledgement),
            (token?.Decode() ?? SecsItem.L()).Named(tokenName));

    /// <summary>S20F21 - <c>L,3 { RCPSPEC, RCPID, OWNERID }</c>.</summary>
    /// <remarks>
    /// <para>
    /// S15F23 with the owner after the identifier, which is the whole of what the row adds - and
    /// the reason it is served: a host reads the owner back at S20F26, so S15F23 does less. The
    /// owner goes on the wire as the item it was given, for <see cref="OwnerSetBody"/>'s reason:
    /// <c>OWNERID</c> is undefined, a host writes it and only a host reads it, so nothing chooses.
    /// </para>
    /// <para>
    /// <strong>The reply is S15F24's</strong> under stream 20's spelling -
    /// <see cref="LockReplyBody"/> with <c>LOCKID</c> - and the token releases the lock at S15F25,
    /// because S20F23 is S15F25 item for item and stays out as a duplicate.
    /// </para>
    /// </remarks>
    internal static SecsItem OwnedLockBody(string recipeNamespace, string recipeId, SecsItem owner)
        => SecsItem.L(
            SecsItem.A(recipeNamespace).Named("RCPSPEC"),
            SecsItem.A(recipeId).Named("RCPID"),
            owner.Named("OWNERID"));

    /// <summary>Reads S20F21.</summary>
    /// <returns>Whether all three items were there.</returns>
    /// <remarks>
    /// The owner is copied out of the arriving item for <see cref="TryReadOwnerSet"/>'s reason: the
    /// store keeps it until the lock is released, and a payload of
    /// <see cref="SecsCodecOptions.PooledPayloadThreshold"/> bytes or more borrows a buffer the
    /// codec hands back when the message is disposed.
    /// </remarks>
    internal static bool TryReadOwnedLock(
        SecsItem? body,
        out string recipeNamespace,
        out string recipeId,
        out SecsItem owner)
        => TryReadOwnerSet(body, out recipeNamespace, out recipeId, out owner);

    /// <summary>S20F26 - <c>L,3 { RCPLOCK, OWNERID, LOCKID }</c>, or <c>L,0</c> for no such recipe.</summary>
    /// <remarks>
    /// <para>
    /// <strong><c>RCPLOCK</c> goes out as a <c>BOOLEAN</c></strong>, off the same family that
    /// gave <c>RCPEXIST</c> and <c>AUTOSEL</c> theirs: the reference defines fifteen items as
    /// <c>BOOLEAN</c>, every one a yes-or-no flag, and three of them - <c>RCPOWCODE</c>,
    /// <c>RCPRENAME</c>, <c>RCPUPDT</c> - are this family's own and named by no row. The refusal
    /// this row had was the sentence those two were refused on before that count was made.
    /// </para>
    /// <para>
    /// The owner and the token go out only for a lock, as S15F24's token goes out only with an
    /// acceptance: a recipe that is not locked has neither, whatever a store hands back. Each is
    /// copied in - the owner decoded out of its own bytes, the token out of its encoding - because
    /// an item handed to a message is disposed with it. Flat, three items, like S15F36's two: the
    /// request names one recipe, so there is nothing that repeats.
    /// </para>
    /// </remarks>
    internal static SecsItem LockStatusBody(RecipeLockStatus? status)
    {
        if (status is null)
        {
            return SecsItem.L();
        }

        return SecsItem.L(
            SecsItem.Boolean(status.IsLocked).Named("RCPLOCK"),
            (status.IsLocked && status.Owner is { } owner
                ? SecsItem.Decode(owner.ToByteArray())
                : SecsItem.L()).Named("OWNERID"),
            ((status.IsLocked ? status.Token?.Decode() : null) ?? SecsItem.L()).Named("LOCKID"));
    }

    /// <summary>Reads S20F26.</summary>
    /// <returns>
    /// The status, or <see langword="null"/> for a body whose lock state cannot be read. A
    /// zero-length body is the caller's, because it is an answer.
    /// </returns>
    /// <remarks>
    /// The flag must be a <c>BOOLEAN</c> to be read, as <c>AUTOSEL</c> must at S15F41: a lock
    /// state is the thing this row is for, and reading some other format as one would be choosing
    /// a meaning for it. The owner is decoded afresh and is the caller's to dispose; an empty list
    /// in either of the other two slots is this library's own way of writing "none" and reads as
    /// <see langword="null"/>.
    /// </remarks>
    internal static RecipeLockStatus? ReadLockStatus(SecsItem? body)
    {
        if (body is not { IsList: true, Count: > 0 })
        {
            return null;
        }

        var flag = body.Items[0];

        if (flag.IsList || flag.Format != SecsFormat.Boolean || flag.Count == 0)
        {
            return null;
        }

        SecsItem? owner = null;
        RecipeLockToken? token = null;

        if (body.Count > 1 && body.Items[1] is var carried && (!carried.IsList || carried.Count > 0))
        {
            owner = SecsItem.Decode(carried.ToByteArray());
        }

        if (body.Count > 2 && body.Items[2] is var minted && (!minted.IsList || minted.Count > 0))
        {
            token = RecipeLockToken.From(minted);
        }

        return new RecipeLockStatus
        {
            IsLocked = flag.GetSpan<bool>()[0],
            Owner = owner,
            Token = token,
        };
    }

    /// <summary>Reads S15F24 and S20F22.</summary>
    internal static bool TryReadLockReply(SecsItem? body, out byte? code, out RecipeLockToken? token)
    {
        code = null;
        token = null;

        if (body is null || !body.IsList || body.Count == 0)
        {
            return false;
        }

        code = ReadCode(body.Items[0]);

        if (code is null)
        {
            return false;
        }

        if (body.Count > 1)
        {
            var carried = body.Items[1];

            // An empty list is how this end writes "no token", and a refusal need not carry the
            // item at all - so both read as no lock rather than as a lock with no identity. A
            // token that arrived as something else, a list included, is kept as it came: what it
            // is inside is the machine's business and not this library's.
            if (!carried.IsList || carried.Count > 0)
            {
                token = RecipeLockToken.From(carried);
            }
        }

        return true;
    }

    /// <summary>S15F36 - <c>L,2 { RCPID, RCPVER }</c>, or <c>L,0</c> for nothing selected.</summary>
    /// <remarks>
    /// <strong>Flat, and read off S7F6.</strong> The reference records this reply as two items and
    /// no nesting, and the only served row anywhere here with the same recording is the process
    /// program request's reply - an identifier and a second field, flat. The empty list is the
    /// whole of "nothing is selected", which this row has no acknowledgement item to say any other
    /// way: S7F6, S7F26, S6F16, S6F20 and S6F28 all refuse the same way.
    /// </remarks>
    internal static SecsItem CurrentReplyBody(string recipeId, RecipeVersion? version)
        => SecsItem.L(
            SecsItem.A(recipeId).Named("RCPID"),
            (version?.Decode() ?? SecsItem.L()).Named("RCPVER"));

    /// <summary>Reads S15F36.</summary>
    /// <remarks>
    /// <see langword="false"/> is a body whose <c>RCPID</c> cannot be read. A zero-length body is
    /// nothing selected and is the caller's, because it is an answer. A body with an identifier and no second item reads as a
    /// selection with no version, because a machine that keeps no versions has none to send and
    /// S15F36 has no code to say so with.
    /// </remarks>
    internal static bool TryReadCurrentReply(SecsItem body, out string? recipeId, out RecipeVersion? version)
    {
        recipeId = null;
        version = null;

        if (!body.IsList || body.Count == 0)
        {
            return false;
        }

        var first = body.Items[0];

        // Read as S15F4's RCPID is, digits for a number included - one recipe has one name in both.
        // Text that is blank is a name with nothing in it, which is not one that cannot be read.
        recipeId = first.Count == 0 || first.Format.IsText() ? Word(first) : Name(first);

        if (recipeId is null)
        {
            return false;
        }

        if (body.Count > 1)
        {
            var carried = body.Items[1];

            // The same reading the lock token gets: an empty list is how this end writes "no
            // version", and anything else is kept as it came. What a version is inside is the
            // machine's business.
            if (!carried.IsList || carried.Count > 0)
            {
                version = RecipeVersion.From(carried);
            }
        }

        return true;
    }

    /// <summary>S15F25 - <c>L,3 { RCPSPEC, RCPID, RCPLOCKID }</c>.</summary>
    /// <remarks>S15F7's body, with the token where the recipe goes.</remarks>
    internal static SecsItem UnlockBody(string recipeNamespace, string recipeId, RecipeLockToken token)
        => SecsItem.L(
            SecsItem.A(recipeNamespace).Named("RCPSPEC"),
            SecsItem.A(recipeId).Named("RCPID"),
            (token.Decode() ?? SecsItem.L()).Named("RCPLOCKID"));

    /// <summary>Reads S15F25.</summary>
    /// <remarks>
    /// Exactly three items, like the download send and for the same reason. An item carrying
    /// nothing reads as an empty token rather than as a body this end could not understand: it is
    /// a token that will match no lock, which the store answers, and keeping the two apart is what
    /// lets the log say which happened.
    /// </remarks>
    internal static bool TryReadUnlock(
        SecsItem? body,
        out string recipeNamespace,
        out string recipeId,
        out RecipeLockToken? token)
    {
        token = null;

        if (!TryReadRecipeName(body, out recipeNamespace, out recipeId) || body!.Count < 3)
        {
            return false;
        }

        token = RecipeLockToken.From(body.Items[2]);

        return true;
    }

    // --------------------------------------------------------- acknowledgement codes

    /// <summary>S15F27 - <c>L,3 { RCPSPEC, RCPID, RCPATTRNAME }</c>.</summary>
    /// <remarks>
    /// <c>RCPATTRNAME</c> is undefined and its format is read off <c>RCPATTRID</c>, the
    /// dictionary's own recipe attribute identifier - a defined <c>A[n]</c> that no row names, which
    /// is the route <c>CJID</c>'s format was read by.
    /// </remarks>
    internal static SecsItem AttributeGetBody(string recipeNamespace, string recipeId, string attributeName)
        => SecsItem.L(
            SecsItem.A(recipeNamespace).Named("RCPSPEC"),
            SecsItem.A(recipeId).Named("RCPID"),
            SecsItem.A(attributeName).Named("RCPATTRNAME"));

    /// <summary>Reads S15F27.</summary>
    /// <returns>Whether all three items were there.</returns>
    internal static bool TryReadAttributeGet(
        SecsItem? body,
        out string recipeNamespace,
        out string recipeId,
        out string attributeName)
    {
        attributeName = string.Empty;

        if (!TryReadRecipeName(body, out recipeNamespace, out recipeId) || body!.Count < 3)
        {
            return false;
        }

        attributeName = Word(body.Items[2]);

        return attributeName.Length > 0;
    }

    /// <summary>S15F29 - <c>L,4 { RCPSPEC, RCPID, RCPATTRNAME, RCPATTRVAL }</c>.</summary>
    /// <remarks>
    /// The value goes on the wire as the item it was given, which is the whole reason this row is
    /// served: <c>RCPATTRVAL</c> has two candidate readings - the RCP family's own
    /// <c>RCPATTRDATA</c>, an <c>A[n]</c>, and E39's <c>ATTRDATA</c>, an <c>L[n]</c> - and nothing
    /// here chooses between them, because a SECS-II item carries its own format and the host that
    /// reads one back is the host that wrote it.
    /// </remarks>
    internal static SecsItem AttributeSetBody(
        string recipeNamespace,
        string recipeId,
        string attributeName,
        SecsItem value)
        => SecsItem.L(
            SecsItem.A(recipeNamespace).Named("RCPSPEC"),
            SecsItem.A(recipeId).Named("RCPID"),
            SecsItem.A(attributeName).Named("RCPATTRNAME"),
            value.Named("RCPATTRVAL"));

    /// <summary>Reads S15F29.</summary>
    /// <returns>Whether all four items were there.</returns>
    /// <remarks>
    /// <para>
    /// <strong>The value is copied out of the arriving item</strong>, for the reason
    /// <see cref="TryReadRecipeBody"/> copies a body: a payload of
    /// <see cref="SecsCodecOptions.PooledPayloadThreshold"/> bytes or more borrows a buffer the
    /// codec hands back to its pool when the message is disposed, and a store keeps what it is
    /// given. So the item here outlives the transaction and is the store's.
    /// </para>
    /// <para>
    /// Text never took that path - an <c>A[n]</c> decodes into a string - which is why the first
    /// draft of the attribute pair looked right: every test of it set text. An attribute is
    /// whatever item a host sent, and a <c>B[n]</c> of a kilobyte is one of them.
    /// </para>
    /// </remarks>
    internal static bool TryReadAttributeSet(
        SecsItem? body,
        out string recipeNamespace,
        out string recipeId,
        out string attributeName,
        out SecsItem value)
    {
        value = SecsItem.L();

        if (!TryReadAttributeGet(body, out recipeNamespace, out recipeId, out attributeName) || body!.Count < 4)
        {
            return false;
        }

        value = SecsItem.Decode(body.Items[3].ToByteArray());

        return true;
    }

    /// <summary>S15F28 and S15F52 - <c>L,2 { RCPATTRNAME, RCPATTRVAL }</c>.</summary>
    /// <remarks>
    /// <para>
    /// A flat body of two items, which is the shape S15F36 has and the reason neither row needed a
    /// nesting decided for it: the request named one attribute, so the reply carries that one. An
    /// attribute nobody set comes back as a zero-length value, the way five served rows in three
    /// packages say no without an acknowledgement item.
    /// </para>
    /// <para>
    /// <strong>The value is copied in, because an item handed to a message becomes that
    /// message's.</strong> Every other body here is built from fresh items - a version and a lock
    /// token each decode a new one out of their bytes - and this was the one place a store's own
    /// item went straight onto the wire, where the reply disposed it on its way out. The hazard was
    /// invisible for a chapter because every test set <em>text</em>, and text decodes into a string
    /// that owns nothing; a <c>B[n]</c> of a kilobyte owns a pooled buffer.
    /// </para>
    /// </remarks>
    internal static SecsItem AttributeBody(string attributeName, SecsItem? value)
        => SecsItem.L(
            SecsItem.A(attributeName).Named("RCPATTRNAME"),
            (value is null ? SecsItem.L() : SecsItem.Decode(value.ToByteArray())).Named("RCPATTRVAL"));

    // --------------------------------------------------------------------- the flags

    /// <summary>S15F38 - a bare <c>RCPEXIST</c>.</summary>
    /// <remarks>
    /// <para>
    /// <strong>A <c>BOOLEAN</c>, read off the reference's own family rather than guessed.</strong>
    /// <c>RCPEXIST</c> is undefined and has no twin row to read a slot off - which is what kept
    /// this pair out, on the ground that a flag nobody defines cannot be told from its opposite.
    /// The reference defines <strong>fifteen</strong> items as <c>BOOLEAN</c> and every one of them
    /// is a yes-or-no flag, including three of the recipe family's own that no row names -
    /// <c>RCPOWCODE</c>, <c>RCPRENAME</c> and <c>RCPUPDT</c>. So the format comes off a family the
    /// way <c>ACKC8</c>'s zero came off eight defined <c>ACKCn</c> siblings, and a boolean needs no
    /// code table to be told from its opposite - which is what S6F29's <c>NRED</c> went in on, by
    /// the narrower route of a slot.
    /// </para>
    /// <para>
    /// There is no acknowledgement in this reply and no third value, so a store that does not
    /// answer says it holds nothing. That is the only answer the row has.
    /// </para>
    /// </remarks>
    internal static SecsItem ExistenceReplyBody(bool exists)
        => SecsItem.Boolean(exists).Named("RCPEXIST");

    /// <summary>Reads S15F38.</summary>
    /// <returns>
    /// Whether the machine says it has the recipe, or <see langword="null"/> when what it said
    /// cannot be read.
    /// </returns>
    /// <remarks>
    /// No body and a zero-length one are <see langword="false"/>: that is how a reply here says
    /// there is no such thing.
    /// </remarks>
    internal static bool? ReadExistenceReply(SecsItem? body)
    {
        var item = body is { IsList: true, Count: 1 } ? body.Items[0] : body;

        if (item is null or { Count: 0 })
        {
            return false;
        }

        return !item.IsList && item.Format == SecsFormat.Boolean ? item.GetSpan<bool>()[0] : null;
    }

    /// <summary>Reads S15F28 and S15F52 - the <c>RCPATTRNAME</c> and the value.</summary>
    /// <returns>Whether there was an answer to read, a value being <see langword="null"/> where there is none.</returns>
    internal static bool TryReadAttributeReply(SecsItem? body, out string name, out SecsItem? value)
    {
        name = string.Empty;
        value = null;

        if (body is null or { Count: 0 })
        {
            return true;
        }

        if (body is not { IsList: true, Count: 2 } || !TryReadWord(body.Items[0], out name))
        {
            return false;
        }

        var carried = body.Items[1];

        // Decoded afresh out of the bytes that arrived, not handed back borrowed: a payload of
        // SecsCodecOptions.PooledPayloadThreshold bytes or more is decoded into a pooled buffer that
        // goes back to the pool when the reply is disposed.
        value = carried is { IsList: true, Count: 0 } ? null : SecsItem.Decode(carried.ToByteArray());

        return true;
    }

    // --------------------------------------------------------------------- the space

    /// <summary>S15F40 - <c>L,2 { SPACEAVAIL, SPACETOTAL }</c>, or a zero-length list.</summary>
    /// <remarks>
    /// <para>
    /// <strong>Both are <c>U4</c>, off the RM family's own <c>RMSPACE</c></strong> - a defined
    /// <c>U4[1]</c> no row names, the route <c>RCPATTRID</c> gives <c>RCPATTRNAME</c> a format by -
    /// and both count bytes of recipe body, <c>LENGTH</c>'s unit, because the space left is what a
    /// host compares with the <c>LENGTH</c> it is about to declare. See
    /// <see cref="RecipeNamespaceSpace"/>.
    /// </para>
    /// <para>
    /// <see langword="null"/> - no such namespace, or a store keeping no account - is a zero-length
    /// list: the row has no acknowledgement, and a reply without one says it has nothing to report
    /// by having nothing in it, as S15F4 does for a namespace that is not there.
    /// </para>
    /// </remarks>
    internal static SecsItem SpaceReplyBody(RecipeNamespaceSpace? space)
        => space is null
            ? SecsItem.L()
            : SecsItem.L(
                SecsItem.U4(space.Available).Named("SPACEAVAIL"),
                SecsItem.U4(space.Total).Named("SPACETOTAL"));

    /// <summary>Reads S15F40.</summary>
    /// <param name="body">The reply's body.</param>
    /// <param name="unreadable">
    /// Whether the body had something in it this reader could not use - as opposed to the
    /// zero-length list that means "nothing to report".
    /// </param>
    /// <returns>The space, or <see langword="null"/> when the machine reported none or none could be read.</returns>
    /// <remarks>
    /// Any unsigned format is read, and a signed one that is not negative, clamped to a <c>U4</c>.
    /// This is the one number in the package a clamp is right for, because <strong>a clamp keeps
    /// order and loses identity</strong> and a space is only ever ordered: a host compares it with
    /// the <c>LENGTH</c> it means to send, which is a <c>U4</c>, so every comparison it can make
    /// comes out the same for 4294967295 as for any figure above it. A machine with more than four
    /// gigabytes free is not lying, and refusing its answer would lose that.
    /// </remarks>
    internal static RecipeNamespaceSpace? ReadSpaceReply(SecsItem? body, out bool unreadable)
    {
        unreadable = false;

        if (body is null or { Count: 0 })
        {
            return null;
        }

        if (!body.IsList
            || body.Count != 2
            || !TryReadUnsigned(body.Items[0], out var available)
            || !TryReadUnsigned(body.Items[1], out var total))
        {
            unreadable = true;
            return null;
        }

        return new RecipeNamespaceSpace
        {
            Available = (uint)Math.Min(available, uint.MaxValue),
            Total = (uint)Math.Min(total, uint.MaxValue),
        };
    }

    // --------------------------------------------------------------------- the validate

    /// <summary>S15F44 - <c>L,2 { VALACK, L,n { RCPATTRNAME } }</c>.</summary>
    /// <remarks>
    /// <para>
    /// <strong>The shape is S2F46's, and the codes agree with it.</strong> <c>VALACK</c> is
    /// undefined, and an untabled acknowledgement reads zero as accepted off forty-one tabled
    /// <c>*ACK</c> items, with 1 the refusal <c>RMACK</c> uses. Its anagram <c>VLAACK</c> is a
    /// defined <c>B[1]</c> - 0 "accepted, match confirmed", 1 "mismatch detected" - named at S2F46,
    /// which <c>Barbatos.SecsGem.Gem</c> serves as an acknowledgement followed by a list of what it
    /// is about. That row gives the nesting, and its table puts the same two bytes on the wire, so
    /// whether the anagram is a rewording or a collision changes nothing here.
    /// </para>
    /// <para>
    /// <see langword="null"/> is 1 with no names: a store that gave no verdict has confirmed
    /// nothing. <c>RCPATTRNAME</c> is an <c>A[n]</c>, as at S15F27 and in every entry of S15F4.
    /// </para>
    /// </remarks>
    internal static SecsItem ValidationReplyBody(RecipeValidation? validation)
    {
        var names = validation?.AttributeNames ?? [];
        var items = new SecsItem[names.Count];

        for (var i = 0; i < items.Length; i++)
        {
            items[i] = SecsItem.A(names[i]).Named("RCPATTRNAME");
        }

        return SecsItem.L(
            SecsItem.B(validation is { IsValid: true } ? (byte)0 : (byte)1).Named("VALACK"),
            SecsItem.L(items));
    }

    /// <summary>Reads S15F44.</summary>
    /// <param name="body">The reply body.</param>
    /// <param name="code">The <c>VALACK</c> that arrived, for the log; <see langword="null"/> when there was none.</param>
    /// <returns>The verdict, or <see langword="null"/> when there is no code to read one off.</returns>
    /// <remarks>
    /// <para>
    /// Zero is valid and anything else is not, which is the one reading both routes to
    /// <c>VALACK</c> share. The names are read where they are text, as <c>Word</c> reads every
    /// identifier here, and <strong>one this end cannot read keeps its place as an empty
    /// one</strong>. It used to be skipped, which reported a machine that found fault with two
    /// attributes as having found fault with one. The verdict stands either way, so this is a list
    /// that is read short of a name and not one that is no answer.
    /// </para>
    /// <para>
    /// A bare code, or a list holding only one, is read as a verdict with no names - the reason is
    /// optional and the verdict is not, so a body that carries the one and not the other is still
    /// an answer.
    /// </para>
    /// </remarks>
    internal static RecipeValidation? ReadValidationReply(SecsItem? body, out byte? code)
    {
        code = body is { IsList: true, Count: > 0 } ? ReadCode(body.Items[0]) : ReadCode(body);

        if (code is not { } verdict)
        {
            return null;
        }

        List<string> names = [];

        if (body is { IsList: true, Count: > 1 } && body.Items[1] is { Count: > 0 } reasons)
        {
            // One name sent bare is a list of one, as it is in every list this host reads.
            foreach (var item in reasons.IsList ? reasons.Items : [reasons])
            {
                names.Add(Name(item) ?? string.Empty);
            }
        }

        return new RecipeValidation { IsValid = verdict == 0, AttributeNames = names };
    }

    /// <summary>S15F41 - <c>L,3 { RCPSPEC, RCPID, AUTOSEL }</c>.</summary>
    /// <remarks>
    /// <c>AUTOSEL</c> is the same case as <c>RCPEXIST</c> and goes out as a <c>BOOLEAN</c> for the
    /// same reason. What the flag <em>means</em> is this store's own business: E5 gives the
    /// transaction and never says when an auto-selected recipe would be selected, which is the
    /// recipe lock's position exactly.
    /// </remarks>
    internal static SecsItem AutoSelectBody(string recipeNamespace, string recipeId, bool automatic)
        => SecsItem.L(
            SecsItem.A(recipeNamespace).Named("RCPSPEC"),
            SecsItem.A(recipeId).Named("RCPID"),
            SecsItem.Boolean(automatic).Named("AUTOSEL"));

    /// <summary>Reads S15F41.</summary>
    /// <returns>Whether all three items were there.</returns>
    /// <remarks>
    /// The flag has to be a <c>BOOLEAN</c> to be read at all - an item of some other format is a
    /// body this end cannot use, and S15F42 has an <c>RMACK</c> to say so with, which is the
    /// difference from S15F38.
    /// </remarks>
    internal static bool TryReadAutoSelect(
        SecsItem? body,
        out string recipeNamespace,
        out string recipeId,
        out bool automatic)
    {
        automatic = false;

        if (!TryReadRecipeName(body, out recipeNamespace, out recipeId) || body!.Count < 3)
        {
            return false;
        }

        var flag = body.Items[2];

        if (flag.IsList || flag.Format != SecsFormat.Boolean || flag.Count == 0)
        {
            return false;
        }

        automatic = flag.GetSpan<bool>()[0];

        return true;
    }

    // -------------------------------------------------------------------- the owner

    /// <summary>S15F49 - <c>L,3 { RCPSPEC, RCPID, RCPOWNER }</c>.</summary>
    /// <remarks>
    /// <para>
    /// The owner goes on the wire as the item it was given, which is the whole reason this row is
    /// served and the reason it was refused for seven chapters. <c>RCPOWNER</c> is undefined and
    /// <em>does</em> have a rival the measure can see - <c>RCPOWCODE</c>, a defined
    /// <c>BOOLEAN[1]</c> that no row names - so the two readings differ as sharply as any pair in
    /// the reference: a name against a flag. They decide nothing here, because
    /// <strong>nothing in this library ever has to choose</strong>. A host that sends text stores
    /// text and a host that sends a boolean stores a boolean.
    /// </para>
    /// <para>
    /// What had been said about this row is that an owner travels host to machine, so the machine
    /// must parse what the host chose. Read against the stream it is in, it does not: <strong>no
    /// row anywhere in the reference reads a recipe owner back</strong>, and nothing in E5 says
    /// what owning a recipe prevents. So the store keeps the item and the application decides what
    /// ownership means - which is less invention than the recipe lock this package already ships,
    /// where E5 defines the transaction and never says what it blocks either.
    /// </para>
    /// </remarks>
    internal static SecsItem OwnerSetBody(string recipeNamespace, string recipeId, SecsItem owner)
        => SecsItem.L(
            SecsItem.A(recipeNamespace).Named("RCPSPEC"),
            SecsItem.A(recipeId).Named("RCPID"),
            owner.Named("RCPOWNER"));

    /// <summary>Reads S15F49.</summary>
    /// <returns>Whether all three items were there.</returns>
    /// <remarks>
    /// The owner is copied out of the arriving item for the reason
    /// <see cref="TryReadAttributeSet"/> copies a value: a store keeps what it is given, and a
    /// payload of <see cref="SecsCodecOptions.PooledPayloadThreshold"/> bytes or more borrows a
    /// buffer the codec hands back when the message is disposed.
    /// </remarks>
    internal static bool TryReadOwnerSet(
        SecsItem? body,
        out string recipeNamespace,
        out string recipeId,
        out SecsItem owner)
    {
        owner = SecsItem.L();

        if (!TryReadRecipeName(body, out recipeNamespace, out recipeId) || body!.Count < 3)
        {
            return false;
        }

        owner = SecsItem.Decode(body.Items[2].ToByteArray());

        return true;
    }

    // ------------------------------------------------------ the namespace attribute

    /// <summary>S15F51 - <c>L,2 { RCPSPEC, RCPATTRNAME }</c>.</summary>
    /// <remarks>
    /// S15F27 with the recipe taken out, which is what the row is: the same two undefined names
    /// read the same two ways - <c>RCPATTRNAME</c> off the dictionary's own <c>RCPATTRID</c>, and
    /// <c>RCPATTRVAL</c> off nothing, because a SECS-II item carries its own format. The reply is
    /// <see cref="AttributeBody"/>, shared with S15F28 so the two rows cannot disagree.
    /// </remarks>
    internal static SecsItem NamespaceAttributeGetBody(string recipeNamespace, string attributeName)
        => SecsItem.L(
            SecsItem.A(recipeNamespace).Named("RCPSPEC"),
            SecsItem.A(attributeName).Named("RCPATTRNAME"));

    /// <summary>Reads S15F51.</summary>
    /// <returns>Whether both items were there.</returns>
    internal static bool TryReadNamespaceAttributeGet(
        SecsItem? body,
        out string recipeNamespace,
        out string attributeName)
    {
        recipeNamespace = string.Empty;
        attributeName = string.Empty;

        if (body is null || !body.IsList || body.Count < 2)
        {
            return false;
        }

        // The namespace may be empty here for the reason it may be empty in a recipe body: a
        // machine with one unnamed namespace is what S15F1 reports as a single blank
        // specification. TryReadNamespace is no use for this row - it descends into a list of
        // ONE, which is what S15F15 and S15F17 carry.
        attributeName = Word(body.Items[1]);

        return TryReadWord(body.Items[0], out recipeNamespace) && attributeName.Length > 0;
    }

    // --------------------------------------------------------------------- the directory

    /// <summary>
    /// S15F4 - <c>L,n { L,4 { RCPID, RCPVER, LENGTH, L,m { L,2 { RCPATTRNAME, RCPATTRVAL } } } }</c>,
    /// and S20F4, the same with <c>RCPLOCK</c> after <c>LENGTH</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <strong>Read off S7F36, which is the same part of the same kind of pair.</strong> The
    /// formatted process program directory is a list of entries, one per program, and each entry is
    /// its row's items in order ending in a nested list of the group that repeats. This is that,
    /// with a recipe's columns - and the pair at the end is written by
    /// <see cref="AttributeBody"/>, so S15F4 and S15F28 cannot disagree about which of
    /// <c>RCPATTRNAME</c> and <c>RCPATTRVAL</c> comes first.
    /// </para>
    /// <para>
    /// A namespace with no recipes, and a namespace that is not there, are both the zero-length
    /// body: S15F4 carries no acknowledgement item, so this row says no the way S7F6, S7F26, S6F16,
    /// S6F20 and S6F28 do. S15F1 is where a host learns which namespaces exist.
    /// </para>
    /// </remarks>
    /// <param name="entries">The rows, or <see langword="null"/> for none.</param>
    /// <param name="withLock">
    /// Whether this is S20F4, which is S15F4 with <c>RCPLOCK</c> after <c>LENGTH</c> - and nothing
    /// else, so one writer serves both rows and they cannot drift apart. The flag is a
    /// <c>BOOLEAN</c>, read off the RCP family as S20F26's is; an entry whose store did not say
    /// carries a zero-length item there, the way a recipe with no version does one slot earlier.
    /// </param>
    internal static SecsItem DirectoryReplyBody(IReadOnlyList<RecipeDirectoryEntry>? entries, bool withLock = false)
    {
        if (entries is null || entries.Count == 0)
        {
            return SecsItem.L();
        }

        var rows = new List<SecsItem>(entries.Count);

        foreach (var entry in entries)
        {
            var attributes = new List<SecsItem>(entry.Attributes.Count);

            foreach (var attribute in entry.Attributes)
            {
                attributes.Add(AttributeBody(attribute.Name, attribute.Value));
            }

            rows.Add(withLock
                ? SecsItem.L(
                    SecsItem.A(entry.Id).Named("RCPID"),
                    (entry.Version?.Decode() ?? SecsItem.L()).Named("RCPVER"),
                    LengthOrNone(entry.Length),
                    (entry.IsLocked is { } locked ? SecsItem.Boolean(locked) : SecsItem.L()).Named("RCPLOCK"),
                    SecsItem.L(attributes))
                : SecsItem.L(
                    SecsItem.A(entry.Id).Named("RCPID"),
                    (entry.Version?.Decode() ?? SecsItem.L()).Named("RCPVER"),
                    LengthOrNone(entry.Length),
                    SecsItem.L(attributes)));
        }

        return SecsItem.L(rows);
    }

    /// <summary>Reads S15F4 and S20F4.</summary>
    /// <returns>
    /// <see langword="false"/> when the body is not a directory, an entry names no recipe, or an
    /// attribute in one has no name or no value.
    /// </returns>
    /// <remarks>
    /// <para>
    /// <strong>A directory of n is n, or no answer</strong>, and each entry is read for what it has:
    /// one with fewer items than four is a machine that keeps no versions, no lengths or no
    /// attributes and has nothing to put in those slots. What no entry can go without is the
    /// identifier. One without it used to be dropped as a row about nothing, on the reading S15F36
    /// gives an empty <c>RCPID</c> - but S15F36 answers one question about one recipe, where the
    /// recipe a directory leaves out is one the namespace does not hold, and a host sends it again.
    /// The attribute pairs are a list too, read as <c>Barbatos.SecsGem.Objects</c> reads S14F2's.
    /// </para>
    /// <para>
    /// <strong>Every value is copied out of the reply.</strong> A payload of
    /// <see cref="SecsCodecOptions.PooledPayloadThreshold"/> bytes or more is decoded into a buffer
    /// the codec returns to its pool when the message is disposed, and a directory is meant to be
    /// held - so the items here are fresh ones, decoded from the bytes that arrived, and are the
    /// caller's to dispose. The version is kept the way every opaque item in this package is kept,
    /// as its encoded bytes.
    /// </para>
    /// </remarks>
    /// <param name="body">The reply's body.</param>
    /// <param name="entries">The entries, which is empty for a zero-length body.</param>
    /// <param name="withLock">Whether this is S20F4, whose fourth item is <c>RCPLOCK</c> and whose attributes are fifth.</param>
    internal static bool TryReadDirectoryReply(
        SecsItem? body,
        out List<RecipeDirectoryEntry> entries,
        bool withLock = false)
    {
        entries = [];

        if (body is null || body.Count == 0)
        {
            return true;
        }

        if (!body.IsList)
        {
            return false;
        }

        List<RecipeDirectoryEntry> read = [];

        foreach (var row in body.Items)
        {
            if (!row.IsList || row.Count == 0 || Name(row.Items[0]) is not { } id)
            {
                return false;
            }

            RecipeVersion? version = null;

            if (row.Count > 1 && row.Items[1] is var carried && (!carried.IsList || carried.Count > 0))
            {
                version = RecipeVersion.From(carried);
            }

            uint? length = row.Count > 2 && TryReadLength(row.Items[2], out var measured) ? measured : null;

            // Only a BOOLEAN with a value in it says anything: a zero-length item is a store that
            // did not say, and another format would be a meaning this end chose for it.
            bool? locked = withLock
                && row.Count > 3
                && row.Items[3] is { IsList: false, Format: SecsFormat.Boolean, Count: > 0 } flag
                    ? flag.GetSpan<bool>()[0]
                    : null;

            var attributesAt = withLock ? 4 : 3;

            List<RecipeAttribute> attributes = [];

            if (row.Count > attributesAt && row.Items[attributesAt].Count > 0)
            {
                if (!row.Items[attributesAt].IsList)
                {
                    return false;
                }

                foreach (var pair in row.Items[attributesAt].Items)
                {
                    if (pair is not { IsList: true, Count: >= 2 } || Name(pair.Items[0]) is not { } name)
                    {
                        return false;
                    }

                    attributes.Add(new RecipeAttribute
                    {
                        Name = name,
                        Value = SecsItem.Decode(pair.Items[1].ToByteArray()),
                    });
                }
            }

            read.Add(new RecipeDirectoryEntry
            {
                Id = id,
                Version = version,
                Length = length,
                IsLocked = locked,
                Attributes = attributes,
            });
        }

        entries = read;
        return true;
    }

    // --------------------------------------------------------- stream 19's directory

    /// <summary>The sixteen characters <c>TIME</c> is, matching what the GEM package writes.</summary>
    private const string TimeFormat = "yyyyMMddHHmmssff";

    /// <summary>The forms a <c>TIME</c> is read in: this stack's sixteen, and GEM's fourteen and twelve.</summary>
    private static readonly string[] TimePatterns = [TimeFormat, "yyyyMMddHHmmss", "yyMMddHHmmss"];

    /// <summary>S19F4 - <c>L,n { L,3 { RCPID, RCPREV, TIME } }</c>.</summary>
    /// <remarks>
    /// <para>
    /// <strong>S15F4's nesting with stream 19's columns</strong>, which is S7F36's: a list of
    /// entries, one per recipe, each its row's items in order. S19F4 has no repeating group, so an
    /// entry ends at <c>TIME</c>. <c>RCPREV</c> is the version - it stands where <c>RCPVER</c>
    /// stands in S15F4 - and goes out as the item it is, zero-length where a recipe has none, the
    /// way S15F4 writes it.
    /// </para>
    /// <para>
    /// <c>TIME</c> is written in UTC in the sixteen characters the GEM package and
    /// <c>Barbatos.SecsGem.ProcessJobs</c> write, and as a zero-length <c>A</c> where the store did
    /// not say - an <c>A</c> because <c>TIME</c> is defined as one, where the undefined version and
    /// lock columns go out as an empty list.
    /// </para>
    /// <para>
    /// A namespace with no recipes and a namespace that is not there are both the zero-length body,
    /// as at S15F4: S19F4 carries no acknowledgement item either.
    /// </para>
    /// </remarks>
    internal static SecsItem TimedDirectoryReplyBody(IReadOnlyList<RecipeDirectoryEntry>? entries)
    {
        if (entries is null || entries.Count == 0)
        {
            return SecsItem.L();
        }

        var rows = new List<SecsItem>(entries.Count);

        foreach (var entry in entries)
        {
            rows.Add(SecsItem.L(
                SecsItem.A(entry.Id).Named("RCPID"),
                (entry.Version?.Decode() ?? SecsItem.L()).Named("RCPREV"),
                TimeItem(entry.StoredAt)));
        }

        return SecsItem.L(rows);
    }

    /// <summary>Writes a <c>TIME</c>: UTC in sixteen characters, or zero-length for none.</summary>
    internal static SecsItem TimeItem(DateTimeOffset? at)
        => (at is { } value
            ? SecsItem.A(value.UtcDateTime.ToString(TimeFormat, CultureInfo.InvariantCulture))
            : SecsItem.A(string.Empty)).Named("TIME");

    /// <summary>Reads S19F4.</summary>
    /// <param name="body">The reply's body.</param>
    /// <param name="unreadableTimes">How many entries carried a <c>TIME</c> in none of the forms it is read in.</param>
    /// <param name="entries">The entries, which is empty for a zero-length body.</param>
    /// <returns><see langword="false"/> when the body is not a directory or an entry names no recipe.</returns>
    /// <remarks>
    /// S15F4's reading, column for column where the two rows share one: every entry names a recipe
    /// or there is no answer, an entry with fewer items is read for what it has, and the version
    /// is a copy kept as its encoded bytes. A <c>TIME</c> that is zero-length is a machine that
    /// did not say; one that is text in another form is counted, so the host can log it, and read
    /// as not said - a host comparing two times must not be handed one this end guessed at.
    /// </remarks>
    internal static bool TryReadTimedDirectoryReply(
        SecsItem? body,
        out List<RecipeTimedDirectoryEntry> entries,
        out int unreadableTimes)
    {
        unreadableTimes = 0;
        entries = [];

        if (body is null || body.Count == 0)
        {
            return true;
        }

        if (!body.IsList)
        {
            return false;
        }

        List<RecipeTimedDirectoryEntry> read = [];

        foreach (var row in body.Items)
        {
            if (!row.IsList || row.Count == 0 || Name(row.Items[0]) is not { } id)
            {
                return false;
            }

            RecipeVersion? version = null;

            if (row.Count > 1 && row.Items[1] is var carried && (!carried.IsList || carried.Count > 0))
            {
                version = RecipeVersion.From(carried);
            }

            DateTimeOffset? storedAt = null;

            if (row.Count > 2 && row.Items[2] is { IsList: false, Count: > 0 } time)
            {
                storedAt = TryReadTime(time);

                if (storedAt is null)
                {
                    unreadableTimes++;
                }
            }

            read.Add(new RecipeTimedDirectoryEntry { Id = id, Version = version, StoredAt = storedAt });
        }

        entries = read;
        return true;
    }

    // A TIME in any of the three forms, as UTC. Text only: TIME is defined as an A, and a number
    // in its place would be a reading this end chose rather than one the dictionary gives.
    private static DateTimeOffset? TryReadTime(SecsItem item)
    {
        if (!item.Format.IsText())
        {
            return null;
        }

        return DateTime.TryParseExact(
            item.GetString().Trim(),
            TimePatterns,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var value)
            ? new DateTimeOffset(value, TimeSpan.Zero)
            : null;
    }

    /// <summary>Writes an <c>RMACK</c>.</summary>
    internal static SecsItem CodeItem(RecipeAcknowledgement acknowledgement)
        => SecsItem.B((byte)acknowledgement).Named("RMACK");

    /// <summary>Reads an acknowledgement code, descending into a list of one if that is what arrived.</summary>
    /// <returns>The code, or <see langword="null"/> when there is none to read.</returns>
    internal static byte? ReadCode(SecsItem? item)
    {
        if (item is null)
        {
            return null;
        }

        if (item.IsList)
        {
            return item.Count == 1 ? ReadCode(item.Items[0]) : null;
        }

        if (item.Count == 0)
        {
            // An item with no value in it has said nothing, and zero means accepted here - so
            // falling through to a default would turn silence into a yes.
            return null;
        }

        if (item.Format is SecsFormat.Binary or SecsFormat.U1)
        {
            return item.FirstValueOrDefault<byte>();
        }

        return TryReadUnsigned(item, out var value) && value <= byte.MaxValue ? (byte)value : null;
    }

    // ------------------------------------------------------------------- the pieces

    /// <summary>Writes a recipe body as the <c>B</c> the dictionary says <c>PPBODY</c> is.</summary>
    internal static SecsItem BodyItem(ReadOnlyMemory<byte> body)
        => SecsItem.B(body.ToArray()).Named("PPBODY");

    /// <summary>Reads a recipe body, copying it out of the arriving item.</summary>
    /// <remarks>
    /// Copied, because the item borrows pooled memory and is released with its message. Text is
    /// accepted as well as binary: a machine that wrote a recipe as an <c>A</c> is being loose
    /// rather than meaning something else, since <c>PPBODY</c> is defined as a <c>B</c>.
    /// </remarks>
    internal static bool TryReadRecipeBody(SecsItem? item, out ReadOnlyMemory<byte> body)
    {
        body = default;

        if (item is null || item.IsList)
        {
            return false;
        }

        if (item.Count == 0)
        {
            // An empty recipe is a legitimate thing to send: the store decides whether to take it.
            return true;
        }

        if (!item.Format.IsText() && item.Format is not SecsFormat.Binary)
        {
            return false;
        }

        body = Bytes(item);
        return true;
    }

    private static ReadOnlyMemory<byte> Bytes(SecsItem item)
    {
        if (item.IsList || item.Count == 0)
        {
            return default;
        }

        if (item.Format is SecsFormat.Binary && item.TryGetSpan<byte>(out var bytes))
        {
            return bytes.ToArray();
        }

        return item.Format.IsText()
            ? Encoding.Latin1.GetBytes(item.GetString())
            : default;
    }

    /// <summary>Reads a text field that may be empty, refusing one that is there and is not a word.</summary>
    private static bool TryReadWord(SecsItem item, out string word)
    {
        word = Word(item);

        return word.Length > 0 || item.Count == 0 || item.Format.IsText();
    }

    /// <summary>Reads a text field, taking a number as the digits it is written with.</summary>
    /// <remarks>Several numbers are not one name: the first of them is somebody else's.</remarks>
    private static string Word(SecsItem item)
    {
        if (item.IsList || item.Count == 0)
        {
            return string.Empty;
        }

        return item.Format.IsText()
            ? item.GetString().TrimEnd()
            : item.Count == 1 && TryReadUnsigned(item, out var value)
                ? value.ToString(CultureInfo.InvariantCulture)
                : string.Empty;
    }

    /// <summary>Reads the name an entry of a directory turns on.</summary>
    /// <returns>
    /// The name, or <see langword="null"/> for a blank one, a list, and a number holding several
    /// values.
    /// </returns>
    private static string? Name(SecsItem item) => Word(item) is { Length: > 0 } name ? name : null;

    /// <summary>Writes a recipe's length, or a zero-length item when its store keeps none.</summary>
    private static SecsItem LengthOrNone(uint? length)
        => (length is { } known ? SecsItem.U4(known) : SecsItem.U4()).Named("LENGTH");

    /// <summary>Reads a declared length - S15F5's and S20F9's <c>LENGTH</c>.</summary>
    /// <param name="item">The item.</param>
    /// <param name="length">The length.</param>
    /// <returns>Whether there was a number a <c>U4</c> holds.</returns>
    /// <remarks>
    /// One no <c>U4</c> holds is not read at all. It used to be clamped, under a rule every E5
    /// package here stated, and <strong>a clamp keeps order and loses identity</strong>: a declared
    /// length is ordered against a namespace's capacity, which the clamp kept, and matched against
    /// the body that arrives, which it did not - a grant for 4294967295 bytes is a grant for a body
    /// the host never described. The space reply is the other way round, and keeps its clamp.
    /// </remarks>
    private static bool TryReadLength(SecsItem item, out uint length)
    {
        length = 0;

        if (!TryReadUnsigned(item, out var wide) || wide > uint.MaxValue)
        {
            return false;
        }

        length = (uint)wide;
        return true;
    }

    /// <summary>Reads an unsigned field in whatever numeric format arrived.</summary>
    /// <remarks>
    /// Narrowed by <see cref="TryReadLength"/>, <see cref="ReadSpaceReply"/>
    /// and <see cref="ReadCode"/>, which each say what a value too wide for its field means.
    /// </remarks>
    private static bool TryReadUnsigned(SecsItem item, out ulong value)
    {
        value = 0;

        if (item.IsList || item.Count == 0)
        {
            return false;
        }

        switch (item.Format)
        {
            case SecsFormat.Binary:
            case SecsFormat.U1:
                value = item.FirstValueOrDefault<byte>();
                return true;
            case SecsFormat.U2:
                value = item.FirstValueOrDefault<ushort>();
                return true;
            case SecsFormat.U4:
                value = item.FirstValueOrDefault<uint>();
                return true;
            case SecsFormat.U8:
                value = item.FirstValueOrDefault<ulong>();
                return true;
            case SecsFormat.I1:
                return NonNegative(item.FirstValueOrDefault<sbyte>(), out value);
            case SecsFormat.I2:
                return NonNegative(item.FirstValueOrDefault<short>(), out value);
            case SecsFormat.I4:
                return NonNegative(item.FirstValueOrDefault<int>(), out value);
            case SecsFormat.I8:
                return NonNegative(item.FirstValueOrDefault<long>(), out value);
            default:
                return false;
        }
    }

    private static bool NonNegative(long signed, out ulong value)
    {
        value = signed < 0 ? 0 : (ulong)signed;
        return signed >= 0;
    }
}
