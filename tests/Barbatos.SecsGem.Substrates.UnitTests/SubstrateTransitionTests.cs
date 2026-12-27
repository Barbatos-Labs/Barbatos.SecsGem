// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Substrates.UnitTests;

/// <summary>
/// E90's fourteen transitions of a substrate and two of a location, by their numbers.
/// </summary>
/// <remarks>
/// The numbers are written out here as one manufacturer's manual prints them, and not taken from the
/// enum, so that a member with the wrong one fails.
/// </remarks>
public class SubstrateTransitionTests
{
    private const string Slot = "SLOT-1";
    private const string Chuck = "CHUCK";
    private const string Aligner = "ALIGNER";
    private const string Out = "SLOT-OUT";
    private const string Name = "W01";

    /// <summary>What was said, in the order it was said: a number, and the states at both ends of it.</summary>
    private static List<string> Listen(SubstrateTracker tracker)
    {
        List<string> said = [];

        tracker.SubstrateStateChanged += (_, args) =>
        {
            // The states are the substrate's own by now, but for one that is not tracked any more.
            var now = args.StateMachine is SubstrateStateMachine.TransportState
                ? (int)args.Substrate.TransportState
                : (int)args.Substrate.ProcessingState;

            Assert.Equal(args.Current is null, tracker.FindSubstrate(args.Substrate.SubstrateId) is null);
            Assert.Equal(args.Current ?? args.Previous, now);
            Assert.Equal(
                (int)args.Transition < 10 ? SubstrateStateMachine.TransportState : SubstrateStateMachine.ProcessingState,
                args.StateMachine);

            said.Add($"{(int)args.Transition}: {args.Previous?.ToString() ?? "none"}>{args.Current?.ToString() ?? "none"}");
        };
        tracker.LocationChanged += (_, args) =>
        {
            Assert.Equal(args.Location.State, args.Current);
            said.Add($"{args.Location.LocationId} {args.Transition}: {(int)args.Previous}>{(int)args.Current}");
        };

        return said;
    }

    private static SubstrateTracker Places()
    {
        var tracker = new SubstrateTracker();

        tracker.AddLocation(Slot);
        tracker.AddLocation(Chuck);
        tracker.AddLocation(Aligner);
        tracker.AddLocation(Out);

        return tracker;
    }

    private static (SubstrateTracker Tracker, List<string> Said) Loaded(string? destination = null)
    {
        var tracker = Places();

        Accepted(tracker.Add(Name, Slot));
        Accepted(tracker.Describe(Name, destinationLocationId: destination));

        return (tracker, Listen(tracker));
    }

    private static void Accepted(SubstrateResult result) => Assert.True(result.IsAccepted, result.Reason);

    private static void Refused(SubstrateResult result, string because)
    {
        Assert.False(result.IsAccepted);
        Assert.Contains(because, result.Reason, StringComparison.Ordinal);
    }

    /// <summary>Works on a substrate that is on the chuck.</summary>
    private static void Process(SubstrateTracker tracker, SubstrateProcessingState ending = SubstrateProcessingState.Processed)
    {
        Accepted(tracker.BeginProcessing(Name));
        Accepted(tracker.EndProcessing(Name, ending));
    }

    [Fact]
    public void A_substrate_begins_with_two_transitions_and_then_fills_its_place()
    {
        var tracker = Places();
        var said = Listen(tracker);

        Accepted(tracker.Add(Name, Slot));

        Assert.Equal(["1: none>0", "10: none>0", "SLOT-1 1: 0>1"], said);
    }

    [Fact]
    public void A_wafer_goes_round_the_machine_and_leaves_it()
    {
        var (tracker, said) = Loaded();

        Accepted(tracker.MoveTo(Name, Aligner));
        Assert.Equal(["SLOT-1 2: 1>0", "2: 0>1", "ALIGNER 1: 0>1"], said);
        said.Clear();

        // From one place in the machine to another: a transition with the same state at both ends.
        Accepted(tracker.MoveTo(Name, Chuck));
        Assert.Equal(["ALIGNER 2: 1>0", "CHUCK 1: 0>1", "4: 1>1"], said);
        said.Clear();

        Process(tracker);
        Assert.Equal(["11: 0>1", "12: 1>2"], said);
        said.Clear();

        Accepted(tracker.MoveTo(Name, Slot));
        Assert.Equal(["CHUCK 2: 1>0", "SLOT-1 1: 0>1", "5: 1>2"], said);
        said.Clear();

        Accepted(tracker.Remove(Name));
        Assert.Equal(["SLOT-1 2: 1>0", "7: 2>none"], said);
    }

