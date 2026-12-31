// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Presentation.Inspector;
using Barbatos.SecsGemStudio.Presentation.Samples;

namespace Barbatos.SecsGemStudio.Presentation.UnitTests;

/// <summary>What is on the canvas for whoever reads it: notes, and frames around steps.</summary>
public sealed class CanvasTests
{
    [Fact(Timeout = 15_000)]
    public Task ANoteIsWrittenWhereItStands() => DrawingAsync(desk =>
    {
        var note = desk.Graph.AddNote(new CanvasPoint(500, 2000))!;

        // Whoever puts one there wants to write on it.
        Assert.True(note.IsWriting);
        Assert.True(note.IsBlank);
        Assert.Equal(new SelectedNodes(desk.Scenario.Id, []) { Notes = [note.Id] }, desk.Selection.Current);
        Assert.Contains(note, desk.Graph.Items);

        note.Draft = "Ask for S1F3\r\nbefore this.\u0007";
        note.EndWriting(isKept: true);

        Assert.False(note.IsWriting);
        Assert.Equal("Ask for S1F3\nbefore this.", desk.Scenario.Notes.Single().Text);
        Assert.Same(note, desk.Graph.Notes.Single());
        Assert.Equal("Ask for S1F3\nbefore this.", note.Text);

        // And what somebody did not mean is not kept.
        var before = desk.Session.Current!.Revision;
        desk.Graph.WriteCommand.Execute(null);
        note.Draft = "no";
        note.EndWriting(isKept: false);
        Assert.Equal(before, desk.Session.Current!.Revision);
    });

    /// <summary>The field that somebody writes in is taken away with the note, and says as it goes that the writing is over.</summary>
    [Fact(Timeout = 15_000)]
    public Task ANoteThatIsTakenBackDoesNotComeAgain() => DrawingAsync(desk =>
    {
        var note = desk.Graph.AddNote(new CanvasPoint(500, 2000))!;
        note.Draft = "half a wo";
        desk.Shell.UndoCommand.Execute(null);
        note.EndWriting(isKept: true);

        Assert.Empty(desk.Graph.Notes);
        Assert.Empty(desk.Scenario.Notes);
        Assert.DoesNotContain(note, desk.Graph.Items);
    });

    [Fact(Timeout = 15_000)]
    public Task ANoteAboutAStepGoesWhereThatGoes() => DrawingAsync(desk =>
    {
        var send = desk.Node("send");
        var first = desk.Graph.AddNote(default, send)!;
        first.EndWriting(isKept: true);

        Assert.Same(send, first.Step);
        Assert.True(first.Area.Bottom < send.Location.Y);
        Assert.Equal(first.Area.Middle.X - first.Location.X, first.Thread!.From.X);

        // The next one finds its own room, and so does the third.
        var second = desk.Graph.AddNote(default, send)!;
        second.EndWriting(isKept: true);
        Assert.Equal(send.Location.X, second.Location.X);
        desk.Graph.AddNote(default, send)!.EndWriting(isKept: true);
        Assert.All(desk.Graph.Notes, note => Assert.DoesNotContain(desk.Graph.Items, item => item != note && item.Area.AwayFrom(note.Area) == 0));

        // It is there while the step is still being dragged, and one edit has them both.
        desk.Selection.Select(null);
        var (here, before) = (first.Location, desk.Session.Current!.Revision);
        send.Location = new CanvasPoint(send.Location.X + 70, send.Location.Y - 30);
        Assert.Equal(new CanvasPoint(here.X + 70, here.Y - 30), first.Location);

        desk.Graph.EndMoveCommand.Execute(null);
        Assert.Equal(before + 1, desk.Session.Current!.Revision);
        Assert.Equal(new CanvasPoint(here.X + 70, here.Y - 30), desk.Scenario.Notes[0].Position);
    });

