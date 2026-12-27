// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.ControlJobs.UnitTests;

/// <summary>
/// E94's state machine, with no connection anywhere near it.
/// </summary>
/// <remarks>
/// <para>
/// A control job has no messages of its own, so almost all of E94 can be tested without a wire -
/// which is the point of keeping the manager free of one. These tests are the standard's rules
/// about what may follow what, as two public manuals print it.
/// </para>
/// <para>
/// So the discipline here is that every rule is tested from both sides: the transition that is
/// allowed, and the one that is refused with the refusing state named. A state machine tested only
/// where it says yes is a state machine that says yes to everything.
/// </para>
/// </remarks>
public class ControlJobManagerTests
{
    private static ControlJobManager Queued(
        string controlJobId = "CJ-1",
        ControlJobStartMethod startMethod = ControlJobStartMethod.Automatic)
    {
        var manager = new ControlJobManager();

        Assert.True(manager.Create(controlJobId, ["CAR-001"], startMethod).IsAccepted);

        return manager;
    }

    private static ControlJobManager Executing(string controlJobId = "CJ-1")
    {
        var manager = Queued(controlJobId);

        Assert.True(manager.Select(controlJobId).IsAccepted);
        Assert.True(manager.MaterialReady(controlJobId).IsAccepted);
        Assert.Equal(ControlJobState.Executing, manager.Find(controlJobId)!.State);

        return manager;
    }

    private static ControlJob Job(ControlJobManager manager, string controlJobId = "CJ-1")
    {
        var job = manager.Find(controlJobId);

        Assert.NotNull(job);

        return job;
    }

    // ------------------------------------------------------------------ creating

    [Fact]
    public void A_new_job_is_queued_and_in_the_queue()
    {
        var manager = Queued();

        var job = Job(manager);

        Assert.Equal(ControlJobState.Queued, job.State);
        Assert.Null(job.Completion);
        Assert.Equal("CAR-001", Assert.Single(job.Carriers));
        Assert.Equal("CJ-1", Assert.Single(manager.Queue));

        // Nothing is current until something is selected, which is what makes the queue a queue.
        Assert.Null(manager.Current);
        Assert.False(job.IsActive);
        Assert.False(job.IsFinished);
    }

    [Fact]
    public void A_job_remembers_everything_it_was_created_with()
    {
        var manager = new ControlJobManager();

        Assert.True(manager.Create("CJ-7", TestJob.Everything).IsAccepted);
        TestJob.AssertEverything(Job(manager, "CJ-7"));
    }

    [Fact]
    public void What_was_not_said_takes_its_default()
    {
        var manager = new ControlJobManager();

        Assert.True(manager.Create("CJ-1", new ControlJobProperties()).IsAccepted);

        var job = Job(manager);

        Assert.Equal((ControlJobStartMethod.Automatic, ControlJobProcessOrder.List), (job.StartMethod, job.ProcessOrder));
        Assert.Equal(string.Empty, job.DataCollectionPlan);
        Assert.Empty(job.Carriers);
        Assert.Empty(job.Processing);
        Assert.Empty(job.MaterialOutput);
        Assert.Empty(job.MaterialOutputByStatus);
        Assert.Empty(job.PauseEventIds);
    }

    public static TheoryData<ControlJobProperties> Impossible => new()
    {
        new ControlJobProperties { Carriers = ["CAR-001", string.Empty] },
        new ControlJobProperties { StartMethod = (ControlJobStartMethod)7 },
        new ControlJobProperties { ProcessOrder = 0 },
        new ControlJobProperties { ProcessOrder = (ControlJobProcessOrder)4 },
    };

    [Theory]
    [MemberData(nameof(Impossible))]
    public void What_no_job_can_be_is_refused_at_a_create_and_at_a_change(ControlJobProperties properties)
    {
        var manager = Queued();

        Assert.Equal(ServiceErrorCodes.InvalidAttributeValue, manager.Create("CJ-2", properties).Error?.Code);
        Assert.Equal(ServiceErrorCodes.InvalidAttributeValue, manager.Describe("CJ-1", properties).Error?.Code);
        Assert.Equal("CAR-001", Assert.Single(Assert.Single(manager.Jobs).Carriers));
    }

    [Fact]
    public void A_machine_with_an_objection_of_its_own_is_asked_each_time()
    {
        var manager = Queued();
        List<string> asked = [];

        manager.CheckProperties = (id, said) =>
        {
            asked.Add(id);

            return said.Processing is [{ ProcessJobId: "PJ-404" }]
                ? new ServiceError(ServiceErrorCodes.UnknownObjectInstance, "there is no PJ-404")
                : null;
        };

        var nobody = new ControlJobProperties { Processing = [new ControlJobProcessing("PJ-404")] };
        var somebody = new ControlJobProperties { Processing = [new ControlJobProcessing("PJ-1")] };

        Assert.Equal("there is no PJ-404", manager.Create("CJ-2", nobody).Error?.Text);
        Assert.Equal("there is no PJ-404", manager.Describe("CJ-1", nobody).Error?.Text);
        Assert.Empty(Job(manager).Processing);
        Assert.True(manager.Create("CJ-3", somebody).IsAccepted);
        Assert.True(manager.Describe("CJ-1", somebody).IsAccepted);
        Assert.Equal(["CJ-2", "CJ-1", "CJ-3", "CJ-1"], asked);
    }

    [Fact]
    public void An_objection_may_ask_the_manager_and_wait_for_somebody_who_does()
    {
        var manager = new ControlJobManager();

        // From another thread, because the lock would let the same one in. Any manager that takes this one's
        // lock while it holds its own is that other thread.
        manager.CheckProperties = (_, _) => Task.Run(() => manager.Jobs.Count).Wait(TimeSpan.FromSeconds(5))
            ? null
            : new ServiceError(70, "the lock was held.");

        Assert.Equal(string.Empty, manager.Create("CJ-1", new ControlJobProperties()).Reason);
        Assert.Equal(string.Empty, manager.Describe("CJ-1", new ControlJobProperties()).Reason);
    }

    [Fact]
    public void The_same_name_twice_is_refused_and_the_first_job_is_untouched()
    {
        var manager = Queued();

        Assert.True(manager.Select("CJ-1").IsAccepted);

        var refusal = manager.Create("CJ-1");

        Assert.False(refusal.IsAccepted);
        Assert.Contains("already exists", refusal.Reason, StringComparison.Ordinal);

        // And the second create has not reset the first job to Queued, which is the fault this
        // test exists for: a create that overwrote would un-select a running machine's job.
        Assert.Equal(ControlJobState.Selected, Job(manager).State);
        Assert.Single(manager.Jobs);
    }

    [Fact]
    public void A_job_with_no_name_is_refused()
    {
        var manager = new ControlJobManager();

        var refusal = manager.Create(string.Empty);

        Assert.False(refusal.IsAccepted);
        Assert.Contains("identifier", refusal.Reason, StringComparison.Ordinal);
        Assert.Empty(manager.Jobs);
    }

    [Fact]
    public void A_job_created_with_no_carriers_has_none_rather_than_null()
    {
        var manager = new ControlJobManager();

        Assert.True(manager.Create("CJ-1").IsAccepted);
        Assert.Empty(Job(manager).Carriers);
    }

