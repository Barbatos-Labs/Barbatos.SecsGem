// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.DataSets;

/// <summary>What a data set is, as far as the two ends have said - which of the messages it came with.</summary>
public enum DataSetKind : byte
{
    /// <summary>A data set and nothing more: a log, a trace, a file. Offered with S13F1.</summary>
    Data = 0,

    /// <summary>A process program - <c>PPBODY</c> - too large for S7F3. Offered with S7F37, asked for with S7F41.</summary>
    ProcessProgram = 1,

    /// <summary>A formatted process program too large for S7F23. Offered with S7F39, asked for with S7F43.</summary>
    FormattedProcessProgram = 2,
}

/// <summary>How the bytes of a data set are divided - <c>RTYPE</c>.</summary>
public enum DataSetRecordType : byte
{
    /// <summary>They are not. A read gives as many bytes as were asked for.</summary>
    Stream = 0,

    /// <summary>Into records. A read gives whole records.</summary>
    Discrete = 1,
}

/// <summary>A data set: its name and what is in it.</summary>
public sealed class DataSet
{
    /// <summary>Gets what it is called - <c>DSNAME</c>. For a process program, that is its <c>PPID</c>.</summary>
    /// <remarks>
    /// <strong>The name is all that S13F3 gives.</strong> So one end has one data set of a name, whatever kind
    /// it is.
    /// </remarks>
    public required string Name { get; init; }

    /// <summary>Gets what it is. The other end does not say when it opens one.</summary>
    public DataSetKind Kind { get; init; }

    /// <summary>Gets what is in it.</summary>
    public required DataSetContent Content { get; init; }

    /// <summary>Gets what it is without what is in it.</summary>
    public DataSetDescription Description => new()
    {
        Name = Name,
        Kind = Kind,
        RecordType = Content.RecordType,
        Length = Content.Length,
    };
}

/// <summary>What a data set is, without what is in it.</summary>
public sealed record DataSetDescription
{
    /// <summary>Gets what it is called.</summary>
    public required string Name { get; init; }

    /// <summary>Gets what it is.</summary>
    public DataSetKind Kind { get; init; }

    /// <summary>Gets whether it is divided into records.</summary>
    public DataSetRecordType RecordType { get; init; }

    /// <summary>Gets how many bytes it has.</summary>
    public long Length { get; init; }
}
