// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.ControlJobs.UnitTests;

/// <summary>Jobs that a host has told to pause at a collection event.</summary>
public class ControlJobPauseEventTests
{
    private static ControlJobProperties At(params uint[] eventIds) => new()
    {
        Processing = [new ControlJobProcessing("PJ-1")],
        PauseEventIds = eventIds,
    };

    private static void Run(ControlJobManager manager, string controlJobId, params uint[] eventIds)
    {
        Assert.True(manager.Create(controlJobId, At(eventIds)).IsAccepted);
        Assert.True(manager.Select(controlJobId).IsAccepted);
        Assert.True(manager.MaterialReady(controlJobId).IsAccepted);
    }

    [Fact]
    public void A_running_job_pauses_at_the_event_it_names()
    {
        var manager = new ControlJobManager { ConcurrentJobs = 3 };
        List<ControlJobTransition> seen = [];

        Run(manager, "CJ-1", 10, 20);
        Run(manager, "CJ-2", 20);
        Run(manager, "CJ-3");
        manager.JobStateChanged += (_, args) => seen.Add(args.Transition);

        Assert.Empty(manager.PauseOnEvent(30));
        Assert.Equal(["CJ-1"], manager.PauseOnEvent(10));
        Assert.Equal(ControlJobState.Paused, manager.Find("CJ-1")!.State);

        // One that is paused already is not paused by it.
        Assert.Equal(["CJ-2"], manager.PauseOnEvent(20));
        Assert.Equal(ControlJobState.Executing, manager.Find("CJ-3")!.State);
        Assert.Equal([ControlJobTransition.ExecutingToPaused, ControlJobTransition.ExecutingToPaused], seen);

        // It goes on when it is told to, and pauses again at the next, whichever of its own that is.
        Assert.True(manager.Resume("CJ-1").IsAccepted);
        Assert.Equal(["CJ-1"], manager.PauseOnEvent(20));
    }

    [Fact]
    public void Every_job_that_names_it_pauses()
    {
        var manager = new ControlJobManager { ConcurrentJobs = 2 };

        Run(manager, "CJ-1", 10);
        Run(manager, "CJ-2", 10);
        Assert.Equal(["CJ-1", "CJ-2"], manager.PauseOnEvent(10).Order());
    }

    [Fact]
    public void A_job_that_does_not_run_has_nothing_to_pause()
    {
        var manager = new ControlJobManager { EndsWithItsProcessJobs = true };

        Assert.True(manager.Create("CJ-1", At(10)).IsAccepted);
        Assert.Empty(manager.PauseOnEvent(10));
        Assert.True(manager.Select("CJ-1").IsAccepted);
        Assert.Empty(manager.PauseOnEvent(10));
        Assert.Equal(ControlJobState.Selected, manager.Find("CJ-1")!.State);
        Assert.True(manager.MaterialReady("CJ-1").IsAccepted);

        // One that is being ended is not held up on the way.
        Assert.True(manager.Command("CJ-1", ControlJobCommand.Stop).IsAccepted);
        Assert.Empty(manager.PauseOnEvent(10));
        Assert.Equal(ControlJobState.Executing, manager.Find("CJ-1")!.State);
    }

    [Fact]
    public void An_event_the_machine_does_not_have_is_refused_and_so_is_one_named_twice()
    {
        var manager = new ControlJobManager();

        // One that does not say which it has takes any.
        Assert.True(manager.Create("CJ-0", At(99)).IsAccepted);
        Assert.Equal(ServiceErrorCodes.VerificationError, manager.Create("CJ-1", At(10, 10)).Error!.Code);

        manager.KnowsEvent = static eventId => eventId is 10 or 20;
        Assert.Equal(ServiceErrorCodes.VerificationError, manager.Create("CJ-1", At(10, 99)).Error!.Code);
        Assert.True(manager.Create("CJ-1", At(10, 20)).IsAccepted);
        Assert.Equal(ServiceErrorCodes.VerificationError, manager.Describe("CJ-1", At(99)).Error!.Code);
        Assert.Equal<uint[]>([10, 20], [.. manager.Find("CJ-1")!.PauseEventIds]);
        Assert.True(manager.Describe("CJ-1", At()).IsAccepted);
    }
}
