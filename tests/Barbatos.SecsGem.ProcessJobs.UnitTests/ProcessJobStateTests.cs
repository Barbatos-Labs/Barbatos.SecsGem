// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text.Json;

namespace Barbatos.SecsGem.ProcessJobs.UnitTests;

/// <summary>
/// Jobs that outlive the process.
/// </summary>
/// <remarks>
/// A job's definition is a host instruction and comes back whole, and so do the order of the queue and
/// the order material is worked through in. A job that was in flight ends, with the reason saying
/// whether any material went through. And a snapshot does not raise the job space, because the limit is
/// the machine's statement about itself.
/// </remarks>
public class ProcessJobStateTests
{
    private const string First = "PJ-1";
    private const string Second = "PJ-2";
    private const string Third = "PJ-3";

    private static ProcessJobManager WithThreeQueuedJobs(ushort? space = null)
    {
        var manager = new ProcessJobManager { JobSpace = space };

        Assert.True(manager.Create(First, "RECIPE-7", ["W01", "W02"]).IsAccepted);
        Assert.True(manager.Create(Second, "RECIPE-8", ["W03"]).IsAccepted);
        Assert.True(manager.Create(Third, "RECIPE-9", ["W04"]).IsAccepted);

        return manager;
    }

    [Fact]
    public void A_jobs_definition_and_the_queue_order_come_back()
    {
        var manager = WithThreeQueuedJobs();

        var restarted = new ProcessJobManager();
        var report = restarted.Restore(manager.Capture());

        Assert.True(report.IsAccepted);
        Assert.Equal(3, report.Count);
        Assert.Equal((string[])[First, Second, Third], restarted.Queue);

        var job = restarted.Find(First)!;

        Assert.Equal(ProcessJobState.Queued, job.State);
        Assert.Equal("RECIPE-7", job.RecipeId);
        Assert.Equal((string[])["W01", "W02"], job.Material.MaterialIds);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Everything_a_host_said_comes_back_and_through_a_file_too(bool throughJson)
    {
        var manager = new ProcessJobManager();
        using var pressure = SecsItem.F4(1013.5f);

        Assert.True(manager.SetMaterialOrder(ProcessJobMaterialOrder.ListedSequence));
        Assert.Equal("PRJOB-1", manager.Create(null, "RECIPE-1").ProcessJobId);
        Assert.True(manager.Dequeue("PRJOB-1").IsAccepted);
        Assert.True(manager.Create(new ProcessJobDefinition
        {
            ProcessJobId = First,
            RecipeId = "RECIPE-7",
            Material = ProcessJobMaterial.InCarriers(new ProcessJobCarrier("CAR-1", [1, 2]), new ProcessJobCarrier("CAR-2")),
            RecipeMethod = ProcessJobRecipeMethod.WithVariableTuning,
            Parameters = [new("PRESSURE", pressure)],
            StartsAutomatically = false,
            PauseEventIds = [7_001, 0],
        }).IsAccepted);

        var snapshot = manager.Capture();

        if (throughJson)
        {
            snapshot = JsonSerializer.Deserialize<ProcessJobManagerSnapshot>(JsonSerializer.Serialize(snapshot))!;
        }

        var restarted = new ProcessJobManager();

        Assert.True(restarted.Restore(snapshot).IsAccepted);

        var job = restarted.Find(First)!;
        using var value = Assert.Single(job.Parameters).CreateValue();

        Assert.Equal("Carriers CAR-1[1,2], CAR-2", job.Material.ToString());
        Assert.Equal(ProcessJobRecipeMethod.WithVariableTuning, job.RecipeMethod);
        Assert.False(job.StartsAutomatically);
        Assert.Equal([7_001u, 0u], job.PauseEventIds);
        Assert.Equal(SecsFormat.F4, value.Format);
        Assert.Equal(1013.5f, value.FirstValueOrDefault<float>());
        Assert.Equal(ProcessJobMaterialOrder.ListedSequence, restarted.MaterialOrder);

        // The machine has called a job PRJOB-1 before, and a host may still have that in its records.
        Assert.Equal("PRJOB-2", restarted.Create(null, "RECIPE-1").ProcessJobId);
    }

    [Fact]
    public void A_job_that_cannot_be_read_back_whole_is_left_out_and_said()
    {
        var report = new ProcessJobManager().Restore(new ProcessJobManagerSnapshot
        {
            Jobs =
            [
                new() { ProcessJobId = First, RecipeId = "R", MaterialFormat = (ProcessJobMaterialFormat)15 },
                new() { ProcessJobId = Second, RecipeId = "R", Parameters = [new() { Name = "T", Value = new byte[] { 0x41 } }] },
                new() { ProcessJobId = Third, RecipeId = "R" },
            ],
        });

        Assert.Equal([Third], report.Restored);
        Assert.Equal([First, Second], report.Adjusted.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_job_that_was_only_being_set_up_was_aborted_too()
    {
        var manager = WithThreeQueuedJobs();

        Assert.True(manager.BeginSetup(First).IsAccepted);
        Assert.Equal(ProcessJobState.SettingUp, manager.Find(First)!.State);

        var restarted = new ProcessJobManager();
        var report = restarted.Restore(manager.Capture());
        var job = restarted.Find(First)!;

        // Cancelled is for a job the machine had not taken up, and such a job is gone.
        Assert.Equal(ProcessJobState.ProcessComplete, job.State);
        Assert.Equal(ProcessJobCompletion.Aborted, job.Completion);
        Assert.Contains("not processing anything", report.Adjusted[First], StringComparison.Ordinal);
    }

    [Fact]
    public void A_paused_job_is_written_down_with_where_it_was()
    {
        var manager = WithThreeQueuedJobs();

        Assert.True(manager.BeginSetup(First).IsAccepted);
        Assert.True(manager.Pause(First).IsAccepted);

        var snapshot = manager.Capture();

        Assert.Equal(ProcessJobState.SettingUp, snapshot.Jobs.Single(static job => job.ProcessJobId == First).PausedFrom);
        Assert.Null(snapshot.Jobs.Single(static job => job.ProcessJobId == Second).PausedFrom);

        // And does not come back to it, like any other job that was in progress.
        var restarted = new ProcessJobManager();

        Assert.Contains(nameof(ProcessJobState.Pausing), restarted.Restore(snapshot).Adjusted[First], StringComparison.Ordinal);
        Assert.Null(restarted.Find(First)!.PausedFrom);
        Assert.False(restarted.Resume(First).IsAccepted);
    }

    [Fact]
    public void A_cancelled_job_in_an_older_record_does_not_come_back()
    {
        var restarted = new ProcessJobManager();
        var report = restarted.Restore(new ProcessJobManagerSnapshot
        {
            Jobs =
            [
                new()
                {
                    ProcessJobId = First,
                    RecipeId = "R",
                    State = ProcessJobState.ProcessComplete,
                    Completion = ProcessJobCompletion.Cancelled,
                },
                new() { ProcessJobId = Second, RecipeId = "R" },
            ],
            Queue = [Second],
        });

        Assert.Equal([Second], report.Restored);
        Assert.Contains("cancelled job is gone", report.Adjusted[First], StringComparison.Ordinal);
        Assert.Null(restarted.Find(First));
    }

    [Fact]
    public void A_job_that_was_processing_was_aborted()
    {
        var manager = WithThreeQueuedJobs();

        Assert.True(manager.BeginSetup(First).IsAccepted);
        Assert.True(manager.SetupComplete(First).IsAccepted);
        Assert.Equal(ProcessJobState.Processing, manager.Find(First)!.State);

        var restarted = new ProcessJobManager();

        Assert.True(restarted.Restore(manager.Capture()).IsAccepted);

        var job = restarted.Find(First)!;

        Assert.Equal(ProcessJobState.ProcessComplete, job.State);
        Assert.Equal(ProcessJobCompletion.Aborted, job.Completion);
    }

    [Fact]
    public void A_job_that_had_already_finished_keeps_the_ending_it_recorded()
    {
        var manager = WithThreeQueuedJobs();

        Assert.True(manager.BeginSetup(First).IsAccepted);
        Assert.True(manager.SetupComplete(First).IsAccepted);
        Assert.True(manager.MaterialProcessed(First).IsAccepted);

        var expected = manager.Find(First)!.Completion;

        var restarted = new ProcessJobManager();
        var report = restarted.Restore(manager.Capture());

        Assert.Equal(ProcessJobState.ProcessComplete, restarted.Find(First)!.State);
        Assert.Equal(expected, restarted.Find(First)!.Completion);
        Assert.DoesNotContain(First, report.Adjusted.Keys, StringComparer.Ordinal);
    }

    /// <summary>
    /// A machine reconfigured downwards between runs, which is the one rule this package's restore
    /// has that E94's does not.
    /// </summary>
    [Fact]
    public void A_snapshot_does_not_raise_the_job_space()
    {
        var manager = WithThreeQueuedJobs();

        Assert.True(manager.Reorder([Third, Second, First]).IsAccepted);

        var restarted = new ProcessJobManager { JobSpace = 2 };
        var report = restarted.Restore(manager.Capture());

        Assert.True(report.IsAccepted);
        Assert.Equal(2, report.Count);

        // The queue order decides which two survive, so the jobs a host put first are the jobs
        // that are kept rather than whichever the dictionary happened to yield.
        Assert.Equal((string[])[Third, Second], restarted.Queue);
        Assert.Null(restarted.Find(First));
        Assert.Contains("job space", report.Adjusted[First], StringComparison.Ordinal);
    }

    [Fact]
    public void A_manager_that_already_has_jobs_refuses()
    {
        var manager = WithThreeQueuedJobs();
        var busy = new ProcessJobManager();

        Assert.True(busy.Create("PJ-9", "RECIPE-1", ["W09"]).IsAccepted);

        var report = busy.Restore(manager.Capture());

        Assert.False(report.IsAccepted);
        Assert.Contains("already has", report.Reason, StringComparison.Ordinal);
        Assert.Null(busy.Find(First));
    }

    [Fact]
    public void Restoring_raises_nothing()
    {
        var manager = WithThreeQueuedJobs();

        Assert.True(manager.BeginSetup(First).IsAccepted);
        Assert.True(manager.SetupComplete(First).IsAccepted);

        var restarted = new ProcessJobManager();
        var moves = 0;

        restarted.JobStateChanged += (_, _) => moves++;

        Assert.True(restarted.Restore(manager.Capture()).IsAccepted);

        // An application wires JobStateChanged to an S16F7, so a raised transition would tell a host
        // that the machine had just aborted a job it never started.
        Assert.Equal(0, moves);
    }

    [Fact]
    public void The_job_space_is_not_in_the_snapshot_at_all()
    {
        var manager = WithThreeQueuedJobs(space: 8);
        var restarted = new ProcessJobManager { JobSpace = 4 };

        Assert.True(restarted.Restore(manager.Capture()).IsAccepted);

        // How many jobs a machine can hold is its own configuration, not something a host set, so
        // a snapshot that carried it could put a restarted machine's limit back to whatever it was
        // two upgrades ago.
        Assert.Equal((ushort?)4, restarted.JobSpace);
    }

    [Fact]
    public void An_empty_manager_takes_a_snapshot_of_nothing()
    {
        var report = new ProcessJobManager().Restore(new ProcessJobManagerSnapshot());

        Assert.True(report.IsAccepted);
        Assert.Empty(report.Restored);
    }

    [Fact]
    public void A_snapshot_nobody_passed_is_rejected()
        => Assert.Throws<ArgumentNullException>(() => new ProcessJobManager().Restore(null!));
}
