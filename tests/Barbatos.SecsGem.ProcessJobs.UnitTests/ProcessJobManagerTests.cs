// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.ProcessJobs.UnitTests;

/// <summary>
/// The state machine of a process job, with no connection anywhere near it.
/// </summary>
/// <remarks>
/// <para>
/// Most of the standard is checked here. The nine states and their numbers come from <c>PRSTATE</c>; the
/// order they may come in does not, and these tests are the only thing that holds it.
/// </para>
/// <para>
/// Every rule is tested from both sides: the transition that is allowed, and the one that is
/// refused with the refusing state named. A state machine tested only where it says yes is a state
/// machine that says yes to everything.
/// </para>
/// </remarks>
public class ProcessJobManagerTests
{
    private const string Recipe = "RECIPE-7";

    private static ProcessJobManager Queued(
        string processJobId = "PJ-1",
        bool startsAutomatically = true)
    {
        var manager = new ProcessJobManager();

        Assert.True(manager.Create(
            processJobId,
            Recipe,
            ["W01", "W02"],
            startsAutomatically,
            ("TEMP", "250")).IsAccepted);

        return manager;
    }

    private static ProcessJobManager Processing(string processJobId = "PJ-1")
    {
        var manager = Queued(processJobId);

        Assert.True(manager.BeginSetup(processJobId).IsAccepted);
        Assert.True(manager.SetupComplete(processJobId).IsAccepted);
        Assert.Equal(ProcessJobState.Processing, Job(manager, processJobId).State);

        return manager;
    }

    private static ProcessJob Job(ProcessJobManager manager, string processJobId = "PJ-1")
    {
        var job = manager.Find(processJobId);

        Assert.NotNull(job);

        return job;
    }

    /// <summary>Puts a job in whichever state a theory asks for.</summary>
    private static ProcessJobManager In(ProcessJobState state, string processJobId = "PJ-1")
    {
        var manager = Queued(processJobId, startsAutomatically: state is not ProcessJobState.WaitingForStart);

        switch (state)
        {
            case ProcessJobState.Queued:
                break;

            case ProcessJobState.SettingUp:
                Assert.True(manager.BeginSetup(processJobId).IsAccepted);
                break;

            case ProcessJobState.WaitingForStart:
                Assert.True(manager.BeginSetup(processJobId).IsAccepted);
                Assert.True(manager.SetupComplete(processJobId).IsAccepted);
                break;

            case ProcessJobState.Processing:
                Assert.True(manager.BeginSetup(processJobId).IsAccepted);
                Assert.True(manager.SetupComplete(processJobId).IsAccepted);
                break;

            case ProcessJobState.Pausing:
                Assert.True(manager.BeginSetup(processJobId).IsAccepted);
                Assert.True(manager.SetupComplete(processJobId).IsAccepted);
                Assert.True(manager.Pause(processJobId).IsAccepted);
                break;

            case ProcessJobState.Paused:
                Assert.True(manager.BeginSetup(processJobId).IsAccepted);
                Assert.True(manager.SetupComplete(processJobId).IsAccepted);
                Assert.True(manager.Pause(processJobId).IsAccepted);
                Assert.True(manager.PauseComplete(processJobId).IsAccepted);
                break;

            case ProcessJobState.Stopping:
                Assert.True(manager.BeginSetup(processJobId).IsAccepted);
                Assert.True(manager.SetupComplete(processJobId).IsAccepted);
                Assert.True(manager.Stop(processJobId).IsAccepted);
                break;

            case ProcessJobState.Aborting:
                Assert.True(manager.BeginSetup(processJobId).IsAccepted);
                Assert.True(manager.SetupComplete(processJobId).IsAccepted);
                Assert.True(manager.Abort(processJobId).IsAccepted);
                break;

            case ProcessJobState.ProcessComplete:
                Assert.True(manager.BeginSetup(processJobId).IsAccepted);
                Assert.True(manager.SetupComplete(processJobId).IsAccepted);
                Assert.True(manager.MaterialProcessed(processJobId).IsAccepted);
                break;

            default:
                Assert.Fail($"{state} is not a state this helper knows how to reach.");
                break;
        }

        Assert.Equal(state, Job(manager, processJobId).State);

        return manager;
    }

    // ------------------------------------------------------------------ creating

    [Fact]
    public void A_new_job_is_queued_with_everything_it_was_created_with()
    {
        var manager = Queued();

        var job = Job(manager);

        Assert.Equal(ProcessJobState.Queued, job.State);
        Assert.Null(job.Completion);
        Assert.Equal(Recipe, job.RecipeId);
        Assert.Equal(ProcessJobMaterialFormat.Substrates, job.Material.Format);
        Assert.Equal(["W01", "W02"], job.Material.MaterialIds);
        Assert.Equal(["TEMP=250"], job.Variables());
        Assert.Equal("PJ-1", Assert.Single(manager.Queue));
        Assert.Equal(1, manager.QueuePosition("PJ-1"));

        // Queued is the one state that is not active: nothing of the machine is committed to it.
        Assert.False(job.IsActive);
        Assert.False(job.IsFinished);
    }

    [Fact]
    public void A_job_with_no_recipe_is_refused_rather_than_left_unrunnable()
    {
        var manager = new ProcessJobManager();

        var refusal = manager.Create("PJ-1", string.Empty);

        Assert.Equal(ServiceErrorCodes.InsufficientParameters, refusal.Code());
        Assert.Contains("needs a recipe", refusal.Reason, StringComparison.Ordinal);
        Assert.Empty(manager.Jobs);
    }

    [Fact]
    public void A_job_with_an_empty_name_is_refused_and_one_with_no_name_gets_one()
    {
        var manager = new ProcessJobManager();

        Assert.Equal(ServiceErrorCodes.InsufficientParameters, manager.Create(string.Empty, Recipe).Code());
        Assert.Empty(manager.Jobs);

        // The machine's own names step over one a host has used, and are never given twice.
        Assert.True(manager.Create("PRJOB-2", Recipe).IsAccepted);
        Assert.Equal("PRJOB-1", manager.Create(null, Recipe).ProcessJobId);
        Assert.Equal("PRJOB-3", manager.Create(null, Recipe).ProcessJobId);
        Assert.True(manager.Dequeue("PRJOB-3").IsAccepted);
        Assert.Equal("PRJOB-4", manager.Create(null, Recipe).ProcessJobId);

        // And a refused one uses none up.
        Assert.False(manager.Create(null, string.Empty).IsAccepted);
        Assert.Equal("PRJOB-5", manager.Create(null, Recipe).ProcessJobId);
    }

