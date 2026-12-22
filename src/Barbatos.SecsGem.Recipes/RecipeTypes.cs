// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Recipes;

/// <summary>
/// The answer to every primary this package sends - <c>RMACK</c>.
/// </summary>
/// <remarks>
/// <para>
/// <strong>Quoted, and that is worth saying after three chapters of inference.</strong>
/// <c>RMACK</c> has a dictionary entry: a <c>B[1]</c> with 0 meaning accepted, 1 meaning rejected,
/// and 2 to 63 reserved. Streams 13, 8 and 21 all had to read a zero off something else -
/// <c>ACKC8</c>, <c>ACKC21</c>, <c>ABTACK</c> and <c>DELACK</c> have no tables at all. This one
/// does, and it is every acknowledgement this package reads but one - S15F44's <c>VALACK</c>,
/// which is a verdict on a recipe rather than on a transaction.
/// </para>
/// <para>
/// <strong>So <see cref="Other"/> is honest here where it would not have been there.</strong> The
/// table names a reserved range, which means the reference anticipated codes it did not define -
/// exactly the shape <c>GRANT</c> has, and exactly why <c>ItemTransferGrant</c> has an
/// <c>Other</c> and <c>ItemAcknowledgement</c> deliberately does not. A third member is a
/// distinction the source makes, not one this library invented.
/// </para>
/// <para>
/// There is still only <em>one</em> refusal, so a rejected recipe comes back with no reason. The
/// verify data's <c>VFACK</c>, which would have carried one, is among the four pairs this package
/// leaves out. The one reply here that carries a reason is S15F44, and its reason is about the
/// recipe rather than the refusal - see <see cref="RecipeValidation"/>.
/// </para>
/// </remarks>
public enum RecipeAcknowledgement : byte
{
    /// <summary>0 - accepted.</summary>
    Accepted = 0,

    /// <summary>1 - rejected, or an error; the item has no way to say which.</summary>
    Rejected = 1,

    /// <summary>
    /// 2 - anything in the reserved range, which the table names and does not define.
    /// </summary>
    /// <remarks>
    /// Codes 2 to 63 are "reserved / equipment specific". A machine that sends one has said
    /// something this reference cannot interpret, so it reads as a refusal and the code goes to
    /// the log. The value is 2 because that is where the reserved range starts.
    /// </remarks>
    Other = 2,
}

/// <summary>
/// One recipe: which namespace it is in, what it is called, and its body.
/// </summary>
/// <remarks>
/// <para>
/// <strong>The body is plain bytes</strong>, because stream 15 carries it in <c>PPBODY</c> - stream
/// 7's own process-program body, a defined <c>B</c>. That is firmer ground than any payload in this
/// repository has had: stream 8 had to read <c>CPBODY</c> off <c>PPBODY</c>'s <em>slot</em> in a
/// copied design, and streams 13 and 21 could read nothing off anything and carry an encoded item
/// instead. Here the item <em>is</em> <c>PPBODY</c>, in a row whose siblings in stream 7 the
/// reference documented.
/// </para>
/// <para>
/// So a recipe here is the same shape as a control program and not the same shape as a data set or
/// a transferred item - the thing most easily got wrong by anybody using more than one of these
/// four packages.
/// </para>
/// </remarks>
public sealed class Recipe
{
    /// <summary>Gets which namespace it lives in - <c>RCPSPEC</c>.</summary>
    public required string Namespace { get; init; }

    /// <summary>Gets what it is called - <c>RCPID</c>.</summary>
    public required string Id { get; init; }

    /// <summary>Gets the body - <c>PPBODY</c>, a defined <c>B</c>.</summary>
    /// <remarks>Plain bytes, not an encoded item. See the type's remarks.</remarks>
    public ReadOnlyMemory<byte> Body { get; init; }

    /// <summary>Gets whether there is no body.</summary>
    /// <remarks>
    /// An honest question here, unlike in <c>ItemPayload</c>: the bytes are the recipe, so an empty
    /// body is an empty recipe. No <c>Count</c> is needed to tell the two apart.
    /// </remarks>
    public bool IsEmpty => Body.IsEmpty;

    /// <summary>Gets a short description, for logs.</summary>
    /// <returns>The namespace, the identifier and the size.</returns>
    public override string ToString() => $"{Namespace}/{Id} ({Body.Length} bytes)";
}

/// <summary>
/// What S15F5 asks permission for.
/// </summary>
/// <remarks>
/// The cheap place to say no: after the grant, the next message is the whole recipe. Unlike stream
/// 8's load inquire, this one <strong>names what is coming</strong> - S8F1 carries only a
/// <c>LENGTH</c>, because a machine has one boot program and it is anonymous, where a recipe has a
/// namespace and an identifier.
/// </remarks>
public sealed class RecipeDownloadRequest
{
    /// <summary>Gets which namespace it is going into - <c>RCPSPEC</c>.</summary>
    public required string Namespace { get; init; }

    /// <summary>Gets what it will be called - <c>RCPID</c>.</summary>
    public required string Id { get; init; }

