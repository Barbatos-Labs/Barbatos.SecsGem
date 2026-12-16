// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Globalization;
using Barbatos.SecsGem.Internal;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGem.Recipes;

/// <summary>
/// A recipe store that outlives the process, by keeping each recipe in a file.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="RecipeInMemoryStore"/> loses everything when the equipment is upgraded, crashes or
/// loses power, and a recipe is the thing in this library a host would least like to send twice.
/// This writes a recipe to disk before it answers S15F8, and adopts what is still there when it is
/// next constructed.
/// </para>
/// <para>
/// <strong>The shape is <c>GemFileSpool</c>'s and so are its reasons.</strong> One file per recipe
/// rather than one log: a log needs a durable cursor, compaction and a checksum to find the record
/// a power cut caught halfway, where a file per recipe replaces all three with a rename - the
/// record is written under a temporary name and <c>File.Move</c> within one directory is atomic, so
/// a recipe is either a whole record or not a record at all. Writes go through
/// <see cref="FileOptions.WriteThrough"/>, a disk round trip per recipe, which is the point: a
/// buffered write the operating system has not flushed is exactly what a power cut takes, and a
/// store that lost a recipe it had acknowledged would be worse than no store.
/// </para>
/// <para>
/// <strong>A file name carries nothing but a sequence number, and the recipe's namespace and
/// identifier live inside the record.</strong> Both halves of that matter. Identity inside the
/// record is what lets the constructor adopt a directory it has never seen, and it means no name a
/// host chose is ever part of a path - so there is nothing to escape, no reserved device name to
/// collide with, and two identifiers that differ only in case stay two recipes on a file system
/// that would have made them one. And because the file name says nothing about which recipe it
/// holds, <see cref="RenameAsync"/>, <see cref="MoveAsync"/> and an overwriting
/// <see cref="SaveAsync(string, string, ReadOnlyMemory{byte}, CancellationToken)"/> are each a
/// single atomic rewrite of one file: <strong>a recipe never has two records</strong>, so no
/// interruption can leave a duplicate for the next start to choose between. That is what made
/// S20F15 cost nothing here - a move to another namespace rewrites one more field of the same
/// record.
/// </para>
/// <para>
/// <strong>The index is in memory and the files are the durable copy</strong>, so listing, locking
/// and refusing cost no directory scan. Unlike the spool the bodies are <em>not</em> held: a
/// machine with a hundred recipes of a megabyte should not carry a hundred megabytes to answer
/// S15F9, so <see cref="LoadAsync(string, string, CancellationToken)"/> reads the one file it needs. The scan happens once, in the
/// constructor.
/// </para>
/// <para>
/// <strong>What comes back after a restart is what a host asked for.</strong> Namespaces, recipes,
/// locks and the selection are all things a host told the machine, so all four are durable - the
/// rule every state machine in this repository keeps. <strong>Download grants are not.</strong> A
/// grant is a transaction in flight: the S15F5 was answered and the S15F7 never arrived, so it ends
/// the way an interruption ends and the host asks again. That is the judgement E87's and E94's
/// snapshots make about anything in progress, and <see cref="GrantedCount"/> is zero on every open.
/// </para>
/// <para>
/// A lock therefore outlives the host that took it. Stream 15 has no message that asks which
/// recipes are locked and none that forces one open, so a host that crashed holding a token used to
/// leave a recipe locked until somebody intervened. <strong>Stream 20 has the first of those</strong>
/// - S20F25, served - and its reply carries the token, so a host that lost one reads it back and
/// releases its own lock. Nothing on the wire forces a lock open still, and
/// <see cref="ForgetLocksAsync"/> stays the door for the operator standing at the machine.
/// </para>
/// <para>
/// <strong>No <c>Capture</c> and no <c>Restore</c>.</strong> This is durable through an
/// implementation, like the GEM spool and for its reason: a store is not a state machine claiming
/// something about itself, and a snapshot pair here would be a third mechanism over two.
/// </para>
/// <para>
/// One store per directory. Two over the same one would fight over the sequence numbers and hand
/// each other's recipes to the same host.
/// </para>
/// </remarks>
public sealed class RecipeFileStore : IRecipeStore
{
    /// <summary>The extension a finished recipe record carries.</summary>
    public const string RecordExtension = ".recipe";

    /// <summary>The extension appended to any file while it is being written.</summary>
    public const string PartialExtension = DurableRecordDirectory.PartialExtension;

    /// <summary>The file the namespaces are listed in.</summary>
    public const string NamespacesFile = "namespaces";

    /// <summary>The file the locks are kept in.</summary>
    public const string LocksFile = "locks";

    /// <summary>The file the owners of locks taken at S20F21 are kept in.</summary>
    /// <remarks>
    /// <para>
    /// A side file and not a fourth entry per lock, because <see cref="LocksFile"/> is read three
    /// entries at a time and a directory an earlier version of this library wrote has no owners in
    /// it - the parity argument <see cref="OwnersFile"/> makes for the records.
    /// </para>
    /// <para>
    /// <strong>Each owner names the token of the lock it belongs to</strong>, and is adopted only
    /// beside a lock holding that token. Two files cannot be written in one step, so one of them
    /// can be left behind by an interruption - and an owner keyed by the recipe alone, left behind
    /// by a lock that never committed, would attach itself to the next lock on that recipe and
    /// report somebody S20F21 never named. A token names one lock, so an owner left behind by
    /// another lock matches nothing and is dropped on the next open.
    /// </para>
    /// <para>
    /// <strong>Within one process.</strong> The counter in a token starts again with the process, so
    /// a later one can mint the very token a left-behind owner names. So while the file may hold an
    /// entry no lock adopted, the next lock of either kind rewrites it before writing the lock, and
    /// a left-behind owner is gone before its token can be minted again.
    /// </para>
    /// </remarks>
    public const string LockOwnersFile = "lockowners";

    /// <summary>The file the selection is kept in.</summary>
    public const string SelectedFile = "selected";

    /// <summary>The file the recipe owners are kept in.</summary>
    /// <remarks>
    /// A side file and not a field of the record, because the record's fields are two and then a
    /// name-and-value pair per attribute - an <strong>even</strong> count, which is what lets a
    /// store read a directory an earlier version of this library wrote. A single extra field would
    /// break that parity for every record ever written. The locks are kept outside the record for
    /// the same reason and adopted by the same rule.
    /// </remarks>
    public const string OwnersFile = "owners";

    /// <summary>The file the recipe versions are kept in.</summary>
    /// <remarks>
    /// <strong>Written down where a namespace attribute is not</strong>, and the line between them
    /// is whether an application could put it back. A namespace attribute is configuration: the
    /// same every start, so it comes from wherever the rest of the configuration does. A version
    /// tracks a <em>body a host sent</em> - it moves when a recipe is downloaded again - so a
    /// start-up cannot reconstruct it, and a store that forgot it would answer S15F4 and S15F36
    /// with a different directory than it did a minute earlier.
    /// </remarks>
    public const string VersionsFile = "versions";

    /// <summary>The file the auto-select flags are kept in.</summary>
    /// <remarks>
    /// Durable with no argument needed: <strong>a host sets this one</strong>, at S15F41, so the
    /// rule applies as written - what a host told the machine comes back. Two entries per recipe
    /// whose flag is on, and nothing for the rest, because a boolean per recipe is a set of the
    /// ones it is true for.
    /// </remarks>
    public const string AutoSelectFile = "autoselect";

    /// <summary>The file the times each body was stored are kept in.</summary>
    /// <remarks>
    /// <para>
    /// The <c>TIME</c> S19F4 reports beside each version, as UTC ticks. A side file for the
    /// owners' reason - the record's field count stays even - and <strong>durable</strong>, which
    /// needs saying because a time is something the machine observed rather than something a host
    /// told it. The rule about observations is about the world, which an outage can change: where
    /// a carrier is, what a sensor reads. When this store wrote a body is a fact about a record the
    /// store still holds, and nothing that happens while the machine is off makes it untrue - the
    /// GEM spool reports <c>SpoolStartTime</c> as its oldest message's own time across a restart
    /// for exactly that reason.
    /// </para>
    /// <para>
    /// Written on every send, because every send stores a body; and after the record, so an
    /// interruption between the two leaves the earlier time beside the new body only for a host
    /// that was told nothing and sends again. A directory written before this file existed has no
    /// times, and its recipes go out with a zero-length <c>TIME</c> until they are next sent - never
    /// with the time of the restart, which would claim a body arrived when it did not.
    /// </para>
    /// </remarks>
    public const string TimesFile = "times";

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly DurableRecordDirectory _records;
    private readonly ConcurrentDictionary<string, bool> _namespaces = new(StringComparer.Ordinal);
    // The sequence number of the record AND the length of the body in it. Both are facts about
    // the one record, so they travel together: S15F4 reports a length, and reading every file to
    // find one would undo the reason this store holds no bodies in the first place.
    private readonly ConcurrentDictionary<(string Namespace, string Id), (long Sequence, uint Length)> _recipes = new();
    private readonly ConcurrentDictionary<(string Namespace, string Id), Grant> _granted = new();
    // A lock and the owner S20F21 named, as one value: the questions that only read take no gate,
    // and S20F26 reports both, so two dictionaries could answer with half a lock.
    private readonly ConcurrentDictionary<(string Namespace, string Id), HeldLock> _locks = new();

    // Encoded, not as a SecsItem, for the reason ItemFileStore keeps stream 21's attributes that
    // way: the bytes are what was written down, and decoding fresh per request is what stops one
    // caller's item being handed to another.
    private readonly ConcurrentDictionary<(string Namespace, string Id, string Attribute), byte[]> _attributes = new();

