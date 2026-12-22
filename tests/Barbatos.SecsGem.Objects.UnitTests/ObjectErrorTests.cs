// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Objects.UnitTests;

/// <summary>
/// A code this end cannot read is not nought. On the two rows that carry an <c>ERRCODE</c> nought is
/// "no error", and on the four enhanced acknowledgements it is "accepted" - so a machine that sent
/// one in a width this end did not expect was reported as having nothing wrong.
/// </summary>
public sealed class ObjectErrorTests
{
    private static SecsItem Code(string shape) => shape switch
    {
        "one past the largest" => SecsItem.U8((ulong)uint.MaxValue + 1),
        "a word" => SecsItem.A("E-7"),
        "a negative number" => SecsItem.I4(-7),
        "a list" => SecsItem.L(SecsItem.U4(7u)),
        "a U8" => SecsItem.U8(7ul),
        "an I4" => SecsItem.I4(7),
        "digits" => SecsItem.A("7"),
        "nothing in it" => SecsItem.U4(),
        _ => SecsItem.U1(0),
    };

    // --------------------------------------------------------------- the end that asks

    [Theory(Timeout = 15_000)]
    [InlineData("one past the largest", true, null)]
    [InlineData("a word", true, null)]
    [InlineData("a negative number", true, null)]
    [InlineData("a list", true, null)]
    [InlineData("a U8", true, 7u)]
    [InlineData("an I4", true, 7u)]
    [InlineData("digits", true, 7u)]
    [InlineData("nothing in it", false, null)]
    [InlineData("nought", false, null)]
    public async Task A_code_that_is_there_and_is_not_nought_is_an_error_on_both_rows(string shape, bool isError, uint? code)
    {
        await using var pair = ObjectPair.Start(answer: transaction => transaction.S == 1
            ? new SecsMessage(1, 20, replyExpected: false) { Item = SecsItem.L(SecsItem.L(), Code(shape), SecsItem.A(string.Empty)) }
            : new SecsMessage(14, 26, replyExpected: false) { Item = SecsItem.L(Code(shape), SecsItem.A(string.Empty)) });

        await pair.OpenAsync();
        var token = TestContext.Current.CancellationToken;

        var fromStreamOne = await pair.Asker.GetAttributeAsync("Carrier", "CAR-001", ["LotId"], _ => { }, token);
        var fromStreamFourteen = await pair.Asker.GetObjectErrorAsync("CAR-001", token);

        foreach (var error in (ObjectAttributeError?[])[fromStreamOne, fromStreamFourteen])
        {
            Assert.Equal(isError, error is not null);
            Assert.Equal(code, error?.Code);
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task A_reason_is_an_error_whatever_its_code_is()
    {
        var shape = "nought";

        await using var pair = ObjectPair.Start(answer: _ => new SecsMessage(14, 26, replyExpected: false)
        {
            Item = SecsItem.L(Code(shape), SecsItem.A("the arm is parked")),
        });

        await pair.OpenAsync();

        var numbered = await pair.Asker.GetObjectErrorAsync("CAR-001", TestContext.Current.CancellationToken);

        shape = "a word";

        var worded = await pair.Asker.GetObjectErrorAsync("CAR-001", TestContext.Current.CancellationToken);

        Assert.Equal("0 the arm is parked", numbered!.ToString());
        Assert.Equal("no code the arm is parked", worded!.ToString());
    }

    [Theory(Timeout = 15_000)]
    [InlineData("a U2 of 256", null)]
    [InlineData("a boolean", null)]
    [InlineData("a word", null)]
    [InlineData("a list of two", null)]
    [InlineData("a U8 of nought", (byte)0)]
    [InlineData("an I8 of three", (byte)3)]
    public async Task An_enhanced_acknowledgement_is_itself_or_is_no_answer(string shape, byte? expected)
    {
        SecsItem Answer() => shape switch
        {
            "a U2 of 256" => SecsItem.U2(256),
            "a boolean" => SecsItem.Boolean(false),
            "a word" => SecsItem.A("OK"),
            "a list of two" => SecsItem.L(SecsItem.B(0), SecsItem.B(0)),
            "a U8 of nought" => SecsItem.U8(0ul),
            _ => SecsItem.I8(3L),
        };

        await using var pair = EnhancedPair.Start(answer: transaction =>
            new SecsMessage(2, (byte)(transaction.F + 1), replyExpected: false)
            {
                Item = transaction.F == 49 ? SecsItem.L(Answer(), SecsItem.L()) : Answer(),
            });

        await pair.OpenAsync();
        var token = TestContext.Current.CancellationToken;

        // S2F52 and S2F54 on their own and S2F50 at the head of a list. The low byte of 256 is
        // nought, and so is FALSE: a refusal in the wrong width was a report bound and a command run.
        if (expected is { } code)
        {
            Assert.Equal(code, (await pair.Host.BindReportAsync(7, "CHAMBER-1", token)).Code);
            Assert.Equal(code, (await pair.Host.UnbindReportAsync(7, "CHAMBER-1", token)).Code);
            Assert.Equal(code, (byte)(await pair.Host.CommandAsync("CHAMBER-1", "SET", cancellationToken: token)).Acknowledgement);
        }
        else
        {
            await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.BindReportAsync(7, "CHAMBER-1", token));
            await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.UnbindReportAsync(7, "CHAMBER-1", token));
            await Assert.ThrowsAsync<SecsException>(async () =>
                await pair.Host.CommandAsync("CHAMBER-1", "SET", cancellationToken: token));
        }
    }

    // ------------------------------------------------------------- the end that answers

