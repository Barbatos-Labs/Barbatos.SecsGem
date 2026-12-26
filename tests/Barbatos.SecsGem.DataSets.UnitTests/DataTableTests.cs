// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.Objects;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.DataSets.UnitTests;

/// <summary>The tables of S13F11 to F16.</summary>
public sealed class DataTableTests
{
    [Fact(Timeout = 15_000)]
    public async Task A_table_goes_there_and_back()
    {
        var token = TestContext.Current.CancellationToken;
        var tables = new Tables();
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup { Tables = tables });

        var sent = await pair.HostTables.SendAsync(
            new DataTableTransfer
            {
                DataId = 7,
                ObjectSpecification = "Equipment:E1",
                Command = DataTableCommand.ReplaceRows,
                Table = Slots(),
            },
            token);

        Assert.True(sent.IsAccepted);
        Assert.Empty(sent.Errors);
        Assert.Equal("7 Equipment:E1 ReplaceRows Slots/T1 [NumRows=2] Slot,Id 1,W1|2", tables.Seen.Single());

        var read = string.Empty;
        var got = await pair.HostTables.RequestAsync(
            new DataTableRequest
            {
                DataId = 8,
                ObjectSpecification = "Equipment:E1",
                Type = "Slots",
                Id = "T1",
                Command = DataTableCommand.AppendColumns,
                Columns = ["Slot", "Id"],
                Keys = [SecsItem.U1(1), SecsItem.A("x")],
            },
            table => read = Print(table),
            token);

        Assert.True(got.IsAccepted);
        Assert.Equal("Slots/T1 [NumRows=2] Slot,Id 1,W1|2", read);
        Assert.Equal("8 Equipment:E1 AppendColumns Slots/T1 Slot,Id 1,x", tables.Seen.Last());

        Assert.Equal(ObjectServiceGrant.NoSpace, await pair.HostTables.InquireAsync(9, 100, "Equipment:E1", token));
        Assert.Equal("9 Equipment:E1 100", tables.Seen.Last());

        // Refused with a reason, so that every field has been filled at least once.
        tables.Refusal = new ServiceError(ServiceErrorCodes.UnknownObjectInstance, "No such table.");

        var refused = await pair.HostTables.SendAsync(new DataTableTransfer { Table = Slots() }, token);
        var called = false;
        var none = await pair.HostTables.RequestAsync(new DataTableRequest { Type = "X", Id = "Y" }, _ => called = true, token);

        Assert.All([refused, none], static reply =>
        {
            Assert.False(reply.IsAccepted);
            Assert.Equal((3u, "No such table."), (Assert.Single(reply.Errors).Code, reply.Errors[0].Text));
        });
        Assert.False(called);

