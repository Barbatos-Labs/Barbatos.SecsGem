// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;
using Barbatos.SecsGem.Testing;

namespace Barbatos.SecsGem.ControlJobs.UnitTests;

/// <summary>An attribute value this end cannot read is refused, and changes nothing.</summary>
/// <remarks>
/// A list with one unreadable entry is refused whole: a job with the other entries is another job than the
/// one the host asked for, and an empty list of carriers is a job with no material.
/// </remarks>
public class ControlJobUnreadableValueTests
{
    private const string Type = ControlJobObjectProvider.ControlJobType;

    private static SecsItem ProcessJob(SecsItem name, SecsItem? controls = null, SecsItem? outputs = null)
        => SecsItem.L(SecsItem.L(name, controls ?? SecsItem.L(), outputs ?? SecsItem.L()));

    private static SecsItem Rule(SecsItem name, SecsItem value) => SecsItem.L(SecsItem.L(name, value));

    private static SecsItem Slots(SecsItem carrier, params SecsItem[] slots) => SecsItem.L(carrier, SecsItem.L(slots));

    // Every value is one step away from one that is read.
    private static readonly Dictionary<string, Func<SecsItem>> Values = new(StringComparer.Ordinal)
    {
        ["CarrierInputSpec: one carrier and no list"] = static () => SecsItem.A("CAR-009"),
        ["CarrierInputSpec: one number among names"] = static () => SecsItem.L(SecsItem.A("CAR-001"), SecsItem.U4(9)),
        ["CarrierInputSpec: one blank among names"] = static () => SecsItem.L(SecsItem.A("CAR-001"), SecsItem.A(" ")),
        ["CarrierInputSpec: an empty item"] = static () => SecsItem.A(string.Empty),
        ["ProcessOrderMgmt: before the first code"] = static () => SecsItem.U1(0),
        ["ProcessOrderMgmt: past the last code"] = static () => SecsItem.U1(4),
        ["ProcessOrderMgmt: a word"] = static () => SecsItem.A("LIST"),
        ["ProcessOrderMgmt: two codes"] = static () => SecsItem.U1(1, 2),
        ["ProcessOrderMgmt: no code"] = static () => SecsItem.U1(),
        ["ProcessingCtrlSpec: a recipe"] = static () => SecsItem.A("RECIPE-A"),
        ["ProcessingCtrlSpec: no process job"] = static () => SecsItem.L(),
        ["ProcessingCtrlSpec: names and no rules"] = static () => SecsItem.L(SecsItem.A("PJ-1")),
        ["ProcessingCtrlSpec: two layers of three"] = static () => SecsItem.L(SecsItem.L(SecsItem.A("PJ-1"), SecsItem.L())),
        ["ProcessingCtrlSpec: a blank name"] = static () => ProcessJob(SecsItem.A(string.Empty)),
        ["ProcessingCtrlSpec: control rules that are no list"] = static () => ProcessJob(SecsItem.A("PJ-1"), controls: SecsItem.A("SKIP")),
        ["ProcessingCtrlSpec: a control rule with no name"] = static ()
            => ProcessJob(SecsItem.A("PJ-1"), controls: Rule(SecsItem.A(string.Empty), SecsItem.U1(1))),
        ["ProcessingCtrlSpec: a control rule that is a list"] = static ()
            => ProcessJob(SecsItem.A("PJ-1"), controls: Rule(SecsItem.A("SKIP"), SecsItem.L())),
        ["ProcessingCtrlSpec: a control rule with no value"] = static ()
            => ProcessJob(SecsItem.A("PJ-1"), controls: SecsItem.L(SecsItem.L(SecsItem.A("SKIP")))),
        ["ProcessingCtrlSpec: output rules that are no list"] = static () => ProcessJob(SecsItem.A("PJ-1"), outputs: SecsItem.U1(4)),
        ["ProcessingCtrlSpec: an output rule about no status"] = static ()
            => ProcessJob(SecsItem.A("PJ-1"), outputs: Rule(SecsItem.U1(), SecsItem.U1(1))),
        ["ProcessingCtrlSpec: an output rule that is a list"] = static ()
            => ProcessJob(SecsItem.A("PJ-1"), outputs: Rule(SecsItem.U1(4), SecsItem.L())),
        ["MtrlOutSpec: no list"] = static () => SecsItem.A("CAR-002"),
        ["MtrlOutSpec: one side"] = static () => SecsItem.L(SecsItem.L(Slots(SecsItem.A("CAR-001")))),
        ["MtrlOutSpec: a source that is a name"] = static ()
            => SecsItem.L(SecsItem.L(SecsItem.A("CAR-001"), Slots(SecsItem.A("CAR-002")))),
        ["MtrlOutSpec: a destination that is a name"] = static ()
            => SecsItem.L(SecsItem.L(Slots(SecsItem.A("CAR-001")), SecsItem.A("CAR-002"))),
        ["MtrlOutSpec: slots of no carrier"] = static ()
            => SecsItem.L(SecsItem.L(Slots(SecsItem.A(string.Empty)), Slots(SecsItem.A("CAR-002")))),
        ["MtrlOutSpec: a slot past the last one there is"] = static ()
            => SecsItem.L(SecsItem.L(Slots(SecsItem.A("CAR-001"), SecsItem.U2(256)), Slots(SecsItem.A("CAR-002")))),
        ["MtrlOutByStatus: a status past the last one there is"] = static ()
            => SecsItem.L(SecsItem.L(SecsItem.U2(256), Slots(SecsItem.A("CAR-003")))),
        ["MtrlOutByStatus: a destination that is a name"] = static ()
            => SecsItem.L(SecsItem.L(SecsItem.U1(4), SecsItem.A("CAR-003"))),
        ["MtrlOutByStatus: no list"] = static () => SecsItem.U1(4),
        ["PauseEvent: one event and no list"] = static () => SecsItem.U4(7),
        ["PauseEvent: a word among numbers"] = static () => SecsItem.L(SecsItem.U4(7), SecsItem.A("LOT END")),
        ["PauseEvent: a negative event"] = static () => SecsItem.L(SecsItem.I4(-7)),
        ["DataCollectionPlan: a number"] = static () => SecsItem.U1(1),
        ["DataCollectionPlan: a list"] = static () => SecsItem.L(SecsItem.A("PLAN-A")),
    };

