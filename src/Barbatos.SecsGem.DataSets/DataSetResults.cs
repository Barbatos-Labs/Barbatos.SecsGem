// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Diagnostics.CodeAnalysis;

namespace Barbatos.SecsGem.DataSets;

/// <summary>A data set, or why there is none.</summary>
public sealed class DataSetResult
{
    /// <summary>Gets what was said about it.</summary>
    public DataSetAcknowledgement Acknowledgement { get; private init; }

    /// <summary>Gets the data set, or <see langword="null"/> when there is none.</summary>
    public DataSet? DataSet { get; private init; }

    /// <summary>Gets whether there is a data set.</summary>
    [MemberNotNullWhen(true, nameof(DataSet))]
    public bool IsAccepted => DataSet is not null;

    /// <summary>Gives a data set.</summary>
    /// <param name="dataSet">The data set.</param>
    /// <returns>The result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="dataSet"/> is <see langword="null"/>.</exception>
    public static DataSetResult Found(DataSet dataSet)
    {
        ArgumentNullException.ThrowIfNull(dataSet);

        return new DataSetResult { DataSet = dataSet };
    }

    /// <summary>Gives a reason instead.</summary>
    /// <param name="acknowledgement">Why there is none.</param>
    /// <returns>The result.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="acknowledgement"/> is a yes.</exception>
    public static DataSetResult Refused(DataSetAcknowledgement acknowledgement)
    {
        ArgumentOutOfRangeException.ThrowIfEqual((byte)acknowledgement, (byte)DataSetAcknowledgement.Accepted, nameof(acknowledgement));

        return new DataSetResult { Acknowledgement = acknowledgement };
    }
}

/// <summary>What came of opening a data set - S13F4.</summary>
public sealed class DataSetOpening
{
    internal DataSetOpening(DataSetAcknowledgement acknowledgement, DataSetReader? reader)
    {
        Acknowledgement = acknowledgement;
        Reader = reader;
    }

    /// <summary>Gets what was said - <c>ACKC13</c>.</summary>
    public DataSetAcknowledgement Acknowledgement { get; }

    /// <summary>Gets what reads the data set, or <see langword="null"/> when it was not opened. Dispose it: that closes it.</summary>
    public DataSetReader? Reader { get; }

    /// <summary>Gets whether it was opened.</summary>
    [MemberNotNullWhen(true, nameof(Reader))]
    public bool IsAccepted => Reader is not null;
}

/// <summary>What one read gave - S13F6.</summary>
public sealed class DataSetBlock
{
    internal DataSetBlock(DataSetAcknowledgement acknowledgement, uint? checkpoint, DataSetContent content)
    {
        Acknowledgement = acknowledgement;
        Checkpoint = checkpoint;
        Content = content;
    }

    /// <summary>Gets what was said - <c>ACKC13</c>.</summary>
    public DataSetAcknowledgement Acknowledgement { get; }

    /// <summary>Gets whether the read was carried out. At the end it is, though the code is another.</summary>
    public bool IsAccepted => Acknowledgement is DataSetAcknowledgement.Accepted or DataSetAcknowledgement.EndOfData;

    /// <summary>Gets whether there is nothing after this.</summary>
    public bool IsEnd => Acknowledgement is DataSetAcknowledgement.EndOfData;

    /// <summary>Gets where the data set can be opened again to go on after this - <c>CKPNT</c>.</summary>
    /// <remarks>
    /// The number is the other end's own, and means nothing to this one. <see langword="null"/> when none could
    /// be read.
    /// </remarks>
    public uint? Checkpoint { get; }

    /// <summary>Gets what was read. Some machines send the last of the data together with the end.</summary>
    public DataSetContent Content { get; }
}

/// <summary>That the other end is done with a data set of this end's.</summary>
public sealed class DataSetClosedEventArgs : EventArgs
{
    internal DataSetClosedEventArgs(string name, bool isComplete)
    {
        Name = name;
        IsComplete = isComplete;
    }

    /// <summary>Gets which data set.</summary>
    public string Name { get; }

    /// <summary>Gets whether it was read to its end.</summary>
    /// <remarks>
    /// This is the only sign there is that the data arrived. <see langword="false"/> also when the link broke,
    /// when either end reset stream 13, and when nobody read on for <see cref="DataSetOptions.OpenTimeout"/>.
    /// </remarks>
    public bool IsComplete { get; }
}

/// <summary>What became of a data set the other end offered, after this end had accepted it.</summary>
public sealed class DataSetReceivedEventArgs : EventArgs
{
    internal DataSetReceivedEventArgs(string name, DataSetKind kind, DataSetAcknowledgement acknowledgement, Exception? error)
    {
        Name = name;
        Kind = kind;
        Acknowledgement = acknowledgement;
        Error = error;
    }

    /// <summary>Gets which data set.</summary>
    public string Name { get; }

    /// <summary>Gets what it was offered as.</summary>
    public DataSetKind Kind { get; }

    /// <summary>Gets whether all of it arrived and the store has it.</summary>
    public bool IsSaved => Acknowledgement is DataSetAcknowledgement.Accepted && Error is null;

    /// <summary>Gets what the other end said when it did not give the data set after all.</summary>
    public DataSetAcknowledgement Acknowledgement { get; }

    /// <summary>Gets what went wrong at this end or on the way, or <see langword="null"/>.</summary>
    public Exception? Error { get; }
}
