// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.ControlJobs.UnitTests;

/// <summary>How many control jobs a machine runs, and how many it brings material for meanwhile.</summary>
public class ControlJobCapacityTests
{
    private static (ControlJobManager Manager, List<string> Seen) Queued(int count, params string[] startedByHost)
    {
        var manager = new ControlJobManager();

        foreach (var number in Enumerable.Range(1, count))
        {
            var name = $"CJ-{number}";

            Assert.True(manager.Create(
                name,
                carriers: null,
                startedByHost.Contains(name) ? ControlJobStartMethod.HostInitiated : ControlJobStartMethod.Automatic).IsAccepted);
        }

        List<string> seen = [];

        manager.JobStateChanged += (_, args) => seen.Add($"{args.Job.ControlJobId} {(int)args.Transition}");

        return (manager, seen);
    }

    private static void Bring(ControlJobManager manager, params string[] names)
    {
        foreach (var name in names)
        {
            Assert.True(manager.Select(name).IsAccepted);
            Assert.True(manager.MaterialReady(name).IsAccepted);
        }
    }

    private static string[] Current(ControlJobManager manager)
        => [.. manager.CurrentJobs.Select(static job => $"{job.ControlJobId} {job.State}")];

    [Fact]
    public void The_next_job_is_selected_while_one_runs_and_starts_when_that_one_is_over()
    {
        var (manager, seen) = Queued(3);

        Bring(manager, "CJ-1");
        Assert.True(manager.SelectNext().IsAccepted);

        // One runs and one is selected. That is all this machine has room for.
        Assert.Equal(["CJ-1 Executing", "CJ-2 Selected"], Current(manager));
        Assert.Equal("CJ-1", manager.Current!.ControlJobId);

        var refusal = manager.SelectNext();

        Assert.Equal(ServiceErrorCodes.Busy, refusal.Error!.Code);
        Assert.Equal("control job 'CJ-2' is already Selected.", refusal.Reason);

        var next = manager.Find("CJ-2")!;

        Assert.False(next.IsMaterialReady);
        Assert.True(manager.MaterialReady("CJ-2").IsAccepted);
        Assert.True(manager.MaterialReady("CJ-2").IsAccepted);
        Assert.Equal((ControlJobState.Selected, true), (next.State, next.IsMaterialReady));

        Assert.True(manager.MaterialFinished("CJ-1").IsAccepted);
        Assert.Equal(["CJ-1 3", "CJ-1 5", "CJ-2 3", "CJ-1 10", "CJ-2 5"], seen);
        Assert.Equal(["CJ-2 Executing"], Current(manager));
        Assert.False(manager.Find("CJ-1")!.IsMaterialReady);
        Assert.True(manager.SelectNext().IsAccepted);
    }

    [Fact]
    public void One_whose_material_is_not_there_goes_on_waiting_for_it()
    {
        var (manager, seen) = Queued(2);

        Bring(manager, "CJ-1");
        Assert.True(manager.Select("CJ-2").IsAccepted);
        Assert.True(manager.MaterialFinished("CJ-1").IsAccepted);
        Assert.Equal(["CJ-2 Selected"], Current(manager));
        Assert.Equal("CJ-1 10", seen[^1]);
    }

    [Theory]
    [InlineData(ControlJobState.WaitingForStart)]
    [InlineData(ControlJobState.Paused)]
    public void One_that_waits_for_its_start_or_is_paused_takes_the_room_too(ControlJobState state)
    {
        var (manager, seen) = Queued(2, "CJ-2", state is ControlJobState.WaitingForStart ? "CJ-1" : "CJ-2");

        Bring(manager, "CJ-1");

        if (state is ControlJobState.Paused)
        {
            Assert.True(manager.Pause("CJ-1").IsAccepted);
        }

        Bring(manager, "CJ-2");
        Assert.Equal([$"CJ-1 {state}", "CJ-2 Selected"], Current(manager));

        // It is not the one a host may start, until there is room for it. Then the host has to.
        Assert.False(manager.Start("CJ-2").IsAccepted);
        Assert.True(manager.Command("CJ-1", ControlJobCommand.Abort).IsAccepted);
        Assert.Equal(["CJ-1 12", "CJ-2 6"], seen[^2..]);
        Assert.True(manager.Start("CJ-2").IsAccepted);
    }

