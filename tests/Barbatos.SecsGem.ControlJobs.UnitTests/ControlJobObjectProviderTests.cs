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

        Assert.True(manager.Create("CJ-1", TestJob.Everything).IsAccepted);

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
        Assert.True(manager.Select("CJ-1").IsAccepted);
        Assert.True(manager.Command("CJ-1", ControlJobCommand.Stop).IsAccepted);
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
        Assert.Equal(["State", "Completion", "StartMethod", .. TestJob.Attributes().Select(static one => one.Name)], read.Keys);
        Assert.Equal(SecsItem.U1(0), read["State"]);
        Assert.Equal(SecsItem.Boolean(false), read["StartMethod"]);
        Assert.All(TestJob.Attributes(), one => Assert.Equal(one.Value, read[one.Name]));
    }

    [Fact]
    public async Task A_state_is_the_code_the_manuals_print()
    {
        // Held by number and not by name, because both ends of this library would agree on any of them.
        Assert.Equal(
            [
                (ControlJobState.Queued, 0),
                (ControlJobState.Selected, 1),
                (ControlJobState.WaitingForStart, 2),
                (ControlJobState.Executing, 3),
                (ControlJobState.Paused, 4),
                (ControlJobState.Completed, 5),
            ],
            Enum.GetValues<ControlJobState>().Select(static state => (state, (int)state)));

        var (manager, provider) = Loaded();

        Assert.True(manager.Select("CJ-1").IsAccepted);
        Assert.True(manager.Command("CJ-1", ControlJobCommand.Stop).IsAccepted);
        Assert.Equal(SecsItem.U1(5), (await provider.LookAsync(Type, "CJ-1", "State"))!["State"]);
    }

    [Fact]
    public async Task A_job_that_has_not_ended_says_so_with_a_zero_length_item()
    {
        var (manager, provider) = Loaded();

        // Not a word at all: anything else here would read as an ending that has not happened.
        Assert.Equal(0, (await provider.LookAsync(Type, "CJ-1", "Completion"))!["Completion"].Count);

        Assert.True(manager.Select("CJ-1").IsAccepted);
        Assert.True(manager.Command("CJ-1", ControlJobCommand.Stop).IsAccepted);
        Assert.Equal(nameof(ControlJobCompletion.Stopped), (await provider.LookAsync(Type, "CJ-1", "Completion"))!["Completion"].GetString());
    }

    [Fact]
    public async Task A_read_of_named_attributes_gives_those_and_leaves_out_what_a_job_does_not_have()
        => Assert.Equal(["State", "ProcessingCtrlSpec"], (await Loaded().Provider.LookAsync(Type, "CJ-1", "State", "SlotMap", "ProcessingCtrlSpec"))!.Keys);

    [Fact]
    public async Task A_machine_that_says_nothing_of_process_jobs_has_no_attribute_about_them()
    {
        var (_, provider) = Loaded();

        // Not an empty list, which would say that nothing runs.
        Assert.Empty((await provider.LookAsync(Type, "CJ-1", "CurrentPRJob", "PRJobStatusList"))!);
        Assert.Equal(
            [ServiceErrorCodes.UnknownAttributeName],
            await provider.TellAsync(Type, "CJ-1", ("CurrentPRJob", SecsItem.L())));
    }

    [Fact]
    public async Task A_job_says_how_far_its_process_jobs_are()
    {
        var manager = new ControlJobManager
        {
            ProcessJobStatus = static processJobId => processJobId switch
            {
                "PJ-1" => new ControlJobProcessStatus(11, IsFinished: true),
                "PJ-2" => new ControlJobProcessStatus(3, IsFinished: false),
                "PJ-3" => new ControlJobProcessStatus(0, IsFinished: false),
                "PJ-4" => new ControlJobProcessStatus(7, IsFinished: false),
                _ => null,
            },
        };
        var provider = new ControlJobObjectProvider(manager);
        var names = await provider.GetAttributeNamesAsync(Type, Token);

        Assert.True(manager.Create("CJ-1", new ControlJobProperties
        {
            Processing = [new("PJ-4"), new("PJ-1"), new("PJ-9"), new("PJ-2"), new("PJ-3")],
        }).IsAccepted);
        Assert.Equal(["CurrentPRJob", "PRJobStatusList"], names.Skip(10));

        var read = (await provider.LookAsync(Type, "CJ-1", [.. names]))!;

        // In the order of the job, and without the one the machine does not have.
        Assert.Equal(names, read.Keys);
        Assert.Equal(SecsItem.L(SecsItem.A("PJ-4"), SecsItem.A("PJ-2")), read["CurrentPRJob"]);
        Assert.Equal(
            SecsItem.L(
                SecsItem.L(SecsItem.A("PJ-4"), SecsItem.U1(7)),
                SecsItem.L(SecsItem.A("PJ-1"), SecsItem.U1(11)),
                SecsItem.L(SecsItem.A("PJ-2"), SecsItem.U1(3)),
                SecsItem.L(SecsItem.A("PJ-3"), SecsItem.U1(0))),
            read["PRJobStatusList"]);

        // They are the machine's to say.
        Assert.Equal(
            [ServiceErrorCodes.ReadOnlyAttribute, ServiceErrorCodes.ReadOnlyAttribute],
            await provider.TellAsync(
                Type,
                "CJ-1",
                ("CurrentPRJob", SecsItem.L()),
                ("PRJobStatusList", SecsItem.L())));

        // A job that is over has let go of the ones that were not, whoever runs them now.
        Assert.True(manager.Select("CJ-1").IsAccepted);
        Assert.True(manager.Command("CJ-1", ControlJobCommand.Stop).IsAccepted);
        read = (await provider.LookAsync(Type, "CJ-1", [.. names]))!;
        Assert.Equal(SecsItem.L(), read["CurrentPRJob"]);
        Assert.Equal(SecsItem.L(SecsItem.L(SecsItem.A("PJ-1"), SecsItem.U1(11))), read["PRJobStatusList"]);
    }

    // ------------------------------------------------------------------ writing

    [Fact]
    public async Task Everything_a_host_may_set_goes_through_the_manager()
    {
        var manager = new ControlJobManager();
        var provider = new ControlJobObjectProvider(manager);

        Assert.True(manager.Create("CJ-1", ["CAR-009"], ControlJobStartMethod.HostInitiated).IsAccepted);
        Assert.Empty(await provider.TellAsync(Type, "CJ-1", TestJob.Attributes()));
        TestJob.AssertEverything(manager.Find("CJ-1")!);
    }

    [Theory]
    [InlineData("State", ServiceErrorCodes.ReadOnlyAttribute)]
    [InlineData("Completion", ServiceErrorCodes.ReadOnlyAttribute)]
    [InlineData("StartMethod", ServiceErrorCodes.ReadOnlyAttribute)]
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
                ("ProcessOrderMgmt", SecsItem.U1(1)),
                (attribute, SecsItem.U1(3))));
        Assert.Equal(ControlJobState.Queued, manager.Find("CJ-1")!.State);
        TestJob.AssertEverything(manager.Find("CJ-1")!);
    }

    [Fact]
    public async Task A_set_the_state_refuses_says_so()
    {
        var (manager, provider) = Loaded();

        Assert.True(manager.Select("CJ-1").IsAccepted);
        Assert.True(manager.MaterialReady("CJ-1").IsAccepted);
        Assert.True(manager.Start("CJ-1").IsAccepted);
        Assert.Equal(
            [ServiceErrorCodes.CommandNotValidForState],
            await provider.TellAsync(Type, "CJ-1", TestJob.Processing("PJ-9")));
        TestJob.AssertEverything(manager.Find("CJ-1")!);
    }

    // ------------------------------------------------------- created and deleted

    [Fact]
    public async Task A_host_can_queue_a_job_by_creating_one()
    {
        var (manager, provider) = Loaded();

        var made = await provider.MakeAsync(Type, "CJ-9", [.. TestJob.Attributes(), ("StartMethod", SecsItem.Boolean(false))]);

        Assert.Empty(made.Errors);
        Assert.Equal("CJ-9", made.ObjectId);
        Assert.Equal(ControlJobState.Queued, manager.Find("CJ-9")!.State);
        TestJob.AssertEverything(manager.Find("CJ-9")!);
        Assert.Equal(["CJ-1", "CJ-9"], manager.Queue);
    }

    [Fact]
    public async Task A_create_names_the_process_jobs_and_may_leave_out_the_rest()
    {
        var (manager, provider) = Loaded();

        // The one attribute a create may not leave out: a job that runs nothing is not one.
        Assert.Equal(
            [ServiceErrorCodes.InsufficientParameters],
            (await provider.MakeAsync(Type, "CJ-9", ("ProcessOrderMgmt", SecsItem.U1(1)))).Errors.Codes());
        Assert.Single(manager.Jobs);

        Assert.Empty((await provider.MakeAsync(Type, "CJ-9", TestJob.Processing(), ("StartMethod", SecsItem.Boolean(true)))).Errors);
        Assert.Empty((await provider.MakeAsync(Type, "CJ-10", TestJob.Processing())).Errors);

        foreach (var job in new[] { manager.Find("CJ-9")!, manager.Find("CJ-10")! })
        {
            Assert.Equal((ControlJobStartMethod.Automatic, ControlJobProcessOrder.List), (job.StartMethod, job.ProcessOrder));
            Assert.Equal("PJ-1", Assert.Single(job.Processing).ProcessJobId);
        }
    }

    [Theory]
    [InlineData("State")]
    [InlineData("Completion")]
    public async Task A_create_may_not_say_what_only_the_machine_knows(string attribute)
    {
        var (manager, provider) = Loaded();

        Assert.Equal(
            [ServiceErrorCodes.ReadOnlyAttribute],
            (await provider.MakeAsync(Type, "CJ-9", TestJob.Processing(), (attribute, SecsItem.U1(3)))).Errors.Codes());
        Assert.Single(manager.Jobs);
    }

    [Fact]
    public async Task A_job_nobody_named_is_named_by_the_machine_and_every_name_differs()
    {
        var (manager, provider) = Loaded();
        Assert.True(manager.Create("ControlJob2").IsAccepted);

        List<string> named = [];

        for (var index = 0; index < 3; index++)
        {
            named.Add((await provider.MakeAsync(Type, null, TestJob.Processing())).ObjectId);
        }

        Assert.Equal(["ControlJob1", "ControlJob3", "ControlJob4"], named);
        Assert.All(named, name => Assert.NotNull(manager.Find(name)));
    }

    [Fact]
    public async Task A_name_already_taken_is_refused_and_the_job_that_has_it_is_untouched()
    {
        var (manager, provider) = Loaded();

        Assert.Equal([ServiceErrorCodes.ObjectIdentifierInUse], (await provider.MakeAsync(Type, "CJ-1", TestJob.Processing("PJ-9"))).Errors.Codes());
        TestJob.AssertEverything(Assert.Single(manager.Jobs));
    }

    [Fact]
    public async Task A_misspelt_attribute_stops_the_create()
    {
        var (manager, provider) = Loaded();

        // The likeliest mistake there is here: a job created from it would run with a default where the host
        // asked for something.
        Assert.Equal(
            [ServiceErrorCodes.UnknownAttributeName],
            (await provider.MakeAsync(Type, "CJ-9", TestJob.Processing(), ("ProcessOrderMgt", SecsItem.U1(1)))).Errors.Codes());
        Assert.Single(manager.Jobs);
    }

    [Fact]
    public async Task A_job_that_has_been_taken_up_can_be_deleted_once_it_is_over()
    {
        var (manager, provider) = Loaded();

        Assert.True(manager.Select("CJ-1").IsAccepted);
        Assert.Equal([ServiceErrorCodes.CommandNotValidForState], await provider.DropAsync(Type, "CJ-1"));
        Assert.Single(manager.Jobs);

        Assert.True(manager.Command("CJ-1", ControlJobCommand.Stop).IsAccepted);
        Assert.Empty(await provider.DropAsync(Type, "CJ-1"));
        Assert.Empty(manager.Jobs);
        Assert.Equal([ServiceErrorCodes.UnknownObjectInstance], await provider.DropAsync(Type, "CJ-1"));

        // One that is still queued owns nothing, so a host may take it back.
        Assert.True(manager.Create("CJ-1").IsAccepted);
        Assert.Empty(await provider.DropAsync(Type, "CJ-1"));
        Assert.Empty(manager.Queue);
    }

    [Fact]
    public void A_provider_needs_a_manager()
        => Assert.Throws<ArgumentNullException>(static () => new ControlJobObjectProvider(null!));
}
