// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;
using Barbatos.SecsGem.Testing;

namespace Barbatos.SecsGem.ControlJobs.UnitTests;

/// <summary>E94's control jobs as objects: read, changed, created and deleted.</summary>
/// <remarks>What becomes of these answers on a link is in <see cref="ControlJobWireTests"/>.</remarks>
public class ControlJobObjectProviderTests
{
    private const string Type = ControlJobObjectProvider.ControlJobType;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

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

    // ------------------------------------------------------------------- names

    [Fact]
    public async Task The_control_job_type_is_there_whether_or_not_a_job_is()
        => Assert.Equal([Type], await new ControlJobObjectProvider(new ControlJobManager()).GetObjectTypesAsync(Token));

    [Fact]
    public async Task The_instances_are_the_jobs_the_manager_has()
    {
        var (manager, provider) = Loaded();

        Assert.Equal(["CJ-1"], await provider.GetInstancesAsync(Type, Token));

        // Including the finished ones, until a host deletes them: a job's record outlives its run, which is
        // the only way a host can read how it ended.
        Assert.True(manager.Command("CJ-1", ControlJobCommand.Cancel).IsAccepted);
        Assert.Equal(["CJ-1"], await provider.GetInstancesAsync(Type, Token));
    }

    [Fact]
    public async Task Somebody_elses_object_type_gets_nothing()
    {
        var (_, provider) = Loaded();

        // This is how composition works: a machine doing E87 and E94 asks both providers.
        Assert.Empty(await provider.GetInstancesAsync("Carrier", Token));
        Assert.Empty(await provider.GetAttributeNamesAsync("Carrier", Token));
        Assert.Null(await provider.LookAsync("Substrate", "CJ-1"));
        Assert.Null(await provider.LookAsync(Type, "CJ-404"));
    }

    // ------------------------------------------------------------------ reading

    [Fact]
    public async Task A_job_reads_as_every_attribute_it_has()
    {
        var (_, provider) = Loaded();

        var read = (await provider.LookAsync(Type, "CJ-1"))!;

        Assert.Equal(await provider.GetAttributeNamesAsync(Type, Token), read.Keys);
        Assert.Equal(nameof(ControlJobState.Queued), read["State"].GetString());
        Assert.Equal(nameof(ControlJobStartMethod.HostInitiated), read["StartMethod"].GetString());
        Assert.Equal("FIFO", read["ProcessOrderMgmt"].GetString());
        Assert.Equal("RECIPE-A", read["ProcessingCtrlSpec"].GetString());
        Assert.Equal(["CAR-001", "CAR-002"], read["CarrierInputSpec"].Items.ToArray().Select(static one => one.GetString()));
    }

    [Fact]
    public async Task A_job_that_has_not_ended_says_so_with_a_zero_length_item()
    {
        var (manager, provider) = Loaded();

        // Not a word at all: anything else here would read as an ending that has not happened.
        Assert.Equal(0, (await provider.LookAsync(Type, "CJ-1", "Completion"))!["Completion"].Count);

        Assert.True(manager.Command("CJ-1", ControlJobCommand.Cancel).IsAccepted);
        Assert.Equal(nameof(ControlJobCompletion.Cancelled), (await provider.LookAsync(Type, "CJ-1", "Completion"))!["Completion"].GetString());
    }

    [Fact]
    public async Task A_read_of_named_attributes_gives_those_and_leaves_out_what_a_job_does_not_have()
        => Assert.Equal(["State", "ProcessingCtrlSpec"], (await Loaded().Provider.LookAsync(Type, "CJ-1", "State", "SlotMap", "ProcessingCtrlSpec"))!.Keys);

    // ------------------------------------------------------------------ writing

    [Fact]
    public async Task The_four_settable_attributes_go_through_the_manager()
    {
        var (manager, provider) = Loaded();

        Assert.Empty(await provider.TellAsync(
            Type,
            "CJ-1",
            ("CarrierInputSpec", SecsItem.L(SecsItem.A("CAR-009"), SecsItem.A("CAR-010"))),
            ("StartMethod", SecsItem.A(nameof(ControlJobStartMethod.Automatic))),
            ("ProcessOrderMgmt", SecsItem.A("SEQUENTIAL")),
            ("ProcessingCtrlSpec", SecsItem.A("RECIPE-B"))));

        var job = manager.Find("CJ-1")!;

        Assert.Equal(["CAR-009", "CAR-010"], job.Carriers);
        Assert.Equal(ControlJobStartMethod.Automatic, job.StartMethod);
        Assert.Equal(("SEQUENTIAL", "RECIPE-B"), (job.ProcessOrder, job.ProcessingSpecification));
    }

    [Theory]
    [InlineData("State", ServiceErrorCodes.ReadOnlyAttribute)]
    [InlineData("Completion", ServiceErrorCodes.ReadOnlyAttribute)]
    [InlineData("SlotMap", ServiceErrorCodes.UnknownAttributeName)]
    public async Task Nothing_else_is_settable_and_one_of_them_stops_the_whole_set(string attribute, uint code)
    {
        var (manager, provider) = Loaded();

        // A job a host declared Executing without the machine starting it would be a lie told in an attribute.
        Assert.Equal(
            [code],
            await provider.TellAsync(
                Type,
                "CJ-1",
                ("ProcessOrderMgmt", SecsItem.A("SEQUENTIAL")),
                (attribute, SecsItem.A(nameof(ControlJobState.Executing)))));
        Assert.Equal((ControlJobState.Queued, "FIFO"), (manager.Find("CJ-1")!.State, manager.Find("CJ-1")!.ProcessOrder));
    }

