// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Carriers;
using Barbatos.SecsGem.ControlJobs;
using Barbatos.SecsGem.MaterialFlow.UnitTests.TestSupport;
using Barbatos.SecsGem.Objects;
using Barbatos.SecsGem.Substrates;

namespace Barbatos.SecsGem.MaterialFlow.UnitTests;

/// <summary>Wafers that go where the host of their control job sends them.</summary>
public class ControlJobSubstrateBridgeTests
{
    private const string Lot = "CJ-1";
    private const string Chuck = "CHUCK";

    private sealed record Machine(
        CarrierManager Carriers,
        ControlJobManager Jobs,
        SubstrateTracker Substrates,
        CarrierSubstrateBridge Wafers,
        ControlJobSubstrateBridge Bridge,
        List<ControlJobSubstrateResult> Directed)
    {
        /// <summary>Where a wafer is to go.</summary>
        public string To(string substrateId) => Substrates.FindSubstrate(substrateId)!.DestinationLocationId;

        /// <summary>Queues the job and has it run.</summary>
        public void Run(ControlJobProperties properties)
        {
            Assert.True(Jobs.Create(Lot, properties).IsAccepted);
            Assert.True(Jobs.Select(Lot).IsAccepted);
            Assert.True(Jobs.MaterialReady(Lot).IsAccepted);
        }

        /// <summary>Works on a wafer and puts it where it is to go.</summary>
        public void Finish(string substrateId)
        {
            Assert.True(Substrates.MoveTo(substrateId, Chuck).IsAccepted);
            Assert.True(Substrates.BeginProcessing(substrateId).IsAccepted);
            Assert.True(Substrates.EndProcessing(substrateId, SubstrateProcessingState.Processed).IsAccepted);
            Assert.True(Substrates.MoveTo(substrateId, To(substrateId)).IsAccepted);
        }

        /// <summary>Takes a carrier away.</summary>
        public void Leave(byte portId)
        {
            Assert.True(Carriers.SetTransferState(portId, PortTransferState.ReadyToUnload).IsAccepted);
            Assert.True(Carriers.RemoveCarrier(portId).IsAccepted);
        }
    }

    /// <summary>A machine with three ports, and CAR-A in the first with three wafers in four slots.</summary>
    private static Machine Build(bool attach = true, Action<CarrierSubstrateOptions>? configure = null, bool listen = true)
    {
        var carriers = new CarrierManager();
        var jobs = new ControlJobManager();
        var substrates = new SubstrateTracker();
        var options = new CarrierSubstrateOptions();

        configure?.Invoke(options);

        var wafers = new CarrierSubstrateBridge(carriers, substrates, options);
        var bridge = new ControlJobSubstrateBridge(carriers, jobs, substrates, wafers);
        List<ControlJobSubstrateResult> directed = [];

        wafers.Attach();

        if (listen)
        {
            bridge.Directed += (_, args) => directed.Add(args.Result);
        }

        if (attach)
        {
            bridge.Attach();
        }

        substrates.AddLocation(Chuck);

        for (byte port = 1; port <= 3; port++)
        {
            carriers.AddPort(port);
            Assert.True(carriers.SetServiceStatus(port, inService: true).IsAccepted);
            Assert.True(carriers.SetTransferState(port, PortTransferState.ReadyToLoad).IsAccepted);
        }

        carriers.Arrive(1, "CAR-A", CarrierArrival.Slots(1, 1, 0, 1));

        return new Machine(carriers, jobs, substrates, wafers, bridge, directed);
    }

    private static ControlJobProperties Output(params (ControlJobSlots? Source, ControlJobSlots? Destination)[] moves) => new()
    {
        Processing = [new ControlJobProcessing("PJ-1")],
        MaterialOutput = [.. moves.Select(static move => new ControlJobMaterialMove(move.Source, move.Destination))],
    };

