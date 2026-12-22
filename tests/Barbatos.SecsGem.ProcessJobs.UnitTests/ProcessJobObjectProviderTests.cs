// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Catalog;
using Barbatos.SecsGem.Objects;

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

    private static async Task<Dictionary<string, SecsItem>> ReadAsync(
        ProcessJobObjectProvider provider,
        string specification,
        string objectType = "",
        params string[] attributes)
    {
        var values = await provider.GetAttributesAsync(
            new ObjectAttributeRequest
            {
                Objects = [specification],
                ObjectType = objectType,
                Attributes = attributes,
            },
            TestContext.Current.CancellationToken);

        Dictionary<string, SecsItem> read = [];

        foreach (var attribute in Assert.Single(values).Attributes)
        {
            read[attribute.Name] = attribute.Value;
        }

        return read;
    }

    private static ValueTask<IReadOnlyList<ObjectSetResult>> SetAsync(
        ProcessJobObjectProvider provider,
        string specification,
        params (string Name, SecsItem Value)[] attributes)
        => provider.SetAttributesAsync(
            new ObjectAttributeWrite
            {
                Objects = [specification],
                ObjectType = ProcessJobObjectProvider.ProcessJobType,
                Attributes = [.. attributes.Select(pair => new ObjectAttribute
                {
                    Name = pair.Name,
                    Value = pair.Value,
                })],
            },
            TestContext.Current.CancellationToken);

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

        var names = await provider.GetAttributeNamesAsync(
            string.Empty,
            ProcessJobObjectProvider.ProcessJobType,
            TestContext.Current.CancellationToken);

        Assert.Equal(["PRJOBID", "PRSTATE", "RCPSPEC", "PRRECIPEMETHOD", "PRPROCESSSTART", "PRPAUSEEVENT"], names);
        Assert.All(names, name => Assert.True(SecsCatalog.TryGetDataItem(name, out _), name));

        // By instance as well as by type, so a host can ask either way round.
        Assert.Equal(
            names,
            await provider.GetAttributeNamesAsync("PJ-1", string.Empty, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Somebody_elses_object_type_gets_nothing()
    {
        var (_, provider) = Loaded();

        Assert.Empty(await provider.GetInstancesAsync("Carrier", TestContext.Current.CancellationToken));

        Assert.Empty(await provider.GetAttributeNamesAsync(
            string.Empty,
            "Carrier",
            TestContext.Current.CancellationToken));

        Assert.Empty(await provider.GetAttributesAsync(
            new ObjectAttributeRequest { Objects = ["PJ-1"], ObjectType = "Substrate" },
            TestContext.Current.CancellationToken));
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

        var read = await ReadAsync(provider, "PJ-1");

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

        var read = await ReadAsync(provider, "PJ-1", attributes: ["PRSTATE", "SlotMap"]);

        // And an attribute a process job does not have is left out rather than answered empty.
        Assert.Equal("PRSTATE", Assert.Single(read).Key);
    }

    [Fact]
    public async Task A_job_nobody_created_is_left_out_of_the_answer()
    {
        var (_, provider) = Loaded();

        var values = await provider.GetAttributesAsync(
            new ObjectAttributeRequest { Objects = ["PJ-1", "PJ-404"] },
            TestContext.Current.CancellationToken);

        Assert.Equal("PJ-1", Assert.Single(values).ObjectSpecification);
    }

    // ------------------------------------------------------------------ writing

    [Fact]
    public async Task The_four_settable_attributes_go_through_the_manager()
    {
        var (manager, provider) = Loaded();

        var results = await SetAsync(
            provider,
            "PJ-1",
            ("RCPSPEC", SecsItem.A("RECIPE-9")),
            ("PRRECIPEMETHOD", SecsItem.U1(2)),
            ("PRPROCESSSTART", SecsItem.Boolean(false)),
            ("PRPAUSEEVENT", SecsItem.L(SecsItem.U2(2_500), SecsItem.U4(0u))));

        Assert.Equal(ObjectAcknowledgement.Successful, Assert.Single(results).Acknowledgement);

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

        var results = await SetAsync(
            provider,
            "PJ-1",
            ("PRPAUSEEVENT", SecsItem.L(SecsItem.U4(7))),
            ("PRPROCESSSTART", SecsItem.Boolean(false)),
            ("RCPSPEC", SecsItem.A("RECIPE-9")));

        Assert.Equal(ObjectAcknowledgement.Error, Assert.Single(results).Acknowledgement);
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

        var results = await SetAsync(
            provider,
            "PJ-1",
            name == "RCPSPEC" ? ("PRRECIPEMETHOD", SecsItem.U1(2)) : ("RCPSPEC", SecsItem.A("RECIPE-9")),
            (name, sent));

        Assert.Equal(ObjectAcknowledgement.Error, Assert.Single(results).Acknowledgement);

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

        var results = await SetAsync(provider, "PJ-1", (attribute, SecsItem.A("anything")));

        // The refusal every provider in this stack makes: a host that could write the state would
        // start a job by saying it had started.
        Assert.Equal(ObjectAcknowledgement.InvalidAttribute, Assert.Single(results).Acknowledgement);
        Assert.Equal(ProcessJobState.Queued, manager.Find("PJ-1")!.State);
    }

    [Fact]
    public async Task One_read_only_attribute_stops_the_whole_set()
    {
        var (manager, provider) = Loaded();

        var results = await SetAsync(
            provider,
            "PJ-1",
            ("RCPSPEC", SecsItem.A("RECIPE-9")),
            ("PRSTATE", SecsItem.U1(3)));

        Assert.Equal(ObjectAcknowledgement.InvalidAttribute, Assert.Single(results).Acknowledgement);

        // Checked before anything is written: a set that half applied would leave a host with no
        // way of knowing what took.
        Assert.Equal(Recipe, manager.Find("PJ-1")!.RecipeId);
    }

    [Fact]
    public async Task A_set_on_a_job_the_machine_has_taken_up_is_refused()
    {
        var (manager, provider) = Loaded();

        Assert.True(manager.BeginSetup("PJ-1").IsAccepted);

        var results = await SetAsync(provider, "PJ-1", ("RCPSPEC", SecsItem.A("RECIPE-9")));

        // Through the manager, so the state machine refuses it here exactly as it would anywhere
        // else - and Error, because OBJACK has no code for a state.
        Assert.Equal(ObjectAcknowledgement.Error, Assert.Single(results).Acknowledgement);
        Assert.Equal(Recipe, manager.Find("PJ-1")!.RecipeId);
    }

    [Fact]
    public async Task A_set_on_a_job_nobody_created_is_left_out()
    {
        var (_, provider) = Loaded();

        var results = await provider.SetAttributesAsync(
            new ObjectAttributeWrite
            {
                Objects = ["PJ-404"],
                ObjectType = ProcessJobObjectProvider.ProcessJobType,
                Attributes = [new ObjectAttribute { Name = "RCPSPEC", Value = SecsItem.A("RECIPE-9") }],
            },
            TestContext.Current.CancellationToken);

        // Left out rather than refused, so object services can report it as
        // InvalidObjectInstance and the other packages on the link keep answering for their own.
        Assert.Empty(results);
    }

    // ------------------------------------------------------------------- acting

    [Fact]
    public async Task A_command_reaches_the_state_machine_and_a_refusal_comes_back_as_error()
    {
        var (manager, provider) = Loaded();

        Assert.True(manager.BeginSetup("PJ-1").IsAccepted);
        Assert.True(manager.SetupComplete("PJ-1").IsAccepted);

        var acted = await provider.ActAsync(
            new ObjectActionRequest
            {
                Objects = ["PJ-1"],
                ObjectType = ProcessJobObjectProvider.ProcessJobType,
                Command = ProcessJobCommands.Pause,
            },
            TestContext.Current.CancellationToken);

        Assert.Equal(ObjectAcknowledgement.Successful, Assert.Single(acted).Acknowledgement);
        Assert.Equal(ProcessJobState.Pausing, manager.Find("PJ-1")!.State);

        var refused = await provider.ActAsync(
            new ObjectActionRequest
            {
                Objects = ["PJ-1"],
                ObjectType = ProcessJobObjectProvider.ProcessJobType,
                Command = ProcessJobCommands.Resume,
            },
            TestContext.Current.CancellationToken);

        Assert.Equal(ObjectAcknowledgement.Error, Assert.Single(refused).Acknowledgement);
    }

    [Fact]
    public async Task An_action_answers_for_the_jobs_it_has_and_leaves_out_the_rest()
    {
        var (_, provider) = Loaded();

        var acted = await provider.ActAsync(
            new ObjectActionRequest { Objects = ["PJ-1", "CAR-001"], Command = ProcessJobCommands.Cancel },
            TestContext.Current.CancellationToken);

        Assert.Equal("PJ-1", Assert.Single(acted).ObjectSpecification);
    }

    [Fact]
    public async Task An_action_for_somebody_elses_type_answers_nothing()
    {
        var (manager, provider) = Loaded();

        Assert.Empty(await provider.ActAsync(
            new ObjectActionRequest
            {
                Objects = ["PJ-1"],
                ObjectType = "ControlJob",
                Command = ProcessJobCommands.Cancel,
            },
            TestContext.Current.CancellationToken));

        Assert.Equal(ProcessJobState.Queued, manager.Find("PJ-1")!.State);
    }

    // -------------------------------------------------------- create and delete

    [Fact]
    public async Task A_create_and_a_delete_are_refused_because_E40_has_its_own()
    {
        var (manager, concrete) = Loaded();

        // Through the interface, because that is the only way to reach them: they are default
        // interface methods, and this provider overrides neither - which is itself the test.
        IObjectProvider provider = concrete;

        var created = await provider.CreateAsync(
            new ObjectCreateRequest { ObjectType = ProcessJobObjectProvider.ProcessJobType },
            TestContext.Current.CancellationToken);

        // The default refusals of IObjectProvider, left in place on purpose: stream 16 creates a job
        // and takes one out of the queue.
        Assert.Equal(ObjectAcknowledgement.InvalidObjectType, created.Acknowledgement);
        Assert.Single(manager.Jobs);

        Assert.Equal(
            ObjectAcknowledgement.InvalidObjectType,
            await provider.DeleteAsync(
                new ObjectDeleteRequest { ObjectSpecification = "PJ-1" },
                TestContext.Current.CancellationToken));

        Assert.Single(manager.Jobs);
    }

    [Fact]
    public async Task Null_requests_are_rejected()
    {
        var (_, provider) = Loaded();

        await Assert.ThrowsAsync<ArgumentNullException>(async () =>
            await provider.GetAttributesAsync(null!, TestContext.Current.CancellationToken));

        await Assert.ThrowsAsync<ArgumentNullException>(async () =>
            await provider.SetAttributesAsync(null!, TestContext.Current.CancellationToken));

        await Assert.ThrowsAsync<ArgumentNullException>(async () =>
            await provider.ActAsync(null!, TestContext.Current.CancellationToken));

        Assert.Throws<ArgumentNullException>(() => new ProcessJobObjectProvider(null!));
    }
}
