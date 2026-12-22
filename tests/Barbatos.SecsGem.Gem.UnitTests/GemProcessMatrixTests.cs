// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Gem.UnitTests;

/// <summary>The material and process program matrix: S7F7 to S7F16, and S7F35.</summary>
public class GemProcessMatrixTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static GemProcessMatrixEntry Entry(string program, params string[] materials) => new(program, materials);

    private static string Show(IEnumerable<GemProcessMatrixEntry> entries) => string.Join("; ", entries);

    // ----------------------------------------------------------------- host and equipment

    [Fact(Timeout = 15_000)]
    public async Task A_host_fills_the_matrix_reads_it_and_takes_entries_out()
    {
        await using var pair = GemPair.Start(matrix: new GemInMemoryProcessMatrix());
        await pair.OpenAsync();
        var host = pair.Host;

        Assert.Empty(await host.ReadProcessMatrixAsync(GemPair.Token));

        Assert.Equal(
            GemProcessProgramAcknowledgement.Accepted,
            await host.UpdateProcessMatrixAsync([Entry("ETCH", "LOT-1", "LOT-2"), Entry("CLEAN", "LOT-3")], GemPair.Token));

        // An update adds, and moves material that had another program.
        Assert.Equal(
            GemProcessProgramAcknowledgement.Accepted,
            await host.UpdateProcessMatrixAsync([Entry("CLEAN", "LOT-2"), Entry("STRIP", "LOT-4")], GemPair.Token));

        Assert.Equal(
            "CLEAN: LOT-2, LOT-3; ETCH: LOT-1; STRIP: LOT-4",
            Show(await host.ReadProcessMatrixAsync(GemPair.Token)));

        Assert.Equal("CLEAN", await host.ReadProgramForMaterialAsync("LOT-2", GemPair.Token));
        Assert.Null(await host.ReadProgramForMaterialAsync("LOT-9", GemPair.Token));

        Assert.Equal(
            GemProcessProgramAcknowledgement.Accepted,
            await host.DeleteProcessMatrixEntriesAsync([Entry("CLEAN", "LOT-2"), Entry("ETCH", "LOT-1")], GemPair.Token));

        Assert.Equal("CLEAN: LOT-3; STRIP: LOT-4", Show(await host.ReadProcessMatrixAsync(GemPair.Token)));
        Assert.Empty(pair.Witness.Mismatches);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_host_asks_for_the_program_itself_by_material()
    {
        await using var pair = GemPair.Start(programs: new GemInMemoryProcessProgramStore(), matrix: new GemInMemoryProcessMatrix());
        await pair.OpenAsync();
        var host = pair.Host;

        await host.SendProcessProgramAsync("ETCH", new byte[] { 1, 2, 3 }, GemPair.Token);
        await host.UpdateProcessMatrixAsync([Entry("ETCH", "LOT-1"), Entry("NOT-SENT", "LOT-2")], GemPair.Token);

        var found = await host.RequestProgramForMaterialAsync("LOT-1", GemPair.Token);

        Assert.Equal("LOT-1: ETCH, 3 bytes", found?.ToString());
        Assert.Equal<byte[]>([1, 2, 3], found!.Body.ToArray());

        // The matrix names a program the machine was never sent, so there is one and nothing to send.
        Assert.Null(await host.RequestProgramForMaterialAsync("LOT-2", GemPair.Token));
        Assert.Equal("NOT-SENT", await host.ReadProgramForMaterialAsync("LOT-2", GemPair.Token));
        Assert.Null(await host.RequestProgramForMaterialAsync("LOT-9", GemPair.Token));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_machine_with_no_plain_programs_has_none_to_send_for_material()
    {
        var log = new RecordingLogger<GemEquipment>();
        var matrix = new GemInMemoryProcessMatrix();
        await matrix.UpdateAsync([Entry("ETCH", "LOT-1")], Token);

        await using var link = GemLink.Start(logger: log, matrix: matrix);
        await link.OpenAsync();

        using var reply = await link.RequestAsync(new SecsMessage(7, 35, replyExpected: true) { Item = SecsItem.A("LOT-1") });

        Assert.True(reply is { F: 36, Item: { IsList: true, Count: 0 } });
        Assert.Contains(log.From(LogLevel.Information), static one => one.Contains("S7F35 asked", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_mode_is_selected_only_when_the_machine_has_it()
    {
        var matrix = new GemInMemoryProcessMatrix();
        await using var pair = GemPair.Start(matrix: matrix);
        await pair.OpenAsync();

        Assert.Equal(GemProcessProgramAcknowledgement.ModeUnsupported, await pair.Host.SelectProcessMatrixModeAsync(0, GemPair.Token));
        Assert.Null(matrix.Mode);

        matrix.Modes = [0, 200];

        Assert.Equal(GemProcessProgramAcknowledgement.Accepted, await pair.Host.SelectProcessMatrixModeAsync(200, GemPair.Token));
        Assert.Equal(GemProcessProgramAcknowledgement.ModeUnsupported, await pair.Host.SelectProcessMatrixModeAsync(1, GemPair.Token));
        Assert.Equal((byte?)200, matrix.Mode);
    }

    // ----------------------------------------------------------------- what cannot be read

    [Fact(Timeout = 15_000)]
    public async Task A_change_that_cannot_be_read_whole_changes_nothing()
    {
        var matrix = new GemInMemoryProcessMatrix();
        await matrix.UpdateAsync([Entry("ETCH", "LOT-1")], Token);

        await using var link = GemLink.Start(matrix: matrix);
        await link.OpenAsync();

        Func<SecsItem?>[] bodies =
        [
            static () => null,
            static () => SecsItem.A("ETCH"),
            static () => SecsItem.L(SecsItem.A("ETCH"), SecsItem.L(SecsItem.A("LOT-1"))),
            static () => SecsItem.L(SecsItem.L(SecsItem.A("ETCH"), SecsItem.A("LOT-1"))),
            static () => SecsItem.L(SecsItem.L(SecsItem.A("ETCH"))),
            static () => SecsItem.L(SecsItem.L(SecsItem.U1(5), SecsItem.L(SecsItem.A("LOT-1")))),
            static () => SecsItem.L(
                SecsItem.L(SecsItem.A("ETCH"), SecsItem.L(SecsItem.A("LOT-1"))),
                SecsItem.L(SecsItem.A("ETCH"), SecsItem.L(SecsItem.A("LOT-1"), SecsItem.B(1, 2)))),
        ];

        foreach (var function in new byte[] { 11, 13 })
        {
            foreach (var body in bodies)
            {
                using var reply = await link.RequestAsync(new SecsMessage(7, function, replyExpected: true) { Item = body() });

                Assert.Equal(function + 1, reply.F);
                Assert.Equal((byte)GemProcessProgramAcknowledgement.LengthError, reply.Item!.FirstValueOrDefault<byte>());
            }
        }

        Assert.Equal("ETCH: LOT-1", Show(await matrix.ListAsync(Token)));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_request_that_cannot_be_read_is_answered_with_nothing_and_selects_nothing()
    {
        var matrix = new GemInMemoryProcessMatrix { Modes = [0] };
        var log = new RecordingLogger<GemEquipment>();
        await using var link = GemLink.Start(logger: log, matrix: matrix);
        await link.OpenAsync();

        foreach (var function in new byte[] { 7, 35 })
        {
            using var reply = await link.RequestAsync(new SecsMessage(7, function, replyExpected: true) { Item = SecsItem.B(1, 2) });

            Assert.Equal(function + 1, reply.F);
            Assert.True(reply.Item is { IsList: true, Count: 0 });
            Assert.Contains(log.From(LogLevel.Warning), one => one.Contains($"S7F{function} did not carry a MID", StringComparison.Ordinal));
        }

        using var mode = await link.RequestAsync(new SecsMessage(7, 15, replyExpected: true) { Item = SecsItem.B(0, 1) });

        Assert.Equal((byte)GemProcessProgramAcknowledgement.ModeUnsupported, mode.Item!.FirstValueOrDefault<byte>());
        Assert.Null(matrix.Mode);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_reply_a_host_cannot_read_or_that_is_about_other_material_throws()
    {
        SecsItem? answer = null;
        await using var pair = GemPair.Start(
            matrix: new GemInMemoryProcessMatrix(),
            answerEquipment: transaction => transaction.S == 7
                ? new SecsMessage(7, (byte)(transaction.F + 1), replyExpected: false) { Item = answer }
                : null);
        await pair.OpenAsync();
        var host = pair.Host;

        async Task ThrowsAsync(Func<ValueTask> ask, SecsItem body)
        {
            answer = body;
            await Assert.ThrowsAsync<SecsException>(async () => await ask());
        }

        async ValueTask NameAsync() => await host.ReadProgramForMaterialAsync("LOT-1", GemPair.Token);
        async ValueTask AllAsync() => await host.ReadProcessMatrixAsync(GemPair.Token);
        async ValueTask BodyAsync() => await host.RequestProgramForMaterialAsync("LOT-1", GemPair.Token);

        await ThrowsAsync(NameAsync, SecsItem.L(SecsItem.A("ETCH")));
        await ThrowsAsync(NameAsync, SecsItem.L(SecsItem.B(1), SecsItem.A("LOT-1")));
        await ThrowsAsync(NameAsync, SecsItem.L(SecsItem.A("ETCH"), SecsItem.A("LOT-2")));
        await ThrowsAsync(AllAsync, SecsItem.A("ETCH"));
        await ThrowsAsync(AllAsync, SecsItem.L(SecsItem.L(SecsItem.A("ETCH"), SecsItem.L(SecsItem.B(1)))));
        await ThrowsAsync(BodyAsync, SecsItem.L(SecsItem.A("LOT-1"), SecsItem.A("ETCH")));
        await ThrowsAsync(BodyAsync, SecsItem.L(SecsItem.A("LOT-1"), SecsItem.B(1), SecsItem.B(1)));
        await ThrowsAsync(BodyAsync, SecsItem.L(SecsItem.A("LOT-1"), SecsItem.A("ETCH"), SecsItem.U2(1)));
        await ThrowsAsync(BodyAsync, SecsItem.L(SecsItem.A("LOT-2"), SecsItem.A("ETCH"), SecsItem.B(1)));

        // And an empty body of any format is a program of no bytes, not a missing one.
        answer = SecsItem.L(SecsItem.A("LOT-1"), SecsItem.A("ETCH"), SecsItem.L());

        Assert.Equal("LOT-1: ETCH, 0 bytes", (await host.RequestProgramForMaterialAsync("LOT-1", GemPair.Token))?.ToString());
    }

    // ----------------------------------------------------------------- the rules, for both matrices

    [Theory(Timeout = 15_000)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_refused_change_says_why_and_changes_nothing(bool durable)
    {
        using var temporary = new TempDirectory();
        IGemProcessMatrix matrix = durable
            ? new GemFileProcessMatrix(temporary.Path) { Capacity = 2 }
            : new GemInMemoryProcessMatrix { Capacity = 2 };

        await matrix.UpdateAsync([Entry("ETCH", "LOT-1", "LOT-2")], Token);

        async Task RefusedAsync(GemProcessProgramAcknowledgement expected, bool delete, params GemProcessMatrixEntry[] entries)
        {
            Assert.Equal(expected, delete ? await matrix.DeleteAsync(entries, Token) : await matrix.UpdateAsync(entries, Token));
            Assert.Equal("ETCH: LOT-1, LOT-2", Show(await matrix.ListAsync(Token)));
        }

        // Nothing named could mean nothing or everything, and no source says which.
        foreach (var delete in new[] { false, true })
        {
            await RefusedAsync(GemProcessProgramAcknowledgement.LengthError, delete);
            await RefusedAsync(GemProcessProgramAcknowledgement.LengthError, delete, Entry("ETCH"));
            await RefusedAsync(GemProcessProgramAcknowledgement.LengthError, delete, Entry("ETCH", "LOT-1"), Entry("CLEAN"));
            await RefusedAsync(GemProcessProgramAcknowledgement.LengthError, delete, Entry("ETCH", string.Empty));
            await RefusedAsync(GemProcessProgramAcknowledgement.LengthError, delete, Entry(string.Empty, "LOT-1"));
        }

        await RefusedAsync(GemProcessProgramAcknowledgement.PermissionNotGranted, false, Entry("CLEAN", "LOT-1"), Entry("STRIP", "LOT-1"));
        await RefusedAsync(GemProcessProgramAcknowledgement.MatrixOverflow, false, Entry("CLEAN", "LOT-1", "LOT-3"));
        await RefusedAsync(GemProcessProgramAcknowledgement.NotFound, true, Entry("ETCH", "LOT-1", "LOT-3"));
        await RefusedAsync(GemProcessProgramAcknowledgement.NotFound, true, Entry("ETCH", "LOT-1"), Entry("CLEAN", "LOT-2"));

        // A full matrix still moves what it has, and naming one thing twice is naming it once.
        Assert.Equal(GemProcessProgramAcknowledgement.Accepted, await matrix.UpdateAsync([Entry("CLEAN", "LOT-1", "LOT-1")], Token));
        Assert.Equal(GemProcessProgramAcknowledgement.Accepted, await matrix.DeleteAsync([Entry("ETCH", "LOT-2", "LOT-2")], Token));
        Assert.Equal("CLEAN: LOT-1", Show(await matrix.ListAsync(Token)));
    }

    [Fact]
    public void An_entry_keeps_a_copy_and_has_no_hole_in_it()
    {
        string[] materials = ["LOT-1"];
        var entry = new GemProcessMatrixEntry("ETCH", materials);
        materials[0] = "LOT-2";

        Assert.Equal("ETCH: LOT-1", entry.ToString());
        Assert.Throws<ArgumentNullException>(static () => new GemProcessMatrixEntry("ETCH", ["LOT-1", null!]));
    }

    // ----------------------------------------------------------------- on a disk

    [Fact(Timeout = 15_000)]
    public async Task The_matrix_and_its_mode_outlive_the_process()
    {
        using var temporary = new TempDirectory();
        var first = new GemFileProcessMatrix(temporary.Path) { Modes = [2] };

        await first.UpdateAsync([Entry("ETCH", "LOT-1", "LỐ-2"), Entry("CLEAN", "../LOT-3")], Token);
        Assert.Equal(GemProcessProgramAcknowledgement.Accepted, await first.SelectModeAsync(2, Token));
        Assert.Equal(GemProcessProgramAcknowledgement.ModeUnsupported, await first.SelectModeAsync(3, Token));
        await first.DeleteAsync([Entry("ETCH", "LOT-1")], Token);

        // One record, whatever is in it: each change replaces the last with one rename.
        Assert.Single(Directory.EnumerateFiles(temporary.Path));

        var second = new GemFileProcessMatrix(temporary.Path);

        Assert.Equal("CLEAN: ../LOT-3; ETCH: LỐ-2", Show(await second.ListAsync(Token)));
        Assert.Equal(2, second.Count);
        Assert.Equal((byte?)2, second.Mode);

        await second.DeleteAsync([Entry("CLEAN", "../LOT-3"), Entry("ETCH", "LỐ-2")], Token);

        var third = new GemFileProcessMatrix(temporary.Path);

        Assert.Equal(0, third.Count);
        Assert.Equal((byte?)2, third.Mode);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_matrix_larger_than_the_capacity_it_is_opened_with_is_kept_and_can_shrink()
    {
        using var temporary = new TempDirectory();
        await new GemFileProcessMatrix(temporary.Path).UpdateAsync([Entry("ETCH", "LOT-1", "LOT-2", "LOT-3")], Token);

        var smaller = new GemFileProcessMatrix(temporary.Path) { Capacity = 1 };

        Assert.Equal(3, smaller.Count);
        Assert.Equal(GemProcessProgramAcknowledgement.MatrixOverflow, await smaller.UpdateAsync([Entry("ETCH", "LOT-4")], Token));
        Assert.Equal(GemProcessProgramAcknowledgement.Accepted, await smaller.UpdateAsync([Entry("CLEAN", "LOT-3")], Token));
        Assert.Equal(GemProcessProgramAcknowledgement.Accepted, await smaller.DeleteAsync([Entry("ETCH", "LOT-1")], Token));
        Assert.Equal(2, smaller.Count);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_record_that_cannot_be_read_is_left_alone_and_written_beside()
    {
        using var temporary = new TempDirectory();
        await new GemFileProcessMatrix(temporary.Path).UpdateAsync([Entry("ETCH", "LOT-1")], Token);

        var record = Assert.Single(Directory.EnumerateFiles(temporary.Path));
        var damaged = File.ReadAllBytes(record)[..^1];
        await File.WriteAllBytesAsync(record, damaged, Token);

        var log = new RecordingLogger<GemFileProcessMatrix>();
        var opened = new GemFileProcessMatrix(temporary.Path, log);

        Assert.Equal(0, opened.Count);
        Assert.Contains(log.From(LogLevel.Warning), static one => one.Contains("could not be read, and was left alone", StringComparison.Ordinal));

        await opened.UpdateAsync([Entry("CLEAN", "LOT-2")], Token);

        Assert.Equal(damaged, await File.ReadAllBytesAsync(record, Token));
        Assert.Equal("CLEAN: LOT-2", Show(await new GemFileProcessMatrix(temporary.Path).ListAsync(Token)));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_write_the_disk_refuses_changes_nothing()
    {
        using var temporary = new TempDirectory();
        var matrix = new GemFileProcessMatrix(temporary.Path) { Modes = [1] };
        await matrix.UpdateAsync([Entry("ETCH", "LOT-1")], Token);

        Directory.Delete(temporary.Path, recursive: true);

        await Assert.ThrowsAnyAsync<IOException>(async () => await matrix.UpdateAsync([Entry("CLEAN", "LOT-1")], Token));
        await Assert.ThrowsAnyAsync<IOException>(async () => await matrix.DeleteAsync([Entry("ETCH", "LOT-1")], Token));
        await Assert.ThrowsAnyAsync<IOException>(async () => await matrix.SelectModeAsync(1, Token));

        Assert.Equal("ETCH: LOT-1", Show(await matrix.ListAsync(Token)));
        Assert.Null(matrix.Mode);

        // A refused message is not written, so it does not meet the disk at all.
        Assert.Equal(GemProcessProgramAcknowledgement.NotFound, await matrix.DeleteAsync([Entry("ETCH", "LOT-9")], Token));

        Directory.CreateDirectory(temporary.Path);

        Assert.Equal(GemProcessProgramAcknowledgement.Accepted, await matrix.UpdateAsync([Entry("CLEAN", "LOT-1")], Token));
    }

    // ----------------------------------------------------------------- registration

    [Fact(Timeout = 15_000)]
    public async Task Each_registration_declares_the_messages_and_its_own_matrix()
    {
        using var temporary = new TempDirectory();
        var own = new GemInMemoryProcessMatrix();

        (Action<ISecsGemBuilder> Register, Func<IGemProcessMatrix, bool> IsRight)[] ways =
        [
            (static builder => builder.AddGemProcessMatrix(), static one => one is GemInMemoryProcessMatrix),
            (static builder => builder.AddGemProcessMatrix<GemInMemoryProcessMatrix>(), static one => one is GemInMemoryProcessMatrix),
            (builder => builder.AddGemProcessMatrix(own), one => ReferenceEquals(one, own)),
            (builder => builder.AddGemFileProcessMatrix(temporary.Path), static one => one is GemFileProcessMatrix),
        ];

        foreach (var (register, isRight) in ways)
        {
            await using var provider = Registered(register);
            var router = provider.GetRequiredService<ISecsMessageRouter>();

            Assert.All(GemEquipment.ProcessMatrixMessages, one => Assert.True(router.TryGetHandler(one.Stream, one.Function, out _)));
            Assert.True(isRight(provider.GetRequiredService<IGemProcessMatrix>()));
        }

        await using var without = Registered(static _ => { });
        var routes = without.GetRequiredService<ISecsMessageRouter>();

        Assert.All(GemEquipment.ProcessMatrixMessages, one => Assert.False(routes.TryGetHandler(one.Stream, one.Function, out _)));
    }

    [Fact(Timeout = 15_000)]
    public async Task Equipment_that_was_registered_answers_from_its_matrix()
    {
        var matrix = new GemInMemoryProcessMatrix();
        await matrix.UpdateAsync([Entry("ETCH", "LOT-1")], Token);

        await using var provider = Registered(builder => builder.AddGemProcessMatrix(matrix));
        await using var link = GemLink.From(provider);
        await link.OpenAsync();

        using var reply = await link.RequestAsync(new SecsMessage(7, 7, replyExpected: true) { Item = SecsItem.A("LOT-1") });

        Assert.Equal("ETCH", reply.Item![0].GetString());
        Assert.Equal("LOT-1", reply.Item[1].GetString());
    }

    // ----------------------------------------------------------------- helpers

    private static ServiceProvider Registered(Action<ISecsGemBuilder> more)
    {
        var services = new ServiceCollection();
        var builder = services
            .AddSecsGem(configure: static link =>
            {
                link.DeviceId = 7;
                link.Mode = HsmsConnectionMode.Passive;
            })
            .UseInMemoryTransport(isActive: false)
            .AddGemEquipment(static model => model.AddStatusVariable(1, "A", static () => SecsItem.U4(1u)), runAsHostedService: false);

        more(builder);
        return services.BuildServiceProvider();
    }

    private sealed class TempDirectory : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(),
            "barbatos-matrix-" + Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
    }
}
