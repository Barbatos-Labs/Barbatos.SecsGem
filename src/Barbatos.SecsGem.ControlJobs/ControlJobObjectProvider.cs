// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.ControlJobs;

/// <summary>E94's control jobs as stream 14 objects: created, read, changed and deleted.</summary>
/// <remarks>
/// <para>
/// Everything but commanding one, which is <c>S16F27</c>. See <see cref="ControlJobEquipment"/>.
/// </para>
/// <para>
/// <strong>What a host can and cannot do.</strong> It creates a job, changes what a queued job is for, and
/// deletes it once it is over. It cannot assign <c>State</c>: a job that a host declared <c>Executing</c>
/// without the machine starting it would be a lie told in an attribute. Every change goes through
/// <see cref="ControlJobManager"/>, and what it refuses is the error the host is given.
/// </para>
/// <para>
/// <strong>On provenance.</strong> The attribute names are E94 as this library reads it: they are values and
/// not data items, so the catalogue does not settle them. A host discovers them with S14F7 rather than
/// assuming them.
/// </para>
/// </remarks>
public sealed class ControlJobObjectProvider : IObjectProvider
{
    /// <summary>The object type a control job is - E94's own name for it.</summary>
    public const string ControlJobType = "ControlJob";

    private static readonly string[] AttributeNames =
    [
        "State",
        "Completion",
        "CarrierInputSpec",
        "StartMethod",
        "ProcessOrderMgmt",
        "ProcessingCtrlSpec",
    ];