    [Fact]
    public void Null_arguments_are_rejected_rather_than_stored()
    {
        var manager = new ControlJobManager();

        Assert.Throws<ArgumentNullException>(() => manager.Create(null!));
        Assert.Throws<ArgumentNullException>(() => manager.Find(null!));
        Assert.Throws<ArgumentNullException>(() => manager.Delete(null!));
        Assert.Throws<ArgumentNullException>(() => manager.Describe(null!, new ControlJobProperties()));
        Assert.Throws<ArgumentNullException>(() => manager.Reorder(null!));
        Assert.Throws<ArgumentNullException>(() => manager.Select(null!));
        Assert.Throws<ArgumentNullException>(() => manager.Command(null!, ControlJobCommand.Start));
    }

    [Fact]
    public void A_job_nobody_created_cannot_be_anything()
    {
        var manager = new ControlJobManager();

        Assert.Null(manager.Find("CJ-404"));

        foreach (var result in new[]
        {
            manager.Select("CJ-404"),
            manager.Deselect("CJ-404"),
            manager.MaterialReady("CJ-404"),
            manager.Start("CJ-404"),
            manager.Pause("CJ-404"),
            manager.Resume("CJ-404"),
            manager.MaterialFinished("CJ-404"),
            manager.Delete("CJ-404"),
            manager.Describe("CJ-404", new ControlJobProperties { ProcessOrder = ControlJobProcessOrder.Arrival }),
            manager.Command("CJ-404", ControlJobCommand.Abort),
        })
        {
            Assert.False(result.IsAccepted);
            Assert.Contains("no control job", result.Reason, StringComparison.Ordinal);
        }
    }

    // ----------------------------------------------------------------- selecting

    [Fact]
    public void Selecting_takes_the_job_out_of_the_queue_and_makes_it_current()
    {
        var manager = Queued();

        Assert.True(manager.Select("CJ-1").IsAccepted);

        Assert.Equal(ControlJobState.Selected, Job(manager).State);
        Assert.Empty(manager.Queue);
        Assert.Same(Job(manager), manager.Current);
    }

    [Fact]
    public void Only_one_job_can_be_selected_at_a_time()
    {
        var manager = Queued();

        Assert.True(manager.Create("CJ-2").IsAccepted);
        Assert.True(manager.Select("CJ-1").IsAccepted);

        var refusal = manager.Select("CJ-2");

        // The rule worth having: two selected jobs are two things believing they own the material.
        Assert.False(refusal.IsAccepted);
        Assert.Contains("CJ-1", refusal.Reason, StringComparison.Ordinal);
        Assert.Equal(ControlJobState.Queued, Job(manager, "CJ-2").State);
        Assert.Equal("CJ-2", Assert.Single(manager.Queue));
    }

    [Fact]
    public void A_job_that_has_been_selected_cannot_be_selected_again()
    {
        var manager = Queued();

        Assert.True(manager.Select("CJ-1").IsAccepted);

        var refusal = manager.Select("CJ-1");

        Assert.False(refusal.IsAccepted);

        // The state refuses it, and the whole message is asserted on purpose: an already-selected
        // job falls foul of the rule about room as well, so a test happy with either refusal
        // could not tell the two guards apart - and would go on passing with this one deleted.
        Assert.Equal(
            $"control job 'CJ-1' is {ControlJobState.Selected}; "
            + $"only a {ControlJobState.Queued} one can be selected.",
            refusal.Reason);
    }

    [Fact]
    public void Once_a_job_is_over_the_next_one_can_run()
    {
        var manager = Executing();

        Assert.True(manager.MaterialFinished("CJ-1").IsAccepted);
        Assert.True(manager.Create("CJ-2").IsAccepted);

        // Which is the whole reason Completed has to be reachable: a machine whose finished job
        // still counted as current would run one lot and stop forever.
        Assert.True(manager.Select("CJ-2").IsAccepted);
        Assert.True(manager.MaterialReady("CJ-2").IsAccepted);
        Assert.Equal(ControlJobState.Executing, Job(manager, "CJ-2").State);
        Assert.Same(Job(manager, "CJ-2"), manager.Current);
    }

    [Fact]
    public void Deselecting_changes_places_with_the_job_at_the_head_of_the_queue()
    {
        var manager = Queued();

        Assert.True(manager.Create("CJ-2").IsAccepted);
        Assert.True(manager.Create("CJ-3").IsAccepted);
        Assert.True(manager.Select("CJ-1").IsAccepted);

        List<(string, ControlJobState?, ControlJobTransition)> seen = [];
        manager.JobStateChanged += (_, args) => seen.Add((args.Job.ControlJobId, args.Current, args.Transition));

        Assert.True(manager.Deselect("CJ-1").IsAccepted);

        Assert.Equal(["CJ-1", "CJ-3"], manager.Queue);
        Assert.Equal(ControlJobState.Queued, Job(manager).State);
        Assert.Same(Job(manager, "CJ-2"), manager.Current);

        // Two jobs moved, so two transitions: E94's four for the one, and its three for the other.
        Assert.Equal(
            [
                ("CJ-1", ControlJobState.Queued, ControlJobTransition.SelectedToQueued),
                ("CJ-2", ControlJobState.Selected, ControlJobTransition.QueuedToSelected),
            ],
            seen);
    }

    [Fact]
    public void Deselecting_with_nobody_else_queued_leaves_nothing_selected()
    {
        var manager = Queued();

        Assert.True(manager.Select("CJ-1").IsAccepted);
        Assert.True(manager.Deselect("CJ-1").IsAccepted);
        Assert.Equal("CJ-1", Assert.Single(manager.Queue));
        Assert.Null(manager.Current);
    }

    [Fact]
    public void A_job_whose_material_is_there_cannot_be_deselected()
    {
        var manager = Queued(startMethod: ControlJobStartMethod.HostInitiated);

        Assert.True(manager.Select("CJ-1").IsAccepted);
        Assert.True(manager.MaterialReady("CJ-1").IsAccepted);

        var refusal = manager.Deselect("CJ-1");

        Assert.Equal(ServiceErrorCodes.CommandNotValidForState, refusal.Error!.Code);
        Assert.Contains(nameof(ControlJobState.WaitingForStart), refusal.Reason, StringComparison.Ordinal);
        Assert.Equal(ControlJobState.WaitingForStart, Job(manager).State);
        Assert.Empty(manager.Queue);
    }

    [Fact]
    public void A_running_job_cannot_be_deselected()
    {
        var manager = Executing();

        var refusal = manager.Deselect("CJ-1");

        // It is stopped or aborted instead: deselecting would leave material half processed with
        // nothing recording why.
        Assert.False(refusal.IsAccepted);
        Assert.Contains(nameof(ControlJobState.Executing), refusal.Reason, StringComparison.Ordinal);
        Assert.Equal(ControlJobState.Executing, Job(manager).State);
        Assert.Empty(manager.Queue);
    }