    /// <summary>Gets how large the sender says it is - <c>LENGTH</c>.</summary>
    /// <remarks>
    /// <strong>And this one can be checked against what arrives</strong>, because <c>PPBODY</c> is
    /// a <c>B</c> and therefore has a byte count. <c>Barbatos.SecsGem.ControlPrograms</c> can do
    /// the same and for the same reason; <c>Barbatos.SecsGem.DataSets</c> and
    /// <c>Barbatos.SecsGem.ItemTransfer</c> cannot, because their payloads have no format to
    /// measure.
    /// </remarks>
    public uint Length { get; init; }

    /// <summary>Gets a short description, for logs.</summary>
    /// <returns>The namespace, the identifier and the declared length.</returns>
    public override string ToString() => $"{Namespace}/{Id}, {Length} bytes declared";
}

/// <summary>
/// A lock on a recipe - <c>RCPLOCKID</c> - as the encoded item that carried it.
/// </summary>
/// <remarks>
/// <para>
/// <strong>This type exists because <c>RCPLOCKID</c> is undefined and is a spelling of
/// nothing.</strong> The other three names this package carries without a definition each have a
/// base name sitting beside them in the same body - <c>RCPIDNEW</c> and <c>RCPIDDST</c> extend
/// <c>RCPID</c>, <c>RCPSPECDST</c> extends <c>RCPSPEC</c> - so their format is read off an item in
/// the same message. This one has no base, no anagram and no stem anywhere in the reference, so
/// there is nothing to read it off and it is carried as the item it arrived in. That is what
/// <c>Barbatos.SecsGem.DataSets</c> does with <c>DSDATA</c> and
/// <c>Barbatos.SecsGem.ItemTransfer</c> with <c>ITEMDATA</c>.
/// </para>
/// <para>
/// <strong>And carrying it opaquely loses nothing here, which is the plainest case of it in the
/// package.</strong> A lock identifier is minted by the machine in S15F24 and handed straight back
/// to it in S15F25: <em>the end that has to read it is the end that wrote it</em>, so nothing in
/// between needs to know what it is.
/// </para>
/// <para>
/// This used to end "which is why the lock went in where S15F49's owner did not", and the owner is
/// served now. An owner does travel the other way, and its rival <c>RCPOWCODE</c> is a
/// <c>BOOLEAN</c> where a name would be text - two readings, different bytes. What that argument
/// was missing is that <strong>nothing reads an owner</strong>: <c>RCPOWNER</c> is named by exactly
/// one row in the reference, so there is no message anywhere whose parser the format would have to
/// satisfy, and the store keeps whichever item arrived. The lock is still the cleaner case, because
/// the end that reads it is named in the standard rather than absent from it.
/// </para>
/// </remarks>
public sealed class RecipeLockToken
{
    private RecipeLockToken(ReadOnlyMemory<byte> encoded, SecsFormat? format, int? count)
    {
        Encoded = encoded;
        Format = format;
        Count = count;
    }

    /// <summary>Gets the encoded item: header and payload, as it crossed the wire.</summary>
    /// <remarks>Empty for a lock reply that carried no token, which is what a refused lock looks like.</remarks>
    public ReadOnlyMemory<byte> Encoded { get; }

    /// <summary>Gets the format of the item that arrived, when it is known.</summary>
    /// <remarks>
    /// <see langword="null"/> only for a token built from bytes by <see cref="FromEncoded"/>
    /// without one being given - the format is in those bytes, and reading it would mean decoding
    /// them.
    /// </remarks>
    public SecsFormat? Format { get; }

    /// <summary>Gets how many values the item carried, when it is known.</summary>
    /// <remarks>Characters for text, numbers for anything numeric. <see langword="null"/> under the same condition as <see cref="Format"/>.</remarks>
    public int? Count { get; }

    /// <summary>Gets whether there is no token here.</summary>
    /// <remarks>
    /// True for no bytes and for an item that carried no values. <strong>Not the same as having no
    /// bytes</strong>: an encoded empty item still has a format byte and a length byte in front of
    /// it, so an empty <c>A</c> is two bytes and not none - the distinction that cost stream 13's
    /// chapter a bug on its first run.
    /// </remarks>
    public bool IsEmpty => Encoded.IsEmpty || Count == 0;

    /// <summary>Keeps an item by encoding it.</summary>
    /// <param name="item">The item. Stays the caller's to dispose; this does not keep it.</param>
    /// <returns>The token.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <see langword="null"/>.</exception>
    /// <remarks>One copy, because the item borrows pooled memory and is released with its message - the same copy <see cref="Recipe"/> makes of a body.</remarks>
    public static RecipeLockToken From(SecsItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return new RecipeLockToken(item.ToByteArray(), item.Format, item.Count);
    }

    /// <summary>Wraps bytes that are already an encoded item, without copying them.</summary>
    /// <param name="encoded">The encoded item. Must stay valid for as long as the token is used.</param>
    /// <param name="format">The item's format, when the caller knows it.</param>
    /// <param name="count">How many values it carries, when the caller knows it.</param>
    /// <returns>The token.</returns>
    /// <remarks>The way back in for a store that wrote its locks to disk: those bytes are already the store's own.</remarks>
    public static RecipeLockToken FromEncoded(
        ReadOnlyMemory<byte> encoded,
        SecsFormat? format = null,
        int? count = null)
        => new(encoded, format, count);

