// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Catalog;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.ControlPrograms.UnitTests;

/// <summary>Stream 8 end to end, and what an end does with what it did not expect.</summary>
public sealed class ControlProgramPeerTests
{
    private static readonly byte[] Boot = [0x7F, 0x45, 0x4C, 0x46];
    private static readonly byte[] Executive = [0x01, 0x02, 0x03, 0x04, 0x05];

    [Fact(Timeout = 15_000)]
    public async Task Everything_both_ends_send_fits_its_row()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ControlProgramPair.OpenAsync();

        pair.MachineSource.Held.BootProgram = Boot;
        pair.MachineSource.Held.ExecutiveProgram = Executive;
        pair.HostSource.Held.BootProgram = Boot;

        await pair.Host.RequestBootProgramAsync(Ignore, token);
        await pair.Host.RequestExecutiveProgramAsync(Ignore, token);
        await pair.Machine.RequestBootProgramAsync(Ignore, token);
        await pair.Machine.RequestExecutiveProgramAsync(Ignore, token);

        Assert.True(SecsCatalog.TryGetStream(8, out var stream));
        Assert.Empty(pair.Witness.Mismatches);
        Assert.Empty(pair.Witness.NeverFilled);
        Assert.Empty(pair.Witness.EmptyInAnotherFormat);

