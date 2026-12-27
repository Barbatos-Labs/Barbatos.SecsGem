// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Diagnostics.CodeAnalysis;
using Barbatos.SecsGem.ControlJobs.Internal;
using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.ControlJobs;

/// <summary>E94's control jobs as stream 14 objects: created, read, changed and deleted.</summary>
/// <remarks>
/// <para>
/// Everything but commanding one, which is <c>S16F27</c>. See <see cref="ControlJobEquipment"/>.
/// </para>
/// <para>
/// <strong>What a host can and cannot do.</strong> It creates a job, changes what a job is for until it runs, and
/// deletes it once it is over. It cannot assign <c>State</c>: a job that a host declared <c>Executing</c>
/// without the machine starting it would be a lie told in an attribute. Every change goes through
/// <see cref="ControlJobManager"/>, and what it refuses is the error the host is given.
/// </para>
/// <para>
/// <strong>On provenance.</strong> The attributes, their shapes, their codes and which of them a host may
/// set are what the manuals of two equipment suites print, which agree but for one letter: one of them
/// writes <c>MtrlOutbyStatus</c>. Neither is SEMI E94.
/// <c>Completion</c> is this library's own. The two attributes about the process jobs, <c>CurrentPRJob</c>
/// and <c>PRJobStatusList</c>, are there for a machine that sets
/// <see cref="ControlJobManager.ProcessJobStatus"/>, because this package has no process jobs.
/// </para>
/// </remarks>
public sealed class ControlJobObjectProvider : IObjectProvider
{
    /// <summary>The object type a control job is - E94's own name for it.</summary>
    public const string ControlJobType = "ControlJob";

    private static readonly string[] AttributeNames =
    [
        ControlJobAttributes.State,
        ControlJobAttributes.Completion,
        ControlJobAttributes.StartMethod,
        ControlJobAttributes.Processing,
        ControlJobAttributes.Carriers,
        ControlJobAttributes.ProcessOrder,
        ControlJobAttributes.MaterialOutput,
        ControlJobAttributes.MaterialOutputByStatus,
        ControlJobAttributes.PauseEvent,
        ControlJobAttributes.DataCollectionPlan,
    ];

    // The machine's own two come first, then the one a host says once.
    private static readonly string[] CreatableNames = AttributeNames[2..];
    private static readonly string[] SettableNames = AttributeNames[3..];

    // Read only, and only where the machine says what becomes of its process jobs.
    private static readonly string[] AllNames =
    [
        .. AttributeNames,
        ControlJobAttributes.CurrentProcessJobs,
        ControlJobAttributes.ProcessJobStates,
    ];

    private readonly ControlJobManager _manager;
    private int _created;