    /// <summary>Mints a token from text.</summary>
    /// <param name="token">What to call the lock.</param>
    /// <returns>The token, as an encoded <c>A[n]</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="token"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <strong>Text is the store's choice and not the reference's</strong>, which defines
    /// <c>RCPLOCKID</c> nowhere. Here for the stores that want a readable lock without building an
    /// item by hand; nothing in this package depends on the format, because the token goes back
    /// out as whatever came in.
    /// </remarks>
    public static RecipeLockToken FromText(string token)
    {
        ArgumentNullException.ThrowIfNull(token);

        using var item = SecsItem.A(token);

        return From(item);
    }

    /// <summary>Decodes the token back into an item.</summary>
    /// <returns>A fresh item, or <see langword="null"/> when there are no bytes to decode.</returns>
    /// <exception cref="SecsException">The bytes are not a well-formed item.</exception>
    /// <remarks>The item is the caller's to dispose, like anything else out of <c>SecsItem.Decode</c>.</remarks>
    public SecsItem? Decode()
        => Encoded.IsEmpty ? null : SecsItem.Decode(Encoded);

    /// <summary>Gets whether another token is this one.</summary>
    /// <param name="other">The one to compare. <see langword="null"/> is never a match.</param>
    /// <returns>Whether the encoded bytes are identical.</returns>
    /// <remarks>
    /// <strong>The bytes are the whole comparison, because there is no defined format to
    /// canonicalise.</strong> A host that hands back the item it was given compares equal; one
    /// that read the value out and re-encoded it in another format does not - and that is the
    /// right answer rather than a shortcoming, since nothing in the reference says the two mean the
    /// same thing. A store with its own idea of equality overrides nothing: it holds its own locks
    /// and compares them its own way.
    /// </remarks>
    public bool Matches(RecipeLockToken? other)
        => other is not null && Encoded.Span.SequenceEqual(other.Encoded.Span);

    /// <summary>Gets a short description, for logs.</summary>
    /// <returns>The format and the encoded length.</returns>
    public override string ToString()
        => Count is { } count
            ? $"{(Format is { } known ? known.ToString() : "unknown")}[{count}], {Encoded.Length} encoded bytes"
            : $"{(Format is { } format ? format.ToString() : "unknown")}, {Encoded.Length} encoded bytes";
}

/// <summary>
/// A recipe's version, as the item it arrived in - <c>RCPVER</c>, which the reference never defines.
/// </summary>
/// <remarks>
/// <para>
/// The second type in this package of <see cref="RecipeLockToken"/>'s shape, and deliberately a
/// second rather than a shared one: a lock token and a version are different things to a host, and
/// a type called a lock that carried a version would be worse than two types that each say what
/// they hold. What they share is the reason for being opaque.
/// </para>
/// <para>
/// <strong><c>RCPVER</c> is undefined and its only rival is shared.</strong> The dictionary has one
/// version item, <c>RCPVERS</c>, an <c>A[n]</c> that no message names - and S15F45 needs
/// <em>two</em> distinct version formats from it, which is why the revision compare stays out. Here
/// there is one version and one rival, so a format could be read off it; this type carries the item
/// untouched anyway, because a version is the machine's own string and nothing in this library has
/// any use for its value.
/// </para>
/// <para>
/// <strong>Carried opaquely, which is what a label is for.</strong> The machine writes this and the
/// host reads it: a host shows it, or compares it with <see cref="Matches"/> for equality, and
/// neither needs a format. That is <c>V</c>'s position in stream 6, which
/// <c>Barbatos.SecsGem.Gem</c> carries untouched in six rows.
/// </para>
/// <para>
/// This paragraph used to contrast the version with S15F49's owner, which travels the other way
/// and was out at the time. Both are carried untouched now, and for one reason rather than two:
/// <strong>nothing in either direction has to parse the value</strong>. The difference the
/// contrast was reaching for survives in a different place - a value the machine must MINT needs a
/// format the far end can read, which is what keeps <c>SPACEAVAIL</c> and S15F48's nameless
/// column out, and a version is not minted but reported.
/// </para>
/// <para>
/// Which is also why there is no <c>FromText</c> here where the lock has one: a store that mints a
/// lock has to put <em>something</em> on the wire, and a store reporting a version it does not have
/// reports none - <see cref="IRecipeStore.CurrentAsync"/> answers with a null version and the row
/// carries a zero-length item for it.
/// </para>
/// </remarks>
public sealed class RecipeVersion
{
    private RecipeVersion(ReadOnlyMemory<byte> encoded, SecsFormat? format, int? count)
    {
        Encoded = encoded;
        Format = format;
        Count = count;
    }

    /// <summary>Gets the encoded item: header and payload, as it crossed the wire.</summary>
    public ReadOnlyMemory<byte> Encoded { get; }

    /// <summary>Gets the format of the item that arrived, when it is known.</summary>
    /// <remarks><see langword="null"/> for a version built from bytes without one being given.</remarks>
    public SecsFormat? Format { get; }

    /// <summary>Gets how many values the item carried, when it is known.</summary>
    public int? Count { get; }

    /// <summary>Gets whether there is no version here.</summary>
    /// <remarks>
    /// True for no bytes and for an item that carried no values - the second of which is what a
    /// machine reporting a recipe it keeps no version for puts on the wire.
    /// </remarks>
    public bool IsEmpty => Encoded.IsEmpty || Count == 0;

