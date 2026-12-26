// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.DataSets;

/// <summary>What is to be done with the rows and columns of a table message - <c>TBLCMD</c>.</summary>
public enum DataTableCommand : byte
{
    /// <summary>They are the whole table.</summary>
    CompleteTable = 0,

    /// <summary>The rows are new ones.</summary>
    AddRows = 1,

    /// <summary>The columns are new ones, after those there are.</summary>
    AppendColumns = 2,

    /// <summary>The rows take the place of those with the same key.</summary>
    ReplaceRows = 3,

    /// <summary>The columns take the place of those with the same header.</summary>
    ReplaceColumns = 4,
}

/// <summary>A table: columns with a header, and rows of elements in the order of the columns.</summary>
/// <remarks>
/// <para>
/// <strong>The first element of a row is its key.</strong> That is how a row is named when it is replaced or
/// asked for.
/// </para>
/// <para>
/// The elements and the values of the attributes are items. Sent, they belong to the message and are disposed
/// with it: an item that is kept and sent twice is disposed after the first. Received, they belong to the
/// transaction: copy what is kept.
/// </para>
/// </remarks>
public sealed class DataTable
{
    /// <summary>Gets what sort of table it is - <c>TBLTYP</c>. The names are the machine's own.</summary>
    public required string Type { get; init; }

    /// <summary>Gets which one - <c>TBLID</c>.</summary>
    public required string Id { get; init; }

    /// <summary>Gets what is said of the table as a whole - <c>ATTRID</c> and <c>ATTRDATA</c>.</summary>
    /// <remarks>SEMI E58 has <c>NumCols</c>, <c>NumRows</c> and <c>DataLength</c> here.</remarks>
    public IReadOnlyList<ObjectAttribute> Attributes { get; init; } = [];

    /// <summary>Gets the headers of the columns - <c>COLHDR</c>.</summary>
    public IReadOnlyList<string> Columns { get; init; } = [];

    /// <summary>Gets the rows - <c>TBLELT</c>.</summary>
    /// <remarks>One can be shorter or longer than <see cref="Columns"/>: the catalogue gives each row a length of its own.</remarks>
    public IReadOnlyList<IReadOnlyList<SecsItem>> Rows { get; init; } = [];
}

/// <summary>A table on its way, and what is to be done with it - S13F13.</summary>
public sealed class DataTableTransfer
{
    /// <summary>Gets the table, or the part of it that is meant.</summary>
    public required DataTable Table { get; init; }

    /// <summary>Gets what is to be done with it - <c>TBLCMD</c>.</summary>
    public DataTableCommand Command { get; init; }

    /// <summary>Gets which object the table belongs to - <c>OBJSPEC</c>. Empty for the other end itself.</summary>
    public string ObjectSpecification { get; init; } = string.Empty;

    /// <summary>Gets the sender's own number for the message - <c>DATAID</c>.</summary>
    /// <remarks>Received, <see langword="null"/> when it was not a number that fits. Nothing here depends on it.</remarks>
    public uint? DataId { get; init; } = 0;
}

/// <summary>Asking for a table - S13F15.</summary>
public sealed class DataTableRequest
{
    /// <summary>Gets what sort of table - <c>TBLTYP</c>.</summary>
    public required string Type { get; init; }

    /// <summary>Gets which one - <c>TBLID</c>.</summary>
    public required string Id { get; init; }

    /// <summary>Gets what the asking end is going to do with it - <c>TBLCMD</c>.</summary>
    public DataTableCommand Command { get; init; }

    /// <summary>Gets the headers of the columns that are wanted - <c>COLHDR</c>. None is all of them.</summary>
    public IReadOnlyList<string> Columns { get; init; } = [];

    /// <summary>Gets the keys of the rows that are wanted - <c>TBLELT</c>. None is all of them.</summary>
    /// <remarks>Sent, they belong to the message. Received, to the transaction.</remarks>
    public IReadOnlyList<SecsItem> Keys { get; init; } = [];

    /// <summary>Gets which object the table belongs to - <c>OBJSPEC</c>. Empty for the other end itself.</summary>
    public string ObjectSpecification { get; init; } = string.Empty;

    /// <summary>Gets the asking end's own number for the message - <c>DATAID</c>.</summary>
    /// <remarks>Received, <see langword="null"/> when it was not a number that fits. Nothing here depends on it.</remarks>
    public uint? DataId { get; init; } = 0;
}

/// <summary>Whether it was done, and what was wrong - <c>TBLACK</c>, <c>ERRCODE</c> and <c>ERRTEXT</c>.</summary>
public sealed class DataTableReply
{
    /// <summary>Gets a yes.</summary>
    public static DataTableReply Accepted { get; } = new() { IsAccepted = true };

    /// <summary>Gets whether it was done.</summary>
    public required bool IsAccepted { get; init; }

    /// <summary>Gets what was wrong. May be none though it was not done.</summary>
    public IReadOnlyList<ServiceError> Errors { get; init; } = [];

    /// <summary>Gives a no.</summary>
    /// <param name="errors">What was wrong.</param>
    /// <returns>The reply.</returns>
    public static DataTableReply Refused(params ServiceError[] errors) => new() { IsAccepted = false, Errors = errors ?? [] };
}

/// <summary>A table that was asked for, or why there is none.</summary>
public sealed class DataTableResult
{
    private DataTableResult(DataTable? table, DataTableReply reply)
    {
        Table = table;
        Reply = reply;
    }

    /// <summary>Gets the table, or <see langword="null"/> when there is none.</summary>
    public DataTable? Table { get; }

    /// <summary>Gets whether there is one, and what was wrong.</summary>
    public DataTableReply Reply { get; }

    /// <summary>Gives a table.</summary>
    /// <param name="table">The table. Its items are disposed once they are sent, so make them for this.</param>
    /// <returns>The result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="table"/> is <see langword="null"/>.</exception>
    public static DataTableResult Found(DataTable table)
    {
        ArgumentNullException.ThrowIfNull(table);

        return new DataTableResult(table, DataTableReply.Accepted);
    }

    /// <summary>Gives a reason instead.</summary>
    /// <param name="errors">What was wrong.</param>
    /// <returns>The result.</returns>
    public static DataTableResult Refused(params ServiceError[] errors) => new(null, DataTableReply.Refused(errors));
}

/// <summary>The tables one end has.</summary>
/// <remarks>
/// A method that throws is answered as a failure, and logged. The items a method is given are gone when it
/// has completed.
/// </remarks>
public interface IDataTableService
{
    /// <summary>Says whether a long table may come - S13F11.</summary>
    /// <param name="dataId">The number the message will have.</param>
    /// <param name="objectSpecification">Which object the table belongs to. Empty for this end itself.</param>
    /// <param name="length">How long the message will be, in bytes.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The answer.</returns>
    ValueTask<ObjectServiceGrant> InquireAsync(uint dataId, string objectSpecification, uint length, CancellationToken cancellationToken);

    /// <summary>Takes a table - S13F13.</summary>
    /// <param name="transfer">The table, and what is to be done with it.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was done.</returns>
    ValueTask<DataTableReply> ReceiveAsync(DataTableTransfer transfer, CancellationToken cancellationToken);

    /// <summary>Gives a table - S13F15.</summary>
    /// <param name="request">Which, and which part of it.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The table, or why there is none.</returns>
    ValueTask<DataTableResult> GetAsync(DataTableRequest request, CancellationToken cancellationToken);
}
