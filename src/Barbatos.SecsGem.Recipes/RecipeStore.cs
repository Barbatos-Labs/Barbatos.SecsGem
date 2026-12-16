// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;
using System.Globalization;

namespace Barbatos.SecsGem.Recipes;

/// <summary>
/// The recipes an equipment holds, and what it will do with them.
/// </summary>
/// <remarks>
/// <para>
/// Twenty-nine methods: one for each of the twenty-three stream 15 pairs this package implements,
/// and six for stream 20, whose directory shares S15F3's - as stream 19's does. Each is awaited inside the transaction the
/// host is waiting on, so none should be slow - writing a recipe to flash while a host holds its
/// T3 open is how a download times out.
/// </para>
/// <para>
/// <strong>Nine of the twenty-nine have no body and twenty do</strong>, and the line between them is
/// when they arrived rather than what they do. The nine shipped with this interface; everything
/// from the rename onwards came later, so they are
/// <see href="https://learn.microsoft.com/dotnet/csharp/language-reference/proposals/csharp-8.0/default-interface-methods">default
/// implementations</see> that refuse, and a store written against the nine still compiles. The
/// default is <see cref="RecipeAcknowledgement.Rejected"/>, which is also the honest answer: a
/// machine that will not rename a recipe says so with the one refusal code S15F20 has, and E5 has
/// no code for "I do not implement this".
/// <c>IObjectProvider</c> in <c>Barbatos.SecsGem.Objects</c> is the same arrangement for the same
/// reason.
/// </para>
/// </remarks>
public interface IRecipeStore
{
    /// <summary>Lists the namespaces this machine has - S15F1.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Them. Empty is a legitimate answer.</returns>
    /// <remarks>
    /// <c>RCPSPEC</c> is an <c>A[n]</c> and the reference gives it no vocabulary, so what a
    /// namespace is called is the two ends' own business and nothing here interprets it.
    /// </remarks>
    ValueTask<IReadOnlyList<string>> ListNamespacesAsync(CancellationToken cancellationToken);

    /// <summary>Lists the recipes in one namespace - S15F3 and S20F3, answered by S15F4 and S20F4.</summary>
    /// <param name="recipeNamespace">Which namespace - <c>RCPSPEC</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>
    /// One entry per recipe, or <see langword="null"/> when there is no such namespace - which is
    /// also what the default answers, a store written against an earlier version of this interface
    /// serving no directory.
    /// </returns>
    /// <remarks>
    /// <para>
    /// <strong>The row the shape measure was carrying, and it lost.</strong> Every item of S15F4
    /// was already carried in this package - <c>RCPID</c> everywhere, <c>RCPVER</c> untouched at
    /// S15F36, <c>LENGTH</c> read at S15F5, <c>RCPATTRNAME</c> and <c>RCPATTRVAL</c> at S15F27 and
    /// S15F29 - so the nesting was the whole of what was left, and a nesting here comes from a
    /// served sibling and never from the catalogue's item list. S7F36 is that sibling: see
    /// <see cref="RecipeDirectoryEntry"/>, which is where the argument is written down.
    /// </para>
    /// <para>
    /// <strong>A host cannot tell <see langword="null"/> from an empty namespace</strong>, because
    /// S15F4 carries no acknowledgement item and both go out as a zero-length body - the
    /// convention S7F6, S7F26, S6F16, S6F20 and S6F28 all use. The distinction is kept here for a
    /// caller holding the store directly; a host asks S15F1 which namespaces there are.
    /// </para>
    /// <para>
    /// The order is the store's to choose and both stores here sort by identifier, so a host can
    /// diff two answers - the reason <see cref="ListNamespacesAsync"/> sorts. The attributes of one
    /// recipe are sorted by name for the same reason.
    /// </para>
    /// <para>
    /// The entries' attribute values are items a store already holds, so they are the store's to
    /// dispose and not the caller's - the rule <see cref="GetAttributeAsync"/> states. A host
    /// reading the reply instead gets copies: see <see cref="RecipeHost.RequestDirectoryAsync"/>.
    /// </para>
    /// <para>
    /// <strong>One listing answers both streams' directories.</strong> S20F4 is S15F4 with
    /// <c>RCPLOCK</c> after the length, so a store that fills in
    /// <see cref="RecipeDirectoryEntry.IsLocked"/> serves both rows from this one member, and one
    /// that leaves it <see langword="null"/> still serves S20F3 - with a zero-length item in that
    /// slot rather than a <see langword="false"/> it cannot vouch for.
    /// </para>
    /// </remarks>
    ValueTask<IReadOnlyList<RecipeDirectoryEntry>?> ListRecipesAsync(
        string recipeNamespace,
        CancellationToken cancellationToken)
        => ValueTask.FromResult<IReadOnlyList<RecipeDirectoryEntry>?>(null);

    /// <summary>Creates a namespace - S15F15.</summary>
    /// <param name="recipeNamespace">What to call it.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was created.</returns>
    ValueTask<RecipeAcknowledgement> CreateNamespaceAsync(
        string recipeNamespace,
        CancellationToken cancellationToken);

    /// <summary>Deletes a namespace - S15F17.</summary>
    /// <param name="recipeNamespace">Which one.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was deleted.</returns>
    /// <remarks>
    /// <strong>The more destructive of this package's two deletes</strong>, and the reason
    /// <see cref="RecipeInMemoryStore"/> refuses a namespace that still holds recipes. That refusal
    /// is the store's choice, not E5's - S15F18 carries one refusal code and no way to say why.
    /// </remarks>
    ValueTask<RecipeAcknowledgement> DeleteNamespaceAsync(
        string recipeNamespace,
        CancellationToken cancellationToken);

    /// <summary>Decides whether a recipe may be sent - S15F5.</summary>
    /// <param name="request">Which namespace, what it will be called, and how large the host says it is.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the host may send it.</returns>
    /// <remarks>The cheap place to say no: after the grant, the next message is the whole recipe.</remarks>
    ValueTask<RecipeAcknowledgement> RequestDownloadAsync(
        RecipeDownloadRequest request,
        CancellationToken cancellationToken);

    /// <summary>Takes a recipe the host sent - S15F7.</summary>
    /// <param name="recipeNamespace">Which namespace.</param>
    /// <param name="recipeId">What it is called.</param>
    /// <param name="body">The recipe, already copied out of the arriving message.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was stored.</returns>
    ValueTask<RecipeAcknowledgement> SaveAsync(
        string recipeNamespace,
        string recipeId,
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken);

    /// <summary>Decides whether a recipe may be sent with a version - S20F9.</summary>
    /// <param name="request">Which namespace, what it will be called, and how large the host says it is.</param>
    /// <param name="version">The version the host says it is sending - <c>RCPVER</c>, as the item that arrived.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the host may send it. <strong>The default refuses.</strong></returns>
    /// <remarks>
    /// <para>
    /// <strong>Stream 20's grant, and the first member here that answers a row outside stream
    /// 15.</strong> S20F9 is S15F5 with a version named, and it is served because its send is:
    /// S20F11 is one of the two rows in the whole reference that set a recipe version beside a
    /// body, and nothing in stream 15 sets one. See the package README on why that row and not
    /// S19F7, the other one.
    /// </para>
    /// <para>
    /// A store that keeps versions should <strong>bind the version to the grant</strong> - refuse
    /// a send under this grant that names another version, and refuse a stream 15 send under it at
    /// all - which is what both shipped stores do, by the rule that already checks the namespace
    /// at the grant and at the send. The default refuses so that a store written before this
    /// existed says no here, cheaply, rather than granting a download it would then refuse at
    /// <see cref="SaveAsync(string, string, RecipeVersion, ReadOnlyMemory{byte}, CancellationToken)"/>
    /// after the whole recipe has crossed the wire.
    /// </para>
    /// </remarks>
    ValueTask<RecipeAcknowledgement> RequestDownloadAsync(
        RecipeDownloadRequest request,
        RecipeVersion version,
        CancellationToken cancellationToken)
        => ValueTask.FromResult(RecipeAcknowledgement.Rejected);

    /// <summary>Takes a recipe the host sent with a version - S20F11.</summary>
    /// <param name="recipeNamespace">Which namespace.</param>
    /// <param name="recipeId">What it is called.</param>
    /// <param name="version">The version - <c>RCPVER</c>, as the item that arrived. Already copied out of the message.</param>
    /// <param name="body">The recipe, already copied out of the arriving message.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was stored. <strong>The default refuses.</strong></returns>
    /// <remarks>
    /// <para>
    /// What this adds over <see cref="SaveAsync(string, string, ReadOnlyMemory{byte}, CancellationToken)"/>
    /// is the one thing a host can read back: the version S15F4 reports for every recipe and S15F36
    /// for the selected one. Until this row was served every <c>RCPVER</c> in those replies came
    /// from the application's own door, because no row in stream 15 sets one.
    /// </para>
    /// <para>
    /// <strong>And the stream 15 send should clear it.</strong> A version describes a body, so a
    /// recipe sent again without one has no version any more - otherwise S15F4 would report a
    /// version for bytes that are not that version, and a host has no row to ask which.
    /// </para>
    /// </remarks>
    ValueTask<RecipeAcknowledgement> SaveAsync(
        string recipeNamespace,
        string recipeId,
        RecipeVersion version,
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken)
        => ValueTask.FromResult(RecipeAcknowledgement.Rejected);

    /// <summary>Hands a recipe back - S15F9, answered by S15F10.</summary>
    /// <param name="recipeNamespace">Which namespace.</param>
    /// <param name="recipeId">Which recipe.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it could be read, and the recipe when it could.</returns>
    /// <remarks>
    /// <strong>The one reply in this package that carries a code and data together</strong>, so an
    /// upload can be refused without the host having to guess from an empty body. Stream 8's S8F6
    /// has no code at all, which is why <c>Barbatos.SecsGem.ControlPrograms</c> advises asking the
    /// revision first; nothing like that is needed here.
    /// </remarks>
    ValueTask<(RecipeAcknowledgement Acknowledgement, ReadOnlyMemory<byte> Body)> LoadAsync(
        string recipeNamespace,
        string recipeId,
        CancellationToken cancellationToken);

    /// <summary>Hands a recipe back if it is the version named - S20F13, answered by S20F14.</summary>
    /// <param name="recipeNamespace">Which namespace.</param>
    /// <param name="recipeId">Which recipe.</param>
    /// <param name="version">The version the host asked for - <c>RCPVER</c>, as the item that arrived. Already copied out of the message.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>
    /// Whether it could be read <em>as that version</em>, and the recipe when it could.
    /// <strong>The default refuses.</strong>
    /// </returns>
    /// <remarks>
    /// <para>
    /// <strong>Stream 20's upload, and the row the unobservable-addition measure lost by question
    /// four.</strong> It was refused because S20F14 does not echo <c>RCPVER</c>, so a host told
    /// Accepted could not learn which version it was getting. That reason refuses S20F9 as surely,
    /// whose reply is one <c>RMACK</c> and echoes nothing - and S20F9 is served, because the store
    /// binds the version and refuses a send that names another. The same move makes this one
    /// observable: <strong>Accepted means the version named is the version held</strong>, so the
    /// host learns the version from the question it asked.
    /// </para>
    /// <para>
    /// Both shipped stores hold one version per recipe and compare it with
    /// <see cref="RecipeVersion.AreSame"/>, which counts "no version" as one answer: a recipe a
    /// stream 15 send left with none is matched by a zero-length <c>RCPVER</c>, the same item S15F4
    /// reports for it, and refused for any version with values in it. A mismatch and a missing
    /// recipe are both Rejected, because <c>RMACK</c> has one refusal code. A lock does not refuse
    /// an upload, which is a read - S15F9 does not either.
    /// </para>
    /// <para>
    /// <strong>What this does not do is show a second revision.</strong> A store that kept several
    /// versions of one recipe could answer this for each of them, and that is the thing S15F45's
    /// compare needs and still does not have: no served row creates, lists or fetches a revision
    /// beside the current one, and against a one-version store this row fetches the current one by
    /// another key. An application store that keeps history may answer from it; nothing else in
    /// this package will show the host what it holds.
    /// </para>
    /// </remarks>
    ValueTask<(RecipeAcknowledgement Acknowledgement, ReadOnlyMemory<byte> Body)> LoadAsync(
        string recipeNamespace,
        string recipeId,
        RecipeVersion version,
        CancellationToken cancellationToken)
        => ValueTask.FromResult<(RecipeAcknowledgement, ReadOnlyMemory<byte>)>((RecipeAcknowledgement.Rejected, default));