    public static TheoryData<string> Unreadable => [.. Values.Keys];

    private static (string Name, SecsItem Value) Attribute(string row) => (row[..row.IndexOf(':', StringComparison.Ordinal)], Values[row]());

    private static (ControlJobManager Manager, ControlJobObjectProvider Provider) Loaded()
    {
        var manager = new ControlJobManager();

        Assert.True(manager.Create("CJ-1", TestJob.Everything).IsAccepted);

        return (manager, new ControlJobObjectProvider(manager));
    }

    [Theory]
    [MemberData(nameof(Unreadable))]
    public async Task A_value_that_cannot_be_read_is_refused_and_leaves_the_job_alone(string row)
    {
        var (manager, provider) = Loaded();

        // The one before it is not written either.
        var other = row.StartsWith("DataCollectionPlan", StringComparison.Ordinal)
            ? ("ProcessOrderMgmt", SecsItem.U1(1))
            : ("DataCollectionPlan", SecsItem.A("PLAN-B"));

        Assert.Equal([ServiceErrorCodes.InvalidAttributeValue], await provider.TellAsync(Type, "CJ-1", other, Attribute(row)));
        TestJob.AssertEverything(Assert.Single(manager.Jobs));
    }

    [Theory]
    [MemberData(nameof(Unreadable))]
    public async Task A_create_carrying_one_queues_no_job(string row)
    {
        var (manager, provider) = Loaded();

        (string Name, SecsItem Value)[] attributes = row.StartsWith("ProcessingCtrlSpec", StringComparison.Ordinal)
            ? [Attribute(row)]
            : [TestJob.Processing(), Attribute(row)];

        var made = await provider.MakeAsync(Type, "CJ-2", attributes);

        Assert.Equal([ServiceErrorCodes.InvalidAttributeValue], made.Errors.Codes());
        Assert.Equal(string.Empty, made.ObjectId);
        Assert.Single(manager.Jobs);
    }

