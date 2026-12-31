// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGemStudio.Presentation.Finding;
using Barbatos.SecsGemStudio.Presentation.Updating;

namespace Barbatos.SecsGemStudio.Presentation.UnitTests;

/// <summary>Which version this is, and how somebody gets another. The Studio of the tests is 1.2.3.</summary>
public sealed class VersionsTests
{
    private static readonly TimeSpan Hour = TimeSpan.FromHours(1);

    [Fact(Timeout = 15_000)]
    public Task WhoeverOpensItSeesWhatIsNew() => Desk.EmptyAsync(async desk =>
    {
        var versions = desk.Get<VersionsViewModel>();
        Assert.Equal(("v1.2.3", false, "You have version 1.2.3."), (versions.Name, versions.HasNewer, versions.StateText));
        Assert.Equal([("v1.2.3", true, false)], versions.All.Select(line => (line.Name, line.IsThis, line.IsNewer)));
        Assert.True(versions.IsWithoutNotes);
        Assert.False(versions.ShowPageCommand.CanExecute(null));

        desk.Releases.Publish("1.2.3", "The one that you have.");
        desk.Releases.Publish("1.10.0", "Lots, and **carriers**.");
        await versions.OpenCommand.ExecuteAsync(null);

        Assert.Equal((true, true, VersionsState.Newer), (versions.IsOpen, versions.HasNewer, versions.State));
        Assert.Equal([("v1.10.0", false, true), ("v1.2.3", true, false)], versions.All.Select(line => (line.Name, line.IsThis, line.IsNewer)));
        Assert.Equal(("Studio 1.10.0", "1/15/2027", "Update to 1.10.0", "Version 1.10.0 is there."), (versions.Title, versions.Selected!.Date, versions.UpdateText, versions.StateText));
        Assert.Equal(["Lots, and ", "carriers", "."], Assert.Single(versions.Notes).Parts.Select(part => part.Text));

        versions.Selected = versions.All[1];
        Assert.Equal("The one that you have.", Assert.Single(Assert.Single(versions.Notes).Parts).Text);
        versions.ShowPageCommand.Execute(null);
        Assert.Equal(["https://example.org/1.2.3"], desk.Installer.Pages);

        // Whoever looks again right away sees the same, and nobody is asked. After a while it could be another.
        versions.CloseCommand.Execute(null);
        await versions.OpenCommand.ExecuteAsync(null);
        Assert.Equal(1, desk.Releases.Questions);
        desk.Time.Advance(TimeSpan.FromMinutes(11));
        await versions.OpenCommand.ExecuteAsync(null);
        Assert.Equal(2, desk.Releases.Questions);
    });

    [Fact(Timeout = 15_000)]
    public Task ItAsksByItselfOnceADay() => Desk.EmptyAsync(async desk =>
    {
        desk.Releases.Publish("2.0.0");
        var versions = desk.Get<VersionsViewModel>();
        desk.Time.Advance(3 * Hour);
        Assert.Equal(0, desk.Releases.Questions);

        versions.Start();
        await After(TimeSpan.FromSeconds(8));
        Assert.Equal((1, false, true, "2.0.0"), (desk.Releases.Questions, versions.IsOpen, versions.HasNewer, desk.Settings.NewestVersion));
        Assert.Equal("Version 2.0.0 is there. Click to see what is new in it.", versions.Tip);

        for (var hour = 0; hour < 23; hour++)
        {
            await After(Hour);
        }

        Assert.Equal(1, desk.Releases.Questions);
        await After(Hour);
        Assert.Equal(2, desk.Releases.Questions);

        // Somebody does not want that.
        versions.AsksByItself = false;
        Assert.False(desk.Settings.AsksForVersions);
        await After(TimeSpan.FromDays(3));
        Assert.Equal(2, desk.Releases.Questions);
        await versions.AskCommand.ExecuteAsync(null);
        Assert.Equal(3, desk.Releases.Questions);

        Task After(TimeSpan time) => Later(desk, time);
    });

    /// <summary>Studio was closed in the meantime, or the clock of the computer was wrong.</summary>
    [Theory(Timeout = 15_000)]
    [InlineData(-23, 0)]
    [InlineData(-25, 1)]
    [InlineData(48, 1)]
    public Task ItRemembersWhenItAsked(int hoursAgo, int questions) => Desk.EmptyAsync(async desk =>
    {
        desk.Settings.VersionsAskedAt = desk.Time.GetUtcNow() + TimeSpan.FromHours(hoursAgo);

        desk.Get<VersionsViewModel>().Start();
        await Later(desk, TimeSpan.FromSeconds(8));

        Assert.Equal(questions, desk.Releases.Questions);
    });

