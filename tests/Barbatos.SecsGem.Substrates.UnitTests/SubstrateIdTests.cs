// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;
using Barbatos.SecsGem.Testing;

namespace Barbatos.SecsGem.Substrates.UnitTests;

/// <summary>Whether a wafer is the one it was taken for - E90's <c>SubstIDStatus</c>.</summary>
public class SubstrateIdTests
{
    private const string Slot = "SLOT-1";
    private const string Chuck = "CHUCK";
    private const string Name = "W01";

    private static SubstrateTracker Reading(bool hasReader = true)
    {
        var tracker = new SubstrateTracker { HasIdReader = hasReader };

        tracker.AddLocation(Slot);
        tracker.AddLocation(Chuck);

        return tracker;
    }

    private static (SubstrateTracker Tracker, Substrate Wafer, List<string> Seen) Loaded()
    {
        var tracker = Reading();

        Accepted(tracker.Add(Name, Slot));

        List<string> seen = [];

        tracker.SubstrateStateChanged += (_, args) => seen.Add(
            $"{(int)args.Transition} {args.StateMachine} {(SubstrateIdState?)args.Previous}-{(SubstrateIdState?)args.Current} {args.Substrate.IdState} '{args.Substrate.AcquiredId}'");

        return (tracker, tracker.FindSubstrate(Name)!, seen);
    }

    private static void Accepted(SubstrateResult result) => Assert.True(result.IsAccepted, result.Reason);