    /// <summary>Keeps an item by encoding it.</summary>
    /// <param name="item">The item. Stays the caller's to dispose; this does not keep it.</param>
    /// <returns>The version.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <see langword="null"/>.</exception>
    public static RecipeVersion From(SecsItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return new RecipeVersion(item.ToByteArray(), item.Format, item.Count);
    }

    /// <summary>Wraps bytes that are already an encoded item, without copying them.</summary>
    /// <param name="encoded">The encoded item. Must stay valid for as long as the version is used.</param>
    /// <param name="format">The item's format, when the caller knows it.</param>
    /// <param name="count">How many values it carries, when the caller knows it.</param>
    /// <returns>The version.</returns>
    /// <remarks>The way back in for a store that keeps its versions as bytes.</remarks>
    public static RecipeVersion FromEncoded(
        ReadOnlyMemory<byte> encoded,
        SecsFormat? format = null,
        int? count = null)
        => new(encoded, format, count);

    /// <summary>Keeps a version given as text.</summary>
    /// <param name="version">The version string.</param>
    /// <returns>The version, as an encoded <c>A[n]</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="version"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <strong>Text is the store's choice and not the reference's.</strong> It is the reading the
    /// dictionary's own unused <c>RCPVERS</c> would give, which makes it a small choice rather than
    /// a free one - but nothing in this package depends on it, because the item goes out as
    /// whatever came in.
    /// </remarks>
    public static RecipeVersion FromText(string version)
    {
        ArgumentNullException.ThrowIfNull(version);

        using var item = SecsItem.A(version);

        return From(item);
    }

    /// <summary>Decodes the version back into an item.</summary>
    /// <returns>A fresh item, or <see langword="null"/> when there are no bytes to decode.</returns>
    /// <exception cref="SecsException">The bytes are not a well-formed item.</exception>
    /// <remarks>The item is the caller's to dispose.</remarks>
    public SecsItem? Decode()
        => Encoded.IsEmpty ? null : SecsItem.Decode(Encoded);

    /// <summary>Gets whether another version is this one.</summary>
    /// <param name="other">The one to compare. <see langword="null"/> is never a match.</param>
    /// <returns>Whether the encoded bytes are identical.</returns>
    /// <remarks>
    /// The bytes are the whole comparison, because there is no defined format to canonicalise -
    /// <see cref="RecipeLockToken.Matches"/> says the same thing at more length.
    /// </remarks>
    public bool Matches(RecipeVersion? other)
        => other is not null && Encoded.Span.SequenceEqual(other.Encoded.Span);

    /// <summary>Gets whether two versions name the same thing, counting "no version" as one answer.</summary>
    /// <param name="first">One version, or <see langword="null"/> for none.</param>
    /// <param name="second">The other, or <see langword="null"/> for none.</param>
    /// <returns>
    /// True when both say there is no version - null, no bytes, or an item that carries no values -
    /// and otherwise when their encoded bytes are identical.
    /// </returns>
    /// <remarks>
    /// <para>
    /// <strong>The comparison S20F13 is answered by, and deliberately looser than
    /// <see cref="Matches"/>.</strong> A grant at S20F9 is compared with the send at S20F11, and
    /// there the host names a version twice and the strict comparison is right. An upload at S20F13
    /// is compared with what the machine <em>holds</em>, and a recipe can hold no version at all -
    /// a stream 15 send clears it - while S15F4 reports that absence as a zero-length item. A host
    /// that echoes the directory's column back has to be told it named the recipe it is looking at,
    /// so "nothing" and "an empty item" are one answer here, whatever format the empty item has.
    /// </para>
    /// <para>
    /// A version built by <see cref="FromEncoded"/> without a count is read for emptiness off its
    /// header - a zero-length item is a format byte and length bytes that are all zero - so a store
    /// that keeps its versions as bytes gets the same answer as one that keeps the item.
    /// </para>
    /// </remarks>
    public static bool AreSame(RecipeVersion? first, RecipeVersion? second)
    {
        var firstIsNone = HoldsNothing(first);
        var secondIsNone = HoldsNothing(second);

        return firstIsNone || secondIsNone
            ? firstIsNone && secondIsNone
            : first!.Encoded.Span.SequenceEqual(second!.Encoded.Span);
    }

    private static bool HoldsNothing(RecipeVersion? version)
    {
        if (version is null || version.IsEmpty)
        {
            return true;
        }

        if (version.Count is not null)
        {
            return false;
        }

        var encoded = version.Encoded.Span;
        var lengthBytes = encoded[0] & 0x03;

        return encoded.Length == 1 + lengthBytes && encoded[1..].IndexOfAnyExcept((byte)0) < 0;
    }

    /// <summary>Gets a short description, for logs.</summary>
    /// <returns>The text when it is text, and the format and length when it is not.</returns>
    /// <remarks>
    /// Unlike a lock token, a version is something a person reads - so when it arrived as text this
    /// prints the text. A lock token prints its shape because its value means nothing to anybody.
    /// </remarks>
    public override string ToString()
    {
        if (Format is { } format && format.IsText() && !Encoded.IsEmpty)
        {
            using var item = Decode();

            if (item is not null)
            {
                return item.Count == 0 ? string.Empty : item.GetString();
            }
        }

        return Count is { } count
            ? $"{(Format is { } known ? known.ToString() : "unknown")}[{count}], {Encoded.Length} encoded bytes"
            : $"{(Format is { } other ? other.ToString() : "unknown")}, {Encoded.Length} encoded bytes";
    }
}

