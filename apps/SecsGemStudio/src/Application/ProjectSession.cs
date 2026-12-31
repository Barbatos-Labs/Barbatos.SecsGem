// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Immutable;
using System.Globalization;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Customers;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Validation;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGemStudio.Editing;

/// <summary>The open project, and the one way to change it.</summary>
/// <param name="store">Where projects are kept.</param>
/// <param name="catalog">The kinds of node there are.</param>
/// <param name="validator">What finds out what is wrong.</param>
/// <param name="logger">Where it says that somebody it told of a change threw.</param>
internal sealed partial class ProjectSession(
    IProjectStore store,
    NodeCatalog catalog,
    ProjectValidator validator,
    ILogger<ProjectSession>? logger = null) : IProjectSession, IProjectCommandBus
{
    /// <summary>How many steps can be taken back.</summary>
    internal const int MostSteps = 500;

    private readonly ILogger _logger = logger ?? NullLogger<ProjectSession>.Instance;
    private readonly Lock _gate = new();
    private readonly SemaphoreSlim _files = new(1, 1);
    private readonly Queue<ProjectChangedEventArgs> _untold = new();

    private volatile ProjectState? _current;
    private Document? _document;
    private long _revision;
    private bool _isTelling;

    /// <inheritdoc/>
    public event EventHandler<ProjectChangedEventArgs>? Changed;

    /// <inheritdoc/>
    public ProjectState? Current => _current;

    /// <inheritdoc/>
    public ProjectState New(string name)
    {
        if (!SimulationProject.IsName(name))
        {
            throw new ArgumentException(IssueKinds.BadName.At(IssueLocation.Project, ("name", name)).Message, nameof(name));
        }

        return Begin(new Document(new SimulationProject { Id = Guid.NewGuid(), Name = name }));
    }

    /// <inheritdoc/>
    public ProjectState New(SimulationProject sample)
    {
        ArgumentNullException.ThrowIfNull(sample);
        return Begin(new Document(sample with { Id = Guid.NewGuid() }));
    }

    /// <inheritdoc/>
    public async Task<ProjectState> OpenAsync(string location, CancellationToken cancellationToken = default)
    {
        StoredProject stored;
        await _files.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            stored = await store.LoadAsync(location, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _files.Release();
        }

        return Begin(new Document(stored.Project) { Saved = stored.Project, Stamp = stored.Stamp });
    }

    /// <inheritdoc/>
    public async Task SaveAsync(string? location = null, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        await _files.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            Document document;
            SimulationProject project;

            lock (_gate)
            {
                document = _document ?? throw new InvalidOperationException(IssueKinds.NoProject.Text);
                project = document.Project;
            }

            var target = location ?? document.Stamp?.Location ?? throw new InvalidOperationException("The project was never saved, so it has to be said where.");

            // Not under the lock: somebody goes on working while a slow disk takes its time, and what they
            // change meanwhile is not saved yet.
            var stamp = await store.SaveAsync(project, target, document.Stamp, overwrite, cancellationToken).ConfigureAwait(false);

            lock (_gate)
            {
                document.Saved = project;
                document.Stamp = stamp;

                if (_document == document)
                {
                    Publish(ProjectChangeKind.Saved, step: null, isAnother: false);
                }
            }
        }
        finally
        {
            _files.Release();
        }

        Tell();
    }

    /// <inheritdoc/>
    public void Close()
    {
        lock (_gate)
        {
            if (_document is null)
            {
                return;
            }

            _document = null;
            Publish(ProjectChangeKind.Closed, step: null, isAnother: true);
        }

        Tell();
    }

    /// <inheritdoc/>
    public EditResult Apply(EditRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        EditResult result;

        lock (_gate)
        {
            result = ApplyLocked(request);
        }

        Tell();
        return result;
    }

    /// <inheritdoc/>
    public EditResult Undo() => Step(ProjectChangeKind.Undone, "undo");

    /// <inheritdoc/>
    public EditResult Redo() => Step(ProjectChangeKind.Redone, "do again");

    private EditResult ApplyLocked(EditRequest request)
    {
        if (_document is not { } document)
        {
            return Refuse(IssueKinds.NoProject.At(IssueLocation.Project));
        }

        if (request.BaseRevision is { } expected && expected != _revision)
        {
            return Refuse(IssueKinds.Stale.At(
                IssueLocation.Project,
                ("current", _revision.ToString(CultureInfo.InvariantCulture)),
                ("expected", expected.ToString(CultureInfo.InvariantCulture))));
        }

        var before = document.Project;
        var after = before;

        for (var index = 0; index < request.Edits.Count; index++)
        {
            var step = request.Customer is { } customer
                ? CustomerEditor.Apply(after, customer, request.Edits[index], catalog)
                : ProjectEditor.Apply(after, request.Edits[index], catalog);

            if (step.Project is null)
            {
                return Refuse(step.Refusal!, index);
            }

            after = step.Project;
        }

        if (after == before)
        {
            return Result(EditOutcome.Unchanged, Shown(before));
        }

        if (request.IsDryRun)
        {
            return Result(EditOutcome.WouldApply, Shown(after));
        }

        var entry = new HistoryEntry(request.Label, request.Origin, before, after);
        document.Project = after;
        document.Undo = document.Undo.Insert(0, entry);
        document.Redo = [];

        if (document.Undo.Count > MostSteps)
        {
            document.Undo = document.Undo.RemoveAt(MostSteps);
        }

        Publish(ProjectChangeKind.Edited, entry, isAnother: true);
        return Result(EditOutcome.Applied, Shown(after));

        // Whoever changed what a customer has wants to see that.
        SimulationProject Shown(SimulationProject project)
            => request.Customer is { } id && project.FindCustomer(id) is { } customer ? project.For(customer, catalog) : project;
    }

    private EditResult Step(ProjectChangeKind kind, string what)
    {
        EditResult result;

        lock (_gate)
        {
            if (_document is not { } document)
            {
                return Refuse(IssueKinds.NoProject.At(IssueLocation.Project));
            }

            var isUndo = kind == ProjectChangeKind.Undone;
            var from = isUndo ? document.Undo : document.Redo;

            if (from.IsEmpty)
            {
                return Refuse(IssueKinds.NothingLeft.At(IssueLocation.Project, ("what", what)));
            }

            var entry = from[0];
            document.Project = isUndo ? entry.Before : entry.After;
            document.Undo = isUndo ? document.Undo.RemoveAt(0) : document.Undo.Insert(0, entry);
            document.Redo = isUndo ? document.Redo.Insert(0, entry) : document.Redo.RemoveAt(0);

            Publish(kind, entry, isAnother: true);
            result = Result(EditOutcome.Applied, document.Project);
        }

        Tell();
        return result;
    }

    private ProjectState Begin(Document document)
    {
        ProjectState state;

        lock (_gate)
        {
            _document = document;
            state = Publish(ProjectChangeKind.Opened, step: null, isAnother: true)!;
        }

        Tell();
        return state;
    }

    private EditResult Refuse(Issue refusal, int? edit = null)
        => Result(EditOutcome.Refused, _document?.Project) with { Refusal = refusal, RefusedEdit = edit };

    private EditResult Result(EditOutcome outcome, SimulationProject? project)
        => new() { Outcome = outcome, Revision = _revision, Project = project };

    /// <summary>Makes the state that everybody sees, and notes that they are to be told. Under the lock.</summary>
    private ProjectState? Publish(ProjectChangeKind kind, HistoryEntry? step, bool isAnother)
    {
        if (isAnother)
        {
            _revision++;
        }

        var before = _current;

        _current = _document is not { } document ? null : new ProjectState(document.Project, _revision, validator.Validate, (project, customer) => project.For(customer, catalog))
        {
            Location = document.Stamp?.Location,
            IsDirty = !ReferenceEquals(document.Project, document.Saved) && document.Project != document.Saved,
            Undo = document.Undo,
            Redo = document.Redo,
        };

        _untold.Enqueue(new ProjectChangedEventArgs(kind, before, _current, step));
        return _current;
    }

    /// <summary>
    /// Tells of what nobody was told of yet, without the lock. One thread at a time does it, for all: whoever
    /// comes while another is telling leaves the change to that one, and so does somebody who changes the
    /// project while being told. That is what keeps the order, for everybody who listens.
    /// </summary>
    private void Tell()
    {
        while (true)
        {
            ProjectChangedEventArgs? change;

            lock (_gate)
            {
                if (_isTelling || !_untold.TryDequeue(out change))
                {
                    return;
                }

                _isTelling = true;
            }

            foreach (var listener in Changed?.GetInvocationList() ?? [])
            {
                try
                {
                    ((EventHandler<ProjectChangedEventArgs>)listener)(this, change);
                }
                catch (Exception exception)
                {
                    // The change is made. Whoever made it is not to hear that it failed because a window did.
                    LogListenerThrew(exception, change.Kind);
                }
            }

            lock (_gate)
            {
                _isTelling = false;
            }
        }
    }

    [LoggerMessage(LogLevel.Error, "A listener threw when it was told that the project was {Kind}")]
    private partial void LogListenerThrew(Exception exception, ProjectChangeKind kind);

    /// <summary>What is open, and what was saved of it.</summary>
    private sealed class Document(SimulationProject project)
    {
        public SimulationProject Project { get; set; } = project;

        public SimulationProject? Saved { get; set; }

        public ProjectStamp? Stamp { get; set; }

        public ImmutableList<HistoryEntry> Undo { get; set; } = [];

        public ImmutableList<HistoryEntry> Redo { get; set; } = [];
    }
}