    [Fact]
    public void A_queued_job_cannot_be_deselected_because_it_is_not_selected()
    {
        var manager = Queued();

        Assert.False(manager.Deselect("CJ-1").IsAccepted);

        // And it has not been added to the queue a second time, which an unguarded insert would do.
        Assert.Equal("CJ-1", Assert.Single(manager.Queue));
    }

    // ------------------------------------------------------------------- running

    [Fact]
    public void An_automatic_job_starts_itself_when_its_material_is_ready()
    {
        var manager = Queued();

        Assert.True(manager.Select("CJ-1").IsAccepted);
        Assert.True(manager.MaterialReady("CJ-1").IsAccepted);

        Assert.Equal(ControlJobState.Executing, Job(manager).State);
        Assert.True(Job(manager).IsActive);
    }

    [Fact]
    public void A_host_initiated_job_waits_for_the_host()
    {
        var manager = Queued(startMethod: ControlJobStartMethod.HostInitiated);

        Assert.True(manager.Select("CJ-1").IsAccepted);
        Assert.True(manager.MaterialReady("CJ-1").IsAccepted);

        // The one place StartMethod decides anything, and the reason the enum exists.
        Assert.Equal(ControlJobState.WaitingForStart, Job(manager).State);

        Assert.True(manager.Start("CJ-1").IsAccepted);
        Assert.Equal(ControlJobState.Executing, Job(manager).State);
    }

    [Fact]
    public void Material_can_only_become_ready_for_a_selected_job()
    {
        var manager = Queued();

        var refusal = manager.MaterialReady("CJ-1");

        Assert.False(refusal.IsAccepted);
        Assert.Contains(nameof(ControlJobState.Queued), refusal.Reason, StringComparison.Ordinal);
        Assert.Equal(ControlJobState.Queued, Job(manager).State);
    }

    [Fact]
    public void Only_a_job_waiting_for_a_start_can_be_started()
    {
        var manager = Queued();

        Assert.False(manager.Start("CJ-1").IsAccepted);

        Assert.True(manager.Select("CJ-1").IsAccepted);

        var refusal = manager.Start("CJ-1");

        // Selected is not WaitingForStart: the material is still being brought in, and a start
        // here would run a job over carriers that have not arrived.
        Assert.False(refusal.IsAccepted);
        Assert.Contains(nameof(ControlJobState.Selected), refusal.Reason, StringComparison.Ordinal);
        Assert.Equal(ControlJobState.Selected, Job(manager).State);
    }

    [Fact]
    public void An_executing_job_cannot_be_started_again()
    {
        var manager = Executing();

        Assert.False(manager.Start("CJ-1").IsAccepted);
        Assert.Equal(ControlJobState.Executing, Job(manager).State);
    }

    [Fact]
    public void Pause_and_resume_go_back_and_forth()
    {
        var manager = Executing();

        Assert.True(manager.Pause("CJ-1").IsAccepted);
        Assert.Equal(ControlJobState.Paused, Job(manager).State);

        // A paused job still owns its material, which is what IsActive is for.
        Assert.True(Job(manager).IsActive);

        Assert.True(manager.Resume("CJ-1").IsAccepted);
        Assert.Equal(ControlJobState.Executing, Job(manager).State);
    }

    [Fact]
    public void Only_an_executing_job_can_be_paused_and_only_a_paused_one_resumed()
    {
        var manager = Queued();

        Assert.False(manager.Pause("CJ-1").IsAccepted);
        Assert.False(manager.Resume("CJ-1").IsAccepted);

        Assert.True(manager.Select("CJ-1").IsAccepted);
        Assert.True(manager.MaterialReady("CJ-1").IsAccepted);

        var refusal = manager.Resume("CJ-1");

        Assert.False(refusal.IsAccepted);
        Assert.Contains(nameof(ControlJobState.Executing), refusal.Reason, StringComparison.Ordinal);

        Assert.True(manager.Pause("CJ-1").IsAccepted);
        Assert.False(manager.Pause("CJ-1").IsAccepted);
        Assert.Equal(ControlJobState.Paused, Job(manager).State);
    }

    // ------------------------------------------------------------------- endings

    [Fact]
    public void A_job_that_works_through_its_material_completes()
    {
        var manager = Executing();

        Assert.True(manager.MaterialFinished("CJ-1").IsAccepted);

        var job = Job(manager);

        Assert.Equal(ControlJobState.Completed, job.State);
        Assert.Equal(ControlJobCompletion.Completed, job.Completion);
        Assert.True(job.IsFinished);
        Assert.False(job.IsActive);
        Assert.Null(manager.Current);
    }

    [Fact]
    public void A_paused_job_has_not_finished()
    {
        var manager = Executing();

        Assert.True(manager.Pause("CJ-1").IsAccepted);

        var refusal = manager.MaterialFinished("CJ-1");

        // Calling this a completion would tell a host the lot is done when it is sitting still.
        Assert.False(refusal.IsAccepted);
        Assert.Contains(nameof(ControlJobState.Paused), refusal.Reason, StringComparison.Ordinal);
        Assert.Equal(ControlJobState.Paused, Job(manager).State);
    }

    [Theory]
    [InlineData(ControlJobCommand.Abort, ControlJobCompletion.Aborted)]
    [InlineData(ControlJobCommand.Stop, ControlJobCompletion.Stopped)]
    public void A_running_job_can_be_aborted_or_stopped(ControlJobCommand command, ControlJobCompletion expected)
    {
        var manager = Executing();

        Assert.True(manager.Command("CJ-1", command).IsAccepted);

        var job = Job(manager);

        Assert.Equal(ControlJobState.Completed, job.State);
        Assert.Equal(expected, job.Completion);
    }

    [Theory]
    [InlineData(ControlJobCommand.Abort)]
    [InlineData(ControlJobCommand.Stop)]
    public void A_paused_job_can_be_aborted_or_stopped(ControlJobCommand command)
    {
        var manager = Executing();

        Assert.True(manager.Pause("CJ-1").IsAccepted);
        Assert.True(manager.Command("CJ-1", command).IsAccepted);
        Assert.Equal(ControlJobState.Completed, Job(manager).State);
    }

    [Theory]
    [InlineData(ControlJobCommand.Cancel, ControlJobCompletion.Cancelled)]
    [InlineData(ControlJobCommand.Stop, ControlJobCompletion.Stopped)]
    [InlineData(ControlJobCommand.Abort, ControlJobCompletion.Aborted)]
    public void A_queued_job_that_is_ended_is_gone_and_only_the_event_says_how(
        ControlJobCommand command,
        ControlJobCompletion expected)
    {
        var manager = Queued();
        ControlJobStateChangedEventArgs? seen = null;

        Assert.True(manager.Create("CJ-2").IsAccepted);
        manager.JobStateChanged += (_, args) => seen = args;

        Assert.True(manager.Command("CJ-1", command, ControlJobAction.RemoveJobs).IsAccepted);

        Assert.Null(manager.Find("CJ-1"));
        Assert.Equal("CJ-2", Assert.Single(manager.Queue));
        Assert.Equal((ControlJobState.Queued, null, ControlJobTransition.QueuedToRemoved), (seen!.Previous, seen.Current, seen.Transition));
        Assert.Equal((ControlJobState.Queued, true), (seen.Job.State, seen.Job.IsFinished));
        Assert.Equal((expected, expected), (seen.Completion, seen.Job.Completion));
        Assert.Equal(ControlJobAction.RemoveJobs, seen.Job.Action);

        // The name can be used again at once.
        Assert.True(manager.Create("CJ-1").IsAccepted);
    }

