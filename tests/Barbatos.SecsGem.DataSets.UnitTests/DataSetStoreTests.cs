// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.DataSets.UnitTests;

/// <summary>What both stores do alike, and what the one on the disk promises besides.</summary>
public sealed class DataSetStoreTests
{
    public static TheoryData<bool> Both => [false, true];

    [Theory]
    [MemberData(nameof(Both))]
    public async Task A_data_set_is_kept_listed_given_back_and_deleted(bool onDisk)
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        using var store = new Store(onDisk, directory);

        await store.All.SaveAsync(Sets.Of("b", "second"), token);
        await store.All.SaveAsync(Sets.Of("B", "program", DataSetKind.ProcessProgram), token);
        await store.All.SaveAsync(Sets.Records("LOG", "one", "", "three"), token);

        Assert.Equal(
            [
                new DataSetDescription { Name = "B", Kind = DataSetKind.ProcessProgram, Length = 7 },
                new DataSetDescription { Name = "LOG", RecordType = DataSetRecordType.Discrete, Length = 8 },
                new DataSetDescription { Name = "b", Length = 6 },
            ],
            await store.ListAsync());

        var program = await store.All.GetAsync("B", token);
        var log = await store.All.GetAsync("LOG", token);

        Assert.True(program.IsAccepted);
        Assert.Equal(DataSetKind.ProcessProgram, program.DataSet.Kind);
        Assert.Equal("program", program.DataSet.Content.GetText());
        Assert.Equal(["one", "", "three"], log.DataSet!.Content.RecordTexts());
        Assert.Equal(DataSetAcknowledgement.UnknownDataSet, (await store.All.GetAsync("log", token)).Acknowledgement);