    /// <summary>Both are selected, so the canvas moves both. The note is not to go twice as far.</summary>
    [Fact(Timeout = 15_000)]
    public Task ANoteThatIsDraggedWithItsStepGoesAsFar() => DrawingAsync(desk =>
    {
        var send = desk.Node("send");
        var note = desk.Graph.AddNote(default, send)!;
        note.EndWriting(isKept: true);
        desk.Graph.SelectAllCommand.Execute(null);
        Assert.All(desk.Graph.Items, item => Assert.True(item.IsSelected));

        var here = note.Location;

        foreach (var item in new CanvasItemViewModel[] { send, note })
        {
            item.Location = new CanvasPoint(item.Location.X + 50, item.Location.Y);
        }

        desk.Graph.EndMoveCommand.Execute(null);
        Assert.Equal(new CanvasPoint(here.X + 50, here.Y), desk.Scenario.Notes[0].Position);
        Assert.Equal(new CanvasPoint(here.X + 50, here.Y), note.Location);
    });

    [Fact(Timeout = 15_000)]
    public Task ANoteThatIsDroppedOnAStepIsAboutIt() => DrawingAsync(desk =>
    {
        var note = desk.Graph.AddNote(new CanvasPoint(0, 3000))!;
        note.EndWriting(isKept: true);
        Assert.False(note.IsTied);
        desk.Graph.AddNote(new CanvasPoint(0, 4000))!.EndWriting(isKept: true);

        var ended = desk.Node("ended");
        note.Location = new CanvasPoint(ended.Location.X + 5, ended.Location.Y + 5);
        desk.Graph.EndMoveCommand.Execute(null);

        // It would cover the step where it was dropped.
        Assert.Same(ended, note.Step);
        Assert.Equal(ended.Location.X, note.Location.X);
        Assert.True(note.Area.Bottom < ended.Location.Y);

        // Dropped anywhere else it stays about the step, and by a button it is free again.
        note.Location = new CanvasPoint(0, 3000);
        desk.Graph.EndMoveCommand.Execute(null);
        Assert.Same(ended, note.Step);

        desk.Selection.Select(new SelectedNodes(desk.Scenario.Id, []) { Notes = [note.Id] });
        desk.Graph.TieCommand.Execute(null);
        Assert.False(note.IsTied);
        Assert.Null(note.Thread);
        Assert.Equal(new CanvasPoint(0, 3000), note.Location);
    });

    [Fact(Timeout = 15_000)]
    public Task ANoteIsTiedToTheStepNextToIt() => DrawingAsync(desk =>
    {
        var alarm = desk.Node("alarm");
        var note = desk.Graph.AddNote(new CanvasPoint(alarm.Location.X, alarm.Location.Y + 400))!;
        note.EndWriting(isKept: true);
        desk.Graph.TieCommand.Execute(null);

        Assert.Same(alarm, note.Step);
        Assert.Equal(new CanvasPoint(alarm.Location.X, alarm.Location.Y + 400), note.Location);
    });

    [Fact(Timeout = 15_000)]
    public Task ANoteHasASizeAndAColour() => DrawingAsync(desk =>
    {
        var note = desk.Graph.AddNote(new CanvasPoint(0, 3000))!;
        note.EndWriting(isKept: true);
        var before = desk.Session.Current!.Revision;

        note.Resize(303, 1);
        note.Resize(308, 1);
        Assert.Equal((310, 80), (note.Width, note.Height));
        Assert.Equal(before, desk.Session.Current!.Revision);

        note.EndResize();
        Assert.Equal(before + 1, desk.Session.Current!.Revision);
        Assert.Equal((310, 80), (desk.Scenario.Notes[0].Width, desk.Scenario.Notes[0].Height));

        note.EndResize();
        note.Colour = CanvasColour.Pink;
        Assert.Equal(CanvasColour.Pink, desk.Scenario.Notes[0].Colour);
        Assert.Equal(before + 2, desk.Session.Current!.Revision);
    });

    [Fact(Timeout = 15_000)]
    public Task TheToolsOfANoteAreThereForOneAlone() => DrawingAsync(desk =>
    {
        var note = desk.Graph.AddNote(new CanvasPoint(0, 3000))!;
        note.EndWriting(isKept: true);
        Assert.True(note.IsAlone);

        desk.Node("send").IsSelected = true;
        Assert.False(note.IsAlone);
        Assert.Equal(new SelectedNodes(desk.Scenario.Id, [new("send")]) { Notes = [note.Id] }, desk.Selection.Current);
        Assert.Equal("1 steps and 1 notes are selected.", Assert.IsType<ManyNodesPage>(desk.Inspector.Page).Text);

        // Both go, and the next key has nothing left to remove.
        desk.Graph.DeleteCommand.Execute(null);
        Assert.Empty(desk.Scenario.Notes);
        Assert.Null(desk.Scenario.FindNode(new("send")));
    });

