// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Buffers;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Gem.UnitTests;

/// <summary>
/// The rest of stream 2, driven end to end: service programs, a request to start processing, and the
/// multi-block inquire.
/// </summary>
/// <remarks>
/// <strong>The service program family is not a second flavour of stream 7.</strong> A recipe can be
/// sent, fetched, verified and deleted; a service program can be <em>run</em>, and a host reads back
/// what it produced. S2F7 and S2F9 have no stream 7 equivalent.
/// </remarks>
public class GemStream2Tests
{
    private static void Model(GemEquipmentModelBuilder builder) => GemLink.DefaultModel(builder);

    private static byte[] Spd(string program) => System.Text.Encoding.UTF8.GetBytes(program);

    private static byte[]? Bytes(ReadOnlyMemory<byte>? program) => program?.ToArray();

    private static GemServiceProgramRun Completed(SecsItem results)
    {
        using (results)
        {
            return GemServiceProgramRun.Completed(results);
        }
    }

    private static GemPair StartWithPrograms(
        out GemInMemoryServiceProgramStore store,
        RecordingLogger<GemEquipment>? logger = null)
    {
        store = new GemInMemoryServiceProgramStore();
        return GemPair.Start(Model, servicePrograms: store);
    }

    // ----------------------------------------------------------------- the service program family

