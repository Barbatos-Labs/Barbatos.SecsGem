// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;
using static Barbatos.SecsGem.Carriers.UnitTests.Machine;

namespace Barbatos.SecsGem.Carriers.UnitTests;

/// <summary>Bodies this library would not write, in front of each end.</summary>
public sealed class CarrierUnreadableTests
{
    private static SecsItem Pair(SecsItem name, params SecsItem[] value) => SecsItem.L([name, .. value]);

    private static SecsItem Action(
        SecsItem? dataId = null,
        SecsItem? action = null,
        SecsItem? carrier = null,
        SecsItem? port = null,
        SecsItem? attributes = null)
        => SecsItem.L(
            dataId ?? SecsItem.U4(1),
            action ?? SecsItem.A(CarrierActions.Bind),
            carrier ?? SecsItem.A(Name),
            port ?? SecsItem.U1(1),
            attributes ?? SecsItem.L());

    private static SecsItem With(string name, SecsItem value) => Action(attributes: SecsItem.L(Pair(SecsItem.A(name), value)));

    private static SecsItem? Bind(string shape) => shape switch
    {
        "whole" => Action(),
        "a port in binary" => Action(port: SecsItem.B(1)),
        "a port in four bytes" => Action(port: SecsItem.U4(1)),
        "blanks after the name" => Action(carrier: SecsItem.A(Name + "  ")),
        "a slot map in other formats" => With("SlotMap", SecsItem.L([.. Enumerable.Repeat(0, 25).Select(_ => SecsItem.U4(2))])),
        "the machine's own attributes" => Action(attributes: SecsItem.L(
            Pair(SecsItem.A("ObjID"), SecsItem.A(Name)),
            Pair(SecsItem.A("LocationID"), SecsItem.A("LP7")),
            Pair(SecsItem.A("CarrierIDStatus"), SecsItem.U1(9)))),
        "nothing" => null,
        "bare" => SecsItem.A("Bind"),
        "one item short" => SecsItem.L(SecsItem.U4(1), SecsItem.A("Bind"), SecsItem.A(Name), SecsItem.U1(1)),
        "one item long" => SecsItem.L(SecsItem.U4(1), SecsItem.A("Bind"), SecsItem.A(Name), SecsItem.U1(1), SecsItem.L(), SecsItem.L()),
        "an action that is a number" => Action(action: SecsItem.U1(1)),
        "a carrier that is a number" => Action(carrier: SecsItem.U4(1)),
        "a port past a byte" => Action(port: SecsItem.U2(257)),
        "a port below nought" => Action(port: SecsItem.I1(-1)),
        "a port that is text" => Action(port: SecsItem.A("1")),
        "a port that is a list" => Action(port: SecsItem.L()),
        "two ports" => Action(port: SecsItem.U1([1, 2])),
        "bare attributes" => Action(attributes: SecsItem.A("Capacity")),
        "an attribute with no value" => Action(attributes: SecsItem.L(Pair(SecsItem.A("Capacity")))),
        "an attribute that is no pair" => Action(attributes: SecsItem.L(SecsItem.A("Capacity"))),
        "an attribute named by a number" => Action(attributes: SecsItem.L(Pair(SecsItem.U4(1), SecsItem.U1(1)))),
        _ => throw new ArgumentOutOfRangeException(nameof(shape), shape, "no such shape."),
    };