    /// <summary>Deletes a recipe - S15F13.</summary>
    /// <param name="recipeNamespace">Which namespace.</param>
    /// <param name="recipeId">Which recipe.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was deleted.</returns>
    ValueTask<RecipeAcknowledgement> DeleteAsync(
        string recipeNamespace,
        string recipeId,
        CancellationToken cancellationToken);

    /// <summary>Selects a recipe for the next run - S15F31.</summary>
    /// <param name="recipeNamespace">Which namespace.</param>
    /// <param name="recipeId">Which recipe.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was selected.</returns>
    /// <remarks>
    /// Selecting is not running: stream 15 has no message that starts a process, and S15F33 - the
    /// execution status, which would say whether one is running - is among the rows this package
    /// leaves out. <c>RCPSTATE</c> is undefined, and the nearest the dictionary comes is
    /// <c>RCPSTAT</c>, a <c>U1[1]</c> <strong>with no code table at all</strong> - so even taking
    /// the spelling as a misprint there are no states to report, and the undefined name is the
    /// whole body of S15F34.
    /// </remarks>
    ValueTask<RecipeAcknowledgement> SelectAsync(
        string recipeNamespace,
        string recipeId,
        CancellationToken cancellationToken);

    /// <summary>Aborts whatever recipe operation is in flight - S15F53.</summary>
    /// <param name="recipeNamespace">Which namespace.</param>
    /// <param name="recipeId">Which recipe.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether anything was aborted.</returns>
    /// <remarks>Aborting is not deleting - S15F13 is the message that deletes a recipe, and S15F17 the one that deletes a namespace.</remarks>
    ValueTask<RecipeAcknowledgement> AbortAsync(
        string recipeNamespace,
        string recipeId,
        CancellationToken cancellationToken);

    /// <summary>Renames a recipe - S15F19.</summary>
    /// <param name="recipeNamespace">Which namespace. The rename stays inside it.</param>
    /// <param name="recipeId">What it is called now.</param>
    /// <param name="newRecipeId">What to call it - <c>RCPIDNEW</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was renamed. The default refuses.</returns>
    /// <remarks>
    /// <para>
    /// <strong>One namespace and two identifiers</strong>, which is the row and not a choice: S15F19
    /// carries a single <c>RCPSPEC</c>, where S15F21 carries two. So a recipe cannot be renamed into
    /// another namespace - that is what the copy is for.
    /// </para>
    /// <para>
    /// <c>RCPIDNEW</c> has no definition, and this package carries it anyway because
    /// <strong>both of its readings are the same format</strong>: it extends <c>RCPID</c>, which
    /// sits beside it in the body as an <c>A[n]</c>, and it is an exact anagram of the dictionary's
    /// unused <c>RCPNEWID</c>, also an <c>A[n]</c>. A rival spelling that puts the same bytes on
    /// the wire decides nothing, and item names do not travel - SECS-II bodies are positional.
    /// </para>
    /// </remarks>
    ValueTask<RecipeAcknowledgement> RenameAsync(
        string recipeNamespace,
        string recipeId,
        string newRecipeId,
        CancellationToken cancellationToken)
        => ValueTask.FromResult(RecipeAcknowledgement.Rejected);

    /// <summary>Copies a recipe - S15F21.</summary>
    /// <param name="sourceNamespace">Which namespace to copy from - <c>RCPSPEC</c>.</param>
    /// <param name="sourceId">Which recipe - <c>RCPID</c>.</param>
    /// <param name="destinationNamespace">Which namespace to copy into - <c>RCPSPECDST</c>.</param>
    /// <param name="destinationId">What to call the copy - <c>RCPIDDST</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was copied. The default refuses.</returns>
    /// <remarks>
    /// <strong>The firmest of this package's three inferences.</strong> <c>RCPSPECDST</c> and
    /// <c>RCPIDDST</c> are undefined, and each extends a name that is in the same body, two
    /// positions earlier, carrying the same kind of value: source namespace, source identifier,
    /// destination namespace, destination identifier. Neither has a competing definition anywhere -
    /// unlike <c>RCPIDNEW</c>, which at least has an anagram to argue with - so there is nothing to
    /// correct and nothing to choose.
    /// </remarks>
    ValueTask<RecipeAcknowledgement> CopyAsync(
        string sourceNamespace,
        string sourceId,
        string destinationNamespace,
        string destinationId,
        CancellationToken cancellationToken)
        => ValueTask.FromResult(RecipeAcknowledgement.Rejected);

    /// <summary>Renames a recipe and moves it to another namespace, in one step - S20F15.</summary>
    /// <param name="sourceNamespace">Which namespace it is in - <c>RCPSPEC</c>.</param>
    /// <param name="sourceId">What it is called - <c>RCPID</c>.</param>
    /// <param name="destinationNamespace">Which namespace it goes to - <c>NEWRCPSPEC</c>. May be the source's.</param>
    /// <param name="destinationId">What it will be called - <c>NEWRCPID</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was moved. <strong>The default refuses.</strong></returns>
    /// <remarks>
    /// <para>
    /// <strong>Stream 20's rename and move, and what it is worth is that it is one step.</strong>
    /// Stream 15 does the same with <see cref="CopyAsync"/> and then
    /// <see cref="DeleteAsync"/>, and a host doing it that way can be left with both - a locked
    /// source copies, because a copy is a read, and then refuses the delete. Here the answer is
    /// one <c>RMACK</c>: <see cref="RecipeAcknowledgement.Accepted"/> means the recipe is under the
    /// new name and not the old one, and <see cref="RecipeAcknowledgement.Rejected"/> means
    /// <strong>nothing changed</strong>.
    /// </para>
    /// <para>
    /// The refusal this replaced said a host could not know that: "<c>RMACK</c> has one refusal
    /// code, so a host told Rejected cannot learn whether the source survived". True of the code
    /// and not the reason, because it is as true of <see cref="RenameAsync"/> and
    /// <see cref="CopyAsync"/>, whose replies are the same one code - a host told Rejected at
    /// S15F20 learns that the recipe still has its old name only because the store renames in one
    /// step or not at all. So the guarantee is the store's to give: check everything before
    /// changing anything, and leave nothing changed when its own write fails. An implementation
    /// that cannot is better off keeping the default.
    /// </para>
    /// <para>
    /// What travels with the recipe is what travels at <see cref="RenameAsync"/>: its attributes,
    /// its owner, its version, its auto-select flag and the selection. What refuses it is what
    /// refuses the rename and the copy between them: a lock on the source, a destination name that
    /// is taken - including the name it already has - and a destination namespace that does not
    /// exist, which is created at S15F15 and never by a move. With the destination namespace equal
    /// to the source's this is <see cref="RenameAsync"/> exactly, and both shipped stores answer
    /// the two from one method.
    /// </para>
    /// </remarks>
    ValueTask<RecipeAcknowledgement> MoveAsync(
        string sourceNamespace,
        string sourceId,
        string destinationNamespace,
        string destinationId,
        CancellationToken cancellationToken)
        => ValueTask.FromResult(RecipeAcknowledgement.Rejected);

    /// <summary>Locks a recipe - S15F23, answered by S15F24.</summary>
    /// <param name="recipeNamespace">Which namespace.</param>
    /// <param name="recipeId">Which recipe.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was locked, and the token when it was. The default refuses.</returns>
    /// <remarks>
    /// <para>
    /// <strong>The token is the store's to mint and the store's to recognise</strong>, because
    /// <c>RCPLOCKID</c> is defined nowhere - see <see cref="RecipeLockToken"/> for why carrying it
    /// opaquely loses nothing. A store that returns <see cref="RecipeAcknowledgement.Accepted"/>
    /// with no token leaves S15F24 carrying a code and an empty item, which a host reads as a lock
    /// it cannot release; return one or refuse.
    /// </para>
    /// <para>
    /// What a lock <em>means</em> is the store's too. E5 says only that there is one; nothing in
    /// stream 15 says a locked recipe cannot be deleted, and
    /// <see cref="RecipeInMemoryStore"/> makes that rule because a lock nobody honours is a lock in
    /// name only.
    /// </para>
    /// </remarks>
    ValueTask<(RecipeAcknowledgement Acknowledgement, RecipeLockToken? Token)> LockAsync(
        string recipeNamespace,
        string recipeId,
        CancellationToken cancellationToken)
        => ValueTask.FromResult<(RecipeAcknowledgement, RecipeLockToken?)>((RecipeAcknowledgement.Rejected, null));

    /// <summary>Releases a lock - S15F25.</summary>
    /// <param name="recipeNamespace">Which namespace.</param>
    /// <param name="recipeId">Which recipe.</param>
    /// <param name="token">The token S15F24 handed out, as it arrived back.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was released. The default refuses.</returns>
    /// <remarks>
    /// The token comes back as the item it went out as, so a store compares it with
    /// <see cref="RecipeLockToken.Matches"/> or with whatever it keeps alongside its own locks.
    /// There is no code for "wrong token" - S15F26 carries one <c>RMACK</c> - so a refusal here
    /// says nothing about why, which is the shape of every refusal in this stream.
    /// </remarks>
    ValueTask<RecipeAcknowledgement> UnlockAsync(
        string recipeNamespace,
        string recipeId,
        RecipeLockToken token,
        CancellationToken cancellationToken)
        => ValueTask.FromResult(RecipeAcknowledgement.Rejected);

    /// <summary>Locks a recipe and records who took the lock - S20F21, answered by S20F22.</summary>
    /// <param name="recipeNamespace">Which namespace - <c>RCPSPEC</c>.</param>
    /// <param name="recipeId">Which recipe - <c>RCPID</c>.</param>
    /// <param name="owner">Who is taking it - <c>OWNERID</c>. <strong>The store's</strong> from here on, as an owner set at S15F49 is.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was locked, and the token when it was. The default refuses.</returns>
    /// <remarks>
    /// <para>
    /// <strong>S15F23 with an owner beside it</strong>, and served for the owner: this was refused
    /// against S15F23 as a duplicate on the ground that <c>OWNERID</c> is read back only by
    /// S20F26, a row that was refused itself. S20F25 is served now, so the owner is a column a
    /// host can read - and an addition a host can read means the stream 15 row does
    /// <em>less</em>, which is the firmer-row measure's own rule. Both are illustrations, so there
    /// was no firmer source to break the tie either.
    /// </para>
    /// <para>
    /// <c>OWNERID</c> is undefined and is <c>RCPOWNER</c>'s case exactly: a host sends it and only
    /// a host reads it back, so nothing has to choose a format and the item that arrived is the
    /// item that comes back at <see cref="GetLockStatusAsync"/>. The token is
    /// <see cref="LockAsync(string, string, CancellationToken)"/>'s, and a lock taken here is
    /// released by S15F25 like any other - S20F23 is S15F25 item for item, and is not served.
    /// </para>
    /// <para>
    /// The default refuses rather than taking an anonymous lock, because a store that dropped the
    /// owner would then report a lock S20F26 says nobody took.
    /// </para>
    /// </remarks>
    ValueTask<(RecipeAcknowledgement Acknowledgement, RecipeLockToken? Token)> LockAsync(
        string recipeNamespace,
        string recipeId,
        SecsItem owner,
        CancellationToken cancellationToken)
        => ValueTask.FromResult<(RecipeAcknowledgement, RecipeLockToken?)>((RecipeAcknowledgement.Rejected, null));