    // The owner a host set at S15F49, encoded, for the reason the attributes are encoded.
    private readonly ConcurrentDictionary<(string Namespace, string Id), byte[]> _owners = new();

    // And the version - RCPVER, which S15F4 and S15F36 carry, set by a host's S20F11 or by the
    // application's own door. Encoded too, so what comes back is the item that was given.
    private readonly ConcurrentDictionary<(string Namespace, string Id), byte[]> _versions = new();

    // The auto-select flag a host set at S15F41 - the recipes it is ON for and no others.
    private readonly ConcurrentDictionary<(string Namespace, string Id), bool> _automatic = new();

    // When each body was stored - the TIME S19F4 reports - travelling as the version does.
    private readonly ConcurrentDictionary<(string Namespace, string Id), DateTimeOffset> _stored = new();
    private readonly TimeProvider _timeProvider;

    // And the attributes of a NAMESPACE, which are NOT written down. No row in the reference sets
    // one, so this is not what a host told the machine: it is the application's own wiring,
    // supplied on every start like the directory path and the logger - which is exactly why the
    // service program store does not write its Run delegate down either. An application that sets
    // these once and expects a restart to remember them is the one case where this store answers
    // differently from its in-memory sibling, and the README says so.
    private readonly ConcurrentDictionary<(string Namespace, string Attribute), SecsItem> _namespaceAttributes = new();

    private readonly ILogger _logger;

    private Selection? _selected;
    private long _next;
    private long _minted;

    // Whether LockOwnersFile may hold an entry no lock adopted: one an earlier process left when
    // its write of the lock failed, or an unlock whose second write failed. Such an entry is
    // harmless until a lock is minted with the same token - and the counter starts again with the
    // process, so a later process can mint it. So the next lock of either kind rewrites the file
    // first while this is set, and nothing can ever adopt an owner it was not taken with.
    private bool _lockOwnersStale;

    /// <summary>Opens a store over a directory, adopting whatever is already in it.</summary>
    /// <param name="directory">Where the records live. Created if it does not exist.</param>
    /// <param name="logger">Diagnostics. <see langword="null"/> discards them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="directory"/> is <see langword="null"/>.</exception>
    /// <exception cref="IOException">The directory cannot be created or read.</exception>
    /// <remarks>
    /// <para>
    /// The directory is created and scanned here rather than on first use, so a path that is wrong
    /// fails at start-up where an operator is looking and not when a host finally sends a recipe.
    /// </para>
    /// <para>
    /// Any leftover <c>.writing</c> file is deleted: its write never finished, so nothing was ever
    /// told the recipe arrived. A file whose name is not a sequence number is left alone - this
    /// store did not write it - and so is a record this version cannot read, because a downgrade
    /// should not throw away a fab's recipes. Both are counted and logged.
    /// </para>
    /// <para>
    /// A namespace holding a recipe exists whether or not the small files survived, because the
    /// record carries its own namespace: losing a list is not a reason to lose a recipe. A lock or a
    /// selection naming a recipe that is not there is dropped, which is <c>Restore</c>'s rule in the
    /// packages that have one - the record is faithful and the judgement is in the reading.
    /// </para>
    /// </remarks>
    public RecipeFileStore(string directory, ILogger<RecipeFileStore>? logger = null)
        : this(directory, TimeProvider.System, logger)
    {
    }

    /// <summary>Opens a store over a directory, adopting whatever is already in it, with its times from <paramref name="timeProvider"/>.</summary>
    /// <param name="directory">Where the records live. Created if it does not exist.</param>
    /// <param name="timeProvider">
    /// Where the time a body was stored comes from - the <c>TIME</c> S19F4 reports. The hosting
    /// extensions pass the container's.
    /// </param>
    /// <param name="logger">Diagnostics. <see langword="null"/> discards them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="directory"/> or <paramref name="timeProvider"/> is <see langword="null"/>.</exception>
    /// <exception cref="IOException">The directory cannot be created or read.</exception>
    /// <remarks>Everything the other constructor says, which is this one with the system clock.</remarks>
    public RecipeFileStore(string directory, TimeProvider timeProvider, ILogger<RecipeFileStore>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(directory);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _timeProvider = timeProvider;
        _logger = logger ?? NullLogger<RecipeFileStore>.Instance;
        _records = new DurableRecordDirectory(directory, RecordExtension, _logger);

        var unreadable = 0;

        foreach (var (sequence, path) in _records.Records())
        {
            if (ReadFull(path) is not { } record)
            {
                unreadable++;
                continue;
            }

            var key = (record.Namespace, record.Id);

            // Two records for one recipe cannot be left behind by this store - a rewrite is one
            // file - so this is somebody having copied files in. The higher sequence is the later
            // write and the lower one goes, because keeping both would make the next open's answer
            // depend on the order the file system happened to enumerate them in.
            if (_recipes.TryGetValue(key, out var held))
            {
                _logger.LogWarning(
                    "Two records hold {Namespace}/{Id}; keeping sequence {Kept} and deleting {Dropped}.",
                    record.Namespace,
                    record.Id,
                    Math.Max(held.Sequence, sequence),
                    Math.Min(held.Sequence, sequence));

                _records.Delete(Math.Min(held.Sequence, sequence));

                if (sequence < held.Sequence)
                {
                    continue;
                }
            }

            _recipes[key] = (sequence, (uint)record.Body.Length);
            _namespaces[record.Namespace] = true;
            _next = Math.Max(_next, sequence + 1);

            // Attributes come back because a host set them, which is the rule: what the host told
            // the machine returns and what the machine observed does not. They are in the recipe's
            // own record rather than in a side file, so a recipe and its attributes cannot be
            // adopted apart - and the one that loses the duplicate check above loses its
            // attributes with it.
            foreach (var (name, value) in record.Attributes)
            {
                _attributes[(record.Namespace, record.Id, name)] = value;
            }
        }

        foreach (var name in _records.ReadEntries(NamespacesFile))
        {
            _namespaces[Text(name)] = true;
        }

        foreach (var entry in _records.ReadEntries(LocksFile).Chunk(3))
        {
            if (entry.Length == 3 && _recipes.ContainsKey((Text(entry[0]), Text(entry[1]))))
            {
                _locks[(Text(entry[0]), Text(entry[1]))] = new HeldLock(RecipeLockToken.FromEncoded(entry[2]), null);
            }
        }

        // An owner comes back beside the lock it was taken with and no other, which is why its
        // entry carries that lock's token: see LockOwnersFile.
        foreach (var entry in _records.ReadEntries(LockOwnersFile).Chunk(4))
        {
            var key = entry.Length == 4 ? (Text(entry[0]), Text(entry[1])) : default;

            if (entry.Length == 4
                && _locks.TryGetValue(key, out var held)
                && held.Token.Encoded.Span.SequenceEqual(entry[2]))
            {
                _locks[key] = held with { Owner = entry[3] };
            }
            else
            {
                _lockOwnersStale = true;
            }
        }

        // An owner naming a recipe that is no longer on the disk is dropped, which is the locks'
        // rule and Restore's: the record is faithful and the judgement is in the reading.
        foreach (var entry in _records.ReadEntries(OwnersFile).Chunk(3))
        {
            if (entry.Length == 3 && _recipes.ContainsKey((Text(entry[0]), Text(entry[1]))))
            {
                _owners[(Text(entry[0]), Text(entry[1]))] = entry[2];
            }
        }

        // Same rule as the owners: a version naming a recipe that is no longer on the disk is
        // dropped, because the judgement belongs in the reading.
        foreach (var entry in _records.ReadEntries(VersionsFile).Chunk(3))
        {
            if (entry.Length == 3 && _recipes.ContainsKey((Text(entry[0]), Text(entry[1]))))
            {
                _versions[(Text(entry[0]), Text(entry[1]))] = entry[2];
            }
        }

        // The same rule again, and one more: a time that is not eight bytes of ticks in range is
        // not this store's, and is dropped rather than read as some other moment.
        foreach (var entry in _records.ReadEntries(TimesFile).Chunk(3))
        {
            if (entry.Length == 3
                && entry[2].Length == sizeof(long)
                && BinaryPrimitives.ReadInt64BigEndian(entry[2]) is var ticks and >= 0
                && ticks <= DateTimeOffset.MaxValue.UtcTicks
                && _recipes.ContainsKey((Text(entry[0]), Text(entry[1]))))
            {
                _stored[(Text(entry[0]), Text(entry[1]))] = new DateTimeOffset(ticks, TimeSpan.Zero);
            }
        }

        // Two entries apiece here, not three: the flag is the presence of the pair.
        foreach (var entry in _records.ReadEntries(AutoSelectFile).Chunk(2))
        {
            if (entry.Length == 2 && _recipes.ContainsKey((Text(entry[0]), Text(entry[1]))))
            {
                _automatic[(Text(entry[0]), Text(entry[1]))] = true;
            }
        }

        var selection = _records.ReadEntries(SelectedFile);

        if (selection.Count == 2 && _recipes.ContainsKey((Text(selection[0]), Text(selection[1]))))
        {
            _selected = new Selection(Text(selection[0]), Text(selection[1]));
        }

        if (_recipes.Count > 0 || _namespaces.Count > 0 || _records.Swept > 0 || unreadable > 0)
        {
            _logger.LogInformation(
                "Recipe directory {Directory} opened with {Recipes} recipe(s) in {Namespaces} namespace(s), "
                    + "{Locks} lock(s), {Partial} unfinished write(s) removed and {Unreadable} unreadable record(s) left alone.",
                Directory,
                _recipes.Count,
                _namespaces.Count,
                _locks.Count,
                _records.Swept,
                unreadable);
        }
    }

