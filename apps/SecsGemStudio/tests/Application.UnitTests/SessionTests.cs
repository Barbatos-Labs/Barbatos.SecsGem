// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Tests;
using static Barbatos.SecsGemStudio.Tests.LotStart;

namespace Barbatos.SecsGemStudio.Editing.UnitTests;

public sealed class SessionTests
{
    [Fact(Timeout = 15_000)]
    public async Task SomeChangesTogetherAreOneStep()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken);
        var revision = studio.State.Revision;

        var result = studio.Bus.Apply(new EditRequest([new RenameProject("One"), new AddScenario(new("two"), "Two")])
        {
            Label = "Two things",
            Origin = EditOrigin.Agent("Claude"),
        });

        Assert.Equal(EditOutcome.Applied, result.Outcome);
        Assert.Equal(revision + 1, result.Revision);
        Assert.Equal(revision + 1, studio.State.Revision);
        Assert.Same(studio.State.Project, result.Project);

        var step = Assert.Single(studio.State.Undo);
        Assert.Equal(("Two things", EditOrigin.Agent("Claude")), (step.Label, step.Origin));
        Assert.Empty(studio.State.Redo);

        var change = Assert.Single(studio.Told);
        Assert.Equal(ProjectChangeKind.Edited, change.Kind);
        Assert.Same(studio.State, change.After);
        Assert.Same(LotStart.Project, change.Before!.Project);
        Assert.Same(step, change.Step);
    }

    [Fact(Timeout = 15_000)]
    public async Task AStepIsTakenBackExactlyAndMadeAgain()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken);
        studio.Apply(new RemoveEndpoint(Etcher));
        studio.Apply(new RenameProject("One"));
        var last = studio.State.Project;

        Assert.Equal(EditOutcome.Applied, studio.Bus.Undo().Outcome);
        Assert.Equal(EditOutcome.Applied, studio.Bus.Undo().Outcome);
        Assert.Same(LotStart.Project, studio.State.Project);
        Assert.Equal((0, 2), (studio.State.Undo.Count, studio.State.Redo.Count));

        Assert.Equal(EditOutcome.Applied, studio.Bus.Redo().Outcome);
        Assert.Equal(EditOutcome.Applied, studio.Bus.Redo().Outcome);
        Assert.Same(last, studio.State.Project);
        Assert.Equal((2, 0), (studio.State.Undo.Count, studio.State.Redo.Count));

        Assert.Equal(
            [ProjectChangeKind.Edited, ProjectChangeKind.Edited, ProjectChangeKind.Undone, ProjectChangeKind.Undone, ProjectChangeKind.Redone, ProjectChangeKind.Redone],
            studio.Told.Select(change => change.Kind));
    }

    [Fact(Timeout = 15_000)]
    public async Task ANewStepEndsWhatCouldBeMadeAgain()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken);
        studio.Apply(new RenameProject("One"));
        studio.Bus.Undo();
        studio.Apply(new RenameProject("Two"));

        Assert.Empty(studio.State.Redo);
        Assert.Equal("SGS0012", studio.Bus.Redo().Refusal!.Code);
        Assert.Equal("Two", studio.State.Project.Name);
    }

    [Fact(Timeout = 15_000)]
    public async Task ThereIsAnEndToWhatCanBeTakenBack()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken);
        Assert.Equal("SGS0012", studio.Bus.Undo().Refusal!.Code);

        for (var count = 0; count < 510; count++)
        {
            studio.Apply(new RenameProject($"Name {count}"));
        }

        Assert.Equal(500, studio.State.Undo.Count);
        Assert.Equal("Name 509", studio.State.Undo[0].After.Name);
        Assert.Equal("Name 9", studio.State.Undo[^1].Before.Name);
    }

    [Fact(Timeout = 15_000)]
    public async Task TheRevisionNeverComesBack()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken);
        var seen = new List<long> { studio.State.Revision };

        studio.Apply(new RenameProject("One"));
        seen.Add(studio.State.Revision);
        studio.Bus.Undo();
        seen.Add(studio.State.Revision);
        studio.Bus.Redo();
        seen.Add(studio.State.Revision);
        await studio.Session.OpenAsync("sample", TestContext.Current.CancellationToken);
        seen.Add(studio.State.Revision);
        studio.Session.Close();
        studio.Session.New("New");
        seen.Add(studio.State.Revision);

        Assert.Equal(seen.Distinct().Order(), seen);
    }

    [Fact(Timeout = 15_000)]
    public async Task WhatWasMadeForAnOlderRevisionIsRefusedAsAWhole()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken);
        var revision = studio.State.Revision;
        studio.Apply(new RenameProject("Somebody was faster"));
        studio.Bus.Undo();

        var late = studio.Bus.Apply(new EditRequest([new RenameProject("Late")]) { BaseRevision = revision });

        Assert.Equal("SGS0001", late.Refusal!.Code);
        Assert.Null(late.RefusedEdit);
        Assert.Equal(revision + 2, late.Revision);
        Assert.Equal(EditOutcome.Applied, studio.Bus.Apply(new EditRequest([new RenameProject("In time")]) { BaseRevision = late.Revision }).Outcome);
    }

    [Fact(Timeout = 15_000)]
    public async Task ATrialSaysWhatWouldBeAndChangesNothing()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken);
        var before = studio.State;

        var trial = studio.Bus.Apply(new EditRequest([new RenameProject("One")]) { IsDryRun = true });
        var refused = studio.Bus.Apply(new EditRequest([new RenameProject(string.Empty)]) { IsDryRun = true });

        Assert.Equal(EditOutcome.WouldApply, trial.Outcome);
        Assert.Equal("One", trial.Project!.Name);
        Assert.Equal(before.Revision, trial.Revision);
        Assert.Equal(EditOutcome.Refused, refused.Outcome);
        Assert.Same(before, studio.State);
        Assert.Empty(studio.Told);
    }

    [Fact(Timeout = 15_000)]
    public async Task WhatChangesNothingIsNoStep()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken);
        var before = studio.State;

        Assert.Equal(EditOutcome.Unchanged, studio.Apply(new RenameProject(LotStart.Project.Name)).Outcome);
        Assert.Equal(EditOutcome.Unchanged, studio.Apply(new RenameProject("One"), new RenameProject(LotStart.Project.Name)).Outcome);
        Assert.Equal(EditOutcome.Unchanged, studio.Apply().Outcome);
        Assert.Same(before, studio.State);
        Assert.Empty(studio.Told);
    }

    [Fact(Timeout = 15_000)]
    public async Task WithNoProjectOpenNothingIsDone()
    {
        using var studio = Studio.Empty();

        Assert.Null(studio.Session.Current);
        Assert.Equal("SGS0013", studio.Apply(new RenameProject("One")).Refusal!.Code);
        Assert.Equal("SGS0013", studio.Bus.Undo().Refusal!.Code);
        Assert.Equal("SGS0013", studio.Bus.Redo().Refusal!.Code);
        await Assert.ThrowsAsync<InvalidOperationException>(() => studio.Session.SaveAsync("there", cancellationToken: TestContext.Current.CancellationToken));
        studio.Session.Close();
        Assert.Empty(studio.Told);
    }

    [Fact(Timeout = 15_000)]
    public async Task ItIsDirtyUntilItIsWhatWasSaved()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken);
        Assert.False(studio.State.IsDirty);

        studio.Apply(new RenameProject("One"));
        Assert.True(studio.State.IsDirty);
        studio.Bus.Undo();
        Assert.False(studio.State.IsDirty);
        studio.Bus.Redo();

        await studio.Session.SaveAsync(cancellationToken: TestContext.Current.CancellationToken);
        Assert.False(studio.State.IsDirty);
        Assert.Equal("One", studio.Store.Projects["sample"].Name);
        Assert.Equal(ProjectChangeKind.Saved, studio.Told[^1].Kind);

        // The steps are still there, and what was saved is now the one to compare with.
        studio.Bus.Undo();
        Assert.True(studio.State.IsDirty);

        // By what it says, and not by the way that led there.
        studio.Apply(new RenameProject("One"));
        Assert.False(studio.State.IsDirty);
    }

    [Fact(Timeout = 15_000)]
    public async Task ANewProjectHasNoPlaceUntilItIsSaved()
    {
        using var studio = Studio.Empty();
        var state = studio.Session.New("New");

        Assert.Equal((null, true), (state.Location, state.IsDirty));
        Assert.NotEqual(Guid.Empty, state.Project.Id);
        await Assert.ThrowsAsync<InvalidOperationException>(() => studio.Session.SaveAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => studio.Session.New(" "));

        await studio.Session.SaveAsync("there", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(("there", false), (studio.State.Location, studio.State.IsDirty));

        await studio.Session.SaveAsync("elsewhere", overwrite: true, TestContext.Current.CancellationToken);
        Assert.Equal("elsewhere", studio.State.Location);
        Assert.Equal([("there", null, false), ("elsewhere", "there", true)], studio.Store.Saves.Select(save => (save.Location, save.Stamp?.Location, save.Overwrite)));
    }

    [Fact(Timeout = 15_000)]
    public async Task WhatIsChangedWhileItIsBeingSavedIsNotSavedYet()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken);
        studio.Apply(new RenameProject("One"));
        studio.Store.Meanwhile = () =>
        {
            Assert.Equal(EditOutcome.Applied, studio.Apply(new RenameProject("Two")).Outcome);
            return Task.CompletedTask;
        };

        await studio.Session.SaveAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("One", studio.Store.Projects["sample"].Name);
        Assert.Equal(("Two", true), (studio.State.Project.Name, studio.State.IsDirty));
    }

    [Fact(Timeout = 15_000)]
    public async Task ASaveThatFailsLeavesItDirty()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken);
        studio.Apply(new RenameProject("One"));
        studio.Store.Meanwhile = () => throw new IOException("The disk is full.");

        await Assert.ThrowsAsync<IOException>(() => studio.Session.SaveAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.True(studio.State.IsDirty);

        studio.Store.Meanwhile = () => Task.CompletedTask;
        await studio.Session.SaveAsync(cancellationToken: TestContext.Current.CancellationToken);
        Assert.False(studio.State.IsDirty);
    }

    [Fact(Timeout = 15_000)]
    public async Task ASaveOfOneProjectSaysNothingOfTheNext()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken);
        studio.Store.Meanwhile = () =>
        {
            studio.Session.New("Next");
            return Task.CompletedTask;
        };

        await studio.Session.SaveAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal((null, true), (studio.State.Location, studio.State.IsDirty));
        Assert.DoesNotContain(studio.Told, change => change.Kind == ProjectChangeKind.Saved);
    }

    [Fact(Timeout = 15_000)]
    public async Task WhatWasOpenStaysOpenWhenAnotherCannotBeRead()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken);
        var before = studio.State;

        await Assert.ThrowsAsync<ProjectFormatException>(() => studio.Session.OpenAsync("nowhere", TestContext.Current.CancellationToken));

        Assert.Same(before, studio.State);
    }

    [Fact(Timeout = 15_000)]
    public async Task AnotherProjectBeginsWithNoSteps()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken);
        studio.Apply(new RenameProject("One"));
        await studio.Session.OpenAsync("sample", TestContext.Current.CancellationToken);

        Assert.Empty(studio.State.Undo);
        Assert.Equal("SGS0012", studio.Bus.Undo().Refusal!.Code);

        studio.Session.Close();
        Assert.Null(studio.Session.Current);
        Assert.Equal((ProjectChangeKind.Closed, null), (studio.Told[^1].Kind, studio.Told[^1].After));
    }

    [Fact(Timeout = 15_000)]
    public async Task SomebodyWhoThrowsDoesNotSpoilTheChangeForTheOthers()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken);
        var told = 0;
        studio.Session.Changed += (_, _) => throw new InvalidOperationException("A window is broken.");
        studio.Session.Changed += (_, _) => told++;

        Assert.Equal(EditOutcome.Applied, studio.Apply(new RenameProject("One")).Outcome);
        Assert.Equal(EditOutcome.Applied, studio.Apply(new RenameProject("Two")).Outcome);

        Assert.Equal(2, told);
        Assert.Equal(["A window is broken.", "A window is broken."], studio.Log.Select(line => line.Exception!.Message));
    }

    [Fact(Timeout = 15_000)]
    public async Task WhoeverChangesItWhenToldIsToldInOrderToo()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken);
        var last = new List<string>();
        studio.Session.Changed += (_, change) =>
        {
            if (change.After!.Project.Name == "One")
            {
                studio.Apply(new RenameProject("Two"));
            }
        };
        studio.Session.Changed += (_, change) => last.Add(change.After!.Project.Name);

        studio.Apply(new RenameProject("One"));

        Assert.Equal(["One", "Two"], last);
    }

    [Fact(Timeout = 15_000)]
    public async Task ManyAtTheSameTimeAreOneAfterTheOther()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken);
        var first = studio.State.Revision;
        var told = new TaskCompletionSource();
        studio.Session.Changed += (_, change) =>
        {
            if (change.After!.Revision == first + 400)
            {
                told.SetResult();
            }
        };

        await Task.WhenAll(Enumerable.Range(0, 8).Select(worker => Task.Run(
            () =>
            {
                for (var count = 0; count < 50; count++)
                {
                    Assert.Equal(EditOutcome.Applied, studio.Apply(new AddNode(LotStart.Scenario, Step($"n-{worker}-{count}", "check.log"))).Outcome);
                }
            },
            TestContext.Current.CancellationToken)));

        // Whoever was last may have left the telling to another, so the last word can still be on its way.
        await told.Task;

        Assert.Equal(first + 400, studio.State.Revision);
        Assert.Equal(LotStart.Project.Scenarios[0].Nodes.Count + 400, studio.Scenario.Nodes.Count);
        Assert.Equal(Enumerable.Range(1, 400).Select(step => first + step), studio.Told.Select(change => change.After!.Revision));
        Assert.All(studio.Told, change => Assert.Equal(change.Before!.Revision + 1, change.After!.Revision));
    }

    [Fact(Timeout = 15_000)]
    public async Task WhatIsWrongIsSaidWithTheState()
    {
        using var studio = await Studio.OpenAsync(TestContext.Current.CancellationToken);
        Assert.Empty(studio.State.Issues);

        studio.Apply(new RemoveEndpoint(Etcher));

        Assert.Contains(studio.State.Issues, issue => issue.Code == "SGS2005");
        Assert.Same(studio.State.Issues, studio.State.Issues);
        Assert.Empty(studio.Told[0].Before!.Issues);
    }
}