    /// <summary>Reports whether a recipe is locked, by whom and with what - S20F25, answered by S20F26.</summary>
    /// <param name="recipeNamespace">Which namespace - <c>RCPSPEC</c>.</param>
    /// <param name="recipeId">Which recipe - <c>RCPID</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>
    /// The status, or <see langword="null"/> when there is no such recipe. The default answers
    /// <see langword="null"/>.
    /// </returns>
    /// <remarks>
    /// <para>
    /// <strong>Served on a family, the way the existence question and the auto-select flag
    /// were.</strong> The whole row turns on <c>RCPLOCK</c>, which is undefined - and the refusal
    /// said a lock state nobody defines cannot tell locked from unlocked, which is the sentence
    /// <c>RCPEXIST</c> was refused on until the reference's fifteen <c>BOOLEAN</c>s were counted.
    /// Every one of them is a yes-or-no flag, three of them this family's own. See
    /// <see cref="RecipeLockStatus"/> for the other two fields.
    /// </para>
    /// <para>
    /// <strong>This is the row that asks which recipes are locked</strong>, which stream 15 never
    /// had - so a host that lost a token can read it back and release its own lock. The token is
    /// the store's to disclose: a store that keeps it back reports the rest with a null
    /// <see cref="RecipeLockStatus.Token"/>.
    /// </para>
    /// <para>
    /// <see langword="null"/> goes out as a zero-length S20F26, because the row carries no
    /// acknowledgement item - the way five served rows in three packages say no without one. A
    /// recipe that is there and not locked is a status, not a <see langword="null"/>.
    /// </para>
    /// </remarks>
    ValueTask<RecipeLockStatus?> GetLockStatusAsync(
        string recipeNamespace,
        string recipeId,
        CancellationToken cancellationToken)
        => ValueTask.FromResult<RecipeLockStatus?>(null);

    /// <summary>Reports which recipe of a namespace is selected - S15F35.</summary>
    /// <param name="recipeNamespace">Which namespace - <c>RCPSPEC</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>
    /// The selected recipe's identifier and its version, or <see langword="null"/> when nothing is
    /// selected in that namespace. The default answers <see langword="null"/>.
    /// </returns>
    /// <remarks>
    /// <para>
    /// <strong>The read-back of <see cref="SelectAsync"/>, and the reason this row went in.</strong>
    /// A host that restarts, or one that took over from another, has no record of what the machine
    /// is set up to run, and sending S15F31 again would change the selection rather than report it.
    /// That is the argument that served S6F27 for S2F35's link table and S7F35 for the formatted
    /// half's directory.
    /// </para>
    /// <para>
    /// <strong>Nothing selected is a zero-length body on the wire</strong>, because S15F36 carries
    /// no acknowledgement item - the same convention S7F6, S7F26, S6F16, S6F20 and S6F28 use, and
    /// the reason this row's shape was readable after all. The refusal it replaces said no served
    /// row of this package answers a request with a multi-item body and no acknowledgement, which
    /// is true of this package and was never true of the repository: S7F6 is a <c>PPID</c> and a
    /// <c>PPBODY</c>, flat, and this body is an identifier and a second field exactly like it.
    /// </para>
    /// <para>
    /// <c>RCPVER</c> is undefined and is carried untouched - see <see cref="RecipeVersion"/> for why
    /// a label needs no format. A store that keeps no versions answers with a null one and the row
    /// sends a zero-length item, which is a different fact from nothing being selected and arrives
    /// as a different body.
    /// </para>
    /// </remarks>
    ValueTask<(string RecipeId, RecipeVersion? Version)?> CurrentAsync(
        string recipeNamespace,
        CancellationToken cancellationToken)
        => ValueTask.FromResult<(string, RecipeVersion?)?>(null);

    /// <summary>Reads one attribute of a recipe - S15F27, answered by S15F28.</summary>
    /// <param name="recipeNamespace">Which namespace - <c>RCPSPEC</c>.</param>
    /// <param name="recipeId">Which recipe - <c>RCPID</c>.</param>
    /// <param name="attributeName">Which attribute - <c>RCPATTRNAME</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The value, or <see langword="null"/> when there is none. The default has none.</returns>
    /// <remarks>
    /// <para>
    /// <strong>Both names in this pair are undefined and neither had to be guessed.</strong>
    /// <c>RCPATTRNAME</c> reads off <c>RCPATTRID</c> - the dictionary's own recipe attribute
    /// identifier, a defined <c>A[n]</c> that no row names - which is the route <c>CJID</c> was read
    /// by. <c>RCPATTRVAL</c> needed no route at all, and that is the finding this pair went in on.
    /// </para>
    /// <para>
    /// It was refused for chapters because its two candidate readings <em>differ</em>: the RCP
    /// family's own <c>RCPATTRDATA</c> is a defined <c>A[n]</c> and E39's <c>ATTRDATA</c>, which
    /// ten rows name and three of them served, is a defined <c>L[n]</c> - text against a list. True,
    /// and it decides nothing, because <strong>a SECS-II item carries its own format</strong>. The
    /// value a host set arrives as the item it was sent as, is stored whole, and goes back as
    /// itself; nothing here chooses between the two readings, and the host that reads it is the host
    /// that wrote it. That is <c>DSDATA</c>'s answer, <c>ITEMDATA</c>'s and the recipe lock token's.
    /// </para>
    /// <para>
    /// The same reading serves S15F51, the namespace attribute, which was refused beside this pair
    /// for one chapter on the ground that a namespace attribute has no set row - so the machine
    /// would be minting a value a host must parse. It mints nothing: the value comes from the
    /// application as an item, exactly as stream 21's item attributes do, and stream 21 has no set
    /// row either. <see cref="GetNamespaceAttributeAsync"/> is that row.
    /// </para>
    /// <para>
    /// <strong>Whatever a store hands back stays the store's.</strong> <c>RecipeCodec</c> copies the
    /// value into S15F28, into S15F52 and into every entry of S15F4, and disposes nothing it was
    /// handed - so a store may return the item it is holding, and a store that holds bytes may
    /// return a fresh one. The two shipped here do one each and no host can tell, and the rule
    /// reaches <see cref="GetNamespaceAttributeAsync"/> and
    /// <see cref="RecipeInMemoryStore.Owner"/> unchanged. This is the contract
    /// <c>IItemStore.AttributesAsync</c> states for the same pair of E39 items in
    /// <c>Barbatos.SecsGem.ItemTransfer</c>, and saying it in one place per interface is what the
    /// sweep for this defect was short of: the rule was in the codec's remarks and nowhere a store's
    /// author would read it.
    /// </para>
    /// </remarks>
    ValueTask<SecsItem?> GetAttributeAsync(
        string recipeNamespace,
        string recipeId,
        string attributeName,
        CancellationToken cancellationToken)
        => ValueTask.FromResult<SecsItem?>(null);

    /// <summary>Sets one attribute of a recipe - S15F29.</summary>
    /// <param name="recipeNamespace">Which namespace - <c>RCPSPEC</c>.</param>
    /// <param name="recipeId">Which recipe - <c>RCPID</c>.</param>
    /// <param name="attributeName">Which attribute - <c>RCPATTRNAME</c>.</param>
    /// <param name="value">The value - <c>RCPATTRVAL</c>. **The store's** from here on; see the remarks.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was set. The default refuses.</returns>
    /// <remarks>
    /// <para>
    /// One attribute per message, because the row carries one name and one value. The value is
    /// handed over as a <see cref="SecsItem"/> rather than as bytes or as a string: a store that
    /// re-encoded it would be choosing one of the two readings after all, and a host that set a
    /// list would read back text.
    /// </para>
    /// <para>
    /// <strong>The item becomes the store's, and a store that keeps it must be able to.</strong>
    /// The equipment copies the value out of the arriving message before calling this - a payload
    /// of a kilobyte or more borrows a buffer the codec hands back to its pool when the message is
    /// disposed - so what arrives here outlives the transaction. An application calling this
    /// directly hands over an item it must not then dispose.
    /// </para>
    /// </remarks>
    ValueTask<RecipeAcknowledgement> SetAttributeAsync(
        string recipeNamespace,
        string recipeId,
        string attributeName,
        SecsItem value,
        CancellationToken cancellationToken)
        => ValueTask.FromResult(RecipeAcknowledgement.Rejected);

    /// <summary>Records who owns a recipe - S15F49, answered by S15F50.</summary>
    /// <param name="recipeNamespace">Which namespace - <c>RCPSPEC</c>.</param>
    /// <param name="recipeId">Which recipe - <c>RCPID</c>.</param>
    /// <param name="owner">Who - <c>RCPOWNER</c>. <strong>The store's</strong> from here on, as a value set at S15F29 is.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was recorded. The default refuses.</returns>
    /// <remarks>
    /// <para>
    /// <strong>The owner is a <see cref="SecsItem"/> and not a string, which is what let this row
    /// in.</strong> <c>RCPOWNER</c> is undefined and has a rival the measure can see -
    /// <c>RCPOWCODE</c>, a defined <c>BOOLEAN[1]</c> named by no row - so its two readings differ
    /// about every byte: a name against a flag. Neither is chosen. A host that sends text sets
    /// text, a host that sends a boolean sets a boolean, and the item it arrived as is what comes
    /// back out of <see cref="RecipeInMemoryStore.Owner"/>.
    /// </para>
    /// <para>
    /// <strong>No row reads an owner back</strong>, which is this pair's one real peculiarity and
    /// not a reason to refuse it: stream 21's attributes have no row that <em>sets</em> one and
    /// <c>Barbatos.SecsGem.ItemTransfer</c> serves the get, stream 8 has no row that gives a control
    /// program a revision and serves the rest. A capability whose other half is the store's API is
    /// this repository's normal shape, and so is one with no read-back at all - stream 10's
    /// terminal has had one method since it was written.
    /// </para>
    /// <para>
    /// What the ownership <em>means</em> is the application's, because E5 says nothing about it.
    /// That is the recipe lock's position exactly: the standard defines the transaction and never
    /// says what it prevents, and this store's answer is to record the fact and block nothing.
    /// </para>
    /// </remarks>
    ValueTask<RecipeAcknowledgement> SetOwnerAsync(
        string recipeNamespace,
        string recipeId,
        SecsItem owner,
        CancellationToken cancellationToken)
        => ValueTask.FromResult(RecipeAcknowledgement.Rejected);

    /// <summary>Reads one attribute of a namespace - S15F51, answered by S15F52.</summary>
    /// <param name="recipeNamespace">Which namespace - <c>RCPSPEC</c>.</param>
    /// <param name="attributeName">Which attribute - <c>RCPATTRNAME</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The value, or <see langword="null"/> when there is none. The default has none.</returns>
    /// <remarks>
    /// <para>
    /// S15F27 with the recipe taken out, and refused for chapters because the reference gives a
    /// namespace attribute <strong>no set row anywhere</strong> - so the machine, it was said,
    /// would be minting a value a host has to parse. <strong>The machine does not mint it and this
    /// library never could</strong>: the value arrives from the application as a
    /// <see cref="SecsItem"/> through <see cref="RecipeInMemoryStore.SetNamespaceAttribute"/>, and
    /// an item carries its own format. S21F3 is the same row with the same missing half, served by
    /// <c>Barbatos.SecsGem.ItemTransfer</c> through the same kind of door.
    /// </para>
    /// <para>
    /// It is a <em>namespace</em> attribute, so a store that keeps none answers
    /// <see langword="null"/> and S15F52 goes out with a zero-length value - the way five served
    /// rows in three packages say no without an acknowledgement item. There is no code to tell
    /// "no such namespace" from "no such attribute", and the row has no item for one.
    /// </para>
    /// <para>
    /// <strong>What comes back stays the store's</strong>, as it does at
    /// <see cref="GetAttributeAsync"/> and for the identical reason: S15F52 is built by the same
    /// code as S15F28 and it copies. Said here as well as there because a rule a store's author
    /// has to go looking for is the rule that was missed once already.
    /// </para>
    /// </remarks>
    ValueTask<SecsItem?> GetNamespaceAttributeAsync(
        string recipeNamespace,
        string attributeName,
        CancellationToken cancellationToken)
        => ValueTask.FromResult<SecsItem?>(null);

