// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.ProcessJobs.UnitTests;

/// <summary>Jobs that a host has told to pause at a collection event.</summary>
public class ProcessJobPauseEventTests
{
    private static ProcessJobDefinition Job(string processJobId, params uint[] eventIds) => new()
    {
        ProcessJobId = processJobId,
        RecipeId = "ETCH",
        Material = ProcessJobMaterial.Substrates("W01"),
        PauseEventIds = eventIds,
    };

    private static ProcessJobManager With(params ProcessJobDefinition[] jobs)
    {
        var manager = new ProcessJobManager();

        foreach (var job in jobs)
        {
            Assert.True(manager.Create(job).IsAccepted);
        }

        return manager;
    }

    [Fact]
    public void An_executing_job_pauses_at_the_event_it_names()
    {
        var manager = With(Job("PJ-1", 10, 20), Job("PJ-2", 20), Job("PJ-3"), Job("PJ-4", 20));

        Assert.True(manager.BeginSetup("PJ-1").IsAccepted);
        Assert.True(manager.SetupComplete("PJ-1").IsAccepted);
        Assert.True(manager.BeginSetup("PJ-2").IsAccepted);
        Assert.True(manager.BeginSetup("PJ-3").IsAccepted);

        Assert.Empty(manager.PauseOnEvent(30));
        Assert.Equal(["PJ-1"], manager.PauseOnEvent(10));
        Assert.Equal(ProcessJobState.Pausing, manager.Find("PJ-1")!.State);

        // One that is on its way already is left, and one in the queue has nothing to pause.
        Assert.Equal(["PJ-2"], manager.PauseOnEvent(20));
        Assert.Equal(ProcessJobState.SettingUp, manager.Find("PJ-3")!.State);
        Assert.Equal(ProcessJobState.Queued, manager.Find("PJ-4")!.State);

        // It goes on from where it was, and pauses again the next time.
        Assert.True(manager.PauseComplete("PJ-1").IsAccepted);
        Assert.True(manager.Resume("PJ-1").IsAccepted);
        Assert.Equal(ProcessJobState.Processing, manager.Find("PJ-1")!.State);
        Assert.Equal(["PJ-1"], manager.PauseOnEvent(20));
    }

    [Fact]
    public void Every_job_that_names_it_pauses()
    {
        var manager = With(Job("PJ-1", 10), Job("PJ-2", 10));

        Assert.True(manager.BeginSetup("PJ-1").IsAccepted);
        Assert.True(manager.BeginSetup("PJ-2").IsAccepted);
        Assert.Equal(["PJ-1", "PJ-2"], manager.PauseOnEvent(10).Order());
    }

    [Fact]
    public void The_events_are_the_ones_it_has_now()
    {
        var manager = With(Job("PJ-1", 10));

        Assert.True(manager.BeginSetup("PJ-1").IsAccepted);
        Assert.True(manager.SetPauseEvents("PJ-1", [20]).IsAccepted);
        Assert.Empty(manager.PauseOnEvent(10));
        Assert.Equal(["PJ-1"], manager.PauseOnEvent(20));
    }

    [Fact]
    public void An_event_the_machine_does_not_have_is_refused()
    {
        var manager = With(Job("PJ-0", 99));

        manager.KnowsEvent = static eventId => eventId is 10;
        Assert.Equal(ServiceErrorCodes.ParametersImproperlySpecified, manager.Create(Job("PJ-1", 10, 99)).Errors[0].Code);
        Assert.Null(manager.Find("PJ-1"));
        Assert.True(manager.Create(Job("PJ-1", 10)).IsAccepted);
        Assert.Equal(ServiceErrorCodes.ParametersImproperlySpecified, manager.SetPauseEvents("PJ-1", [99]).Errors[0].Code);
        Assert.Equal<uint[]>([10], [.. manager.Find("PJ-1")!.PauseEventIds]);
        Assert.True(manager.SetPauseEvents("PJ-1", []).IsAccepted);
    }
}
