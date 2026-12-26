// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.DataSets;

/// <summary>A data set store that lasts as long as the process.</summary>
/// <remarks>
/// Names are compared letter for letter. <strong>An offer replaces a data set of the same name</strong>, one
/// that this end's own application put there too. Set <see cref="AcceptsOffers"/> to <see langword="false"/>
/// where nothing may be sent.
/// </remarks>
public sealed class DataSetInMemoryStore : IDataSetStore
{
    private readonly SortedDictionary<string, DataSet> _dataSets = new(StringComparer.Ordinal);
    private readonly DataSetStoreRules _rules = new();

    /// <summary>Gets how many data sets it takes. 1000 unless it is set.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not positive.</exception>
    public int MaximumDataSets
    {
        get => _rules.MaximumDataSets;
        init => _rules.MaximumDataSets = value;
    }

    /// <summary>Gets whether the other end may send data sets here. It may unless this is set.</summary>
    public bool AcceptsOffers
    {
        get => _rules.AcceptsOffers;
        init => _rules.AcceptsOffers = value;
    }

    /// <summary>Lists what there is, by name.</summary>
    /// <returns>The data sets, without what is in them.</returns>
    /// <remarks>Stream 13 has no message for this. The other end has to know the names some other way.</remarks>
    public IReadOnlyList<DataSetDescription> List()
    {
        lock (_dataSets)
        {
            return [.. _dataSets.Values.Select(static dataSet => dataSet.Description)];
        }
    }

    /// <summary>Puts a data set in the store. One of the same name is replaced.</summary>
    /// <param name="dataSet">The data set.</param>
    /// <exception cref="ArgumentNullException"><paramref name="dataSet"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The store is full.</exception>
    public void Put(DataSet dataSet)
    {
        ArgumentNullException.ThrowIfNull(dataSet);

        lock (_dataSets)
        {
            _rules.RequireRoom(dataSet.Name, Others(dataSet.Name));
            _dataSets[dataSet.Name] = dataSet;
        }
    }

    /// <summary>Takes a data set out of the store. Whoever has it open reads it to the end.</summary>
    /// <param name="name">Which.</param>
    /// <returns>Whether there was one.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    public bool Delete(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        lock (_dataSets)
        {
            return _dataSets.Remove(name);
        }
    }

    /// <inheritdoc/>
    public ValueTask<DataSetResult> GetAsync(string name, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(name);

        lock (_dataSets)
        {
            return ValueTask.FromResult(_dataSets.TryGetValue(name, out var dataSet)
                ? DataSetResult.Found(dataSet)
                : DataSetResult.Refused(DataSetAcknowledgement.UnknownDataSet));
        }
    }

    /// <inheritdoc/>
    public ValueTask<DataSetAcknowledgement> InquireAsync(string name, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(name);

        lock (_dataSets)
        {
            return ValueTask.FromResult(_rules.Inquire(Others(name)));
        }
    }

    /// <inheritdoc/>
    public ValueTask<LargeProcessProgramAcknowledgement> InquireProgramAsync(string name, DataSetKind kind, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(name);

        lock (_dataSets)
        {
            return ValueTask.FromResult(_rules.InquireProgram(Others(name)));
        }
    }

    /// <inheritdoc/>
    public ValueTask<LargeProcessProgramAcknowledgement> PrepareProgramAsync(string name, DataSetKind kind, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(name);

        lock (_dataSets)
        {
            return ValueTask.FromResult(DataSetStoreRules.Prepare(_dataSets.GetValueOrDefault(name)?.Kind, kind));
        }
    }

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">The store has become full since the data set was offered.</exception>
    public ValueTask SaveAsync(DataSet dataSet, CancellationToken cancellationToken)
    {
        Put(dataSet);

        return ValueTask.CompletedTask;
    }

    private int Others(string name) => _dataSets.Count - (_dataSets.ContainsKey(name) ? 1 : 0);
}
