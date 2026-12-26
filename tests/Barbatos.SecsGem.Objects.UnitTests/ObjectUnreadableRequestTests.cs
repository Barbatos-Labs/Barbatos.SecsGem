// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;

namespace Barbatos.SecsGem.Objects.UnitTests;

/// <summary>A body this end cannot read is answered with the code for it, and nothing is done.</summary>
/// <remarks>
/// The same faults in every place they can stand. One reader that forgives what the next refuses is a
/// request obeyed in part, and an entry left out of a list is another request: the empty list is every
/// object there is.
/// </remarks>
public class ObjectUnreadableRequestTests
{
    private static SecsItem A(string text) => SecsItem.A(text);

    private static SecsItem L(params SecsItem[] items) => SecsItem.L(items);

    private static SecsItem Pair(string name) => L(A(name), A("x"));

    /// <summary>A body for each request that is read, so that what is broken below is the only thing wrong.</summary>
    private static SecsItem Good(byte function) => function switch
    {
        1 => L(A(""), A("Chamber"), L(A("PM1")), L(), L(A("Recipe"))),
        3 => L(A(""), A("Chamber"), L(A("PM1")), L(Pair("Recipe"))),
        5 => A(""),
        7 or 25 => L(A(""), L(A("Chamber"))),
        9 => L(A(""), A("Chamber"), L(Pair("ObjID"))),
        11 => L(A("Chamber:PM2>"), L(Pair("Why"))),
        13 => L(A("Chamber:PM1>"), L(Pair("Who"))),
        15 => L(A("Chamber:PM1>"), SecsItem.U1(1), SecsItem.U4(Workshop.Token), L(Pair("Who"))),
        17 => L(A("Chamber:PM1>"), SecsItem.U1(1), A("Robot:R1>"), L(Pair("Who"))),
        19 => L(SecsItem.U4(1), SecsItem.U4(2), A("Chamber:PM1>"), A("PURGE"), L(Pair("GAS"))),
        27 => L(A(""), A("Chamber"), L(A("PURGE"))),
        _ => throw new ArgumentOutOfRangeException(nameof(function)),
    };

    /// <summary>What stands in the way: which request, which field, and what is there.</summary>
    public static TheoryData<byte, int, string> Broken()
    {
        TheoryData<byte, int, string> rows = [];

        void Add(byte function, string field, params int[] places)
        {
            foreach (var place in places)
            {
                foreach (var fault in field switch
                {
                    "text" => new[] { "a number", "a list" },
                    "name" => ["a list", "two numbers", "a float"],
                    "names" => ["a bare name", "a list among names", "a float among names"],
                    "pairs" => ["a bare name", "a bare name among pairs", "a pair of three", "a pair of one", "a pair named by a list"],
                    "qualifiers" => ["a bare name", "a pair of two", "a relation nobody defined", "a relation in text"],
                    _ => ["text", "a list", "no number", "two numbers", "a negative"],
                })
                {
                    rows.Add(function, place, fault);
                }
            }
        }

        Add(1, "text", 0);
        Add(1, "name", 1);
        Add(1, "names", 2, 4);
        Add(1, "qualifiers", 3);
        Add(3, "text", 0);
        Add(3, "name", 1);
        Add(3, "names", 2);
        Add(3, "pairs", 3);
        Add(7, "text", 0);
        Add(7, "names", 1);
        Add(9, "text", 0);
        Add(9, "name", 1);
        Add(9, "pairs", 2);
        Add(11, "text", 0);
        Add(11, "pairs", 1);
        Add(13, "text", 0);
        Add(13, "pairs", 1);
        Add(15, "text", 0);
        Add(15, "number", 1, 2);
        Add(15, "pairs", 3);
        Add(17, "text", 0, 2);
        Add(17, "number", 1);
        Add(17, "pairs", 3);
        Add(19, "number", 0, 1);
        Add(19, "text", 2);
        Add(19, "name", 3);
        Add(19, "pairs", 4);
        Add(25, "text", 0);
        Add(25, "names", 1);
        Add(27, "text", 0);
        Add(27, "name", 1);
        Add(27, "names", 2);

        // A number wider than its item is not the widest number there is.
        rows.Add(15, 1, "past a U1");
        rows.Add(15, 2, "past a U4");
        rows.Add(17, 1, "past a U1");
        rows.Add(19, 0, "past a U4");

        return rows;
    }

