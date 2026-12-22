// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Objects.UnitTests;

/// <summary>An <c>OBJSPEC</c> or an <c>OBJTYPE</c> that is not text is refused, not read as empty.</summary>
/// <remarks>
/// An empty <c>OBJTYPE</c> means whichever object has that name, so a type nobody could read used to
/// widen the request: a delete of one kind of object was carried out on another.
/// </remarks>
public sealed class ObjectNameFieldTests
{
    private const string Id = "CAR-001";

    private static ObjectInMemoryProvider Carriers()
    {
        var provider = new ObjectInMemoryProvider();

        provider.Add(Id, "Carrier");
        provider.Set(Id, "LotId", SecsItem.A("LOT-7"));

        // And one with no name at all, which is what an unreadable OBJSPEC used to address.
        provider.Add(string.Empty, "Carrier");
        provider.Set(string.Empty, "LotId", SecsItem.A("LOT-0"));

        return provider;
    }

    private static SecsItem Body(byte stream, byte function, SecsItem specification, SecsItem type)
    {
        var attributes = SecsItem.L(SecsItem.L(SecsItem.A("LotId"), SecsItem.A("LOT-9")));

        return (stream, function) switch
        {
            (1, 19) => SecsItem.L(type, specification, SecsItem.L()),
            (14, 1) => SecsItem.L(specification, type, SecsItem.L()),
            (14, 3) => SecsItem.L(specification, type, attributes),
            (14, 7) => SecsItem.L(type, specification),
            (14, 11) => SecsItem.L(type, SecsItem.A("LotId"), SecsItem.U1(6), SecsItem.A("LOT-7")),
            (14, 17) => SecsItem.L(specification, type),
            _ => throw new ArgumentOutOfRangeException(nameof(function)),
        };
    }

    private static async Task<SecsMessage> AskAsync(
        ObjectPair pair, byte stream, byte function, SecsItem specification, SecsItem type, CancellationToken token)
    {
        using var primary = new SecsMessage(stream, function, replyExpected: true)
        {
            Item = Body(stream, function, specification, type),
        };

        return await pair.AskerLink.SendAsync(primary, token);
    }

    /// <summary>Whether a reply is this end saying it did nothing.</summary>
    private static bool IsRefusal(byte stream, byte function, SecsItem body) => (stream, function) switch
    {
        // ERRCODE above nought, beside a sentence about the field.
        (1, 19) => body[1].FirstValueOrDefault<uint>() == 1
            && body[2].GetString().Contains("not text", StringComparison.Ordinal),
        (14, 1) or (14, 11) or (14, 17) => body.Count == 0,
        (14, 3) or (14, 7) => body[1].FirstValueOrDefault<byte>() != 0,
        _ => throw new ArgumentOutOfRangeException(nameof(function)),
    };