    [Fact(Timeout = 15_000)]
    public Task WithoutANetworkItSaysNothingAndTriesLater() => Desk.EmptyAsync(async desk =>
    {
        desk.Releases.Problem = ReleasesProblem.NotReached;
        var versions = desk.Get<VersionsViewModel>();
        versions.Start();
        await Later(desk, TimeSpan.FromSeconds(8));

        Assert.Equal((1, VersionsState.NotAsked, false, null), (desk.Releases.Questions, versions.State, versions.IsTrouble, desk.Settings.VersionsAskedAt));
        await Later(desk, Hour);
        Assert.Equal(2, desk.Releases.Questions);

        // Somebody who wants to know is told.
        await versions.OpenCommand.ExecuteAsync(null);
        Assert.Equal(("GitHub cannot be reached. Studio works without it.", true), (versions.StateText, versions.IsTrouble));

        // GitHub has answered, if only to say no. That was the question of the day.
        desk.Releases.Problem = ReleasesProblem.Refused;
        await Later(desk, Hour);
        await Later(desk, Hour);
        Assert.Equal((4, desk.Time.GetUtcNow() - Hour), (desk.Releases.Questions, desk.Settings.VersionsAskedAt));
    });

    /// <summary>The mark is there from the start, as long as it is true.</summary>
    [Theory(Timeout = 15_000)]
    [InlineData("1.3.0", true)]
    [InlineData("1.2.3", false)]
    [InlineData("1.2.0", false)]
    [InlineData("what", false)]
    [InlineData(null, false)]
    public Task WhatItHasHeardOfIsKept(string? newest, bool isNewer) => Desk.EmptyAsync(desk =>
    {
        desk.Settings.NewestVersion = newest;
        var versions = desk.Get<VersionsViewModel>();

        // What it is called is all that is known. It cannot be had before somebody was asked where it is.
        Assert.Equal((isNewer, false), (versions.HasNewer, versions.CanUpdate));
        return Task.CompletedTask;
    });

    [Fact(Timeout = 15_000)]
    public Task ANewerOneIsFetchedAndInstalled() => Desk.SampleAsync(async desk =>
    {
        var (arrival, work) = (new TaskCompletionSource(), new TaskCompletionSource());
        (desk.Releases.Arrival, desk.Installer.Work) = (arrival.Task, work.Task);
        desk.Releases.Publish("2.0.0");
        var versions = desk.Get<VersionsViewModel>();
        await versions.OpenCommand.ExecuteAsync(null);

        var update = versions.UpdateCommand.ExecuteAsync(null);
        Assert.Equal((VersionsState.Fetching, true, "Fetching version 2.0.0: 25%"), (versions.State, versions.IsFetching, versions.StateText.Replace(" %", "%", StringComparison.Ordinal)));
        Assert.False(versions.AskCommand.CanExecute(null));
        Assert.Empty(desk.Installer.Installed);

        arrival.SetResult();
        await Desk.UntilAsync(() => versions.State == VersionsState.Installing);
        Assert.Equal([("here/2.0.0.exe", "ab", null)], desk.Installer.Installed);

        // It should have closed Studio, and has not.
        work.SetResult();
        await update;
        Assert.Equal((VersionsState.NotInstalled, true, true), (versions.State, versions.IsTrouble, versions.UpdateCommand.CanExecute(null)));
    });

    /// <summary>Nobody loses what they have not saved, and nobody is asked in the middle of something else.</summary>
    [Fact(Timeout = 15_000)]
    public Task TheProjectComesFirst() => Desk.SampleAsync(async desk =>
    {
        desk.Releases.Publish("2.0.0");
        var versions = desk.Get<VersionsViewModel>();
        await versions.OpenCommand.ExecuteAsync(null);
        desk.Graph.AddNote(default);
        Assert.True(desk.Shell.HasSomethingToLose);

        desk.Dialogs.Answer = SaveAnswer.Cancel;
        await versions.UpdateCommand.ExecuteAsync(null);
        Assert.Equal((VersionsState.Fetched, 0), (versions.State, desk.Installer.Installed.Count));

        var asked = desk.Dialogs.Asked.Count;
        var arrival = new TaskCompletionSource();
        desk.Releases.Arrival = arrival.Task;
        desk.Dialogs.Answer = SaveAnswer.Discard;
        var update = versions.UpdateCommand.ExecuteAsync(null);
        versions.CloseCommand.Execute(null);
        arrival.SetResult();
        await update;
        Assert.Equal((VersionsState.Fetched, 0, asked), (versions.State, desk.Installer.Installed.Count, desk.Dialogs.Asked.Count));

        await versions.OpenCommand.ExecuteAsync(null);
        await versions.UpdateCommand.ExecuteAsync(null);
        Assert.Single(desk.Installer.Installed);
    });

    [Fact(Timeout = 15_000)]
    public Task WhatIsOnItsWayCanBeStopped() => Desk.EmptyAsync(async desk =>
    {
        desk.Releases.Arrival = new TaskCompletionSource().Task;
        desk.Releases.Publish("2.0.0");
        var versions = desk.Get<VersionsViewModel>();
        await versions.OpenCommand.ExecuteAsync(null);
        Assert.False(versions.StopCommand.CanExecute(null));

        var update = versions.UpdateCommand.ExecuteAsync(null);
        versions.StopCommand.Execute(null);
        await update;

        Assert.Equal((VersionsState.Newer, 0), (versions.State, desk.Installer.Installed.Count));
    });

