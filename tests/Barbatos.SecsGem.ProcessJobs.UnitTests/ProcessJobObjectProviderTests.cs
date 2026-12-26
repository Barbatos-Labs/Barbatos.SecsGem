// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Catalog;
using Barbatos.SecsGem.Objects;
using Barbatos.SecsGem.Testing;

namespace Barbatos.SecsGem.ProcessJobs.UnitTests;

/// <summary>
/// A job described, as against driven.
/// </summary>
/// <remarks>
/// Every attribute is named after the item it holds, and is written in that item's format.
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
    public async Task Every_attribute_name_is_a_data_item_the_catalogue_defines()
    {
        var (_, provider) = Loaded();

        var names = await provider.GetAttributeNamesAsync(Type, Token);

        Assert.Equal(["PRJOBID", "PRSTATE", "RCPSPEC", "PRRECIPEMETHOD", "PRPROCESSSTART", "PRPAUSEEVENT"], names);
        Assert.All(names, name => Assert.True(SecsCatalog.TryGetDataItem(name, out _), name));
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
    public async Task A_job_reads_as_the_formats_the_catalogue_gives_its_items()
    {
        var (manager, provider) = Loaded();

        Assert.True(manager.Describe("PJ-1", recipeMethod: ProcessJobRecipeMethod.WithVariableTuning).IsAccepted);
        Assert.True(manager.SetPauseEvents("PJ-1", [2_500, 7]).IsAccepted);

        var read = (await provider.LookAsync(Type, "PJ-1"))!;

        foreach (var (name, value) in read)
        {
            Assert.True(SecsCatalog.TryGetDataItem(name, out var item));
            Assert.Contains(value.Format, item!.Formats);
        }

        Assert.Equal("PJ-1", read["PRJOBID"].GetString());
        Assert.Equal(Recipe, read["RCPSPEC"].GetString());
        Assert.Equal((byte)ProcessJobState.Queued, read["PRSTATE"].FirstValueOrDefault<byte>());
        Assert.Equal(2u, read["PRRECIPEMETHOD"].FirstValueOrDefault<uint>());
        Assert.True(read["PRPROCESSSTART"].FirstValueOrDefault<bool>());
        Assert.Equal([2_500u, 7u], read["PRPAUSEEVENT"].Items.ToArray().Select(id => id.FirstValueOrDefault<uint>()));
    }

    [Fact]
    public async Task A_read_of_named_attributes_gives_those_and_no_others()
    {
        var (_, provider) = Loaded();

        var read = (await provider.LookAsync(Type, "PJ-1", "PRSTATE", "SlotMap"))!;

        // And an attribute a process job does not have is left out rather than answered empty.
        Assert.Equal("PRSTATE", Assert.Single(read).Key);
    }

    // ------------------------------------------------------------------ writing

    [Fact]
    public async Task The_four_settable_attributes_go_through_the_manager()
    {
        var (manager, provider) = Loaded();

        var results = await provider.TellAsync(
            Type,
            "PJ-1",
            ("RCPSPEC", SecsItem.A("RECIPE-9")),
            ("PRRECIPEMETHOD", SecsItem.U1(2)),
            ("PRPROCESSSTART", SecsItem.Boolean(false)),
            ("PRPAUSEEVENT", SecsItem.L(SecsItem.U2(2_500), SecsItem.U4(0u))));

        Assert.Empty(results);

        var job = manager.Find("PJ-1")!;

        Assert.Equal("RECIPE-9", job.RecipeId);
        Assert.Equal(ProcessJobRecipeMethod.WithVariableTuning, job.RecipeMethod);
        Assert.False(job.StartsAutomatically);
        Assert.Equal([2_500u, 0u], job.PauseEventIds);
    }

    [Fact]
    public async Task A_job_that_refuses_the_recipe_does_not_keep_what_was_sent_beside_it()
    {
        var (manager, provider) = Loaded();

        Assert.True(manager.BeginSetup("PJ-1").IsAccepted);

        var results = await provider.TellAsync(
            Type,
            "PJ-1",
            ("PRPAUSEEVENT", SecsItem.L(SecsItem.U4(7))),
            ("PRPROCESSSTART", SecsItem.Boolean(false)),
            ("RCPSPEC", SecsItem.A("RECIPE-9")));

        Assert.Equal([ServiceErrorCodes.CommandNotValidForState], results);
        Assert.Empty(manager.Find("PJ-1")!.PauseEventIds);
        Assert.True(manager.Find("PJ-1")!.StartsAutomatically);
    }

    /// <summary>A value that cannot be read is refused, and nothing beside it is written.</summary>
    [Theory]
    [InlineData("RCPSPEC", "number")]
    [InlineData("RCPSPEC", "blank")]
    [InlineData("PRRECIPEMETHOD", "nought")]
    [InlineData("PRRECIPEMETHOD", "three")]
    [InlineData("PRPROCESSSTART", "number")]
    [InlineData("PRPAUSEEVENT", "number")]
    [InlineData("PRPAUSEEVENT", "text in a list")]
    public async Task A_value_that_cannot_be_read_changes_nothing(string name, string shape)
    {
        var (manager, provider) = Loaded();
        var sent = shape switch
        {
            "number" => SecsItem.U4(7),
            "blank" => SecsItem.A(string.Empty),
            "nought" => SecsItem.U4(0),
            "three" => SecsItem.U4(3),
            _ => SecsItem.L(SecsItem.U4(7), SecsItem.A("X")),
        };

        var results = await provider.TellAsync(
            Type,
            "PJ-1",
            name == "RCPSPEC" ? ("PRRECIPEMETHOD", SecsItem.U1(2)) : ("RCPSPEC", SecsItem.A("RECIPE-9")),
            (name, sent));

        // A blank is read, and it is the manager that will not have a job without a recipe.
        Assert.Equal([shape == "blank" ? ServiceErrorCodes.InsufficientParameters : ServiceErrorCodes.InvalidAttributeValue], results);

        var job = manager.Find("PJ-1")!;

        Assert.Equal(Recipe, job.RecipeId);
        Assert.Equal(ProcessJobRecipeMethod.RecipeOnly, job.RecipeMethod);
        Assert.True(job.StartsAutomatically);
        Assert.Empty(job.PauseEventIds);
    }

    [Theory]
    [InlineData("PRSTATE")]
    [InlineData("PRJOBID")]
    [InlineData("SlotMap")]
    public async Task Nothing_else_is_settable(string attribute)
    {
        var (manager, provider) = Loaded();

        var results = await provider.TellAsync(Type, "PJ-1", (attribute, SecsItem.A("anything")));

        // The refusal every provider in this stack makes: a host that could write the state would
        // start a job by saying it had started.
        Assert.Equal([attribute == "SlotMap" ? ServiceErrorCodes.UnknownAttributeName : ServiceErrorCodes.ReadOnlyAttribute], results);
        Assert.Equal(ProcessJobState.Queued, manager.Find("PJ-1")!.State);
    }

    [Fact]
    public async Task One_read_only_attribute_stops_the_whole_set()
    {
        var (manager, provider) = Loaded();

        var results = await provider.TellAsync(
            Type,
            "PJ-1",
            ("RCPSPEC", SecsItem.A("RECIPE-9")),
            ("PRSTATE", SecsItem.U1(3)));

        Assert.Equal([ServiceErrorCodes.ReadOnlyAttribute], results);

        // Checked before anything is written: a set that half applied would leave a host with no
        // way of knowing what took.
        Assert.Equal(Recipe, manager.Find("PJ-1")!.RecipeId);
    }

    [Fact]
    public async Task A_set_on_a_job_the_machine_has_taken_up_is_refused()
    {
        var (manager, provider) = Loaded();

        Assert.True(manager.BeginSetup("PJ-1").IsAccepted);

        var results = await provider.TellAsync(Type, "PJ-1", ("RCPSPEC", SecsItem.A("RECIPE-9")));

        // Through the manager, so the state machine refuses it here exactly as it would anywhere
        // else, and the state is the code.
        Assert.Equal([ServiceErrorCodes.CommandNotValidForState], results);
        Assert.Equal(Recipe, manager.Find("PJ-1")!.RecipeId);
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