    public static TheoryData<byte, byte> Rows => new()
    {
        { 1, 19 }, { 14, 1 }, { 14, 3 }, { 14, 7 }, { 14, 11 }, { 14, 17 },
    };

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(Rows))]
    public async Task A_type_that_is_not_text_is_refused_and_an_empty_one_still_means_any(byte stream, byte function)
    {
        var token = TestContext.Current.CancellationToken;
        var provider = Carriers();
        var log = new RecordingLogger<ObjectServices>();
        await using var pair = ObjectPair.Start(provider, answererLogger: log);
        await pair.OpenAsync();

        foreach (var type in new[] { SecsItem.U4(7), SecsItem.F4(1.5f), SecsItem.L(SecsItem.A("Carrier"), SecsItem.A("Port")) })
        {
            using var refused = await AskAsync(pair, stream, function, SecsItem.A(Id), type, token);

            Assert.True(IsRefusal(stream, function, refused.Item!), refused.Item!.ToString());
        }

        Assert.Equal("LOT-7", await LotAsync(provider, Id, token));

        // S14F12 is a list of names, and no name is also what a type nobody has comes to. The log is
        // where a query that could not be read differs from one that found nothing.
        if (function is 11)
        {
            Assert.Equal(3, log.From(LogLevel.Warning).Count(m => m.Contains("S14F11", StringComparison.Ordinal)));
        }

        // Nothing at all still means any type, and the word still means itself. A delete is only
        // asked the second way, because it can only be asked once, and a search has to name one.
        if (function is not 7 and not 11)
        {
            using var any = await AskAsync(pair, stream, function, SecsItem.A(Id), SecsItem.L(), token);
            Assert.False(IsRefusal(stream, function, any.Item!), any.Item!.ToString());
        }

        using var named = await AskAsync(pair, stream, function, SecsItem.A(Id), SecsItem.A("Carrier"), token);
        Assert.False(IsRefusal(stream, function, named.Item!), named.Item!.ToString());
    }

    [Theory(Timeout = 15_000)]
    [InlineData(1, 19)]
    [InlineData(14, 1)]
    [InlineData(14, 3)]
    [InlineData(14, 17)]
    public async Task A_specification_that_is_not_text_does_not_reach_the_object_with_no_name(byte stream, byte function)
    {
        var token = TestContext.Current.CancellationToken;
        var provider = Carriers();
        await using var pair = ObjectPair.Start(provider);
        await pair.OpenAsync();

        foreach (var specification in new[] { SecsItem.U4(7), SecsItem.L(SecsItem.A(Id), SecsItem.A("B")) })
        {
            using var refused = await AskAsync(pair, stream, function, specification, SecsItem.A("Carrier"), token);

            Assert.True(IsRefusal(stream, function, refused.Item!), refused.Item!.ToString());
        }

        Assert.Equal("LOT-0", await LotAsync(provider, string.Empty, token));

        // An empty one the host sent is a name it wrote, and here an object has it.
        using var empty = await AskAsync(pair, stream, function, SecsItem.A(string.Empty), SecsItem.A("Carrier"), token);
        Assert.False(IsRefusal(stream, function, empty.Item!), empty.Item!.ToString());
    }

    [Fact(Timeout = 15_000)]
    public async Task An_action_on_an_object_or_a_type_that_is_not_text_is_put_to_nobody()
    {
        var token = TestContext.Current.CancellationToken;
        var acting = new Acting();
        await using var pair = ObjectPair.Start(askerProvider: acting);
        await pair.OpenAsync();

        async Task<byte> ActAsync(SecsItem specification, SecsItem type)
        {
            using var primary = new SecsMessage(14, 9, replyExpected: true)
            {
                Item = SecsItem.L(specification, type, SecsItem.A("HOLD"), SecsItem.L()),
            };

            using var reply = await pair.AnswererLink.SendAsync(primary, token);

            return reply.Item![1].FirstValueOrDefault<byte>();
        }

        Assert.Equal((byte)ObjectAcknowledgement.Error, await ActAsync(SecsItem.U4(7), SecsItem.A("Carrier")));
        Assert.Equal((byte)ObjectAcknowledgement.Error, await ActAsync(SecsItem.A(Id), SecsItem.U4(7)));
        Assert.Empty(acting.Asked);

        Assert.Equal((byte)ObjectAcknowledgement.Successful, await ActAsync(SecsItem.A(Id), SecsItem.A(string.Empty)));
        Assert.Equal((byte)ObjectAcknowledgement.Successful, await ActAsync(SecsItem.A(string.Empty), SecsItem.A("Carrier")));
        Assert.Equal([(Id, string.Empty), (string.Empty, "Carrier")], acting.Asked);
    }

    private static async Task<string> LotAsync(ObjectInMemoryProvider provider, string id, CancellationToken token)
        => Assert.Single(Assert.Single(await provider.GetAttributesAsync(
            new ObjectAttributeRequest { Objects = [id], Attributes = ["LotId"] }, token)).Attributes).Value.GetString();

    /// <summary>A provider that records what it was asked to act on, and says it did.</summary>
    private sealed class Acting : IObjectProvider
    {
        public List<(string Object, string Type)> Asked { get; } = [];

        public ValueTask<IReadOnlyList<ObjectActionResult>> ActAsync(ObjectActionRequest request, CancellationToken cancellationToken)
        {
            Asked.Add((request.Objects[0], request.ObjectType));

            return ValueTask.FromResult<IReadOnlyList<ObjectActionResult>>(
                [new ObjectActionResult { ObjectSpecification = request.Objects[0], Acknowledgement = ObjectAcknowledgement.Successful }]);
        }

        public ValueTask<IReadOnlyList<string>> GetObjectTypesAsync(CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<string>>([]);

        public ValueTask<IReadOnlyList<string>> GetInstancesAsync(string objectType, CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<string>>([]);

        public ValueTask<IReadOnlyList<string>> GetAttributeNamesAsync(string objectSpecification, string objectType, CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<string>>([]);

        public ValueTask<IReadOnlyList<ObjectAttributeValues>> GetAttributesAsync(ObjectAttributeRequest request, CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<ObjectAttributeValues>>([]);

        public ValueTask<IReadOnlyList<ObjectSetResult>> SetAttributesAsync(ObjectAttributeWrite write, CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<ObjectSetResult>>([]);
    }
}