    [Fact]
    public void One_that_goes_back_to_the_queue_has_its_material_to_come_again()
    {
        var (manager, _) = Queued(2);

        Bring(manager, "CJ-1", "CJ-2");
        Assert.True(manager.Deselect("CJ-2").IsAccepted);
        Assert.False(manager.Find("CJ-2")!.IsMaterialReady);
        Assert.True(manager.Select("CJ-2").IsAccepted);
        Assert.True(manager.MaterialFinished("CJ-1").IsAccepted);
        Assert.Equal(["CJ-2 Selected"], Current(manager));
    }

    [Fact]
    public void One_that_is_being_ended_does_not_start()
    {
        var manager = new ControlJobManager { EndsWithItsProcessJobs = true };

        Assert.True(manager.Create("CJ-1").IsAccepted);
        Assert.True(manager.Create("CJ-2", new ControlJobProperties { Processing = [new ControlJobProcessing("PJ-1")] }).IsAccepted);
        Bring(manager, "CJ-1", "CJ-2");
        Assert.True(manager.Command("CJ-2", ControlJobCommand.Stop).IsAccepted);
        Assert.True(manager.MaterialFinished("CJ-1").IsAccepted);
        Assert.Equal(["CJ-2 Selected"], Current(manager));
        Assert.True(manager.ProcessJobsFinished("CJ-2").IsAccepted);
        Assert.Empty(manager.CurrentJobs);
        Assert.Null(manager.Current);
    }

    [Fact]
    public void A_machine_with_room_for_two_runs_two()
    {
        var (manager, seen) = Queued(5);

        manager.ConcurrentJobs = 2;
        Assert.Equal(2, manager.ConcurrentJobs);

        // Selected in one order and ready in the other: what is ready does not wait for what is not.
        Assert.True(manager.Select("CJ-1").IsAccepted);
        Assert.True(manager.Select("CJ-2").IsAccepted);
        Assert.False(manager.Select("CJ-3").IsAccepted);
        Assert.True(manager.MaterialReady("CJ-2").IsAccepted);
        Assert.Equal(["CJ-2 Executing", "CJ-1 Selected"], Current(manager));
        Assert.Equal("CJ-2", manager.Current!.ControlJobId);
        Assert.True(manager.MaterialReady("CJ-1").IsAccepted);
        Assert.Equal(["CJ-1 Executing", "CJ-2 Executing"], Current(manager));

        Bring(manager, "CJ-3", "CJ-4");
        Assert.False(manager.Select("CJ-5").IsAccepted);
        seen.Clear();
        Assert.True(manager.Command("CJ-2", ControlJobCommand.Stop).IsAccepted);
        Assert.Equal(["CJ-2 11", "CJ-3 5"], seen);
        Assert.Equal(["CJ-1 Executing", "CJ-3 Executing", "CJ-4 Selected"], Current(manager));
    }

    [Fact]
    public void More_room_starts_what_waits_for_it_and_less_ends_nothing()
    {
        var (manager, seen) = Queued(3);

        Bring(manager, "CJ-1", "CJ-2");
        seen.Clear();
        manager.ConcurrentJobs = 2;
        Assert.Equal(["CJ-2 5"], seen);

        Bring(manager, "CJ-3");
        manager.ConcurrentJobs = 1;
        Assert.Equal(["CJ-1 Executing", "CJ-2 Executing", "CJ-3 Selected"], Current(manager));
        Assert.True(manager.MaterialFinished("CJ-1").IsAccepted);
        Assert.Equal(["CJ-2 Executing", "CJ-3 Selected"], Current(manager));
        Assert.True(manager.MaterialFinished("CJ-2").IsAccepted);
        Assert.Equal(["CJ-3 Executing"], Current(manager));

        Assert.Throws<ArgumentOutOfRangeException>(() => manager.ConcurrentJobs = 0);
        Assert.Equal(1, manager.ConcurrentJobs);
    }
}