    [Fact]
    public void A_job_that_runs_its_recipe_as_it_is_takes_no_variables()
    {
        var manager = new ProcessJobManager();
        var definition = new ProcessJobDefinition
        {
            ProcessJobId = "PJ-1",
            RecipeId = Recipe,
            Parameters = [new("TEMP", "250")],
        };

        // Half of it says there are variables and the other half says there are none, and a job created
        // from either half would not be the one that was asked for.
        Assert.Equal(ServiceErrorCodes.ParametersImproperlySpecified, manager.Create(definition).Code());
        Assert.Equal(
            ServiceErrorCodes.ParametersImproperlySpecified,
            manager.Create("PJ-1", Recipe, null, true, ("TEMP", "250"), ("TEMP", "260")).Code());
        Assert.Empty(manager.Jobs);
    }

    [Fact]
    public void The_machine_can_object_to_a_job_that_the_rules_allow()
    {
        List<string?> asked = [];
        var manager = new ProcessJobManager
        {
            CheckDefinition = definition =>
            {
                asked.Add(definition.ProcessJobId);

                return definition.RecipeId == Recipe
                    ? null
                    : new ServiceError(ServiceErrorCodes.RecipeSpecificationError, "no such recipe.");
            },
        };

        Assert.True(manager.Create("PJ-1", Recipe, null, true, ("TEMP", "250")).IsAccepted);
        Assert.Equal(ServiceErrorCodes.RecipeSpecificationError, manager.Create("PJ-2", "RECIPE-404").Code());
        Assert.Equal(ServiceErrorCodes.RecipeSpecificationError, manager.Describe("PJ-1", "RECIPE-404").Code());
        Assert.True(manager.SetRecipeVariables("PJ-1", [new("TEMP", "260")]).IsAccepted);

        Assert.Equal(["PJ-1", "PJ-2", "PJ-1", "PJ-1"], asked);
        Assert.Equal(Recipe, Job(manager).RecipeId);
        Assert.Single(manager.Jobs);
    }

    [Fact]
    public void The_same_name_twice_is_refused_and_the_first_job_is_untouched()
    {
        var manager = Processing();

        var refusal = manager.Create("PJ-1", "RECIPE-OTHER");

        Assert.Equal(ServiceErrorCodes.ObjectIdentifierInUse, refusal.Code());
        Assert.Contains("already exists", refusal.Reason, StringComparison.Ordinal);

        // The fault worth guarding: a create that overwrote would reset a processing job.
        Assert.Equal(ProcessJobState.Processing, Job(manager).State);
        Assert.Equal(Recipe, Job(manager).RecipeId);
        Assert.Single(manager.Jobs);
    }

    [Fact]
    public void A_machine_that_has_said_how_many_jobs_it_holds_refuses_one_too_many()
    {
        var manager = new ProcessJobManager { JobSpace = 2 };

        Assert.True(manager.Create("PJ-1", Recipe).IsAccepted);
        Assert.True(manager.Create("PJ-2", Recipe).IsAccepted);

        var refusal = manager.Create("PJ-3", Recipe);

        // A machine that took a third job it cannot hold would be accepting work it has nowhere to put.
        Assert.Equal(ServiceErrorCodes.Busy, refusal.Code());
        Assert.Equal(0, manager.RemainingSpace);
        Assert.Contains("holds 2 of 2", refusal.Reason, StringComparison.Ordinal);
        Assert.Equal(2, manager.Jobs.Count);
    }

    [Fact]
    public void A_machine_that_has_said_nothing_about_its_capacity_takes_what_it_is_given()
    {
        var manager = new ProcessJobManager();

        Assert.Null(manager.JobSpace);

        for (var index = 0; index < 20; index++)
        {
            Assert.True(manager.Create($"PJ-{index}", Recipe).IsAccepted);
        }

        // Null is "no stated limit", not zero: a machine that has not said how many jobs it can
        // hold has not said it can hold none.
        Assert.Equal(20, manager.Jobs.Count);
        Assert.Equal(ushort.MaxValue, manager.RemainingSpace);
    }

    [Fact]
    public void Space_is_counted_in_jobs_and_not_in_queued_jobs()
    {
        var manager = new ProcessJobManager { JobSpace = 1 };

        Assert.True(manager.Create("PJ-1", Recipe).IsAccepted);
        Assert.True(manager.BeginSetup("PJ-1").IsAccepted);
        Assert.Empty(manager.Queue);

        // The queue is empty and the machine is still full: a job being set up takes the room it
        // took while it waited, and counting only the queue would let a host pile up work.
        Assert.False(manager.Create("PJ-2", Recipe).IsAccepted);

        Assert.True(manager.Abort("PJ-1").IsAccepted);
        Assert.True(manager.AbortComplete("PJ-1").IsAccepted);
        Assert.Equal(0, manager.RemainingSpace);
        Assert.True(manager.Remove("PJ-1").IsAccepted);
        Assert.Equal(1, manager.RemainingSpace);
        Assert.True(manager.Create("PJ-2", Recipe).IsAccepted);
    }

    [Fact]
    public void What_a_job_was_given_is_copied()
    {
        var manager = new ProcessJobManager();
        List<byte> slots = [1];
        List<ProcessJobCarrier> carriers = [new("CAR-1", slots)];
        List<uint> pauses = [7];
        List<ProcessJobParameter> parameters = [new("TEMP", "250")];

        Assert.True(manager.Create(new ProcessJobDefinition
        {
            ProcessJobId = "PJ-1",
            RecipeId = Recipe,
            Material = ProcessJobMaterial.InCarriers(carriers),
            RecipeMethod = ProcessJobRecipeMethod.WithVariableTuning,
            Parameters = parameters,
            PauseEventIds = pauses,
        }).IsAccepted);

        slots.Add(2);
        carriers.Add(new("CAR-2"));
        pauses.Add(8);
        parameters.Add(new("PRESSURE", "1"));

        // A job whose collections were the caller's would change under the machine whenever the
        // application touched its own.
        Assert.Equal("Carriers CAR-1[1]", Job(manager).Material.ToString());
        Assert.Equal([7u], Job(manager).PauseEventIds);
        Assert.Equal(["TEMP=250"], Job(manager).Variables());
    }

    [Fact]
    public void A_variable_keeps_its_format_and_outlives_the_item_it_came_in()
    {
        ProcessJobParameter first;
        ProcessJobParameter second;

        // Decoded, long, and of a format that rents its buffer: two of them, and the pool stirred
        // afterwards, because an item that was kept rather than copied reads right until it is.
        using (var one = SecsItem.Decode(SecsItem.F8([.. Enumerable.Repeat(1.5, 400)]).ToByteArray()))
        using (var two = SecsItem.Decode(SecsItem.F8([.. Enumerable.Repeat(2.5, 400)]).ToByteArray()))
        {
            (first, second) = (new("A", one), new("B", two));
        }

        using var churn = SecsItem.Decode(SecsItem.F8([.. Enumerable.Repeat(9.0, 400)]).ToByteArray());
        using var a = first.CreateValue();
        using var b = second.CreateValue();

        Assert.Equal(SecsFormat.F8, a.Format);
        Assert.All(a.GetSpan<double>().ToArray(), value => Assert.Equal(1.5, value));
        Assert.All(b.GetSpan<double>().ToArray(), value => Assert.Equal(2.5, value));
        Assert.Throws<ArgumentException>(() => new ProcessJobParameter("L", SecsItem.L()));
    }