/// <summary>
/// One attribute of a recipe: the name a host chose and the item it set - <c>RCPATTRNAME</c> and
/// <c>RCPATTRVAL</c>.
/// </summary>
/// <remarks>
/// <para>
/// A pair rather than a dictionary entry because S15F4 carries them <em>in order</em>, as a list of
/// pairs inside the recipe's own entry - and a host diffing two directories wants the same order
/// back. <see cref="IRecipeStore.ListRecipesAsync"/> says which order a store gives.
/// </para>
/// <para>
/// <strong>The value is the item, never a chosen reading of it.</strong> That is what let the
/// attribute rows be served at all: <c>RCPATTRVAL</c> has two candidate readings - an <c>A[n]</c>
/// from the RCP family's own <c>RCPATTRDATA</c> and an <c>L[n]</c> from E39's <c>ATTRDATA</c> - and
/// a SECS-II item carries its own format, so neither has to be picked. See
/// <see cref="IRecipeStore.GetAttributeAsync"/>.
/// </para>
/// <para>
/// Whose item it is to dispose depends on where the pair came from, and both ends say so: a store
/// hands out its own, and <see cref="RecipeHost.RequestDirectoryAsync"/> hands out copies decoded
/// out of the reply, because a value of a kilobyte or more arrives in a buffer the codec returns to
/// its pool when the message is disposed.
/// </para>
/// </remarks>
public sealed class RecipeAttribute
{
    /// <summary>Gets the attribute's name - <c>RCPATTRNAME</c>.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the value, as the item it was set with - <c>RCPATTRVAL</c>.</summary>
    public required SecsItem Value { get; init; }

    /// <summary>Gets a short description, for logs.</summary>
    /// <returns>The name, and the value's format and length.</returns>
    /// <remarks>
    /// The value's shape rather than its text, because an attribute can be a list and this has to
    /// be one line in a log either way.
    /// </remarks>
    public override string ToString() => $"{Name} = {Value.Format}[{Value.Count}]";
}

/// <summary>
/// One recipe's row in a namespace's directory - S15F4.
/// </summary>
/// <remarks>
/// <para>
/// <strong>The shape came from a served sibling, which is the whole reason this row went in.</strong>
/// Every item of S15F4 was already carried in this package - <c>RCPID</c> everywhere, <c>RCPVER</c>
/// untouched at S15F36, <c>LENGTH</c> read at S15F5, the attribute pair at S15F27 and S15F29 - so
/// the nesting was the only thing left, and a nesting here has never come from the catalogue's item
/// list. It comes from a row this repository already serves.
/// </para>
/// <para>
/// That row is <strong>S7F36</strong>, the formatted process program directory: a list of entries,
/// one per program, each entry being its row's items in order and <em>ending in a nested list</em>
/// of the group that repeats - <c>PPID</c>, <c>MDLN</c>, <c>SOFTREV</c>, then the commands. This is
/// that shape with a recipe's columns: an identifier, a version, a length, then the attribute pairs.
/// The pair's own order is <c>RecipeCodec.AttributeBody</c>'s, which is S15F28's, so the two rows
/// cannot drift apart.
/// </para>
/// <para>
/// The other reading would put one attribute pair in each entry and repeat a recipe once per
/// attribute. S7F36 is the answer to that too: a reading that makes a row say the same thing several
/// times is a reading to doubt.
/// </para>
/// </remarks>
public sealed class RecipeDirectoryEntry
{
    /// <summary>Gets what the recipe is called - <c>RCPID</c>.</summary>
    public required string Id { get; init; }

    /// <summary>Gets its version, or <see langword="null"/> when the store keeps none - <c>RCPVER</c>.</summary>
    /// <remarks>
    /// Nothing in stream 15 <em>sets</em> a version - S15F7 is a namespace, an identifier and a
    /// body - so a recipe has one only when a host sent it with S20F11 or the application set it
    /// through the store's own door. Both shipped stores keep one that way; a recipe without one
    /// goes out as a zero-length item. See <see cref="RecipeVersion"/>, and
    /// <see cref="IRecipeStore.CurrentAsync"/>, which reports one the same way.
    /// </remarks>
    public RecipeVersion? Version { get; init; }

    /// <summary>Gets how large the body is, in bytes - <c>LENGTH</c>.</summary>
    /// <remarks>
    /// Bytes, and that needs no inference: <c>PPBODY</c> is a defined <c>B</c>, so a recipe has a
    /// byte count - which is the same quantity S15F5 declares and this is why that row could check
    /// it. <c>SPACEAVAIL</c> at S15F39 has no unit written down either, and is read in this one
    /// because it is compared with it.
    /// <para>
    /// <see langword="null"/> when nobody said: a store that keeps no lengths sends a zero-length
    /// item, the way one with no version does in the slot before, and a length this end cannot read
    /// is not a recipe of nought bytes.
    /// </para>
    /// </remarks>
    public uint? Length { get; init; }