    /// <summary>A job in a state, with the process jobs a job needs to wait for any.</summary>
    private static ControlJobManager In(ControlJobState state, bool waits = false)
    {
        var manager = new ControlJobManager { EndsWithItsProcessJobs = waits };

        Assert.True(manager.Create("CJ-1", new ControlJobProperties
        {
            Processing = [new ControlJobProcessing("PJ-1")],
            StartMethod = state is ControlJobState.WaitingForStart ? ControlJobStartMethod.HostInitiated : ControlJobStartMethod.Automatic,
        }).IsAccepted);

        if (state is not ControlJobState.Queued)
        {
            Assert.True(manager.Select("CJ-1").IsAccepted);
        }

        if (state is not (ControlJobState.Queued or ControlJobState.Selected))
        {
            Assert.True(manager.MaterialReady("CJ-1").IsAccepted);
        }

        if (state is ControlJobState.Paused)
        {
            Assert.True(manager.Pause("CJ-1").IsAccepted);
        }

        Assert.Equal(state, Job(manager).State);

        return manager;
    }

    [Theory]
    [InlineData(ControlJobState.Selected)]
    [InlineData(ControlJobState.WaitingForStart)]
    [InlineData(ControlJobState.Executing)]
    [InlineData(ControlJobState.Paused)]
    public void Only_a_queued_job_can_be_cancelled_and_any_other_is_stopped_or_aborted(ControlJobState from)
    {
        var manager = In(from);
        var refusal = manager.Command("CJ-1", ControlJobCommand.Cancel);

        Assert.Equal(ServiceErrorCodes.CommandNotValidForState, refusal.Error!.Code);
        Assert.Contains("Stop or abort it", refusal.Reason, StringComparison.Ordinal);
        Assert.Contains(from.ToString(), refusal.Reason, StringComparison.Ordinal);
        Assert.Equal(from, Job(manager).State);

        Assert.True(manager.Command("CJ-1", ControlJobCommand.Stop, ControlJobAction.SaveJobs).IsAccepted);
        Assert.Equal((ControlJobState.Completed, ControlJobCompletion.Stopped), (Job(manager).State, Job(manager).Completion));
        Assert.Equal(ControlJobAction.SaveJobs, Job(manager).Action);
        Assert.Null(manager.Current);

        manager = In(from);
        Assert.True(manager.Command("CJ-1", ControlJobCommand.Abort).IsAccepted);
        Assert.Equal((ControlJobCompletion.Aborted, null), (Job(manager).Completion, Job(manager).Action));
    }

    [Theory]
    [InlineData(ControlJobCommand.Start)]
    [InlineData(ControlJobCommand.Pause)]
    [InlineData(ControlJobCommand.Resume)]
    [InlineData(ControlJobCommand.Deselect)]
    [InlineData(ControlJobCommand.HeadOfQueue)]
    public void Only_a_command_that_ends_a_job_has_an_action(ControlJobCommand command)
    {
        // From a state the command is allowed in, so it is the action that is refused.
        var state = command switch
        {
            ControlJobCommand.Start => ControlJobState.WaitingForStart,
            ControlJobCommand.Pause => ControlJobState.Executing,
            ControlJobCommand.Resume => ControlJobState.Paused,
            ControlJobCommand.Deselect => ControlJobState.Selected,
            _ => ControlJobState.Queued,
        };
        var manager = In(state);
        var refusal = manager.Command("CJ-1", command, ControlJobAction.SaveJobs);

        Assert.Equal(ServiceErrorCodes.ParametersImproperlySpecified, refusal.Error!.Code);
        Assert.Equal(state, Job(manager).State);
        Assert.True(manager.Command("CJ-1", command).IsAccepted);
    }

    [Fact]
    public void An_action_nobody_defined_is_refused()
    {
        var manager = In(ControlJobState.Executing);
        var refusal = manager.Command("CJ-1", ControlJobCommand.Stop, (ControlJobAction)2);

        Assert.Equal(ServiceErrorCodes.ParametersImproperlySpecified, refusal.Error!.Code);
        Assert.Contains("2 is no action", refusal.Reason, StringComparison.Ordinal);
        Assert.Equal(ControlJobState.Executing, Job(manager).State);
    }

    // --------------------------------------------------- ending with the process jobs

    [Theory]
    [InlineData(ControlJobState.Selected)]
    [InlineData(ControlJobState.WaitingForStart)]
    [InlineData(ControlJobState.Executing)]
    [InlineData(ControlJobState.Paused)]
    public void A_job_that_ends_with_its_process_jobs_keeps_its_state_until_they_have(ControlJobState from)
    {
        var manager = In(from, waits: true);
        List<ControlJobStateChangedEventArgs> seen = [];
        manager.JobStateChanged += (_, args) => seen.Add(args);

        Assert.True(manager.Command("CJ-1", ControlJobCommand.Stop, ControlJobAction.RemoveJobs).IsAccepted);
        Assert.Equal((from, ControlJobCompletion.Stopped, null), (Job(manager).State, Job(manager).Ending, Job(manager).Completion));
        Assert.Empty(seen);

        // Nothing but an abort moves it now.
        foreach (var refused in new[]
        {
            manager.Command("CJ-1", ControlJobCommand.Stop),
            manager.Command("CJ-1", ControlJobCommand.Cancel),
            manager.Deselect("CJ-1"),
            manager.MaterialReady("CJ-1"),
            manager.Start("CJ-1"),
            manager.Pause("CJ-1"),
            manager.Resume("CJ-1"),
            manager.MaterialFinished("CJ-1"),
        })
        {
            Assert.Equal(ServiceErrorCodes.CommandNotValidForState, refused.Error?.Code);
        }

        Assert.Contains("being stopped", manager.Command("CJ-1", ControlJobCommand.Stop).Reason, StringComparison.Ordinal);
        Assert.Equal(from, Job(manager).State);
        Assert.Same(Job(manager), manager.Current);

        Assert.True(manager.Command("CJ-1", ControlJobCommand.Abort).IsAccepted);
        Assert.Equal(ControlJobCompletion.Aborted, Job(manager).Ending);
        Assert.Contains("being aborted", manager.Command("CJ-1", ControlJobCommand.Abort).Reason, StringComparison.Ordinal);
        Assert.False(manager.Command("CJ-1", ControlJobCommand.Stop).IsAccepted);

        Assert.True(manager.ProcessJobsFinished("CJ-1").IsAccepted);
        Assert.Equal((ControlJobState.Completed, ControlJobCompletion.Aborted, null), (Job(manager).State, Job(manager).Completion, Job(manager).Ending));

        // An abort that said nothing leaves what the stop said.
        Assert.Equal(ControlJobAction.RemoveJobs, Job(manager).Action);
        Assert.Equal((from, ControlJobState.Completed), (Assert.Single(seen).Previous, seen[0].Current));
        Assert.False(manager.ProcessJobsFinished("CJ-1").IsAccepted);
    }

