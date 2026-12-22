// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Material;

/// <summary>What a machine knows about the material it holds.</summary>
/// <remarks>
/// One method for each thing a host asks. The host is waiting for the reply while one runs, so an
/// inventory that is slow to read is better kept at hand than read here.
/// </remarks>
public interface IMaterialSource
{
    /// <summary>What the machine holds, and where - S3F1.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>All of it. An empty list is a machine with nothing in it.</returns>
    ValueTask<MaterialStatus> GetStatusAsync(CancellationToken cancellationToken);

    /// <summary>How long it still needs for what it is working on - S3F3.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What is being worked on.</returns>
    ValueTask<MaterialCompletion> GetTimeToCompletionAsync(CancellationToken cancellationToken);

    /// <summary>The host says what the material at a port is called - S3F13.</summary>
    /// <param name="portId">Which port - <c>PTN</c>.</param>
    /// <param name="materialId">The name - <c>MID</c>. Empty when the host says that there is none.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was taken.</returns>
    /// <remarks>
    /// It comes after a <see cref="MaterialEquipment.RequestMaterialIdAsync"/> that was answered with
    /// <see cref="MaterialIdRequestAcknowledgement.WillBeSent"/>, and a host may also send it unasked.
    /// </remarks>
    ValueTask<MaterialIdAcknowledgement> AcceptMaterialIdAsync(
        byte portId,
        string materialId,
        CancellationToken cancellationToken);

    /// <summary>Whether a long message may be sent - S3F15.</summary>
    /// <param name="dataId">The <c>DATAID</c> the message will have.</param>
    /// <param name="length">How long it is - <c>DATALENGTH</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The answer.</returns>
    ValueTask<MaterialGrant> InquireMultiBlockAsync(uint dataId, uint length, CancellationToken cancellationToken);
}

/// <summary>A material source that keeps what is held in memory.</summary>
/// <remarks>
/// Enough for a simulator, a test, or a machine whose places are few and are sensed again when it starts.
/// A place holds one entry, which may be several of something. A port is one of the places, under the
/// number a host knows it by.
/// </remarks>
public sealed class MaterialInMemorySource : IMaterialSource
{
#if NET9_0_OR_GREATER
    private readonly Lock _gate = new();
#else
    private readonly object _gate = new();
#endif
    private readonly SortedDictionary<byte, Holding> _held = [];
    private readonly Dictionary<byte, byte> _ports = [];

    private readonly record struct Holding(string MaterialId, byte Quantity, uint? TimeToCompletion);

    /// <summary>Gets or sets what the quantities count.</summary>
    public MaterialFormat Format { get; set; } = MaterialFormat.Wafers;

    /// <summary>Gets or sets what the quantities count, in words. When it is not empty it is said in place of <see cref="Format"/>.</summary>
    public string Units { get; set; } = string.Empty;

    /// <summary>Gets or sets the answer to a multi-block inquiry.</summary>
    public MaterialGrant Grant { get; set; } = MaterialGrant.Granted;

    /// <summary>Gets how many places hold something.</summary>
    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _held.Count;
            }
        }
    }

    /// <summary>Declares a port.</summary>
    /// <param name="portId">What a host calls it - <c>PTN</c>.</param>
    /// <param name="location">Which place it is - <c>LOC</c>.</param>
    public void AddPort(byte portId, byte location)
    {
        lock (_gate)
        {
            _ports[portId] = location;
        }
    }

    /// <summary>Puts material at a place.</summary>
    /// <param name="location">Where.</param>
    /// <param name="materialId">What it is called. Empty when nobody knows yet.</param>
    /// <param name="quantity">How many there are.</param>
    /// <param name="timeToCompletion">How long it still needs, or <see langword="null"/> when nothing is being done with it.</param>
    /// <returns><see langword="false"/> when something is there already.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="materialId"/> is <see langword="null"/>.</exception>
    public bool Load(byte location, string materialId, byte quantity = 1, uint? timeToCompletion = null)
    {
        ArgumentNullException.ThrowIfNull(materialId);

        lock (_gate)
        {
            return _held.TryAdd(location, new Holding(materialId, quantity, timeToCompletion));
        }
    }

    /// <summary>Takes away what is at a place.</summary>
    /// <param name="location">Where.</param>
    /// <returns><see langword="false"/> when nothing was there.</returns>
    public bool Unload(byte location)
    {
        lock (_gate)
        {
            return _held.Remove(location);
        }
    }

    /// <summary>Finds what is at a place.</summary>
    /// <param name="location">Where.</param>
    /// <returns>What is there, or <see langword="null"/>.</returns>
    public MaterialAtLocation? Find(byte location)
    {
        lock (_gate)
        {
            return _held.TryGetValue(location, out var holding) ? At(location, holding) : null;
        }
    }

    /// <summary>Empties the machine. The ports stay.</summary>
    public void Clear()
    {
        lock (_gate)
        {
            _held.Clear();
        }
    }

    /// <inheritdoc/>
    public ValueTask<MaterialStatus> GetStatusAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            return ValueTask.FromResult(new MaterialStatus
            {
                Format = Units.Length == 0 ? Format : null,
                Units = Units,
                Material = [.. _held.Select(static entry => At(entry.Key, entry.Value))],
            });
        }
    }

    /// <inheritdoc/>
    /// <remarks>Material that was loaded without a time is not being worked on, and is not in the answer.</remarks>
    public ValueTask<MaterialCompletion> GetTimeToCompletionAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            return ValueTask.FromResult(new MaterialCompletion
            {
                Format = Units.Length == 0 ? Format : null,
                Units = Units,
                Material =
                [
                    .. _held.Values
                        .Where(static holding => holding.TimeToCompletion is not null)
                        .Select(static holding => new MaterialRemaining
                        {
                            TimeToCompletion = holding.TimeToCompletion,
                            Quantity = holding.Quantity,
                            MaterialId = holding.MaterialId,
                        }),
                ],
            });
        }
    }

    /// <inheritdoc/>
    /// <remarks>A host that says there is no name takes away the one there was.</remarks>
    public ValueTask<MaterialIdAcknowledgement> AcceptMaterialIdAsync(
        byte portId,
        string materialId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(materialId);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            if (!_ports.TryGetValue(portId, out var location))
            {
                return ValueTask.FromResult(MaterialIdAcknowledgement.InvalidPort);
            }

            if (!_held.TryGetValue(location, out var holding))
            {
                return ValueTask.FromResult(MaterialIdAcknowledgement.MaterialNotPresent);
            }

            _held[location] = holding with { MaterialId = materialId };

            return ValueTask.FromResult(MaterialIdAcknowledgement.Accepted);
        }
    }

    /// <inheritdoc/>
    public ValueTask<MaterialGrant> InquireMultiBlockAsync(uint dataId, uint length, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult(Grant);
    }

    private static MaterialAtLocation At(byte location, Holding holding) => new()
    {
        Location = location,
        Quantity = holding.Quantity,
        MaterialId = holding.MaterialId,
    };
}