    /// <summary>
    /// Gets whether the recipe is locked, or <see langword="null"/> when the store does not say -
    /// <c>RCPLOCK</c>, which only stream 20's directory carries.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <strong>A <c>BOOLEAN</c>, read off the recipe family's own flags.</strong> <c>RCPLOCK</c> is
    /// undefined, and S20F25 was refused on the ground that a lock state
    /// nobody defines cannot tell locked from unlocked - the sentence <c>RCPEXIST</c> and
    /// <c>AUTOSEL</c> were refused on, word for word, until the reference's fifteen
    /// <c>BOOLEAN</c>s were counted and every one of them turned out to be a yes-or-no flag.
    /// <c>RCPOWCODE</c>, <c>RCPRENAME</c> and <c>RCPUPDT</c> are three of them, the RCP family's
    /// own and named by no row; this is the fourth flag of that family to be read off them.
    /// </para>
    /// <para>
    /// S15F4 has no such column, so S15F3 never sends it and
    /// <see cref="RecipeHost.RequestDirectoryAsync"/> leaves it <see langword="null"/>. A store
    /// that does not fill it in sends S20F4 a zero-length item in that slot, the way a recipe with
    /// no version sends one in the slot before - never a <see langword="false"/> it cannot vouch
    /// for.
    /// </para>
    /// </remarks>
    public bool? IsLocked { get; init; }

    /// <summary>
    /// Gets when the body the recipe holds was stored, or <see langword="null"/> when the store does
    /// not say - <c>TIME</c>, which only stream 19's directory carries.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <strong>A defined item, so nothing is read off a slot.</strong> <c>TIME</c> is an
    /// <c>A[16]</c> in the dictionary and the same item S2F18 answers with, so S19F4 writes it in
    /// the sixteen characters the GEM package writes - <c>yyyyMMddHHmmssff</c>, UTC - and a host
    /// sees one format across this stack. What the row leaves to the machine is <em>which</em> time,
    /// and it stands beside <c>RCPREV</c>, the version: so it is when the body that version
    /// describes was stored, and it travels the way the version does - a send sets it, a rename, a
    /// move and a copy carry it, and an attribute, an owner or a flag set leaves it alone.
    /// </para>
    /// <para>
    /// S15F4 and S20F4 have no such column, so <see cref="RecipeHost.RequestDirectoryAsync"/> and
    /// <see cref="RecipeHost.RequestDirectoryWithLocksAsync"/> leave it <see langword="null"/>. A
    /// store that does not fill it in sends S19F4 a zero-length <c>TIME</c> - never the time of the
    /// request, which would claim a body arrived when it did not.
    /// </para>
    /// </remarks>
    public DateTimeOffset? StoredAt { get; init; }

    /// <summary>Gets the recipe's attributes, in the order the store gave them.</summary>
    /// <remarks>Empty when it has none, which is a zero-length list on the wire.</remarks>
    public IReadOnlyList<RecipeAttribute> Attributes { get; init; } = [];

    /// <summary>Gets a short description, for logs.</summary>
    /// <returns>The identifier, the size, how many attributes it has, and whether it is locked when that is known.</returns>
    public override string ToString()
    {
        var size = Length is { } length ? $"{length} bytes" : "no length given";

        return IsLocked is true
            ? $"{Id} ({size}, {Attributes.Count} attribute(s), locked)"
            : $"{Id} ({size}, {Attributes.Count} attribute(s))";
    }
}

/// <summary>
/// One recipe's row in stream 19's directory - S19F4: what it is called, its version and when its
/// body was stored.
/// </summary>
/// <remarks>
/// <para>
/// <strong>A type of its own because S19F4 carries less than S15F4 as well as more.</strong> It has
/// a time per recipe, which nothing in stream 15 or stream 20 reports, and no <c>LENGTH</c> and no
/// attributes - so a <see cref="RecipeDirectoryEntry"/> filled from it would report every recipe as
/// zero bytes long, which is a claim about the recipe rather than about the row.
/// </para>
/// <para>
/// The row's three columns all read. <c>RCPID</c> is defined. <c>RCPREV</c> is not, and it stands
/// exactly where <c>RCPVER</c> stands in S15F4 - second, after the identifier - and where it stands
/// in S20F11 beside S19F7, so it is the version, carried as the item it is, as
/// <see cref="Version"/> is everywhere in this package. <c>TIME</c> is defined. And the nesting is
/// S15F4's, which is S7F36's: a list of entries, each its row's items in order, here with no
/// repeating group at the end.
/// </para>
/// </remarks>
public sealed class RecipeTimedDirectoryEntry
{
    /// <summary>Gets what the recipe is called - <c>RCPID</c>.</summary>
    public required string Id { get; init; }

    /// <summary>Gets its version, or <see langword="null"/> when it has none - <c>RCPREV</c>, read as <c>RCPVER</c>.</summary>
    /// <remarks>A copy decoded out of the reply, so it outlives the message; see <see cref="RecipeVersion"/>.</remarks>
    public RecipeVersion? Version { get; init; }