    [Fact]
    public void A_job_that_ends_with_its_process_jobs_completes_by_them_and_not_by_its_material()
    {
        var manager = In(ControlJobState.Executing, waits: true);

        Assert.Contains("when its process jobs do", manager.MaterialFinished("CJ-1").Reason, StringComparison.Ordinal);
        Assert.Equal(ControlJobState.Executing, Job(manager).State);
        Assert.True(manager.ProcessJobsFinished("CJ-1").IsAccepted);
        Assert.Equal(ControlJobCompletion.Completed, Job(manager).Completion);

        foreach (var state in new[] { ControlJobState.Queued, ControlJobState.Selected, ControlJobState.WaitingForStart, ControlJobState.Paused })
        {
            manager = In(state, waits: true);
            Assert.Contains(state.ToString(), manager.ProcessJobsFinished("CJ-1").Reason, StringComparison.Ordinal);
            Assert.Equal(state, Job(manager).State);
        }

        Assert.Equal(ServiceErrorCodes.UnknownObjectInstance, manager.ProcessJobsFinished("CJ-404").Error!.Code);
        Assert.Throws<ArgumentNullException>(() => manager.ProcessJobsFinished(null!));
    }

    [Fact]
    public void A_job_with_no_process_jobs_or_still_queued_waits_for_nobody()
    {
        var manager = Executing();
        manager.EndsWithItsProcessJobs = true;

        Assert.True(manager.Command("CJ-1", ControlJobCommand.Stop).IsAccepted);
        Assert.Equal(ControlJobState.Completed, Job(manager).State);

        manager = Executing();
        manager.EndsWithItsProcessJobs = true;
        Assert.True(manager.MaterialFinished("CJ-1").IsAccepted);

        manager = In(ControlJobState.Queued, waits: true);

        ControlJobCompletion? announced = null;
        manager.JobStateChanged += (_, e) => announced = e.Completion;

        Assert.True(manager.Command("CJ-1", ControlJobCommand.Stop).IsAccepted);
        Assert.Empty(manager.Jobs);
        Assert.Empty(manager.Queue);
        Assert.Equal(ControlJobCompletion.Stopped, announced);
    }

    [Fact]
    public void Nothing_at_all_comes_out_of_completed()
    {
        var manager = Executing();

        Assert.True(manager.Command("CJ-1", ControlJobCommand.Abort).IsAccepted);

        foreach (var result in new[]
        {
            manager.Select("CJ-1"),
            manager.Deselect("CJ-1"),
            manager.MaterialReady("CJ-1"),
            manager.Start("CJ-1"),
            manager.Pause("CJ-1"),
            manager.Resume("CJ-1"),
            manager.MaterialFinished("CJ-1"),
            manager.ProcessJobsFinished("CJ-1"),
            manager.Describe("CJ-1", new ControlJobProperties { ProcessOrder = ControlJobProcessOrder.Arrival }),
            manager.Command("CJ-1", ControlJobCommand.Abort),
            manager.Command("CJ-1", ControlJobCommand.Stop),
            manager.Command("CJ-1", ControlJobCommand.Cancel),
        })
        {
            Assert.False(result.IsAccepted);
        }

        // And the ending it already had is the ending it keeps: a second abort must not rewrite
        // the reason a job ended.
        Assert.Equal(ControlJobCompletion.Aborted, Job(manager).Completion);
    }

    // ------------------------------------------------------------------ deleting

    [Fact]
    public void A_finished_job_can_be_deleted_and_its_name_reused()
    {
        var manager = Executing();

        Assert.True(manager.MaterialFinished("CJ-1").IsAccepted);
        Assert.True(manager.Delete("CJ-1").IsAccepted);

        Assert.Empty(manager.Jobs);
        Assert.Null(manager.Find("CJ-1"));

        // Which is what makes a long-running machine possible: the names come back.
        Assert.True(manager.Create("CJ-1").IsAccepted);
        Assert.Equal(ControlJobState.Queued, Job(manager).State);
    }

    [Theory]
    [InlineData(ControlJobState.Selected)]
    [InlineData(ControlJobState.Executing)]
    [InlineData(ControlJobState.Paused)]
    public void A_job_that_was_taken_up_and_is_not_over_cannot_be_deleted(ControlJobState from)
    {
        var manager = Queued();

        Assert.True(manager.Select("CJ-1").IsAccepted);

        if (from is ControlJobState.Executing or ControlJobState.Paused)
        {
            Assert.True(manager.MaterialReady("CJ-1").IsAccepted);
        }

        if (from is ControlJobState.Paused)
        {
            Assert.True(manager.Pause("CJ-1").IsAccepted);
        }

        Assert.Equal(from, Job(manager).State);

        var refusal = manager.Delete("CJ-1");

        // Deleting a live job would leave its material with nothing to account for it.
        Assert.False(refusal.IsAccepted);
        Assert.Contains($"is {from}; only one that is Queued or Completed", refusal.Reason, StringComparison.Ordinal);
        Assert.Single(manager.Jobs);
    }

    [Fact]
    public void Deleting_a_queued_job_calls_it_off_and_takes_it_out_of_the_queue()
    {
        var manager = Queued();
        ControlJobStateChangedEventArgs? seen = null;

        Assert.True(manager.Create("CJ-2").IsAccepted);
        manager.JobStateChanged += (_, args) => seen = args;

        Assert.True(manager.Delete("CJ-1").IsAccepted);
        Assert.Equal((ControlJobTransition.QueuedToRemoved, ControlJobCompletion.Cancelled), (seen!.Transition, seen.Completion));

        // The half-done delete this guards against: gone from the one, still in the other.
        Assert.Null(manager.Find("CJ-1"));
        Assert.Equal(["CJ-2"], manager.Queue);
        Assert.True(manager.SelectNext().IsAccepted);
    }

    [Fact]
    public void A_job_whose_record_did_not_say_how_it_ended_is_not_said_to_have_been_called_off()
    {
        var manager = new ControlJobManager();
        List<ControlJobStateChangedEventArgs> seen = [];

        manager.JobStateChanged += (_, args) => seen.Add(args);
        Assert.True(manager.Restore(new ControlJobManagerSnapshot
        {
            Jobs = [new ControlJobSnapshot { ControlJobId = "CJ-1", State = ControlJobState.Completed }],
        }).IsAccepted);

        Assert.True(manager.Delete("CJ-1").IsAccepted);
        Assert.Equal((ControlJobTransition.CompletedToRemoved, null), (Assert.Single(seen).Transition, seen[0].Completion));
    }

    // ------------------------------------------------------------------ the queue

    [Fact]
    public void The_queue_keeps_the_order_jobs_were_created_in()
    {
        var manager = new ControlJobManager();

        foreach (var name in new[] { "CJ-1", "CJ-2", "CJ-3" })
        {
            Assert.True(manager.Create(name).IsAccepted);
        }

        Assert.Equal(["CJ-1", "CJ-2", "CJ-3"], manager.Queue);
    }