    /// <summary>Says whether a recipe is there - S15F37, answered by S15F38.</summary>
    /// <param name="recipeNamespace">Which namespace - <c>RCPSPEC</c>.</param>
    /// <param name="recipeId">Which recipe - <c>RCPID</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it is. The default says it is not.</returns>
    /// <remarks>
    /// <para>
    /// <strong>Served on a family rather than on a slot.</strong> <c>RCPEXIST</c> is undefined and
    /// has no twin row to read a slot off, which is what kept this pair out: a flag nobody defines
    /// cannot be told from its opposite. The reference defines <strong>fifteen</strong> items as
    /// <c>BOOLEAN</c> and every one is a yes-or-no flag - three of them the recipe family's own,
    /// named by no row: <c>RCPOWCODE</c>, <c>RCPRENAME</c> and <c>RCPUPDT</c>. So the format comes
    /// off a family the way <c>ACKC8</c>'s zero came off eight defined <c>ACKCn</c> siblings, and a
    /// boolean needs no code table to be told from its opposite.
    /// </para>
    /// <para>
    /// A host could already learn this from S15F3, which lists a namespace - so this row is the
    /// cheap question where that is the whole directory. <strong>The default is
    /// <see langword="false"/></strong> because S15F38 carries one boolean, no acknowledgement and
    /// no zero-length convention: a store that does not answer has no third thing to say.
    /// </para>
    /// </remarks>
    ValueTask<bool> ExistsAsync(
        string recipeNamespace,
        string recipeId,
        CancellationToken cancellationToken)
        => ValueTask.FromResult(false);

    /// <summary>Sets whether a recipe is selected automatically - S15F41, answered by S15F42.</summary>
    /// <param name="recipeNamespace">Which namespace - <c>RCPSPEC</c>.</param>
    /// <param name="recipeId">Which recipe - <c>RCPID</c>.</param>
    /// <param name="automatic">The flag - <c>AUTOSEL</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was set. The default refuses.</returns>
    /// <remarks>
    /// <para>
    /// <c>AUTOSEL</c> is <c>RCPEXIST</c>'s case and reads the same way, off the same family of
    /// fifteen. What the flag <em>means</em> is this store's invention, because E5 defines the
    /// transaction and never says when an auto-selected recipe would be selected - the recipe
    /// lock's position exactly, where the standard gives the transaction and leaves out every
    /// consequence. <see cref="RecipeInMemoryStore.IsAutomatic"/> is how an application reads the
    /// flag and decides for itself; nothing in this package selects anything because of it.
    /// </para>
    /// <para>
    /// Refused for a recipe that is not there and for one that is locked, like every other
    /// mutation here.
    /// </para>
    /// </remarks>
    ValueTask<RecipeAcknowledgement> SetAutoSelectAsync(
        string recipeNamespace,
        string recipeId,
        bool automatic,
        CancellationToken cancellationToken)
        => ValueTask.FromResult(RecipeAcknowledgement.Rejected);

    /// <summary>Validates a recipe - S15F43, answered by S15F44.</summary>
    /// <param name="recipeNamespace">Which namespace - <c>RCPSPEC</c>.</param>
    /// <param name="recipeId">Which recipe - <c>RCPID</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>
    /// The machine's verdict, or <see langword="null"/> when it gives none - no such recipe, or no
    /// rules to judge it by. The default gives none.
    /// </returns>
    /// <remarks>
    /// <para>
    /// <strong>Refused, last, on a sentence this package already contradicted.</strong>
    /// The reply names attributes, and the row was kept out because "nothing declares what a
    /// recipe's attributes are" - while S15F4, served, lists every recipe's attributes and S15F27
    /// and S15F29 get and set them. A reason that would refuse rows this package answers was never
    /// the reason, and the verdict beside the names is an untabled acknowledgement read the way this
    /// repository reads every one: see <see cref="RecipeValidation"/>.
    /// </para>
    /// <para>
    /// <strong>What makes a recipe valid is the machine's own</strong>, so neither shipped store
    /// invents a rule: each takes a validator from the application and asks it, and without one
    /// answers <see langword="null"/>. <see langword="null"/> goes out as <c>VALACK</c> 1 with no
    /// names - "not confirmed", because zero is a confirmation and only a machine that checked can
    /// give one. That is S7F21's lesson the other way round: answering yes to something this
    /// library cannot perform is the one answer that would be false.
    /// </para>
    /// <para>
    /// A read, so a locked recipe is validated like any other. Nothing is written down: a verdict
    /// is computed from what is held, like stream 7's grant, so a restart has nothing in flight to
    /// end.
    /// </para>
    /// </remarks>
    ValueTask<RecipeValidation?> ValidateAsync(
        string recipeNamespace,
        string recipeId,
        CancellationToken cancellationToken)
        => ValueTask.FromResult<RecipeValidation?>(null);

    /// <summary>Reports how much recipe a namespace can still take - S15F39, answered by S15F40.</summary>
    /// <param name="recipeNamespace">Which namespace - <c>RCPSPEC</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>
    /// The space, or <see langword="null"/> when the namespace does not exist or the store keeps no
    /// account of space. The default is <see langword="null"/>.
    /// </returns>
    /// <remarks>
    /// <para>
    /// <strong>Both figures are in <c>LENGTH</c>'s unit, bytes of recipe body</strong>, because
    /// what a host does with them is compare the space left with the <c>LENGTH</c> it is about to
    /// declare at S15F5 - see <see cref="RecipeNamespaceSpace"/>. A store that answers should make
    /// the comparison true: grant a download whose length is no more than the space it reported,
    /// unless it refuses for another reason. Both shipped stores do, by reserving each grant's
    /// length against its namespace until the recipe arrives.
    /// </para>
    /// <para>
    /// <see langword="null"/> goes out as a zero-length S15F40, which is how a reply with no
    /// acknowledgement item says it has nothing to report - S15F4 for a namespace that does not
    /// exist, S7F6, S6F16 - and a store that keeps no account is the one case where reporting a
    /// figure would be inventing one. That is the default, so a store written before this existed
    /// says nothing rather than something false.
    /// </para>
    /// </remarks>
    ValueTask<RecipeNamespaceSpace?> GetSpaceAsync(
        string recipeNamespace,
        CancellationToken cancellationToken)
        => ValueTask.FromResult<RecipeNamespaceSpace?>(null);
}

/// <summary>
/// A recipe store that keeps everything in memory.
/// </summary>
/// <remarks>
/// <para>
/// Enough for a simulator, a test, or a controller that passes recipes straight on. Anything that
/// must survive a restart writes its own store; there is no snapshot pair here, for the reason the
/// other transfer packages give - a recipe is not state a machine claims about itself.
/// </para>
/// <para>
/// <strong>Seven of its rules are its own and not E5's</strong>, because S15F6, F8, F14, F16, F18,
/// F20, F22, F24, F26, F32 and F54 each carry one refusal code and no way to say why. Each is
/// tested where it is made:
/// </para>
/// <list type="bullet">
/// <item><description>A download must be granted before it is sent, and the grant names the recipe.</description></item>
/// <item><description><c>LENGTH</c> is compared with what arrives - possible here because <c>PPBODY</c> is a <c>B</c>.</description></item>
/// <item><description>A namespace must exist before a recipe goes into it.</description></item>
/// <item><description>A namespace that still holds recipes is not deleted.</description></item>
/// <item><description>A name that is taken is not written over - not by a rename, not by a move, not by a copy, not by a namespace create.</description></item>
/// <item><description>A locked recipe is not changed: not sent over, not deleted, not renamed or moved, and its owner is not set.</description></item>
/// <item><description>A lock is released only by the token it was taken with.</description></item>
/// </list>
/// <para>
/// The third and fourth have no counterpart in streams 8, 13 or 21, because stream 15 is the only
/// one of the four with a <strong>two-level space</strong>: it can create and delete the container
/// as well as the contents. The last two have no counterpart anywhere here, because stream 15 is
/// the only stream in this repository with a lock - and E5 defines the transaction without saying
/// what a lock prevents, so <strong>everything the lock actually stops is this class's
/// invention</strong>. A machine of somebody else's may honour it differently, and a host cannot
/// tell from the wire: S15F24 says a lock was taken and nothing says what it is worth.
/// </para>
/// </remarks>
public sealed class RecipeInMemoryStore : IRecipeStore
{
    private readonly ConcurrentDictionary<string, bool> _namespaces = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<(string Namespace, string Id), ReadOnlyMemory<byte>> _recipes = new();
    private readonly ConcurrentDictionary<(string Namespace, string Id), Grant> _granted = new();
    // A lock and whoever took it, as ONE value: S20F26 reports both, and a status read between
    // two dictionaries could see a lock without the owner it was taken with.
    private readonly ConcurrentDictionary<(string Namespace, string Id), HeldLock> _locks = new();

    // Keyed by the attribute's name as well as the recipe's, because S15F27 asks for one attribute
    // by name and S15F29 sets one. The value is the item that arrived: see IRecipeStore for why
    // nothing here re-encodes it.
    private readonly ConcurrentDictionary<(string Namespace, string Id, string Attribute), SecsItem> _attributes = new();

    // The owner of a recipe - S15F49 - and the attributes of a NAMESPACE - S15F51. Two
    // dictionaries rather than one, because they are keyed differently and because only one of
    // them is ever written by a host: an owner is what a host told the machine, where a namespace
    // attribute has no set row anywhere in the reference and reaches this store through
    // SetNamespaceAttribute. RecipeFileStore writes the first down and not the second, and says
    // why.
    private readonly ConcurrentDictionary<(string Namespace, string Id), SecsItem> _owners = new();

    // The version of a recipe - RCPVER, which S15F4 and S15F36 both carry and which no row in
    // stream 15 sets. Two rows in the whole reference do, S20F11 and S19F7, and the first is served
    // here: so a version reaches this store from a host's download, or from the application's own
    // door, which is stream 21's position for an item attribute and stream 8's for a named control
    // program. A stream 15 download clears it, because a version describes the body it came with.
    private readonly ConcurrentDictionary<(string Namespace, string Id), RecipeVersion> _versions = new();

    // When each recipe's body was stored - the TIME S19F4 reports beside the version. It travels
    // the way the version does, because it describes the same thing: the body the version names.
    private readonly ConcurrentDictionary<(string Namespace, string Id), DateTimeOffset> _stored = new();
    private readonly TimeProvider _timeProvider;

    // The auto-select flag a host set at S15F41. Only the recipes whose flag is ON are in here,
    // because a boolean per recipe is a set of the ones it is true for.
    private readonly ConcurrentDictionary<(string Namespace, string Id), bool> _automatic = new();
    private readonly ConcurrentDictionary<(string Namespace, string Attribute), SecsItem> _namespaceAttributes = new();

    private long _minted;

    /// <summary>Creates an empty store whose times come from the system clock.</summary>
    public RecipeInMemoryStore()
        : this(TimeProvider.System)
    {
    }

    /// <summary>Creates an empty store whose times come from <paramref name="timeProvider"/>.</summary>
    /// <param name="timeProvider">
    /// Where the time a body was stored comes from - the <c>TIME</c> S19F4 reports. The hosting
    /// extensions pass the container's, which is what lets a test drive it.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="timeProvider"/> is <see langword="null"/>.</exception>
    public RecipeInMemoryStore(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        _timeProvider = timeProvider;
    }

    /// <summary>Gets or sets the largest recipe this store will take. Default one mebibyte.</summary>
    /// <remarks>
    /// A declared length beyond this is refused at S15F5, which is what the request exists for.
    /// It is a limit on one recipe and not a space, so S15F40 does not report it: a namespace with
    /// room for ten megabytes still refuses one recipe of two if this is one, and says so with the
    /// one refusal code every other reason here shares. See <see cref="NamespaceCapacity"/>.
    /// </remarks>
    public uint MaximumLength { get; set; } = 1024 * 1024;

    /// <summary>
    /// Gets or sets how many bytes of recipe body each namespace holds at most, or
    /// <see langword="null"/> - the default - for no limit and no account of space.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <strong>What S15F40 reports, in <c>LENGTH</c>'s unit</strong> - see
    /// <see cref="RecipeNamespaceSpace"/>. Each namespace's space is this, less the bodies it holds
    /// and the lengths granted into it and not yet sent: a grant reserves its length until the
    /// recipe arrives, so a download declaring no more than the space reported is never refused
    /// for want of it.
    /// </para>
    /// <para>
    /// <strong>Every row that adds bytes to a namespace is checked against it</strong>: the grant
    /// at S15F5 and S20F9, which the send then takes under; the copy at S15F21; and the move at
    /// S20F15 into another namespace, where a rename within one changes nothing. A recipe sent over
    /// another is counted at its old size until the new one arrives, which refuses a little early
    /// rather than late. <see cref="Add"/> is not checked - it is the application's door, and a
    /// namespace it fills past this reports no space left rather than a figure below zero.
    /// </para>
    /// <para>
    /// <see langword="null"/> is the default because a limit nobody configured would refuse a
    /// download that worked before this existed - and with no limit there is no total to report,
    /// so <see cref="GetSpaceAsync"/> answers <see langword="null"/> and S15F40 goes out empty.
    /// </para>
    /// </remarks>
    public uint? NamespaceCapacity { get; set; }

