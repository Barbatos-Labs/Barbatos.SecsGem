// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.ItemTransfer.UnitTests;

/// <summary>What the store on the disk promises besides: what is there after a restart, and after a refusal.</summary>
public sealed class ItemFileStoreTests
{
    [Fact]
    public async Task What_was_taken_is_there_after_a_restart()
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        var large = Items.Large("../../etc/passwd: ệ", (2 * ItemContent.ChunkSize) + 3);

        using (var store = Open(directory))
        {
            await store.SaveAsync(large, token);
            await store.SaveAsync(Items.Of("EMPTY", string.Empty, version: string.Empty), token);
            await store.PutAsync(Items.Of("GEM.pdf", "manual", Items.Manual), token);
        }

        using var again = Open(directory);

        Assert.Equal(
            [large.Description, Items.Of("EMPTY", string.Empty, version: string.Empty).Description],
            (await again.ListAsync(Items.Program, token)).Items);

        var found = (await again.GetAsync(Items.Program, large.Id, token)).Item!;

        Assert.Equal(large.Content.Bytes(), found.Content.Bytes());
        Assert.Equal(3, found.Content.Chunks.Count);
        Assert.Equal(large.Version, found.Version);
        Assert.Equal(0, (await again.GetAsync(Items.Program, "EMPTY", token)).Item!.Content.Length);
        Assert.Single((await again.ListAsync(Items.Manual, token)).Items);
        Assert.Equal(Path.GetFullPath(directory.Path), again.Directory);
    }

    [Fact]
    public async Task A_file_is_called_a_number_and_a_replaced_item_keeps_its_own()
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        using var store = Open(directory);

        await store.SaveAsync(Items.Of("A", "1"), token);
        await store.SaveAsync(Items.Of("B", "2"), token);
        await store.SaveAsync(Items.Of("A", "3"), token);

        Assert.Equal(["0000000000000000000.item", "0000000000000000001.item"], Names(directory));

        using var again = Open(directory);

        await again.SaveAsync(Items.Of("C", "4"), token);

        Assert.Equal(3, Names(directory).Length);
        Assert.Equal("3", (await again.GetAsync(Items.Program, "A", token)).Item!.Content.Text());
        Assert.Equal("2", (await again.GetAsync(Items.Program, "B", token)).Item!.Content.Text());
    }

    [Fact]
    public async Task A_deleted_item_stays_deleted()
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();

        using (var store = Open(directory))
        {
            await store.SaveAsync(Items.Of("A", "1"), token);
            await store.SaveAsync(Items.Of("B", "2"), token);
            Assert.True((await store.DeleteAsync(Items.Program, ["A"], token)).IsAccepted);
        }

        using var again = Open(directory);

        Assert.Equal("B", Assert.Single((await again.ListAsync(Items.Program, token)).Items).Id);
    }

    [Fact]
    public async Task A_file_that_is_no_item_is_left_alone_and_its_number_is_not_used()
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        var log = new RecordingLogger<ItemFileStore>();

        using (var store = Open(directory))
        {
            await store.SaveAsync(Items.Of("A", "whole"), token);
            await store.SaveAsync(Items.Of("B", "cut short"), token);
        }

        var cut = Path.Combine(directory.Path, Names(directory)[1]);
        var bytes = await File.ReadAllBytesAsync(cut, token);
        await File.WriteAllBytesAsync(cut, bytes[..^1], token);
        await File.WriteAllTextAsync(Path.Combine(directory.Path, "0000000000000000007.item"), "somebody else's", token);
        await File.WriteAllTextAsync(Path.Combine(directory.Path, "notes.item"), "not a number", token);

        // Item Z in a layout this version does not have, and item Y with a byte too many. The header is
        // eight bytes, and each field has its length before it in four.
        var other = await File.ReadAllBytesAsync(Path.Combine(directory.Path, Names(directory)[0]), token);
        var id = 8 + 4 + "item-2".Length + 4 + Items.Program.Length + 4;
        Assert.Equal((byte)'A', other[id]);

        other[id] = (byte)'Y';
        await File.WriteAllBytesAsync(Path.Combine(directory.Path, "0000000000000000004.item"), [.. other, 0], token);

        other[id] = (byte)'Z';
        other[8 + 4 + "item-".Length] = (byte)'9';
        await File.WriteAllBytesAsync(Path.Combine(directory.Path, "0000000000000000003.item"), other, token);

        using var again = new ItemFileStore(directory.Path, Items.Types, log);

        Assert.Equal("A", Assert.Single((await again.ListAsync(Items.Program, token)).Items).Id);
        Assert.Equal(4, log.From(LogLevel.Warning).Count);

        await again.SaveAsync(Items.Of("C", "new"), token);

        Assert.Contains("0000000000000000008.item", Names(directory));
        Assert.Equal(bytes[..^1], await File.ReadAllBytesAsync(cut, token));
    }

    [Fact]
    public async Task Two_files_of_one_item_are_the_newer()
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();

        using (var store = Open(directory))
        {
            await store.SaveAsync(Items.Of("A", "old"), token);
        }

        var first = Path.Combine(directory.Path, Names(directory)[0]);
        File.Move(first, first + ".kept");

        using (var store = Open(directory))
        {
            await store.SaveAsync(Items.Of("X", "x"), token);
            await store.SaveAsync(Items.Of("A", "new"), token);
            await store.DeleteAsync(Items.Program, ["X"], token);
        }

        File.Move(first + ".kept", first);

        using var again = Open(directory);

        Assert.Equal("new", (await again.GetAsync(Items.Program, "A", token)).Item!.Content.Text());
        Assert.Equal(["0000000000000000001.item"], Names(directory));
    }

    [Fact]
    public async Task An_item_whose_type_is_gone_is_back_when_the_type_is()
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();

        using (var store = Open(directory))
        {
            await store.SaveAsync(Items.Of("A", "1"), token);
        }

        using (var other = new ItemFileStore(directory.Path, [ItemType.Writable("OTHER")]))
        {
            Assert.Equal(ItemAcknowledgement.InvalidType, (await other.GetAsync(Items.Program, "A", token)).Acknowledgement);
        }

        using var again = Open(directory);

        Assert.True((await again.GetAsync(Items.Program, "A", token)).IsAccepted);
    }

    [Fact]
    public async Task A_write_the_disk_refuses_leaves_the_store_as_it_was()
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        using var store = Open(directory);

        await store.SaveAsync(Items.Of("A", "old"), token);

        // A directory where the temporary file has to go is a refusal on every platform.
        var partial = Path.Combine(directory.Path, Names(directory)[0] + ".writing");
        Directory.CreateDirectory(partial);

        await Assert.ThrowsAnyAsync<Exception>(async () => await store.SaveAsync(Items.Of("A", "new"), token));

        Assert.Equal("old", (await store.GetAsync(Items.Program, "A", token)).Item!.Content.Text());
        Assert.Equal(3ul, Assert.Single((await store.ListAsync(Items.Program, token)).Items).Length);

        Directory.Delete(partial);

        Assert.True((await store.SaveAsync(Items.Of("A", "new"), token)).IsAccepted);
    }

    [Fact]
    public async Task An_item_the_disk_will_not_let_go_is_still_there_and_said_to_be()
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        using var store = Open(directory);

        await store.SaveAsync(Items.Of("A", "1"), token);
        await store.SaveAsync(Items.Of("B", "2"), token);

        using var refusal = Refusal.OfDeleting(Path.Combine(directory.Path, Names(directory)[0]));

        if (!refusal.IsInForce)
        {
            Assert.Skip("This platform deletes the file whatever it is told.");
        }

        var deletion = await store.DeleteAsync(Items.Program, null, token);

        Assert.Equal(ItemAcknowledgement.Unspecified, deletion.Acknowledgement);
        Assert.Contains(deletion.Failures, static failure => failure.Id == "A");
        Assert.Contains((await store.ListAsync(Items.Program, token)).Items, static item => item.Id == "A");
    }

    [Fact]
    public void A_store_needs_a_directory_and_types()
    {
        using var directory = new TemporaryDirectory();

        Assert.Throws<ArgumentNullException>("directory", static () => new ItemFileStore(null!, Items.Types));
        Assert.Throws<ArgumentNullException>("types", () => new ItemFileStore(directory.Path, null!));
    }

    private static ItemFileStore Open(TemporaryDirectory directory) => new(directory.Path, Items.Types);

    private static string[] Names(TemporaryDirectory directory)
        => [.. Directory.EnumerateFiles(directory.Path, "0*.item").Select(static path => Path.GetFileName(path)).Order(StringComparer.Ordinal)];

    /// <summary>Has the platform refuse to delete a file, in the way each one does.</summary>
    private sealed class Refusal : IDisposable
    {
        private readonly string _directory;
        private readonly FileStream? _held;

        private Refusal(string path)
        {
            _directory = Path.GetDirectoryName(path)!;

            if (OperatingSystem.IsWindows())
            {
                // Readable by others, and not deletable by them.
                _held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                IsInForce = true;

                return;
            }

            var probe = Path.Combine(_directory, "probe");
            File.WriteAllText(probe, string.Empty);
            File.SetUnixFileMode(_directory, UnixFileMode.UserRead | UnixFileMode.UserExecute);

            try
            {
                File.Delete(probe);
            }
            catch (UnauthorizedAccessException)
            {
                IsInForce = true;
            }
        }

        public bool IsInForce { get; }

        public static Refusal OfDeleting(string path) => new(path);

        public void Dispose()
        {
            _held?.Dispose();

            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(_directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
        }
    }
}
