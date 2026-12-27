// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Carriers;
using Barbatos.SecsGem.ControlJobs;
using Barbatos.SecsGem.MaterialFlow.UnitTests.TestSupport;
using Barbatos.SecsGem.ProcessJobs;

namespace Barbatos.SecsGem.MaterialFlow.UnitTests;

/// <summary>Two control jobs at once: whose process jobs and whose carriers are whose.</summary>
public class ConcurrentControlJobTests
{
    private const string One = "CJ-1";
    private const string Two = "CJ-2";

    private static readonly CarrierSlotState[] SlotMap = CarrierArrival.Slots(1, 1);

    private static void Begin(ControlJobManager jobs, params string[] names)
    {
        foreach (var name in names)
        {
            Assert.True(jobs.Select(name).IsAccepted);
            Assert.True(jobs.MaterialReady(name).IsAccepted);
        }
    }

    [Fact]
    public void Each_ends_with_its_own_process_jobs()
    {
        var processes = new ProcessJobManager();
        var jobs = new ControlJobManager { ConcurrentJobs = 2 };
        var bridge = new ControlJobProcessBridge(processes, jobs);

        bridge.Attach();

        foreach (var (name, processJobId) in ((string, string)[])[(One, "PJ-1"), (Two, "PJ-2")])
        {
            Assert.True(processes.Create(new ProcessJobDefinition { ProcessJobId = processJobId, RecipeId = "RECIPE-7" }).IsAccepted);
            Assert.True(jobs.Create(name, new ControlJobProperties { Processing = [new ControlJobProcessing(processJobId)] }).IsAccepted);
        }

        Begin(jobs, One, Two);

        foreach (var name in (string[])[One, Two])
        {
            Assert.Single(bridge.BeginNext(name).ProcessJobs);
        }

        // Both have run and gone by the time their jobs can end, which waits for the two resumes.
        Assert.True(jobs.Pause(One).IsAccepted);
        Assert.True(jobs.Pause(Two).IsAccepted);

        foreach (var processJobId in (string[])["PJ-2", "PJ-1"])
        {
            Assert.True(processes.SetupComplete(processJobId).IsAccepted);
            Assert.True(processes.MaterialProcessed(processJobId).IsAccepted);
            Assert.True(processes.Remove(processJobId).IsAccepted);
        }

        Assert.True(jobs.Resume(One).IsAccepted);
        Assert.True(bridge.Finish(One).IsAccepted, bridge.Finish(One).Reason);
        Assert.Equal(ControlJobState.Paused, jobs.Find(Two)!.State);
        Assert.True(jobs.Resume(Two).IsAccepted);
        Assert.True(bridge.Finish(Two).IsAccepted, bridge.Finish(Two).Reason);
    }

    [Fact]
    public void The_second_ends_by_itself_while_the_first_still_runs()
    {
        var processes = new ProcessJobManager();
        var jobs = new ControlJobManager { ConcurrentJobs = 2 };
        var bridge = new ControlJobProcessBridge(processes, jobs);

        bridge.Attach();
        Assert.True(processes.Create(new ProcessJobDefinition { ProcessJobId = "PJ-1", RecipeId = "RECIPE-7" }).IsAccepted);
        Assert.True(processes.Create(new ProcessJobDefinition { ProcessJobId = "PJ-2", RecipeId = "RECIPE-7" }).IsAccepted);
        Assert.True(jobs.Create(One, new ControlJobProperties { Processing = [new ControlJobProcessing("PJ-1")] }).IsAccepted);
        Assert.True(jobs.Create(Two, new ControlJobProperties { Processing = [new ControlJobProcessing("PJ-2")] }).IsAccepted);
        Begin(jobs, One, Two);
        Assert.Single(bridge.BeginNext(Two).ProcessJobs);
        Assert.True(processes.SetupComplete("PJ-2").IsAccepted);
        Assert.True(processes.MaterialProcessed("PJ-2").IsAccepted);
        Assert.Equal((ControlJobState.Executing, ControlJobState.Completed), (jobs.Find(One)!.State, jobs.Find(Two)!.State));
    }

    private static (CarrierManager Carriers, ControlJobManager Jobs, ControlJobCarrierBridge Bridge) Machine()
    {
        var carriers = new CarrierManager();
        var jobs = new ControlJobManager();
        var bridge = new ControlJobCarrierBridge(carriers, jobs, new ControlJobCarrierOptions());

        bridge.Attach();

        foreach (var portId in (byte[])[1, 2])
        {
            carriers.AddPort(portId);
            Assert.True(carriers.SetServiceStatus(portId, inService: true).IsAccepted);
            Assert.True(carriers.SetTransferState(portId, PortTransferState.ReadyToLoad).IsAccepted);
        }

        return (carriers, jobs, bridge);
    }