    [Fact(Timeout = 15_000)]
    public async Task The_inquire_grants_and_the_send_files_the_program_under_what_it_granted()
    {
        await using var pair = StartWithPrograms(out _);
        await pair.OpenAsync();

        Assert.Equal(
            GemGrant.Accepted,
            await GemPair.SentAsync(pair.Host.InquireServiceProgramAsync("SP-7", 7, GemPair.Token)));

        var sent = await GemPair.SentAsync(pair.Host.SendServiceProgramAsync(Spd("PRINT 1"), GemPair.Token));

        Assert.Equal(GemServiceProgramAcknowledgement.Accepted, sent);

        // S2F3 carries no SPID, so this is the whole proof that the handshake correlated: the
        // program came back under the identifier the inquire named.
        Assert.Equal(
            Spd("PRINT 1"),
            Bytes(await GemPair.SentAsync(pair.Host.RequestServiceProgramAsync("SP-7", GemPair.Token))));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_send_with_no_inquire_before_it_is_refused_and_the_log_says_why()
    {
        var log = new RecordingLogger<GemEquipment>();
        var store = new GemInMemoryServiceProgramStore();

        await using var link = GemLink.Start(Model, logger: log, servicePrograms: store);

        await link.SelectAsync();
        using (await link.EstablishAsync())
        {
        }

        using var send = new SecsMessage(2, 3, replyExpected: true)
        {
            Name = "ServiceProgramSend",
            Item = SecsItem.B(Spd("PRINT 1")).Named("SPD"),
        };

        using var reply = await link.RequestAsync(send);

        // SPAACK 1, and nothing stored. The refusal is the only thing the row can say, so the
        // reason lives in the log - which is why this asserts the log and not only the byte.
        Assert.Equal(2, reply.S);
        Assert.Equal(4, reply.F);
        Assert.Equal(SecsItem.B(1), reply.Item);
        Assert.Empty(await store.ListAsync(GemLink.Token));

        Assert.Contains(
            log.From(LogLevel.Warning),
            message => message.Contains("S2F3", StringComparison.Ordinal)
                && message.Contains("no S2F1", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task One_inquire_grants_one_send_and_the_second_is_refused()
    {
        await using var pair = StartWithPrograms(out var store);
        await pair.OpenAsync();

        await GemPair.SentAsync(pair.Host.InquireServiceProgramAsync("SP-7", 7, GemPair.Token));

        Assert.Equal(
            GemServiceProgramAcknowledgement.Accepted,
            await GemPair.SentAsync(pair.Host.SendServiceProgramAsync(Spd("ONE"), GemPair.Token)));

        // The grant is consumed, not held: the handshake is per transfer, so a second send with no
        // second inquire has nothing to file itself under.
        Assert.Equal(
            GemServiceProgramAcknowledgement.Error,
            await GemPair.SentAsync(pair.Host.SendServiceProgramAsync(Spd("TWO"), GemPair.Token)));

        Assert.Equal(Spd("ONE"), Bytes(await store.LoadAsync("SP-7", GemPair.Token)));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_refused_inquire_means_the_send_never_reaches_the_store()
    {
        // Written first with an in-memory store whose MaxLength refused both the inquire and the
        // save, and a control that granted the SPID anyway found nothing: the send was refused by
        // the store rather than by the missing grant, so the test could not tell the two apart.
        // This store refuses the inquire and would happily take the save, which is what makes the
        // claim checkable.
        var store = new CountingStore { Grant = GemGrant.NoSpace };

        await using var pair = GemPair.Start(Model, servicePrograms: store);
        await pair.OpenAsync();

        Assert.Equal(
            GemGrant.NoSpace,
            await GemPair.SentAsync(pair.Host.InquireServiceProgramAsync("SP-7", 9_000, GemPair.Token)));

        Assert.Equal(
            GemServiceProgramAcknowledgement.Error,
            await GemPair.SentAsync(pair.Host.SendServiceProgramAsync(Spd("LONGER"), GemPair.Token)));

        // The point: the equipment refused it on its own, without asking.
        Assert.Equal(0, store.Saves);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_program_the_machine_does_not_have_comes_back_as_nothing()
    {
        await using var pair = StartWithPrograms(out _);
        await pair.OpenAsync();

        // A zero-length SPD, read as null: the row carries no acknowledgement to put a refusal in.
        Assert.Null(await GemPair.SentAsync(pair.Host.RequestServiceProgramAsync("NOT-HERE", GemPair.Token)));
        Assert.Null(await GemPair.SentAsync(pair.Host.ReadServiceProgramResultsAsync("NOT-HERE", GemPair.Token)));
    }

    [Fact(Timeout = 15_000)]
    public async Task Running_a_program_produces_results_a_host_can_read_back()
    {
        var store = new GemInMemoryServiceProgramStore
        {
            Run = (id, program) =>
            {
                using var results = SecsItem.A($"ran {id}: {program.Length} bytes");
                return GemServiceProgramRun.Completed(results);
            },
        };

        await using var pair = GemPair.Start(Model, servicePrograms: store);
        await pair.OpenAsync();

        await GemPair.SentAsync(pair.Host.InquireServiceProgramAsync("SP-7", 7, GemPair.Token));
        await GemPair.SentAsync(pair.Host.SendServiceProgramAsync(Spd("PRINT 1"), GemPair.Token));

        Assert.Equal(
            GemServiceProgramRunAcknowledgement.Accepted,
            await GemPair.SentAsync(pair.Host.RunServiceProgramAsync("SP-7", GemPair.Token)));

        // S2F7 and S2F9 are the two rows stream 7 has no equivalent of, and this is them working
        // as a pair: accepted means it started, and the results are a separate question. Asked
        // twice, because a store that handed over the one item it kept would have nothing the
        // second time.
        for (var asked = 0; asked < 2; asked++)
        {
            using var results = await GemPair.SentAsync(pair.Host.ReadServiceProgramResultsAsync("SP-7", GemPair.Token));

            Assert.Equal(SecsItem.A("ran SP-7: 7 bytes"), results);
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task A_store_that_was_not_told_how_to_run_a_program_refuses_to_run_one()
    {
        await using var pair = StartWithPrograms(out _);
        await pair.OpenAsync();

        await GemPair.SentAsync(pair.Host.InquireServiceProgramAsync("SP-7", 7, GemPair.Token));
        await GemPair.SentAsync(pair.Host.SendServiceProgramAsync(Spd("PRINT 1"), GemPair.Token));

        // The default, left alone. Nothing in memory can run anything, and an acceptance would tell
        // a host a program had started when nothing had. Not Busy either, which a host retries.
        Assert.Equal(
            GemServiceProgramRunAcknowledgement.InvalidData,
            await GemPair.SentAsync(pair.Host.RunServiceProgramAsync("SP-7", GemPair.Token)));

        Assert.Equal(
            GemServiceProgramRunAcknowledgement.NoSuchProgram,
            await GemPair.SentAsync(pair.Host.RunServiceProgramAsync("NOT-HERE", GemPair.Token)));

        Assert.Null(await GemPair.SentAsync(pair.Host.ReadServiceProgramResultsAsync("SP-7", GemPair.Token)));
    }

    [Fact(Timeout = 15_000)]
    public async Task Replacing_a_program_discards_the_results_of_the_one_it_replaced()
    {
        var store = new GemInMemoryServiceProgramStore { Run = (_, program) => Completed(SecsItem.B(program.ToArray())) };

        await using var pair = GemPair.Start(Model, servicePrograms: store);
        await pair.OpenAsync();

        await GemPair.SentAsync(pair.Host.InquireServiceProgramAsync("SP-7", 3, GemPair.Token));
        await GemPair.SentAsync(pair.Host.SendServiceProgramAsync(Spd("OLD"), GemPair.Token));
        await GemPair.SentAsync(pair.Host.RunServiceProgramAsync("SP-7", GemPair.Token));

        using (var old = await GemPair.SentAsync(pair.Host.ReadServiceProgramResultsAsync("SP-7", GemPair.Token)))
        {
            Assert.Equal(SecsItem.B(Spd("OLD")), old);
        }

        await GemPair.SentAsync(pair.Host.InquireServiceProgramAsync("SP-7", 3, GemPair.Token));
        await GemPair.SentAsync(pair.Host.SendServiceProgramAsync(Spd("NEW"), GemPair.Token));

        // Whatever the old program produced is not this one's output. Leaving it would answer S2F9
        // with the results of code that is no longer on the machine.
        Assert.Null(await GemPair.SentAsync(pair.Host.ReadServiceProgramResultsAsync("SP-7", GemPair.Token)));
    }

    [Fact(Timeout = 15_000)]
    public async Task The_directory_lists_every_identifier_the_store_holds()
    {
        await using var pair = StartWithPrograms(out _);
        await pair.OpenAsync();

        foreach (var id in (string[])["C", "A", "7"])
        {
            await GemPair.SentAsync(pair.Host.InquireServiceProgramAsync(id, 1, GemPair.Token));
            await GemPair.SentAsync(pair.Host.SendServiceProgramAsync(Spd("X"), GemPair.Token));
        }

        var listed = await GemPair.SentAsync(pair.Host.ListServiceProgramsAsync(GemPair.Token));

        Assert.Equal<string[]>(["7", "A", "C"], [.. listed.Order(StringComparer.Ordinal)]);
    }

    [Fact(Timeout = 15_000)]
    public async Task The_program_travels_exactly_as_it_was_given()
    {
        await using var pair = StartWithPrograms(out _);
        await pair.OpenAsync();

        // Bytes that are not text in any encoding, with a trailing space nothing may trim.
        byte[] program = [0x00, 0xFF, 0xC3, 0x28, 0x0A, 0x20];

        await GemPair.SentAsync(pair.Host.InquireServiceProgramAsync("SP-7", program.Length, GemPair.Token));
        await GemPair.SentAsync(pair.Host.SendServiceProgramAsync(program, GemPair.Token));

        Assert.Equal(program, Bytes(await GemPair.SentAsync(pair.Host.RequestServiceProgramAsync("SP-7", GemPair.Token))));
    }

    [Fact(Timeout = 15_000)]
    public async Task Results_come_back_in_the_format_the_program_produced_them_in_and_are_the_callers()
    {
        // SPR is any single item. Two of these are arrays over 1024 bytes, which the codec decodes
        // into pooled memory: handed over uncopied, they would belong to a reply that has gone.
        const int Borrowed = 4_096;

        byte[] first = [.. Enumerable.Repeat((byte)1, Borrowed)];
        byte[] second = [.. Enumerable.Repeat((byte)2, Borrowed)];

        var store = new GemInMemoryServiceProgramStore
        {
            Run = (id, _) => Completed(id switch
            {
                "FIRST" => SecsItem.B(first),
                "SECOND" => SecsItem.B(second),
                "SAMPLES" => SecsItem.F8(0.5d, 1.5d),
                "PASS" => SecsItem.Boolean(true),
                _ => SecsItem.A(string.Empty),
            }),
        };

        foreach (var id in (string[])["FIRST", "SECOND", "SAMPLES", "PASS", "NOTHING"])
        {
            await store.SaveAsync(id, Spd("X"), GemPair.Token);
            Assert.Equal(GemServiceProgramRunAcknowledgement.Accepted, await store.RunAsync(id, GemPair.Token));
        }

        await using var pair = GemPair.Start(Model, servicePrograms: store);
        await pair.OpenAsync();

        using var samples = await GemPair.SentAsync(pair.Host.ReadServiceProgramResultsAsync("SAMPLES", GemPair.Token));
        using var one = await GemPair.SentAsync(pair.Host.ReadServiceProgramResultsAsync("FIRST", GemPair.Token));
        using var two = await GemPair.SentAsync(pair.Host.ReadServiceProgramResultsAsync("SECOND", GemPair.Token));
        using var pass = await GemPair.SentAsync(pair.Host.ReadServiceProgramResultsAsync("PASS", GemPair.Token));

        // Every buffer of that size the pool will give out, written over. What the next message to
        // arrive does by chance, done on purpose.
        byte[][] rented = [.. Enumerable.Range(0, 64).Select(static _ => ArrayPool<byte>.Shared.Rent(Borrowed))];

        foreach (var buffer in rented)
        {
            buffer.AsSpan().Fill((byte)'z');
        }

        foreach (var buffer in rented)
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }

        Assert.Equal(first, one!.GetSpan<byte>().ToArray());
        Assert.Equal(second, two!.GetSpan<byte>().ToArray());
        Assert.Equal(SecsItem.F8(0.5d, 1.5d), samples);
        Assert.Equal(SecsItem.Boolean(true), pass);

        // Ran and produced nothing: the row has no way to say that and "has not run" apart.
        Assert.Null(await GemPair.SentAsync(pair.Host.ReadServiceProgramResultsAsync("NOTHING", GemPair.Token)));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_store_keeps_its_own_copy_of_a_program()
    {
        var store = new GemInMemoryServiceProgramStore();
        var program = Spd("PRINT 1");

        await store.SaveAsync("SP-7", program, GemPair.Token);
        program.AsSpan().Clear();

        // The bytes belong to the message that brought them, and that is gone by now.
        Assert.Equal(Spd("PRINT 1"), Bytes(await store.LoadAsync("SP-7", GemPair.Token)));
    }

    [Fact(Timeout = 15_000)]
    public void Results_are_never_a_list_and_a_refusal_is_never_an_acceptance()
    {
        _ = TestContext.Current.CancellationToken;

        Assert.Throws<ArgumentException>(() => GemServiceProgramRun.Completed(SecsItem.L(SecsItem.U4(1))));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => GemServiceProgramRun.Refuse(GemServiceProgramRunAcknowledgement.Accepted));

        Assert.Null(GemServiceProgramRun.Completed().ReadResults());
        Assert.True(GemServiceProgramRun.Completed().IsAccepted);

        var busy = GemServiceProgramRun.Refuse(GemServiceProgramRunAcknowledgement.Busy);

        Assert.False(busy.IsAccepted);
        Assert.Equal(GemServiceProgramRunAcknowledgement.Busy, busy.Acknowledgement);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_program_that_is_empty_or_is_not_binary_is_refused_and_not_stored(bool text)
    {
        var store = new CountingStore();
        var log = new RecordingLogger<GemEquipment>();

        await using var link = GemLink.Start(Model, logger: log, servicePrograms: store);
        await link.OpenAsync();

        using (var inquire = await link.RequestAsync(new SecsMessage(2, 1, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.A("SP-7"), SecsItem.U4(7u)),
        }))
        {
            Assert.Equal(SecsItem.B(0), inquire.Item);
        }

        using var reply = await link.RequestAsync(new SecsMessage(2, 3, replyExpected: true)
        {
            Item = text ? SecsItem.A("PRINT 1") : SecsItem.B(),
        });

        // An empty one that was stored would come back from S2F5 as "no such program".
        Assert.Equal(SecsItem.B(1), reply.Item);
        Assert.Equal(0, store.Saves);
        Assert.Contains(
            log.From(LogLevel.Warning),
            message => message.Contains("S2F3 did not carry a program", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_program_whose_name_is_empty_is_still_a_program()
    {
        await using var pair = StartWithPrograms(out _);
        await pair.OpenAsync();

        // An empty name is a real name, so it cannot be what "nothing granted" looks like.
        await GemPair.SentAsync(pair.Host.InquireServiceProgramAsync(string.Empty, 1, GemPair.Token));

        Assert.Equal(
            GemServiceProgramAcknowledgement.Accepted,
            await GemPair.SentAsync(pair.Host.SendServiceProgramAsync(Spd("X"), GemPair.Token)));

        Assert.Equal([string.Empty], await GemPair.SentAsync(pair.Host.ListServiceProgramsAsync(GemPair.Token)));
    }

    // ----------------------------------------------------------------- S2F27

    [Fact(Timeout = 15_000)]
    public async Task Initiate_processing_refuses_by_default_and_hands_the_machine_all_three_fields()
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        // The delegate's own default. Starting processing is the machine doing something, and a
        // machine that has not been told how to start a job cannot start one.
        Assert.Equal(
            GemRemoteCommandAcknowledgement.CannotPerformNow,
            await GemPair.SentAsync(pair.Host.InitiateProcessingAsync("RECIPE-1", cancellationToken: GemPair.Token)));

        GemProcessingRequest? asked = null;

        pair.Equipment.AnswerInitiateProcessing = request =>
        {
            asked = request;
            return request.ProgramId == "RECIPE-1"
                ? GemRemoteCommandAcknowledgement.Performed
                : GemRemoteCommandAcknowledgement.DoesNotExist;
        };

        Assert.Equal(
            GemRemoteCommandAcknowledgement.Performed,
            await GemPair.SentAsync(pair.Host.InitiateProcessingAsync("RECIPE-1", 2, ["LOT-1.01", "LOT-1.02"], GemPair.Token)));

        Assert.NotNull(asked);
        Assert.Equal((byte)2, asked.Location);
        Assert.Equal("RECIPE-1", asked.ProgramId);
        Assert.Equal(["LOT-1.01", "LOT-1.02"], asked.Materials);

        Assert.Equal(
            GemRemoteCommandAcknowledgement.DoesNotExist,
            await GemPair.SentAsync(pair.Host.InitiateProcessingAsync("NOT-HERE", cancellationToken: GemPair.Token)));

        // Neither field given: an empty LOC is a place left to the machine, and is not place nought.
        Assert.Null(asked.Location);
        Assert.Empty(asked.Materials);

        // Padding goes on the way in, which this library's own host never sends.
        using var padded = new SecsMessage(2, 27, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.B(0), SecsItem.A("RECIPE-1    "), SecsItem.L(SecsItem.A("LOT-2.01  "))),
        };

        using var reply = await pair.AskEquipmentAsync(padded);

        Assert.Equal("RECIPE-1", asked.ProgramId);
        Assert.Equal((byte)0, asked.Location);
        Assert.Equal(["LOT-2.01"], asked.Materials);
        Assert.Equal(SecsItem.U1(0), reply.Item);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("a bare PPID")]
    [InlineData("two fields")]
    [InlineData("a LOC that is text")]
    [InlineData("a LOC of two bytes")]
    [InlineData("a PPID that is a number")]
    [InlineData("a MID that is a number")]
    [InlineData("a bare MID")]
    public async Task A_request_to_start_processing_with_a_field_that_cannot_be_read_starts_nothing(string what)
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        var started = 0;

        pair.Equipment.AnswerInitiateProcessing = _ =>
        {
            started++;
            return GemRemoteCommandAcknowledgement.Performed;
        };

        using var request = new SecsMessage(2, 27, replyExpected: true)
        {
            Item = what switch
            {
                "a bare PPID" => SecsItem.A("RECIPE-1"),
                "two fields" => SecsItem.L(SecsItem.B(1), SecsItem.A("RECIPE-1")),
                "a LOC that is text" => SecsItem.L(SecsItem.A("left"), SecsItem.A("RECIPE-1"), SecsItem.L()),
                "a LOC of two bytes" => SecsItem.L(SecsItem.B(1, 2), SecsItem.A("RECIPE-1"), SecsItem.L()),
                "a PPID that is a number" => SecsItem.L(SecsItem.B(1), SecsItem.U4(7), SecsItem.L()),

                // One good wafer and one unreadable: starting on the first alone would leave the
                // host believing the second was in process.
                "a MID that is a number" => SecsItem.L(SecsItem.B(1), SecsItem.A("RECIPE-1"), SecsItem.L(SecsItem.A("W1"), SecsItem.U4(2))),
                _ => SecsItem.L(SecsItem.B(1), SecsItem.A("RECIPE-1"), SecsItem.A("W1")),
            },
        };

        using var reply = await pair.AskEquipmentAsync(request);

        Assert.Equal(SecsItem.U1((byte)GemRemoteCommandAcknowledgement.CannotPerformNow), reply.Item);
        Assert.Equal(0, started);
    }

    // ----------------------------------------------------------------- S2F39

    [Fact(Timeout = 15_000)]
    public async Task The_multi_block_inquire_grants_by_default_and_can_be_refused()
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        // Granted unless the machine says otherwise, which is the same way round as the host's
        // side of S6F5: a handshake whose only purpose is to let this end refuse should not refuse
        // by silence.
        Assert.Equal(
            GemGrant.Accepted,
            await GemPair.SentAsync(pair.Host.InquireMultiBlockAsync(41, 70_000, GemPair.Token)));

        (uint Data, uint Length) asked = default;

        pair.Equipment.AnswerMultiBlockInquiry = (dataId, length) =>
        {
            asked = (dataId, length);
            return length > 1_000 ? GemGrant.NoSpace : GemGrant.Accepted;
        };

        Assert.Equal(
            GemGrant.NoSpace,
            await GemPair.SentAsync(pair.Host.InquireMultiBlockAsync(41, 70_000, GemPair.Token)));

        Assert.Equal((41u, 70_000u), asked);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_malformed_inquire_is_refused_as_invalid_rather_than_as_busy()
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        using var malformed = new SecsMessage(2, 39, replyExpected: true)
        {
            Name = "MultiBlockInquire",
            Item = SecsItem.A("not a DATAID and a DATALENGTH"),
        };

        using var reply = await pair.AskEquipmentAsync(malformed);

        // DuplicateOrInvalid is the one code GRANT has that GRANT6 has not, and it is the only one
        // of the four that fits a body this end could not read. Answering Busy would tell a host
        // to try the same malformed message again.
        Assert.Equal(2, reply.S);
        Assert.Equal(40, reply.F);
        Assert.Equal(SecsItem.B((byte)GemGrant.DuplicateOrInvalid), reply.Item);
    }

    [Fact(Timeout = 15_000)]
    public async Task Every_service_program_reply_comes_back_on_the_function_the_reference_pairs_it_with()
    {
        // The connection matches a reply by its system bytes and never by its function, so a
        // handler answering on the wrong one comes back through GemHost looking perfectly correct.
        // Only a frame can see it, which is a lesson this suite has learned twice.
        await using var pair = StartWithPrograms(out _);
        await pair.OpenAsync();

        (byte Primary, byte Secondary, SecsItem Body)[] rows =
        [
            (1, 2, SecsItem.L(SecsItem.A("SP-7").Named("SPID"), SecsItem.U4(1u).Named("LENGTH"))),
            (3, 4, SecsItem.B(1).Named("SPD")),
            (5, 6, SecsItem.A("SP-7").Named("SPID")),
            (7, 8, SecsItem.A("SP-7").Named("SPID")),
            (9, 10, SecsItem.A("SP-7").Named("SPID")),
            (11, 12, SecsItem.L()),
        ];

        foreach (var (primary, secondary, body) in rows)
        {
            using var request = new SecsMessage(2, primary, replyExpected: true) { Item = body };
            using var reply = await pair.AskEquipmentAsync(request);

            Assert.Equal(2, reply.S);
            Assert.Equal(secondary, reply.F);
        }
    }

    /// <summary>A store that answers whatever it is told to and counts what it was asked.</summary>
    /// <remarks>
    /// Earned by a control: a store that refuses an inquire <em>and</em> the save that follows
    /// cannot show which of the two refused, so the equipment's own guard was untested.
    /// </remarks>
    private sealed class CountingStore : IGemServiceProgramStore
    {
        private readonly GemInMemoryServiceProgramStore _inner = new();

        public GemGrant Grant { get; set; } = GemGrant.Accepted;

        public int Saves { get; private set; }

        public ValueTask<GemGrant> InquireAsync(string id, int length, CancellationToken cancellationToken)
            => ValueTask.FromResult(Grant);

        public ValueTask<GemServiceProgramAcknowledgement> SaveAsync(
            string id,
            ReadOnlyMemory<byte> program,
            CancellationToken cancellationToken)
        {
            Saves++;
            return _inner.SaveAsync(id, program, cancellationToken);
        }

        public ValueTask<ReadOnlyMemory<byte>?> LoadAsync(string id, CancellationToken cancellationToken)
            => _inner.LoadAsync(id, cancellationToken);

        public ValueTask<GemServiceProgramRunAcknowledgement> RunAsync(string id, CancellationToken cancellationToken)
            => _inner.RunAsync(id, cancellationToken);

        public ValueTask<SecsItem?> ResultsAsync(string id, CancellationToken cancellationToken)
            => _inner.ResultsAsync(id, cancellationToken);

        public ValueTask<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken)
            => _inner.ListAsync(cancellationToken);
    }
}