    [Fact]
    public void A_host_can_reorder_the_queue()
    {
        var manager = new ControlJobManager();

        foreach (var name in new[] { "CJ-1", "CJ-2", "CJ-3" })
        {
            Assert.True(manager.Create(name).IsAccepted);
        }

        Assert.True(manager.Reorder(["CJ-3", "CJ-1", "CJ-2"]).IsAccepted);
        Assert.Equal(["CJ-3", "CJ-1", "CJ-2"], manager.Queue);

        // And the order is the order: the next select takes the front of it.
        Assert.True(manager.Select("CJ-3").IsAccepted);
        Assert.Equal(["CJ-1", "CJ-2"], manager.Queue);
    }

    [Fact]
    public void A_reorder_that_leaves_a_job_out_is_refused()
    {
        var manager = new ControlJobManager();

        Assert.True(manager.Create("CJ-1").IsAccepted);
        Assert.True(manager.Create("CJ-2").IsAccepted);

        var refusal = manager.Reorder(["CJ-1"]);

        // A reorder that dropped a job would be a deletion wearing a reorder's clothes.
        Assert.False(refusal.IsAccepted);
        Assert.Contains("names 1", refusal.Reason, StringComparison.Ordinal);
        Assert.Equal(["CJ-1", "CJ-2"], manager.Queue);
    }

    [Fact]
    public void A_reorder_that_names_a_job_twice_is_refused()
    {
        var manager = new ControlJobManager();

        Assert.True(manager.Create("CJ-1").IsAccepted);
        Assert.True(manager.Create("CJ-2").IsAccepted);

        var refusal = manager.Reorder(["CJ-1", "CJ-1"]);

        Assert.False(refusal.IsAccepted);
        Assert.Contains("twice", refusal.Reason, StringComparison.Ordinal);
        Assert.Equal(["CJ-1", "CJ-2"], manager.Queue);
    }

    [Fact]
    public void A_reorder_that_names_the_selected_job_is_refused()
    {
        var manager = new ControlJobManager();

        Assert.True(manager.Create("CJ-1").IsAccepted);
        Assert.True(manager.Create("CJ-2").IsAccepted);
        Assert.True(manager.Select("CJ-1").IsAccepted);

        var refusal = manager.Reorder(["CJ-1"]);

        // A selected job is not in the queue, and a reorder is not a way back into it.
        Assert.False(refusal.IsAccepted);
        Assert.Contains("not in the queue", refusal.Reason, StringComparison.Ordinal);
        Assert.Equal("CJ-2", Assert.Single(manager.Queue));
        Assert.Equal(ControlJobState.Selected, Job(manager).State);
    }

    // --------------------------------------------------------------- describing

    [Fact]
    public void A_queued_job_can_be_changed()
    {
        var manager = Queued();

        Assert.True(manager.Describe("CJ-1", TestJob.Everything).IsAccepted);
        TestJob.AssertEverything(Job(manager));
    }

    [Fact]
    public void Describing_changes_only_what_it_names()
    {
        var manager = new ControlJobManager();

        Assert.True(manager.Create("CJ-1", TestJob.Everything).IsAccepted);

        // What is null is "leave it", not "clear it", which is the difference between a host setting one
        // attribute and a host wiping a job's material by naming one.
        Assert.True(manager.Describe("CJ-1", new ControlJobProperties()).IsAccepted);
        TestJob.AssertEverything(Job(manager));

        // And an empty list is said, and means none.
        Assert.True(manager.Describe("CJ-1", new ControlJobProperties { PauseEventIds = [], MaterialOutput = [] }).IsAccepted);
        Assert.Empty(Job(manager).PauseEventIds);
        Assert.Empty(Job(manager).MaterialOutput);
        Assert.Equal(2, Job(manager).Carriers.Count);
    }

    [Fact]
    public void A_job_that_has_been_selected_cannot_be_changed()
    {
        var manager = Queued();

        Assert.True(manager.Select("CJ-1").IsAccepted);

        var refusal = manager.Describe("CJ-1", new ControlJobProperties { Carriers = ["CAR-009"] });

        // Changing the material under a job whose carriers are being brought in is the kind of
        // edit that loses wafers.
        Assert.False(refusal.IsAccepted);
        Assert.Contains(nameof(ControlJobState.Selected), refusal.Reason, StringComparison.Ordinal);
        Assert.Equal("CAR-001", Assert.Single(Job(manager).Carriers));
    }

    [Fact]
    public void The_carriers_a_job_was_given_are_copied_rather_than_held()
    {
        var manager = new ControlJobManager();
        List<string> carriers = ["CAR-001"];

        Assert.True(manager.Create("CJ-1", carriers).IsAccepted);

        carriers.Add("CAR-002");

        // A job whose carrier list was the caller's list would change under the machine whenever
        // the application touched its own collection.
        Assert.Equal("CAR-001", Assert.Single(Job(manager).Carriers));

        Assert.True(manager.Describe("CJ-1", new ControlJobProperties { Carriers = carriers }).IsAccepted);
        carriers.Clear();

        Assert.Equal(2, Job(manager).Carriers.Count);
    }

    // ------------------------------------------------------------------ commands

    [Fact]
    public void Every_command_reaches_the_transition_it_names()
    {
        var manager = Queued(startMethod: ControlJobStartMethod.HostInitiated);

        Assert.True(manager.Select("CJ-1").IsAccepted);
        Assert.True(manager.Command("CJ-1", ControlJobCommand.Deselect).IsAccepted);
        Assert.Equal(ControlJobState.Queued, Job(manager).State);

        Assert.True(manager.Select("CJ-1").IsAccepted);
        Assert.True(manager.MaterialReady("CJ-1").IsAccepted);

        Assert.True(manager.Command("CJ-1", ControlJobCommand.Start).IsAccepted);
        Assert.Equal(ControlJobState.Executing, Job(manager).State);

        Assert.True(manager.Command("CJ-1", ControlJobCommand.Pause).IsAccepted);
        Assert.Equal(ControlJobState.Paused, Job(manager).State);

        Assert.True(manager.Command("CJ-1", ControlJobCommand.Resume).IsAccepted);
        Assert.Equal(ControlJobState.Executing, Job(manager).State);

        Assert.True(manager.Command("CJ-1", ControlJobCommand.Stop).IsAccepted);
        Assert.Equal(ControlJobCompletion.Stopped, Job(manager).Completion);
    }

    [Fact]
    public void A_command_nobody_defined_is_refused_rather_than_thrown()
    {
        var manager = Executing();

        var refusal = manager.Command("CJ-1", (ControlJobCommand)9);

        // A number off the wire, so what it names is a host's to get wrong.
        Assert.Equal(ServiceErrorCodes.InvalidCommand, refusal.Error!.Code);
        Assert.Contains("9", refusal.Reason, StringComparison.Ordinal);
        Assert.Equal(ControlJobState.Executing, Job(manager).State);
    }

    // -------------------------------------------------------------------- events