    [Theory(Timeout = 15_000)]
    [InlineData("whole", true)]
    [InlineData("a port in binary", true)]
    [InlineData("a port in four bytes", true)]
    [InlineData("blanks after the name", true)]
    [InlineData("a slot map in other formats", true)]
    [InlineData("the machine's own attributes", true)]
    [InlineData("nothing", false)]
    [InlineData("bare", false)]
    [InlineData("one item short", false)]
    [InlineData("one item long", false)]
    [InlineData("an action that is a number", false)]
    [InlineData("a carrier that is a number", false)]
    [InlineData("a port past a byte", false)]
    [InlineData("a port below nought", false)]
    [InlineData("a port that is text", false)]
    [InlineData("a port that is a list", false)]
    [InlineData("two ports", false)]
    [InlineData("bare attributes", false)]
    [InlineData("an attribute with no value", false)]
    [InlineData("an attribute that is no pair", false)]
    [InlineData("an attribute named by a number", false)]
    public async Task An_action_is_read_whole_or_refused(string shape, bool isRead)
    {
        await using var pair = CarrierPair.Start(configure: manager => manager.SetTransferState(1, PortTransferState.ReadyToLoad));
        await pair.OpenAsync();

        using var reply = await pair.AskAsync(TestContext.Current.CancellationToken, 17, Bind(shape));

        if (isRead)
        {
            Assert.Equal((byte)CarrierAcknowledgement.Performed, reply.Item!.Items[0].FirstValueOrDefault<byte>());
            Assert.Equal(Name, pair.Manager.Port().AssociatedCarrierId);
            Assert.Equal(string.Empty, pair.Manager.Carrier().LocationId);
            Assert.Equal(shape == "a slot map in other formats" ? 25 : 0, pair.Manager.Carrier().SubstrateCount);
        }
        else
        {
            AssertSyntaxError(reply.Item!);
            Assert.Empty(pair.Manager.Carriers);
        }
    }

    public static TheoryData<string, Func<SecsItem>> ValuesThatAreNone { get; } = new()
    {
        { "Capacity", () => SecsItem.A("25") },
        { "Capacity", () => SecsItem.U2(256) },
        { "Capacity", () => SecsItem.U1() },
        { "SubstrateCount", () => SecsItem.I2(-1) },
        { "Usage", () => SecsItem.U1(1) },
        { "SlotMap", () => SecsItem.U1([1, 1]) },
        { "SlotMap", () => SecsItem.L(SecsItem.U1(1), SecsItem.U1(6)) },
        { "SlotMap", () => SecsItem.L(SecsItem.U1(1), SecsItem.A("1")) },
        { "ContentMap", () => SecsItem.A("LOT-1") },
        { "ContentMap", () => SecsItem.L(SecsItem.A("LOT-1")) },
        { "ContentMap", () => SecsItem.L(SecsItem.L(SecsItem.A("LOT-1"))) },
        { "ContentMap", () => SecsItem.L(SecsItem.L(SecsItem.A("LOT-1"), SecsItem.U1(1))) },
    };

