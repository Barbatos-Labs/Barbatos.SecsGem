// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;
using Barbatos.SecsGem.Testing;

namespace Barbatos.SecsGem.ProcessJobs.UnitTests;

/// <summary>
/// A job read, as against driven.
/// </summary>
/// <remarks>
/// The names and the formats are held against what two equipment manuals print for a process job. They are not
/// the names of the items on stream 16.
/// </remarks>
public class ProcessJobObjectProviderTests
{
    private const string Recipe = "RECIPE-7";

    private static (ProcessJobManager Manager, ProcessJobObjectProvider Provider) Loaded()
    {
        var manager = new ProcessJobManager();

        Assert.True(manager.Create("PJ-1", Recipe, ["W01"]).IsAccepted);

        return (manager, new ProcessJobObjectProvider(manager));
    }

    private const string Type = ProcessJobObjectProvider.ProcessJobType;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // ------------------------------------------------------------- the namelists

    [Fact]
    public async Task The_process_job_type_is_there_whether_or_not_a_job_is()
    {
        var provider = new ProcessJobObjectProvider(new ProcessJobManager());

        Assert.Equal(
            ProcessJobObjectProvider.ProcessJobType,
            Assert.Single(await provider.GetObjectTypesAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task Somebody_elses_object_type_gets_nothing()
    {
        var (_, provider) = Loaded();

        Assert.Empty(await provider.GetInstancesAsync("Carrier", Token));
        Assert.Empty(await provider.GetAttributeNamesAsync("Carrier", Token));
        Assert.Null(await provider.LookAsync("Substrate", "PJ-1"));
        Assert.Null(await provider.LookAsync(Type, "PJ-404"));
    }

    [Fact]
    public async Task The_instances_are_the_jobs_the_manager_has()
    {
        var (manager, provider) = Loaded();

        Assert.True(manager.Create("PJ-2", Recipe).IsAccepted);

        Assert.Equal(
            2,
            (await provider.GetInstancesAsync(
                ProcessJobObjectProvider.ProcessJobType,
                TestContext.Current.CancellationToken)).Count);
    }

    // ------------------------------------------------------------------ reading

    [Fact]
    public async Task A_job_reads_as_the_manuals_print_it()
    {
        var manager = new ProcessJobManager();
        var provider = new ProcessJobObjectProvider(manager);

        Assert.True(manager.Create(new ProcessJobDefinition
        {
            ProcessJobId = "PJ-1",
            RecipeId = Recipe,
            Material = ProcessJobMaterial.InCarriers(new ProcessJobCarrier("CAR-001", [1, 3]), new ProcessJobCarrier("CAR-002")),
            RecipeMethod = ProcessJobRecipeMethod.WithVariableTuning,
            Parameters = [new ProcessJobParameter("PRESSURE", SecsItem.F4(1.5f))],
            StartsAutomatically = false,
            PauseEventIds = [2_500, 7],
        }).IsAccepted);

        var read = (await provider.LookAsync(Type, "PJ-1"))!;

        (string Name, SecsItem Value)[] expected =
        [
            ("PRJobState", SecsItem.U1(0)),
            ("PRMtlType", SecsItem.B(0x0D)),
            ("PRMtlNameList", SecsItem.L(
                SecsItem.L(SecsItem.A("CAR-001"), SecsItem.L(SecsItem.U1(1), SecsItem.U1(3))),
                SecsItem.L(SecsItem.A("CAR-002"), SecsItem.L()))),
            ("RecID", SecsItem.A(Recipe)),
            ("PRRecipeMethod", SecsItem.U1(2)),
            ("RecVariableList", SecsItem.L(SecsItem.L(SecsItem.A("PRESSURE"), SecsItem.F4(1.5f)))),
            ("PRProcessStart", SecsItem.Boolean(false)),
            ("PauseEvent", SecsItem.L(SecsItem.U4(2_500), SecsItem.U4(7))),
        ];

        Assert.Equal(expected.Select(static one => one.Name), await provider.GetAttributeNamesAsync(Type, Token));
        Assert.Equal(expected.Select(static one => one.Name), read.Keys);
        Assert.All(expected, one => Assert.Equal(one.Value, read[one.Name]));
    }

    [Fact]
    public async Task Material_by_name_is_a_list_of_names_and_no_material_is_no_kind_of_it()
    {
        var (manager, provider) = Loaded();

        Assert.True(manager.Create("PJ-2", Recipe).IsAccepted);

        var pieces = (await provider.LookAsync(Type, "PJ-1", "PRMtlType", "PRMtlNameList"))!;
        var none = (await provider.LookAsync(Type, "PJ-2", "PRMtlType", "PRMtlNameList"))!;

        Assert.Equal((SecsItem.B(0x0E), SecsItem.L(SecsItem.A("W01"))), (pieces["PRMtlType"], pieces["PRMtlNameList"]));
        Assert.Equal((SecsItem.B(), SecsItem.L()), (none["PRMtlType"], none["PRMtlNameList"]));
    }

    [Fact]
    public async Task A_state_is_the_code_the_manuals_print()
    {
        var (manager, provider) = Loaded();

        async Task<int> StateAsync() => (await provider.LookAsync(Type, "PJ-1", "PRJobState"))!["PRJobState"].FirstValueOrDefault<byte>();

        List<int> seen = [await StateAsync()];

        foreach (var step in new Func<ProcessJobResult>[]
        {
            () => manager.BeginSetup("PJ-1"),
            () => manager.SetupComplete("PJ-1"),
            () => manager.Pause("PJ-1"),
            () => manager.PauseComplete("PJ-1"),
            () => manager.Resume("PJ-1"),
            () => manager.Stop("PJ-1"),
        })
        {
            Assert.True(step().IsAccepted);
            seen.Add(await StateAsync());
        }

        // Queued, setting up, processing, pausing, paused, processing again, stopping.
        Assert.Equal([0, 1, 3, 6, 7, 3, 8], seen);
    }

    [Theory]
    [InlineData("completed", 4)]
    [InlineData("cancelled", 4)]
    [InlineData("stopped", 10)]
    [InlineData("aborted", 11)]
    public async Task How_a_job_ended_is_part_of_its_state(string ending, byte code)
    {
        var (manager, provider) = Loaded();

        // S16F20 says 4 of all four, because PRSTATE has no code past aborting. The attribute has two more.
        End(manager, ending);

        Assert.Equal(ProcessJobState.ProcessComplete, manager.Find("PJ-1")!.State);
        Assert.Equal(SecsItem.U1(code), (await provider.LookAsync(Type, "PJ-1", "PRJobState"))!["PRJobState"]);
    }

    private static void End(ProcessJobManager manager, string ending)
    {
        if (ending is "cancelled")
        {
            Assert.True(manager.Cancel("PJ-1").IsAccepted);
            return;
        }

        Assert.True(manager.BeginSetup("PJ-1").IsAccepted);
        Assert.True(manager.SetupComplete("PJ-1").IsAccepted);

        Assert.True((ending switch
        {
            "stopped" => manager.Stop("PJ-1"),
            "aborted" => manager.Abort("PJ-1"),
            _ => manager.MaterialProcessed("PJ-1"),
        }).IsAccepted);

        if (ending is "stopped")
        {
            Assert.True(manager.StopComplete("PJ-1").IsAccepted);
        }
        else if (ending is "aborted")
        {
            Assert.True(manager.AbortComplete("PJ-1").IsAccepted);
        }
    }

    [Fact]
    public async Task A_read_of_named_attributes_gives_those_and_no_others()
    {
        var (_, provider) = Loaded();

        var read = (await provider.LookAsync(Type, "PJ-1", "PRJobState", "SlotMap"))!;

        // And an attribute a process job does not have is left out rather than answered empty.
        Assert.Equal("PRJobState", Assert.Single(read).Key);
    }

    // ------------------------------------------------------------------ writing

    [Fact]
    public async Task Nothing_here_is_a_hosts_to_set_over_stream_14()
    {
        var (manager, provider) = Loaded();

        // Not even what stream 16 lets it change: a host that could write the state would start a job by
        // saying it had started, and the rest of it has a message of its own.
        foreach (var name in await provider.GetAttributeNamesAsync(Type, Token))
        {
            Assert.Equal([ServiceErrorCodes.ReadOnlyAttribute], await provider.TellAsync(Type, "PJ-1", (name, SecsItem.A("RECIPE-9"))));
        }

        Assert.Equal([ServiceErrorCodes.UnknownAttributeName], await provider.TellAsync(Type, "PJ-1", ("PRSTATE", SecsItem.U1(3))));
        Assert.Equal((Recipe, ProcessJobState.Queued), (manager.Find("PJ-1")!.RecipeId, manager.Find("PJ-1")!.State));
    }

    // -------------------------------------------------------- create and delete

    [Fact]
    public async Task A_create_and_a_delete_are_refused_because_E40_has_its_own()
    {
        var (manager, concrete) = Loaded();

        // Through the interface, because that is the only way to reach them: they are its default members,
        // and this provider overrides neither. Stream 16 creates a job and takes one out of the queue.
        IObjectProvider provider = concrete;

        Assert.Equal([ServiceErrorCodes.UnsupportedOption], (await provider.MakeAsync(Type)).Errors.Codes());
        Assert.Equal([ServiceErrorCodes.UnsupportedOption], await provider.DropAsync(Type, "PJ-1"));
        Assert.Single(manager.Jobs);
    }

    [Fact]
    public void A_provider_needs_a_manager()
        => Assert.Throws<ArgumentNullException>(static () => new ProcessJobObjectProvider(null!));
}
