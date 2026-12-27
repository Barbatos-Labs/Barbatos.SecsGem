// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Gem.UnitTests;

/// <summary>
/// Null is the machine saying it does not have the thing, and a caller acts on it. So it comes from
/// the one body that says so, a zero-length one, and never from a body this end could not read.
/// </summary>
public sealed class GemNothingTests
{
    private static async Task<object?> FetchAsync(string row, SecsItem? body, bool abort = false)
    {
        var token = TestContext.Current.CancellationToken;

        await using var pair = GemPair.Start(
            programs: new GemInMemoryProcessProgramStore(),
            formatted: new GemInMemoryFormattedProcessProgramStore(),
            servicePrograms: new GemInMemoryServiceProgramStore(),
            answerEquipment: transaction => $"S{transaction.S}F{transaction.F + 1}" == row.Split(' ')[0]
                ? new SecsMessage(transaction.S, (byte)(abort ? 0 : transaction.F + 1), replyExpected: false) { Item = body }
                : null);

        await pair.OpenAsync();

        var host = pair.Host;

        return row switch
        {
            "S1F2" => await GemPair.SentAsync(host.AreYouThereAsync(token)),
            "S1F10" => await GemPair.SentAsync(host.RequestMaterialTransferStatusAsync(token)) is { IsEmpty: false } status ? status : null,
            "S2F6" => await GemPair.SentAsync(host.RequestServiceProgramAsync("SP-7", token)),
            "S2F10" => await GemPair.SentAsync(host.ReadServiceProgramResultsAsync("SP-7", token)),
            "S7F6" => await GemPair.SentAsync(host.RequestProcessProgramAsync("RECIPE-7", token)),
            "S7F6 as 7" => await GemPair.SentAsync(host.RequestProcessProgramAsync("7 ", token)),
            "S7F26" => await GemPair.SentAsync(host.RequestFormattedProcessProgramAsync("RECIPE-7", token)),
            _ => throw new ArgumentOutOfRangeException(nameof(row), row, "No such fetch."),
        };
    }

    [Theory(Timeout = 15_000)]
    [InlineData("S1F10")]
    [InlineData("S2F6")]
    [InlineData("S2F10")]
    [InlineData("S7F6")]
    [InlineData("S7F26")]
    public async Task Function_0_is_not_a_machine_that_has_nothing(string row)
    {
        _ = TestContext.Current.CancellationToken;

        // It has no body, and no body is how these rows say there is no such thing. A host asking an
        // off-line machine for a recipe was told the machine did not have it.
        var refused = await Assert.ThrowsAsync<SecsRefusedException>(() => FetchAsync(row, null, abort: true));

        Assert.Equal(SecsRefusal.Aborted, refused.Refusal);
    }