        // Each reply right behind the primary it answers: S8F2 and S8F4 have the same layout, so neither row
        // would notice being sent in place of the other.
        Assert.Equal(
            [1, 2, 3, 4, 1, 2, 3, 4],
            pair.Witness.Seen.Where(one => one.Stream == 8).Select(one => (int)one.Function));
        Assert.Equal([1, 2, 3, 4], stream!.Messages.Select(row => (int)row.Function));
        Assert.All(stream.Messages, row => Assert.True(row.IsConfirmed));
        Assert.Equal(
            stream.Messages.Where(row => row.IsPrimary).Select(row => (row.Stream, row.Function)),
            ControlProgramPeer.HandledMessages);
    }

    [Fact(Timeout = 15_000)]
    public async Task Either_end_asks_the_other_and_gets_the_program_it_asked_for()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ControlProgramPair.OpenAsync();

        pair.MachineSource.Held.BootProgram = Boot;
        pair.MachineSource.Held.ExecutiveProgram = Executive;
        pair.HostSource.Held.BootProgram = Executive;
        pair.HostSource.Held.ExecutiveProgram = Boot;

        Assert.Equal(Boot, await FetchAsync(pair.Host.RequestBootProgramAsync, token));
        Assert.Equal(Executive, await FetchAsync(pair.Host.RequestExecutiveProgramAsync, token));
        Assert.Equal(Executive, await FetchAsync(pair.Machine.RequestBootProgramAsync, token));
        Assert.Equal(Boot, await FetchAsync(pair.Machine.RequestExecutiveProgramAsync, token));
    }

    [Fact(Timeout = 15_000)]
    public async Task An_end_with_no_program_says_so_with_an_empty_item()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ControlProgramPair.OpenAsync();

        pair.MachineSource.Held.BootProgram = Boot;

        Assert.Null(await FetchAsync(pair.Host.RequestExecutiveProgramAsync, token));
        Assert.Null(await FetchAsync(pair.Machine.RequestBootProgramAsync, token));

        // Empty and binary, so that a far end that looks at the format is not told something else.
        Assert.Empty(pair.Witness.EmptyInAnotherFormat);
        Assert.Contains("S8F4 EPD", pair.Witness.NeverFilled);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_program_is_looked_up_when_it_is_asked_for()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ControlProgramPair.OpenAsync();

        pair.MachineSource.Held.BootProgram = Boot;
        Assert.Equal(Boot, await FetchAsync(pair.Host.RequestBootProgramAsync, token));

        pair.MachineSource.Held.BootProgram = Executive;
        Assert.Equal(Executive, await FetchAsync(pair.Host.RequestBootProgramAsync, token));
        Assert.Equal(2, pair.MachineSource.Asked);
    }

    [Fact(Timeout = 15_000)]
    public async Task The_largest_program_that_fits_an_item_arrives_whole()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ControlProgramPair.OpenAsync(maxMessageLength: ControlProgramPeer.MaximumLength + 14);
        var program = new byte[ControlProgramPeer.MaximumLength];

        program[0] = 1;
        program[^1] = 2;
        pair.MachineSource.Held.ExecutiveProgram = program;

        var arrived = false;

        Assert.True(await pair.Host.RequestExecutiveProgramAsync(
            (memory, _) =>
            {
                arrived = memory.Span.SequenceEqual(program);

                return ValueTask.CompletedTask;
            },
            token));
        Assert.True(arrived);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_program_that_does_not_fit_an_item_is_answered_as_none_and_logged()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ControlProgramPair.OpenAsync(maxMessageLength: ControlProgramPeer.MaximumLength + 1_000);

        pair.MachineSource.Held.BootProgram = new byte[ControlProgramPeer.MaximumLength + 1];

        Assert.Null(await FetchAsync(pair.Host.RequestBootProgramAsync, token));
        Assert.Equal(
            ["S8F1 asked for a program of 16777216 bytes, and a message here has room for 16777215; answering that there is none."],
            pair.MachineLog.From(LogLevel.Error));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_program_that_does_not_fit_the_link_is_answered_rather_than_waited_for()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ControlProgramPair.OpenAsync(maxMessageLength: 66_000);

        // Ten bytes of header and four of item is what the program has to leave room for.
        pair.MachineSource.Held.ExecutiveProgram = new byte[66_000 - 14];
        Assert.Equal(66_000 - 14, (await FetchAsync(pair.Host.RequestExecutiveProgramAsync, token))!.Length);

        pair.MachineSource.Held.ExecutiveProgram = new byte[66_000 - 13];
        Assert.Null(await FetchAsync(pair.Host.RequestExecutiveProgramAsync, token));
        Assert.Equal(
            ["S8F3 asked for a program of 65987 bytes, and a message here has room for 65986; answering that there is none."],
            pair.MachineLog.From(LogLevel.Error));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_program_that_is_not_binary_is_refused_and_nobody_is_given_it()
    {
        var token = TestContext.Current.CancellationToken;

        foreach (var (body, what) in new[] { (SecsItem.A("ELF"), "Ascii"), (SecsItem.U1(1, 2), "U1"), (SecsItem.L(SecsItem.B(1)), "List") })
        {
            await using var pair = await ControlProgramPair.OpenScriptedAsync(body);
            var wasRead = false;

            var refused = await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.RequestBootProgramAsync(
                (_, _) =>
                {
                    wasRead = true;

                    return ValueTask.CompletedTask;
                },
                token));

            Assert.StartsWith("S8F2 carried ", refused.Message, StringComparison.Ordinal);
            Assert.Contains(what, refused.Message, StringComparison.OrdinalIgnoreCase);
            Assert.False(wasRead);
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task A_reply_with_no_body_is_no_program()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ControlProgramPair.OpenScriptedAsync(null);

        Assert.Null(await FetchAsync(pair.Host.RequestBootProgramAsync, token));
        Assert.Null(await FetchAsync(pair.Host.RequestExecutiveProgramAsync, token));
    }

    [Fact(Timeout = 15_000)]
    public async Task The_program_is_there_until_the_reader_is_done_with_it()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ControlProgramPair.OpenAsync();
        var program = new byte[5_000];

        var isDone = false;

        Random.Shared.NextBytes(program);
        pair.MachineSource.Held.BootProgram = program;

        await pair.Host.RequestBootProgramAsync(
            async (memory, cancellation) =>
            {
                // Two more of the same size arrive meanwhile, and would be written into this one's buffer if
                // the reply had been let go of already.
                pair.MachineSource.Held.BootProgram = new byte[5_000];
                await pair.Host.RequestBootProgramAsync(Ignore, cancellation);
                await pair.Host.RequestBootProgramAsync(Ignore, cancellation);

                Assert.Equal(program, memory.ToArray());
                isDone = true;
            },
            token);

        Assert.True(isDone);
    }

    [Fact(Timeout = 15_000)]
    public async Task What_the_reader_throws_reaches_whoever_asked()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ControlProgramPair.OpenAsync();

        pair.MachineSource.Held.BootProgram = Boot;

        await Assert.ThrowsAsync<IOException>(async () => await pair.Host.RequestBootProgramAsync(
            async (_, _) =>
            {
                await Task.Yield();

                throw new IOException("the disk is full");
            },
            token));

        Assert.Equal(Boot, await FetchAsync(pair.Host.RequestBootProgramAsync, token));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_request_with_a_body_is_the_same_request()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ControlProgramPair.OpenAsync();

        pair.MachineSource.Held.BootProgram = Boot;

        using var asked = new SecsMessage(8, 1, replyExpected: true) { Item = SecsItem.A("BOOT") };
        using var reply = await pair.HostLink.SendAsync(asked, token);

        Assert.Equal(SecsItem.B(Boot), reply.Item);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_request_that_wants_no_reply_asks_the_source_for_nothing()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ControlProgramPair.OpenAsync();

        using (var posted = new SecsMessage(8, 1, replyExpected: false))
        {
            await pair.HostLink.PostAsync(posted, token);
        }

        // The one after it has been answered, so the one before it has been handled.
        await pair.Host.RequestExecutiveProgramAsync(Ignore, token);

        Assert.Equal(1, pair.MachineSource.Asked);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_message_that_is_not_one_of_the_two_is_logged_and_not_answered()
    {
        var token = TestContext.Current.CancellationToken;

        foreach (var (stream, function) in new (byte, byte)[] { (8, 5), (7, 1) })
        {
            await using var pair = await ControlProgramPair.OpenAsync(alsoRoute: (stream, function));

            using (var posted = new SecsMessage(stream, function, replyExpected: false))
            {
                await pair.HostLink.PostAsync(posted, token);
            }

            await ControlProgramPair.WaitUntilAsync(() => pair.Strangers == 1, "the handler to have been given it");

            Assert.Equal(
                [$"S{stream}F{function} reached the control program handler, which has nothing to answer it with."],
                pair.MachineLog.From(LogLevel.Warning));
            Assert.Equal(0, pair.MachineSource.Asked);
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task Null_arguments_throw()
    {
        await using var pair = await ControlProgramPair.OpenAsync();

        Assert.Throws<ArgumentNullException>("connection", () => new ControlProgramPeer(null!, pair.HostSource));
        Assert.Throws<ArgumentNullException>("source", () => new ControlProgramPeer(pair.HostLink, null!));
        await Assert.ThrowsAsync<ArgumentNullException>("read", async () => await pair.Host.RequestBootProgramAsync(null!, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentNullException>("transaction", async () => await pair.Host.HandleAsync(null!, TestContext.Current.CancellationToken));
    }

    private static ValueTask Ignore(ReadOnlyMemory<byte> program, CancellationToken cancellationToken) => ValueTask.CompletedTask;

    private static async Task<byte[]?> FetchAsync(
        Func<Func<ReadOnlyMemory<byte>, CancellationToken, ValueTask>, CancellationToken, ValueTask<bool>> request,
        CancellationToken token)
    {
        byte[]? program = null;

        var there = await request(
            (memory, _) =>
            {
                program = memory.ToArray();

                return ValueTask.CompletedTask;
            },
            token);

        Assert.Equal(there, program is not null);

        return program;
    }
}
