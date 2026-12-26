// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;

namespace Barbatos.SecsGem.Objects.UnitTests;

/// <summary>What the end that asked makes of a reply, from a machine that is not this library.</summary>
public class ObjectReplyTests
{
    private static SecsItem A(string text) => SecsItem.A(text);

    private static SecsItem L(params SecsItem[] items) => SecsItem.L(items);

    private static SecsItem Status(byte code = 0, params SecsItem[] errors) => L(SecsItem.U1(code), L(errors));

    private static async Task<ObjectPair> OpenAsync(Func<SecsItem?> body)
    {
        var pair = ObjectPair.Start(answer: transaction => new SecsMessage(transaction.S, (byte)(transaction.F + 1), replyExpected: false)
        {
            Item = body(),
        });
        await pair.OpenAsync();

        return pair;
    }

    /// <summary>Asks for one thing with every method there is, each with the function it sends.</summary>
    private static Func<ObjectServices, CancellationToken, Task> Ask(byte function) => function switch
    {
        1 => static async (host, token) => await host.GetAttributesAsync("Chamber", "PM1", ["Recipe"], static _ => { }, token),
        3 => static async (host, token) => await host.SetAttributesAsync("Chamber", "PM1", [], token),
        5 => static async (host, token) => await host.GetObjectTypesAsync(cancellationToken: token),
        7 => static async (host, token) => await host.GetAttributeNamesAsync(cancellationToken: token),
        9 => static async (host, token) => await host.CreateAsync("Chamber", [], cancellationToken: token),
        11 => static async (host, token) => await host.DeleteAsync("PM1", cancellationToken: token),
        13 => static async (host, token) => await host.AttachAsync("PM1", cancellationToken: token),
        15 => static async (host, token) => await host.ActOnAttachedAsync("PM1", ObjectCommand.Attach, 1, cancellationToken: token),
        17 => static async (host, token) => await host.ActOnSupervisedAsync("PM1", ObjectCommand.Attach, "PM2", cancellationToken: token),
        19 => static async (host, token) => await host.RequestServiceAsync(new ObjectServiceRequest { Service = "PURGE" }, cancellationToken: token),
        23 => static async (host, token) => await host.InquireAsync(1, 2, token),
        25 => static async (host, token) => await host.GetServiceNamesAsync(cancellationToken: token),
        27 => static async (host, token) => await host.GetServiceParameterNamesAsync("Chamber", cancellationToken: token),
        _ => throw new ArgumentOutOfRangeException(nameof(function)),
    };

    /// <summary>A reply for each that is read, of which the test breaks one part.</summary>
    private static SecsItem Good(byte function) => function switch
    {
        1 or 3 => L(L(L(A("PM1"), L(L(A("Recipe"), A("x"))))), Status()),
        5 => L(L(A("Chamber")), Status()),
        7 or 25 or 27 => L(L(L(A("Chamber"), L(A("Recipe")))), Status()),
        9 => L(A("Chamber:PM1>"), L(L(A("Recipe"), A("x"))), Status()),
        13 => L(SecsItem.U4(7), L(L(A("Recipe"), A("x"))), Status()),
        11 or 15 or 17 => L(L(L(A("Recipe"), A("x"))), Status()),
        19 => L(SecsItem.B(0), SecsItem.U4(7), L(L(A("GAS"), A("N2"))), L(SecsItem.B(0), L())),
        23 => SecsItem.B(0),
        _ => throw new ArgumentOutOfRangeException(nameof(function)),
    };