    [Fact]
    public void Every_move_is_announced_with_both_states()
    {
        var manager = Queued();
        List<ControlJobStateChangedEventArgs> seen = [];

        manager.JobStateChanged += (_, args) => seen.Add(args);

        Assert.True(manager.Select("CJ-1").IsAccepted);
        Assert.True(manager.MaterialReady("CJ-1").IsAccepted);
        Assert.True(manager.Pause("CJ-1").IsAccepted);
        Assert.True(manager.Command("CJ-1", ControlJobCommand.Abort).IsAccepted);

        Assert.Equal(4, seen.Count);

        Assert.Equal(
            [
                (ControlJobState.Queued, ControlJobState.Selected),
                (ControlJobState.Selected, ControlJobState.Executing),
                (ControlJobState.Executing, ControlJobState.Paused),
                (ControlJobState.Paused, ControlJobState.Completed),
            ],
            seen.Select(args => (args.Previous, args.Current)));

        // The completion rides along on the one transition that is an ending, and on no other:
        // that is what lets a handler publish E94's job-completed event without a second lookup.
        Assert.All(seen.Take(3), args => Assert.Null(args.Completion));
        Assert.Equal(ControlJobCompletion.Aborted, seen[3].Completion);
        Assert.All(seen, args => Assert.Equal("CJ-1", args.Job.ControlJobId));
    }

    [Fact]
    public void A_handler_sees_the_state_the_event_announces()
    {
        var manager = Queued();
        ControlJobState? asRead = null;
        ControlJobCompletion? completionAsRead = null;

        Assert.True(manager.Select("CJ-1").IsAccepted);

        manager.JobStateChanged += (_, args) =>
        {
            if (args.Current is ControlJobState.Completed)
            {
                asRead = args.Job.State;
                completionAsRead = args.Job.Completion;
            }
        };

        Assert.True(manager.Command("CJ-1", ControlJobCommand.Stop).IsAccepted);

        // Raised after the move, not before: a handler that read the job and saw Selected would
        // publish a report saying the job is selected at the moment it ended.
        Assert.Equal(ControlJobState.Completed, asRead);
        Assert.Equal(ControlJobCompletion.Stopped, completionAsRead);
    }

    [Fact]
    public void A_refused_command_announces_nothing()
    {
        var manager = Queued();
        var moves = 0;

        manager.JobStateChanged += (_, _) => moves++;

        Assert.False(manager.Start("CJ-1").IsAccepted);
        Assert.False(manager.Pause("CJ-1").IsAccepted);
        Assert.False(manager.Command("CJ-1", ControlJobCommand.Resume).IsAccepted);
        Assert.False(manager.Delete("CJ-404").IsAccepted);
        Assert.False(manager.Create("CJ-1").IsAccepted);
        Assert.False(manager.Command("CJ-1", (ControlJobCommand)9).IsAccepted);

        Assert.Equal(0, moves);
    }

    [Fact]
    public void Describing_a_job_announces_nothing_because_it_is_not_a_move()
    {
        var manager = Queued();
        var moves = 0;

        manager.JobStateChanged += (_, _) => moves++;

        Assert.True(manager.Describe("CJ-1", TestJob.Everything).IsAccepted);

        Assert.Equal(0, moves);
    }

    /// <summary>How each of E94's thirteen is brought about, and what it says.</summary>
    public static TheoryData<int, string, ControlJobState?, ControlJobState?, ControlJobCompletion?> TheThirteen() => new()
    {
        { 1, "", null, ControlJobState.Queued, null },
        { 2, "cancel", ControlJobState.Queued, null, ControlJobCompletion.Cancelled },
        { 2, "stop", ControlJobState.Queued, null, ControlJobCompletion.Stopped },
        { 2, "abort", ControlJobState.Queued, null, ControlJobCompletion.Aborted },
        { 2, "delete", ControlJobState.Queued, null, ControlJobCompletion.Cancelled },
        { 3, "select", ControlJobState.Queued, ControlJobState.Selected, null },
        { 4, "select deselect", ControlJobState.Selected, ControlJobState.Queued, null },
        { 5, "select ready", ControlJobState.Selected, ControlJobState.Executing, null },
        { 6, "manual select ready", ControlJobState.Selected, ControlJobState.WaitingForStart, null },
        { 7, "manual select ready start", ControlJobState.WaitingForStart, ControlJobState.Executing, null },
        { 8, "select ready pause", ControlJobState.Executing, ControlJobState.Paused, null },
        { 9, "select ready pause resume", ControlJobState.Paused, ControlJobState.Executing, null },
        { 10, "select ready done", ControlJobState.Executing, ControlJobState.Completed, ControlJobCompletion.Completed },
        { 11, "select stop", ControlJobState.Selected, ControlJobState.Completed, ControlJobCompletion.Stopped },
        { 11, "manual select ready stop", ControlJobState.WaitingForStart, ControlJobState.Completed, ControlJobCompletion.Stopped },
        { 11, "select ready stop", ControlJobState.Executing, ControlJobState.Completed, ControlJobCompletion.Stopped },
        { 11, "select ready pause stop", ControlJobState.Paused, ControlJobState.Completed, ControlJobCompletion.Stopped },
        { 12, "select abort", ControlJobState.Selected, ControlJobState.Completed, ControlJobCompletion.Aborted },
        { 12, "manual select ready abort", ControlJobState.WaitingForStart, ControlJobState.Completed, ControlJobCompletion.Aborted },
        { 12, "select ready abort", ControlJobState.Executing, ControlJobState.Completed, ControlJobCompletion.Aborted },
        { 12, "select ready pause abort", ControlJobState.Paused, ControlJobState.Completed, ControlJobCompletion.Aborted },
        { 13, "select ready done delete", ControlJobState.Completed, null, ControlJobCompletion.Completed },
        { 13, "select stop delete", ControlJobState.Completed, null, ControlJobCompletion.Stopped },
    };

    [Theory]
    [MemberData(nameof(TheThirteen))]
    public void Every_transition_is_announced_by_its_number(
        int number,
        string steps,
        ControlJobState? previous,
        ControlJobState? current,
        ControlJobCompletion? completion)
    {
        var manager = new ControlJobManager();
        List<ControlJobStateChangedEventArgs> seen = [];
        string[] each = steps.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var isManual = each is ["manual", ..];

        manager.JobStateChanged += (_, change) => seen.Add(change);
        Assert.True(manager
            .Create("CJ-1", null, isManual ? ControlJobStartMethod.HostInitiated : ControlJobStartMethod.Automatic)
            .IsAccepted);

        foreach (var step in isManual ? each[1..] : each)
        {
            var result = step switch
            {
                "select" => manager.Select("CJ-1"),
                "deselect" => manager.Deselect("CJ-1"),
                "ready" => manager.MaterialReady("CJ-1"),
                "start" => manager.Start("CJ-1"),
                "pause" => manager.Pause("CJ-1"),
                "resume" => manager.Resume("CJ-1"),
                "done" => manager.MaterialFinished("CJ-1"),
                "cancel" => manager.Command("CJ-1", ControlJobCommand.Cancel),
                "stop" => manager.Command("CJ-1", ControlJobCommand.Stop),
                "abort" => manager.Command("CJ-1", ControlJobCommand.Abort),
                "delete" => manager.Delete("CJ-1"),
                _ => throw new InvalidOperationException(step),
            };

            Assert.True(result.IsAccepted, result.Reason);
        }

        // One event for the creation and one for each step.
        Assert.Equal(each.Length + (isManual ? 0 : 1), seen.Count);

        var last = seen[^1];

        Assert.Equal((number, previous, current, completion), ((int)last.Transition, last.Previous, last.Current, last.Completion));
        Assert.Equal(last.Job.Completion, last.Completion);
        Assert.Equal(last.Current is null, manager.Find("CJ-1") is null);
        Assert.True(last.Current is null || last.Current == last.Job.State);
        Assert.Equal(last.Current is ControlJobState.Queued, manager.Queue.Contains("CJ-1"));

        // How it ended comes with the ending and with the job being gone, and with nothing before that.
        Assert.All(
            seen,
            change => Assert.Equal(change.Current is null or ControlJobState.Completed, change.Completion is not null));
    }