    /// <summary>Gets how many recipes are held, across every namespace.</summary>
    public int Count => _recipes.Count;

    /// <summary>Gets how many downloads have been granted and not yet sent.</summary>
    public int GrantedCount => _granted.Count;

    /// <summary>Gets how many recipes are locked.</summary>
    /// <remarks>
    /// Observable for the same reason <see cref="GrantedCount"/> is: a lock is state this store
    /// keeps between two transactions, and S15F24 and S15F26 each carry one code, so a test that
    /// could only read the wire could not tell a lock that was taken from one that was refused.
    /// </remarks>
    public int LockedCount => _locks.Count;

    /// <summary>Gets the recipe most recently selected, or <see langword="null"/> when none has been.</summary>
    /// <remarks>
    /// Observable because selecting is the one operation in this package whose whole effect is a
    /// change of state rather than a transfer: S15F32 says only that it happened. S15F35 does
    /// report what is selected and is served - this remark used to say nothing in the stream asked,
    /// which stopped being true when the current recipe went in - but it reports an identifier
    /// where this property is the recipe, bytes and all, so a test can check which body a rename
    /// left selected.
    /// </remarks>
    public Recipe? Selected { get; private set; }

    /// <summary>
    /// Gets or sets what decides whether a recipe is valid, or <see langword="null"/> when this
    /// machine has no rules - S15F43's answer.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <strong>The application's, because E5 never says what a valid recipe is.</strong> This store
    /// knows a recipe's bytes and attributes and nothing about what they must contain, so it invents
    /// no rule: with no validator, <see cref="ValidateAsync"/> answers <see langword="null"/> and the
    /// host is told "not confirmed". Asked only for a recipe this store holds, and outside any lock,
    /// so a validator may read the store back.
    /// </para>
    /// <para>
    /// Called on the transaction the host is waiting on, so it should be quick, and an exception it
    /// throws comes out of <see cref="ValidateAsync"/> - the host then gets no reply, which is how a
    /// store fault looks everywhere in this package. A machine whose rules are slow, or live
    /// somewhere else, writes its own <see cref="IRecipeStore"/>.
    /// </para>
    /// </remarks>
    public Func<RecipeValidationContext, RecipeValidation>? Validator { get; set; }

