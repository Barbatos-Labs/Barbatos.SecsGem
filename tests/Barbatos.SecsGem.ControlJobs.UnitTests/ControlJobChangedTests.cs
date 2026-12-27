// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.ControlJobs.UnitTests;

/// <summary>Changing what a job is for, and until when.</summary>
public class ControlJobChangedTests
{
    private const string Lot = "CJ-1";

    private static readonly ControlJobProperties First = new()
    {
        Processing = [new ControlJobProcessing("PJ-1")],
        Carriers = ["CAR-1", "CAR-2"],
        StartMethod = ControlJobStartMethod.HostInitiated,
        MaterialOutput =
        [
            new ControlJobMaterialMove(new("CAR-1", [1, 2]), new("CAR-3", [1, 2])),
            new ControlJobMaterialMove(new("CAR-2", [1]), null),
        ],
    };

    /// <summary>Everything a host may set, one attribute at a time.</summary>
    private static readonly Dictionary<string, ControlJobProperties> Each = new()
    {
        ["ProcessingCtrlSpec"] = new() { Processing = [new ControlJobProcessing("PJ-2")] },
        ["CarrierInputSpec"] = new() { Carriers = ["CAR-1", "CAR-2", "CAR-9"] },
        ["ProcessOrderMgmt"] = new() { ProcessOrder = ControlJobProcessOrder.Arrival },
        ["MtrlOutByStatus"] = new() { MaterialOutputByStatus = [new ControlJobStatusOutput(3, new("REJECTS"))] },
        ["PauseEvent"] = new() { PauseEventIds = [10] },
        ["DataCollectionPlan"] = new() { DataCollectionPlan = "PLAN" },
    };

    private static ControlJobManager In(ControlJobState state)
    {
        var manager = new ControlJobManager();

        void Must(ControlJobResult result) => Assert.True(result.IsAccepted, result.Reason);

        Must(manager.Create(Lot, First));

        if (state is not ControlJobState.Queued)
        {
            Must(manager.Select(Lot));
        }

        if (state is not (ControlJobState.Queued or ControlJobState.Selected))
        {
            Must(manager.MaterialReady(Lot));
        }

        if (state is ControlJobState.Executing or ControlJobState.Paused or ControlJobState.Completed)
        {
            Must(manager.Start(Lot));
        }

        if (state is ControlJobState.Paused)
        {
            Must(manager.Pause(Lot));
        }
        else if (state is ControlJobState.Completed)
        {
            Must(manager.Command(Lot, ControlJobCommand.Stop));
        }

        Assert.Equal(state, manager.Find(Lot)!.State);
        return manager;
    }

    [Theory]
    [InlineData(ControlJobState.Queued, true)]
    [InlineData(ControlJobState.Selected, true)]
    [InlineData(ControlJobState.WaitingForStart, true)]
    [InlineData(ControlJobState.Executing, false)]
    [InlineData(ControlJobState.Paused, true)]
    [InlineData(ControlJobState.Completed, false)]
    public void A_job_can_be_changed_while_it_does_not_run(ControlJobState state, bool isChanged)
    {
        foreach (var (name, change) in Each)
        {
            var manager = In(state);
            List<ControlJobChangedEventArgs> seen = [];

            manager.JobChanged += (_, args) => seen.Add(args);

            var result = manager.Describe(Lot, change);

            Assert.True(isChanged == result.IsAccepted, $"{name}: {result.Reason}");
            Assert.Equal(isChanged ? null : ServiceErrorCodes.CommandNotValidForState, result.Error?.Code);
            Assert.Equal(isChanged ? 1 : 0, seen.Count);
            Assert.All(seen, args => Assert.Same(change, args.Properties));
            Assert.All(seen, args => Assert.Same(manager.Find(Lot), args.Job));
            Assert.Equal(state, manager.Find(Lot)!.State);
        }
    }

    [Fact]
    public void What_the_job_is_for_has_changed_by_the_time_anybody_hears_of_it()
    {
        var manager = In(ControlJobState.Paused);
        var heard = 0u;

        manager.JobChanged += (_, args) => heard = args.Job.PauseEventIds.Single();
        Assert.True(manager.Describe(Lot, Each["PauseEvent"]).IsAccepted);
        Assert.Equal(10u, heard);
    }

    [Theory]
    [InlineData(ControlJobState.Executing)]
    [InlineData(ControlJobState.Paused)]
    public void A_job_that_has_started_takes_a_destination_that_was_left_empty_and_nothing_else(ControlJobState state)
    {
        var manager = In(state);
        ControlJobMaterialMove first = new(new("CAR-1", [1, 2]), new("CAR-3", [1, 2]));
        ControlJobMaterialMove second = new(new("CAR-2", [1]), new("CAR-3", [3]));

        foreach (var output in (ControlJobMaterialMove[][])
        [
            [],
            [second],
            [first, second, second],
            [new(new("CAR-1", [1, 2]), new("CAR-3", [2, 1])), second],
            [new(new("CAR-1", [1, 2]), new("CAR-4", [1, 2])), second],
            [new(new("CAR-1", [1, 2]), null), second],
            [first, new(new("CAR-2", [2]), new("CAR-3", [3]))],
            [first, new(new("CAR-1", [1]), new("CAR-3", [3]))],
            [first, new(null, new("CAR-3", [3]))],
        ])
        {
            Assert.Equal(ServiceErrorCodes.VerificationError, manager.Describe(Lot, new() { MaterialOutput = output }).Error?.Code);
        }

        Assert.Null(manager.Find(Lot)!.MaterialOutput[1].Destination);
        Assert.True(manager.Describe(Lot, new() { MaterialOutput = [first, second] }).IsAccepted);
        Assert.Equal("CAR-3[3]", manager.Find(Lot)!.MaterialOutput[1].Destination!.ToString());

        // It has been said now, so it is as settled as the other.
        Assert.False(manager.Describe(Lot, new() { MaterialOutput = [first, new(new("CAR-2", [1]), new("CAR-3", [4]))] }).IsAccepted);
    }

