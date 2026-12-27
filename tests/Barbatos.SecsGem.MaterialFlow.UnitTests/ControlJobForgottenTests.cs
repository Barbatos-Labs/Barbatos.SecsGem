// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Carriers;
using Barbatos.SecsGem.ControlJobs;
using Barbatos.SecsGem.MaterialFlow.UnitTests.TestSupport;

namespace Barbatos.SecsGem.MaterialFlow.UnitTests;

/// <summary>A control job that is over goes when its material has gone - E94's thirteenth transition.</summary>
public class ControlJobForgottenTests
{
    private const string Lot = "CJ-1";
    private const string First = "CAR-1";
    private const string Second = "CAR-2";
    private const string Empty = "CAR-3";

    private static readonly CarrierSlotState[] SlotMap = CarrierArrival.Slots(1, 1);

    private sealed class Machine
    {
        public Machine(ControlJobProperties properties, Action<ControlJobCarrierOptions>? configure = null, params string[] arriving)
        {
            ControlJobCarrierOptions options = new();

            configure?.Invoke(options);
            Bridge = new ControlJobCarrierBridge(Carriers, Jobs, options);
            Bridge.Attach();
            Assert.True(Jobs.Create(Lot, properties).IsAccepted);
            Assert.True(Jobs.Select(Lot).IsAccepted);

            foreach (var carrierId in arriving)
            {
                var portId = Port(carrierId);

                Carriers.AddPort(portId);
                Assert.True(Carriers.SetServiceStatus(portId, inService: true).IsAccepted);
                Assert.True(Carriers.SetTransferState(portId, PortTransferState.ReadyToLoad).IsAccepted);
                Carriers.Arrive(portId, carrierId, SlotMap);
            }

            Assert.Equal(ControlJobState.Executing, Jobs.Find(Lot)!.State);
            Jobs.JobStateChanged += (_, args) => Seen.Add((int)args.Transition);
        }

        public CarrierManager Carriers { get; } = new();

        public ControlJobManager Jobs { get; } = new();

        public ControlJobCarrierBridge Bridge { get; }

        public List<int> Seen { get; } = [];

        public void Done(params string[] carrierIds)
        {
            foreach (var carrierId in carrierIds)
            {
                Assert.True(Carriers.BeginAccess(carrierId).IsAccepted);
                Assert.True(Carriers.EndAccess(carrierId).IsAccepted);
            }
        }

        public void Leaves(string carrierId)
        {
            Assert.True(Carriers.SetTransferState(Port(carrierId), PortTransferState.ReadyToUnload).IsAccepted);
            Assert.True(Carriers.RemoveCarrier(Port(carrierId)).IsAccepted);
        }

        private static byte Port(string carrierId) => (byte)(carrierId[^1] - '0');
    }

    private static ControlJobProperties Naming(params string[] carrierIds) => new() { Carriers = carrierIds };

    [Fact]
    public void It_goes_with_the_last_of_its_carriers()
    {
        var machine = new Machine(Naming(First, Second), null, First, Second);

        machine.Done(First, Second);
        Assert.Equal([10], machine.Seen);

        machine.Leaves(First);

        var early = machine.Bridge.Forget(Lot);

        Assert.False(early.IsAccepted);
        Assert.Equal([First], early.Carriers);
        Assert.Equal([Second], early.Refused.Keys);
        Assert.Equal([10], machine.Seen);

        machine.Leaves(Second);
        Assert.Equal([10, 13], machine.Seen);
        Assert.Empty(machine.Jobs.Jobs);
        Assert.False(machine.Bridge.Forget(Lot).IsAccepted);
    }

    [Fact]
    public void One_that_is_not_over_stays_whatever_leaves()
    {
        var machine = new Machine(Naming(First), options => options.FinishesWhenCarriersComplete = false, First);

        machine.Done(First);
        machine.Leaves(First);
        Assert.Equal(ControlJobState.Executing, machine.Jobs.Find(Lot)!.State);
        Assert.Contains("Executing", machine.Bridge.Forget(Lot).Reason, StringComparison.Ordinal);

        // Its end is the last thing that happens then, and the bridge that is asked for it knows.
        Assert.True(machine.Bridge.Finish(Lot).IsAccepted);
        Assert.Equal([10, 13], machine.Seen);
    }