    [Fact(Timeout = 15_000)]
    public Task AFrameIsNamedAsSoonAsItIsDrawn() => DrawingAsync(desk =>
    {
        desk.Selection.Select(new SelectedNodes(desk.Scenario.Id, [new("refused"), new("too-late")]));
        desk.Graph.GroupCommand.Execute(null);

        var frame = desk.Graph.SelectedFrame!;
        Assert.True(frame.IsWriting);
        Assert.Equal("New frame", frame.Draft);
        Assert.Equal(new SelectedGroup(desk.Scenario.Id, frame.Id), desk.Selection.Current);

        frame.Draft = "  When it fails ";
        frame.EndWriting(isKept: true);
        Assert.Equal("When it fails", desk.Scenario.Groups.Single(group => group.Id == frame.Id).Title);

        // A name of nothing is not taken, and nobody is asked about it.
        desk.Graph.WriteCommand.Execute(null);
        frame.Draft = " ";
        frame.EndWriting(isKept: true);
        Assert.Equal("When it fails", frame.Title);
        Assert.Null(desk.Notice.Text);
    });

    [Fact(Timeout = 15_000)]
    public Task AFrameGoesWithAllThatIsInIt() => DrawingAsync(desk =>
    {
        var frame = Frame(desk, "What the machine does");
        var inside = desk.Graph.AddNote(new CanvasPoint(desk.Node("etch").Location.X, desk.Node("etch").Location.Y))!;
        inside.EndWriting(isKept: true);
        var tied = desk.Graph.AddNote(default, desk.Node("etch"))!;
        tied.EndWriting(isKept: true);
        var outside = desk.Graph.AddNote(new CanvasPoint(0, 5000))!;
        outside.EndWriting(isKept: true);

        // What is written about a step is inside the frame that the step is in.
        Assert.True(frame.Area.Contains(tied.Location));

        var (before, at) = (desk.Session.Current!.Revision, frame.Area);
        var places = desk.Graph.Items.ToDictionary(item => item, item => item.Location);
        desk.Graph.BeginCarry(frame);
        desk.Graph.Carry(30, 40);
        desk.Graph.Carry(100, -60);

        // Somebody sees it go, and the project hears of it once.
        Assert.Equal(at with { X = at.X + 100, Y = at.Y - 60 }, frame.Area);
        Assert.Equal(before, desk.Session.Current!.Revision);
        desk.Graph.EndCarry();
        Assert.Equal(before + 1, desk.Session.Current!.Revision);

        HashSet<CanvasItemViewModel> gone = [.. frame.Nodes, inside, tied];
        Assert.Equal(5 + 2, gone.Count);
        Assert.All(places, place => Assert.Equal(gone.Contains(place.Key) ? new CanvasPoint(place.Value.X + 100, place.Value.Y - 60) : place.Value, place.Key.Location));
        Assert.Equal(inside.Location, desk.Scenario.Notes.Single(note => note.Id == inside.Id).Position);

        desk.Shell.UndoCommand.Execute(null);
        Assert.All(places, place => Assert.Equal(place.Value, place.Key.Location));
    });

    [Fact(Timeout = 15_000)]
    public Task AStepThatIsDroppedInAFrameBelongsToIt() => DrawingAsync(desk =>
    {
        var alarm = Frame(desk, "If there is an alarm");
        var log = desk.Graph.Add(desk.Type("check.log"), new CanvasPoint(0, 5000))!;
        Assert.Null(log.Frame);

        log.Location = alarm.Area.Middle;
        desk.Graph.EndMoveCommand.Execute(null);
        Assert.Same(alarm, log.Frame);
        Assert.Equal([new("alarm"), new("stop"), log.Id], desk.Scenario.Groups.Single(group => group.Id == alarm.Id).Nodes);

        // Out of one frame and into another.
        var refused = desk.Node("refused");
        refused.Location = alarm.Area.Corner;
        desk.Graph.EndMoveCommand.Execute(null);
        Assert.Same(alarm, refused.Frame);

        // The frame grows after a step that is dragged about.
        refused.Location = new CanvasPoint(-3000, 5000);
        desk.Graph.EndMoveCommand.Execute(null);
        Assert.Same(alarm, refused.Frame);
        Assert.True(alarm.Area.X < -3000);

        // One that is new goes in there as well.
        Assert.Same(alarm, desk.Graph.Add(desk.Type("check.log"), alarm.Area.Middle)!.Frame);
    });