    /// <summary>Exposes a manager's control jobs as objects.</summary>
    /// <param name="manager">The state machine.</param>
    /// <exception cref="ArgumentNullException"><paramref name="manager"/> is <see langword="null"/>.</exception>
    public ControlJobObjectProvider(ControlJobManager manager)
        => _manager = manager ?? throw new ArgumentNullException(nameof(manager));

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<string>> GetObjectTypesAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult<IReadOnlyList<string>>([ControlJobType]);
    }

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<string>> GetAttributeNamesAsync(string objectType, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(objectType);
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult<IReadOnlyList<string>>(objectType == ControlJobType ? Names : []);
    }

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<string>> GetInstancesAsync(string objectType, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(objectType);
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult<IReadOnlyList<string>>(
            objectType == ControlJobType ? [.. _manager.Jobs.Select(static job => job.ControlJobId)] : []);
    }

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<ObjectAttribute>?> ReadAsync(
        ObjectName name,
        IReadOnlyList<string> attributes,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(attributes);
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult(name.ObjectType == ControlJobType && _manager.Find(name.ObjectId) is { } job
            ? Collect(attributes, _manager.ProcessJobStatus is { } status
                ? attribute => ControlJobAttributes.Write(job, attribute, status)
                : attribute => ControlJobAttributes.Write(job, attribute))
            : null);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// What the job is for, while <see cref="ControlJobManager.Describe"/> takes it, which is mostly until it
    /// runs. Its state and how it ended are the machine's, and who starts it is said once, when it is created.
    /// </remarks>
    public ValueTask<IReadOnlyList<ServiceError>> WriteAsync(
        ObjectName name,
        IReadOnlyList<ObjectAttribute> attributes,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Through the manager rather than onto the field, so a job that is running refuses the edit
        // here as it would anywhere else - and in one call, so it is taken whole.
        return ValueTask.FromResult(TryRead(attributes, SettableNames, out var properties, out var errors)
            ? Errors(_manager.Describe(name.ObjectId, properties))
            : errors);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The job starts <see cref="ControlJobState.Queued"/>. It has to name the process jobs it runs, in
    /// <c>ProcessingCtrlSpec</c>; the rest has defaults. A host that gives no <c>ObjID</c> gets a job the
    /// machine has named, and the reply says what it is called.
    /// </remarks>
    public ValueTask<ObjectCreateResult> CreateAsync(ObjectCreateRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        if (!TryRead(request.Attributes, CreatableNames, out var properties, out var errors))
        {
            // A job without the carrier or the start method the host asked for is not the job it asked for.
            return ValueTask.FromResult(ObjectCreateResult.Refused([.. errors]));
        }

        if (properties.Processing is null)
        {
            return ValueTask.FromResult(ObjectCreateResult.Refused(new ServiceError(
                ServiceErrorCodes.InsufficientParameters,
                $"a control job needs the process jobs it runs, in {ControlJobAttributes.Processing}")));
        }

        var controlJobId = request.ObjectId ?? NextId();
        var result = _manager.Create(controlJobId, properties);

        return ValueTask.FromResult(result.Error is { } error
            ? ObjectCreateResult.Refused(error)
            : ObjectCreateResult.Created(controlJobId));
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Only a finished job, the manager's rule: deleting a running one would leave its material with nothing
    /// accounting for it. A host that wants it gone sooner aborts, stops or cancels it first. The attributes
    /// sent with it are what the host says the job is, and object services has compared them by now.
    /// </remarks>
    public ValueTask<IReadOnlyList<ServiceError>> DeleteAsync(
        ObjectName name,
        IReadOnlyList<ObjectAttribute> attributes,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult(Errors(_manager.Delete(name.ObjectId)));
    }

    private string[] Names => _manager.ProcessJobStatus is null ? AttributeNames : AllNames;

    private string NextId()
    {
        string name;

        do
        {
            name = $"{ControlJobType}{Interlocked.Increment(ref _created)}";
        }
        while (_manager.Find(name) is not null);

        return name;
    }

    private static IReadOnlyList<ServiceError> Errors(ControlJobResult result)
        => result.Error is { } error ? [error] : [];

    private static IReadOnlyList<ObjectAttribute> Collect(IReadOnlyList<string> names, Func<string, SecsItem?> read)
    {
        List<ObjectAttribute> attributes = new(names.Count);

        foreach (var name in names)
        {
            if (read(name) is { } value)
            {
                attributes.Add(new ObjectAttribute { Name = name, Value = value });
            }
        }

        return attributes;
    }

    /// <summary>Reads what a job is for, every name and every value of it before anything is done.</summary>
    private bool TryRead(
        IReadOnlyList<ObjectAttribute> attributes,
        string[] settable,
        [NotNullWhen(true)] out ControlJobProperties? properties,
        out IReadOnlyList<ServiceError> errors)
    {
        properties = null;
        errors = ObjectErrors.NotSettable(ControlJobType, attributes, Names, settable);

        if (errors.Count > 0)
        {
            return false;
        }

        if (!ControlJobAttributes.TryRead(attributes, out properties, out var unreadable))
        {
            errors = [ObjectErrors.InvalidValue(unreadable)];
            return false;
        }

        return true;
    }
}