    [Fact]
    public void The_thirteen_are_all_there_is()
    {
        Assert.Equal(Enumerable.Range(1, 13), Enum.GetValues<ControlJobTransition>().Select(static value => (int)value));
        Assert.Equal(Enumerable.Range(1, 13), TheThirteen().Select(static row => row.Data.Item1).Distinct());
    }

    // -------------------------------------------------- what the queue takes and gives

    [Fact]
    public void Only_the_head_of_the_queue_can_be_selected()
    {
        var manager = Queued();

        Assert.True(manager.Create("CJ-2").IsAccepted);

        var refusal = manager.Select("CJ-2");

        Assert.Equal(ServiceErrorCodes.CommandNotValidForState, refusal.Error!.Code);
        Assert.Equal("control job 'CJ-2' is not at the head of the queue; 'CJ-1' is.", refusal.Reason);
        Assert.Equal(["CJ-1", "CJ-2"], manager.Queue);
        Assert.Null(manager.Current);

        Assert.True(manager.MoveToHead("CJ-2").IsAccepted);
        Assert.True(manager.Select("CJ-2").IsAccepted);
        Assert.Equal(["CJ-1"], manager.Queue);
    }

    [Fact]
    public void The_machine_selects_whichever_is_next()
    {
        var manager = new ControlJobManager();

        Assert.Equal(ServiceErrorCodes.CommandNotValidForState, manager.SelectNext().Error!.Code);
        Assert.Contains("no control job in the queue", manager.SelectNext().Reason, StringComparison.Ordinal);

        Assert.True(manager.Create("CJ-1").IsAccepted);
        Assert.True(manager.Create("CJ-2").IsAccepted);
        Assert.True(manager.SelectNext().IsAccepted);
        Assert.Equal("CJ-1", manager.Current!.ControlJobId);

        // One at a time, as for a job that was named.
        Assert.Equal(ServiceErrorCodes.Busy, manager.SelectNext().Error!.Code);
        Assert.Equal(["CJ-2"], manager.Queue);
    }

    [Fact]
    public void A_job_put_at_the_head_is_announced_and_is_no_transition()
    {
        var manager = Queued();
        List<string> moved = [];
        var transitions = 0;

        Assert.True(manager.Create("CJ-2").IsAccepted);
        manager.JobStateChanged += (_, _) => transitions++;
        manager.MovedToHead += (_, args) => moved.Add($"{args.Job.ControlJobId} of {string.Join(",", manager.Queue)}");

        Assert.True(manager.Command("CJ-2", ControlJobCommand.HeadOfQueue).IsAccepted);
        Assert.Equal(["CJ-2 of CJ-2,CJ-1"], moved);

        // Each time it is done, and not when it is refused.
        Assert.True(manager.MoveToHead("CJ-2").IsAccepted);
        Assert.False(manager.MoveToHead("CJ-404").IsAccepted);
        Assert.True(manager.SelectNext().IsAccepted);
        Assert.False(manager.MoveToHead("CJ-2").IsAccepted);
        Assert.Equal(2, moved.Count);
        Assert.Equal(1, transitions);
    }

    [Fact]
    public void A_full_queue_takes_no_more_and_a_selected_job_leaves_room()
    {
        var manager = new ControlJobManager();

        Assert.Equal(ushort.MaxValue, manager.AvailableQueueSpace);

        manager.QueueSpace = 2;
        Assert.Equal(2, manager.AvailableQueueSpace);
        Assert.True(manager.Create("CJ-1").IsAccepted);
        Assert.True(manager.Create("CJ-2").IsAccepted);
        Assert.Equal(0, manager.AvailableQueueSpace);

        var refusal = manager.Create("CJ-3");

        Assert.Equal(ServiceErrorCodes.Busy, refusal.Error!.Code);
        Assert.Equal("the queue holds 2 of 2 control jobs.", refusal.Reason);
        Assert.Null(manager.Find("CJ-3"));

        // A name that is taken is wrong whether there is room or not.
        Assert.Equal(ServiceErrorCodes.ObjectIdentifierInUse, manager.Create("CJ-2").Error!.Code);

        Assert.True(manager.SelectNext().IsAccepted);
        Assert.Equal(1, manager.AvailableQueueSpace);
        Assert.True(manager.Create("CJ-3").IsAccepted);

        // A machine that is given less room than it has jobs has none, and not a number below nought.
        manager.QueueSpace = 1;
        Assert.Equal(0, manager.AvailableQueueSpace);
        Assert.Equal(["CJ-2", "CJ-3"], manager.Queue);

        // And a restart does not turn away what a host had already queued.
        var restarted = new ControlJobManager { QueueSpace = 1 };

        Assert.True(restarted.Restore(manager.Capture()).IsAccepted);
        Assert.Equal(["CJ-2", "CJ-3"], restarted.Queue);
    }

    // ----------------------------------------------------------------- the lock

    [Fact]
    public void Two_threads_racing_to_select_produce_one_selected_job()
    {
        var manager = new ControlJobManager();
        const int Jobs = 32;

        for (var index = 0; index < Jobs; index++)
        {
            Assert.True(manager.Create($"CJ-{index}").IsAccepted);
        }

        var accepted = 0;

        Parallel.For(0, Jobs, _ =>
        {
            if (manager.SelectNext().IsAccepted)
            {
                Interlocked.Increment(ref accepted);
            }
        });

        // One lock around every transition, and this is what it buys: "a machine runs one control
        // job at a time" is a rule, not a hope, even when a host and the machine's own scheduler
        // ask at the same moment.
        Assert.Equal(1, accepted);
        Assert.NotNull(manager.Current);
        Assert.Equal(Jobs - 1, manager.Queue.Count);
        Assert.Equal(Jobs, manager.Jobs.Count);
    }

    [Fact]
    public void The_collections_a_caller_gets_are_snapshots()
    {
        var manager = Queued();

        var jobs = manager.Jobs;
        var queue = manager.Queue;

        Assert.True(manager.Create("CJ-2").IsAccepted);

        // Copies, so an application iterating them while the machine moves on does not get an
        // exception out of a foreach it never wrote a lock for.
        Assert.Single(jobs);
        Assert.Single(queue);
        Assert.Equal(2, manager.Jobs.Count);
        Assert.Equal(2, manager.Queue.Count);
    }
}