    private static ControlJobProperties ByStatus(params (byte Status, ControlJobSlots? Destination)[] outputs) => new()
    {
        Processing = [new ControlJobProcessing("PJ-1")],
        MaterialOutputByStatus = [.. outputs.Select(static output => new ControlJobStatusOutput(output.Status, output.Destination))],
    };

    // --------------------------------------------------------------- slot for slot

    [Fact]
    public void A_job_that_starts_sends_its_wafers_slot_for_slot()
    {
        var machine = Build();
        var output = Output((new("CAR-A", [1, 4]), new("CAR-B", [7, 2])));

        Assert.True(machine.Jobs.Create(Lot, output).IsAccepted);
        Assert.True(machine.Jobs.Select(Lot).IsAccepted);
        Assert.Empty(machine.Directed);
        Assert.Equal("CAR-A-SLOT-01", machine.To("CAR-A-01"));

        Assert.True(machine.Jobs.MaterialReady(Lot).IsAccepted);

        var result = Assert.Single(machine.Directed);

        Assert.True(result.IsAccepted);
        Assert.Equal(Lot, result.ControlJobId);
        Assert.Equal(2, result.Count);
        Assert.Equal("CAR-B-SLOT-07", result.Destinations["CAR-A-01"]);
        Assert.Equal(["CAR-B-SLOT-07", "CAR-A-SLOT-02", "CAR-B-SLOT-02"], new[] { "CAR-A-01", "CAR-A-02", "CAR-A-04" }.Select(machine.To));

        // The slot is a location by now, so the wafer can be put there, and there it is where it was going.
        machine.Finish("CAR-A-01");
        Assert.Equal(SubstrateTransportState.AtDestination, machine.Substrates.FindSubstrate("CAR-A-01")!.TransportState);

        // Going on after a pause is not starting.
        Assert.True(machine.Jobs.Pause(Lot).IsAccepted);
        Assert.True(machine.Jobs.Resume(Lot).IsAccepted);
        Assert.Single(machine.Directed);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_wafer_nobody_had_a_place_for_is_sent_when_the_host_says_one(bool isPaused)
    {
        var machine = Build();

        machine.Run(Output((new("CAR-A", [1]), null)));
        Assert.Equal(["CAR-A-01"], Assert.Single(machine.Directed).Undecided);

        if (isPaused)
        {
            Assert.True(machine.Jobs.Pause(Lot).IsAccepted);
            Assert.True(machine.Jobs.Describe(Lot, new ControlJobProperties { DataCollectionPlan = "PLAN" }).IsAccepted);
            Assert.Single(machine.Directed);
        }

        ControlJobProperties said = new() { MaterialOutput = Output((new("CAR-A", [1]), new("CAR-B", [7]))).MaterialOutput };

        Assert.True(machine.Jobs.Describe(Lot, said).IsAccepted);
        Assert.Equal(2, machine.Directed.Count);
        Assert.Equal("CAR-B-SLOT-07", machine.To("CAR-A-01"));
    }

    [Fact]
    public void An_output_that_is_changed_before_the_job_runs_sends_nothing_yet()
    {
        var machine = Build();

        Assert.True(machine.Jobs.Create(Lot, Output((new("CAR-A", [1]), null))).IsAccepted);
        Assert.True(machine.Jobs.Select(Lot).IsAccepted);
        Assert.True(machine.Jobs.Describe(Lot, Output((new("CAR-A", [1]), new("CAR-B", [7])))).IsAccepted);
        Assert.Empty(machine.Directed);
        Assert.True(machine.Jobs.MaterialReady(Lot).IsAccepted);
        Assert.Equal("CAR-B-SLOT-07", machine.To("CAR-A-01"));

        // Nor does a bridge that no longer listens.
        machine = Build();
        machine.Run(Output((new("CAR-A", [1]), null)));
        machine.Bridge.Detach();
        Assert.True(machine.Jobs.Describe(Lot, new() { MaterialOutput = Output((new("CAR-A", [1]), new("CAR-B", [7]))).MaterialOutput }).IsAccepted);
        Assert.Single(machine.Directed);
    }

    [Fact]
    public void They_are_sent_whether_or_not_anybody_listens()
    {
        var machine = Build(listen: false);

        machine.Run(Output((new("CAR-A", [1]), new("CAR-B", [7]))));

        Assert.Equal("CAR-B-SLOT-07", machine.To("CAR-A-01"));
    }

    [Fact]
    public void A_job_that_waited_for_its_host_sends_them_when_it_is_started()
    {
        var machine = Build();

        machine.Run(new ControlJobProperties
        {
            Processing = [new ControlJobProcessing("PJ-1")],
            StartMethod = ControlJobStartMethod.HostInitiated,
            MaterialOutput = [new ControlJobMaterialMove(new("CAR-A"), new("CAR-B"))],
        });
        Assert.Empty(machine.Directed);
        Assert.True(machine.Jobs.Start(Lot).IsAccepted);
        Assert.Equal(3, Assert.Single(machine.Directed).Count);
    }

    [Fact]
    public void Slots_that_are_left_out_are_all_of_them_and_the_same_ones()
    {
        var machine = Build();

        Assert.True(machine.Jobs.Create(Lot, Output((new("CAR-A"), new("CAR-B")))).IsAccepted);
        Assert.Empty(machine.Bridge.Direct(Lot).Missing);
        Assert.Equal(["CAR-B-SLOT-01", "CAR-B-SLOT-02", "CAR-B-SLOT-04"], new[] { "CAR-A-01", "CAR-A-02", "CAR-A-04" }.Select(machine.To));

        Assert.True(machine.Jobs.Describe(Lot, Output((new("CAR-A", [2]), new("CAR-C")))).IsAccepted);
        Assert.Equal(1, machine.Bridge.Direct(Lot).Count);
        Assert.Equal("CAR-C-SLOT-02", machine.To("CAR-A-02"));

        // All of them in ascending order, the empty third one too, and there are places for three.
        Assert.True(machine.Jobs.Describe(Lot, Output((new("CAR-A"), new("CAR-B", [9, 8, 7])))).IsAccepted);

        var result = machine.Bridge.Direct(Lot);

        Assert.Equal(["CAR-B-SLOT-09", "CAR-B-SLOT-08", "CAR-B-SLOT-04"], new[] { "CAR-A-01", "CAR-A-02", "CAR-A-04" }.Select(machine.To));
        Assert.Equal(["CAR-A-04"], result.Refused.Keys);
    }

    [Fact]
    public void What_the_host_left_open_and_what_is_not_there_is_said()
    {
        var machine = Build();

        machine.Run(Output(
            (new("CAR-A", [1]), null),
            (new("CAR-A", [3, 4]), new("CAR-B", [1, 2])),
            (new("CAR-Z"), new("CAR-B")),
            (null, null)));

        var result = Assert.Single(machine.Directed);

        Assert.Equal(["CAR-A-01"], result.Undecided);
        Assert.Equal(["CAR-A-03", "CAR-Z"], result.Missing);
        Assert.Equal(["CAR-A-04"], result.Destinations.Keys);
        Assert.Empty(result.Refused);
        Assert.Equal("CAR-A-SLOT-01", machine.To("CAR-A-01"));
    }

    [Fact]
    public void A_job_that_names_no_output_sends_nothing()
    {
        var machine = Build();

        machine.Run(Output());

        Assert.Empty(machine.Directed);
        Assert.Equal(0, machine.Bridge.Direct(Lot).Count);
        Assert.Equal("CAR-A-SLOT-01", machine.To("CAR-A-01"));
        Assert.False(machine.Bridge.Direct("CJ-9").IsAccepted);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_carrier_that_comes_while_the_job_runs_has_its_wafers_sent(bool isPaused)
    {
        var machine = Build();

        machine.Run(Output((new("CAR-A"), new("CAR-C")), (new("CAR-B", [1]), new("CAR-C", [5]))));
        Assert.Equal(["CAR-B-01"], Assert.Single(machine.Directed).Missing);

        // One of the first is told to go elsewhere by the machine. The second carrier is no reason to undo that.
        Assert.True(machine.Substrates.Describe("CAR-A-01", destinationLocationId: Chuck).IsAccepted);
        Assert.True(!isPaused || machine.Jobs.Pause(Lot).IsAccepted);

        machine.Carriers.Arrive(2, "CAR-B", CarrierArrival.Slots(1));

        Assert.Equal(["CAR-B-01"], machine.Directed[1].Destinations.Keys);
        Assert.Equal("CAR-C-SLOT-05", machine.To("CAR-B-01"));
        Assert.Equal(Chuck, machine.To("CAR-A-01"));

        // And one that is nothing to the job is nothing to say.
        machine.Carriers.Arrive(3, "CAR-D", CarrierArrival.Slots(1));
        Assert.Equal(2, machine.Directed.Count);
    }

    [Fact]
    public void A_carrier_that_comes_before_the_job_runs_waits_for_it()
    {
        var machine = Build();

        Assert.True(machine.Jobs.Create(Lot, Output((new("CAR-B"), new("CAR-C")))).IsAccepted);
        machine.Carriers.Arrive(2, "CAR-B", CarrierArrival.Slots(1));

        Assert.Empty(machine.Directed);
        Assert.Equal("CAR-B-SLOT-01", machine.To("CAR-B-01"));
    }

    [Fact]
    public void It_listens_once_until_it_is_told_to_stop()
    {
        var machine = Build(attach: false);

        Assert.False(machine.Bridge.IsAttached);
        machine.Bridge.Attach();
        machine.Bridge.Attach();
        Assert.True(machine.Bridge.IsAttached);
        machine.Run(Output((new("CAR-A"), new("CAR-C")), (new("CAR-B"), new("CAR-C", [8]))));
        Assert.Single(machine.Directed);

        machine.Bridge.Detach();
        machine.Bridge.Detach();
        Assert.False(machine.Bridge.IsAttached);
        machine.Carriers.Arrive(2, "CAR-B", CarrierArrival.Slots(1));
        Assert.True(machine.Jobs.Command(Lot, ControlJobCommand.Abort).IsAccepted);
        machine.Jobs.Delete(Lot);
        machine.Run(Output((new("CAR-A"), new("CAR-C"))));
        Assert.Single(machine.Directed);
    }

    [Fact]
    public void The_names_are_the_ones_the_wafers_were_made_with()
    {
        var machine = Build(configure: static options =>
        {
            options.SlotLocationName = static (carrier, slot) => carrier == "NOWHERE" ? string.Empty : $"{carrier}/{slot}";
            options.SubstrateName = static (carrier, slot) => $"W{slot}@{carrier}";
        });

        machine.Run(Output((new("CAR-A", [1, 2]), new("CAR-B", [3, 4])), (new("CAR-A", [4]), new("NOWHERE", [1]))));

        var result = Assert.Single(machine.Directed);

        Assert.Equal(["CAR-B/3", "CAR-B/4"], result.Destinations.Values);
        Assert.Equal(["W4@CAR-A"], result.Refused.Keys);
        Assert.Equal("CAR-A/4", machine.To("W4@CAR-A"));
    }

    // --------------------------------------------------------------- by how it came out

    [Fact]
    public void A_wafer_goes_where_the_host_sends_what_came_out_like_that()
    {
        var machine = Build();

        machine.Carriers.Arrive(2, "REJECTS", CarrierArrival.Slots(1, 0, 0));
        machine.Run(ByStatus((4, new("REJECTS")), (5, new("CAR-C", [6, 3])), (6, null)));

        // The first slot has a wafer, and the next is the first that has none.
        Assert.Equal("REJECTS-SLOT-02", machine.Bridge.Grade(Lot, "CAR-A-01", 4).Destinations["CAR-A-01"]);
        Assert.Equal((byte?)4, machine.Substrates.FindSubstrate("CAR-A-01")!.MaterialStatus);

        // One that is on its way there has the slot, and keeps it when it is told again.
        Assert.Equal("REJECTS-SLOT-03", machine.Bridge.Grade(Lot, "CAR-A-02", 4).Destinations["CAR-A-02"]);
        Assert.Equal("REJECTS-SLOT-03", machine.Bridge.Grade(Lot, "CAR-A-02", 4).Destinations["CAR-A-02"]);

        var full = machine.Bridge.Grade(Lot, "CAR-A-04", 4);

        Assert.True(full.IsAccepted);
        Assert.Contains("free", full.Refused["CAR-A-04"], StringComparison.Ordinal);
        Assert.Equal((byte?)4, machine.Substrates.FindSubstrate("CAR-A-04")!.MaterialStatus);
        Assert.Equal("CAR-A-SLOT-04", machine.To("CAR-A-04"));

        // Named slots are taken in the order the host gave them, and the carrier need not be here for that.
        Assert.Equal("CAR-C-SLOT-06", machine.Bridge.Grade(Lot, "CAR-A-04", 5).Destinations["CAR-A-04"]);
        Assert.Equal("CAR-C-SLOT-03", machine.Bridge.Grade(Lot, "CAR-A-02", 5).Destinations["CAR-A-02"]);

        // And the slot it was going to is free again.
        Assert.Equal("REJECTS-SLOT-03", machine.Bridge.Grade(Lot, "CAR-A-04", 4).Destinations["CAR-A-04"]);

        // A place the host has not said, and a status it has not heard of.
        Assert.Equal(["CAR-A-04"], machine.Bridge.Grade(Lot, "CAR-A-04", 6).Undecided);
        Assert.Equal(0, machine.Bridge.Grade(Lot, "CAR-A-04", 9).Count);
        Assert.Empty(machine.Bridge.Grade(Lot, "CAR-A-04", 9).Undecided);
        Assert.Empty(machine.Bridge.Grade(Lot, "CAR-A-04", 9).Refused);
        Assert.Equal("REJECTS-SLOT-03", machine.To("CAR-A-04"));
        Assert.Equal((byte?)9, machine.Substrates.FindSubstrate("CAR-A-04")!.MaterialStatus);
    }

    [Fact]
    public void Any_slot_of_a_carrier_nobody_has_looked_into_is_none()
    {
        var machine = Build();

        machine.Run(ByStatus((4, new("CAR-B"))));
        Assert.Contains("CAR-B", machine.Bridge.Grade(Lot, "CAR-A-01", 4).Refused["CAR-A-01"], StringComparison.Ordinal);

        machine.Carriers.ArriveUnread(2, "CAR-B");
        Assert.True(machine.Carriers.ReadSlotMap("CAR-B", CarrierArrival.Slots(0, 0)).IsAccepted);
        Assert.Single(machine.Bridge.Grade(Lot, "CAR-A-01", 4).Refused);
        Assert.Equal("CAR-A-SLOT-01", machine.To("CAR-A-01"));

        Assert.True(machine.Carriers.Proceed("CAR-B").IsAccepted);
        Assert.Equal("CAR-B-SLOT-01", machine.Bridge.Grade(Lot, "CAR-A-01", 4).Destinations["CAR-A-01"]);
    }

    [Fact]
    public void A_slot_somebody_is_going_back_to_is_not_free()
    {
        var machine = Build(configure: static options => options.ReturnsToItsOwnSlot = false);

        machine.Run(ByStatus((4, new("CAR-A"))));

        // The first is on the chuck and has no destination, which is E90's way to say the slot it came from.
        Assert.True(machine.Substrates.MoveTo("CAR-A-01", Chuck).IsAccepted);
        Assert.Equal("CAR-A-SLOT-02", machine.Bridge.Grade(Lot, "CAR-A-02", 4).Destinations["CAR-A-02"]);

        // Its own slot is as good as any, and it is the one it was going to.
        Assert.Equal("CAR-A-SLOT-04", machine.Bridge.Grade(Lot, "CAR-A-04", 4).Destinations["CAR-A-04"]);
    }

    [Fact]
    public void A_slot_somebody_is_about_to_leave_is_not_free_yet()
    {
        var machine = Build();

        machine.Run(ByStatus((4, new("CAR-A", [2, 3]))));
        Assert.True(machine.Substrates.Describe("CAR-A-02", destinationLocationId: Chuck).IsAccepted);
        Assert.Equal("CAR-A-SLOT-03", machine.Bridge.Grade(Lot, "CAR-A-01", 4).Destinations["CAR-A-01"]);
    }

    [Fact]
    public void How_it_came_out_is_the_later_word()
    {
        var machine = Build();
        var both = new ControlJobProperties
        {
            Processing = [new ControlJobProcessing("PJ-1")],
            MaterialOutput = [new ControlJobMaterialMove(new("CAR-A"), new("CAR-B"))],
            MaterialOutputByStatus = [new ControlJobStatusOutput(4, new("CAR-C", [1]))],
        };

        machine.Run(both);
        Assert.Equal("CAR-C-SLOT-01", machine.Bridge.Grade(Lot, "CAR-A-01", 4).Destinations["CAR-A-01"]);
        Assert.Equal(0, machine.Bridge.Grade(Lot, "CAR-A-02", 1).Count);

        var again = machine.Bridge.Direct(Lot);

        Assert.Equal(["CAR-A-02", "CAR-A-04"], again.Destinations.Keys);
        Assert.Equal(["CAR-C-SLOT-01", "CAR-B-SLOT-02"], new[] { "CAR-A-01", "CAR-A-02" }.Select(machine.To));
    }

    [Fact]
    public void Nobody_is_graded_who_is_not_there()
    {
        var machine = Build();

        Assert.False(machine.Bridge.Grade(Lot, "CAR-A-01", 4).IsAccepted);
        machine.Run(ByStatus((4, new("CAR-C", [1]))));
        Assert.False(machine.Bridge.Grade(Lot, "CAR-A-03", 4).IsAccepted);
        Assert.Null(machine.Substrates.FindSubstrate("CAR-A-01")!.MaterialStatus);
    }

    // --------------------------------------------------------------- what cannot be followed

    [Fact]
    public void An_output_that_cannot_be_followed_is_refused()
    {
        var machine = Build();

        machine.Jobs.CheckProperties = machine.Bridge.Check;

        void AssertRefused(params (ControlJobSlots? Source, ControlJobSlots? Destination)[] moves)
            => Assert.Equal(ServiceErrorCodes.ParametersImproperlySpecified, machine.Jobs.Create(Lot, Output(moves)).Error!.Code);

        AssertRefused((null, new("CAR-B")));
        AssertRefused((new("CAR-A", [1, 2]), new("CAR-B", [1])));
        AssertRefused((new("CAR-A", [1]), new("CAR-B", [1, 2])));
        AssertRefused((new("CAR-A", [1, 1]), null));
        AssertRefused((new("CAR-A", [1]), new("CAR-B", [1])), (new("CAR-A", [1]), new("CAR-B", [2])));
        AssertRefused((new("CAR-A", [1, 2]), new("CAR-B", [3, 3])));
        AssertRefused((new("CAR-A", [1]), new("CAR-C")), (new("CAR-B", [1]), new("CAR-C")));

        // Slots that are left out are as many as there are, and the same slot of two carriers is two.
        Assert.True(machine.Jobs.Create(Lot, Output(
            (new("CAR-A", [1]), new("CAR-C", [1])),
            (new("CAR-B", [1]), new("CAR-D", [1])),
            (new("CAR-E"), new("CAR-F", [1])),
            (new("CAR-G", [1]), new("CAR-H")),
            (new("CAR-I", [1]), null),
            (null, null))).IsAccepted);
    }

    [Fact]
    public void A_source_is_a_carrier_of_the_job_where_it_names_any()
    {
        var machine = Build();
        var fromB = new ControlJobMaterialMove(new("CAR-B"), new("CAR-C"));

        machine.Jobs.CheckProperties = machine.Bridge.Check;

        Assert.Equal(
            ServiceErrorCodes.ParametersImproperlySpecified,
            machine.Jobs.Create(Lot, new ControlJobProperties
            {
                Processing = [new ControlJobProcessing("PJ-1")],
                Carriers = ["CAR-A"],
                MaterialOutput = [fromB],
            }).Error!.Code);

        // A change says one of the two, and the other is what the job has.
        Assert.True(machine.Jobs.Create(Lot, new ControlJobProperties
        {
            Processing = [new ControlJobProcessing("PJ-1")],
            Carriers = ["CAR-A", "CAR-B"],
        }).IsAccepted);
        Assert.True(machine.Jobs.Describe(Lot, new ControlJobProperties { MaterialOutput = [fromB] }).IsAccepted);
        Assert.False(machine.Jobs.Describe(Lot, new ControlJobProperties { Carriers = ["CAR-A"] }).IsAccepted);
        Assert.False(machine.Jobs.Describe(Lot, new ControlJobProperties
        {
            MaterialOutput = [new ControlJobMaterialMove(new("CAR-Z"), null)],
        }).IsAccepted);
    }

    // --------------------------------------------------------------- the carrier it ends in

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 1)]
    public void A_wafer_leaves_with_the_carrier_it_was_sent_to(byte first, byte second)
    {
        var machine = Build();

        machine.Carriers.Arrive(2, "CAR-B", CarrierArrival.Slots(0, 0, 0, 0));
        machine.Run(Output((new("CAR-A", [1, 2]), new("CAR-B", [3, 4]))));
        machine.Finish("CAR-A-01");
        machine.Finish("CAR-A-02");
        machine.Finish("CAR-A-04");

        // Whichever goes first takes the ones that are in it, and leaves the others.
        string[] inA = ["CAR-A-04"];
        string[] inB = ["CAR-A-01", "CAR-A-02"];

        machine.Leave(first);
        Assert.Equal(first == 1 ? inB : inA, machine.Substrates.Substrates.Select(static one => one.SubstrateId).Order());
        Assert.Equal([first == 1 ? "CAR-B" : "CAR-A"], machine.Wafers.OpenCarriers);

        machine.Leave(second);
        Assert.Empty(machine.Substrates.Substrates);
        Assert.Empty(machine.Wafers.OpenCarriers);
    }