    /// <summary>Gets the directory the records live in, as a full path.</summary>
    public string Directory => _records.Path;

    /// <summary>Gets or sets the largest recipe this store will take. Default one mebibyte.</summary>
    /// <remarks>
    /// A declared length beyond this is refused at S15F5, which is what the request exists for.
    /// Not durable, deliberately: it is this machine's configuration rather than anything a host
    /// said, so it comes from wherever the application sets it on the next start. A limit on one
    /// recipe and not a space, so S15F40 does not report it - see <see cref="NamespaceCapacity"/>.
    /// </remarks>
    public uint MaximumLength { get; set; } = 1024 * 1024;

    /// <summary>
    /// Gets or sets how many bytes of recipe body each namespace holds at most, or
    /// <see langword="null"/> - the default - for no limit and no account of space.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <see cref="RecipeInMemoryStore.NamespaceCapacity"/>'s rules exactly: what S15F40 reports, in
    /// <c>LENGTH</c>'s unit, less the bodies a namespace holds and the lengths granted into it; and
    /// checked by every row that adds bytes to a namespace - the grant, the copy, and a move into
    /// another namespace.
    /// </para>
    /// <para>
    /// <strong>Not durable, for <see cref="MaximumLength"/>'s reason</strong>: it is configuration,
    /// supplied on every start. What it is measured against is durable already - the bodies are on
    /// the disk - and the grants are not, because a grant is a transaction in flight, so a restart
    /// gives the space back that an unfinished download had reserved. A machine that comes back with
    /// a smaller capacity than it holds reports no space left rather than a figure below zero.
    /// </para>
    /// </remarks>
    public uint? NamespaceCapacity { get; set; }

    /// <summary>Gets how many recipes are held, across every namespace.</summary>
    public int Count => _recipes.Count;

    /// <summary>Gets how many downloads have been granted and not yet sent.</summary>
    /// <remarks>Zero on every open: a grant is a transaction in flight, so a restart ends it.</remarks>
    public int GrantedCount => _granted.Count;

    /// <summary>Gets how many recipes are locked.</summary>
    public int LockedCount => _locks.Count;

    /// <summary>Gets which recipe is selected, or <see langword="null"/> when none is.</summary>
    /// <remarks>
    /// The namespace and the identifier, where <see cref="RecipeInMemoryStore.Selected"/> is a whole
    /// <see cref="Recipe"/> - because the body is in a file, and a property that read a megabyte off
    /// a disk would be a trap rather than a convenience. <see cref="LoadAsync(string, string, CancellationToken)"/> fetches it.
    /// </remarks>
    public (string Namespace, string Id)? SelectedId
        => _selected is { } selected ? (selected.Namespace, selected.Id) : null;

    /// <summary>
    /// Gets or sets what decides whether a recipe is valid, or <see langword="null"/> when this
    /// machine has no rules - S15F43's answer.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <see cref="RecipeInMemoryStore.Validator"/>'s rules, and one more of its own: it is
    /// <strong>not written down</strong>. A validator is not state but the machine's wiring,
    /// supplied on every start like the directory - the position a service program's <c>Run</c>
    /// delegate is in - and a verdict is computed from what is held, so nothing about validation
    /// outlives the process or needs to.
    /// </para>
    /// <para>
    /// Called after the body has been read and the gate released, so a slow validator holds up the
    /// host that asked and nobody else, and one that reads this store back cannot deadlock it.
    /// </para>
    /// </remarks>
    public Func<RecipeValidationContext, RecipeValidation>? Validator { get; set; }

    /// <summary>Gets whether a namespace is there.</summary>
    /// <param name="recipeNamespace">Which one.</param>
    /// <returns>Whether it is.</returns>
    public bool HasNamespace(string recipeNamespace) => _namespaces.ContainsKey(recipeNamespace);

    /// <summary>Gets whether a recipe is locked.</summary>
    /// <param name="recipeNamespace">Which namespace.</param>
    /// <param name="recipeId">Which recipe.</param>
    /// <returns>Whether it is.</returns>
    /// <remarks>Says nothing about <em>which</em> lock, for the reason <see cref="RecipeInMemoryStore.IsLocked"/> gives.</remarks>
    public bool IsLocked(string recipeNamespace, string recipeId)
        => _locks.ContainsKey((recipeNamespace, recipeId));

    /// <summary>Forgets every lock, which no message of stream 15 can do.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How many were forgotten.</returns>
    /// <remarks>
    /// <strong>The door E5 does not give.</strong> A lock is released by the token it was taken with
    /// and by nothing else. Stream 15 has no row that asks which recipes are locked; stream 20's
    /// S20F25 does and hands the token back, so a host that lost one can now release its own lock -
    /// but nothing on the wire releases a lock <em>without</em> its token. This is that, for the
    /// operator who has to get the machine working again, and it is deliberately not reachable from
    /// the wire: <see cref="RecipeEquipment"/> routes no message to it.
    /// </remarks>
    public async ValueTask<int> ForgetLocksAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            var forgotten = _locks.Count;

            if (forgotten > 0)
            {
                _locks.Clear();
                await WriteLocksAsync(cancellationToken).ConfigureAwait(false);
                await WriteLockOwnersAsync(cancellationToken).ConfigureAwait(false);

                _logger.LogWarning(
                    "{Count} recipe lock(s) were forgotten by hand, which no host asked for.",
                    forgotten);
            }

            return forgotten;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<string>> ListNamespacesAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Ordered so a host can diff two answers, as the in-memory store's is. No gate: the
        // dictionaries are concurrent precisely so the questions that only read cost nothing.
        IReadOnlyList<string> listed = [.. _namespaces.Keys.OrderBy(name => name, StringComparer.Ordinal)];