    /// <summary>Adds a namespace without a transaction, for a simulator or a test.</summary>
    /// <param name="recipeNamespace">What to call it.</param>
    /// <exception cref="ArgumentNullException"><paramref name="recipeNamespace"/> is <see langword="null"/>.</exception>
    public void AddNamespace(string recipeNamespace)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);

        _namespaces[recipeNamespace] = true;
    }

    /// <summary>Puts a recipe in without a transaction, for a simulator or a test.</summary>
    /// <param name="recipeNamespace">Which namespace. Created if it is not there.</param>
    /// <param name="recipeId">What it is called.</param>
    /// <param name="body">The recipe.</param>
    /// <exception cref="ArgumentNullException"><paramref name="recipeNamespace"/> or <paramref name="recipeId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// How a machine offers a recipe a host can go and fetch, which stream 15 has no message for:
    /// there is no "I have a new recipe" primary. So the host finds out by asking - S15F1 for the
    /// namespaces and S15F3 for the recipes inside one, both served. That second half was the gap
    /// this remark used to record. The recipe is stored now, as far as S19F4 is concerned.
    /// </remarks>
    public void Add(string recipeNamespace, string recipeId, ReadOnlyMemory<byte> body)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);

        _namespaces[recipeNamespace] = true;
        _recipes[(recipeNamespace, recipeId)] = body;
        _stored[(recipeNamespace, recipeId)] = _timeProvider.GetUtcNow();
    }

    /// <summary>Gets a recipe, or <see langword="null"/> when there is none.</summary>
    /// <param name="recipeNamespace">Which namespace.</param>
    /// <param name="recipeId">Which recipe.</param>
    /// <returns>It.</returns>
    public Recipe? Find(string recipeNamespace, string recipeId)
        => _recipes.TryGetValue((recipeNamespace, recipeId), out var body)
            ? new Recipe { Namespace = recipeNamespace, Id = recipeId, Body = body }
            : null;

    /// <summary>Gets whether a namespace is there.</summary>
    /// <param name="recipeNamespace">Which one.</param>
    /// <returns>Whether it is.</returns>
    public bool HasNamespace(string recipeNamespace) => _namespaces.ContainsKey(recipeNamespace);

    /// <summary>Gets whether a recipe is locked.</summary>
    /// <param name="recipeNamespace">Which namespace.</param>
    /// <param name="recipeId">Which recipe.</param>
    /// <returns>Whether it is.</returns>
    /// <remarks>
    /// <para>
    /// Says nothing about <em>which</em> lock: <see cref="GetLockStatusAsync"/> does, owner and
    /// token too, because S20F26 carries both.
    /// </para>
    /// <para>
    /// This used to say that handing the token to whoever asks would make it worthless. Stream 20
    /// hands it to whoever asks, and the token is worth what it always was: it names <em>one</em>
    /// lock, so an unlock carrying a token from a lock since released and taken again is refused.
    /// What it never was is a secret from the one host an HSMS-SS link has - and a token nobody can
    /// recover is what made a lost one permanent.
    /// </para>
    /// </remarks>
    public bool IsLocked(string recipeNamespace, string recipeId)
        => _locks.ContainsKey((recipeNamespace, recipeId));

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<string>> ListNamespacesAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Ordered so a host can diff two answers.
        IReadOnlyList<string> listed = [.. _namespaces.Keys.OrderBy(name => name, StringComparer.Ordinal)];

        return ValueTask.FromResult(listed);
    }

    /// <inheritdoc />
    /// <remarks>
    /// The length is the body's own byte count, which this store has because it holds the bodies.
    /// The version is the one S20F11 or <see cref="SetVersion"/> gave the recipe, and null where
    /// neither did - nothing in stream 15 sets one. <see cref="RecipeDirectoryEntry.IsLocked"/> is
    /// always filled in, so S20F3 has a <c>BOOLEAN</c> for every row.
    /// </remarks>
    public ValueTask<IReadOnlyList<RecipeDirectoryEntry>?> ListRecipesAsync(
        string recipeNamespace,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        cancellationToken.ThrowIfCancellationRequested();

        if (!_namespaces.ContainsKey(recipeNamespace))
        {
            return ValueTask.FromResult<IReadOnlyList<RecipeDirectoryEntry>?>(null);
        }

        List<RecipeDirectoryEntry> entries = [];

        foreach (var key in _recipes.Keys
            .Where(key => string.Equals(key.Namespace, recipeNamespace, StringComparison.Ordinal))
            .OrderBy(key => key.Id, StringComparer.Ordinal))
        {
            if (!_recipes.TryGetValue(key, out var body))
            {
                // Deleted while this answer was being built. A directory is what is there now, so
                // the recipe is left out rather than reported with a length of nothing.
                continue;
            }

            entries.Add(new RecipeDirectoryEntry
            {
                Id = key.Id,
                Version = _versions.TryGetValue(key, out var version) ? version : null,
                Length = (uint)body.Length,
                IsLocked = _locks.ContainsKey(key),
                StoredAt = _stored.TryGetValue(key, out var storedAt) ? storedAt : null,
                Attributes = AttributesOf(key.Namespace, key.Id),
            });
        }

        return ValueTask.FromResult<IReadOnlyList<RecipeDirectoryEntry>?>(entries);
    }

    // The attributes of one recipe, sorted by name so two directories can be diffed. The items are
    // this store's own, which is what IRecipeStore.GetAttributeAsync already says about them.
    private IReadOnlyList<RecipeAttribute> AttributesOf(string recipeNamespace, string recipeId)
    {
        List<RecipeAttribute> attributes = [];

        foreach (var key in _attributes.Keys
            .Where(key =>
                string.Equals(key.Namespace, recipeNamespace, StringComparison.Ordinal)
                && string.Equals(key.Id, recipeId, StringComparison.Ordinal))
            .OrderBy(key => key.Attribute, StringComparer.Ordinal))
        {
            if (_attributes.TryGetValue(key, out var value))
            {
                attributes.Add(new RecipeAttribute { Name = key.Attribute, Value = value });
            }
        }

        return attributes;
    }

    /// <inheritdoc />
    public ValueTask<RecipeAcknowledgement> CreateNamespaceAsync(
        string recipeNamespace,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        cancellationToken.ThrowIfCancellationRequested();

        // Creating one that is already there is refused rather than silently accepted, because a
        // host that gets an acceptance will believe it created an empty namespace - and the next
        // thing it does may be to fill one that already has recipes in it.
        return ValueTask.FromResult(
            _namespaces.TryAdd(recipeNamespace, true)
                ? RecipeAcknowledgement.Accepted
                : RecipeAcknowledgement.Rejected);
    }

    /// <inheritdoc />
    public ValueTask<RecipeAcknowledgement> DeleteNamespaceAsync(
        string recipeNamespace,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        cancellationToken.ThrowIfCancellationRequested();

        if (!_namespaces.ContainsKey(recipeNamespace))
        {
            return ValueTask.FromResult(RecipeAcknowledgement.Rejected);
        }

        // The guard that matters most in this package: a namespace holding recipes is not deleted,
        // because S15F17 names no recipe and a host that meant to clear one directory would
        // otherwise take every recipe in it with one message. E5 does not say this; the store does,
        // and S15F18 has no code to explain it, so the host has to delete the recipes first.
        if (_recipes.Keys.Any(key => string.Equals(key.Namespace, recipeNamespace, StringComparison.Ordinal)))
        {
            return ValueTask.FromResult(RecipeAcknowledgement.Rejected);
        }

        _namespaces.TryRemove(recipeNamespace, out _);

        // And its attributes go with it, which is the delete-and-rename rule one level up: a
        // namespace created again under the same name would otherwise answer S15F51 with what the
        // last one had.
        foreach (var key in _namespaceAttributes.Keys)
        {
            if (string.Equals(key.Namespace, recipeNamespace, StringComparison.Ordinal))
            {
                _namespaceAttributes.TryRemove(key, out _);
            }
        }

        return ValueTask.FromResult(RecipeAcknowledgement.Accepted);
    }

    /// <inheritdoc />
    public ValueTask<RecipeAcknowledgement> RequestDownloadAsync(
        RecipeDownloadRequest request,
        CancellationToken cancellationToken)
        => GrantAsync(request, null, cancellationToken);

    /// <inheritdoc />
    /// <remarks>
    /// The grant names the version, and only a send naming the same one is taken under it - the
    /// namespace's rule of being checked at both ends, applied to the one thing S20F9 adds. A
    /// stream 15 send under this grant is refused too, and a stream 20 send under a stream 15
    /// grant: the two downloads are kept from crossing, because a host that mixed them would set a
    /// version it never named or name one it never set.
    /// </remarks>
    public ValueTask<RecipeAcknowledgement> RequestDownloadAsync(
        RecipeDownloadRequest request,
        RecipeVersion version,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(version);

        return GrantAsync(request, version, cancellationToken);
    }

    private ValueTask<RecipeAcknowledgement> GrantAsync(
        RecipeDownloadRequest request,
        RecipeVersion? version,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        if (!_namespaces.ContainsKey(request.Namespace))
        {
            return ValueTask.FromResult(RecipeAcknowledgement.Rejected);
        }

        if (request.Length > MaximumLength)
        {
            return ValueTask.FromResult(RecipeAcknowledgement.Rejected);
        }

        // A locked recipe is refused here as well as at the send, for the reason the namespace is
        // checked twice: this is the cheap place to say no, and the whole purpose of S15F5 is to
        // refuse before a megabyte crosses the wire.
        if (_locks.ContainsKey((request.Namespace, request.Id)))
        {
            return ValueTask.FromResult(RecipeAcknowledgement.Rejected);
        }

        // And the space, which is what S15F40 reported: this grant replaces any earlier one for the
        // same recipe, so that one's reservation is not counted against it.
        if (!Fits(request.Namespace, request.Length, (request.Namespace, request.Id)))
        {
            return ValueTask.FromResult(RecipeAcknowledgement.Rejected);
        }

        _granted[(request.Namespace, request.Id)] = new Grant(request.Length, version);

        return ValueTask.FromResult(RecipeAcknowledgement.Accepted);
    }

    /// <inheritdoc />
    public ValueTask<RecipeAcknowledgement> SaveAsync(
        string recipeNamespace,
        string recipeId,
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken)
        => TakeAsync(recipeNamespace, recipeId, null, body, cancellationToken);

    /// <inheritdoc />
    public ValueTask<RecipeAcknowledgement> SaveAsync(
        string recipeNamespace,
        string recipeId,
        RecipeVersion version,
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(version);

        return TakeAsync(recipeNamespace, recipeId, version, body, cancellationToken);
    }

    private ValueTask<RecipeAcknowledgement> TakeAsync(
        string recipeNamespace,
        string recipeId,
        RecipeVersion? version,
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);
        cancellationToken.ThrowIfCancellationRequested();

        if (!_granted.TryGetValue((recipeNamespace, recipeId), out var grant))
        {
            // Nothing was granted for this recipe, so nothing was offered.
            return ValueTask.FromResult(RecipeAcknowledgement.Rejected);
        }

        // The version the grant named, and none where it named none. Refused with the grant kept,
        // like a length that disagrees: the host sent the wrong thing under a grant that still
        // stands, and can send the right one.
        if (!Granted(grant.Version, version))
        {
            return ValueTask.FromResult(RecipeAcknowledgement.Rejected);
        }

        // And the namespace is checked again, not just at the grant: two transactions means the
        // machine's state can change in between, and S15F17 could have taken the namespace away
        // while this download was in flight. Without this a recipe would land in a namespace that
        // S15F2 does not list - present to Find and invisible to a host.
        if (!_namespaces.ContainsKey(recipeNamespace))
        {
            _granted.TryRemove((recipeNamespace, recipeId), out _);

            return ValueTask.FromResult(RecipeAcknowledgement.Rejected);
        }

        // And locked again, because S15F23 could have arrived between the grant and the send. The
        // grant is left in place where the vanished-namespace branch above removes it: a lock is
        // temporary, so a host that releases it can still send under the grant it already has,
        // where a namespace that is gone is not coming back under the same name.
        if (_locks.ContainsKey((recipeNamespace, recipeId)))
        {
            return ValueTask.FromResult(RecipeAcknowledgement.Rejected);
        }

        // And the length is checked against what actually arrived, which streams 13 and 21 cannot
        // do: PPBODY is a B and therefore has a byte count, where DSDATA and ITEMDATA have no
        // format to measure. Barbatos.SecsGem.ControlPrograms makes the same check for the same
        // reason.
        if (grant.Length != body.Length)
        {
            return ValueTask.FromResult(RecipeAcknowledgement.Rejected);
        }

        _granted.TryRemove((recipeNamespace, recipeId), out _);
        _recipes[(recipeNamespace, recipeId)] = body;
        _stored[(recipeNamespace, recipeId)] = _timeProvider.GetUtcNow();

        // The version travels with the body or not at all: a stream 15 send leaves the recipe with
        // none, because whatever version it had described the bytes this one replaced.
        if (version is null)
        {
            _versions.TryRemove((recipeNamespace, recipeId), out _);
        }
        else
        {
            _versions[(recipeNamespace, recipeId)] = version;
        }

        return ValueTask.FromResult(RecipeAcknowledgement.Accepted);
    }

    // What a namespace holds and what has been granted into it, in LENGTH's unit - leaving out the
    // grant a new one for the same recipe would replace.
    private ulong Used(string recipeNamespace, (string Namespace, string Id)? except)
    {
        ulong used = 0;

        foreach (var (key, body) in _recipes)
        {
            if (string.Equals(key.Namespace, recipeNamespace, StringComparison.Ordinal))
            {
                used += (ulong)body.Length;
            }
        }

        foreach (var (key, grant) in _granted)
        {
            if (string.Equals(key.Namespace, recipeNamespace, StringComparison.Ordinal) && key != except)
            {
                used += grant.Length;
            }
        }

        return used;
    }

    // Whether adding this many bytes keeps the namespace within its capacity. Always, with none.
    private bool Fits(string recipeNamespace, uint adding, (string Namespace, string Id)? except)
        => NamespaceCapacity is not { } capacity || Used(recipeNamespace, except) + adding <= capacity;

    // Whether a send's version is the one its grant named. Both absent is a stream 15 download
    // end to end; both present and the same bytes is a stream 20 one.
    private static bool Granted(RecipeVersion? granted, RecipeVersion? sent)
        => granted is null ? sent is null : granted.Matches(sent);

    // A download granted and not yet sent: the length S15F5 or S20F9 declared, and the version
    // S20F9 named.
    private readonly record struct Grant(uint Length, RecipeVersion? Version);

    // A lock: the token that releases it, and the owner S20F21 named - null for S15F23's.
    private sealed record HeldLock(RecipeLockToken Token, SecsItem? Owner);

    /// <inheritdoc />
    public ValueTask<(RecipeAcknowledgement Acknowledgement, ReadOnlyMemory<byte> Body)> LoadAsync(
        string recipeNamespace,
        string recipeId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult(
            _recipes.TryGetValue((recipeNamespace, recipeId), out var body)
                ? (RecipeAcknowledgement.Accepted, body)
                : (RecipeAcknowledgement.Rejected, default));
    }

    /// <inheritdoc />
    /// <remarks>
    /// Accepted with the body only when the recipe is here and
    /// <see cref="RecipeVersion.AreSame"/> says its version is the one named - so a recipe holding
    /// no version answers a zero-length <c>RCPVER</c>. A lock is not checked: an upload is a read.
    /// </remarks>
    public ValueTask<(RecipeAcknowledgement Acknowledgement, ReadOnlyMemory<byte> Body)> LoadAsync(
        string recipeNamespace,
        string recipeId,
        RecipeVersion version,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);
        ArgumentNullException.ThrowIfNull(version);
        cancellationToken.ThrowIfCancellationRequested();

        var key = (recipeNamespace, recipeId);

        return ValueTask.FromResult(
            _recipes.TryGetValue(key, out var body)
            && RecipeVersion.AreSame(_versions.TryGetValue(key, out var held) ? held : null, version)
                ? (RecipeAcknowledgement.Accepted, body)
                : (RecipeAcknowledgement.Rejected, default(ReadOnlyMemory<byte>)));
    }

    /// <inheritdoc />
    public ValueTask<RecipeAcknowledgement> DeleteAsync(
        string recipeNamespace,
        string recipeId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);
        cancellationToken.ThrowIfCancellationRequested();

        // A locked recipe is not deleted, and the grant is left alone because the delete did not
        // happen. E5 does not say this - nothing in stream 15 says what a lock prevents - but a
        // lock that does not stop a delete is a lock in name only.
        if (_locks.ContainsKey((recipeNamespace, recipeId)))
        {
            return ValueTask.FromResult(RecipeAcknowledgement.Rejected);
        }

        _granted.TryRemove((recipeNamespace, recipeId), out _);

        if (!_recipes.TryRemove((recipeNamespace, recipeId), out _))
        {
            return ValueTask.FromResult(RecipeAcknowledgement.Rejected);
        }

        // Attributes are part of the recipe, which is one rule covering all three mutations here -
        // a delete drops them, a rename takes them along, a copy gets a copy of them. The
        // reference says nothing about any of the three, so the rule is this store's and is stated
        // rather than left to be discovered; what it is not is three different rules.
        MoveAttributes(recipeNamespace, recipeId, null, null);

        // A recipe that was selected and is now gone leaves nothing selected, because a host that
        // read Selected afterwards would otherwise be told the machine is set up to run something
        // it no longer has.
        if (Selected is { } selected
            && string.Equals(selected.Namespace, recipeNamespace, StringComparison.Ordinal)
            && string.Equals(selected.Id, recipeId, StringComparison.Ordinal))
        {
            Selected = null;
        }

        return ValueTask.FromResult(RecipeAcknowledgement.Accepted);
    }

    /// <inheritdoc />
    public ValueTask<RecipeAcknowledgement> SelectAsync(
        string recipeNamespace,
        string recipeId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);
        cancellationToken.ThrowIfCancellationRequested();

        if (!_recipes.TryGetValue((recipeNamespace, recipeId), out var body))
        {
            return ValueTask.FromResult(RecipeAcknowledgement.Rejected);
        }

        Selected = new Recipe { Namespace = recipeNamespace, Id = recipeId, Body = body };

        return ValueTask.FromResult(RecipeAcknowledgement.Accepted);
    }

    /// <inheritdoc />
    public ValueTask<RecipeAcknowledgement> AbortAsync(
        string recipeNamespace,
        string recipeId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);
        cancellationToken.ThrowIfCancellationRequested();

        // Aborting forgets the grant and keeps whatever is already stored. S15F13 is the message
        // that deletes, and an abort that deleted would be doing its job.
        return ValueTask.FromResult(
            _granted.TryRemove((recipeNamespace, recipeId), out _)
                ? RecipeAcknowledgement.Accepted
                : RecipeAcknowledgement.Rejected);
    }

    /// <inheritdoc />
    public ValueTask<RecipeAcknowledgement> RenameAsync(
        string recipeNamespace,
        string recipeId,
        string newRecipeId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);
        ArgumentNullException.ThrowIfNull(newRecipeId);
        cancellationToken.ThrowIfCancellationRequested();

        // A move that stays where it is: S15F19 is S20F15 with one namespace, so the two are one
        // method and cannot come to disagree about what travels with a recipe.
        return ValueTask.FromResult(Move(recipeNamespace, recipeId, recipeNamespace, newRecipeId));
    }

    /// <inheritdoc />
    /// <remarks>
    /// The rename's own method with the namespace left free, so every rule the rename keeps the
    /// move keeps too - and the one it adds, a destination namespace that must exist, is the copy's.
    /// </remarks>
    public ValueTask<RecipeAcknowledgement> MoveAsync(
        string sourceNamespace,
        string sourceId,
        string destinationNamespace,
        string destinationId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sourceNamespace);
        ArgumentNullException.ThrowIfNull(sourceId);
        ArgumentNullException.ThrowIfNull(destinationNamespace);
        ArgumentNullException.ThrowIfNull(destinationId);
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult(Move(sourceNamespace, sourceId, destinationNamespace, destinationId));
    }

    // The rename and the move. Everything that can refuse is asked before anything changes, and the
    // one change that can still lose - TryAdd, to a writer that took the name meanwhile - is the
    // first, so a Rejected from here has changed nothing. That is the guarantee S15F20 and S20F16
    // both rest on, since RMACK has one refusal code and no way to say how far a refused move got.
    private RecipeAcknowledgement Move(string fromSpace, string fromId, string toSpace, string toId)
    {
        if (toId.Length == 0)
        {
            return RecipeAcknowledgement.Rejected;
        }

        if (!_recipes.TryGetValue((fromSpace, fromId), out var body))
        {
            return RecipeAcknowledgement.Rejected;
        }

        // A lock refuses a move as it refuses a rename: both change what the recipe is called. It
        // does not refuse a copy, which is why a host moving a locked recipe with S15F21 and S15F13
        // ends up with two of it and a host using S20F15 ends up with one.
        if (_locks.ContainsKey((fromSpace, fromId)))
        {
            return RecipeAcknowledgement.Rejected;
        }

        // The destination namespace has to exist, for the copy's reason: S15F15 creates namespaces
        // and nothing else does. For a rename it is the source's own, which exists because the
        // recipe does.
        if (!_namespaces.ContainsKey(toSpace))
        {
            return RecipeAcknowledgement.Rejected;
        }

        // A move into another namespace adds the body to it, so it has to fit there. A rename
        // leaves the namespace holding what it held.
        if (!string.Equals(fromSpace, toSpace, StringComparison.Ordinal)
            && !Fits(toSpace, (uint)body.Length, except: null))
        {
            return RecipeAcknowledgement.Rejected;
        }

        // TryAdd rather than an assignment, so a move onto a name that is taken is refused
        // instead of taking the other recipe's place. A host meaning to replace one has S15F13 and
        // then this; a host that got an acceptance here would believe both recipes still existed.
        // This also catches a move to the name and namespace it already has.
        if (!_recipes.TryAdd((toSpace, toId), body))
        {
            return RecipeAcknowledgement.Rejected;
        }

        _recipes.TryRemove((fromSpace, fromId), out _);
        _granted.TryRemove((fromSpace, fromId), out _);
        MoveAttributes(fromSpace, fromId, toSpace, toId);

        // And the selection follows the recipe, where a delete clears it: the machine is still set
        // up to run the same bytes, so reporting nothing selected would be false.
        if (Selected is { } selected
            && string.Equals(selected.Namespace, fromSpace, StringComparison.Ordinal)
            && string.Equals(selected.Id, fromId, StringComparison.Ordinal))
        {
            Selected = new Recipe { Namespace = toSpace, Id = toId, Body = body };
        }

        return RecipeAcknowledgement.Accepted;
    }

    /// <inheritdoc />
    public ValueTask<RecipeAcknowledgement> CopyAsync(
        string sourceNamespace,
        string sourceId,
        string destinationNamespace,
        string destinationId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sourceNamespace);
        ArgumentNullException.ThrowIfNull(sourceId);
        ArgumentNullException.ThrowIfNull(destinationNamespace);
        ArgumentNullException.ThrowIfNull(destinationId);
        cancellationToken.ThrowIfCancellationRequested();

        if (destinationId.Length == 0)
        {
            return ValueTask.FromResult(RecipeAcknowledgement.Rejected);
        }

        // A locked source is copied happily: a lock stops a recipe being changed, and reading one
        // is what S15F9 does to a locked recipe too.
        if (!_recipes.TryGetValue((sourceNamespace, sourceId), out var body))
        {
            return ValueTask.FromResult(RecipeAcknowledgement.Rejected);
        }

        // The destination namespace has to exist, for the reason a download's does: a copy that
        // created one would put a recipe somewhere S15F2 does not list.
        if (!_namespaces.ContainsKey(destinationNamespace))
        {
            return ValueTask.FromResult(RecipeAcknowledgement.Rejected);
        }

        // A copy is the one read that adds bytes, so it is checked against the destination's space
        // as a download would be.
        if (!Fits(destinationNamespace, (uint)body.Length, except: null))
        {
            return ValueTask.FromResult(RecipeAcknowledgement.Rejected);
        }

        if (!_recipes.TryAdd((destinationNamespace, destinationId), body))
        {
            return ValueTask.FromResult(RecipeAcknowledgement.Rejected);
        }

        CopyAttributes(sourceNamespace, sourceId, destinationNamespace, destinationId);
        return ValueTask.FromResult(RecipeAcknowledgement.Accepted);
    }

    // Moves a recipe's attributes, or drops them when the destination is null. Written as one
    // helper because a delete and a rename differing here is the kind of thing nobody notices
    // until a renamed recipe answers S15F27 with nothing.
    private void MoveAttributes(string fromSpace, string fromId, string? toSpace, string? toId)
    {
        foreach (var key in _attributes.Keys)
        {
            if (!string.Equals(key.Namespace, fromSpace, StringComparison.Ordinal)
                || !string.Equals(key.Id, fromId, StringComparison.Ordinal))
            {
                continue;
            }

            if (!_attributes.TryRemove(key, out var value))
            {
                continue;
            }

            if (toSpace is not null && toId is not null)
            {
                _attributes[(toSpace, toId, key.Attribute)] = value;
            }
        }

        // The owner and the version travel with the attributes, for the reason they travel
        // together: each is the same kind of fact about the same recipe, and a rename that left
        // one behind would answer S15F49's or S15F3's own question wrong afterwards.
        if (_owners.TryRemove((fromSpace, fromId), out var owner) && toSpace is not null && toId is not null)
        {
            _owners[(toSpace, toId)] = owner;
        }

        if (_versions.TryRemove((fromSpace, fromId), out var version) && toSpace is not null && toId is not null)
        {
            _versions[(toSpace, toId)] = version;
        }

        // And the time, which describes the body the version names: a rename does not store a
        // body, so S19F4 reports the time it was stored under its old name.
        if (_stored.TryRemove((fromSpace, fromId), out var storedAt) && toSpace is not null && toId is not null)
        {
            _stored[(toSpace, toId)] = storedAt;
        }

        if (_automatic.TryRemove((fromSpace, fromId), out var automatic) && toSpace is not null && toId is not null)
        {
            _automatic[(toSpace, toId)] = automatic;
        }
    }

    private void CopyAttributes(string fromSpace, string fromId, string toSpace, string toId)
    {
        foreach (var key in _attributes.Keys)
        {
            if (string.Equals(key.Namespace, fromSpace, StringComparison.Ordinal)
                && string.Equals(key.Id, fromId, StringComparison.Ordinal)
                && _attributes.TryGetValue(key, out var value))
            {
                _attributes[(toSpace, toId, key.Attribute)] = value;
            }
        }

        if (_owners.TryGetValue((fromSpace, fromId), out var owner))
        {
            _owners[(toSpace, toId)] = owner;
        }

        // A copy keeps the version, because S15F21 copies a recipe and a copy of version 1.4.2 is
        // version 1.4.2 of something else. An application that means otherwise sets it afterwards.
        if (_versions.TryGetValue((fromSpace, fromId), out var version))
        {
            _versions[(toSpace, toId)] = version;
        }

        // And the time with it, for the version's reason: the pair says "this version, stored
        // then", and the copy is that version. An application that wants the copy dated sets it
        // down again with Add.
        if (_stored.TryGetValue((fromSpace, fromId), out var storedAt))
        {
            _stored[(toSpace, toId)] = storedAt;
        }

        // A copy does NOT inherit the flag, where it does inherit the version. A version describes
        // the bytes, which the copy has; auto-select says which recipe this machine reaches for,
        // and two recipes both claiming it is a state the host did not ask for.
        _automatic.TryRemove((toSpace, toId), out _);
    }

    /// <inheritdoc />
    public ValueTask<(RecipeAcknowledgement Acknowledgement, RecipeLockToken? Token)> LockAsync(
        string recipeNamespace,
        string recipeId,
        CancellationToken cancellationToken)
        => Lock(recipeNamespace, recipeId, owner: null, cancellationToken);

    /// <inheritdoc />
    /// <remarks>
    /// The same lock as S15F23's, under the same rules - refused for a recipe that is not there and
    /// for one already locked, by anybody - with the owner kept beside the token until the lock is
    /// released. The owner is the item that arrived and is handed back as it is.
    /// </remarks>
    public ValueTask<(RecipeAcknowledgement Acknowledgement, RecipeLockToken? Token)> LockAsync(
        string recipeNamespace,
        string recipeId,
        SecsItem owner,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(owner);

        return Lock(recipeNamespace, recipeId, owner, cancellationToken);
    }

    /// <inheritdoc />
    /// <remarks>
    /// The owner is this store's own item, handed out as it is held - the rule
    /// <see cref="GetAttributeAsync"/> states. S20F26 is built from a copy of it, so a reply never
    /// takes it.
    /// </remarks>
    public ValueTask<RecipeLockStatus?> GetLockStatusAsync(
        string recipeNamespace,
        string recipeId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);
        cancellationToken.ThrowIfCancellationRequested();

        if (!_recipes.ContainsKey((recipeNamespace, recipeId)))
        {
            return ValueTask.FromResult<RecipeLockStatus?>(null);
        }

        return ValueTask.FromResult<RecipeLockStatus?>(
            _locks.TryGetValue((recipeNamespace, recipeId), out var held)
                ? new RecipeLockStatus { IsLocked = true, Owner = held.Owner, Token = held.Token }
                : new RecipeLockStatus { IsLocked = false });
    }

    private ValueTask<(RecipeAcknowledgement Acknowledgement, RecipeLockToken? Token)> Lock(
        string recipeNamespace,
        string recipeId,
        SecsItem? owner,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);
        cancellationToken.ThrowIfCancellationRequested();

        if (!_recipes.ContainsKey((recipeNamespace, recipeId)))
        {
            return ValueTask.FromResult<(RecipeAcknowledgement, RecipeLockToken?)>(
                (RecipeAcknowledgement.Rejected, null));
        }

        // Text, and counted rather than random, so a test can read the wire. Both are this store's
        // choice: RCPLOCKID has no format in the reference, and nothing in this package looks
        // inside the token - it goes back out as whatever came in. Minted before the check that
        // may throw it away, which costs a number on a refusal and is the price of having ONE
        // guard here instead of two: a ContainsKey ahead of this would be the same question asked
        // twice, and a negative control against the second one found nothing.
        var minted = RecipeLockToken.FromText(
            "LOCK-" + Interlocked.Increment(ref _minted).ToString(CultureInfo.InvariantCulture));

        // Already locked is refused rather than handed the token, because an acceptance tells a
        // host it has just taken the lock - and it has not. S20F25 is where a host learns whose
        // lock it is; S15F23 and S20F21 answer only whether this asker got one. The owner goes in
        // with the token in one TryAdd, so nothing ever sees one without the other.
        return ValueTask.FromResult<(RecipeAcknowledgement, RecipeLockToken?)>(
            _locks.TryAdd((recipeNamespace, recipeId), new HeldLock(minted, owner))
                ? (RecipeAcknowledgement.Accepted, minted)
                : (RecipeAcknowledgement.Rejected, null));
    }

    /// <inheritdoc />
    public ValueTask<RecipeAcknowledgement> UnlockAsync(
        string recipeNamespace,
        string recipeId,
        RecipeLockToken token,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);
        ArgumentNullException.ThrowIfNull(token);
        cancellationToken.ThrowIfCancellationRequested();

        if (!_locks.TryGetValue((recipeNamespace, recipeId), out var held) || !held.Token.Matches(token))
        {
            // One refusal for "not locked" and for "not your lock", because S15F26 has one code
            // and inventing a second answer would be inventing a vocabulary. Which it was is in
            // this store's own state, where a test can see it.
            return ValueTask.FromResult(RecipeAcknowledgement.Rejected);
        }

        _locks.TryRemove((recipeNamespace, recipeId), out _);

        return ValueTask.FromResult(RecipeAcknowledgement.Accepted);
    }

    /// <inheritdoc />
    /// <remarks>
    /// <strong>A version only where one was given.</strong> Nothing in stream 15 <em>sets</em> a
    /// recipe's version - the download carries a namespace, an identifier and a body, and that is
    /// all - so the version reported is the one S20F11 sent or <see cref="SetVersion"/> set, and a
    /// recipe that never had one goes out with a zero-length item in its place.
    /// </remarks>
    public ValueTask<(string RecipeId, RecipeVersion? Version)?> CurrentAsync(
        string recipeNamespace,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        cancellationToken.ThrowIfCancellationRequested();

        // Per namespace, because S15F35 carries one RCPSPEC and asks about it. A selection in
        // another namespace is not this namespace's answer, and a host asking about an empty one
        // must not be told about a recipe it did not ask about.
        if (Selected is not { } selected
            || !string.Equals(selected.Namespace, recipeNamespace, StringComparison.Ordinal))
        {
            return ValueTask.FromResult<(string, RecipeVersion?)?>(null);
        }

        return ValueTask.FromResult<(string, RecipeVersion?)?>((
            selected.Id,
            _versions.TryGetValue((selected.Namespace, selected.Id), out var version) ? version : null));
    }

    /// <summary>Sets an attribute without a host - the store's own door.</summary>
    /// <param name="recipeNamespace">Which namespace.</param>
    /// <param name="recipeId">Which recipe.</param>
    /// <param name="attributeName">Which attribute.</param>
    /// <param name="value">The value, as the item a host would have sent.</param>
    /// <returns>Whether the recipe was there to carry it.</returns>
    /// <remarks>
    /// The convenience the wire does not need, unlike the transfer stores' <c>AddAsync</c>: S15F29
    /// exists, so a host can set an attribute itself. This is for seeding one before a host
    /// arrives, and for an application that keeps attributes of its own.
    /// </remarks>
    public bool SetAttribute(string recipeNamespace, string recipeId, string attributeName, SecsItem value)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);
        ArgumentNullException.ThrowIfNull(attributeName);
        ArgumentNullException.ThrowIfNull(value);

        if (!_recipes.ContainsKey((recipeNamespace, recipeId)))
        {
            return false;
        }

        _attributes[(recipeNamespace, recipeId, attributeName)] = value;
        return true;
    }

    /// <inheritdoc/>
    public ValueTask<SecsItem?> GetAttributeAsync(
        string recipeNamespace,
        string recipeId,
        string attributeName,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);
        ArgumentNullException.ThrowIfNull(attributeName);
        cancellationToken.ThrowIfCancellationRequested();

        // A recipe that is not here has no attributes, and that is a different answer from an
        // attribute nobody set - but S15F28 carries no acknowledgement, so both come back as a
        // zero-length value. Five served rows in three packages say no that way.
        return ValueTask.FromResult(
            _attributes.TryGetValue((recipeNamespace, recipeId, attributeName), out var value) ? value : null);
    }

    /// <inheritdoc/>
    public ValueTask<RecipeAcknowledgement> SetAttributeAsync(
        string recipeNamespace,
        string recipeId,
        string attributeName,
        SecsItem value,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);
        ArgumentNullException.ThrowIfNull(attributeName);
        ArgumentNullException.ThrowIfNull(value);
        cancellationToken.ThrowIfCancellationRequested();

        // Locked recipes refuse, as every other mutation here does: a lock whose consequences are
        // this store's invention is worth nothing if one of them is missing.
        if (!_recipes.ContainsKey((recipeNamespace, recipeId)) || IsLocked(recipeNamespace, recipeId))
        {
            return ValueTask.FromResult(RecipeAcknowledgement.Rejected);
        }

        _attributes[(recipeNamespace, recipeId, attributeName)] = value;
        return ValueTask.FromResult(RecipeAcknowledgement.Accepted);
    }

    /// <summary>Gets who owns a recipe, or <see langword="null"/> when nobody has said.</summary>
    /// <param name="recipeNamespace">Which namespace.</param>
    /// <param name="recipeId">Which recipe.</param>
    /// <returns>The item a host set at S15F49, or <see langword="null"/>.</returns>
    /// <exception cref="ArgumentNullException">Either argument is <see langword="null"/>.</exception>
    /// <remarks>
    /// <strong>The read-back the stream does not have.</strong> Nothing in the reference asks who
    /// owns a recipe, so this is the only way to find out what a host set - which makes it the
    /// mirror of the transfer stores' <c>AddAsync</c>, where the wire has the read and not the
    /// write. The item is the store's: copy it before keeping it past the next set.
    /// </remarks>
    public SecsItem? Owner(string recipeNamespace, string recipeId)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);

        return _owners.TryGetValue((recipeNamespace, recipeId), out var owner) ? owner : null;
    }

    /// <summary>Sets a recipe's version - the application's door, beside S20F11's.</summary>
    /// <param name="recipeNamespace">Which namespace.</param>
    /// <param name="recipeId">Which recipe.</param>
    /// <param name="version">The version - <c>RCPVER</c>, as the item it should go on the wire as.</param>
    /// <returns>Whether the recipe was there to carry it.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// <strong>Not a convenience, and that took a chapter to see.</strong> S15F4 and S15F36 both
    /// carry <c>RCPVER</c> and <strong>no row of stream 15 sets one</strong> - so until this
    /// method existed, every directory and every current-recipe reply this package sent carried a
    /// zero-length version, whatever the store held. That is <c>ItemStore.Add</c>'s position in
    /// stream 21 and <c>ControlProgramStore.Add</c>'s in stream 8: the half of a capability the
    /// standard leaves to the machine.
    /// </para>
    /// <para>
    /// The two rows in the reference that <em>do</em> set a version are S20F11 and S19F7, and both
    /// were refused because stream 15's download was said to do the job - where it carries no
    /// version. The tie-break they were said to lose on needed a firmer row, and S15F7 is
    /// illustrated exactly as S20F11 is, so S20F11 is served now, with its grant S20F9: that is the
    /// host's door, and a version it sends replaces one set here. This one stays for what an
    /// application knows that no host sent - a recipe seeded at start-up, or one whose version came
    /// from somewhere other than the wire.
    /// </para>
    /// <para>
    /// A version is <strong>carried untouched</strong>, so this takes a
    /// <see cref="RecipeVersion"/> rather than a string: <c>RCPVER</c> is undefined, the
    /// dictionary's unused <c>RCPVERS</c> reads it as an <c>A[n]</c>, and nothing here depends on
    /// that. <see cref="RecipeVersion.FromText"/> is the shortest way in.
    /// </para>
    /// </remarks>
    public bool SetVersion(string recipeNamespace, string recipeId, RecipeVersion version)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);
        ArgumentNullException.ThrowIfNull(version);

        if (!_recipes.ContainsKey((recipeNamespace, recipeId)))
        {
            return false;
        }

        _versions[(recipeNamespace, recipeId)] = version;
        return true;
    }

    /// <summary>Gets a recipe's version, or <see langword="null"/> when nobody has set one.</summary>
    /// <param name="recipeNamespace">Which namespace.</param>
    /// <param name="recipeId">Which recipe.</param>
    /// <returns>It, or <see langword="null"/>.</returns>
    /// <exception cref="ArgumentNullException">Either argument is <see langword="null"/>.</exception>
    /// <remarks>
    /// S15F36 reports the selected recipe's version and S15F4 every recipe's, so unlike the owner
    /// this one is readable from the wire as well - this is the direct way for a test or a
    /// simulator.
    /// </remarks>
    public RecipeVersion? Version(string recipeNamespace, string recipeId)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);

        return _versions.TryGetValue((recipeNamespace, recipeId), out var version) ? version : null;
    }

    /// <summary>Sets an attribute of a namespace - the only door there is.</summary>
    /// <param name="recipeNamespace">Which namespace. Created if it is not there.</param>
    /// <param name="attributeName">Which attribute - <c>RCPATTRNAME</c>.</param>
    /// <param name="value">The value - <c>RCPATTRVAL</c>, as the item it should go on the wire as.</param>
    /// <exception cref="ArgumentNullException">Any argument is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// Unlike <see cref="SetAttribute"/> this is <strong>not a convenience</strong>: S15F51 asks
    /// for a namespace attribute and no row in the reference sets one, so without this method a
    /// store could answer only with nothing. That is <c>ItemStore.Add</c>'s position in stream 21
    /// and <c>ControlProgramStore.Add</c>'s in stream 8 - the half of a capability the standard
    /// leaves to the machine.
    /// </para>
    /// <para>
    /// The namespace is created if it is not there, because a namespace is a name this store keeps
    /// a list of and an attribute is a fact about one; refusing here would make the order of two
    /// configuration calls matter.
    /// </para>
    /// </remarks>
    public void SetNamespaceAttribute(string recipeNamespace, string attributeName, SecsItem value)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(attributeName);
        ArgumentNullException.ThrowIfNull(value);

        _namespaces[recipeNamespace] = true;
        _namespaceAttributes[(recipeNamespace, attributeName)] = value;
    }

    /// <summary>Gets whether a recipe is flagged for automatic selection.</summary>
    /// <param name="recipeNamespace">Which namespace.</param>
    /// <param name="recipeId">Which recipe.</param>
    /// <returns>Whether a host set the flag at S15F41.</returns>
    /// <exception cref="ArgumentNullException">Either argument is <see langword="null"/>.</exception>
    /// <remarks>
    /// <strong>The read-back the stream does not have</strong>, like the owner's: nothing in the
    /// reference asks which recipes are auto-selected. And the only reader there is - nothing in
    /// this package acts on the flag, because E5 never says what acting on it would be.
    /// </remarks>
    public bool IsAutomatic(string recipeNamespace, string recipeId)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);

        return _automatic.ContainsKey((recipeNamespace, recipeId));
    }

    /// <inheritdoc/>
    public ValueTask<bool> ExistsAsync(
        string recipeNamespace,
        string recipeId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult(_recipes.ContainsKey((recipeNamespace, recipeId)));
    }

    /// <inheritdoc/>
    public ValueTask<RecipeAcknowledgement> SetAutoSelectAsync(
        string recipeNamespace,
        string recipeId,
        bool automatic,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);
        cancellationToken.ThrowIfCancellationRequested();

        if (!_recipes.ContainsKey((recipeNamespace, recipeId)) || IsLocked(recipeNamespace, recipeId))
        {
            return ValueTask.FromResult(RecipeAcknowledgement.Rejected);
        }

        if (automatic)
        {
            _automatic[(recipeNamespace, recipeId)] = true;
        }
        else
        {
            _automatic.TryRemove((recipeNamespace, recipeId), out _);
        }

        return ValueTask.FromResult(RecipeAcknowledgement.Accepted);
    }

    /// <inheritdoc/>
    public ValueTask<RecipeAcknowledgement> SetOwnerAsync(
        string recipeNamespace,
        string recipeId,
        SecsItem owner,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);
        ArgumentNullException.ThrowIfNull(owner);
        cancellationToken.ThrowIfCancellationRequested();

        // Locked like every other mutation here, and for the same invented reason: S15F50 carries
        // one refusal code, so a host told no learns nothing, and a lock that stopped a rename but
        // not an owner change would be a lock with a hole in it.
        if (!_recipes.ContainsKey((recipeNamespace, recipeId)) || IsLocked(recipeNamespace, recipeId))
        {
            return ValueTask.FromResult(RecipeAcknowledgement.Rejected);
        }

        _owners[(recipeNamespace, recipeId)] = owner;
        return ValueTask.FromResult(RecipeAcknowledgement.Accepted);
    }

    /// <inheritdoc/>
    public ValueTask<SecsItem?> GetNamespaceAttributeAsync(
        string recipeNamespace,
        string attributeName,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(attributeName);
        cancellationToken.ThrowIfCancellationRequested();

        // A namespace nobody created and an attribute nobody set are two different facts and
        // S15F52 has one body for both, which is the row's own doing: it carries a name and a
        // value and no acknowledgement.
        return ValueTask.FromResult(
            _namespaceAttributes.TryGetValue((recipeNamespace, attributeName), out var value) ? value : null);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Asks <see cref="Validator"/>, and answers <see langword="null"/> when there is none or the
    /// recipe is not here. The attributes it is shown are this store's own items, which is
    /// <see cref="GetAttributeAsync"/>'s rule; the verdict it returns goes on the wire as it is.
    /// </remarks>
    public ValueTask<RecipeValidation?> ValidateAsync(
        string recipeNamespace,
        string recipeId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);
        cancellationToken.ThrowIfCancellationRequested();

        if (Validator is not { } validator || !_recipes.TryGetValue((recipeNamespace, recipeId), out var body))
        {
            return ValueTask.FromResult<RecipeValidation?>(null);
        }

        return ValueTask.FromResult<RecipeValidation?>(validator(new RecipeValidationContext
        {
            Recipe = new Recipe { Namespace = recipeNamespace, Id = recipeId, Body = body },
            Version = _versions.TryGetValue((recipeNamespace, recipeId), out var version) ? version : null,
            Attributes = AttributesOf(recipeNamespace, recipeId),
        }));
    }

    /// <inheritdoc/>
    /// <remarks>
    /// <see langword="null"/> without a <see cref="NamespaceCapacity"/> and for a namespace that
    /// does not exist. Otherwise the capacity and what is left of it once held bodies and
    /// outstanding grants are taken off - never below zero, since <see cref="Add"/> is not checked.
    /// Computed from what is held, like stream 7's grant, so nothing is written down.
    /// </remarks>
    public ValueTask<RecipeNamespaceSpace?> GetSpaceAsync(
        string recipeNamespace,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        cancellationToken.ThrowIfCancellationRequested();

        if (NamespaceCapacity is not { } capacity || !_namespaces.ContainsKey(recipeNamespace))
        {
            return ValueTask.FromResult<RecipeNamespaceSpace?>(null);
        }

        var used = Used(recipeNamespace, except: null);

        return ValueTask.FromResult<RecipeNamespaceSpace?>(new RecipeNamespaceSpace
        {
            Available = used >= capacity ? 0 : (uint)(capacity - used),
            Total = capacity,
        });
    }
}