    [Theory]
    [InlineData(ControlJobState.Queued)]
    [InlineData(ControlJobState.Selected)]
    [InlineData(ControlJobState.WaitingForStart)]
    public void Before_that_the_output_is_any(ControlJobState state)
        => Assert.True(In(state).Describe(Lot, new() { MaterialOutput = [] }).IsAccepted);

    [Fact]
    public void Nothing_else_goes_in_with_it_while_the_job_runs()
    {
        var manager = In(ControlJobState.Executing);
        var refusal = manager.Describe(Lot, new ControlJobProperties
        {
            MaterialOutput =
            [
                new(new("CAR-1", [1, 2]), new("CAR-3", [1, 2])),
                new(new("CAR-2", [1]), new("CAR-3", [3])),
            ],
            DataCollectionPlan = "PLAN",
        });

        Assert.Equal(ServiceErrorCodes.CommandNotValidForState, refusal.Error?.Code);
        Assert.Null(manager.Find(Lot)!.MaterialOutput[1].Destination);
    }

    [Theory]
    [InlineData(ControlJobState.Queued, true)]
    [InlineData(ControlJobState.Selected, true)]
    [InlineData(ControlJobState.WaitingForStart, false)]
    [InlineData(ControlJobState.Paused, false)]
    public void Once_its_material_is_there_a_job_loses_no_carrier_and_starts_as_it_said(ControlJobState state, bool isChanged)
    {
        var manager = In(state);

        Assert.Equal(isChanged, manager.Describe(Lot, new() { StartMethod = ControlJobStartMethod.Automatic }).IsAccepted);
        Assert.Equal(isChanged, manager.Describe(Lot, new() { Carriers = ["CAR-2", "CAR-9"] }).IsAccepted);
    }

    [Fact]
    public void A_selected_job_that_is_given_a_carrier_waits_for_its_material_again()
    {
        var manager = new ControlJobManager { ConcurrentJobs = 1 };

        // The first one runs, so the second has its material and waits for room.
        Assert.True(manager.Create("CJ-0", ["CAR-0"]).IsAccepted);
        Assert.True(manager.Select("CJ-0").IsAccepted);
        Assert.True(manager.MaterialReady("CJ-0").IsAccepted);
        Assert.True(manager.Create(Lot, ["CAR-1", "CAR-2"]).IsAccepted);
        Assert.True(manager.Select(Lot).IsAccepted);
        Assert.True(manager.MaterialReady(Lot).IsAccepted);
        Assert.True(manager.Find(Lot) is { State: ControlJobState.Selected, IsMaterialReady: true });

        // One carrier less is still all of them.
        Assert.True(manager.Describe(Lot, new() { Carriers = ["CAR-1"] }).IsAccepted);
        Assert.True(manager.Find(Lot)!.IsMaterialReady);
        Assert.True(manager.Describe(Lot, new() { Carriers = ["CAR-1", "CAR-3"] }).IsAccepted);
        Assert.False(manager.Find(Lot)!.IsMaterialReady);

        Assert.True(manager.MaterialFinished("CJ-0").IsAccepted);
        Assert.Equal(ControlJobState.Selected, manager.Find(Lot)!.State);
        Assert.True(manager.MaterialReady(Lot).IsAccepted);
        Assert.Equal(ControlJobState.Executing, manager.Find(Lot)!.State);
    }

    [Fact]
    public void A_job_that_is_being_ended_is_not_changed()
    {
        var manager = In(ControlJobState.Paused);

        manager.EndsWithItsProcessJobs = true;
        Assert.True(manager.Command(Lot, ControlJobCommand.Stop).IsAccepted);
        Assert.Equal(ControlJobState.Paused, manager.Find(Lot)!.State);
        Assert.Equal(ServiceErrorCodes.CommandNotValidForState, manager.Describe(Lot, Each["PauseEvent"]).Error?.Code);
    }

    [Fact]
    public void Where_the_job_stands_is_said_before_what_is_wrong_with_the_change()
    {
        var manager = In(ControlJobState.Executing);
        var asked = 0;

        manager.CheckProperties = (_, _) =>
        {
            asked++;
            return new ServiceError(ServiceErrorCodes.UnknownObjectInstance, "there is no PJ-2");
        };
        Assert.Equal(ServiceErrorCodes.CommandNotValidForState, manager.Describe(Lot, Each["ProcessingCtrlSpec"]).Error?.Code);
        Assert.Equal(0, asked);
        Assert.True(manager.Pause(Lot).IsAccepted);
        Assert.Equal(ServiceErrorCodes.UnknownObjectInstance, manager.Describe(Lot, Each["ProcessingCtrlSpec"]).Error?.Code);
    }
}
