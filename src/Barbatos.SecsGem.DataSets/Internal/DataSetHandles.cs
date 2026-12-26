// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.DataSets;

/// <summary>The data sets of this end that the other end has open.</summary>
/// <remarks>
/// The handler is given one message at a time, and a reset by this end's own application is not a message. So
/// it has a lock, and what was closed is given back for the caller to announce outside of it.
/// </remarks>
internal sealed class DataSetHandles(DataSetOptions options, TimeProvider clock)
{
    private readonly Dictionary<decimal, Open> _open = [];

    /// <summary>Says whether there is room for one more, before the store is asked for the data set.</summary>
    internal DataSetAcknowledgement Inquire(decimal handle, string name)
    {
        lock (_open)
        {
            return _open.ContainsKey(handle) ? DataSetAcknowledgement.HandleInUse
                : _open.Count >= options.MaximumOpen ? DataSetAcknowledgement.TooManyOpen
                : _open.Values.Count(open => open.DataSet.Name == name) >= options.MaximumOpenPerDataSet ? DataSetAcknowledgement.OpenTooManyTimes
                : DataSetAcknowledgement.Accepted;
        }
    }

    internal void Add(decimal handle, DataSet dataSet, uint checkpoint)
    {
        lock (_open)
        {
            _open[handle] = new Open(dataSet, checkpoint) { Used = clock.GetTimestamp() };
        }
    }

    /// <summary>Gives what is open under a handle, and counts it as used.</summary>
    internal Open? Use(decimal handle)
    {
        lock (_open)
        {
            if (_open.TryGetValue(handle, out var open))
            {
                open.Used = clock.GetTimestamp();
            }

            return open;
        }
    }

    internal Open? Close(decimal handle)
    {
        lock (_open)
        {
            return _open.Remove(handle, out var open) ? open : null;
        }
    }

    internal IReadOnlyList<Open> CloseAll()
    {
        lock (_open)
        {
            Open[] all = [.. _open.Values];
            _open.Clear();

            return all;
        }
    }

    /// <summary>Closes what nobody has read for too long.</summary>
    internal IReadOnlyList<Open> CloseForgotten()
    {
        lock (_open)
        {
            KeyValuePair<decimal, Open>[] forgotten = [.. _open.Where(one => clock.GetElapsedTime(one.Value.Used) >= options.OpenTimeout)];

            foreach (var one in forgotten)
            {
                _open.Remove(one.Key);
            }

            return [.. forgotten.Select(static one => one.Value)];
        }
    }

    /// <summary>One data set, and how far its reader is.</summary>
    internal sealed class Open(DataSet dataSet, uint position)
    {
        internal DataSet DataSet { get; } = dataSet;

        /// <summary>Gets or sets the next byte of a stream, or the next record. It is also the checkpoint.</summary>
        internal uint Position { get; set; } = position;

        internal bool IsAtEnd => Position == DataSet.Content.End;

        internal long Used { get; set; }
    }
}