    private static void Refused(SubstrateResult result, string because)
    {
        Assert.False(result.IsAccepted);
        Assert.Contains(because, result.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void The_codes_are_the_ones_the_manual_prints()
    {
        Assert.Equal(
            [(0, "NotConfirmed"), (1, "WaitingForHost"), (2, "Confirmed"), (3, "ConfirmationFailed")],
            Enum.GetValues<SubstrateIdState>().Select(static state => ((int)state, $"{state}")));
    }

    [Fact]
    public void A_wafer_begins_unread_and_says_so_third()
    {
        var tracker = Reading();
        List<(SubstrateTransition, SubstrateStateMachine, int?, int?)> seen = [];

        tracker.SubstrateStateChanged += (_, args) => seen.Add((args.Transition, args.StateMachine, args.Previous, args.Current));
        Accepted(tracker.Add(Name, Slot));

        Assert.Equal(
            [
                (SubstrateTransition.CreatedAtSource, SubstrateStateMachine.TransportState, null, 0),
                (SubstrateTransition.CreatedNeedsProcessing, SubstrateStateMachine.ProcessingState, null, 0),
                (SubstrateTransition.CreatedNotConfirmed, SubstrateStateMachine.IdState, null, 0),
            ],
            seen);
        Assert.Equal(SubstrateIdState.NotConfirmed, tracker.FindSubstrate(Name)!.IdState);
    }

    [Fact]
    public void A_wafer_whose_name_was_read_is_confirmed()
    {
        var (tracker, wafer, seen) = Loaded();

        Accepted(tracker.ReportId(Name, Name));

        Assert.Equal(["16 IdState NotConfirmed-Confirmed Confirmed 'W01'"], seen);
        Assert.Equal((SubstrateIdState.Confirmed, Name), (wafer.IdState, wafer.AcquiredId));
        Refused(tracker.ReportId(Name, "W02"), "is Confirmed");
        Refused(tracker.Proceed(Name), "is Confirmed");
        Refused(tracker.Cancel(Name), "is Confirmed");
        Assert.Equal(Name, wafer.AcquiredId);
        Assert.Single(seen);
    }

    [Theory]
    [InlineData("W02", 17)]
    [InlineData("w01", 17)]
    [InlineData("", 17)]
    [InlineData(null, 18)]
    public void A_wafer_that_is_another_or_was_not_read_waits_for_the_host(string? read, int transition)
    {
        var (tracker, wafer, seen) = Loaded();

        Accepted(tracker.ReportId(Name, read));

        Assert.Equal([$"{transition} IdState NotConfirmed-WaitingForHost WaitingForHost '{read}'"], seen);
        Refused(tracker.ReportId(Name, Name), "is WaitingForHost");
        Assert.Equal((SubstrateIdState.WaitingForHost, read ?? string.Empty), (wafer.IdState, wafer.AcquiredId));
    }

    [Fact]
    public void A_host_says_what_becomes_of_it()
    {
        var (tracker, wafer, seen) = Loaded();

        Refused(tracker.Proceed(Name), "is NotConfirmed");
        Refused(tracker.Cancel(Name), "is NotConfirmed");
        Accepted(tracker.ReportId(Name, "W02"));
        Accepted(tracker.Proceed(Name));
        Assert.Equal("19 IdState WaitingForHost-Confirmed Confirmed 'W02'", seen[^1]);
        Assert.Equal("W02", wafer.AcquiredId);

        (tracker, wafer, seen) = Loaded();

        Accepted(tracker.ReportId(Name, null));
        Accepted(tracker.Cancel(Name));
        Assert.Equal("20 IdState WaitingForHost-ConfirmationFailed ConfirmationFailed ''", seen[^1]);
        Refused(tracker.Proceed(Name), "is ConfirmationFailed");
        Assert.Equal(SubstrateIdState.ConfirmationFailed, wafer.IdState);
    }

    [Fact]
    public void There_is_no_work_on_a_wafer_that_may_be_another()
    {
        var (tracker, _, _) = Loaded();

        Accepted(tracker.MoveTo(Name, Chuck));
        Accepted(tracker.ReportId(Name, "W02"));
        Refused(tracker.BeginProcessing(Name), "is WaitingForHost");
        Accepted(tracker.Proceed(Name));
        Accepted(tracker.BeginProcessing(Name));

        (tracker, _, _) = Loaded();

        Accepted(tracker.MoveTo(Name, Chuck));
        Accepted(tracker.ReportId(Name, "W02"));
        Accepted(tracker.Cancel(Name));
        Refused(tracker.BeginProcessing(Name), "is ConfirmationFailed");

        // It can still be skipped and taken back, which is what a machine does with it.
        Accepted(tracker.Skip(Name));
        Accepted(tracker.MoveTo(Name, Slot));

        // A reader may be anywhere on the way, so one that was not read yet is worked on.
        (tracker, _, _) = Loaded();

        Accepted(tracker.MoveTo(Name, Chuck));
        Accepted(tracker.BeginProcessing(Name));
        Accepted(tracker.ReportId(Name, Name));
    }

    [Fact]
    public void A_machine_without_a_reader_has_nothing_to_say()
    {
        var tracker = Reading(hasReader: false);
        var raised = 0;

        tracker.IdReaderChanged += (_, _) => raised++;
        Accepted(tracker.Add(Name, Slot));

        Assert.Null(tracker.FindSubstrate(Name)!.IdState);
        Refused(tracker.ReportId(Name, Name), "nobody reads");
        Refused(tracker.Proceed(Name), "nobody reads");
        Refused(tracker.SetIdReaderAvailable(false), "reads no");
        Assert.True(tracker.IsIdReaderAvailable);
        Assert.Equal(0, raised);
        Refused(tracker.ReportId("W09", Name), "there is no substrate");
        Assert.Throws<ArgumentNullException>(() => tracker.ReportId(null!, Name));
        Assert.Throws<ArgumentNullException>(() => tracker.Proceed(null!));
        Assert.Throws<ArgumentNullException>(() => tracker.Cancel(null!));
    }

    [Fact]
    public void A_reader_that_goes_and_comes_back_is_told_once_each()
    {
        var tracker = Reading();
        List<(bool, bool)> seen = [];

        tracker.IdReaderChanged += (_, args) => seen.Add((args.IsAvailable, tracker.IsIdReaderAvailable));

        Accepted(tracker.SetIdReaderAvailable(true));
        Accepted(tracker.SetIdReaderAvailable(false));
        Accepted(tracker.SetIdReaderAvailable(false));
        Accepted(tracker.SetIdReaderAvailable(true));

        Assert.Equal([(false, false), (true, true)], seen);
    }

    [Fact]
    public async Task A_host_reads_the_code_or_nothing()
    {
        var (tracker, _, _) = Loaded();
        IObjectProvider provider = new SubstrateObjectProvider(tracker);

        async Task<SecsItem> LookAsync(IObjectProvider from)
            => (await from.LookAsync(SubstrateObjectProvider.SubstrateType, Name, "SubstIDStatus"))!["SubstIDStatus"];

        Assert.Equal(SecsItem.U1(0), await LookAsync(provider));
        Accepted(tracker.ReportId(Name, "W02"));
        Assert.Equal(SecsItem.U1(1), await LookAsync(provider));

        // Nought is "not confirmed", which a machine that never will is not.
        var plain = Reading(hasReader: false);

        Accepted(plain.Add(Name, Slot));
        Assert.Equal(SecsItem.U1(), await LookAsync(new SubstrateObjectProvider(plain)));
    }

    [Fact]
    public void A_wafer_that_waits_still_waits_after_a_restart()
    {
        var (tracker, _, _) = Loaded();

        Accepted(tracker.ReportId(Name, "W02"));

        var restarted = Reading();
        var report = restarted.Restore(tracker.Capture());

        Assert.Empty(report.Adjusted);
        Assert.Equal(SubstrateIdState.WaitingForHost, restarted.FindSubstrate(Name)!.IdState);
        Accepted(restarted.Proceed(Name));
    }

    [Fact]
    public void Whether_there_is_a_reader_is_the_machines_to_say_and_not_the_snapshots()
    {
        var (tracker, _, _) = Loaded();

        Accepted(tracker.MoveTo(Name, Chuck));
        Accepted(tracker.BeginProcessing(Name));
        Accepted(tracker.ReportId(Name, Name));

        var without = Reading(hasReader: false);
        var adjusted = without.Restore(tracker.Capture()).Adjusted[Name];

        // Two things were not as they were written, and both are said.
        Assert.Null(without.FindSubstrate(Name)!.IdState);
        Assert.Contains("was InProcess", adjusted, StringComparison.Ordinal);
        Assert.Contains("was Confirmed", adjusted, StringComparison.Ordinal);

        var fitted = Reading();

        Assert.Contains("comes back NotConfirmed", fitted.Restore(without.Capture()).Adjusted[Name], StringComparison.Ordinal);
        Assert.Equal(SubstrateIdState.NotConfirmed, fitted.FindSubstrate(Name)!.IdState);
    }
}