    /// <summary>A value nobody could read is not one nobody gave: the action is not done without it.</summary>
    [Theory(Timeout = 15_000)]
    [MemberData(nameof(ValuesThatAreNone))]
    public async Task An_attribute_that_cannot_be_read_refuses_the_action_by_name(string name, Func<SecsItem> value)
    {
        await using var pair = CarrierPair.Start(configure: manager => manager.SetTransferState(1, PortTransferState.ReadyToLoad));
        await pair.OpenAsync();

        using var reply = await pair.AskAsync(TestContext.Current.CancellationToken, 17, With(name, value()));

        Assert.Equal((byte)CarrierAcknowledgement.InvalidData, reply.Item!.Items[0].FirstValueOrDefault<byte>());

        var error = Assert.Single(reply.Item.Items[1].Items.ToArray());

        Assert.Equal(ServiceErrorCodes.InvalidAttributeValue, error.Items[0].FirstValueOrDefault<uint>());
        Assert.StartsWith(name, error.Items[1].GetString(), StringComparison.Ordinal);
        Assert.Empty(pair.Manager.Carriers);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_attribute_given_twice_is_refused_and_an_action_that_takes_none_does_not_look()
    {
        await using var pair = CarrierPair.Start(configure: manager => manager.SetTransferState(1, PortTransferState.ReadyToLoad));
        await pair.OpenAsync();

        SecsItem Twice() => SecsItem.L(
            Pair(SecsItem.A("Usage"), SecsItem.A("A")),
            Pair(SecsItem.A("Usage"), SecsItem.A("B")));

        using var refused = await pair.AskAsync(TestContext.Current.CancellationToken, 17, Action(attributes: Twice()));

        Assert.Equal(
            ServiceErrorCodes.ParametersImproperlySpecified,
            Assert.Single(refused.Item!.Items[1].Items.ToArray()).Items[0].FirstValueOrDefault<uint>());
        Assert.Empty(pair.Manager.Carriers);

        Accepted(pair.Manager.Do(CarrierActions.Bind, portId: 1));

        using var done = await pair.AskAsync(TestContext.Current.CancellationToken, 17, Action(action: SecsItem.A(CarrierActions.CancelBind), attributes: Twice()));

        Assert.Equal((byte)CarrierAcknowledgement.Performed, done.Item!.Items[0].FirstValueOrDefault<byte>());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_port_that_is_not_given_is_not_port_nought()
    {
        await using var pair = CarrierPair.Start(configure: manager =>
        {
            manager.AddPort(0);
            manager.SetServiceStatus(0, inService: true);
            manager.SetTransferState(0, PortTransferState.ReadyToLoad);
        });
        await pair.OpenAsync();

        using var none = await pair.AskAsync(TestContext.Current.CancellationToken, 17, Action(port: SecsItem.U1()));

        Assert.Equal(
            ServiceErrorCodes.InsufficientParameters,
            Assert.Single(none.Item!.Items[1].Items.ToArray()).Items[0].FirstValueOrDefault<uint>());

        using var nought = await pair.AskAsync(TestContext.Current.CancellationToken, 17, Action(port: SecsItem.U1(0)));

        Assert.Equal((byte)CarrierAcknowledgement.Performed, nought.Item!.Items[0].FirstValueOrDefault<byte>());
        Assert.Equal(Name, pair.Manager.Port(0).AssociatedCarrierId);
    }

    private static SecsItem? Other(string shape) => shape switch
    {
        "25 bare" => SecsItem.A("ReserveAtPort"),
        "25 short" => SecsItem.L(SecsItem.A("ReserveAtPort"), SecsItem.U1(1)),
        "25 port" => SecsItem.L(SecsItem.A("ReserveAtPort"), SecsItem.U2(257), SecsItem.L()),
        "25 action" => SecsItem.L(SecsItem.U1(1), SecsItem.U1(1), SecsItem.L()),
        "25 pairs" => SecsItem.L(SecsItem.A("ReserveAtPort"), SecsItem.U1(1), SecsItem.L(SecsItem.A("x"))),
        "27 bare" => SecsItem.U1(1),
        "27 mode" => SecsItem.L(SecsItem.A("1"), SecsItem.L()),
        "27 mode past a byte" => SecsItem.L(SecsItem.U2(257), SecsItem.L()),
        "27 bare port" => SecsItem.L(SecsItem.U1(1), SecsItem.U1(1)),
        "27 a port that is text" => SecsItem.L(SecsItem.U1(1), SecsItem.L(SecsItem.U1(1), SecsItem.A("2"))),
        "27 a port that is none" => SecsItem.L(SecsItem.U1(1), SecsItem.L(SecsItem.U1(1), SecsItem.U1())),
        "29 bare" => SecsItem.A("LP1"),
        "29 long" => Tag(5),
        "29 place" => SecsItem.L(SecsItem.U1(1), SecsItem.A("x"), SecsItem.A("x"), SecsItem.U4(1)),
        "29 length" => SecsItem.L(SecsItem.A("x"), SecsItem.A("x"), SecsItem.A("x"), SecsItem.A("8")),
        "29 length past four bytes" => SecsItem.L(SecsItem.A("x"), SecsItem.A("x"), SecsItem.A("x"), SecsItem.U8(1ul << 33)),
        "31 short" => Tag(4),
        "31 data" => SecsItem.L(SecsItem.A("x"), SecsItem.A("x"), SecsItem.A("x"), SecsItem.U4(1), SecsItem.U1(1)),
        _ => null,
    };

    private static SecsItem Tag(int count)
        => SecsItem.L([.. Enumerable.Range(0, count).Select(index => index == 3 ? SecsItem.U4(1) : SecsItem.A("x"))]);

    [Theory(Timeout = 15_000)]
    [InlineData("25 nothing")]
    [InlineData("25 bare")]
    [InlineData("25 short")]
    [InlineData("25 port")]
    [InlineData("25 action")]
    [InlineData("25 pairs")]
    [InlineData("27 nothing")]
    [InlineData("27 bare")]
    [InlineData("27 mode")]
    [InlineData("27 mode past a byte")]
    [InlineData("27 bare port")]
    [InlineData("27 a port that is text")]
    [InlineData("27 a port that is none")]
    [InlineData("29 nothing")]
    [InlineData("29 bare")]
    [InlineData("29 long")]
    [InlineData("29 place")]
    [InlineData("29 length")]
    [InlineData("29 length past four bytes")]
    [InlineData("31 nothing")]
    [InlineData("31 short")]
    [InlineData("31 data")]
    public async Task Every_other_request_is_read_whole_or_refused(string shape)
    {
        var tags = new RecordingTags();
        await using var pair = CarrierPair.Start(
            configure: manager => manager.SetTransferState(1, PortTransferState.ReadyToLoad),
            tags: tags);
        await pair.OpenAsync();

        var before = pair.Manager.Picture();
        var function = byte.Parse(shape[..2], System.Globalization.CultureInfo.InvariantCulture);

        using var reply = await pair.AskAsync(TestContext.Current.CancellationToken, function, Other(shape));

        if (function == 27)
        {
            // Which port it was about is one of the things that were not read.
            var entry = Assert.Single(reply.Item!.Items[1].Items.ToArray());

            Assert.Equal(0, entry.Items[0].Count);
            Assert.Equal(ServiceErrorCodes.SyntaxError, entry.Items[1].FirstValueOrDefault<uint>());
        }
        else
        {
            AssertSyntaxError(function == 29 ? reply.Item!.Items[1] : reply.Item!);
        }

        Assert.Equal(before, pair.Manager.Picture());
        Assert.Empty(tags.Asked);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("text")]
    [InlineData("two")]
    [InlineData("twice")]
    public async Task A_service_status_is_given_once_as_nought_or_one(string shape)
    {
        await using var pair = CarrierPair.Start();
        await pair.OpenAsync();

        SecsItem Status(SecsItem value) => Pair(SecsItem.A("ServiceStatus"), value);

        using var reply = await pair.AskAsync(TestContext.Current.CancellationToken, 25, SecsItem.L(
            SecsItem.A(PortActions.ChangeServiceStatus),
            SecsItem.U1(1),
            shape switch
            {
                "text" => SecsItem.L(Status(SecsItem.A("0"))),
                "two" => SecsItem.L(Status(SecsItem.U1(2))),
                _ => SecsItem.L(Status(SecsItem.U1(0)), Status(SecsItem.U1(0))),
            }));

        Assert.Equal(
            ServiceErrorCodes.ParametersImproperlySpecified,
            Assert.Single(reply.Item!.Items[1].Items.ToArray()).Items[0].FirstValueOrDefault<uint>());
        Assert.True(pair.Manager.Port().IsInService);
    }

    // -------------------------------------------------------------- in front of the host

    [Theory(Timeout = 15_000)]
    [InlineData("nothing")]
    [InlineData("bare")]
    [InlineData("a CAACK that is text")]
    [InlineData("a CAACK past a byte")]
    [InlineData("bare errors")]
    [InlineData("an error that is no pair")]
    public async Task A_reply_that_cannot_be_read_throws(string shape)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = CarrierPair.Start(answer: transaction =>
        {
            SecsItem? result = shape switch
            {
                "nothing" => null,
                "bare" => SecsItem.U1(0),
                "a CAACK that is text" => SecsItem.L(SecsItem.A("0"), SecsItem.L()),
                "a CAACK past a byte" => SecsItem.L(SecsItem.U2(256), SecsItem.L()),
                "bare errors" => SecsItem.L(SecsItem.U1(0), SecsItem.A("x")),
                _ => SecsItem.L(SecsItem.U1(0), SecsItem.L(SecsItem.U4(3))),
            };

            return new SecsMessage(3, (byte)(transaction.F + 1), replyExpected: false)
            {
                Item = transaction.F == 29 && result is not null ? SecsItem.L(SecsItem.A("x"), result) : result,
            };
        });
        await pair.OpenAsync();

        Func<Task>[] asks =
        [
            async () => await pair.Host.BindAsync(Name, 1, cancellationToken: token),
            async () => await pair.Host.CancelAllCarrierOutAsync(token),
            async () => await pair.Host.ReserveAtPortAsync(1, token),
            async () => await pair.Host.ChangeAccessAsync(PortAccessMode.Auto, [1], token),
            async () => await pair.Host.ReadTagAsync(new CarrierTagRequest(), token),
            async () => await pair.Host.WriteTagAsync(new CarrierTagRequest(), "x", token),
        ];

        for (var index = 0; index < asks.Length; index++)
        {
            var thrown = await Assert.ThrowsAsync<SecsException>(asks[index]);

            Assert.Contains($"S3F{(int[])[18, 20, 26, 28, 30, 32] switch { var all => all[index] }} ", thrown.Message, StringComparison.Ordinal);
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task Data_that_is_not_text_is_not_a_tag()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = CarrierPair.Start(answer: _ => new SecsMessage(3, 30, replyExpected: false)
        {
            Item = SecsItem.L(SecsItem.U1(1), SecsItem.L(SecsItem.U1(0), SecsItem.L())),
        });
        await pair.OpenAsync();

        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.ReadTagAsync(new CarrierTagRequest(), token));
    }

    [Theory(Timeout = 15_000)]
    [InlineData(6, CarrierAcknowledgement.PerformedWithErrors)]
    [InlineData(7, CarrierAcknowledgement.Other)]
    [InlineData(63, CarrierAcknowledgement.Other)]
    [InlineData(255, CarrierAcknowledgement.Other)]
    public async Task A_code_that_is_reserved_is_not_the_nearest_one_and_not_a_yes(int code, CarrierAcknowledgement read)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = CarrierPair.Start(answer: transaction => new SecsMessage(3, (byte)(transaction.F + 1), replyExpected: false)
        {
            Item = SecsItem.L(SecsItem.U1((byte)code), SecsItem.L()),
        });
        await pair.OpenAsync();

        var result = await pair.Host.ReserveAtPortAsync(1, token);

        Assert.Equal(read, result.Acknowledgement);
        Assert.False(result.IsAccepted);
        Assert.Equal(read, (await pair.Host.ChangeAccessAsync(PortAccessMode.Auto, [], token)).Acknowledgement);
    }