    /// <summary>A frame that is dragged over another one is not taken apart, and takes nothing up.</summary>
    [Fact(Timeout = 15_000)]
    public Task AFrameThatGoesAsAWholeStaysOne() => DrawingAsync(desk =>
    {
        var (run, alarm) = (Frame(desk, "2. Run a lot"), Frame(desk, "If there is an alarm"));
        var before = desk.Scenario.Groups;
        desk.Graph.BeginCarry(alarm);
        desk.Graph.Carry(run.Area.X - alarm.Area.X, run.Area.Y - alarm.Area.Y);
        desk.Graph.EndCarry();

        Assert.Equal(before, desk.Scenario.Groups);
        Assert.True(run.Area.Contains(desk.Node("alarm").Area.Middle));
    });

    [Fact(Timeout = 15_000)]
    public Task AFrameIsFoldedUp() => DrawingAsync(desk =>
    {
        var frame = Frame(desk, "2. Run a lot");
        var inside = desk.Graph.AddNote(desk.Node("body").Location)!;
        inside.EndWriting(isKept: true);
        var tied = desk.Graph.AddNote(default, desk.Node("send"))!;
        tied.EndWriting(isKept: true);
        var enable = Edge("enable.done");
        enable.Target.Anchor = new CanvasPoint(1, 2);
        Assert.Equal(new CanvasPoint(1, 2), enable.Target.Place);

        var open = frame.Area;
        frame.IsCollapsed = true;

        Assert.True(desk.Scenario.Groups.Single(group => group.Id == frame.Id).IsCollapsed);
        Assert.Equal(open.Corner, frame.Area.Corner);
        Assert.True(frame.Area.Width < open.Width && frame.Area.Height < open.Height);
        Assert.Equal("Steps: 9", frame.Count);
        Assert.All(desk.Graph.Nodes, node => Assert.Equal(node.Frame == frame, node.IsHidden));
        Assert.True(inside.IsHidden);
        Assert.True(tied.IsHidden);

        // A line that comes from elsewhere ends at the card, and one between two steps in there has nothing to say.
        Assert.False(enable.IsHidden);
        Assert.Equal(new CanvasPoint(frame.Area.X, frame.Area.Middle.Y), enable.Target.Place);
        Assert.True(Edge("send.done").IsHidden);
        Assert.False(Edge("commanded.next").IsHidden);

        // They go with it also when nobody sees them.
        desk.Graph.BeginCarry(frame);
        desk.Graph.Carry(10, 20);
        Assert.Equal(new CanvasPoint(frame.Area.X, frame.Area.Middle.Y), enable.Target.Place);
        desk.Graph.EndCarry();
        Assert.Equal(open.X + 10, frame.Area.X);

        Assert.Equal(frame.Area, desk.Graph.PlaceOf(desk.Node("send")));

        frame.IsCollapsed = false;
        Assert.All(desk.Graph.Items, item => Assert.False(item.IsHidden));
        Assert.Equal(new CanvasPoint(1, 2), enable.Target.Place);
        Assert.False(Edge("send.done").IsHidden);

        EdgeViewModel Edge(string from) => desk.Graph.Edges.Single(edge => $"{edge.Model.From.Node}.{edge.Model.From.Port}" == from);
    });

    /// <summary>The rectangle that somebody draws takes all that it goes over, and does not know what is hidden.</summary>
    [Fact(Timeout = 15_000)]
    public Task WhatIsFoldedUpIsNotSelectedByARectangle() => DrawingAsync(desk =>
    {
        var frame = Frame(desk, "2. Run a lot");
        frame.IsCollapsed = true;
        desk.Node("hello").IsSelected = true;
        desk.Node("send").IsSelected = true;

        Assert.False(desk.Node("send").IsSelected);
        Assert.Equal(new SelectedNodes(desk.Scenario.Id, [new("hello")]), desk.Selection.Current);

        // A line of the trace leads there, and the card lights up for it.
        Assert.False(frame.IsLit);
        desk.Graph.Show(desk.Scenario.Id, new("send"));
        Assert.True(desk.Node("send").IsSelected);
        Assert.True(frame.IsLit);
        Assert.False(frame.IsSelected);
    });