    [Fact]
    public void On_its_way_a_substrate_is_named_at_the_place_it_left()
    {
        var (tracker, _) = Loaded();
        List<string> places = [];

        tracker.SubstrateStateChanged += (_, args) => places.Add($"{(int)args.Transition} {args.Substrate.LocationId}");
        tracker.LocationChanged += (_, args) => places.Add($"{args.Transition} {tracker.FindSubstrate(Name)!.LocationId}");

        Accepted(tracker.MoveTo(Name, Chuck));
        Accepted(tracker.MoveTo(Name, Slot));

        Assert.Equal(["2 SLOT-1", "2 SLOT-1", "1 CHUCK", "2 CHUCK", "1 SLOT-1", "3 SLOT-1"], places);
    }

    [Fact]
    public void A_wafer_put_back_with_the_work_not_done_is_at_its_source()
    {
        var (tracker, said) = Loaded(destination: Slot);

        Accepted(tracker.MoveTo(Name, Chuck));
        said.Clear();
        Accepted(tracker.MoveTo(Name, Slot));

        Assert.Equal(["CHUCK 2: 1>0", "SLOT-1 1: 0>1", "3: 1>0"], said);
    }

    [Fact]
    public void A_wafer_goes_through_work_to_get_from_one_end_to_the_other()
    {
        var (tracker, said) = Loaded(destination: Out);

        Accepted(tracker.MoveTo(Name, Out));
        Assert.Equal(["SLOT-1 2: 1>0", "2: 0>1", "SLOT-OUT 1: 0>1", "5: 1>2"], said);
        said.Clear();

        Accepted(tracker.MoveTo(Name, Chuck));
        Assert.Equal(["SLOT-OUT 2: 1>0", "6: 2>1", "CHUCK 1: 0>1"], said);

        Accepted(tracker.MoveTo(Name, Out));
        said.Clear();

        // From one destination to another, once somebody has said that it is one.
        Accepted(tracker.Describe(Name, destinationLocationId: Aligner));
        Accepted(tracker.MoveTo(Name, Aligner));
        Assert.Equal(["SLOT-OUT 2: 1>0", "6: 2>1", "ALIGNER 1: 0>1", "5: 1>2"], said);
        said.Clear();

        Accepted(tracker.MoveTo(Name, Slot));
        Assert.Equal(["ALIGNER 2: 1>0", "6: 2>1", "SLOT-1 1: 0>1", "3: 1>0"], said);
    }

    [Fact]
    public void Somebody_may_say_that_a_wafer_is_at_its_source_again()
    {
        var (tracker, said) = Loaded();

        Refused(tracker.AcknowledgeAtSource(Name), "AtSource");
        Accepted(tracker.MoveTo(Name, Chuck));
        Refused(tracker.AcknowledgeAtSource(Name), "AtWork");
        Process(tracker);
        Accepted(tracker.MoveTo(Name, Slot));
        said.Clear();

        Accepted(tracker.AcknowledgeAtSource(Name));

        Assert.Equal(["8: 2>0"], said);
        Assert.Equal(SubstrateProcessingState.Processed, tracker.FindSubstrate(Name)?.ProcessingState);
        Assert.Equal(SubstrateLocationState.Occupied, tracker.FindLocation(Slot)?.State);
    }

    [Fact]
    public void A_wafer_at_another_destination_is_not_at_its_source()
    {
        var (tracker, said) = Loaded(destination: Out);
        Accepted(tracker.MoveTo(Name, Out));
        said.Clear();

        Refused(tracker.AcknowledgeAtSource(Name), "its source is 'SLOT-1'");

        Assert.Empty(said);
        Assert.Equal(SubstrateTransportState.AtDestination, tracker.FindSubstrate(Name)?.TransportState);
    }