    [Theory(Timeout = 15_000)]
    [InlineData(null)]
    [InlineData(42u)]
    public async Task A_provider_of_the_applications_own_can_say_what_is_wrong(uint? code)
    {
        var provider = new FaultyProvider("CHAMBER-1", new ObjectAttributeError(code, "door open"));

        await using var pair = ObjectPair.Start(askerProvider: provider);
        await pair.OpenAsync();

        using var primary = new SecsMessage(14, 25, replyExpected: true) { Item = SecsItem.A("CHAMBER-1") };
        using var reply = await pair.AnswererLink.SendAsync(primary, TestContext.Current.CancellationToken);

        // The type's constructor was internal, so nothing outside this library could make one.
        Assert.Equal(code is { } known ? SecsItem.U4(known) : SecsItem.U4(), reply.Item![0]);
        Assert.Equal("door open", reply.Item[1].GetString());

        var read = await pair.Answerer.GetObjectErrorAsync("CHAMBER-1", TestContext.Current.CancellationToken);

        Assert.Equal((code, "door open"), (read!.Code, read.Text));
    }

    [Fact(Timeout = 15_000)]
    public async Task An_object_with_nothing_wrong_sends_a_code_of_nought()
    {
        await using var pair = ObjectPair.Start(askerProvider: new FaultyProvider("CHAMBER-1", null));
        await pair.OpenAsync();

        using var primary = new SecsMessage(14, 25, replyExpected: true) { Item = SecsItem.A("CHAMBER-1") };
        using var reply = await pair.AnswererLink.SendAsync(primary, TestContext.Current.CancellationToken);

        Assert.Equal(SecsItem.L(SecsItem.U4(0u), SecsItem.A(string.Empty)), reply.Item);
    }

    [Fact(Timeout = 15_000)]
    public async Task Several_providers_behind_one_still_say_what_is_wrong_with_their_own_objects()
    {
        var token = TestContext.Current.CancellationToken;

        var first = new FaultyProvider("CHAMBER-1", null);
        var second = new FaultyProvider("CHAMBER-2", new ObjectAttributeError(42, "door open"));
        var composite = new CompositeObjectProvider(first, second);

        // It inherited the interface's default, which reports none, so S14F25 on a machine with two
        // standards registered answered "nothing wrong" whatever either of them knew.
        Assert.Equal("42 door open", (await composite.GetErrorAsync("CHAMBER-2", token))?.ToString());
        Assert.Null(await composite.GetErrorAsync("CHAMBER-1", token));
        Assert.Null(await composite.GetErrorAsync("CHAMBER-9", token));

        // And a provider is asked only about an object it holds, as the interface promises it.
        Assert.Equal(["CHAMBER-1"], first.Asked);
        Assert.Equal(["CHAMBER-2"], second.Asked);
    }

    [Fact(Timeout = 15_000)]
    public async Task Several_providers_behind_one_each_run_a_query_their_own_way()
    {
        var composite = new CompositeObjectProvider(
            new FaultyProvider("CHAMBER-1", null),
            new FaultyProvider("CHAMBER-2", null));

        // This provider's instances have no attributes at all, so the interface's own filter over
        // them matches nothing. Its override does, and that is whose comparison this is.
        var matched = await composite.FindAsync(
            new ObjectRelationRequest { ObjectType = "Chamber", Attribute = "Pressure", Relation = ObjectAttributeRelation.Present },
            TestContext.Current.CancellationToken);

        Assert.Equal(["CHAMBER-1", "CHAMBER-2"], matched);
    }

    [Fact(Timeout = 15_000)]
    public void Several_providers_behind_one_answer_every_question_the_interface_has()
    {
        TestContext.Current.CancellationToken.ThrowIfCancellationRequested();

        // A member the interface adds with a default compiles without an override here, and then a
        // machine with two providers answers it as one that has neither. This is what notices.
        var map = typeof(CompositeObjectProvider).GetInterfaceMap(typeof(IObjectProvider));

        Assert.All(map.TargetMethods, static target => Assert.Equal(typeof(CompositeObjectProvider), target.DeclaringType));
    }

    /// <summary>A provider with one object, an answer about it, and a query of its own.</summary>
    private sealed class FaultyProvider(string holds, ObjectAttributeError? error) : IObjectProvider
    {
        public List<string> Asked { get; } = [];

        public ValueTask<ObjectAttributeError?> GetErrorAsync(string objectSpecification, CancellationToken cancellationToken)
        {
            Asked.Add(objectSpecification);
            return ValueTask.FromResult(error);
        }

        public ValueTask<IReadOnlyList<string>> FindAsync(ObjectRelationRequest request, CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<string>>([holds]);

        public ValueTask<IReadOnlyList<string>> GetObjectTypesAsync(CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<string>>(["Chamber"]);

        public ValueTask<IReadOnlyList<string>> GetInstancesAsync(string objectType, CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<string>>([holds]);

        public ValueTask<IReadOnlyList<string>> GetAttributeNamesAsync(
            string objectSpecification,
            string objectType,
            CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<string>>([]);

        public ValueTask<IReadOnlyList<ObjectAttributeValues>> GetAttributesAsync(
            ObjectAttributeRequest request,
            CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<ObjectAttributeValues>>(
                request.Objects.Contains(holds)
                    ? [new ObjectAttributeValues { ObjectSpecification = holds, Attributes = [] }]
                    : []);

        public ValueTask<IReadOnlyList<ObjectSetResult>> SetAttributesAsync(
            ObjectAttributeWrite write,
            CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<ObjectSetResult>>([]);
    }
}