    /// <summary>
    /// Gets when the machine stored the body, in UTC, or <see langword="null"/> when it did not say
    /// or said it in a form this end could not read - <c>TIME</c>.
    /// </summary>
    /// <remarks>
    /// Read in the sixteen characters this stack writes and in the two shorter forms GEM's clock
    /// allows, fourteen and twelve, all as UTC - <c>Barbatos.SecsGem.ProcessJobs</c> reads S16F11's
    /// <c>TIME</c> the same way. A value that is none of those is <see langword="null"/> here and
    /// logged, because a host that compares two times must not be handed one it guessed.
    /// </remarks>
    public DateTimeOffset? StoredAt { get; init; }

    /// <summary>Gets a short description, for logs.</summary>
    /// <returns>The identifier, its version and when it was stored, each where it is known.</returns>
    public override string ToString()
        => $"{Id} ({Version?.ToString() ?? "no version"}, "
            + $"{(StoredAt is { } at ? at.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture) + " UTC" : "stored at an unknown time")})";
}

/// <summary>
/// Whether a recipe is locked, who took the lock and what releases it - S20F26.
/// </summary>
/// <remarks>
/// <para>
/// <strong>The row that asks which recipes are locked</strong>, which stream 15 does not have. A
/// lock taken at S15F23 or S20F21 is released only by the token it was taken with, so a host that
/// lost its token - a restart is enough - had locked a recipe until somebody walked over to the
/// machine; <see cref="RecipeFileStore.ForgetLocksAsync"/> exists for exactly that. S20F26 carries
/// the token back, so the host that asks can release the lock itself.
/// </para>
/// <para>
/// <strong>All three fields are read without a choice.</strong> <c>RCPLOCK</c> is a
/// <c>BOOLEAN</c> off the RCP family's flags - see <see cref="RecipeDirectoryEntry.IsLocked"/>.
/// <c>OWNERID</c> is what a host sent at S20F21 and only a host reads it back, which is
/// <c>RCPOWNER</c>'s position at S15F49: the item that arrived is the item that comes back.
/// <c>LOCKID</c> stands where <c>RCPLOCKID</c> stands in S15F24, so it is a
/// <see cref="RecipeLockToken"/> - minted by the machine and read back by the machine.
/// </para>
/// <para>
/// Whose <see cref="Owner"/> it is depends on which end built this, and both ends say so: a store
/// hands out its own, and <see cref="RecipeHost.RequestLockStatusAsync"/> hands out a copy the
/// caller disposes.
/// </para>
/// </remarks>
public sealed class RecipeLockStatus
{
    /// <summary>Gets whether the recipe is locked - <c>RCPLOCK</c>.</summary>
    public required bool IsLocked { get; init; }

    /// <summary>
    /// Gets who took the lock, as the item they sent - <c>OWNERID</c>; <see langword="null"/> for
    /// a lock taken at S15F23, which names nobody, and for a recipe that is not locked.
    /// </summary>
    public SecsItem? Owner { get; init; }

    /// <summary>
    /// Gets the token that releases the lock - <c>LOCKID</c>; <see langword="null"/> when the
    /// recipe is not locked or the store will not say.
    /// </summary>
    /// <remarks>
    /// A store may keep it back and report the rest, and S20F26 then carries a zero-length item in
    /// its place. Both shipped stores report it, because the row does and because a token nobody
    /// can recover is what made a lost one permanent.
    /// </remarks>
    public RecipeLockToken? Token { get; init; }

    /// <summary>Gets a short description, for logs.</summary>
    /// <returns>Whether it is locked, and the owner's shape when there is one.</returns>
    /// <remarks>The owner's shape and not its text, for <see cref="RecipeAttribute.ToString"/>'s reason, and never the token.</remarks>
    public override string ToString()
        => !IsLocked
            ? "not locked"
            : Owner is { } owner
                ? $"locked by {owner.Format}[{owner.Count}]"
                : "locked";
}

/// <summary>
/// How much recipe a namespace can still take, and how much it can hold - S15F40.
/// </summary>
/// <remarks>
/// <para>
/// <strong>Both figures count what <c>LENGTH</c> counts: bytes of recipe body.</strong> The
/// reference defines neither <c>SPACEAVAIL</c> nor <c>SPACETOTAL</c>, and its RM family's own
/// <c>RMSPACE</c> - a <c>U4[1]</c> no row names - gives them a format and no unit. The unit comes
/// from the comparison a host makes with them: the space left against the size of the recipe it
/// means to send, which is the <c>LENGTH</c> it declares at S15F5. A comparison has the unit of its
/// other operand, and this package has read that one as a byte count since S15F5 was served,
/// because <c>PPBODY</c> is a <c>B</c>. The reference makes the same connection in the same family:
/// its unused <c>RMGRNT</c> refuses a recipe download with "Denied - insufficient space".
/// </para>
/// <para>
/// <strong>So the space is a budget, not a measurement of a disk</strong>, and it is one a host can
/// test: a download whose declared length is no more than <see cref="Available"/> is never refused
/// for want of space, because both shipped stores reserve a grant's length against the namespace
/// until the recipe arrives. It can still be refused for anything else - a lock, a recipe larger
/// than the store takes in one piece, a namespace deleted in between - and <c>RMACK</c> has one
/// refusal code for all of them, exactly as it has at every other row here.
/// </para>
/// </remarks>
public sealed class RecipeNamespaceSpace
{
    /// <summary>Gets how many more bytes of recipe body the namespace will take - <c>SPACEAVAIL</c>.</summary>
    /// <remarks>
    /// What is held and what has been granted and not yet sent are both taken off: a grant is a
    /// promise of space, so two hosts' worth of downloads cannot be granted into room for one.
    /// </remarks>
    public required uint Available { get; init; }