        Assert.Empty(pair.Witness.Mismatches);
        Assert.Empty(pair.Witness.NeverFilled);
        Assert.Empty(pair.Witness.EmptyInAnotherFormat);
        Assert.Equal([11, 12, 13, 14, 15, 16], pair.Witness.Seen.Select(static one => (int)one.Function).Distinct().Order());
    }

    public static TheoryData<string, SecsItem?, string> UnreadableTransfers => new()
    {
        { "nothing", null, "the message" },
        { "a field short", Transfer(rows: null), "the message" },
        { "an owner that is no text", Transfer(owner: SecsItem.U4(1)), "OBJSPEC" },
        { "a type that is no text", Transfer(type: SecsItem.U4(1)), "TBLTYP" },
        { "an identifier that is no text", Transfer(id: SecsItem.U4(1)), "TBLID" },
        { "a command there is not", Transfer(command: SecsItem.U1(5)), "TBLCMD" },
        { "a command nobody gave", Transfer(command: SecsItem.U1()), "TBLCMD" },
        { "attributes outside a list", Transfer(attributes: SecsItem.A("x")), "ATTRID" },
        { "an attribute of one", Transfer(attributes: SecsItem.L(SecsItem.L(SecsItem.A("x")))), "ATTRID" },
        { "an attribute with no name", Transfer(attributes: SecsItem.L(SecsItem.L(SecsItem.Boolean(true), SecsItem.A("x")))), "ATTRID" },
        { "columns outside a list", Transfer(columns: SecsItem.A("x")), "COLHDR" },
        { "a header that is no text", Transfer(columns: SecsItem.L(SecsItem.A("x"), SecsItem.U4(1))), "COLHDR" },
        { "rows outside a list", Transfer(rows: SecsItem.A("x")), "TBLELT" },
        { "a row outside a list", Transfer(rows: SecsItem.L(SecsItem.L(SecsItem.A("x")), SecsItem.A("x"))), "TBLELT" },
    };

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(UnreadableTransfers))]
    public async Task A_table_nobody_can_read_is_refused_and_reaches_nobody(string what, SecsItem? body, string field)
    {
        var token = TestContext.Current.CancellationToken;
        var tables = new Tables();
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup { Tables = tables });

        using var reply = await pair.SendAsync(13, 13, body, token);

        Assert.True(reply.Item![0].FirstValue<byte>() == 1, what);
        Assert.Equal($"{field} could not be read.", reply.Item[1][0][1].GetString());
        Assert.Equal(12u, reply.Item[1][0][0].FirstValue<uint>());
        Assert.Empty(tables.Seen);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_question_nobody_can_read_is_not_a_question_for_everything()
    {
        var token = TestContext.Current.CancellationToken;
        var tables = new Tables();
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup { Tables = tables });

        foreach (var (body, field) in new (SecsItem?, string)[]
        {
            (null, "the message"),
            (Request(command: SecsItem.U1(5)), "TBLCMD"),
            (Request(columns: SecsItem.A("x")), "COLHDR"),
            (Request(columns: SecsItem.L(SecsItem.U4(1))), "COLHDR"),
            (Request(keys: SecsItem.U4(1)), "TBLELT"),
        })
        {
            using var reply = await pair.SendAsync(13, 15, body, token);

            Assert.Equal(1, reply.Item![5][0].FirstValue<byte>());
            Assert.Equal($"{field} could not be read.", reply.Item[5][1][0][1].GetString());
            Assert.Equal(body is null ? ("", "") : ("T", "I"), (reply.Item[0].GetString(), reply.Item[1].GetString()));
        }

        Assert.Empty(tables.Seen);

        // What the message's own number is makes no difference to anything here.
        using var named = await pair.SendAsync(13, 15, Request(dataId: SecsItem.A("mine")), token);
        Assert.Equal(0, named.Item![5][0].FirstValue<byte>());
        Assert.StartsWith("- ", tables.Seen.Single(), StringComparison.Ordinal);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_inquiry_nobody_can_read_is_granted_nothing()
    {
        var token = TestContext.Current.CancellationToken;
        var tables = new Tables();
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup { Tables = tables });

        foreach (var body in new[]
        {
            null,
            SecsItem.L(SecsItem.U4(1), SecsItem.A("")),
            SecsItem.L(SecsItem.U4(), SecsItem.A(""), SecsItem.U4(1)),
            SecsItem.L(SecsItem.U4(1), SecsItem.U4(1), SecsItem.U4(1)),
            SecsItem.L(SecsItem.U4(1), SecsItem.A(""), SecsItem.A("1")),
        })
        {
            using var reply = await pair.SendAsync(13, 11, body, token);
            Assert.Equal(3, reply.Item!.FirstValue<byte>());
        }

        Assert.Empty(tables.Seen);
        Assert.Equal(5, pair.TableLog.From(LogLevel.Warning).Count);
    }

    [Fact(Timeout = 15_000)]
    public async Task Tables_that_fail_are_answered_for()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup { Tables = new Tables { Throws = true } });

        Assert.Equal(ObjectServiceGrant.Busy, await pair.HostTables.InquireAsync(1, 1, cancellationToken: token));

        var sent = await pair.HostTables.SendAsync(new DataTableTransfer { Table = Slots() }, token);
        var got = await pair.HostTables.RequestAsync(new DataTableRequest { Type = "T", Id = "I" }, static _ => { }, token);

        Assert.All([sent, got], static reply =>
        {
            Assert.False(reply.IsAccepted);
            Assert.Equal(ServiceErrorCodes.FailedDueToErrors, Assert.Single(reply.Errors).Code);
        });
        Assert.Equal(3, pair.TableLog.From(LogLevel.Error).Count);
    }

    public static TheoryData<string, SecsItem?> UnreadableTables => new()
    {
        { "nothing", null },
        { "a field short", SecsItem.L(SecsItem.A("T"), SecsItem.A("I"), SecsItem.L(), SecsItem.L(), Accepted()) },
        { "another type", Table(type: SecsItem.A("X")) },
        { "another table", Table(id: SecsItem.A("X")) },
        { "a type that is no text", Table(type: SecsItem.U4(1)) },
        { "columns outside a list", Table(columns: SecsItem.A("x")) },
        { "a code that is no code", Table(reply: SecsItem.L(SecsItem.Boolean(false), SecsItem.L())) },
        { "errors outside a list", Table(reply: SecsItem.L(SecsItem.U1(0), SecsItem.A(""))) },
    };

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(UnreadableTables))]
    public async Task An_answer_nobody_can_read_throws(string what, SecsItem? body)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup { Script = (_, _) => body });

        var thrown = await Record.ExceptionAsync(async () => await pair.HostTables.RequestAsync(
            new DataTableRequest { Type = "T", Id = "I" },
            _ => Assert.Fail(what),
            token));

        Assert.True(thrown is SecsException, what);
    }

    [Fact(Timeout = 15_000)]
    public async Task Only_nought_is_a_yes_and_a_reserved_grant_is_not()
    {
        var token = TestContext.Current.CancellationToken;
        SecsItem? body = SecsItem.L(SecsItem.U1(2), SecsItem.L());
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup { Script = (_, _) => body });

        Assert.False((await pair.HostTables.SendAsync(new DataTableTransfer { Table = Slots() }, token)).IsAccepted);

        body = SecsItem.B(63);
        Assert.Equal(ObjectServiceGrant.Other, await pair.HostTables.InquireAsync(1, 1, cancellationToken: token));

        body = SecsItem.A("x");
        await Assert.ThrowsAsync<SecsException>(async () => await pair.HostTables.InquireAsync(1, 1, cancellationToken: token));
        await Assert.ThrowsAsync<SecsException>(async () => await pair.HostTables.SendAsync(new DataTableTransfer { Table = Slots() }, token));
    }

    [Fact(Timeout = 15_000)]
    public async Task Without_a_reply_a_table_is_taken_and_none_is_given()
    {
        var token = TestContext.Current.CancellationToken;
        var tables = new Tables();
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup { Tables = tables });

        using (var asked = new SecsMessage(13, 15, replyExpected: false) { Item = Request() })
        {
            await pair.HostLink.PostAsync(asked, token);
        }

        using (var sent = new SecsMessage(13, 13, replyExpected: false) { Item = Transfer() })
        {
            await pair.HostLink.PostAsync(sent, token);
        }

        await DataSetPair.WaitUntilAsync(() => !tables.Seen.IsEmpty, "the table to be taken");
        Assert.Contains("CompleteTable T/I", Assert.Single(tables.Seen), StringComparison.Ordinal);
    }

    private static DataTable Slots()
        => new()
        {
            Type = "Slots",
            Id = "T1",
            Attributes = [new ObjectAttribute { Name = "NumRows", Value = SecsItem.U4(2) }],
            Columns = ["Slot", "Id"],
            Rows = [[SecsItem.U1(1), SecsItem.A("W1")], [SecsItem.U1(2)]],
        };

    private static SecsItem Transfer(
        SecsItem? owner = null,
        SecsItem? type = null,
        SecsItem? id = null,
        SecsItem? command = null,
        SecsItem? attributes = null,
        SecsItem? columns = null)
        => Transfer(SecsItem.L(), owner, type, id, command, attributes, columns);

    private static SecsItem Transfer(
        SecsItem? rows,
        SecsItem? owner = null,
        SecsItem? type = null,
        SecsItem? id = null,
        SecsItem? command = null,
        SecsItem? attributes = null,
        SecsItem? columns = null)
        => SecsItem.L([
            SecsItem.U4(1),
            owner ?? SecsItem.A(""),
            type ?? SecsItem.A("T"),
            id ?? SecsItem.A("I"),
            command ?? SecsItem.U1(0),
            attributes ?? SecsItem.L(),
            columns ?? SecsItem.L(),
            .. rows is null ? Array.Empty<SecsItem>() : [rows]]);

    private static SecsItem Request(SecsItem? dataId = null, SecsItem? command = null, SecsItem? columns = null, SecsItem? keys = null)
        => SecsItem.L(
            dataId ?? SecsItem.U4(1),
            SecsItem.A(""),
            SecsItem.A("T"),
            SecsItem.A("I"),
            command ?? SecsItem.U1(0),
            columns ?? SecsItem.L(),
            keys ?? SecsItem.L());

    private static SecsItem Accepted() => SecsItem.L(SecsItem.U1(0), SecsItem.L());

    private static SecsItem Table(SecsItem? type = null, SecsItem? id = null, SecsItem? columns = null, SecsItem? reply = null)
        => SecsItem.L(type ?? SecsItem.A("T"), id ?? SecsItem.A("I"), SecsItem.L(), columns ?? SecsItem.L(), SecsItem.L(), reply ?? Accepted());

    private static string Print(DataTable table)
        => $"{table.Type}/{table.Id} [{string.Join(',', table.Attributes.Select(static one => $"{one.Name}={Print(one.Value)}"))}] "
            + $"{string.Join(',', table.Columns)} {string.Join('|', table.Rows.Select(static row => string.Join(',', row.Select(Print))))}";

    private static string Print(SecsItem item)
        => item.Format switch
        {
            SecsFormat.ASCII => item.GetString(),
            SecsFormat.U1 => $"{item.FirstValue<byte>()}",
            _ => $"{item.FirstValue<uint>()}",
        };

    /// <summary>Writes down what it is given while the items are there, and gives the same table to everybody.</summary>
    private sealed class Tables : IDataTableService
    {
        public System.Collections.Concurrent.ConcurrentQueue<string> Seen { get; } = new();

        public ServiceError? Refusal { get; set; }

        public bool Throws { get; init; }

        public ValueTask<ObjectServiceGrant> InquireAsync(uint dataId, string objectSpecification, uint length, CancellationToken cancellationToken)
        {
            See($"{dataId} {objectSpecification} {length}");

            return ValueTask.FromResult(ObjectServiceGrant.NoSpace);
        }

        public ValueTask<DataTableReply> ReceiveAsync(DataTableTransfer transfer, CancellationToken cancellationToken)
        {
            See($"{transfer.DataId} {transfer.ObjectSpecification} {transfer.Command} {Print(transfer.Table)}");

            return ValueTask.FromResult(Refusal is null ? DataTableReply.Accepted : DataTableReply.Refused(Refusal));
        }

        public ValueTask<DataTableResult> GetAsync(DataTableRequest request, CancellationToken cancellationToken)
        {
            See($"{request.DataId?.ToString() ?? "-"} {request.ObjectSpecification} {request.Command} {request.Type}/{request.Id} "
                + $"{string.Join(',', request.Columns)} {string.Join(',', request.Keys.Select(Print))}");

            return ValueTask.FromResult(Refusal is null ? DataTableResult.Found(Slots()) : DataTableResult.Refused(Refusal));
        }

        private void See(string what)
        {
            if (Throws)
            {
                throw new InvalidOperationException("mine");
            }

            Seen.Enqueue(what);
        }
    }
}
