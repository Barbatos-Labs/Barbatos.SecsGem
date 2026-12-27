// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Persistence;
using Barbatos.SecsGemStudio.Tests;
using Microsoft.Extensions.DependencyInjection;

namespace Barbatos.SecsGemStudio.IntegrationTests;

/// <summary>A project from its first day on, with everything that is real in it.</summary>
public sealed class ProjectLifeTests
{
    /// <summary>What a user does until the sample is there, one step after the other.</summary>
    private static IEnumerable<EditRequest> Steps()
    {
        var sample = LotStart.Project;
        var scenario = sample.Scenarios[0];

        yield return One(new RenameProject(sample.Name));

        foreach (var endpoint in sample.Endpoints)
        {
            yield return One(new AddEndpoint(endpoint));
        }

        yield return One(new AddLink(sample.Links[0]));
        yield return One(new PutMessage(sample.Messages[0]));
        yield return One(new AddScenario(scenario.Id, scenario.Name));
        yield return One(new SetVariables(scenario.Id, scenario.Variables));

        foreach (var node in scenario.Nodes)
        {
            yield return One(new AddNode(scenario.Id, node));
        }

        foreach (var edge in scenario.Edges)
        {
            yield return One(new Connect(scenario.Id, edge));
        }

        yield return One(new PutGroup(scenario.Id, scenario.Groups[0]));

        static EditRequest One(ProjectEdit edit) => new([edit]) { Label = edit.GetType().Name };
    }

    [Fact(Timeout = 30_000)]
    public async Task AProjectIsMadeChangedTakenBackSavedAndOpenedAgain()
    {
        var token = TestContext.Current.CancellationToken;
        using var folder = new TemporaryFolder();
        var place = folder["Fab12.sgs"];
        SimulationProject made;

        await using (var studio = Start())
        {
            var session = studio.GetRequiredService<IProjectSession>();
            var bus = studio.GetRequiredService<IProjectCommandBus>();
            session.New("New");
            var steps = new List<SimulationProject> { session.Current!.Project };

            foreach (var step in Steps())
            {
                var result = bus.Apply(step);
                Assert.True(result.Outcome == EditOutcome.Applied, $"{step.Label}: {result.Refusal}");
                steps.Add(result.Project!);
            }

            made = session.Current.Project;
            Assert.Equal(LotStart.Project with { Id = made.Id }, made);
            Assert.Empty(session.Current.Issues);

            // All the way back and forth again, and each step is exactly what it was.
            foreach (var before in steps.SkipLast(1).Reverse())
            {
                Assert.Same(before, bus.Undo().Project);
            }

            foreach (var after in steps.Skip(1))
            {
                Assert.Same(after, bus.Redo().Project);
            }

            await session.SaveAsync(place, cancellationToken: token);
            Assert.False(session.Current.IsDirty);
        }

        // Another day.
        await using (var studio = Start())
        {
            var session = studio.GetRequiredService<IProjectSession>();
            var bus = studio.GetRequiredService<IProjectCommandBus>();
            await session.OpenAsync(place, token);

            Assert.Equal(made, session.Current!.Project);
            Assert.Equal((false, place), (session.Current.IsDirty, session.Current.Location));

            Assert.Equal(EditOutcome.Applied, bus.Apply(new EditRequest([new RemoveEndpoint(LotStart.Etcher)])).Outcome);
            Assert.NotEmpty(session.Current.Issues);
            await session.SaveAsync(cancellationToken: token);
            Assert.False(File.Exists(folder["Fab12.sgs/equipment/etch-01.json"]));

            Assert.Equal(EditOutcome.Applied, bus.Undo().Outcome);
            Assert.True(session.Current.IsDirty);
            await session.SaveAsync(cancellationToken: token);
        }

        await using (var studio = Start())
        {
            Assert.Equal(made, (await studio.GetRequiredService<IProjectSession>().OpenAsync(place, token)).Project);
        }
    }

    [Fact(Timeout = 30_000)]
    public async Task TwoPeopleWithOneFolderAreToldOfEachOther()
    {
        var token = TestContext.Current.CancellationToken;
        using var folder = new TemporaryFolder();
        await using var one = Start();
        await using var other = Start();
        var first = one.GetRequiredService<IProjectSession>();
        var second = other.GetRequiredService<IProjectSession>();

        first.New("Shared");
        await first.SaveAsync(folder.Path, cancellationToken: token);
        await second.OpenAsync(folder.Path, token);

        one.GetRequiredService<IProjectCommandBus>().Apply(new EditRequest([new RenameProject("First")]));
        other.GetRequiredService<IProjectCommandBus>().Apply(new EditRequest([new RenameProject("Second")]));
        await first.SaveAsync(cancellationToken: token);

        Assert.Equal(["project.json"], (await Assert.ThrowsAsync<ProjectConflictException>(() => second.SaveAsync(cancellationToken: token))).Files);
        Assert.True(second.Current!.IsDirty);
        Assert.Equal("First", (await first.OpenAsync(folder.Path, token)).Project.Name);

        await second.SaveAsync(overwrite: true, cancellationToken: token);
        Assert.Equal("Second", (await first.OpenAsync(folder.Path, token)).Project.Name);
    }

    private static ServiceProvider Start() => new ServiceCollection()
        .AddStudioEditing()
        .AddStudioPersistence()
        .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
}