    /// <summary>Gets how many bytes of recipe body the namespace holds at most - <c>SPACETOTAL</c>.</summary>
    public required uint Total { get; init; }

    /// <summary>Gets a short description, for logs.</summary>
    /// <returns>The two figures and their unit.</returns>
    public override string ToString()
        => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{Available} of {Total} bytes free");
}

/// <summary>
/// A machine's verdict on one of its recipes, and the attributes it names beside it - S15F44.
/// </summary>
/// <remarks>
/// <para>
/// <strong>What validation means is the machine's own, and that is not a gap in this package -
/// it is the row.</strong> E5 defines the transaction and never says what a valid recipe is, the
/// recipe lock's position exactly: there the standard gives the transaction and leaves out every
/// consequence, here it gives the question and leaves out every rule. So a store does not validate
/// anything by itself; an application that knows what its recipes must contain supplies a
/// validator, and a store without one says so the only way the row can.
/// </para>
/// <para>
/// <strong>The verdict is <c>VALACK</c>, read the way this repository reads every untabled
/// acknowledgement.</strong> The item is undefined, and an untabled <c>*ACK</c> reads zero as
/// accepted off the forty-one tabled ones, which is how <c>ACKC8</c> and <c>ACKC21</c> are read
/// here. Its anagram <c>VLAACK</c> is defined as a <c>B[1]</c> whose table is 0 "accepted, match
/// confirmed" and 1 "mismatch detected", named at S2F46, which <c>Barbatos.SecsGem.Gem</c> serves -
/// and nothing rests on the two being one item, which the catalogue reads as more likely a
/// collision, because the anagram says the same about zero and the rivalry puts no byte in doubt.
/// So <see cref="IsValid"/> is zero and nothing else, and a machine that did not check sends 1 -
/// "not confirmed", which is what <c>RMACK</c>'s one refusal code says for every transaction here
/// that a store does not perform.
/// </para>
/// <para>
/// <strong>The names are the reason and never the verdict</strong>, which is the rule
/// <c>ERRCODE</c> keeps beside <c>ACKA</c>. The shape is a served sibling's, S2F46: an
/// acknowledgement and then a list of what it is about, which is the part the row plays whatever
/// its first item is called. A machine usually names the attributes it
/// found fault with, and the store does not check that they are attributes a host set - which
/// parameters a recipe has inside its body is as much the machine's knowledge as what makes one
/// valid.
/// </para>
/// </remarks>
public sealed class RecipeValidation
{
    /// <summary>Gets whether the machine confirms the recipe is valid - <c>VALACK</c> zero.</summary>
    /// <remarks>
    /// Anything but zero is <see langword="false"/>: a refusal under the family's reading, a
    /// mismatch under <c>VLAACK</c>'s, and a confirmation under neither.
    /// </remarks>
    public required bool IsValid { get; init; }

    /// <summary>Gets the attributes the machine names beside its verdict - <c>RCPATTRNAME</c>, in order.</summary>
    /// <remarks>
    /// Empty when it names none, which is a zero-length list on the wire. A name a host could not
    /// read is an empty string in its place, so the count is the machine's.
    /// </remarks>
    public IReadOnlyList<string> AttributeNames { get; init; } = [];

    /// <summary>Gets a short description, for logs.</summary>
    /// <returns>The verdict, and the names when there are any.</returns>
    public override string ToString()
        => AttributeNames.Count == 0
            ? IsValid ? "valid" : "not valid"
            : $"{(IsValid ? "valid" : "not valid")}: {string.Join(", ", AttributeNames)}";
}

/// <summary>
/// What a validator is shown of the recipe it is asked about.
/// </summary>
/// <remarks>
/// <para>
/// Everything a store holds about one recipe: the body, the version a host sent or the application
/// set, and the attributes in the order S15F4 lists them. A class rather than a list of
/// parameters, so a store can show a validator more later without breaking one written now.
/// </para>
/// <para>
/// <strong>Every item in it is the store's, for the length of the call.</strong> A validator reads
/// them and keeps nothing: copy an attribute's value with
/// <c>SecsItem.Decode(value.ToByteArray())</c> before holding it past the call, and never dispose
/// one - the rule <see cref="IRecipeStore.GetAttributeAsync"/> states for every item a store hands
/// out.
/// </para>
/// </remarks>
public sealed class RecipeValidationContext
{
    /// <summary>Gets the recipe - its namespace, its identifier and its body.</summary>
    public required Recipe Recipe { get; init; }

    /// <summary>Gets its version, or <see langword="null"/> when it has none.</summary>
    public RecipeVersion? Version { get; init; }

    /// <summary>Gets its attributes, in the order the store's directory gives them.</summary>
    public IReadOnlyList<RecipeAttribute> Attributes { get; init; } = [];

    /// <summary>Gets a short description, for logs.</summary>
    /// <returns>The recipe and how many attributes it has.</returns>
    public override string ToString() => $"{Recipe} with {Attributes.Count} attribute(s)";
}