    [Fact(Timeout = 15_000)]
    public async Task S1F0_is_a_machine_that_is_off_line()
    {
        _ = TestContext.Current.CancellationToken;

        Assert.Null(await FetchAsync("S1F2", null, abort: true));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_program_under_another_name_is_not_the_one_that_was_asked_for()
    {
        _ = TestContext.Current.CancellationToken;

        // The bytes came back with nothing beside them, so a host archived one recipe as another.
        foreach (var name in new Func<SecsItem>[]
        {
            () => SecsItem.A("RECIPE-8"), () => SecsItem.U4(7), () => SecsItem.L(SecsItem.A("RECIPE-7")), () => SecsItem.F4(1.5f),
        })
        {
            var thrown = await Assert.ThrowsAsync<SecsException>(
                () => FetchAsync("S7F6", SecsItem.L(name(), SecsItem.B(1, 2))));

            Assert.Contains("'RECIPE-7'", thrown.Message, StringComparison.Ordinal);
        }

        await Assert.ThrowsAsync<SecsException>(() => FetchAsync("S7F6", SecsItem.L(SecsItem.A("RECIPE-8"), SecsItem.L())));
        await Assert.ThrowsAsync<SecsException>(() => FetchAsync("S7F6 as 7", SecsItem.L(SecsItem.U4(8), SecsItem.B(1, 2))));
        await Assert.ThrowsAsync<SecsException>(() => FetchAsync("S7F6 as 7", SecsItem.L(SecsItem.U4(7, 8), SecsItem.B(1, 2))));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_program_under_its_own_name_padded_numbered_or_left_off_is_read()
    {
        _ = TestContext.Current.CancellationToken;

        Assert.NotNull(await FetchAsync("S7F6", SecsItem.L(SecsItem.A("RECIPE-7  "), SecsItem.B(1, 2))));
        Assert.NotNull(await FetchAsync("S7F6", SecsItem.L(SecsItem.A("  "), SecsItem.B(1, 2))));
        Assert.NotNull(await FetchAsync("S7F6", SecsItem.L(SecsItem.L(), SecsItem.B(1, 2))));
        Assert.NotNull(await FetchAsync("S7F6 as 7", SecsItem.L(SecsItem.U4(7), SecsItem.B(1, 2))));
        Assert.NotNull(await FetchAsync("S7F6 as 7", SecsItem.L(SecsItem.A("7"), SecsItem.B(1, 2))));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("S1F2")]
    [InlineData("S1F10")]
    [InlineData("S2F6")]
    [InlineData("S2F10")]
    [InlineData("S7F6")]
    [InlineData("S7F26")]
    public async Task A_reply_with_nothing_in_it_is_a_machine_without_the_thing(string row)
    {
        _ = TestContext.Current.CancellationToken;

        Assert.Null(await FetchAsync(row, null));
        Assert.Null(await FetchAsync(row, SecsItem.L()));
        Assert.Null(await FetchAsync(row, SecsItem.A(string.Empty)));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("S1F2")]
    [InlineData("S1F10")]
    [InlineData("S2F6")]
    [InlineData("S7F6")]
    [InlineData("S7F26")]
    public async Task A_reply_this_host_cannot_read_is_not_a_machine_without_the_thing(string row)
    {
        _ = TestContext.Current.CancellationToken;

        foreach (var body in new[] { SecsItem.U4(7), SecsItem.L(SecsItem.A("RECIPE-7")) })
        {
            var thrown = await Assert.ThrowsAsync<SecsException>(() => FetchAsync(row, body));

            Assert.Contains(row, thrown.Message, StringComparison.Ordinal);
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task Results_in_a_list_are_not_a_program_that_has_not_run_and_any_other_item_is_an_answer()
    {
        _ = TestContext.Current.CancellationToken;

        var thrown = await Assert.ThrowsAsync<SecsException>(() => FetchAsync("S2F10", SecsItem.L(SecsItem.U4(7))));

        Assert.Contains("S2F10", thrown.Message, StringComparison.Ordinal);
        Assert.Equal(SecsItem.U4(7), await FetchAsync("S2F10", SecsItem.U4(7)));
        Assert.Equal(SecsItem.B(0), await FetchAsync("S2F10", SecsItem.B(0)));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_program_whose_body_is_in_a_format_this_host_does_not_read_is_a_program_the_machine_has()
    {
        _ = TestContext.Current.CancellationToken;

        await Assert.ThrowsAsync<SecsException>(
            () => FetchAsync("S7F6", SecsItem.L(SecsItem.A("RECIPE-7"), SecsItem.A("G0 X1"))));

        await Assert.ThrowsAsync<SecsException>(
            () => FetchAsync("S7F6", SecsItem.L(SecsItem.A("RECIPE-7"), SecsItem.L(SecsItem.B(1)))));

        // Named, and no body in it: E5's way of saying no data, one level down.
        Assert.Null(await FetchAsync("S7F6", SecsItem.L(SecsItem.A("RECIPE-7"), SecsItem.L())));

        // A program of no bytes is a program. The machine wrote the format the row uses.
        var empty = Assert.IsType<ReadOnlyMemory<byte>>(
            await FetchAsync("S7F6", SecsItem.L(SecsItem.A("RECIPE-7"), SecsItem.B())));

        Assert.True(empty.IsEmpty);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_formatted_program_in_a_flavour_this_host_does_not_represent_is_a_program_the_machine_has()
    {
        _ = TestContext.Current.CancellationToken;

        // CCODE as text, which S7F36 throws for too.
        var body = SecsItem.L(
            SecsItem.A("RECIPE-7"),
            SecsItem.A("ETCH-300"),
            SecsItem.A("1.0"),
            SecsItem.L(SecsItem.L(SecsItem.A("RAMP"), SecsItem.L())));

        await Assert.ThrowsAsync<SecsException>(() => FetchAsync("S7F26", body));
    }

    [Fact(Timeout = 15_000)]
    public async Task One_port_status_that_is_no_byte_is_not_a_port_that_is_not_there()
    {
        _ = TestContext.Current.CancellationToken;

        foreach (var status in new Func<SecsItem>[]
        {
            () => SecsItem.A("Idle"), () => SecsItem.U4(300), () => SecsItem.B(1, 2), () => SecsItem.L(SecsItem.B(1)),
        })
        {
            await Assert.ThrowsAsync<SecsException>(() => FetchAsync("S1F10", SecsItem.L(status(), SecsItem.B(1))));
            await Assert.ThrowsAsync<SecsException>(() => FetchAsync("S1F10", SecsItem.L(SecsItem.B(1), status())));
        }

        await Assert.ThrowsAsync<SecsException>(
            () => FetchAsync("S1F10", SecsItem.L(SecsItem.B(1), SecsItem.B(1), SecsItem.B(1))));

        // Zero-length is a port that the machine does not have, and U1 is a sender that is not strict.
        Assert.Equal(
            new GemMaterialTransferStatus(null, GemOutputPortStatus.Idle),
            await FetchAsync("S1F10", SecsItem.L(SecsItem.L(), SecsItem.U1(1))));
    }
}
