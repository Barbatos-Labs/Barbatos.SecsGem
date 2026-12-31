// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Tests;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGemStudio.Editing.UnitTests;

/// <summary>The application with the sample open in it, over a store that is a dictionary.</summary>
internal sealed class Studio : IDisposable
{
    private readonly ServiceProvider _services;

    private Studio()
    {
        _services = new ServiceCollection()
            .AddSingleton<IProjectStore>(Store)
            .AddSingleton(Log)
            .AddSingleton(typeof(ILogger<>), typeof(ListLogger<>))
            .AddStudioEditing()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        Session.Changed += (_, change) => Told.Add(change);
    }

    public DictionaryStore Store { get; } = new();

    public ConcurrentQueue<(string Message, Exception? Exception)> Log { get; } = new();

    public List<ProjectChangedEventArgs> Told { get; } = [];

    public IProjectSession Session => _services.GetRequiredService<IProjectSession>();

    public IProjectCommandBus Bus => _services.GetRequiredService<IProjectCommandBus>();

    public ProjectState State => Session.Current ?? throw new InvalidOperationException("No project is open.");

    public Scenario Scenario => State.Project.FindScenario(LotStart.Scenario)!;

    public static Studio Empty() => new();

    public static async Task<Studio> OpenAsync(CancellationToken cancellationToken, SimulationProject? project = null)
    {
        var studio = new Studio();
        studio.Store.Projects["sample"] = project ?? LotStart.Project;
        await studio.Session.OpenAsync("sample", cancellationToken);
        studio.Told.Clear();
        return studio;
    }

    public EditResult Apply(params ValueList<ProjectEdit> edits) => Bus.Apply(new EditRequest(edits));

    public void Dispose() => _services.Dispose();
}

internal sealed class DictionaryStore : IProjectStore
{
    public ConcurrentDictionary<string, SimulationProject> Projects { get; } = new();

    /// <summary>Gets or sets what happens while a project is being written.</summary>
    public Func<Task> Meanwhile { get; set; } = () => Task.CompletedTask;

    public List<(string Location, ProjectStamp? Stamp, bool Overwrite)> Saves { get; } = [];

    public Task<StoredProject> LoadAsync(string location, CancellationToken cancellationToken = default)
        => Projects.TryGetValue(location, out var project)
            ? Task.FromResult(new StoredProject(project, new Stamp(location)))
            : throw new ProjectFormatException([new FileProblem(location, "There is none.")]);

    public async Task<ProjectStamp> SaveAsync(SimulationProject project, string location, ProjectStamp? stamp, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        Saves.Add((location, stamp, overwrite));
        await Meanwhile();
        Projects[location] = project;
        return new Stamp(location);
    }

    private sealed class Stamp(string location) : ProjectStamp
    {
        public override string Location => location;
    }
}

internal sealed class ListLogger<T>(ConcurrentQueue<(string Message, Exception? Exception)> log) : ILogger<T>
{
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        => log.Enqueue((formatter(state, exception), exception));
}