    /// <summary>That a port did not change is worth knowing even where which one it was is not.</summary>
    [Fact(Timeout = 15_000)]
    public async Task A_port_that_cannot_be_read_keeps_its_place_in_the_refusal()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = CarrierPair.Start(answer: _ => new SecsMessage(3, 28, replyExpected: false)
        {
            Item = SecsItem.L(
                SecsItem.U1(6),
                SecsItem.L(
                    SecsItem.L(SecsItem.A("LP1"), SecsItem.U4(17), SecsItem.A("busy")),
                    SecsItem.L(SecsItem.U1(2), SecsItem.A("x"), SecsItem.U1(1)))),
        });
        await pair.OpenAsync();

        var result = await pair.Host.ChangeAccessAsync(PortAccessMode.Auto, [1, 2], token);

        Assert.Equal([null, (byte?)2], result.Errors.Select(one => one.PortId));
        Assert.Equal([17u, null], result.Errors.Select(one => one.Error.Code));
        Assert.Equal(["busy", ""], result.Errors.Select(one => one.Error.Text));
        Assert.StartsWith("port ?", result.Errors[0].ToString(), StringComparison.Ordinal);
    }

    private static void AssertSyntaxError(SecsItem result)
    {
        Assert.Equal((byte)CarrierAcknowledgement.InvalidData, result.Items[0].FirstValueOrDefault<byte>());
        Assert.Equal(
            ServiceErrorCodes.SyntaxError,
            Assert.Single(result.Items[1].Items.ToArray()).Items[0].FirstValueOrDefault<uint>());
    }
}