    private static readonly string[] SettableNames =
    [
        "CarrierInputSpec",
        "StartMethod",
        "ProcessOrderMgmt",
        "ProcessingCtrlSpec",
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

        return ValueTask.FromResult<IReadOnlyList<string>>(objectType == ControlJobType ? AttributeNames : []);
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
            ? Collect(attributes, attribute => Read(job, attribute))
            : null);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Four attributes are settable, and only while the job is <see cref="ControlJobState.Queued"/>: the
    /// material, who starts it, and the two strings that say how. Its state and how it ended are the
    /// machine's.
    /// </remarks>
    public ValueTask<IReadOnlyList<ServiceError>> WriteAsync(
        ObjectName name,
        IReadOnlyList<ObjectAttribute> attributes,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult(Write(name.ObjectId, attributes));
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The job starts <see cref="ControlJobState.Queued"/>. A host that gives no <c>ObjID</c> gets a job the
    /// machine has named, and the reply says what it is called.
    /// </remarks>
    public ValueTask<ObjectCreateResult> CreateAsync(ObjectCreateRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        if (!TryReadDescription(request.Attributes, out var description, out var errors))
        {
            // A job without the carrier or the start method the host asked for is not the job it asked for.
            return ValueTask.FromResult(ObjectCreateResult.Refused([.. errors]));
        }

        var controlJobId = request.ObjectId ?? NextId();
        var result = _manager.Create(
            controlJobId,
            description.Carriers,
            description.StartMethod ?? ControlJobStartMethod.Automatic,
            description.ProcessOrder ?? string.Empty,
            description.ProcessingSpecification ?? string.Empty);

        return ValueTask.FromResult(result.Error is { } error
            ? ObjectCreateResult.Refused(error)
            : ObjectCreateResult.Created(controlJobId));
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Only a finished job, the manager's rule: deleting a running one would leave its material with nothing
    /// accounting for it. A host that wants it gone sooner aborts, stops or cancels it first. The attributes
    /// sent with it mean nothing here and are not looked at.
    /// </remarks>
    public ValueTask<IReadOnlyList<ServiceError>> DeleteAsync(
        ObjectName name,
        IReadOnlyList<ObjectAttribute> attributes,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult(Errors(_manager.Delete(name.ObjectId)));
    }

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

    private static SecsItem? Read(ControlJob job, string name) => name switch
    {
        "State" => SecsItem.A(job.State.ToString()),

        // A job that has not ended says so with a zero-length item rather than with a word that
        // would read as an ending, which is the rule this library follows for every absent value.
        "Completion" => SecsItem.A(job.Completion?.ToString()),
        "CarrierInputSpec" => SecsItem.L(job.Carriers.Select(carrier => SecsItem.A(carrier))),
        "StartMethod" => SecsItem.A(job.StartMethod.ToString()),
        "ProcessOrderMgmt" => SecsItem.A(job.ProcessOrder),
        "ProcessingCtrlSpec" => SecsItem.A(job.ProcessingSpecification),
        _ => null,
    };

    private IReadOnlyList<ServiceError> Write(string controlJobId, IReadOnlyList<ObjectAttribute> attributes)
        => TryReadDescription(attributes, out var description, out var errors)

            // Through the manager rather than onto the field, so a job that has been selected refuses the edit
            // here as it would anywhere else - and in one call, so it is taken whole.
            ? Errors(_manager.Describe(
                controlJobId,
                description.Carriers,
                description.StartMethod,
                description.ProcessOrder,
                description.ProcessingSpecification))
            : errors;

    private readonly record struct Description(
        List<string>? Carriers,
        ControlJobStartMethod? StartMethod,
        string? ProcessOrder,
        string? ProcessingSpecification);

    /// <summary>Reads what a job is for, every name and every value of it before anything is done.</summary>
    private static bool TryReadDescription(
        IReadOnlyList<ObjectAttribute> attributes,
        out Description description,
        out IReadOnlyList<ServiceError> errors)
    {
        description = default;
        errors = ObjectErrors.NotSettable(ControlJobType, attributes, AttributeNames, SettableNames);

        if (errors.Count > 0)
        {
            return false;
        }

        foreach (var attribute in attributes)
        {
            bool read;

            switch (attribute.Name)
            {
                case "CarrierInputSpec":
                    read = TryReadCarriers(attribute.Value, out var carriers);
                    description = description with { Carriers = carriers };
                    break;

                case "StartMethod":
                    read = TryReadStartMethod(attribute.Value, out var startMethod);
                    description = description with { StartMethod = startMethod };
                    break;

                case "ProcessOrderMgmt":
                    read = TryReadText(attribute.Value, out var processOrder);
                    description = description with { ProcessOrder = processOrder };
                    break;

                default:
                    read = TryReadText(attribute.Value, out var processingSpecification);
                    description = description with { ProcessingSpecification = processingSpecification };
                    break;
            }

            if (!read)
            {
                errors = [ObjectErrors.InvalidValue(attribute.Name)];
                return false;
            }
        }

        return true;
    }

    /// <summary>Reads text that may be empty, refusing an item that is there and is not text.</summary>
    private static bool TryReadText(SecsItem item, out string? text)
    {
        text = item.Format.IsText() && item.Count > 0 ? item.GetString().TrimEnd() : string.Empty;

        return item.Count == 0 || item.Format.IsText();
    }

    /// <summary>Reads a carrier input specification from a list, or from a bare item.</summary>
    /// <returns><see langword="false"/> when an entry names no carrier this end can read.</returns>
    /// <remarks>
    /// Tolerant read: E94 says a list, and a host that sends one carrier as one item means one
    /// carrier. <strong>A list of n carriers is n</strong>: an entry that was not text, or was
    /// blank, used to be left out, and the shorter list is a job for less material than the host
    /// named. Only the host's own zero-length item is no carriers.
    /// </remarks>
    private static bool TryReadCarriers(SecsItem item, out List<string>? carriers)
    {
        carriers = new(item.Count);

        if (item.Count == 0)
        {
            return true;
        }

        foreach (var entry in item.IsList ? item.Items : [item])
        {
            if (!TryReadText(entry, out var carrier) || carrier is not { Length: > 0 })
            {
                return false;
            }

            carriers.Add(carrier);
        }

        return true;
    }

    /// <summary>Reads a start method from its name, or from a number.</summary>
    /// <remarks>
    /// Tolerant read again: the name is what this package writes, and a host that sends E94's
    /// code - 0 automatic, 1 host-initiated - is still understood. Anything else is not read, where
    /// it used to be <see cref="ControlJobStartMethod.Automatic"/>: a host that misspelt
    /// <c>HostInitiated</c> had a job that started by itself.
    /// </remarks>
    private static bool TryReadStartMethod(SecsItem item, out ControlJobStartMethod? method)
    {
        var text = item.IsList || item.Count != 1 && !item.Format.IsText()
            ? null
            : item.Format switch
            {
                SecsFormat.Binary or SecsFormat.U1 => item.FirstValueOrDefault<byte>().ToString(CultureInfo.InvariantCulture),
                SecsFormat.U2 => item.FirstValueOrDefault<ushort>().ToString(CultureInfo.InvariantCulture),
                SecsFormat.U4 => item.FirstValueOrDefault<uint>().ToString(CultureInfo.InvariantCulture),
                SecsFormat.U8 => item.FirstValueOrDefault<ulong>().ToString(CultureInfo.InvariantCulture),
                SecsFormat.I1 => item.FirstValueOrDefault<sbyte>().ToString(CultureInfo.InvariantCulture),
                SecsFormat.I2 => item.FirstValueOrDefault<short>().ToString(CultureInfo.InvariantCulture),
                SecsFormat.I4 => item.FirstValueOrDefault<int>().ToString(CultureInfo.InvariantCulture),
                SecsFormat.I8 => item.FirstValueOrDefault<long>().ToString(CultureInfo.InvariantCulture),
                _ => TryReadText(item, out var word) ? word : null,
            };

        method = text switch
        {
            "0" or nameof(ControlJobStartMethod.Automatic) => ControlJobStartMethod.Automatic,
            "1" or nameof(ControlJobStartMethod.HostInitiated) => ControlJobStartMethod.HostInitiated,
            _ => null,
        };

        return method is not null;
    }
}