    [Fact]
    public async Task A_set_the_state_refuses_says_so()
    {
        var (manager, provider) = Loaded();

        Assert.True(manager.Select("CJ-1").IsAccepted);
        Assert.Equal(
            [ServiceErrorCodes.CommandNotValidForState],
            await provider.TellAsync(Type, "CJ-1", ("ProcessingCtrlSpec", SecsItem.A("RECIPE-B"))));
        Assert.Equal("RECIPE-A", manager.Find("CJ-1")!.ProcessingSpecification);
    }

    [Fact]
    public async Task The_carriers_can_arrive_as_a_list_or_as_one_item()
    {
        var (manager, provider) = Loaded();

        // E94 says a list, and a host that sends one carrier as one item means one carrier.
        Assert.Empty(await provider.TellAsync(Type, "CJ-1", ("CarrierInputSpec", SecsItem.A("CAR-009"))));
        Assert.Equal(["CAR-009"], manager.Find("CJ-1")!.Carriers);

        Assert.Empty(await provider.TellAsync(Type, "CJ-1", ("CarrierInputSpec", SecsItem.L())));
        Assert.Empty(manager.Find("CJ-1")!.Carriers);
    }

    [Fact]
    public async Task A_start_method_is_read_from_its_name_or_from_its_number()
    {
        var (manager, provider) = Loaded();

        foreach (var (sent, expected) in new[]
        {
            (SecsItem.A("Automatic"), ControlJobStartMethod.Automatic),
            (SecsItem.A("HostInitiated"), ControlJobStartMethod.HostInitiated),
            (SecsItem.I4(0), ControlJobStartMethod.Automatic),
            (SecsItem.U1(1), ControlJobStartMethod.HostInitiated),
        })
        {
            Assert.Empty(await provider.TellAsync(Type, "CJ-1", ("StartMethod", sent)));
            Assert.Equal(expected, manager.Find("CJ-1")!.StartMethod);
        }
    }

    // ------------------------------------------------------- created and deleted

    [Fact]
    public async Task A_host_can_queue_a_job_by_creating_one()
    {
        var (manager, provider) = Loaded();

        var made = await provider.MakeAsync(
            Type,
            "CJ-9",
            ("CarrierInputSpec", SecsItem.L(SecsItem.A("CAR-003"))),
            ("StartMethod", SecsItem.A("HostInitiated")),
            ("ProcessOrderMgmt", SecsItem.A("LIFO")),
            ("ProcessingCtrlSpec", SecsItem.A("RECIPE-B")));

        Assert.Empty(made.Errors);
        Assert.Equal("CJ-9", made.ObjectId);

        var job = manager.Find("CJ-9")!;

        Assert.Equal(ControlJobState.Queued, job.State);
        Assert.Equal(["CAR-003"], job.Carriers);
        Assert.Equal(ControlJobStartMethod.HostInitiated, job.StartMethod);
        Assert.Equal(("LIFO", "RECIPE-B"), (job.ProcessOrder, job.ProcessingSpecification));
        Assert.Equal(["CJ-1", "CJ-9"], manager.Queue);
    }

    [Fact]
    public async Task A_job_nobody_named_is_named_by_the_machine_and_every_name_differs()
    {
        var (manager, provider) = Loaded();
        Assert.True(manager.Create("ControlJob2").IsAccepted);

        List<string> named = [];

        for (var index = 0; index < 3; index++)
        {
            named.Add((await provider.MakeAsync(Type)).ObjectId);
        }

        Assert.Equal(["ControlJob1", "ControlJob3", "ControlJob4"], named);
        Assert.All(named, name => Assert.NotNull(manager.Find(name)));
    }

    [Fact]
    public async Task A_name_already_taken_is_refused_and_the_job_that_has_it_is_untouched()
    {
        var (manager, provider) = Loaded();

        Assert.Equal([ServiceErrorCodes.ObjectIdentifierInUse], (await provider.MakeAsync(Type, "CJ-1")).Errors.Codes());
        Assert.Equal("FIFO", Assert.Single(manager.Jobs).ProcessOrder);
    }

    [Fact]
    public async Task A_misspelt_attribute_stops_the_create()
    {
        var (manager, provider) = Loaded();

        // The likeliest mistake there is here: a job created from it would run with a default where the host
        // asked for something.
        Assert.Equal(
            [ServiceErrorCodes.UnknownAttributeName],
            (await provider.MakeAsync(Type, "CJ-9", ("ProcessOrderMgt", SecsItem.A("FIFO")))).Errors.Codes());
        Assert.Single(manager.Jobs);
    }

    [Fact]
    public async Task Only_a_job_that_is_over_can_be_deleted()
    {
        var (manager, provider) = Loaded();

        Assert.Equal([ServiceErrorCodes.CommandNotValidForState], await provider.DropAsync(Type, "CJ-1"));
        Assert.Single(manager.Jobs);

        Assert.True(manager.Command("CJ-1", ControlJobCommand.Cancel).IsAccepted);
        Assert.Empty(await provider.DropAsync(Type, "CJ-1"));
        Assert.Empty(manager.Jobs);
        Assert.Equal([ServiceErrorCodes.UnknownObjectInstance], await provider.DropAsync(Type, "CJ-1"));
    }

    [Fact]
    public void A_provider_needs_a_manager()
        => Assert.Throws<ArgumentNullException>(static () => new ControlJobObjectProvider(null!));
}
