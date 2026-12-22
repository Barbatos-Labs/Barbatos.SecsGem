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
    private static async Task<object?> FetchAsync(string row, SecsItem? body)
    {
        var token = TestContext.Current.CancellationToken;

        await using var pair = GemPair.Start(
            programs: new GemInMemoryProcessProgramStore(),
            formatted: new GemInMemoryFormattedProcessProgramStore(),
            servicePrograms: new GemInMemoryServiceProgramStore(),
            answerEquipment: transaction => $"S{transaction.S}F{transaction.F + 1}" == row
                ? new SecsMessage(transaction.S, (byte)(transaction.F + 1), replyExpected: false) { Item = body }
                : null);

        await pair.OpenAsync();

        var host = pair.Host;

        return row switch
        {
            "S1F2" => await GemPair.SentAsync(host.AreYouThereAsync(token)),
            "S1F10" => await GemPair.SentAsync(host.RequestMaterialTransferStatusAsync(token)) is { IsEmpty: false } status ? status : null,
            "S2F6" => await GemPair.SentAsync(host.RequestServiceProgramAsync(7, token)),
            "S2F10" => await GemPair.SentAsync(host.ReadServiceProgramResultsAsync(7, token)),
            "S7F6" => await GemPair.SentAsync(host.RequestProcessProgramAsync("RECIPE-7", token)),
            "S7F26" => await GemPair.SentAsync(host.RequestFormattedProcessProgramAsync("RECIPE-7", token)),
            _ => throw new ArgumentOutOfRangeException(nameof(row), row, "No such fetch."),
        };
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
    [InlineData("S2F10")]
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
    public async Task One_port_status_that_is_not_text_is_not_a_port_with_nothing_to_report()
    {
        _ = TestContext.Current.CancellationToken;

        await Assert.ThrowsAsync<SecsException>(
            () => FetchAsync("S1F10", SecsItem.L(SecsItem.U1(3), SecsItem.A("Idle"))));

        await Assert.ThrowsAsync<SecsException>(
            () => FetchAsync("S1F10", SecsItem.L(SecsItem.A("Idle"), SecsItem.L(SecsItem.U1(3)))));

        // Zero-length, either way round, is a port with nothing to report.
        Assert.Equal(
            new GemMaterialTransferStatus(string.Empty, "Idle"),
            await FetchAsync("S1F10", SecsItem.L(SecsItem.L(), SecsItem.L(SecsItem.A("Idle")))));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_notice_answered_without_a_code_was_answered()
    {
        var token = TestContext.Current.CancellationToken;

        await using var link = GemLink.Start(programs: new GemInMemoryProcessProgramStore());
        await link.OpenAsync();

        var sent = link.Equipment.NotifyProgramChangedAsync("RECIPE-7", token).AsTask();

        using var notice = await link.ReceiveAsync(body: SecsItem.L());

        // Null is "there was nobody to tell", and somebody answered this one.
        Assert.Equal(GemProcessProgramAcknowledgement.Other, await sent.WaitAsync(TimeSpan.FromSeconds(5), token));
    }
}