    [Fact]
    public void The_next_lots_carrier_arrives_while_this_one_runs()
    {
        var (carriers, jobs, bridge) = Machine();

        Assert.True(jobs.Create(One, ["CAR-1"]).IsAccepted);
        Assert.True(jobs.Create(Two, ["CAR-2"]).IsAccepted);
        Assert.True(jobs.Select(One).IsAccepted);
        carriers.Arrive(1, "CAR-1", SlotMap);
        Assert.Equal(ControlJobState.Executing, jobs.Find(One)!.State);
        Assert.Single(bridge.ClaimCarriers(One).Carriers);

        Assert.True(jobs.Select(Two).IsAccepted);
        carriers.Arrive(2, "CAR-2", SlotMap);
        Assert.Equal((ControlJobState.Selected, true), (jobs.Find(Two)!.State, jobs.Find(Two)!.IsMaterialReady));

        // The end of the first is the beginning of the second, and nobody had to ask.
        Assert.True(carriers.EndAccess("CAR-1", stopped: false).IsAccepted);
        Assert.Equal((ControlJobState.Completed, ControlJobState.Executing), (jobs.Find(One)!.State, jobs.Find(Two)!.State));
    }

    [Fact]
    public void What_left_is_remembered_for_each_job_that_named_it()
    {
        var (carriers, jobs, bridge) = Machine();

        bridge.Options.FinishesWhenCarriersComplete = false;
        jobs.ConcurrentJobs = 2;
        Assert.True(jobs.Create(One, ["CAR-1"]).IsAccepted);
        Assert.True(jobs.Create(Two, ["CAR-2"]).IsAccepted);
        Assert.True(jobs.Select(One).IsAccepted);
        Assert.True(jobs.Select(Two).IsAccepted);

        foreach (var (portId, carrierId) in ((byte, string)[])[(1, "CAR-1"), (2, "CAR-2")])
        {
            carriers.Arrive(portId, carrierId, SlotMap);
            Assert.True(carriers.BeginAccess(carrierId).IsAccepted);
            Assert.True(carriers.EndAccess(carrierId, stopped: false).IsAccepted);
            Assert.True(carriers.SetTransferState(portId, PortTransferState.ReadyToUnload).IsAccepted);
            Assert.True(carriers.RemoveCarrier(portId).IsAccepted);
        }

        Assert.True(bridge.Finish(One).IsAccepted, "the first job forgot its carrier");
        Assert.True(bridge.Finish(Two).IsAccepted, "the second job forgot its carrier");
    }

    [Fact]
    public void A_carrier_the_next_job_does_not_name_is_let_go_at_once()
    {
        var (carriers, jobs, bridge) = Machine();

        Assert.True(jobs.Create(One, ["CAR-1"]).IsAccepted);
        Assert.True(jobs.Create(Two, ["CAR-2"]).IsAccepted);
        Assert.True(jobs.Select(One).IsAccepted);
        carriers.Arrive(1, "CAR-1", SlotMap);
        Assert.Single(bridge.ClaimCarriers(One).Carriers);
        Assert.True(jobs.Select(Two).IsAccepted);
        Assert.True(jobs.Command(One, ControlJobCommand.Abort).IsAccepted);
        Assert.Equal(["CAR-1"], bridge.ReleaseCarriers(One).Carriers);
        Assert.Equal(CarrierAccessStatus.CarrierStopped, carriers.FindCarrier("CAR-1")!.AccessStatus);
    }

    [Fact]
    public void A_carrier_two_jobs_name_is_let_go_by_the_last_of_them()
    {
        var (carriers, jobs, bridge) = Machine();
        List<string> finished = [];

        bridge.Finished += (_, args) => finished.Add($"{args.Result.ControlJobId} {args.Result.IsAccepted}");

        Assert.True(jobs.Create(One, ["CAR-1"]).IsAccepted);
        Assert.True(jobs.Create(Two, ["CAR-1"]).IsAccepted);
        Assert.True(jobs.Select(One).IsAccepted);
        Assert.True(jobs.Select(Two).IsAccepted is false);
        carriers.Arrive(1, "CAR-1", SlotMap);
        Assert.Equal(ControlJobState.Executing, jobs.Find(One)!.State);
        Assert.Single(bridge.ClaimCarriers(One).Carriers);
        Assert.True(jobs.Select(Two).IsAccepted);
        Assert.True(bridge.Ready(Two).IsAccepted);
        Assert.True(jobs.Command(One, ControlJobCommand.Stop).IsAccepted);
        Assert.Equal(ControlJobState.Executing, jobs.Find(Two)!.State);

        var early = bridge.ReleaseCarriers(One);

        Assert.True(early.IsAccepted);
        Assert.Empty(early.Carriers);
        Assert.Contains(Two, early.Refused["CAR-1"], StringComparison.Ordinal);
        Assert.Equal(CarrierAccessStatus.InAccess, carriers.FindCarrier("CAR-1")!.AccessStatus);

        Assert.True(jobs.Create("CJ-3", ["CAR-1"]).IsAccepted);
        Assert.True(jobs.Select("CJ-3").IsAccepted);
        Assert.True(carriers.EndAccess("CAR-1", stopped: false).IsAccepted);

        // The one that runs is over with it. One that has not started is not asked whether it is.
        Assert.Equal([$"{Two} True"], finished);
    }
}