    [Fact(Timeout = 30_000)]
    public Task ACardSaysWhatGoesOnInIt() => DrawingAsync(async desk =>
    {
        var frame = Frame(desk, "What the machine does");
        frame.IsCollapsed = true;
        Assert.Equal(NodeActivity.None, frame.Activity);

        desk.Run.StartCommand.Execute(null);
        await desk.PassAsync(() => desk.Node("etch").Activity == NodeActivity.Waiting && desk.Node("etch").Countdown is not null);
        Assert.Equal(NodeActivity.Waiting, frame.Activity);
        Assert.Same(desk.Node("etch"), frame.Waiting);

        await desk.FinishAsync();
        Assert.Equal(NodeActivity.Done, frame.Activity);
        Assert.Null(frame.Waiting);
    });

    /// <summary>Much can go on in one frame, and the card has room for one sign.</summary>
    [Fact(Timeout = 15_000)]
    public Task TheCardSaysTheMostUrgent() => DrawingAsync(desk =>
    {
        var frame = Frame(desk, "What the machine does");
        List<string?> told = [];
        frame.PropertyChanged += (_, e) => told.Add(e.PropertyName);

        foreach (var (node, activity, shown) in new[]
        {
            ("commanded", NodeActivity.Done, NodeActivity.Done),
            ("warm-up", NodeActivity.Running, NodeActivity.Running),
            ("etch", NodeActivity.Waiting, NodeActivity.Waiting),
            ("say-ended", NodeActivity.Failed, NodeActivity.Failed),
        })
        {
            told.Clear();
            desk.Node(node).Activity = activity;
            Assert.Equal(shown, frame.Activity);
            Assert.Contains(nameof(GroupViewModel.Activity), told);
        }
    });

    [Fact(Timeout = 15_000)]
    public Task OneThingIsSelectedAtATime() => DrawingAsync(desk =>
    {
        var frame = Frame(desk, "If there is an alarm");
        desk.Node("send").IsSelected = true;
        desk.Graph.Select(frame);
        Assert.False(desk.Node("send").IsSelected);
        Assert.True(frame.IsSelected);
        Assert.Equal("If there is an alarm", Assert.IsType<GroupPage>(desk.Inspector.Page).Title);

        desk.Node("send").IsSelected = true;
        Assert.False(frame.IsSelected);
        Assert.Null(desk.Graph.SelectedFrame);

        desk.Graph.Select(frame);
        desk.Graph.LeaveFrame();
        Assert.Equal(new SelectedScenario(desk.Scenario.Id), desk.Selection.Current);

        // A click on nothing is nothing new if no frame was selected.
        desk.Node("send").IsSelected = true;
        desk.Graph.LeaveFrame();
        Assert.True(desk.Node("send").IsSelected);
    });

    [Fact(Timeout = 15_000)]
    public Task ACopyOfAFrameIsAFrame() => DrawingAsync(desk =>
    {
        var frame = Frame(desk, "If there is an alarm");
        var note = desk.Graph.AddNote(default, desk.Node("alarm"))!;
        note.Draft = "The door";
        note.EndWriting(isKept: true);
        desk.Graph.Select(frame);
        desk.Graph.CopyCommand.Execute(null);
        desk.Graph.PasteCommand.Execute(null);

        var copy = desk.Graph.Groups.Single(other => other != frame && other.Title == frame.Title);
        Assert.Equal(["host.on-alarm", "host.send-command"], copy.Nodes.Select(node => node.Model.Type));
        Assert.Equal(2, frame.Nodes.Count);

        // The note is about the step beside it, and not about the one that it was copied from.
        var other = desk.Graph.Notes.Single(other => other != note);
        Assert.Equal("The door", other.Text);
        Assert.Same(copy.Nodes[0], other.Step);
        Assert.Equal(new SelectedNodes(desk.Scenario.Id, copy.Model.Nodes) { Notes = [other.Id] }, desk.Selection.Current);
    });