    [Fact]
    public void Null_arguments_are_rejected_rather_than_stored()
    {
        var manager = new ProcessJobManager();

        Assert.Throws<ArgumentNullException>(() => manager.Create(null!));
        Assert.Throws<ArgumentNullException>(() => manager.Find(null!));
        Assert.Throws<ArgumentNullException>(() => manager.Dequeue(null!));
        Assert.Throws<ArgumentNullException>(() => manager.Remove(null!));
        Assert.Throws<ArgumentNullException>(() => manager.Describe(null!));
        Assert.Throws<ArgumentNullException>(() => manager.SetStartMethod(null!, true));
        Assert.Throws<ArgumentNullException>(() => manager.SetPauseEvents(null!, []));
        Assert.Throws<ArgumentNullException>(() => manager.SetPauseEvents("PJ-1", null!));
        Assert.Throws<ArgumentNullException>(() => manager.Reorder(null!));
        Assert.Throws<ArgumentNullException>(() => manager.QueuePosition(null!));
        Assert.Throws<ArgumentNullException>(() => manager.Command(null!, ProcessJobCommands.Start));
        Assert.Throws<ArgumentNullException>(() => manager.Command("PJ-1", null!));
        Assert.Throws<ArgumentNullException>(() => manager.BindMaterial("PJ-1", null!));
        Assert.Throws<ArgumentNullException>(() => manager.SetRecipeVariables("PJ-1", null!));
    }

    [Fact]
    public void A_job_nobody_created_cannot_be_anything()
    {
        var manager = new ProcessJobManager();

        Assert.Null(manager.Find("PJ-404"));
        Assert.Equal(0, manager.QueuePosition("PJ-404"));

        foreach (var result in new[]
        {
            manager.BeginSetup("PJ-404"),
            manager.SetupComplete("PJ-404"),
            manager.Start("PJ-404"),
            manager.Pause("PJ-404"),
            manager.PauseComplete("PJ-404"),
            manager.Resume("PJ-404"),
            manager.Stop("PJ-404"),
            manager.StopComplete("PJ-404"),
            manager.Abort("PJ-404"),
            manager.AbortComplete("PJ-404"),
            manager.Cancel("PJ-404"),
            manager.MaterialProcessed("PJ-404"),
            manager.Dequeue("PJ-404"),
            manager.Remove("PJ-404"),
            manager.Describe("PJ-404", recipeId: Recipe),
            manager.SetStartMethod("PJ-404", true),
            manager.SetPauseEvents("PJ-404", [7]),
            manager.BindMaterial("PJ-404", ProcessJobMaterial.None),
            manager.SetRecipeVariables("PJ-404", [new("TEMP", "1")]),
            manager.Command("PJ-404", ProcessJobCommands.Start),
        })
        {
            Assert.Equal(ServiceErrorCodes.UnknownObjectInstance, result.Code());
            Assert.Equal("PJ-404", result.ProcessJobId);
            Assert.Contains("no process job", result.Reason, StringComparison.Ordinal);
        }
    }

    // ------------------------------------------------------------- the lifecycle

    [Fact]
    public void A_job_that_starts_itself_goes_from_setup_straight_to_processing()
    {
        var manager = Queued();

        Assert.True(manager.BeginSetup("PJ-1").IsAccepted);
        Assert.Equal(ProcessJobState.SettingUp, Job(manager).State);
        Assert.Empty(manager.Queue);
        Assert.Equal(0, manager.QueuePosition("PJ-1"));
        Assert.True(Job(manager).IsActive);

        Assert.True(manager.SetupComplete("PJ-1").IsAccepted);
        Assert.Equal(ProcessJobState.Processing, Job(manager).State);
    }

    [Fact]
    public void A_job_that_waits_for_the_host_stops_at_waiting_for_start()
    {
        var manager = Queued(startsAutomatically: false);

        Assert.True(manager.BeginSetup("PJ-1").IsAccepted);
        Assert.True(manager.SetupComplete("PJ-1").IsAccepted);

        // The one place StartsAutomatically decides anything, and the reason the field exists.
        Assert.Equal(ProcessJobState.WaitingForStart, Job(manager).State);

        Assert.True(manager.Command("PJ-1", ProcessJobCommands.Start).IsAccepted);
        Assert.Equal(ProcessJobState.Processing, Job(manager).State);
    }

    [Theory]
    [InlineData(ProcessJobState.SettingUp)]
    [InlineData(ProcessJobState.WaitingForStart)]
    [InlineData(ProcessJobState.Processing)]
    [InlineData(ProcessJobState.Pausing)]
    [InlineData(ProcessJobState.Paused)]
    [InlineData(ProcessJobState.Stopping)]
    [InlineData(ProcessJobState.Aborting)]
    [InlineData(ProcessJobState.ProcessComplete)]
    public void Only_a_queued_job_can_be_taken_up(ProcessJobState from)
    {
        var manager = In(from);

        var refusal = manager.BeginSetup("PJ-1");

        Assert.False(refusal.IsAccepted);
        Assert.Contains(from.ToString(), refusal.Reason, StringComparison.Ordinal);
        Assert.Equal(from, Job(manager).State);
    }