    [Fact]
    public void A_wafer_that_changed_carriers_is_counted_where_it_is()
    {
        var machine = Build();

        machine.Carriers.Arrive(2, "CAR-B", CarrierArrival.Slots(0, 0, 0, 0));
        machine.Run(Output((new("CAR-A", [1]), new("CAR-B", [3]))));
        machine.Finish("CAR-A-01");

        Assert.Empty(machine.Wafers.Close("CAR-A").Substrates);

        var moved = Assert.Single(machine.Wafers.SubstratesOf("CAR-B"));

        Assert.Equal(((byte)3, "CAR-A-01", "CAR-B-SLOT-03"), (moved.Slot, moved.SubstrateId, moved.LocationId));
        Assert.Equal(["CAR-A-02", "CAR-A-04"], machine.Wafers.SubstratesOf("CAR-A").Select(static one => one.SubstrateId));
        Assert.Equal(["CAR-A-01"], machine.Wafers.Close("CAR-B").Substrates.Select(static one => one.SubstrateId));
        Assert.Equal(["CAR-A"], machine.Wafers.OpenCarriers);
    }

    [Fact]
    public void A_slot_name_two_carriers_share_is_the_wafers_own()
    {
        // A machine with one port may call its slots what it likes, and both of these have a first and a second.
        var machine = Build(configure: static options => options.SlotLocationName = static (_, slot) => $"SLOT-{slot}");

        machine.Carriers.Arrive(2, "CAR-0", CarrierArrival.Slots(0, 0, 0, 0));
        Assert.True(machine.Substrates.MoveTo("CAR-A-01", "CHUCK").IsAccepted);
        machine.Substrates.AddLocation("SLOT-3");
        Assert.True(machine.Substrates.MoveTo("CAR-A-01", "SLOT-3").IsAccepted);

        machine.Leave(2);
        Assert.Equal(3, machine.Substrates.Substrates.Count);

        // One of the carrier that came second, in another slot of its own. The first has a slot of that name too.
        machine.Carriers.Arrive(3, "CAR-Z", CarrierArrival.Slots(0, 0, 0, 0, 1));
        Assert.True(machine.Substrates.MoveTo("CAR-A-01", "CHUCK").IsAccepted);
        Assert.True(machine.Substrates.MoveTo("CAR-Z-05", "SLOT-3").IsAccepted);
        Assert.True(machine.Substrates.MoveTo("CAR-A-01", "SLOT-1").IsAccepted);

        machine.Leave(1);
        Assert.Equal(["CAR-Z-05"], machine.Substrates.Substrates.Select(static one => one.SubstrateId));

        machine.Leave(3);
        Assert.Empty(machine.Substrates.Substrates);
    }

