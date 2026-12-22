// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.ControlJobs.UnitTests;

/// <summary>An attribute value this end cannot read is refused, and changes nothing.</summary>
/// <remarks>
/// The two values that decided something were the worst of the four: a carrier list holding one
/// number emptied the job of its material, and a start method nobody could read was
/// <see cref="ControlJobStartMethod.Automatic"/>, so the job started by itself.
/// </remarks>
public class ControlJobUnreadableValueTests
{
    private static (ControlJobManager Manager, ControlJobObjectProvider Provider) Loaded()
    {
        var manager = new ControlJobManager();

        Assert.True(manager.Create(
            "CJ-1",
            ["CAR-001", "CAR-002"],
            ControlJobStartMethod.HostInitiated,
            "FIFO",
            "RECIPE-A").IsAccepted);

        return (manager, new ControlJobObjectProvider(manager));
    }

    private static void AssertUntouched(ControlJobManager manager)
    {
        var job = Assert.Single(manager.Jobs);

        Assert.Equal(["CAR-001", "CAR-002"], job.Carriers);
        Assert.Equal(ControlJobStartMethod.HostInitiated, job.StartMethod);
        Assert.Equal(("FIFO", "RECIPE-A"), (job.ProcessOrder, job.ProcessingSpecification));
    }

    public static TheoryData<string, string> Unreadable => new()
    {
        { "CarrierInputSpec", "a number" },
        { "CarrierInputSpec", "one number in a list" },
        { "CarrierInputSpec", "one number among names" },
        { "CarrierInputSpec", "a blank among names" },
        { "CarrierInputSpec", "a blank" },
        { "StartMethod", "a misspelling" },
        { "StartMethod", "a code nobody defined" },
        { "StartMethod", "several codes" },
        { "StartMethod", "a list" },
        { "StartMethod", "a float" },
        { "StartMethod", "nothing" },
        { "StartMethod", "no bytes" },
        { "ProcessOrderMgmt", "a number" },
        { "ProcessOrderMgmt", "a list" },
        { "ProcessingCtrlSpec", "a number" },
        { "ProcessingCtrlSpec", "a list" },
    };

    private static SecsItem Shape(string shape) => shape switch
    {
        "a number" => SecsItem.U4(9),
        "one number in a list" => SecsItem.L(SecsItem.U4(9)),
        "one number among names" => SecsItem.L(SecsItem.A("CAR-001"), SecsItem.U4(9)),
        "a blank among names" => SecsItem.L(SecsItem.A("CAR-001"), SecsItem.A(string.Empty)),
        "a blank" => SecsItem.A(" "),
        "a misspelling" => SecsItem.A("HostInitated"),
        "a code nobody defined" => SecsItem.U1(2),
        "several codes" => SecsItem.U1(1, 0),
        "a list" => SecsItem.L(SecsItem.A("HostInitiated")),
        "a float" => SecsItem.F4(1f),
        "nothing" => SecsItem.A(string.Empty),
        "no bytes" => SecsItem.B(),
        _ => throw new ArgumentOutOfRangeException(nameof(shape)),
    };

    private static async Task<ObjectAcknowledgement> SetAsync(
        ControlJobObjectProvider provider,
        string specification,
        CancellationToken token,
        params (string Name, SecsItem Value)[] attributes)
        => Assert.Single(await provider.SetAttributesAsync(
            new ObjectAttributeWrite
            {
                Objects = [specification],
                Attributes = [.. attributes.Select(pair => new ObjectAttribute { Name = pair.Name, Value = pair.Value })],
            },
            token)).Acknowledgement;

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(Unreadable))]
    public async Task A_value_that_cannot_be_read_is_refused_and_leaves_the_job_alone(string name, string shape)
    {
        var token = TestContext.Current.CancellationToken;
        var (manager, provider) = Loaded();

        Assert.Equal(ObjectAcknowledgement.Error, await SetAsync(provider, "CJ-1", token, (name, Shape(shape))));
        AssertUntouched(manager);

        // The ones before it are not written either.
        Assert.Equal(
            ObjectAcknowledgement.Error,
            await SetAsync(
                provider,
                "CJ-1",
                token,
                ("ProcessOrderMgmt", SecsItem.A("LIFO")),
                ("ProcessingCtrlSpec", SecsItem.A("RECIPE-B")),
                (name, Shape(shape))));

        AssertUntouched(manager);
    }

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(Unreadable))]
    public async Task A_create_carrying_one_queues_no_job(string name, string shape)
    {
        var token = TestContext.Current.CancellationToken;
        var (manager, provider) = Loaded();

        var created = await provider.CreateAsync(
            new ObjectCreateRequest
            {
                ObjectType = ControlJobObjectProvider.ControlJobType,
                Attributes =
                [
                    new ObjectAttribute { Name = "ObjID", Value = SecsItem.A("CJ-2") },
                    new ObjectAttribute { Name = name, Value = Shape(shape) },
                ],
            },
            token);

        Assert.Equal(ObjectAcknowledgement.Error, created.Acknowledgement);
        Assert.Equal(string.Empty, created.ObjectId);
        AssertUntouched(manager);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_job_named_by_a_number_is_not_named_by_the_machine_instead()
    {
        var token = TestContext.Current.CancellationToken;
        var (manager, provider) = Loaded();

        var created = await provider.CreateAsync(
            new ObjectCreateRequest
            {
                ObjectType = ControlJobObjectProvider.ControlJobType,
                Attributes = [new ObjectAttribute { Name = "ObjID", Value = SecsItem.U4(17) }],
            },
            token);

        Assert.Equal(ObjectAcknowledgement.Error, created.Acknowledgement);
        AssertUntouched(manager);
    }

    [Fact(Timeout = 15_000)]
    public async Task What_the_host_left_out_or_left_empty_keeps_its_meaning()
    {
        var token = TestContext.Current.CancellationToken;
        var (manager, provider) = Loaded();

        var created = await provider.CreateAsync(
            new ObjectCreateRequest { ObjectType = ControlJobObjectProvider.ControlJobType, Attributes = [] },
            token);

        // A create that names no start method is an automatic job, E94's own default here.
        var job = manager.Find(created.ObjectId)!;

        Assert.Equal(ObjectAcknowledgement.Successful, created.Acknowledgement);
        Assert.Equal(ControlJobStartMethod.Automatic, job.StartMethod);
        Assert.Empty(job.Carriers);
        Assert.Equal((string.Empty, string.Empty), (job.ProcessOrder, job.ProcessingSpecification));

        Assert.Equal(
            ObjectAcknowledgement.Successful,
            await SetAsync(
                provider,
                "CJ-1",
                token,
                ("CarrierInputSpec", SecsItem.A(string.Empty)),
                ("ProcessOrderMgmt", SecsItem.L()),
                ("StartMethod", SecsItem.U8(0))));

        job = manager.Find("CJ-1")!;

        Assert.Empty(job.Carriers);
        Assert.Equal((string.Empty, "RECIPE-A"), (job.ProcessOrder, job.ProcessingSpecification));
        Assert.Equal(ControlJobStartMethod.Automatic, job.StartMethod);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_set_naming_no_attribute_is_nothing_to_refuse()
    {
        var token = TestContext.Current.CancellationToken;
        var (manager, provider) = Loaded();

        Assert.True(manager.Select("CJ-1").IsAccepted);
        Assert.Equal(ObjectAcknowledgement.Successful, await SetAsync(provider, "CJ-1", token));
    }
}