    [Theory]
    [InlineData(SubstrateProcessingState.Processed, "12: 1>2")]
    [InlineData(SubstrateProcessingState.Aborted, "12: 1>3")]
    [InlineData(SubstrateProcessingState.Stopped, "12: 1>4")]
    [InlineData(SubstrateProcessingState.Rejected, "12: 1>5")]
    [InlineData(SubstrateProcessingState.Lost, "12: 1>6")]
    [InlineData(SubstrateProcessingState.Skipped, "12: 1>7")]
    [InlineData(SubstrateProcessingState.NeedsProcessing, "13: 1>0")]
    public void Work_that_has_begun_ends_by_its_own_number(SubstrateProcessingState ending, string expected)
    {
        var (tracker, said) = Loaded();
        Accepted(tracker.MoveTo(Name, Chuck));
        Accepted(tracker.BeginProcessing(Name));
        said.Clear();

        Accepted(ending switch
        {
            SubstrateProcessingState.Lost => tracker.Lose(Name),
            SubstrateProcessingState.Skipped => tracker.Skip(Name),
            _ => tracker.EndProcessing(Name, ending),
        });

        Assert.Equal(expected, said[^1]);
        Assert.Equal(ending is SubstrateProcessingState.Lost ? ["CHUCK 2: 1>0", expected] : [expected], said);
    }

    [Theory]
    [InlineData(false, "14: 0>7")]
    [InlineData(true, "14: 0>6")]
    public void Work_that_will_not_begin_is_over_by_another_number(bool isLost, string expected)
    {
        var (tracker, said) = Loaded();

        Accepted(isLost ? tracker.Lose(Name) : tracker.Skip(Name));

        Assert.Equal(expected, said[^1]);
        said.Clear();

        // Losing it twice says nothing, and neither does a refusal.
        Assert.Equal(isLost, tracker.Lose(Name).IsAccepted);
        Assert.False(tracker.Skip(Name).IsAccepted);
        Assert.Empty(said);
    }

    [Fact]
    public void A_wafer_that_somebody_says_is_gone_is_gone_from_anywhere()
    {
        // In its slot, untouched.
        var (tracker, said) = Loaded();
        Refused(tracker.Remove(Name), "AtSource and NeedsProcessing");
        Accepted(tracker.AcknowledgeRemoval(Name));
        Assert.Equal(["SLOT-1 2: 1>0", "9: 0>none"], said);

        // On the chuck, with the recipe running.
        (tracker, said) = Loaded();
        Accepted(tracker.MoveTo(Name, Chuck));
        Accepted(tracker.BeginProcessing(Name));
        said.Clear();
        Accepted(tracker.AcknowledgeRemoval(Name));
        Assert.Equal(["CHUCK 2: 1>0", "9: 1>none"], said);
        Assert.Empty(tracker.Substrates);

        // At its destination, where the machine would have let it go by itself.
        (tracker, said) = Loaded(destination: Out);
        Accepted(tracker.MoveTo(Name, Out));
        said.Clear();
        Accepted(tracker.AcknowledgeRemoval(Name));
        Assert.Equal(["SLOT-OUT 2: 1>0", "9: 2>none"], said);
    }

    [Fact]
    public void A_wafer_nobody_can_find_did_not_leave_from_its_destination()
    {
        var (tracker, said) = Loaded(destination: Out);
        Accepted(tracker.MoveTo(Name, Out));
        Accepted(tracker.Lose(Name));
        said.Clear();

        Accepted(tracker.Remove(Name));

        Assert.Equal(["9: 2>none"], said);
    }

    [Fact]
    public void A_tracker_that_is_read_back_says_nothing()
    {
        var (tracker, _) = Loaded(destination: Out);
        Accepted(tracker.MoveTo(Name, Chuck));
        Accepted(tracker.BeginProcessing(Name));

        var restarted = new SubstrateTracker();
        var said = Listen(restarted);

        Assert.True(restarted.Restore(tracker.Capture()).IsAccepted);
        Assert.Empty(said);
        Assert.Equal(SubstrateTransportState.AtWork, restarted.FindSubstrate(Name)?.TransportState);
    }
}