    [Fact]
    public void A_carrier_whose_wafers_have_all_gone_elsewhere_is_open_until_it_goes()
    {
        var machine = Build();
        List<CarrierSubstrateResult> closed = [];

        machine.Wafers.Closed += (_, args) => closed.Add(args.Result);
        machine.Carriers.Arrive(2, "CAR-B", CarrierArrival.Slots(0, 0, 0, 0));
        machine.Run(Output((new("CAR-A"), new("CAR-B"))));
        machine.Finish("CAR-A-01");
        machine.Finish("CAR-A-02");
        machine.Finish("CAR-A-04");
        machine.Leave(1);

        var result = Assert.Single(closed);

        Assert.Equal((true, "CAR-A", 0), (result.IsAccepted, result.CarrierId, result.Count));
        Assert.Equal(["CAR-B"], machine.Wafers.OpenCarriers);
        Assert.Equal(3, machine.Wafers.SubstratesOf("CAR-B").Count);
    }

    [Fact]
    public void Null_arguments_are_rejected()
    {
        var machine = Build();

        Assert.Throws<ArgumentNullException>(() => new ControlJobSubstrateBridge(null!, machine.Jobs, machine.Substrates, machine.Wafers));
        Assert.Throws<ArgumentNullException>(() => new ControlJobSubstrateBridge(machine.Carriers, null!, machine.Substrates, machine.Wafers));
        Assert.Throws<ArgumentNullException>(() => new ControlJobSubstrateBridge(machine.Carriers, machine.Jobs, null!, machine.Wafers));
        Assert.Throws<ArgumentNullException>(() => new ControlJobSubstrateBridge(machine.Carriers, machine.Jobs, machine.Substrates, null!));
        Assert.Throws<ArgumentNullException>(() => machine.Bridge.Direct(null!));
        Assert.Throws<ArgumentNullException>(() => machine.Bridge.Grade(null!, "W", 1));
        Assert.Throws<ArgumentNullException>(() => machine.Bridge.Grade(Lot, null!, 1));
        Assert.Throws<ArgumentNullException>(() => machine.Bridge.Check(null!, new ControlJobProperties()));
        Assert.Throws<ArgumentNullException>(() => machine.Bridge.Check(Lot, null!));
    }
}