        Assert.True(await store.DeleteAsync("b"));
        Assert.False(await store.DeleteAsync("b"));
        Assert.Equal(2, (await store.ListAsync()).Count);
    }

    [Theory]
    [MemberData(nameof(Both))]
    public async Task A_program_is_ready_only_as_what_it_is(bool onDisk)
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        using var store = new Store(onDisk, directory);

        await store.All.SaveAsync(Sets.Of("P", "x", DataSetKind.ProcessProgram), token);
        await store.All.SaveAsync(Sets.Of("F", "x", DataSetKind.FormattedProcessProgram), token);
        await store.All.SaveAsync(Sets.Of("D", "x"), token);

        Assert.Equal(LargeProcessProgramAcknowledgement.Accepted, await store.All.PrepareProgramAsync("P", DataSetKind.ProcessProgram, token));
        Assert.Equal(LargeProcessProgramAcknowledgement.Accepted, await store.All.PrepareProgramAsync("F", DataSetKind.FormattedProcessProgram, token));
        Assert.Equal(LargeProcessProgramAcknowledgement.ProgramNotFound, await store.All.PrepareProgramAsync("P", DataSetKind.FormattedProcessProgram, token));
        Assert.Equal(LargeProcessProgramAcknowledgement.ProgramNotFound, await store.All.PrepareProgramAsync("D", DataSetKind.ProcessProgram, token));
        Assert.Equal(LargeProcessProgramAcknowledgement.ProgramNotFound, await store.All.PrepareProgramAsync("X", DataSetKind.ProcessProgram, token));
    }

    [Theory]
    [MemberData(nameof(Both))]
    public async Task A_full_store_takes_only_what_replaces_something(bool onDisk)
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        using var store = new Store(onDisk, directory, maximum: 1);

        Assert.Equal(DataSetAcknowledgement.Accepted, await store.All.InquireAsync("A", token));

        await store.All.SaveAsync(Sets.Of("A", "old"), token);

        Assert.Equal(DataSetAcknowledgement.CannotContinue, await store.All.InquireAsync("B", token));
        Assert.Equal(LargeProcessProgramAcknowledgement.MatrixOverflow, await store.All.InquireProgramAsync("B", DataSetKind.ProcessProgram, token));
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await store.All.SaveAsync(Sets.Of("B", "x"), token));

        Assert.Equal(DataSetAcknowledgement.Accepted, await store.All.InquireAsync("A", token));
        Assert.Equal(LargeProcessProgramAcknowledgement.Accepted, await store.All.InquireProgramAsync("A", DataSetKind.ProcessProgram, token));

        await store.All.SaveAsync(Sets.Of("A", "new"), token);

        Assert.Equal("new", (await store.All.GetAsync("A", token)).DataSet!.Content.GetText());
        Assert.Single(await store.ListAsync());
    }

    [Theory]
    [MemberData(nameof(Both))]
    public async Task A_store_nobody_may_send_to_still_gives(bool onDisk)
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        using var store = new Store(onDisk, directory, acceptsOffers: false);

        await store.PutAsync(Sets.Of("A", "x"));

        Assert.Equal(DataSetAcknowledgement.CannotContinue, await store.All.InquireAsync("A", token));
        Assert.Equal(LargeProcessProgramAcknowledgement.PermissionNotGranted, await store.All.InquireProgramAsync("A", DataSetKind.ProcessProgram, token));
        Assert.True((await store.All.GetAsync("A", token)).IsAccepted);
    }

    [Fact]
    public async Task What_was_kept_is_there_after_a_restart()
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        var stream = Sets.Large("../../etc/passwd: ệ", (2 * 65_536) + 3, DataSetKind.FormattedProcessProgram);
        var records = Sets.LargeRecords("LOG", 65_530, 20, 0, 70_000);

        // So many that the lengths of the records are more than one chunk too.
        var many = Sets.LargeRecords("MANY", [.. Enumerable.Range(0, 20_000).Select(static i => i % 3)]);

        using (var store = new DataSetFileStore(directory.Path))
        {
            await store.PutAsync(stream, token);
            await store.PutAsync(records, token);
            await store.PutAsync(many, token);
            await store.PutAsync(Sets.Of(string.Empty, string.Empty), token);
            await store.PutAsync(Sets.Records("NONE"), token);
        }

        using var again = new DataSetFileStore(directory.Path);

        Assert.Equal(Path.GetFullPath(directory.Path), again.Directory);

        foreach (var kept in new[] { stream, records, many, Sets.Of(string.Empty, string.Empty), Sets.Records("NONE") })
        {
            var found = (await again.GetAsync(kept.Name, token)).DataSet!;

            Assert.Equal(kept.Description, found.Description);
            Assert.Equal(kept.Content.Bytes(), found.Content.Bytes());
            Assert.Equal(kept.Content.RecordCount, found.Content.RecordCount);
            Assert.All(Enumerable.Range(0, kept.Content.RecordCount), i => Assert.Equal(kept.Content.GetRecordLength(i), found.Content.GetRecordLength(i)));
            Assert.All(found.Content.Chunks, static chunk => Assert.InRange(chunk.Length, 1, 65_536));
        }
    }

    [Fact]
    public async Task A_file_is_called_a_number_and_a_replaced_data_set_keeps_its_own()
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();

        using (var store = new DataSetFileStore(directory.Path))
        {
            await store.PutAsync(Sets.Of("A", "1"), token);
            await store.PutAsync(Sets.Of("B", "2"), token);
            await store.PutAsync(Sets.Of("A", "3"), token);
            Assert.True(await store.DeleteAsync("B", token));
        }

        Assert.Equal(["0000000000000000000.dataset"], Names(directory));

        using var again = new DataSetFileStore(directory.Path);

        await again.PutAsync(Sets.Of("C", "4"), token);

        Assert.Equal(["A", "C"], (await again.ListAsync(token)).Select(static one => one.Name));
        Assert.Equal("3", (await again.GetAsync("A", token)).DataSet!.Content.GetText());
    }

    [Fact]
    public async Task A_file_that_is_no_data_set_is_left_alone()
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        var log = new RecordingLogger<DataSetFileStore>();

        using (var store = new DataSetFileStore(directory.Path))
        {
            await store.PutAsync(Sets.Of("A", "whole"), token);
        }

        // Each is data set A with one thing changed. The header is eight bytes, and each field has its length
        // before it in four.
        var good = await File.ReadAllBytesAsync(Path.Combine(directory.Path, Names(directory)[0]), token);
        var layout = 8 + 4;
        var name = layout + "data-set-2".Length + 4;
        var kind = name + 1 + 4 + 3;
        var recordType = kind + 4 + 4;
        var count = recordType + 4 + 4;

        Assert.Equal((byte)'A', good[name]);

        await WriteAsync(1, layout + 9, (byte)'9');
        await WriteAsync(2, kind, 3);
        await WriteAsync(3, recordType, 2);
        await WriteAsync(4, count, 2);
        await File.WriteAllTextAsync(Path.Combine(directory.Path, "0000000000000000007.dataset"), "somebody else's", token);

        using var again = new DataSetFileStore(directory.Path, log);

        Assert.Equal("A", Assert.Single(await again.ListAsync(token)).Name);
        Assert.Equal(5, log.From(LogLevel.Warning).Count);

        await again.PutAsync(Sets.Of("C", "new"), token);

        Assert.Contains("0000000000000000008.dataset", Names(directory));
        Assert.Equal(7, Names(directory).Length);

        async Task WriteAsync(int number, int at, byte value)
        {
            var changed = good.ToArray();
            changed[name] = (byte)('A' + number);
            changed[at] = value;
            await File.WriteAllBytesAsync(Path.Combine(directory.Path, $"000000000000000000{number}.dataset"), changed, token);
        }
    }

    [Fact]
    public async Task Records_that_do_not_add_up_are_not_given()
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();

        using (var store = new DataSetFileStore(directory.Path))
        {
            await store.PutAsync(Sets.Records("A", "one", "three"), token);
        }

        var path = Path.Combine(directory.Path, Names(directory)[0]);
        var bytes = await File.ReadAllBytesAsync(path, token);

        // The last length is the last byte of the file: five.
        Assert.Equal(5, bytes[^1]);

        foreach (var (at, value) in new[] { (^1, (byte)4), (^1, (byte)6), (^8, (byte)0xFF) })
        {
            var changed = bytes.ToArray();
            changed[at] = value;
            await File.WriteAllBytesAsync(path, changed, token);

            using var again = new DataSetFileStore(directory.Path);

            await Assert.ThrowsAsync<IOException>(async () => await again.GetAsync("A", token));
        }

        // Minus one and nine, which add up.
        var negative = bytes.ToArray();
        negative.AsSpan(^8..^4).Fill(0xFF);
        negative[^1] = 9;
        await File.WriteAllBytesAsync(path, negative, token);

        using var last = new DataSetFileStore(directory.Path);

        await Assert.ThrowsAsync<IOException>(async () => await last.GetAsync("A", token));
    }

    [Fact]
    public async Task Two_files_of_one_data_set_are_the_newer()
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();

        using (var store = new DataSetFileStore(directory.Path))
        {
            await store.PutAsync(Sets.Of("A", "old"), token);
        }

        var first = Path.Combine(directory.Path, Names(directory)[0]);
        File.Move(first, first + ".kept");

        using (var store = new DataSetFileStore(directory.Path))
        {
            await store.PutAsync(Sets.Of("X", "x"), token);
            await store.PutAsync(Sets.Of("A", "new"), token);
            await store.DeleteAsync("X", token);
        }

        File.Move(first + ".kept", first);

        using var again = new DataSetFileStore(directory.Path);

        Assert.Equal("new", (await again.GetAsync("A", token)).DataSet!.Content.GetText());
        Assert.Equal(["0000000000000000001.dataset"], Names(directory));
    }

    [Fact]
    public async Task A_write_the_disk_refuses_leaves_the_store_as_it_was()
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        using var store = new DataSetFileStore(directory.Path);

        await store.PutAsync(Sets.Of("A", "old"), token);

        // A directory where the temporary file has to go is a refusal on every platform.
        var partial = Path.Combine(directory.Path, Names(directory)[0] + ".writing");
        Directory.CreateDirectory(partial);

        await Assert.ThrowsAnyAsync<Exception>(async () => await store.PutAsync(Sets.Of("A", "newer"), token));

        Assert.Equal("old", (await store.GetAsync("A", token)).DataSet!.Content.GetText());
        Assert.Equal(3, Assert.Single(await store.ListAsync(token)).Length);

        Directory.Delete(partial);
        await store.PutAsync(Sets.Of("A", "newer"), token);
    }

    [Fact]
    public async Task A_data_set_the_disk_will_not_let_go_is_still_there()
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        using var store = new DataSetFileStore(directory.Path);

        await store.PutAsync(Sets.Of("A", "1"), token);

        using var refusal = Refusal.OfDeleting(Path.Combine(directory.Path, Names(directory)[0]));

        if (!refusal.IsInForce)
        {
            Assert.Skip("This platform deletes the file whatever it is told.");
        }

        await Assert.ThrowsAsync<IOException>(async () => await store.DeleteAsync("A", token));
        Assert.Equal("A", Assert.Single(await store.ListAsync(token)).Name);
    }

    [Fact]
    public async Task Null_arguments_throw()
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        using var onDisk = new DataSetFileStore(directory.Path);
        var inMemory = new DataSetInMemoryStore();

        Assert.Throws<ArgumentNullException>("directory", static () => new DataSetFileStore(null!));
        Assert.Throws<ArgumentNullException>("dataSet", () => inMemory.Put(null!));
        Assert.Throws<ArgumentNullException>("name", () => inMemory.Delete(null!));
        await Assert.ThrowsAsync<ArgumentNullException>("dataSet", async () => await onDisk.PutAsync(null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>("name", async () => await onDisk.DeleteAsync(null!, token));
        Assert.Throws<ArgumentNullException>("dataSet", static () => DataSetResult.Found(null!));
        Assert.Throws<ArgumentOutOfRangeException>("acknowledgement", static () => DataSetResult.Refused(DataSetAcknowledgement.Accepted));
        Assert.Throws<ArgumentOutOfRangeException>(static () => new DataSetInMemoryStore { MaximumDataSets = 0 });
    }

    private static string[] Names(TemporaryDirectory directory)
        => [.. Directory.EnumerateFiles(directory.Path, "0*.dataset").Select(static path => Path.GetFileName(path)).Order(StringComparer.Ordinal)];

    /// <summary>Either store, with what the interface does not have.</summary>
    private sealed class Store : IDisposable
    {
        private readonly DataSetInMemoryStore? _inMemory;
        private readonly DataSetFileStore? _onDisk;

        public Store(bool onDisk, TemporaryDirectory directory, int maximum = 10, bool acceptsOffers = true)
        {
            if (onDisk)
            {
                _onDisk = new DataSetFileStore(directory.Path) { MaximumDataSets = maximum, AcceptsOffers = acceptsOffers };
            }
            else
            {
                _inMemory = new DataSetInMemoryStore { MaximumDataSets = maximum, AcceptsOffers = acceptsOffers };
            }
        }

        public IDataSetStore All => (IDataSetStore?)_onDisk ?? _inMemory!;

        public async Task<IReadOnlyList<DataSetDescription>> ListAsync()
            => _onDisk is null ? _inMemory!.List() : await _onDisk.ListAsync(TestContext.Current.CancellationToken);

        public async Task<bool> DeleteAsync(string name)
            => _onDisk is null ? _inMemory!.Delete(name) : await _onDisk.DeleteAsync(name, TestContext.Current.CancellationToken);

        public async Task PutAsync(DataSet dataSet)
        {
            if (_onDisk is null)
            {
                _inMemory!.Put(dataSet);
                return;
            }

            await _onDisk.PutAsync(dataSet, TestContext.Current.CancellationToken);
        }

        public void Dispose() => _onDisk?.Dispose();
    }
}