        return ValueTask.FromResult(listed);
    }

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// <strong>Answered out of the index, not off the disk.</strong> The length comes from the
    /// record that was written or adopted, which is why it is kept beside the sequence number: a
    /// directory that read every file to measure it would undo the reason this store holds no
    /// bodies. So a file somebody deleted behind this store is still listed, with the length it had
    /// - and <see cref="LoadAsync(string, string, CancellationToken)"/> is where that is discovered, refused and logged.
    /// </para>
    /// <para>
    /// No gate, like the other questions that only read. The attribute values are decoded fresh, so
    /// two hosts asking at once never share one item - the rule
    /// <see cref="GetAttributeAsync"/> states, and the one difference from the in-memory store,
    /// which hands out its own.
    /// </para>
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
            if (!_recipes.TryGetValue(key, out var entry))
            {
                // Deleted while this answer was being built. A directory is what is there now.
                continue;
            }

            entries.Add(new RecipeDirectoryEntry
            {
                Id = key.Id,
                Version = VersionOf(key.Namespace, key.Id),
                Length = entry.Length,
                IsLocked = _locks.ContainsKey(key),
                StoredAt = _stored.TryGetValue(key, out var storedAt) ? storedAt : null,
                Attributes = AttributesOf(key.Namespace, key.Id),
            });
        }

        return ValueTask.FromResult<IReadOnlyList<RecipeDirectoryEntry>?>(entries);
    }

    // The attributes of one recipe, sorted by name so two directories can be diffed, and decoded
    // out of the bytes this store keeps rather than shared.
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
                attributes.Add(new RecipeAttribute { Name = key.Attribute, Value = SecsItem.Decode(value) });
            }
        }

        return attributes;
    }

    /// <inheritdoc />
    public async ValueTask<RecipeAcknowledgement> CreateNamespaceAsync(
        string recipeNamespace,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (!_namespaces.TryAdd(recipeNamespace, true))
            {
                return RecipeAcknowledgement.Rejected;
            }

            await WriteNamespacesAsync(cancellationToken).ConfigureAwait(false);

            return RecipeAcknowledgement.Accepted;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public async ValueTask<RecipeAcknowledgement> DeleteNamespaceAsync(
        string recipeNamespace,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (!_namespaces.ContainsKey(recipeNamespace))
            {
                return RecipeAcknowledgement.Rejected;
            }

            // The rule the in-memory store makes, kept here rather than shared: S15F17 names no
            // recipe, so a namespace that still holds one is not deleted. It matters more with a
            // store that persists, because the message would be taking a directory off a disk.
            if (_recipes.Keys.Any(key => string.Equals(key.Namespace, recipeNamespace, StringComparison.Ordinal)))
            {
                return RecipeAcknowledgement.Rejected;
            }

            _namespaces.TryRemove(recipeNamespace, out _);
            await WriteNamespacesAsync(cancellationToken).ConfigureAwait(false);

            // Nothing to write for these: a namespace attribute is the application's wiring and
            // was never on the disk. Dropped all the same, so a namespace created again under the
            // same name does not answer S15F51 with what the last one had.
            foreach (var key in _namespaceAttributes.Keys)
            {
                if (string.Equals(key.Namespace, recipeNamespace, StringComparison.Ordinal))
                {
                    _namespaceAttributes.TryRemove(key, out _);
                }
            }

            return RecipeAcknowledgement.Accepted;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// Nothing is written: a grant is the one thing here deliberately less durable than it could be,
    /// because an S15F5 answered and an S15F7 that never came is a transaction a restart ends.
    /// </remarks>
    public ValueTask<RecipeAcknowledgement> RequestDownloadAsync(
        RecipeDownloadRequest request,
        CancellationToken cancellationToken)
        => GrantAsync(request, null, cancellationToken);

    /// <inheritdoc />
    /// <remarks>
    /// Nothing is written, for the stream 15 grant's reason, and the version is bound to the grant
    /// the way <see cref="RecipeInMemoryStore"/> binds it: only a send naming the same version is
    /// taken under it.
    /// </remarks>
    public ValueTask<RecipeAcknowledgement> RequestDownloadAsync(
        RecipeDownloadRequest request,
        RecipeVersion version,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(version);

        return GrantAsync(request, version, cancellationToken);
    }

    private async ValueTask<RecipeAcknowledgement> GrantAsync(
        RecipeDownloadRequest request,
        RecipeVersion? version,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            // The space last, and leaving out any earlier grant for the same recipe, which this one
            // replaces.
            if (!_namespaces.ContainsKey(request.Namespace)
                || request.Length > MaximumLength
                || _locks.ContainsKey((request.Namespace, request.Id))
                || !Fits(request.Namespace, request.Length, (request.Namespace, request.Id)))
            {
                return RecipeAcknowledgement.Rejected;
            }

            _granted[(request.Namespace, request.Id)] = new Grant(request.Length, version);

            return RecipeAcknowledgement.Accepted;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// The four refusals are the in-memory store's four and they are all made before anything
    /// reaches the disk. The record goes down before the grant is spent and before the index moves,
    /// so an interruption between the write and the acknowledgement leaves a recipe the next open
    /// adopts - the right way round, because the host was not told it arrived and will send it
    /// again, onto the same sequence.
    /// </remarks>
    public ValueTask<RecipeAcknowledgement> SaveAsync(
        string recipeNamespace,
        string recipeId,
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken)
        => TakeAsync(recipeNamespace, recipeId, null, body, cancellationToken);

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// The in-memory store's refusals, and then two writes: the record, then the versions file. The
    /// record goes first for the stream 15 send's reason - an interruption between the two leaves a
    /// recipe the next open adopts, under the version it had before, and the host that was told
    /// nothing sends it again. A versions file that fails to write puts the previous version back
    /// in memory as well, so what this store answers and what the next open reads stay one thing.
    /// </para>
    /// <para>
    /// A stream 15 send of a recipe that had a version writes the versions file too, without it:
    /// a version describes the body it came with.
    /// </para>
    /// </remarks>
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

    private async ValueTask<RecipeAcknowledgement> TakeAsync(
        string recipeNamespace,
        string recipeId,
        RecipeVersion? version,
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (!_granted.TryGetValue((recipeNamespace, recipeId), out var grant)
                || !(grant.Version is null ? version is null : grant.Version.Matches(version)))
            {
                return RecipeAcknowledgement.Rejected;
            }

            // The namespace is checked again and the grant dropped with it; the lock is checked
            // again and the grant kept. Both for the reasons RecipeInMemoryStore.SaveAsync writes
            // out - a lock is temporary where a deleted namespace is not coming back.
            if (!_namespaces.ContainsKey(recipeNamespace))
            {
                _granted.TryRemove((recipeNamespace, recipeId), out _);

                return RecipeAcknowledgement.Rejected;
            }

            if (_locks.ContainsKey((recipeNamespace, recipeId)) || grant.Length != body.Length)
            {
                return RecipeAcknowledgement.Rejected;
            }

            // An overwrite rewrites the recipe's own file and a new recipe takes the next sequence,
            // which is what keeps one recipe to one record: the identifier is inside the record, so
            // there is nothing in the file name to disagree with.
            var sequence = _recipes.TryGetValue((recipeNamespace, recipeId), out var held) ? held.Sequence : _next;

            await WriteRecordAsync(sequence, recipeNamespace, recipeId, body, cancellationToken)
                .ConfigureAwait(false);

            _next = Math.Max(_next, sequence + 1);
            _recipes[(recipeNamespace, recipeId)] = (sequence, (uint)body.Length);
            _granted.TryRemove((recipeNamespace, recipeId), out _);

            var previous = _versions.TryGetValue((recipeNamespace, recipeId), out var heldVersion) ? heldVersion : null;

            // Written only when it changes, so a stream 15 store that never sees a version never
            // writes the file - which is what it did before stream 20's send was served.
            if (version is not null || previous is not null)
            {
                if (version is null)
                {
                    _versions.TryRemove((recipeNamespace, recipeId), out _);
                }
                else
                {
                    _versions[(recipeNamespace, recipeId)] = version.Encoded.ToArray();
                }

                try
                {
                    await WriteVersionsAsync(cancellationToken).ConfigureAwait(false);
                }
                catch (Exception) when (RollbackVersion(recipeNamespace, recipeId, previous))
                {
                    throw;
                }
            }

            // And the time, on every send - each one stores a body. Put back if the file refuses,
            // as the version is, so what this store answers and what the next open reads agree.
            DateTimeOffset? previousTime = _stored.TryGetValue((recipeNamespace, recipeId), out var heldTime) ? heldTime : null;

            _stored[(recipeNamespace, recipeId)] = _timeProvider.GetUtcNow();

            try
            {
                await WriteTimesAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception) when (RollbackTime(recipeNamespace, recipeId, previousTime))
            {
                throw;
            }

            return RecipeAcknowledgement.Accepted;
        }
        finally
        {
            _gate.Release();
        }
    }

    // A download granted and not yet sent, as RecipeInMemoryStore keeps one.
    private readonly record struct Grant(uint Length, RecipeVersion? Version);

    // What a namespace holds and what has been granted into it, in LENGTH's unit - leaving out the
    // grant a new one for the same recipe would replace. The in-memory store's rule, read off the
    // index rather than the records, because the index already carries every body's length.
    private ulong Used(string recipeNamespace, (string Namespace, string Id)? except)
    {
        ulong used = 0;

        foreach (var (key, entry) in _recipes)
        {
            if (string.Equals(key.Namespace, recipeNamespace, StringComparison.Ordinal))
            {
                used += entry.Length;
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

    /// <inheritdoc />
    public async ValueTask<(RecipeAcknowledgement Acknowledgement, ReadOnlyMemory<byte> Body)> LoadAsync(
        string recipeNamespace,
        string recipeId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (!_recipes.TryGetValue((recipeNamespace, recipeId), out var entry))
            {
                return (RecipeAcknowledgement.Rejected, default);
            }

            if (Read(entry.Sequence) is not { } record)
            {
                // The index says it is here and the file says otherwise, so somebody has been in
                // the directory. Refused rather than guessed at, and logged because S15F10's one
                // code cannot say which of the two refusals this is.
                _logger.LogWarning(
                    "The record for {Namespace}/{Id} could not be read, so the upload was refused.",
                    recipeNamespace,
                    recipeId);

                return (RecipeAcknowledgement.Rejected, default);
            }

            return (RecipeAcknowledgement.Accepted, record.Body);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// Accepted with the body only when the recipe is here and
    /// <see cref="RecipeVersion.AreSame"/> says the version it holds is the one named - so a recipe
    /// holding no version answers a zero-length <c>RCPVER</c>. A lock is not checked: an upload is
    /// a read.
    /// </para>
    /// <para>
    /// The version is compared before the record is read, because it is held in memory beside the
    /// index and a mismatch needs nothing off the disk. A record that cannot be read is refused and
    /// logged, as <see cref="LoadAsync(string, string, CancellationToken)"/> does.
    /// </para>
    /// </remarks>
    public async ValueTask<(RecipeAcknowledgement Acknowledgement, ReadOnlyMemory<byte> Body)> LoadAsync(
        string recipeNamespace,
        string recipeId,
        RecipeVersion version,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);
        ArgumentNullException.ThrowIfNull(version);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (!_recipes.TryGetValue((recipeNamespace, recipeId), out var entry))
            {
                return (RecipeAcknowledgement.Rejected, default);
            }

            // Wrapped rather than decoded: the comparison is bytes, and AreSame reads an empty
            // item off its header when the count is not known.
            var held = _versions.TryGetValue((recipeNamespace, recipeId), out var bytes)
                ? RecipeVersion.FromEncoded(bytes)
                : null;

            if (!RecipeVersion.AreSame(held, version))
            {
                return (RecipeAcknowledgement.Rejected, default);
            }

            if (Read(entry.Sequence) is not { } record)
            {
                _logger.LogWarning(
                    "The record for {Namespace}/{Id} could not be read, so the versioned upload was refused.",
                    recipeNamespace,
                    recipeId);

                return (RecipeAcknowledgement.Rejected, default);
            }

            return (RecipeAcknowledgement.Accepted, record.Body);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public async ValueTask<RecipeAcknowledgement> DeleteAsync(
        string recipeNamespace,
        string recipeId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (_locks.ContainsKey((recipeNamespace, recipeId)))
            {
                return RecipeAcknowledgement.Rejected;
            }

            _granted.TryRemove((recipeNamespace, recipeId), out _);

            if (!_recipes.TryRemove((recipeNamespace, recipeId), out var entry))
            {
                return RecipeAcknowledgement.Rejected;
            }

            _records.Delete(entry.Sequence);

            if (MoveAttributes(recipeNamespace, recipeId, null, null))
            {
                await WriteMovedAsync(cancellationToken).ConfigureAwait(false);
            }

            // A recipe that was selected and is now gone leaves nothing selected, where a rename
            // moves the selection with it: the in-memory store's two rules. The small file has to
            // agree with the index, or a restart would report a selection that is not there.
            if (IsSelected(recipeNamespace, recipeId))
            {
                _selected = null;
                await WriteSelectedAsync(cancellationToken).ConfigureAwait(false);
            }

            return RecipeAcknowledgement.Accepted;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public async ValueTask<RecipeAcknowledgement> SelectAsync(
        string recipeNamespace,
        string recipeId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (!_recipes.ContainsKey((recipeNamespace, recipeId)))
            {
                return RecipeAcknowledgement.Rejected;
            }

            _selected = new Selection(recipeNamespace, recipeId);
            await WriteSelectedAsync(cancellationToken).ConfigureAwait(false);

            return RecipeAcknowledgement.Accepted;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public async ValueTask<RecipeAcknowledgement> AbortAsync(
        string recipeNamespace,
        string recipeId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            // Nothing to write: the grant was never on the disk, so forgetting it is not either.
            return _granted.TryRemove((recipeNamespace, recipeId), out _)
                ? RecipeAcknowledgement.Accepted
                : RecipeAcknowledgement.Rejected;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// One atomic rewrite of the recipe's own file, because the identifier is inside the record and
    /// not in the file name. A rename that moved a file would be two operations with a window
    /// between them, and an interruption in that window would leave the fab with two recipes where
    /// the host asked for one.
    /// </remarks>
    public ValueTask<RecipeAcknowledgement> RenameAsync(
        string recipeNamespace,
        string recipeId,
        string newRecipeId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);
        ArgumentNullException.ThrowIfNull(newRecipeId);

        // A move that stays where it is, as in the in-memory store: one method, so the rename and
        // the move cannot come to disagree about what travels with a recipe.
        return MoveCoreAsync(recipeNamespace, recipeId, recipeNamespace, newRecipeId, cancellationToken);
    }

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// <strong>The rename's one atomic rewrite, with the namespace rewritten as well</strong> - which
    /// costs nothing, because the namespace is inside the record beside the identifier and the file
    /// name is a sequence number. So a move across namespaces is exactly as atomic as a rename
    /// within one, and this store answers both from one method. Identity inside the record is what
    /// made this row free; a store that named its files after recipes would have had to move one.
    /// </para>
    /// <para>
    /// Rejected changes nothing, because every question is asked before anything moves. And a
    /// record write the disk refuses puts back what had been moved in memory before it throws, so
    /// the store never files under the new name what the disk still holds under the old - the
    /// host gets no reply and asks again. Once the record is written the index follows it at once,
    /// before the owner, version and selection files are written, so a refusal there leaves the
    /// recipe where its record says it is.
    /// </para>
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

        return MoveCoreAsync(sourceNamespace, sourceId, destinationNamespace, destinationId, cancellationToken);
    }

    private async ValueTask<RecipeAcknowledgement> MoveCoreAsync(
        string fromSpace,
        string fromId,
        string toSpace,
        string toId,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            // Every refusal before any change: a lock, a destination namespace S15F15 never created
            // - for a rename the source's own, which exists because the recipe does - a taken name,
            // which includes the one the recipe already has, and the space of another namespace
            // the body would be added to.
            if (toId.Length == 0
                || !_recipes.TryGetValue((fromSpace, fromId), out var entry)
                || _locks.ContainsKey((fromSpace, fromId))
                || !_namespaces.ContainsKey(toSpace)
                || _recipes.ContainsKey((toSpace, toId))
                || (!string.Equals(fromSpace, toSpace, StringComparison.Ordinal)
                    && !Fits(toSpace, entry.Length, except: null)))
            {
                return RecipeAcknowledgement.Rejected;
            }

            if (Read(entry.Sequence) is not { } record)
            {
                return RecipeAcknowledgement.Rejected;
            }

            // Before the write and not after, because WriteRecordAsync reads the index to decide
            // what goes in the record: moving them afterwards would write the new name with the old
            // name's attributes still filed under it, and a restart would read none.
            var moved = MoveAttributes(fromSpace, fromId, toSpace, toId);

            try
            {
                await WriteRecordAsync(entry.Sequence, toSpace, toId, record.Body, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch
            {
                // The write is the commit and it did not happen, so the record on the disk still
                // has the old name and the index goes back to it. Without this a refused write left
                // the attributes, the owner, the version and the flag filed under a recipe that did
                // not exist, and the one that did answered S15F27 with nothing until a restart.
                MoveAttributes(toSpace, toId, fromSpace, fromId);
                throw;
            }

            // Committed. The whole entry moves - neither a rename nor a move touches the body, so
            // the length it recorded is still the length - and it moves NOW, before the side files:
            // written after them, a refused side file left the index at the old name while the
            // record on the disk had the new one, and a restart disagreed with the running store.
            _recipes[(toSpace, toId)] = entry;
            _recipes.TryRemove((fromSpace, fromId), out _);
            _granted.TryRemove((fromSpace, fromId), out _);

            var selected = IsSelected(fromSpace, fromId);

            if (selected)
            {
                _selected = new Selection(toSpace, toId);
            }

            if (moved)
            {
                await WriteMovedAsync(cancellationToken).ConfigureAwait(false);
            }

            if (selected)
            {
                await WriteSelectedAsync(cancellationToken).ConfigureAwait(false);
            }

            return RecipeAcknowledgement.Accepted;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public async ValueTask<RecipeAcknowledgement> CopyAsync(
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

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            // A locked source is copied happily, as the in-memory store's is: a lock stops a recipe
            // being changed, and reading one is what S15F9 does to a locked recipe too.
            if (destinationId.Length == 0
                || !_recipes.TryGetValue((sourceNamespace, sourceId), out var entry)
                || !_namespaces.ContainsKey(destinationNamespace)
                || _recipes.ContainsKey((destinationNamespace, destinationId))
                || !Fits(destinationNamespace, entry.Length, except: null))
            {
                return RecipeAcknowledgement.Rejected;
            }

            if (Read(entry.Sequence) is not { } record)
            {
                return RecipeAcknowledgement.Rejected;
            }

            var copy = _next;

            var copied = CopyAttributes(sourceNamespace, sourceId, destinationNamespace, destinationId);

            await WriteRecordAsync(copy, destinationNamespace, destinationId, record.Body, cancellationToken)
                .ConfigureAwait(false);

            if (copied)
            {
                await WriteMovedAsync(cancellationToken).ConfigureAwait(false);
            }

            _next = copy + 1;
            _recipes[(destinationNamespace, destinationId)] = (copy, entry.Length);

            return RecipeAcknowledgement.Accepted;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public ValueTask<(RecipeAcknowledgement Acknowledgement, RecipeLockToken? Token)> LockAsync(
        string recipeNamespace,
        string recipeId,
        CancellationToken cancellationToken)
        => LockCoreAsync(recipeNamespace, recipeId, owner: null, cancellationToken);

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// Durable with the lock, for the lock's reason: a host told the machine who took it. Written
    /// to <see cref="LockOwnersFile"/> <em>before</em> the lock goes into <see cref="LocksFile"/>,
    /// so an interruption between the two leaves an owner with no lock - dropped on the next open -
    /// and never a lock that has lost the owner it was taken with.
    /// </para>
    /// <para>
    /// A write that fails takes the lock back out of memory as well, so the store never holds a
    /// lock the disk does not and the host, which gets no reply, asks again.
    /// </para>
    /// </remarks>
    public ValueTask<(RecipeAcknowledgement Acknowledgement, RecipeLockToken? Token)> LockAsync(
        string recipeNamespace,
        string recipeId,
        SecsItem owner,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(owner);

        return LockCoreAsync(recipeNamespace, recipeId, owner.ToByteArray(), cancellationToken);
    }

    /// <inheritdoc />
    /// <remarks>
    /// No gate, like the other questions that only read. The owner is decoded fresh out of what
    /// was written down and is the caller's to dispose - <see cref="GetAttributeAsync"/>'s rule,
    /// and the one difference from the in-memory store, which hands out its own.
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
                ? new RecipeLockStatus
                {
                    IsLocked = true,
                    Owner = held.Owner is { } owner ? SecsItem.Decode(owner) : null,
                    Token = held.Token,
                }
                : new RecipeLockStatus { IsLocked = false });
    }

    private async ValueTask<(RecipeAcknowledgement Acknowledgement, RecipeLockToken? Token)> LockCoreAsync(
        string recipeNamespace,
        string recipeId,
        byte[]? owner,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (!_recipes.ContainsKey((recipeNamespace, recipeId))
                || _locks.ContainsKey((recipeNamespace, recipeId)))
            {
                return (RecipeAcknowledgement.Rejected, null);
            }

            // Text and counted, as the in-memory store's is - and the recipe is in it, which that
            // store does not need. The counter starts again with the process where the locks do
            // not, so after a restart a plain number would mint a token a recipe locked before the
            // restart is already holding, and whichever host owned the other one could release this
            // lock. The pair cannot repeat while the recipe is locked.
            var token = RecipeLockToken.FromText(
                "LOCK-"
                    + recipeId
                    + "-"
                    + Interlocked.Increment(ref _minted).ToString(CultureInfo.InvariantCulture));

            _locks[(recipeNamespace, recipeId)] = new HeldLock(token, owner);

            try
            {
                // An anonymous lock writes the owners too while an entry nothing adopted may be in
                // that file, because this token may be the one it names: see _lockOwnersStale.
                if (owner is not null || _lockOwnersStale)
                {
                    await WriteLockOwnersAsync(cancellationToken).ConfigureAwait(false);
                }

                await WriteLocksAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception) when (RollbackLock(recipeNamespace, recipeId))
            {
                throw;
            }

            return (RecipeAcknowledgement.Accepted, token);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// A token restored from the disk is the bytes that went out, so it releases the lock it was
    /// taken with and <see cref="RecipeLockToken.Matches"/> is the whole comparison across a restart
    /// as well as within one. Its <see cref="RecipeLockToken.Format"/> and
    /// <see cref="RecipeLockToken.Count"/> come back null, which is what
    /// <see cref="RecipeLockToken.FromEncoded"/> says they are and costs nothing: nothing in this
    /// package looks inside a token.
    /// </remarks>
    public async ValueTask<RecipeAcknowledgement> UnlockAsync(
        string recipeNamespace,
        string recipeId,
        RecipeLockToken token,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);
        ArgumentNullException.ThrowIfNull(token);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (!_locks.TryGetValue((recipeNamespace, recipeId), out var held) || !held.Token.Matches(token))
            {
                return RecipeAcknowledgement.Rejected;
            }

            _locks.TryRemove((recipeNamespace, recipeId), out _);
            await WriteLocksAsync(cancellationToken).ConfigureAwait(false);

            // After the lock, so an interruption between the two leaves an owner whose token no
            // lock holds - which the next open drops - and never a lock that lost its owner. Stale
            // until it is written, so a failure here makes the next lock clear it first.
            if (held.Owner is not null)
            {
                _lockOwnersStale = true;
                await WriteLockOwnersAsync(cancellationToken).ConfigureAwait(false);
            }

            return RecipeAcknowledgement.Accepted;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// The version is the one S20F11 sent or <see cref="SetVersionAsync"/> set, read back off the
    /// disk after a restart - see <see cref="VersionsFile"/>. Nothing in stream 15 sets one, so a
    /// recipe that only ever came by S15F7 has none and goes out with a zero-length item.
    /// </remarks>
    public ValueTask<(string RecipeId, RecipeVersion? Version)?> CurrentAsync(
        string recipeNamespace,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        cancellationToken.ThrowIfCancellationRequested();

        // Per namespace, because S15F35 carries one RCPSPEC and asks about it.
        if (_selected is not { } selected
            || !string.Equals(selected.Namespace, recipeNamespace, StringComparison.Ordinal))
        {
            return ValueTask.FromResult<(string, RecipeVersion?)?>(null);
        }

        return ValueTask.FromResult<(string, RecipeVersion?)?>(
            (selected.Id, VersionOf(selected.Namespace, selected.Id)));
    }

    // ---------------------------------------------------------------- the files

    private static string Text(byte[] entry) => DurableRecordDirectory.Text(entry);

    /// <summary>Whether a recipe is the selected one, which the delete, the rename and the move ask.</summary>
    private bool IsSelected(string recipeNamespace, string recipeId)
        => _selected is { } selected
            && string.Equals(selected.Namespace, recipeNamespace, StringComparison.Ordinal)
            && string.Equals(selected.Id, recipeId, StringComparison.Ordinal);

    private ValueTask WriteNamespacesAsync(CancellationToken cancellationToken)
        => _records.WriteEntriesAsync(
            NamespacesFile,
            [.. _namespaces.Keys
                .OrderBy(name => name, StringComparer.Ordinal)
                .Select(name => (ReadOnlyMemory<byte>)DurableRecordDirectory.Bytes(name))],
            cancellationToken);

    private ValueTask WriteSelectedAsync(CancellationToken cancellationToken)
        => _records.WriteEntriesAsync(
            SelectedFile,
            _selected is { } selected
                ? [DurableRecordDirectory.Bytes(selected.Namespace), DurableRecordDirectory.Bytes(selected.Id)]
                : [],
            cancellationToken);

    private ValueTask WriteLocksAsync(CancellationToken cancellationToken)
    {
        List<ReadOnlyMemory<byte>> flat = [];

        foreach (var ((space, id), held) in _locks.OrderBy(pair => pair.Key.Id, StringComparer.Ordinal))
        {
            flat.Add(DurableRecordDirectory.Bytes(space));
            flat.Add(DurableRecordDirectory.Bytes(id));

            // The encoded item and not its text, which is what makes a restored lock the same lock:
            // RCPLOCKID is carried opaquely on the wire, so it is carried opaquely to the disk, and
            // a store that wrote the text would have chosen a format for a name the reference never
            // defines - exactly what this package refuses to do with RCPOWNER.
            flat.Add(held.Token.Encoded);
        }

        return _records.WriteEntriesAsync(LocksFile, flat, cancellationToken);
    }

    private async ValueTask WriteLockOwnersAsync(CancellationToken cancellationToken)
    {
        List<ReadOnlyMemory<byte>> flat = [];

        foreach (var ((space, id), held) in _locks.OrderBy(pair => pair.Key.Id, StringComparer.Ordinal))
        {
            if (held.Owner is not { } owner)
            {
                continue;
            }

            flat.Add(DurableRecordDirectory.Bytes(space));
            flat.Add(DurableRecordDirectory.Bytes(id));
            flat.Add(held.Token.Encoded);
            flat.Add(owner);
        }

        await _records.WriteEntriesAsync(LockOwnersFile, flat, cancellationToken).ConfigureAwait(false);

        // The file now holds exactly the locks' owners, so nothing in it can attach elsewhere.
        _lockOwnersStale = false;
    }

    // Takes a lock back out when writing it down failed, as RollbackOwner does for an owner.
    // Returns false so the exception filter rethrows.
    private bool RollbackLock(string recipeNamespace, string recipeId)
    {
        // Its owner may already be on the disk, written before the lock that failed.
        if (_locks.TryRemove((recipeNamespace, recipeId), out var held) && held.Owner is not null)
        {
            _lockOwnersStale = true;
        }

        return false;
    }

    private ValueTask WriteOwnersAsync(CancellationToken cancellationToken)
    {
        List<ReadOnlyMemory<byte>> flat = [];

        foreach (var ((space, id), owner) in _owners.OrderBy(pair => pair.Key.Id, StringComparer.Ordinal))
        {
            flat.Add(DurableRecordDirectory.Bytes(space));
            flat.Add(DurableRecordDirectory.Bytes(id));

            // The encoded item and not its text, which is the whole reason the row could be
            // served: RCPOWNER is undefined and its rival RCPOWCODE is a BOOLEAN, so a store that
            // wrote the text would have chosen one of the two readings. A host that set a boolean
            // reads a boolean back.
            flat.Add(owner);
        }

        return _records.WriteEntriesAsync(OwnersFile, flat, cancellationToken);
    }

    // All FOUR side files at once, because the movers below carry an owner, a version, a time and
    // an auto-select flag behind one answer: a caller that wrote whichever one it happened to
    // remember would leave the others claiming a name that is gone. Four tiny files, written on
    // the paths that move a recipe.
    private async ValueTask WriteMovedAsync(CancellationToken cancellationToken)
    {
        await WriteOwnersAsync(cancellationToken).ConfigureAwait(false);
        await WriteVersionsAsync(cancellationToken).ConfigureAwait(false);
        await WriteTimesAsync(cancellationToken).ConfigureAwait(false);
        await WriteAutoSelectAsync(cancellationToken).ConfigureAwait(false);
    }

    private ValueTask WriteTimesAsync(CancellationToken cancellationToken)
    {
        List<ReadOnlyMemory<byte>> flat = [];

        foreach (var ((space, id), storedAt) in _stored.OrderBy(pair => pair.Key.Id, StringComparer.Ordinal))
        {
            var ticks = new byte[sizeof(long)];

            BinaryPrimitives.WriteInt64BigEndian(ticks, storedAt.UtcTicks);

            flat.Add(DurableRecordDirectory.Bytes(space));
            flat.Add(DurableRecordDirectory.Bytes(id));
            flat.Add(ticks);
        }

        return _records.WriteEntriesAsync(TimesFile, flat, cancellationToken);
    }

    private ValueTask WriteAutoSelectAsync(CancellationToken cancellationToken)
    {
        List<ReadOnlyMemory<byte>> flat = [];

        foreach (var (space, id) in _automatic.Keys.OrderBy(key => key.Id, StringComparer.Ordinal))
        {
            flat.Add(DurableRecordDirectory.Bytes(space));
            flat.Add(DurableRecordDirectory.Bytes(id));
        }

        return _records.WriteEntriesAsync(AutoSelectFile, flat, cancellationToken);
    }

    private ValueTask WriteVersionsAsync(CancellationToken cancellationToken)
    {
        List<ReadOnlyMemory<byte>> flat = [];

        foreach (var ((space, id), version) in _versions.OrderBy(pair => pair.Key.Id, StringComparer.Ordinal))
        {
            flat.Add(DurableRecordDirectory.Bytes(space));
            flat.Add(DurableRecordDirectory.Bytes(id));
            flat.Add(version);
        }

        return _records.WriteEntriesAsync(VersionsFile, flat, cancellationToken);
    }

    /// <summary>Writes one recipe's record: the namespace and the identifier, then the body.</summary>
    /// <remarks>
    /// Two fields and a tail, which is the whole of this store's framing - the rest of what a
    /// record is belongs to <c>DurableRecordDirectory</c>, shared with the three other transfer
    /// stores because it is a mechanism and not a rule.
    /// </remarks>
    private ValueTask WriteRecordAsync(
        long sequence,
        string recipeNamespace,
        string recipeId,
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken)
    {
        // The attributes come out of the index rather than off the caller, so every path that
        // rewrites a record keeps them without having to remember to - an overwrite at S15F7, a
        // rename, a move, a copy and the attribute set itself. Move or copy the index first; the
        // write reads it.
        List<ReadOnlyMemory<byte>> fields =
        [
            DurableRecordDirectory.Bytes(recipeNamespace),
            DurableRecordDirectory.Bytes(recipeId),
        ];

        foreach (var key in _attributes.Keys)
        {
            if (string.Equals(key.Namespace, recipeNamespace, StringComparison.Ordinal)
                && string.Equals(key.Id, recipeId, StringComparison.Ordinal)
                && _attributes.TryGetValue(key, out var value))
            {
                fields.Add(DurableRecordDirectory.Bytes(key.Attribute));
                fields.Add(value);
            }
        }

        return _records.WriteRecordAsync(sequence, fields, body, cancellationToken);
    }

    /// <inheritdoc/>
    public async ValueTask<RecipeAcknowledgement> SetAttributeAsync(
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
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (!_recipes.TryGetValue((recipeNamespace, recipeId), out var entry)
                || _locks.ContainsKey((recipeNamespace, recipeId)))
            {
                return RecipeAcknowledgement.Rejected;
            }

            var previous = _attributes.TryGetValue((recipeNamespace, recipeId, attributeName), out var held)
                ? held
                : null;

            _attributes[(recipeNamespace, recipeId, attributeName)] = value.ToByteArray();

            try
            {
                // One atomic rewrite of the recipe's own record, which is what this store does for
                // a rename as well: the attribute is inside the record, so there is no second file
                // to get out of step with it and no window where one is written and the other not.
                var body = Read(entry.Sequence)?.Body ?? ReadOnlyMemory<byte>.Empty;

                await WriteRecordAsync(entry.Sequence, recipeNamespace, recipeId, body, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (Exception) when (Rollback(recipeNamespace, recipeId, attributeName, previous))
            {
                throw;
            }

            return RecipeAcknowledgement.Accepted;
        }
        finally
        {
            _gate.Release();
        }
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

        // Decoded fresh, so two hosts asking at once never share one item - the reason this store
        // keeps the bytes where the in-memory one keeps the caller's own SecsItem. RecipeCodec
        // copies the value into the reply and disposes nothing it was handed, so the item made here
        // is read once and dropped: a rented buffer the pool replaces, which is the cheaper of the
        // two readings because decoding unpooled would put a large enough attribute on the Large
        // Object Heap.
        return ValueTask.FromResult(
            _attributes.TryGetValue((recipeNamespace, recipeId, attributeName), out var value)
                ? SecsItem.Decode(value)
                : null);
    }

    /// <summary>Gets who owns a recipe, or <see langword="null"/> when nobody has said.</summary>
    /// <param name="recipeNamespace">Which namespace.</param>
    /// <param name="recipeId">Which recipe.</param>
    /// <returns>The item a host set at S15F49, decoded fresh, or <see langword="null"/>.</returns>
    /// <exception cref="ArgumentNullException">Either argument is <see langword="null"/>.</exception>
    /// <remarks>
    /// The read-back no row in the reference has, and the caller's item to dispose - decoded out
    /// of what was written down, so two callers never share one, which is
    /// <see cref="GetAttributeAsync"/>'s rule and the one difference from the in-memory store.
    /// </remarks>
    public SecsItem? Owner(string recipeNamespace, string recipeId)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);

        return _owners.TryGetValue((recipeNamespace, recipeId), out var owner) ? SecsItem.Decode(owner) : null;
    }

    /// <summary>Sets a recipe's version - the application's door beside S20F11's, and a durable one.</summary>
    /// <param name="recipeNamespace">Which namespace.</param>
    /// <param name="recipeId">Which recipe.</param>
    /// <param name="version">The version - <c>RCPVER</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the recipe was there to carry it.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <see langword="null"/>.</exception>
    /// <exception cref="IOException">The write failed.</exception>
    /// <remarks>
    /// <para>
    /// S15F4 and S15F36 both carry <c>RCPVER</c> and no row of stream 15 sets one, so this is the
    /// half of the capability the standard leaves to the machine - <c>ItemStore.Add</c>'s position
    /// in stream 21. A host sets one with S20F11, through
    /// <see cref="SaveAsync(string, string, RecipeVersion, ReadOnlyMemory{byte}, CancellationToken)"/>,
    /// and both doors write the same file.
    /// </para>
    /// <para>
    /// <strong>Written to the disk, unlike a namespace attribute</strong>, because a version tracks
    /// a body a host sent rather than describing this machine: an application cannot put it back at
    /// start-up the way it puts its configuration back. See <see cref="VersionsFile"/>.
    /// </para>
    /// </remarks>
    public async ValueTask<bool> SetVersionAsync(
        string recipeNamespace,
        string recipeId,
        RecipeVersion version,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);
        ArgumentNullException.ThrowIfNull(version);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (!_recipes.ContainsKey((recipeNamespace, recipeId)))
            {
                return false;
            }

            var previous = _versions.TryGetValue((recipeNamespace, recipeId), out var held) ? held : null;

            _versions[(recipeNamespace, recipeId)] = version.Encoded.ToArray();

            try
            {
                await WriteVersionsAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception) when (RollbackVersion(recipeNamespace, recipeId, previous))
            {
                throw;
            }

            return true;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Gets whether a recipe is flagged for automatic selection.</summary>
    /// <param name="recipeNamespace">Which namespace.</param>
    /// <param name="recipeId">Which recipe.</param>
    /// <returns>Whether a host set the flag at S15F41.</returns>
    /// <exception cref="ArgumentNullException">Either argument is <see langword="null"/>.</exception>
    /// <remarks>
    /// The read-back the stream does not have, and the only reader there is: nothing in this
    /// package acts on the flag, because E5 never says what acting on it would be.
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

        // No gate and no disk: the index knows, which is the whole reason this store keeps one.
        return ValueTask.FromResult(_recipes.ContainsKey((recipeNamespace, recipeId)));
    }

    /// <inheritdoc/>
    public async ValueTask<RecipeAcknowledgement> SetAutoSelectAsync(
        string recipeNamespace,
        string recipeId,
        bool automatic,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (!_recipes.ContainsKey((recipeNamespace, recipeId))
                || _locks.ContainsKey((recipeNamespace, recipeId)))
            {
                return RecipeAcknowledgement.Rejected;
            }

            var previous = _automatic.ContainsKey((recipeNamespace, recipeId));

            if (automatic)
            {
                _automatic[(recipeNamespace, recipeId)] = true;
            }
            else
            {
                _automatic.TryRemove((recipeNamespace, recipeId), out _);
            }

            try
            {
                await WriteAutoSelectAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception) when (RollbackAutoSelect(recipeNamespace, recipeId, previous))
            {
                throw;
            }

            return RecipeAcknowledgement.Accepted;
        }
        finally
        {
            _gate.Release();
        }
    }

    // Puts the flag back when the write failed, as RollbackOwner does for an owner.
    private bool RollbackAutoSelect(string recipeNamespace, string recipeId, bool previous)
    {
        if (previous)
        {
            _automatic[(recipeNamespace, recipeId)] = true;
        }
        else
        {
            _automatic.TryRemove((recipeNamespace, recipeId), out _);
        }

        return false;
    }

    /// <summary>Gets a recipe's version, or <see langword="null"/> when nobody has set one.</summary>
    /// <param name="recipeNamespace">Which namespace.</param>
    /// <param name="recipeId">Which recipe.</param>
    /// <returns>It, or <see langword="null"/>.</returns>
    /// <exception cref="ArgumentNullException">Either argument is <see langword="null"/>.</exception>
    public RecipeVersion? Version(string recipeNamespace, string recipeId)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);

        return VersionOf(recipeNamespace, recipeId);
    }

    // Rebuilt from the bytes that were written down, which is what makes a restored version the
    // same version: RCPVER is carried untouched on the wire, so it is carried untouched to the
    // disk.
    //
    // Through the ITEM rather than through FromEncoded, which takes the format and the count as
    // optional and keeps neither in this store's file. A version rebuilt without them is the same
    // bytes and the same wire, so no host could tell - but RecipeVersion.Format, Count and
    // ToString all answer "unknown", and ToString is what an operator reads in a log. Decoding is
    // what a version is small enough for; the lock token next door keeps FromEncoded because
    // nothing ever prints a lock.
    private RecipeVersion? VersionOf(string recipeNamespace, string recipeId)
    {
        if (!_versions.TryGetValue((recipeNamespace, recipeId), out var version))
        {
            return null;
        }

        using var item = SecsItem.Decode(version);

        return RecipeVersion.From(item);
    }

    // Puts a time back when the write failed, as RollbackVersion does for a version.
    private bool RollbackTime(string recipeNamespace, string recipeId, DateTimeOffset? previous)
    {
        if (previous is { } held)
        {
            _stored[(recipeNamespace, recipeId)] = held;
        }
        else
        {
            _stored.TryRemove((recipeNamespace, recipeId), out _);
        }

        return false;
    }

    // Puts a version back when the write failed, as RollbackOwner does for an owner.
    private bool RollbackVersion(string recipeNamespace, string recipeId, byte[]? previous)
    {
        if (previous is null)
        {
            _versions.TryRemove((recipeNamespace, recipeId), out _);
        }
        else
        {
            _versions[(recipeNamespace, recipeId)] = previous;
        }

        return false;
    }

    /// <summary>Sets an attribute of a namespace - the only door there is, and not a durable one.</summary>
    /// <param name="recipeNamespace">Which namespace. Created if it is not there, and the list is not written.</param>
    /// <param name="attributeName">Which attribute - <c>RCPATTRNAME</c>.</param>
    /// <param name="value">The value - <c>RCPATTRVAL</c>. The store's from here on.</param>
    /// <exception cref="ArgumentNullException">Any argument is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// S15F51 asks for a namespace attribute and no row in the reference sets one, so this is the
    /// only way a store can answer with anything - <c>ItemStore.Add</c>'s position in stream 21.
    /// </para>
    /// <para>
    /// <strong>Nothing here is written to the disk, and that is the one place this store answers a
    /// host differently after a restart.</strong> What a host told the machine comes back; a
    /// namespace attribute is not that - it is the application's own wiring, like the directory
    /// this store is pointed at, and the service program store leaves its <c>Run</c> delegate out
    /// for the identical reason. An application sets these on every start, as it sets everything
    /// else it configures.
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

    /// <inheritdoc/>
    public async ValueTask<RecipeAcknowledgement> SetOwnerAsync(
        string recipeNamespace,
        string recipeId,
        SecsItem owner,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);
        ArgumentNullException.ThrowIfNull(owner);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (!_recipes.ContainsKey((recipeNamespace, recipeId))
                || _locks.ContainsKey((recipeNamespace, recipeId)))
            {
                return RecipeAcknowledgement.Rejected;
            }

            var previous = _owners.TryGetValue((recipeNamespace, recipeId), out var held) ? held : null;

            _owners[(recipeNamespace, recipeId)] = owner.ToByteArray();

            try
            {
                await WriteOwnersAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception) when (RollbackOwner(recipeNamespace, recipeId, previous))
            {
                throw;
            }

            return RecipeAcknowledgement.Accepted;
        }
        finally
        {
            _gate.Release();
        }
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

        // No gate, like the other questions that only read - and no decode either, because
        // nothing here came off a disk. These are the application's items and it keeps them.
        return ValueTask.FromResult(
            _namespaceAttributes.TryGetValue((recipeNamespace, attributeName), out var value) ? value : null);
    }

    // Puts an owner back when the write failed, for the reason Rollback does it for an attribute:
    // the index must never claim something the disk does not hold.
    private bool RollbackOwner(string recipeNamespace, string recipeId, byte[]? previous)
    {
        if (previous is null)
        {
            _owners.TryRemove((recipeNamespace, recipeId), out _);
        }
        else
        {
            _owners[(recipeNamespace, recipeId)] = previous;
        }

        return false;
    }

    // Puts an attribute back when the write failed, so the index never claims something the disk
    // does not have. Returns false so the filter does not swallow the exception.
    private bool Rollback(string recipeNamespace, string recipeId, string attributeName, byte[]? previous)
    {
        if (previous is null)
        {
            _attributes.TryRemove((recipeNamespace, recipeId, attributeName), out _);
        }
        else
        {
            _attributes[(recipeNamespace, recipeId, attributeName)] = previous;
        }

        return false;
    }

    // Both movers return whether anything in a SIDE FILE moved - the owner, the version, or
    // both - and the caller then writes both files through WriteMovedAsync. The attributes need no
    // such answer because they are inside the record the caller is about to rewrite; an owner and
    // a version are not, so they have to be kept in step by hand - the one cost of keeping the
    // record's field count even.
    private bool MoveAttributes(string fromSpace, string fromId, string? toSpace, string? toId)
    {
        foreach (var key in _attributes.Keys)
        {
            if (!string.Equals(key.Namespace, fromSpace, StringComparison.Ordinal)
                || !string.Equals(key.Id, fromId, StringComparison.Ordinal)
                || !_attributes.TryRemove(key, out var value))
            {
                continue;
            }

            if (toSpace is not null && toId is not null)
            {
                _attributes[(toSpace, toId, key.Attribute)] = value;
            }
        }

        var moved = false;

        if (_owners.TryRemove((fromSpace, fromId), out var owner))
        {
            moved = true;

            if (toSpace is not null && toId is not null)
            {
                _owners[(toSpace, toId)] = owner;
            }
        }

        if (_versions.TryRemove((fromSpace, fromId), out var version))
        {
            moved = true;

            if (toSpace is not null && toId is not null)
            {
                _versions[(toSpace, toId)] = version;
            }
        }

        if (_stored.TryRemove((fromSpace, fromId), out var storedAt))
        {
            moved = true;

            if (toSpace is not null && toId is not null)
            {
                _stored[(toSpace, toId)] = storedAt;
            }
        }

        if (_automatic.TryRemove((fromSpace, fromId), out _))
        {
            moved = true;

            if (toSpace is not null && toId is not null)
            {
                _automatic[(toSpace, toId)] = true;
            }
        }

        return moved;
    }

    private bool CopyAttributes(string fromSpace, string fromId, string toSpace, string toId)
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

        var copied = false;

        if (_owners.TryGetValue((fromSpace, fromId), out var owner))
        {
            _owners[(toSpace, toId)] = owner;
            copied = true;
        }

        if (_versions.TryGetValue((fromSpace, fromId), out var version))
        {
            _versions[(toSpace, toId)] = version;
            copied = true;
        }

        // The time goes with the version, as it does in the in-memory store: the pair describes
        // one stored body, and the copy is that body.
        if (_stored.TryGetValue((fromSpace, fromId), out var storedAt))
        {
            _stored[(toSpace, toId)] = storedAt;
            copied = true;
        }

        // A copy does NOT inherit the flag, as it does not in the in-memory store: a version
        // describes the bytes the copy has, where auto-select says which recipe this machine
        // reaches for, and two recipes both claiming it is a state no host asked for. The removal
        // is why this still reports true - the file has to be written either way.
        if (_automatic.TryRemove((toSpace, toId), out _))
        {
            copied = true;
        }

        return copied;
    }

    /// <summary>Reads one recipe's record.</summary>
    /// <remarks>
    /// Null for a record this version cannot read, for one a tool truncated and for one that will
    /// not open - three different disks that mean one thing to a store, and never "delete it".
    /// </remarks>
    private (string Namespace, string Id, ReadOnlyMemory<byte> Body)? Read(long sequence)
        => Read(_records.PathFor(sequence));

    private (string Namespace, string Id, ReadOnlyMemory<byte> Body)? Read(string path)
        => ReadFull(path) is { } record ? (record.Namespace, record.Id, record.Body) : null;

    /// <summary>Reads one recipe's record, attributes and all.</summary>
    /// <remarks>
    /// Two fields and then a name-and-value pair per attribute, so an <strong>even</strong> count
    /// of at least two is a record this version can read. A record written before attributes
    /// existed has exactly two and comes back with none, which is why the count is a floor and a
    /// parity rather than a number: a store pointed at a directory an earlier version wrote finds
    /// its recipes rather than finding nothing.
    /// </remarks>
    private (string Namespace, string Id, ReadOnlyMemory<byte> Body, IReadOnlyList<(string Name, byte[] Value)> Attributes)? ReadFull(string path)
    {
        if (_records.TryReadRecord(path) is not { Tail: { } body } record
            || record.Fields.Count < 2
            || record.Fields.Count % 2 != 0)
        {
            return null;
        }

        List<(string Name, byte[] Value)> attributes = [];

        for (var i = 2; i + 1 < record.Fields.Count; i += 2)
        {
            attributes.Add((Text(record.Fields[i]), record.Fields[i + 1]));
        }

        return (Text(record.Fields[0]), Text(record.Fields[1]), body, attributes);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Reads the one file it needs under the gate, as <see cref="LoadAsync(string, string, CancellationToken)"/> does, then asks
    /// <see cref="Validator"/> outside it. A record the index lists and the disk will not give back
    /// is no verdict and is logged, because S15F44 has no code that says which refusal it was.
    /// The attributes are decoded fresh, as <see cref="ListRecipesAsync"/> decodes them.
    /// </remarks>
    public async ValueTask<RecipeValidation?> ValidateAsync(
        string recipeNamespace,
        string recipeId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);
        ArgumentNullException.ThrowIfNull(recipeId);

        if (Validator is not { } validator)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return null;
        }

        RecipeValidationContext context;

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (!_recipes.TryGetValue((recipeNamespace, recipeId), out var entry))
            {
                return null;
            }

            if (Read(entry.Sequence) is not { } record)
            {
                _logger.LogWarning(
                    "The record for {Namespace}/{Id} could not be read, so it was not validated.",
                    recipeNamespace,
                    recipeId);

                return null;
            }

            context = new RecipeValidationContext
            {
                Recipe = new Recipe { Namespace = recipeNamespace, Id = recipeId, Body = record.Body },
                Version = VersionOf(recipeNamespace, recipeId),
                Attributes = AttributesOf(recipeNamespace, recipeId),
            };
        }
        finally
        {
            _gate.Release();
        }

        return validator(context);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// <see cref="RecipeInMemoryStore.GetSpaceAsync"/>'s answer, read under the gate so a grant
    /// being made cannot be half counted. Computed from the index, so nothing is written down and a
    /// restart reports what is on the disk.
    /// </remarks>
    public async ValueTask<RecipeNamespaceSpace?> GetSpaceAsync(
        string recipeNamespace,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipeNamespace);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (NamespaceCapacity is not { } capacity || !_namespaces.ContainsKey(recipeNamespace))
            {
                return null;
            }

            var used = Used(recipeNamespace, except: null);

            return new RecipeNamespaceSpace
            {
                Available = used >= capacity ? 0 : (uint)(capacity - used),
                Total = capacity,
            };
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>What is selected, as one reference.</summary>
    /// <remarks>
    /// A type rather than the <c>(string, string)?</c> this obviously wants to be, because
    /// <see cref="CurrentAsync"/> and <see cref="SelectedId"/> read it <strong>without the
    /// gate</strong> - the questions that only read are meant to cost nothing here. A nullable
    /// tuple of two references is not read or written atomically, so a reader could in principle
    /// see one selection's namespace beside another's identifier, and answer S15F36 with a recipe
    /// that is not in the namespace that was asked about. One reference cannot tear.
    /// <see cref="RecipeInMemoryStore.Selected"/> needs none of this: a <see cref="Recipe"/> is
    /// already one reference.
    /// </remarks>
    private sealed record Selection(string Namespace, string Id);

    // A lock: the token that releases it, and the owner S20F21 named as it was written down - null
    // for S15F23's.
    private sealed record HeldLock(RecipeLockToken Token, byte[]? Owner);
}