    private static SecsItem Fault(string fault) => fault switch
    {
        "a number" => SecsItem.U4(7),
        "a list" => L(),
        "two numbers" => SecsItem.U4(1, 2),
        "a float" => SecsItem.F4(1f),
        "a bare name" => A("PM1"),
        "a list among names" => L(A("PM1"), L(A("PM2"))),
        "a float among names" => L(A("PM1"), SecsItem.F8(2)),
        "a bare name among pairs" => L(Pair("Recipe"), A("Colour")),
        "a pair of three" => L(L(A("Recipe"), A("x"), A("y"))),
        "a pair of one" => L(L(A("Recipe"))),
        "a pair named by a list" => L(L(L(), A("x"))),
        "a pair of two" => L(Pair("Recipe")),
        "a relation nobody defined" => L(L(A("Recipe"), A("x"), SecsItem.U1(8))),
        "a relation in text" => L(L(A("Recipe"), A("x"), A("0"))),
        "text" => A("1"),
        "no number" => SecsItem.U4(Array.Empty<uint>()),
        "a negative" => SecsItem.I4(-1),
        "past a U1" => SecsItem.U4(257),
        "past a U4" => SecsItem.U8(4_294_967_297),
        _ => throw new ArgumentOutOfRangeException(nameof(fault)),
    };

    private static void AssertRefused(byte function, SecsMessage reply)
    {
        // The errors stand last in every reply, inside the status.
        var status = reply.Item!.Items[^1];
        var error = Assert.Single(status.Items[1].Items.ToArray());

        Assert.Equal(function == 19 ? (byte)ObjectServiceAcknowledgement.InvalidParameter : (byte)ObjectAcknowledgement.Error, status.Items[0].FirstValue<byte>());
        Assert.Equal((ushort)ServiceErrorCodes.SyntaxError, Number(error.Items[0]));

        if (function == 19)
        {
            Assert.Equal((byte)ObjectServiceAcknowledgement.InvalidParameter, reply.Item.Items[0].FirstValue<byte>());
        }
    }