    [Fact]
    public void One_that_was_ended_goes_too_even_with_a_carrier_nobody_touched()
    {
        var machine = new Machine(Naming(First), null, First);

        Assert.True(machine.Jobs.Command(Lot, ControlJobCommand.Abort).IsAccepted);
        machine.Leaves(First);
        Assert.Equal([12, 13], machine.Seen);
    }

    [Fact]
    public void One_that_ends_after_they_have_left_is_forgotten_when_somebody_asks()
    {
        var machine = new Machine(Naming(First), null, First);

        machine.Leaves(First);
        Assert.True(machine.Jobs.Command(Lot, ControlJobCommand.Stop).IsAccepted);
        Assert.Equal([11], machine.Seen);

        var gone = machine.Bridge.Forget(Lot);

        Assert.Equal((true, Lot), (gone.IsAccepted, gone.ControlJobId));
        Assert.Equal([First], gone.Carriers);
        Assert.Empty(gone.Refused);
        Assert.Equal([11, 13], machine.Seen);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Its_wafers_may_leave_in_another_carrier_than_they_came_in(bool byStatus)
    {
        var there = new ControlJobSlots(Empty);
        var machine = new Machine(
            new ControlJobProperties
            {
                Carriers = [First],
                MaterialOutput = byStatus ? null : [new ControlJobMaterialMove(new ControlJobSlots(First), there), new ControlJobMaterialMove(null, null)],
                MaterialOutputByStatus = byStatus ? [new ControlJobStatusOutput(1, there), new ControlJobStatusOutput(2, null)] : null,
            },
            null,
            Empty,
            First);

        machine.Done(First);
        machine.Leaves(First);
        Assert.Equal([10], machine.Seen);
        machine.Leaves(Empty);
        Assert.Equal([10, 13], machine.Seen);
    }

    [Fact]
    public void One_that_does_not_name_what_left_is_not_asked()
    {
        var machine = new Machine(Naming(First), null, First, Second);

        Assert.True(machine.Jobs.Command(Lot, ControlJobCommand.Abort).IsAccepted);
        Assert.True(machine.Jobs.Create("CJ-2", [Second]).IsAccepted);
        machine.Leaves(Second);
        Assert.Equal([12, 1], machine.Seen);
        Assert.Equal(2, machine.Jobs.Jobs.Count);
    }

    [Fact]
    public void What_is_no_carrier_is_nobody_to_wait_for_and_is_not_enough_either()
    {
        var machine = new Machine(Naming(First, "RET-9"), options => options.IsCarrier = static id => id.StartsWith("CAR-", StringComparison.Ordinal), First);

        machine.Done(First);
        machine.Leaves(First);
        Assert.Empty(machine.Jobs.Jobs);

        Assert.True(machine.Jobs.Create("CJ-2", ["RET-9"]).IsAccepted);
        Assert.True(machine.Jobs.Select("CJ-2").IsAccepted);
        Assert.True(machine.Jobs.Command("CJ-2", ControlJobCommand.Stop).IsAccepted);
        Assert.Contains("names no carrier", machine.Bridge.Forget("CJ-2").Reason, StringComparison.Ordinal);
        Assert.Single(machine.Jobs.Jobs);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_machine_may_keep_its_jobs(bool isAttached)
    {
        var machine = new Machine(Naming(First), options => options.ForgetsWhenCarriersLeave = !isAttached, First);

        machine.Done(First);

        if (!isAttached)
        {
            machine.Bridge.Detach();
        }

        machine.Leaves(First);
        Assert.Equal([10], machine.Seen);
        Assert.True(machine.Bridge.Forget(Lot).IsAccepted);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void And_the_end_of_one_is_not_the_end_of_it_then(bool isAttached)
    {
        var machine = new Machine(
            Naming(First),
            options =>
            {
                options.FinishesWhenCarriersComplete = false;
                options.ForgetsWhenCarriersLeave = !isAttached;
            },
            First);

        machine.Done(First);
        machine.Leaves(First);

        if (!isAttached)
        {
            machine.Bridge.Detach();
        }

        Assert.True(machine.Bridge.Finish(Lot).IsAccepted);
        Assert.Equal([10], machine.Seen);
    }
}