    [Theory(Timeout = 15_000)]
    [InlineData(ReleasesProblem.NotTheSame, VersionsState.NotTheSame)]
    [InlineData(ReleasesProblem.NotReached, VersionsState.NotReached)]
    [InlineData(ReleasesProblem.Refused, VersionsState.Refused)]
    public Task WhatWentWrongIsSaid(ReleasesProblem problem, VersionsState state) => Desk.EmptyAsync(async desk =>
    {
        desk.Releases.Publish("2.0.0");
        var versions = desk.Get<VersionsViewModel>();
        await versions.OpenCommand.ExecuteAsync(null);

        desk.Releases.Problem = problem;
        await versions.UpdateCommand.ExecuteAsync(null);

        Assert.Equal((state, true, true, 0), (versions.State, versions.IsTrouble, versions.UpdateCommand.CanExecute(null), desk.Installer.Installed.Count));
    });

    /// <summary>A folder that somebody has unpacked is theirs to replace, and so is a version whose installer is not there yet.</summary>
    [Theory(Timeout = 15_000)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public Task WhatCannotBeInstalledHereHasAPage(bool canInstall, bool hasInstaller) => Desk.EmptyAsync(async desk =>
    {
        desk.Installer.CanInstall = canInstall;
        desk.Releases.Publish("2.0.0", hasInstaller: hasInstaller);
        var versions = desk.Get<VersionsViewModel>();
        await versions.OpenCommand.ExecuteAsync(null);

        Assert.Equal("Open its page", versions.UpdateText);
        await versions.UpdateCommand.ExecuteAsync(null);

        Assert.Equal(["https://example.org/2.0.0"], desk.Installer.Pages);
        Assert.Empty(desk.Releases.Fetched);
        Assert.Equal(VersionsState.Newer, versions.State);
    });

    [Fact(Timeout = 15_000)]
    public Task ItSpeaksTheLanguageOfTheReader() => Desk.EmptyAsync(async desk =>
    {
        desk.Releases.Publish("2.0.0", "<!-- en-US -->\nLots.\n<!-- vi-VN -->\nNhiều lô.");
        var versions = desk.Get<VersionsViewModel>();
        await versions.OpenCommand.ExecuteAsync(null);
        Assert.Equal("Lots.", versions.Notes[0].Parts[0].Text);

        desk.Texts.Culture = new CultureInfo("vi-VN");

        Assert.Equal(("Nhiều lô.", "Đã có phiên bản 2.0.0.", "Cập nhật lên 2.0.0", Day(2027, 1, 15)), (versions.Notes[0].Parts[0].Text, versions.StateText, versions.UpdateText, versions.All[0].Date));
    });

    /// <summary>On some days both write the date alike, and the notes are still in another language.</summary>
    [Fact(Timeout = 15_000)]
    public Task TheNotesChangeWithTheLanguageOnEveryDay() => Desk.EmptyAsync(async desk =>
    {
        desk.Releases.Publish("2.0.0", "<!-- en-US -->\nLots.\n<!-- vi-VN -->\nNhiều lô.");
        desk.Releases.All[0] = desk.Releases.All[0] with { Published = new DateTimeOffset(2027, 5, 5, 8, 0, 0, TimeSpan.Zero) };
        var versions = desk.Get<VersionsViewModel>();
        await versions.OpenCommand.ExecuteAsync(null);
        List<string?> told = [];
        versions.PropertyChanged += (_, e) => told.Add(e.PropertyName);

        desk.Texts.Culture = new CultureInfo("vi-VN");

        Assert.Equal(Day(2027, 5, 5), versions.All[0].Date);
        Assert.Contains(nameof(versions.Notes), told);
    });

    [Fact(Timeout = 15_000)]
    public Task TheFinderAndTheHelpKnowIt() => Desk.EmptyAsync(desk =>
    {
        var finder = desk.Get<FinderViewModel>();
        finder.OpenCommand.Execute(null);
        finder.Search = "versions of";
        Assert.Equal("Versions of SecsGemStudio", finder.Selected!.Title);
        Assert.Same(desk.Get<VersionsViewModel>(), desk.Get<Guides.HelpViewModel>().Versions);
        return Task.CompletedTask;
    });

    /// <summary>Writes a day as somebody in Vietnam reads it, for which Windows and Linux do not have the same way.</summary>
    private static string Day(int year, int month, int day) => new DateTime(year, month, day).ToString("d", new CultureInfo("vi-VN"));

    private static async Task Later(Desk desk, TimeSpan time)
    {
        desk.Time.Advance(time);

        // The clock tells the window, and the window asks and is answered.
        for (var turn = 0; turn < 5; turn++)
        {
            await Task.Yield();
        }
    }
}