    private static ulong Number(SecsItem item) => item.Format switch
    {
        SecsFormat.U1 => item.FirstValue<byte>(),
        SecsFormat.U2 => item.FirstValue<ushort>(),
        SecsFormat.U4 => item.FirstValue<uint>(),
        _ => item.FirstValue<ulong>(),
    };

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(Broken))]
    public async Task One_field_that_cannot_be_read_refuses_the_whole_request(byte function, int place, string fault)
    {
        var token = TestContext.Current.CancellationToken;
        var workshop = new Workshop();
        await using var pair = ObjectPair.Start(workshop);
        await pair.OpenAsync();

        // The control: the same body with nothing broken is not refused for being unreadable.
        using (var fine = await pair.AskAsync(14, function, Good(function), token))
        {
            Assert.DoesNotContain(fine.Item!.Items[^1].Items[1].Items.ToArray(), static error => Number(error.Items[0]) == ServiceErrorCodes.SyntaxError);
        }

        workshop.Reached.Clear();

        var fields = Good(function).Items.ToArray();
        fields[place] = Fault(fault);

        using var reply = await pair.AskAsync(14, function, L(fields), token);

        AssertRefused(function, reply);
        Assert.Empty(workshop.Reached);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(7)]
    [InlineData(9)]
    [InlineData(11)]
    [InlineData(13)]
    [InlineData(15)]
    [InlineData(17)]
    [InlineData(19)]
    [InlineData(25)]
    [InlineData(27)]
    public async Task A_body_with_a_field_too_many_or_too_few_is_another_body(byte function)
    {
        var token = TestContext.Current.CancellationToken;
        var workshop = new Workshop();
        await using var pair = ObjectPair.Start(workshop);
        await pair.OpenAsync();

        foreach (var body in new[]
        {
            L([.. Good(function).Items, L()]),
            L([.. Good(function).Items[..^1]]),
            A("Chamber"),
            null,
        })
        {
            using var reply = await pair.AskAsync(14, function, body, token);

            AssertRefused(function, reply);
        }

        Assert.Empty(workshop.Reached);
    }

    [Fact(Timeout = 15_000)]
    public async Task S14F5_takes_text_or_nothing()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = ObjectPair.Start(new Workshop());
        await pair.OpenAsync();

        foreach (var (body, isRead) in new (SecsItem? Body, bool IsRead)[] { (null, true), (A(""), true), (SecsItem.U4(1), false), (L(A("")), false) })
        {
            using var reply = await pair.AskAsync(14, 5, body, token);

            Assert.Equal(isRead ? 2 : 0, reply.Item!.Items[0].Count);
            Assert.Equal(isRead ? (byte)0 : (byte)1, reply.Item.Items[1].Items[0].FirstValue<byte>());
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task S1F19_that_cannot_be_read_has_no_rows_and_an_error()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = ObjectPair.Start(new Workshop());
        await pair.OpenAsync();

        foreach (var body in new[]
        {
            L(A("Chamber"), L(A("PM1"), L()), L(A("Recipe"))),
            L(A("Chamber"), L(A("PM1")), A("Recipe")),
            L(L(), L(A("PM1")), L(A("Recipe"))),
            L(A("Chamber"), L(A("PM1"))),
        })
        {
            using var reply = await pair.AskAsync(1, 19, body, token);

            Assert.Equal(0, reply.Item!.Items[0].Count);
            Assert.Equal((ulong)ServiceErrorCodes.SyntaxError, Number(Assert.Single(reply.Item.Items[1].Items.ToArray()).Items[0]));
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task A_name_may_be_a_number_and_is_then_its_digits()
    {
        var token = TestContext.Current.CancellationToken;
        var objects = new ObjectInMemoryProvider();
        ObjectName slot = new("7", "18446744073709551615");
        objects.Add(slot);
        objects.Set(slot, "3", SecsItem.A("full"));

        await using var pair = ObjectPair.Start(objects);
        await pair.OpenAsync();

        using var reply = await pair.AskAsync(
            14,
            1,
            L(A(""), SecsItem.U1(7), L(SecsItem.U8(ulong.MaxValue)), L(), L(SecsItem.U2(3))),
            token);

        var one = Assert.Single(reply.Item!.Items[0].Items.ToArray());
        Assert.Equal("18446744073709551615", one.Items[0].GetString());
        Assert.Equal("full", one.Items[1].Items[0].Items[1].GetString());
    }

    [Theory(Timeout = 15_000)]
    [InlineData("DATAID", false)]
    [InlineData("OPID", false)]
    [InlineData("LINKID", false)]
    [InlineData("a parameter", false)]
    [InlineData("the status", false)]
    [InlineData("nothing", true)]
    public async Task A_completion_that_cannot_be_read_is_never_raised(string broken, bool isRaised)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = ObjectPair.Start(new Workshop());
        await pair.OpenAsync();

        var raised = 0;
        pair.Asker.ServiceCompleted += (_, e) =>
        {
            raised++;
            e.Acknowledgement = ObjectDataAcknowledgement.Accepted;
        };

        using var primary = new SecsMessage(14, 21, replyExpected: true)
        {
            Item = L(
                broken == "DATAID" ? A("1") : SecsItem.U4(1),
                broken == "OPID" ? SecsItem.I4(-1) : SecsItem.U4(2),
                broken == "LINKID" ? SecsItem.U8(ulong.MaxValue) : SecsItem.U4(3),
                broken == "a parameter" ? L(A("GAS")) : L(Pair("GAS")),
                broken == "the status" ? SecsItem.B(0) : L(SecsItem.B(0), L())),
        };

        using var reply = await pair.AnswererLink.SendAsync(primary, token);

        Assert.Equal(isRaised ? 1 : 0, raised);
        Assert.Equal(
            (byte)(isRaised ? ObjectDataAcknowledgement.Accepted : ObjectDataAcknowledgement.InvalidParameter),
            reply.Item!.FirstValue<byte>());
    }

    [Theory(Timeout = 15_000)]
    [InlineData("a list")]
    [InlineData("text")]
    [InlineData("no DATAID")]
    public async Task An_inquiry_that_cannot_be_read_is_granted_nothing(string broken)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = ObjectPair.Start(new Workshop());
        await pair.OpenAsync();

        using var reply = await pair.AskAsync(
            14,
            23,
            broken switch
            {
                "a list" => L(),
                "text" => L(SecsItem.U4(1), A("9")),
                _ => L(SecsItem.U4(Array.Empty<uint>()), SecsItem.U4(9)),
            },
            token);

        Assert.NotEqual((byte)ObjectServiceGrant.Granted, reply.Item!.FirstValue<byte>());
    }
}