    [Theory]
    [InlineData("a word")]
    [InlineData("a code")]
    [InlineData("two flags")]
    [InlineData("no flag")]
    [InlineData("a list")]
    public async Task A_start_method_is_a_flag_and_a_job_never_starts_itself_for_want_of_reading_it(string shape)
    {
        var (manager, provider) = Loaded();

        var value = shape switch
        {
            "a word" => SecsItem.A("HostInitiated"),
            "a code" => SecsItem.F4(1f),
            "two flags" => SecsItem.Boolean(false, false),
            "no flag" => SecsItem.Boolean(),
            _ => SecsItem.L(SecsItem.Boolean(false)),
        };

        var made = await provider.MakeAsync(Type, "CJ-2", TestJob.Processing(), ("StartMethod", value));

        Assert.Equal([ServiceErrorCodes.InvalidAttributeValue], made.Errors.Codes());
        Assert.Single(manager.Jobs);
    }

    [Fact]
    public async Task What_the_host_left_empty_is_said_and_means_none()
    {
        var (manager, provider) = Loaded();

        Assert.Empty(await provider.TellAsync(
            Type,
            "CJ-1",
            ("CarrierInputSpec", SecsItem.L()),
            ("MtrlOutSpec", SecsItem.L()),
            ("MtrlOutByStatus", SecsItem.L()),
            ("PauseEvent", SecsItem.L()),
            ("DataCollectionPlan", SecsItem.A(string.Empty))));

        var job = manager.Find("CJ-1")!;

        Assert.Empty(job.Carriers);
        Assert.Empty(job.MaterialOutput);
        Assert.Empty(job.MaterialOutputByStatus);
        Assert.Empty(job.PauseEventIds);
        Assert.Equal(string.Empty, job.DataCollectionPlan);
        Assert.Equal(2, job.Processing.Count);
    }

    [Fact]
    public async Task A_rule_outlives_the_message_it_came_in()
    {
        var (manager, provider) = Loaded();
        var values = Enumerable.Range(0, 2_000).Select(static index => (ushort)index).ToArray();

        // Decoded, because an array over 1024 bytes that came off a link borrows its buffer.
        using (var arrived = SecsItem.Decode(ProcessJob(SecsItem.A("PJ-1"), Rule(SecsItem.A("CURVE"), SecsItem.U2(values))).ToByteArray()))
        {
            Assert.Empty(await provider.TellAsync(Type, "CJ-1", ("ProcessingCtrlSpec", arrived)));
        }

        using var kept = Assert.Single(Assert.Single(manager.Find("CJ-1")!.Processing).ControlRules).CreateValue();

        Assert.Equal(SecsItem.U2(values), kept);
    }

    [Fact]
    public void A_rule_and_a_slot_need_what_names_them()
    {
        Assert.Throws<ArgumentException>(static () => new ControlJobProcessing(string.Empty));
        Assert.Throws<ArgumentException>(static () => new ControlJobSlots(string.Empty));
        Assert.Throws<ArgumentException>(static () => ControlJobControlRule.Of(string.Empty, SecsItem.U1(1)));
        Assert.Throws<ArgumentException>(static () => ControlJobControlRule.Of("SKIP", SecsItem.L()));
        Assert.Throws<ArgumentException>(static () => ControlJobOutputRule.Of(4, SecsItem.L()));
        Assert.Throws<ArgumentNullException>(static () => ControlJobOutputRule.Of(4, null!));
    }
}