    [Fact(Timeout = 15_000)]
    public Task AFrameThatIsRemovedLeavesItsSteps() => DrawingAsync(desk =>
    {
        var steps = desk.Scenario.Nodes;
        desk.Graph.Select(Frame(desk, "If there is an alarm"));
        desk.Graph.DeleteCommand.Execute(null);

        Assert.Equal(3, desk.Graph.Groups.Count);
        Assert.Equal(steps, desk.Scenario.Nodes);
        Assert.Null(desk.Node("alarm").Frame);
        Assert.Equal(new SelectedScenario(desk.Scenario.Id), desk.Selection.Current);

        // One that has lost its last step is nowhere, so it goes as well.
        desk.Selection.Select(new SelectedNodes(desk.Scenario.Id, Frame(desk, "What the machine does").Model.Nodes));
        desk.Graph.DeleteCommand.Execute(null);
        Assert.Equal(2, desk.Scenario.Groups.Count);
    });

    [Fact(Timeout = 15_000)]
    public Task TheDetailsOfANoteAndOfAFrameCanBeChanged() => DrawingAsync(desk =>
    {
        var note = desk.Graph.AddNote(new CanvasPoint(0, 3000))!;
        note.EndWriting(isKept: true);
        var page = Assert.IsType<NotePage>(desk.Inspector.Page);
        page.Text = "From the side";
        page.Colour = CanvasColour.Green;
        page.Step = page.Steps.Single(step => step.Name == "Fail (refused)");

        Assert.Equal(("From the side", CanvasColour.Green, new Id<Node>("refused")), (note.Text, note.Colour, note.Model.Node!.Value));
        page.Step = page.Steps[0];
        Assert.False(note.IsTied);

        desk.Graph.Select(Frame(desk, "If there is an alarm"));
        var frame = Assert.IsType<GroupPage>(desk.Inspector.Page);
        frame.Title = "Alarms";
        frame.Colour = CanvasColour.Orange;
        frame.IsCollapsed = true;
        Assert.Equal(("Alarms", CanvasColour.Orange, true), (desk.Graph.SelectedFrame!.Title, desk.Graph.SelectedFrame.Colour, desk.Graph.SelectedFrame.IsCollapsed));

        // In the order of the scenario, and two with one title told apart.
        Assert.Equal(["On alarm", "Send remote command (stop)"], frame.Steps.Select(step => step.Name));
        frame.TakeOutCommand.Execute(frame.Steps[0]);
        Assert.Null(desk.Node("alarm").Frame);
        Assert.Equal(["stop"], desk.Graph.SelectedFrame.Model.Nodes.Select(node => node.Value));

        // The last step takes the frame with it.
        frame.TakeOutCommand.Execute(frame.Steps[0]);
        Assert.Equal(3, desk.Graph.Groups.Count);
        Assert.Null(desk.Inspector.Page);
    });

    /// <summary>An agent writes while somebody looks, and what it has written is to be seen as what a hand did.</summary>
    [Fact(Timeout = 15_000)]
    public Task WhatAnAgentWritesLightsUp() => DrawingAsync(async desk =>
    {
        desk.Get<IProjectCommandBus>().Apply(new EditRequest([new PutNote(desk.Scenario.Id, new Note { Id = new("hint"), Text = "Look here" })]) { Origin = EditOrigin.Agent("Claude"), Label = "note" });
        await Desk.UntilAsync(() => desk.Graph.Notes.Count == 1);
        Assert.True(desk.Graph.Notes[0].IsTouched);

        desk.Time.Advance(TimeSpan.FromSeconds(5));
        await Desk.UntilAsync(() => !desk.Graph.Notes[0].IsTouched);
    });

    /// <summary>The sample without the note that it has for whoever opens it, so that each note here is one that the test has put there.</summary>
    private static Task DrawingAsync(Func<Desk, Task> test) => Desk.EmptyAsync(desk =>
    {
        var project = LotStartSample.Make(desk.Texts);
        desk.Session.New(project.ReplaceScenario(project.Scenarios[0] with { Notes = [] }));
        return test(desk);
    });

    private static Task DrawingAsync(Action<Desk> test) => DrawingAsync(desk =>
    {
        test(desk);
        return Task.CompletedTask;
    });

    private static GroupViewModel Frame(Desk desk, string title) => desk.Graph.Groups.Single(frame => frame.Title == title);
}
