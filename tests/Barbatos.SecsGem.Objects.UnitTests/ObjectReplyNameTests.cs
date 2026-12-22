// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Objects.UnitTests;

/// <summary>A name in a stream 14 reply that is there and is not text is not read as the empty one.</summary>
public sealed class ObjectReplyNameTests
{
    private static async Task<ObjectPair> AnsweringAsync(byte function, Func<SecsItem> body)
    {
        var pair = ObjectPair.Start(answer: _ => new SecsMessage(14, function, replyExpected: false) { Item = body() });
        await pair.OpenAsync();
        return pair;
    }

    private static SecsItem Attributes()
        => SecsItem.L(SecsItem.L(SecsItem.A("LotId"), SecsItem.A("LOT-7")));

    private static SecsItem Name(string shape) => shape switch
    {
        "a number" => SecsItem.U4(7),
        "a list of two" => SecsItem.L(SecsItem.A("CTRLJOB-1"), SecsItem.A("CTRLJOB-2")),
        "nothing" => SecsItem.L(),
        _ => SecsItem.A(shape),
    };

    [Theory(Timeout = 15_000)]
    [InlineData("a number")]
    [InlineData("a list of two")]
    public async Task An_object_made_under_a_name_nobody_can_read_is_said_and_not_returned_without_one(string shape)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await AnsweringAsync(6, () => SecsItem.L(SecsItem.B(0), Name(shape)));

        var thrown = await Assert.ThrowsAsync<SecsException>(
            async () => await pair.Asker.CreateAsync("ControlJob", cancellationToken: token));

        Assert.Contains("OBJID", thrown.Message, StringComparison.Ordinal);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(0, "CTRLJOB-1", "CTRLJOB-1")]
    [InlineData(0, "nothing", "")]
    [InlineData(1, "a number", "")]
    [InlineData(1, "nothing", "")]
    public async Task A_create_that_can_be_read_is_returned_and_a_refusal_needs_no_name(byte code, string shape, string expected)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await AnsweringAsync(6, () => SecsItem.L(SecsItem.B(code), Name(shape)));

        var result = await pair.Asker.CreateAsync("ControlJob", cancellationToken: token);

        Assert.Equal((ObjectAcknowledgement)code, result.Acknowledgement);
        Assert.Equal(expected, result.ObjectId);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("a number")]
    [InlineData("a list of two")]
    public async Task Attributes_of_an_object_nobody_can_name_are_no_answer(string shape)
    {
        var token = TestContext.Current.CancellationToken;
        var read = 0;

        await using var one = await AnsweringAsync(2, () => SecsItem.L(Name(shape), Attributes()));
        await using var several = await AnsweringAsync(20, () => SecsItem.L(
            SecsItem.L(SecsItem.A("CAR-1"), Attributes()),
            SecsItem.L(Name(shape), Attributes())));

        await Assert.ThrowsAsync<SecsException>(async () => await one.Asker.GetAttributesAsync(
            "CAR-1", "Carrier", [], _ => read++, token));
        await Assert.ThrowsAsync<SecsException>(async () => await several.Asker.GetAttributesAsync(
            ["CAR-1", "CAR-2"], [], _ => read++, token));

        Assert.Equal(0, read);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("nothing", "")]
    [InlineData("CAR-9", "CAR-9")]
    public async Task Attributes_under_an_empty_name_or_another_one_are_handed_over_with_it(string shape, string expected)
    {
        var token = TestContext.Current.CancellationToken;
        List<string> read = [];

        await using var one = await AnsweringAsync(2, () => SecsItem.L(Name(shape), Attributes()));
        await using var several = await AnsweringAsync(20, () => SecsItem.L(SecsItem.L(Name(shape), Attributes())));

        Assert.True(await one.Asker.GetAttributesAsync(
            "CAR-1", "Carrier", [], values => read.Add(values.ObjectSpecification), token));
        Assert.Equal(1, await several.Asker.GetAttributesAsync(
            ["CAR-1"], [], values => read.Add(values.ObjectSpecification), token));

        Assert.Equal([expected, expected], read);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_verdict_beside_a_name_nobody_can_read_keeps_its_place()
    {
        var token = TestContext.Current.CancellationToken;

        await using var set = await AnsweringAsync(22, () => SecsItem.L(
            SecsItem.L(SecsItem.A("CAR-1"), SecsItem.L(), SecsItem.B(0)),
            SecsItem.L(SecsItem.U4(7), SecsItem.L(), SecsItem.B(1))));
        await using var acted = await AnsweringAsync(28, () => SecsItem.L(
            SecsItem.L(SecsItem.A("CAR-1"), SecsItem.B(0)),
            SecsItem.L(SecsItem.U4(7), SecsItem.B(1))));

        var written = await set.Asker.SetAttributesAsync(
            ["CAR-1", "CAR-2"], [], token);
        var results = await acted.Asker.ActAsync(["CAR-1", "CAR-2"], "HOLD", cancellationToken: token);

        Assert.Equal(
            [("CAR-1", ObjectAcknowledgement.Successful), (string.Empty, (ObjectAcknowledgement)1)],
            written.Select(r => (r.ObjectSpecification, r.Acknowledgement)));
        Assert.Equal(
            [("CAR-1", ObjectAcknowledgement.Successful), (string.Empty, (ObjectAcknowledgement)1)],
            results.Select(r => (r.ObjectSpecification, r.Acknowledgement)));
    }
}