    [Theory(Timeout = 15_000)]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(7)]
    [InlineData(9)]
    [InlineData(11)]
    [InlineData(13)]
    [InlineData(15)]
    [InlineData(17)]
    [InlineData(19)]
    [InlineData(23)]
    [InlineData(25)]
    [InlineData(27)]
    public async Task A_reply_that_cannot_be_read_is_never_an_answer(byte function)
    {
        var token = TestContext.Current.CancellationToken;
        SecsItem? body = Good(function);
        await using var pair = await OpenAsync(() => body);
        var ask = Ask(function);

        await ask(pair.Asker, token);

        List<Func<SecsItem?>> broken = [static () => null, static () => L(), static () => A("0"), () => L(Good(function))];

        for (var place = 0; Good(function).IsList && place < Good(function).Count; place++)
        {
            var at = place;

            // LINKID is only needed for a completion, so a reply that has none is still an answer.
            if (function == 19 && at == 1)
            {
                continue;
            }

            broken.Add(() => L([.. Good(function).Items[..at], SecsItem.F4(1.5f), .. Good(function).Items[(at + 1)..]]));
        }

        foreach (var one in broken)
        {
            body = one();
            await Assert.ThrowsAsync<SecsException>(() => ask(pair.Asker, token));
        }
    }

    [Theory(Timeout = 15_000)]
    [InlineData("an object that is not a pair")]
    [InlineData("an identifier that is a list")]
    [InlineData("an attribute that is not a pair")]
    public async Task One_object_that_cannot_be_read_is_not_left_out_of_the_rest(string broken)
    {
        await using var pair = await OpenAsync(() => L(
            L(
                L(A("PM1"), L()),
                broken switch
                {
                    "an object that is not a pair" => A("PM2"),
                    "an identifier that is a list" => L(L(), L()),
                    _ => L(A("PM2"), L(A("Recipe"))),
                }),
            Status()));

        await Assert.ThrowsAsync<SecsException>(async () =>
            await pair.Asker.GetObjectIdsAsync("Chamber", cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact(Timeout = 15_000)]
    public async Task The_answer_about_another_object_is_not_the_answer()
    {
        var token = TestContext.Current.CancellationToken;
        SecsItem objects = L();
        await using var pair = await OpenAsync(() => L(objects, Status(1, L(SecsItem.U2(3), A("no such")))));
        List<string> read = [];

        ValueTask<ObjectStatus> AskAsync() => pair.Asker.GetAttributesAsync("Chamber", "PM1", [], one => read.Add(one.ObjectId), token);

        // None is an answer: the errors say why.
        var none = await AskAsync();
        Assert.Equal((ObjectAcknowledgement.Error, 3u), (none.Acknowledgement, Assert.Single(none.Errors).Code));

        objects = L(L(A("PM2"), L()));
        await Assert.ThrowsAsync<SecsException>(async () => await AskAsync());

        objects = L(L(A("PM1"), L()), L(A("PM2"), L()));
        await Assert.ThrowsAsync<SecsException>(async () => await AskAsync());

        Assert.Empty(read);

        objects = L(L(A("PM1"), L()));
        await AskAsync();
        Assert.Equal(["PM1"], read);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_code_beyond_the_two_is_not_a_success_and_an_error_without_a_code_is_an_error()
    {
        await using var pair = await OpenAsync(static () => L(L(), L(SecsItem.U1(9), L(L(SecsItem.U2(Array.Empty<ushort>()), A("busy"))))));

        var status = (await pair.Asker.GetObjectTypesAsync(cancellationToken: TestContext.Current.CancellationToken)).Status;

        Assert.Equal(ObjectAcknowledgement.Other, status.Acknowledgement);
        Assert.False(status.IsSuccessful);
        Assert.Equal((null, "busy"), (status.Errors[0].Code, status.Errors[0].Text));
    }

    [Fact(Timeout = 15_000)]
    public async Task An_attachment_with_no_token_is_only_a_refusal()
    {
        var token = TestContext.Current.CancellationToken;
        byte code = 1;
        await using var pair = await OpenAsync(() => L(SecsItem.U4(Array.Empty<uint>()), L(), Status(code)));

        Assert.Null((await pair.Asker.AttachAsync("PM1", cancellationToken: token)).Token);

        code = 0;
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Asker.AttachAsync("PM1", cancellationToken: token));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_service_reply_that_says_two_things_says_nothing()
    {
        var token = TestContext.Current.CancellationToken;
        var (first, second) = ((byte)0, (byte)0);
        await using var pair = await OpenAsync(() => L(SecsItem.B(first), SecsItem.U4(Array.Empty<uint>()), L(), L(SecsItem.B(second), L())));

        ValueTask<ObjectServiceReply> AskAsync() => pair.Asker.RequestServiceAsync(new ObjectServiceRequest { Service = "PURGE" }, cancellationToken: token);

        Assert.True((await AskAsync()).IsAccepted);
        Assert.Null((await AskAsync()).LinkId);

        second = 5;
        await Assert.ThrowsAsync<SecsException>(async () => await AskAsync());

        // Two reserved codes are both of them reserved.
        (first, second) = (7, 200);
        var reserved = await AskAsync();
        Assert.Equal(ObjectServiceAcknowledgement.Other, reserved.Acknowledgement);
        Assert.False(reserved.IsAccepted);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_reserved_grant_is_not_a_grant_and_a_reserved_acknowledgement_is_no_answer()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await OpenAsync(static () => SecsItem.B(77));

        Assert.Equal(ObjectServiceGrant.Other, await pair.Asker.InquireAsync(1, 2, token));

        await using var other = ObjectPair.Start(
            answer: static _ => new SecsMessage(14, 22, replyExpected: false) { Item = SecsItem.B(3) },
            answers: ObjectServices.HandledCompletions);
        await other.OpenAsync();

        // DATAACK reserves no range, so a fourth code is not one this end knows how to read.
        await Assert.ThrowsAsync<SecsException>(async () =>
            await other.Asker.CompleteServiceAsync(new ObjectServiceCompletion { OperationId = 1, LinkId = 2 }, token));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("one row for two objects", false)]
    [InlineData("three rows for two objects", false)]
    [InlineData("one value for two attributes", false)]
    [InlineData("a row that is a value", false)]
    [InlineData("no errors", false)]
    [InlineData("no rows", true)]
    [InlineData("an empty row", true)]
    public async Task Rows_that_do_not_match_what_was_asked_for_are_not_handed_over(string shape, bool isRead)
    {
        var token = TestContext.Current.CancellationToken;
        static SecsItem Row() => L(A("x"), A("y"));

        await using var pair = await OpenAsync(() => L(
            shape switch
            {
                "one row for two objects" => L(Row()),
                "three rows for two objects" => L(Row(), Row(), Row()),
                "one value for two attributes" => L(Row(), L(A("x"))),
                "a row that is a value" => L(Row(), A("x")),
                "no rows" => L(),
                "an empty row" => L(L(), Row()),
                _ => L(Row(), Row()),
            },
            shape == "no errors" ? A("") : L()));
        var called = 0;

        async Task AskAsync() => await pair.Asker.GetAttributeDataAsync("Chamber", ["PM1", "PM2"], ["Recipe", "Capacity"], _ => called++, token);

        if (isRead)
        {
            await AskAsync();
        }
        else
        {
            await Assert.ThrowsAsync<SecsException>(AskAsync);
        }

        Assert.Equal(isRead ? 1 : 0, called);
    }
}