    [Fact]
    public void Setup_can_only_finish_once_and_only_from_setting_up()
    {
        var manager = Queued();

        Assert.False(manager.SetupComplete("PJ-1").IsAccepted);

        Assert.True(manager.BeginSetup("PJ-1").IsAccepted);
        Assert.True(manager.SetupComplete("PJ-1").IsAccepted);

        var refusal = manager.SetupComplete("PJ-1");

        Assert.False(refusal.IsAccepted);
        Assert.Contains(nameof(ProcessJobState.Processing), refusal.Reason, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(ProcessJobState.Queued)]
    [InlineData(ProcessJobState.SettingUp)]
    [InlineData(ProcessJobState.Processing)]
    [InlineData(ProcessJobState.Pausing)]
    [InlineData(ProcessJobState.Paused)]
    [InlineData(ProcessJobState.ProcessComplete)]
    public void Only_a_job_waiting_for_a_start_can_be_started(ProcessJobState from)
    {
        var manager = In(from);

        var refusal = manager.Start("PJ-1");

        // Setting up is the interesting one: the material is still coming in, and a start there
        // would run a recipe over wafers that have not arrived.
        Assert.False(refusal.IsAccepted);
        Assert.Contains(from.ToString(), refusal.Reason, StringComparison.Ordinal);
        Assert.Equal(from, Job(manager).State);
    }

    // ------------------------------------------------------- pausing and resuming

    [Fact]
    public void A_pause_lands_in_pausing_and_only_the_machine_finishes_it()
    {
        var manager = Processing();

        Assert.True(manager.Pause("PJ-1").IsAccepted);

        // Not Paused: the machine has to get to a point where pausing is safe, and saying it is
        // already there would be the state machine lying on the equipment's behalf.
        Assert.Equal(ProcessJobState.Pausing, Job(manager).State);
        Assert.True(Job(manager).IsActive);

        Assert.True(manager.PauseComplete("PJ-1").IsAccepted);
        Assert.Equal(ProcessJobState.Paused, Job(manager).State);

        Assert.True(manager.Resume("PJ-1").IsAccepted);
        Assert.Equal(ProcessJobState.Processing, Job(manager).State);
    }

    [Fact]
    public void A_second_pause_while_pausing_changes_nothing()
    {
        var manager = In(ProcessJobState.Pausing);

        var refusal = manager.Pause("PJ-1");

        Assert.False(refusal.IsAccepted);
        Assert.Contains(nameof(ProcessJobState.Pausing), refusal.Reason, StringComparison.Ordinal);
        Assert.Equal(ProcessJobState.Pausing, Job(manager).State);
    }

    [Theory]
    [InlineData(ProcessJobState.Queued)]
    [InlineData(ProcessJobState.Paused)]
    [InlineData(ProcessJobState.Stopping)]
    [InlineData(ProcessJobState.Aborting)]
    [InlineData(ProcessJobState.ProcessComplete)]
    public void Only_a_job_that_is_executing_can_be_paused(ProcessJobState from)
    {
        var manager = In(from);

        Assert.False(manager.Pause("PJ-1").IsAccepted);
        Assert.Equal(from, Job(manager).State);
    }

    [Theory]
    [InlineData(ProcessJobState.SettingUp, false)]
    [InlineData(ProcessJobState.WaitingForStart, false)]
    [InlineData(ProcessJobState.Processing, false)]
    [InlineData(ProcessJobState.SettingUp, true)]
    [InlineData(ProcessJobState.WaitingForStart, true)]
    [InlineData(ProcessJobState.Processing, true)]
    public void A_resume_goes_back_to_where_the_pause_was_asked_for(ProcessJobState from, bool hasLanded)
    {
        var manager = In(from);
        List<ProcessJobMilestone?> milestones = [];

        Assert.Null(Job(manager).PausedFrom);
        manager.JobStateChanged += (_, change) => milestones.Add(change.Milestone);

        Assert.True(manager.Command("PJ-1", ProcessJobCommands.Pause).IsAccepted);
        Assert.Equal(from, Job(manager).PausedFrom);

        if (hasLanded)
        {
            Assert.True(manager.PauseComplete("PJ-1").IsAccepted);
            Assert.Equal(from, Job(manager).PausedFrom);
        }

        // Nothing that belongs to the state it was paused in works while it is held.
        Assert.False(manager.SetupComplete("PJ-1").IsAccepted);
        Assert.False(manager.Start("PJ-1").IsAccepted);

        Assert.True(manager.Command("PJ-1", ProcessJobCommands.Resume).IsAccepted);
        Assert.Equal((from, (ProcessJobState?)null), (Job(manager).State, Job(manager).PausedFrom));

        // The host has been told that it reached that state, and is not told again.
        Assert.All(milestones, Assert.Null);
        Assert.Equal(hasLanded ? 3 : 2, milestones.Count);
    }

    [Fact]
    public void Only_a_pausing_job_can_finish_pausing()
    {
        var manager = Processing();

        var refusal = manager.PauseComplete("PJ-1");

        Assert.False(refusal.IsAccepted);
        Assert.Contains(nameof(ProcessJobState.Processing), refusal.Reason, StringComparison.Ordinal);
        Assert.Equal(ProcessJobState.Processing, Job(manager).State);
    }

    // ------------------------------------------------------------------- endings

    [Fact]
    public void A_job_that_works_through_its_material_completes()
    {
        var manager = Processing();

        Assert.True(manager.MaterialProcessed("PJ-1").IsAccepted);

        var job = Job(manager);

        Assert.Equal(ProcessJobState.ProcessComplete, job.State);
        Assert.Equal(ProcessJobCompletion.Completed, job.Completion);
        Assert.True(job.IsFinished);
        Assert.False(job.IsActive);
    }

    [Theory]
    [InlineData(ProcessJobState.Pausing)]
    [InlineData(ProcessJobState.Paused)]
    [InlineData(ProcessJobState.Stopping)]
    [InlineData(ProcessJobState.Aborting)]
    public void Only_a_processing_job_can_have_finished_processing(ProcessJobState from)
    {
        var manager = In(from);

        var refusal = manager.MaterialProcessed("PJ-1");

        // A paused job has not finished, and a job being stopped ends as Stopped: calling either
        // of those a completion would tell a host the material is done.
        Assert.False(refusal.IsAccepted);
        Assert.Contains(from.ToString(), refusal.Reason, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(ProcessJobState.SettingUp)]
    [InlineData(ProcessJobState.WaitingForStart)]
    [InlineData(ProcessJobState.Processing)]
    [InlineData(ProcessJobState.Pausing)]
    [InlineData(ProcessJobState.Paused)]
    public void A_stop_takes_a_live_job_through_stopping(ProcessJobState from)
    {
        var manager = In(from);

        Assert.True(manager.Command("PJ-1", ProcessJobCommands.Stop).IsAccepted);
        Assert.Equal(ProcessJobState.Stopping, Job(manager).State);

        // A pause that had not landed is overtaken rather than waited for.
        Assert.True(manager.StopComplete("PJ-1").IsAccepted);
        Assert.Equal(ProcessJobState.ProcessComplete, Job(manager).State);
        Assert.Equal(ProcessJobCompletion.Stopped, Job(manager).Completion);
    }

    [Theory]
    [InlineData(ProcessJobState.SettingUp)]
    [InlineData(ProcessJobState.WaitingForStart)]
    [InlineData(ProcessJobState.Processing)]
    [InlineData(ProcessJobState.Pausing)]
    [InlineData(ProcessJobState.Paused)]
    [InlineData(ProcessJobState.Stopping)]
    public void An_abort_overtakes_everything_including_a_tidy_stop(ProcessJobState from)
    {
        var manager = In(from);

        Assert.True(manager.Command("PJ-1", ProcessJobCommands.Abort).IsAccepted);
        Assert.Equal(ProcessJobState.Aborting, Job(manager).State);

        Assert.True(manager.AbortComplete("PJ-1").IsAccepted);
        Assert.Equal(ProcessJobCompletion.Aborted, Job(manager).Completion);
    }

    [Fact]
    public void An_abort_cannot_be_overtaken_by_a_stop_or_by_another_abort()
    {
        var manager = In(ProcessJobState.Aborting);

        Assert.False(manager.Stop("PJ-1").IsAccepted);
        Assert.False(manager.Abort("PJ-1").IsAccepted);

        // Aborting is already the fastest ending there is; there is nothing to escalate to.
        Assert.Equal(ProcessJobState.Aborting, Job(manager).State);
    }

    [Fact]
    public void A_stopping_job_cannot_be_stopped_again_or_paused()
    {
        var manager = In(ProcessJobState.Stopping);

        Assert.False(manager.Stop("PJ-1").IsAccepted);
        Assert.False(manager.Pause("PJ-1").IsAccepted);
        Assert.False(manager.Resume("PJ-1").IsAccepted);
        Assert.Equal(ProcessJobState.Stopping, Job(manager).State);
    }

    [Theory]
    [InlineData(ProcessJobCommands.Cancel)]
    [InlineData(ProcessJobCommands.Stop)]
    [InlineData(ProcessJobCommands.Abort)]
    [InlineData("S16F17")]
    public void Whatever_ends_a_queued_job_it_is_gone(string how)
    {
        var manager = Queued();
        var job = Job(manager);
        List<ProcessJobStateChangedEventArgs> seen = [];

        Assert.True(manager.Create("PJ-2", Recipe).IsAccepted);
        manager.JobStateChanged += (_, change) => seen.Add(change);

        var ended = how is "S16F17" ? manager.Dequeue("PJ-1") : manager.Command("PJ-1", how);

        Assert.True(ended.IsAccepted, ended.Reason);
        Assert.Equal("PJ-1", ended.ProcessJobId);
        Assert.Null(manager.Find("PJ-1"));
        Assert.Equal(["PJ-2"], manager.Queue);

        // Whoever still holds it can tell, although it is in no state any more.
        Assert.True(job.IsFinished);
        Assert.False(job.IsActive);
        Assert.Equal(ProcessJobCompletion.Cancelled, job.Completion);

        var change = Assert.Single(seen);

        Assert.Same(job, change.Job);
        Assert.Equal((ProcessJobTransition.QueuedToRemoved, ProcessJobMilestone.Complete), (change.Transition, change.Milestone));
        Assert.Equal(ProcessJobCompletion.Cancelled, change.Completion);

        // And the name comes back, with a job of its own.
        Assert.True(manager.Create("PJ-1", Recipe).IsAccepted);
        Assert.False(Job(manager).IsFinished);
    }

    [Theory]
    [InlineData(ProcessJobState.SettingUp)]
    [InlineData(ProcessJobState.WaitingForStart)]
    [InlineData(ProcessJobState.Processing)]
    [InlineData(ProcessJobState.Pausing)]
    [InlineData(ProcessJobState.Paused)]
    [InlineData(ProcessJobState.Stopping)]
    [InlineData(ProcessJobState.Aborting)]
    [InlineData(ProcessJobState.ProcessComplete)]
    public void A_job_the_machine_has_taken_up_cannot_be_cancelled(ProcessJobState from)
    {
        var manager = In(from);

        var refusal = manager.Cancel("PJ-1");

        // The machine has something to undo by then, and a cancel would give it no time to.
        Assert.Equal(ServiceErrorCodes.CommandNotValidForState, refusal.Code());
        Assert.Contains("stop or abort it", refusal.Reason, StringComparison.Ordinal);
        Assert.Equal(from, Job(manager).State);
    }

    [Fact]
    public void Nothing_at_all_comes_out_of_process_complete()
    {
        var manager = Processing();

        Assert.True(manager.MaterialProcessed("PJ-1").IsAccepted);

        foreach (var result in new[]
        {
            manager.BeginSetup("PJ-1"),
            manager.SetupComplete("PJ-1"),
            manager.Start("PJ-1"),
            manager.Pause("PJ-1"),
            manager.PauseComplete("PJ-1"),
            manager.Resume("PJ-1"),
            manager.Stop("PJ-1"),
            manager.StopComplete("PJ-1"),
            manager.Abort("PJ-1"),
            manager.AbortComplete("PJ-1"),
            manager.Cancel("PJ-1"),
            manager.MaterialProcessed("PJ-1"),
            manager.Describe("PJ-1", recipeId: "RECIPE-OTHER"),
            manager.SetPauseEvents("PJ-1", [7]),
            manager.SetStartMethod("PJ-1", false),
            manager.BindMaterial("PJ-1", ProcessJobMaterial.None),
            manager.SetRecipeVariables("PJ-1", [new("TEMP", "900")]),
        })
        {
            Assert.False(result.IsAccepted);
        }

        // And the ending it had is the ending it keeps.
        Assert.Equal(ProcessJobCompletion.Completed, Job(manager).Completion);
    }

    // ------------------------------------------------------- dequeued and forgotten

    [Fact]
    public void A_waiting_job_can_be_dequeued_and_one_that_is_over_can_be_forgotten()
    {
        foreach (var from in Enum.GetValues<ProcessJobState>())
        {
            var dequeued = In(from);
            var removed = In(from);

            Assert.Equal(from is ProcessJobState.Queued, dequeued.Dequeue("PJ-1").IsAccepted);
            Assert.Equal(from is ProcessJobState.ProcessComplete, removed.Remove("PJ-1").IsAccepted);

            Assert.Equal(from is ProcessJobState.Queued ? 0 : 1, dequeued.Jobs.Count);
            Assert.Equal(from is ProcessJobState.ProcessComplete ? 0 : 1, removed.Jobs.Count);

            if (from is ProcessJobState.Queued)
            {
                // And the name comes back, which is what makes a long-running machine possible.
                Assert.Empty(dequeued.Queue);
                Assert.True(dequeued.Create("PJ-1", Recipe).IsAccepted);
            }
        }
    }

    // ------------------------------------------------------------------ the queue

    [Fact]
    public void The_queue_is_the_jobs_that_are_still_waiting()
    {
        var manager = new ProcessJobManager();

        foreach (var name in new[] { "PJ-1", "PJ-2", "PJ-3" })
        {
            Assert.True(manager.Create(name, Recipe).IsAccepted);
        }

        Assert.Equal(["PJ-1", "PJ-2", "PJ-3"], manager.Queue);
        Assert.Equal(2, manager.QueuePosition("PJ-2"));

        Assert.True(manager.BeginSetup("PJ-1").IsAccepted);

        // Taken up, so no longer waiting - and the rest move up, which is what a position means.
        Assert.Equal(["PJ-2", "PJ-3"], manager.Queue);
        Assert.Equal(0, manager.QueuePosition("PJ-1"));
        Assert.Equal(1, manager.QueuePosition("PJ-2"));
    }

    [Fact]
    public void The_queue_can_be_reordered()
    {
        var manager = new ProcessJobManager();

        foreach (var name in new[] { "PJ-1", "PJ-2", "PJ-3" })
        {
            Assert.True(manager.Create(name, Recipe).IsAccepted);
        }

        Assert.True(manager.Reorder(["PJ-3", "PJ-1", "PJ-2"]).IsAccepted);

        Assert.Equal(["PJ-3", "PJ-1", "PJ-2"], manager.Queue);
        Assert.Equal(1, manager.QueuePosition("PJ-3"));
    }

    [Fact]
    public void A_reorder_of_the_wrong_length_or_with_a_name_twice_is_refused()
    {
        var manager = new ProcessJobManager();

        Assert.True(manager.Create("PJ-1", Recipe).IsAccepted);
        Assert.True(manager.Create("PJ-2", Recipe).IsAccepted);

        var short_ = manager.Reorder(["PJ-1"]);
        var twice = manager.Reorder(["PJ-1", "PJ-1"]);

        Assert.False(short_.IsAccepted);
        Assert.Contains("names 1", short_.Reason, StringComparison.Ordinal);
        Assert.Equal(ServiceErrorCodes.ParametersImproperlySpecified, twice.Code());
        Assert.Contains("twice", twice.Reason, StringComparison.Ordinal);
        Assert.Equal(["PJ-1", "PJ-2"], manager.Queue);
    }

    [Fact]
    public void A_reorder_naming_a_job_the_machine_has_taken_up_is_refused()
    {
        var manager = new ProcessJobManager();

        Assert.True(manager.Create("PJ-1", Recipe).IsAccepted);
        Assert.True(manager.Create("PJ-2", Recipe).IsAccepted);
        Assert.True(manager.BeginSetup("PJ-1").IsAccepted);

        var refusal = manager.Reorder(["PJ-1"]);

        // A job being set up is not in the queue, and a reorder is not a way back into it.
        Assert.Equal(ServiceErrorCodes.UnknownObjectInstance, refusal.Code());
        Assert.Contains("not in the queue", refusal.Reason, StringComparison.Ordinal);
        Assert.Equal("PJ-2", Assert.Single(manager.Queue));
    }

    // ------------------------------------------------------------ the description

    /// <summary>What may still be changed, and until when. Every state, so that none is assumed.</summary>
    [Fact]
    public void Each_part_of_a_job_can_be_changed_for_as_long_as_it_matters()
    {
        foreach (var from in Enum.GetValues<ProcessJobState>())
        {
            Check(from is ProcessJobState.Queued, manager => manager.Describe("PJ-1", "RECIPE-9"));

            Check(
                from is ProcessJobState.Queued or ProcessJobState.SettingUp,
                manager => manager.BindMaterial("PJ-1", ProcessJobMaterial.InCarriers(new ProcessJobCarrier("CAR-1"))));

            Check(
                from is ProcessJobState.Queued or ProcessJobState.SettingUp,
                manager => manager.SetStartMethod("PJ-1", false));

            Check(from is not ProcessJobState.ProcessComplete, manager => manager.SetPauseEvents("PJ-1", [2_500]));

            Check(
                from is not (ProcessJobState.Stopping or ProcessJobState.Aborting or ProcessJobState.ProcessComplete),
                manager => manager.SetRecipeVariables("PJ-1", [new("TEMP", "300")]));

            void Check(bool isAllowed, Func<ProcessJobManager, ProcessJobResult> change)
            {
                var manager = In(from);
                var before = Written(manager);
                var result = change(manager);

                Assert.Equal(isAllowed, result.IsAccepted);
                Assert.Equal(isAllowed, before != Written(manager));

                if (!isAllowed)
                {
                    Assert.Equal(ServiceErrorCodes.CommandNotValidForState, result.Code());
                    Assert.Contains($"is {from};", result.Reason, StringComparison.Ordinal);
                }
            }
        }

        static string Written(ProcessJobManager manager)
        {
            var job = Job(manager);

            // A job that waits for a host is created that way, so the flag alone would hide a change.
            return $"{job.RecipeId} {job.Material} {job.StartsAutomatically} "
                + $"{string.Join(',', job.PauseEventIds)} {string.Join(',', job.Variables())}";
        }
    }

    [Fact]
    public void Describing_changes_only_what_it_names_and_keeps_the_rules_of_a_create()
    {
        var manager = Queued();

        Assert.True(manager.Describe("PJ-1", recipeId: "RECIPE-9").IsAccepted);
        Assert.Equal(ProcessJobRecipeMethod.WithVariableTuning, Job(manager).RecipeMethod);

        Assert.Equal(ServiceErrorCodes.InsufficientParameters, manager.Describe("PJ-1", string.Empty).Code());

        // It has a variable, so it cannot be told to run the recipe as it is.
        Assert.Equal(
            ServiceErrorCodes.ParametersImproperlySpecified,
            manager.Describe("PJ-1", recipeMethod: ProcessJobRecipeMethod.RecipeOnly).Code());

        Assert.Equal("RECIPE-9", Job(manager).RecipeId);
        Assert.Equal(ProcessJobRecipeMethod.WithVariableTuning, Job(manager).RecipeMethod);
    }

    [Fact]
    public void Variables_replace_the_ones_they_name_and_all_are_set_or_none()
    {
        var manager = Queued();

        Assert.True(manager.SetRecipeVariables("PJ-1", [new("PRESSURE", "1"), new("FLOW", "2")]).IsAccepted);
        Assert.True(manager.SetRecipeVariables("PJ-1", [new("TEMP", "300")]).IsAccepted);
        Assert.Equal(["PRESSURE=1", "FLOW=2", "TEMP=300"], Job(manager).Variables());

        Assert.Equal(
            ServiceErrorCodes.ParametersImproperlySpecified,
            manager.SetRecipeVariables("PJ-1", [new("FLOW", "3"), new("X", "1"), new("X", "2")]).Code());
        Assert.Equal(["PRESSURE=1", "FLOW=2", "TEMP=300"], Job(manager).Variables());
    }

    [Fact]
    public void A_job_that_runs_its_recipe_as_it_is_cannot_be_tuned_later_either()
    {
        var manager = new ProcessJobManager();

        Assert.True(manager.Create("PJ-1", Recipe).IsAccepted);
        Assert.Equal(ProcessJobRecipeMethod.RecipeOnly, Job(manager).RecipeMethod);
        Assert.Equal(
            ServiceErrorCodes.UnsupportedOption,
            manager.SetRecipeVariables("PJ-1", [new("TEMP", "300")]).Code());
        Assert.Empty(Job(manager).Parameters);
    }

    [Fact]
    public void The_order_of_material_is_one_the_machine_can_work_in()
    {
        var manager = new ProcessJobManager();

        Assert.Equal(ProcessJobMaterialOrder.ArrivalSequence, manager.MaterialOrder);
        Assert.True(manager.SetMaterialOrder(ProcessJobMaterialOrder.MaximizeThroughput));

        manager.SupportedMaterialOrders = [ProcessJobMaterialOrder.ArrivalSequence];

        Assert.False(manager.SetMaterialOrder(ProcessJobMaterialOrder.ListedSequence));
        Assert.Equal(ProcessJobMaterialOrder.MaximizeThroughput, manager.MaterialOrder);
    }

    [Fact]
    public void Material_is_either_in_carriers_or_named()
    {
        Assert.True(ProcessJobMaterial.None.IsEmpty);
        Assert.Equal("CAR-1", new ProcessJobCarrier("CAR-1").ToString());
        Assert.Equal("Lots L1, L2", ProcessJobMaterial.Named(ProcessJobMaterialFormat.Lots, ["L1", "L2"]).ToString());

        Assert.Throws<ArgumentOutOfRangeException>(
            () => ProcessJobMaterial.Named(ProcessJobMaterialFormat.Carriers, ["CAR-1"]));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => ProcessJobMaterial.Named((ProcessJobMaterialFormat)15, ["X"]));
    }

    // ------------------------------------------------------------------ commands

    [Fact]
    public void Every_command_name_reaches_the_transition_it_names()
    {
        var manager = Queued(startsAutomatically: false);

        Assert.True(manager.BeginSetup("PJ-1").IsAccepted);
        Assert.True(manager.SetupComplete("PJ-1").IsAccepted);

        Assert.True(manager.Command("PJ-1", ProcessJobCommands.Start).IsAccepted);
        Assert.Equal(ProcessJobState.Processing, Job(manager).State);

        Assert.True(manager.Command("PJ-1", ProcessJobCommands.Pause).IsAccepted);
        Assert.True(manager.PauseComplete("PJ-1").IsAccepted);
        Assert.Equal(ProcessJobState.Paused, Job(manager).State);

        Assert.True(manager.Command("PJ-1", ProcessJobCommands.Resume).IsAccepted);
        Assert.Equal(ProcessJobState.Processing, Job(manager).State);

        Assert.True(manager.Command("PJ-1", ProcessJobCommands.Stop).IsAccepted);
        Assert.Equal(ProcessJobState.Stopping, Job(manager).State);

        Assert.True(manager.Command("PJ-1", ProcessJobCommands.Abort).IsAccepted);
        Assert.Equal(ProcessJobState.Aborting, Job(manager).State);
    }

    [Fact]
    public void A_command_nobody_defined_is_not_one_that_cannot_be_done_now()
    {
        var manager = Queued();

        var unknown = manager.Command("PJ-1", "TELEPORT");

        Assert.Equal(ServiceErrorCodes.InvalidCommand, unknown.Code());
        Assert.Contains("TELEPORT", unknown.Reason, StringComparison.Ordinal);
        Assert.Equal(
            ServiceErrorCodes.CommandNotValidForState,
            manager.Command("PJ-1", ProcessJobCommands.Pause).Code());
    }

    [Fact]
    public void A_command_is_matched_by_its_spelling_and_not_by_its_casing()
    {
        var manager = Processing();

        Assert.True(manager.Command("PJ-1", "pause").IsAccepted);
        Assert.Equal(ProcessJobState.Pausing, Job(manager).State);

        Assert.False(manager.Command("PJ-1", " PAUSE").IsAccepted);
    }

    // ---------------------------------------------------- several jobs at once

    [Fact]
    public void Two_jobs_can_process_at_the_same_time()
    {
        var manager = new ProcessJobManager();

        foreach (var name in new[] { "PJ-1", "PJ-2" })
        {
            Assert.True(manager.Create(name, Recipe).IsAccepted);
            Assert.True(manager.BeginSetup(name).IsAccepted);
            Assert.True(manager.SetupComplete(name).IsAccepted);
        }

        // The rule E94 has and E40 does not: a control job is one lot, and a tool with four
        // chambers runs four process jobs. Nothing here refuses the second.
        Assert.Equal(ProcessJobState.Processing, Job(manager, "PJ-1").State);
        Assert.Equal(ProcessJobState.Processing, Job(manager, "PJ-2").State);
        Assert.Empty(manager.Queue);
    }

    [Fact]
    public void Two_threads_racing_to_take_up_one_job_produce_one_setup()
    {
        var manager = new ProcessJobManager();

        Assert.True(manager.Create("PJ-1", Recipe).IsAccepted);

        var accepted = 0;

        Parallel.For(0, 32, _ =>
        {
            if (manager.BeginSetup("PJ-1").IsAccepted)
            {
                Interlocked.Increment(ref accepted);
            }
        });

        // One lock around every transition, and this is what it buys: two schedulers asking at the
        // same moment do not both start setting the same job up.
        Assert.Equal(1, accepted);
        Assert.Equal(ProcessJobState.SettingUp, Job(manager).State);
        Assert.Empty(manager.Queue);
    }

    [Fact]
    public void The_collections_a_caller_gets_are_snapshots()
    {
        var manager = Queued();

        var jobs = manager.Jobs;
        var queue = manager.Queue;

        Assert.True(manager.Create("PJ-2", Recipe).IsAccepted);

        Assert.Single(jobs);
        Assert.Single(queue);
        Assert.Equal(2, manager.Jobs.Count);
    }

    // -------------------------------------------------------------------- events

    /// <summary>What two manuals print: the number, from where, to where, and what a host is told.</summary>
    public static TheoryData<int, string, ProcessJobState?, ProcessJobState?, ProcessJobMilestone?> TheEighteen() => new()
    {
        { 1, "", null, ProcessJobState.Queued, null },
        { 2, "begin", ProcessJobState.Queued, ProcessJobState.SettingUp, ProcessJobMilestone.Setup },
        { 3, "manual begin ready", ProcessJobState.SettingUp, ProcessJobState.WaitingForStart, ProcessJobMilestone.WaitingForStart },
        { 4, "begin ready", ProcessJobState.SettingUp, ProcessJobState.Processing, ProcessJobMilestone.Processing },
        { 5, "manual begin ready start", ProcessJobState.WaitingForStart, ProcessJobState.Processing, ProcessJobMilestone.Processing },
        { 6, "begin ready done", ProcessJobState.Processing, ProcessJobState.ProcessComplete, ProcessJobMilestone.ProcessingComplete },
        { 7, "begin ready done remove", ProcessJobState.ProcessComplete, null, ProcessJobMilestone.Complete },
        { 7, "begin stop stopped remove", ProcessJobState.ProcessComplete, null, ProcessJobMilestone.Complete },
        { 7, "begin abort aborted remove", ProcessJobState.ProcessComplete, null, ProcessJobMilestone.Complete },
        { 8, "begin pause", ProcessJobState.SettingUp, ProcessJobState.Pausing, null },
        { 8, "manual begin ready pause", ProcessJobState.WaitingForStart, ProcessJobState.Pausing, null },
        { 8, "begin ready pause", ProcessJobState.Processing, ProcessJobState.Pausing, null },
        { 9, "begin pause paused", ProcessJobState.Pausing, ProcessJobState.Paused, null },
        { 10, "begin pause resume", ProcessJobState.Pausing, ProcessJobState.SettingUp, null },
        { 10, "manual begin ready pause paused resume", ProcessJobState.Paused, ProcessJobState.WaitingForStart, null },
        { 10, "begin ready pause paused resume", ProcessJobState.Paused, ProcessJobState.Processing, null },
        { 11, "begin stop", ProcessJobState.SettingUp, ProcessJobState.Stopping, null },
        { 11, "manual begin ready stop", ProcessJobState.WaitingForStart, ProcessJobState.Stopping, null },
        { 11, "begin ready stop", ProcessJobState.Processing, ProcessJobState.Stopping, null },
        { 12, "begin pause stop", ProcessJobState.Pausing, ProcessJobState.Stopping, null },
        { 12, "begin pause paused stop", ProcessJobState.Paused, ProcessJobState.Stopping, null },
        { 13, "begin abort", ProcessJobState.SettingUp, ProcessJobState.Aborting, null },
        { 13, "manual begin ready abort", ProcessJobState.WaitingForStart, ProcessJobState.Aborting, null },
        { 13, "begin ready abort", ProcessJobState.Processing, ProcessJobState.Aborting, null },
        { 14, "begin stop abort", ProcessJobState.Stopping, ProcessJobState.Aborting, null },
        { 15, "begin pause abort", ProcessJobState.Pausing, ProcessJobState.Aborting, null },
        { 15, "begin pause paused abort", ProcessJobState.Paused, ProcessJobState.Aborting, null },
        { 16, "begin abort aborted", ProcessJobState.Aborting, ProcessJobState.ProcessComplete, null },
        { 17, "begin stop stopped", ProcessJobState.Stopping, ProcessJobState.ProcessComplete, null },
        { 18, "dequeue", ProcessJobState.Queued, null, ProcessJobMilestone.Complete },
    };

    [Theory]
    [MemberData(nameof(TheEighteen))]
    public void Every_transition_is_announced_by_its_number(
        int number,
        string steps,
        ProcessJobState? previous,
        ProcessJobState? current,
        ProcessJobMilestone? milestone)
    {
        var manager = new ProcessJobManager();
        List<ProcessJobStateChangedEventArgs> seen = [];
        string[] each = steps.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var isManual = each is ["manual", ..];

        manager.JobStateChanged += (_, change) => seen.Add(change);
        Assert.True(manager.Create("PJ-1", Recipe, ["W01"], !isManual).IsAccepted);

        foreach (var step in isManual ? each[1..] : each)
        {
            var result = step switch
            {
                "begin" => manager.BeginSetup("PJ-1"),
                "ready" => manager.SetupComplete("PJ-1"),
                "start" => manager.Start("PJ-1"),
                "done" => manager.MaterialProcessed("PJ-1"),
                "remove" => manager.Remove("PJ-1"),
                "dequeue" => manager.Dequeue("PJ-1"),
                "pause" => manager.Pause("PJ-1"),
                "paused" => manager.PauseComplete("PJ-1"),
                "resume" => manager.Resume("PJ-1"),
                "stop" => manager.Stop("PJ-1"),
                "stopped" => manager.StopComplete("PJ-1"),
                "abort" => manager.Abort("PJ-1"),
                "aborted" => manager.AbortComplete("PJ-1"),
                _ => throw new InvalidOperationException(step),
            };

            Assert.True(result.IsAccepted, result.Reason);
        }

        // One event for the creation and one for each step.
        Assert.Equal(each.Length + (isManual ? 0 : 1), seen.Count);

        var last = seen[^1];

        Assert.Equal((number, previous, current, milestone), ((int)last.Transition, last.Previous, last.Current, last.Milestone));
        Assert.Equal(last.Job.Completion, last.Completion);
        Assert.Equal(last.Current is null, manager.Find("PJ-1") is null);
        Assert.True(last.Current is null || last.Current == last.Job.State);

        // How it ended comes with the ending and with the job being gone, and with nothing before that.
        Assert.All(
            seen,
            change => Assert.Equal(change.Current is null or ProcessJobState.ProcessComplete, change.Completion is not null));
    }

    [Fact]
    public void The_eighteen_are_all_there_is()
    {
        Assert.Equal(Enumerable.Range(1, 18), Enum.GetValues<ProcessJobTransition>().Select(static value => (int)value));
        Assert.Equal(Enumerable.Range(1, 18), TheEighteen().Select(static row => row.Data.Item1).Distinct());
    }

    [Fact]
    public void A_job_that_is_resumed_does_not_reach_processing_again()
    {
        var manager = In(ProcessJobState.Paused);
        List<ProcessJobMilestone?> seen = [];

        manager.JobStateChanged += (_, args) => seen.Add(args.Milestone);

        Assert.True(manager.Resume("PJ-1").IsAccepted);
        Assert.Null(Assert.Single(seen));
    }

    [Fact]
    public void A_handler_sees_the_state_the_event_announces()
    {
        var manager = Processing();
        ProcessJobState? asRead = null;

        manager.JobStateChanged += (_, args) =>
        {
            if (args.Current is ProcessJobState.ProcessComplete)
            {
                asRead = args.Job.State;
            }
        };

        Assert.True(manager.MaterialProcessed("PJ-1").IsAccepted);

        // Raised after the move: a handler that read the job and saw Processing would put a report
        // on the wire saying the job is running at the moment it finished.
        Assert.Equal(ProcessJobState.ProcessComplete, asRead);
    }

    [Fact]
    public void A_refused_transition_announces_nothing()
    {
        var manager = Queued();
        var moves = 0;

        manager.JobStateChanged += (_, _) => moves++;

        Assert.False(manager.Start("PJ-1").IsAccepted);
        Assert.False(manager.Pause("PJ-1").IsAccepted);
        Assert.False(manager.MaterialProcessed("PJ-1").IsAccepted);
        Assert.False(manager.Command("PJ-1", "TELEPORT").IsAccepted);

        Assert.Equal(0, moves);
    }

    [Fact]
    public void Describing_a_job_announces_nothing_because_it_is_not_a_move()
    {
        var manager = Queued();
        var moves = 0;

        manager.JobStateChanged += (_, _) => moves++;

        Assert.True(manager.Describe("PJ-1", recipeId: "RECIPE-9").IsAccepted);
        Assert.True(manager.SetPauseEvents("PJ-1", [7]).IsAccepted);
        Assert.True(manager.BindMaterial("PJ-1", ProcessJobMaterial.None).IsAccepted);
        Assert.True(manager.SetRecipeVariables("PJ-1", [new("TEMP", "300")]).IsAccepted);

        Assert.Equal(0, moves);
    }
}
