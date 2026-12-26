// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGem.DataSets;
using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.Samples;

/// <summary>
/// The machine's one table for stream 13: what the chamber is set to at each step.
/// </summary>
/// <remarks>
/// The items of a table are gone when a method has completed, so this keeps numbers and makes new items each
/// time it is asked. Compiled into the host sample as well, whose loopback needs a machine.
/// </remarks>
internal sealed class SetpointTable : IDataTableService
{
    /// <summary>The type of the table. The name is this machine's own.</summary>
    public const string Type = "SAMPLE:SETPOINTS";

    /// <summary>The one table there is of the type.</summary>
    public const string Id = "ETCH";

    private readonly Lock _gate = new();
    private readonly SortedDictionary<byte, double> _setpoints = new() { [1] = 12.0, [2] = 41.5 };

    /// <inheritdoc/>
    public ValueTask<ObjectServiceGrant> InquireAsync(uint dataId, string objectSpecification, uint length, CancellationToken cancellationToken)
        => ValueTask.FromResult(length <= 1_000_000 ? ObjectServiceGrant.Granted : ObjectServiceGrant.NoSpace);

    /// <inheritdoc/>
    public ValueTask<DataTableReply> ReceiveAsync(DataTableTransfer transfer, CancellationToken cancellationToken)
    {
        if (transfer.Table is not { Type: Type, Id: Id })
        {
            return ValueTask.FromResult(DataTableReply.Refused(Unknown()));
        }

        // The first column is the key of a row, and this machine takes a row over what it has.
        if (transfer.Command is not DataTableCommand.ReplaceRows || transfer.Table.Columns is not ["Step", "Pressure"])
        {
            return ValueTask.FromResult(DataTableReply.Refused(
                new ServiceError(ServiceErrorCodes.UnsupportedOption, "Only whole rows can be replaced.")));
        }

        List<(byte Step, double Pressure)> rows = [];

        foreach (var row in transfer.Table.Rows)
        {
            if (row is not [{ Format: SecsFormat.U1, Count: 1 } step, { Format: SecsFormat.F8, Count: 1 } pressure])
            {
                return ValueTask.FromResult(DataTableReply.Refused(
                    new ServiceError(ServiceErrorCodes.InvalidTableElement, "A row is a step and a pressure.")));
            }

            rows.Add((step.FirstValue<byte>(), pressure.FirstValue<double>()));
        }

        lock (_gate)
        {
            foreach (var (step, pressure) in rows)
            {
                _setpoints[step] = pressure;
            }
        }

        return ValueTask.FromResult(DataTableReply.Accepted);
    }

    /// <inheritdoc/>
    public ValueTask<DataTableResult> GetAsync(DataTableRequest request, CancellationToken cancellationToken)
    {
        if (request is not { Type: Type, Id: Id })
        {
            return ValueTask.FromResult(DataTableResult.Refused(Unknown()));
        }

        lock (_gate)
        {
            return ValueTask.FromResult(DataTableResult.Found(new DataTable
            {
                Type = Type,
                Id = Id,
                Attributes = [new ObjectAttribute { Name = "NumRows", Value = SecsItem.U4((uint)_setpoints.Count) }],
                Columns = ["Step", "Pressure"],
                Rows = [.. _setpoints.Select(static one => (IReadOnlyList<SecsItem>)[SecsItem.U1(one.Key), SecsItem.F8(one.Value)])],
            }));
        }
    }

    /// <summary>Writes a table of this type on one line.</summary>
    /// <param name="table">The table.</param>
    /// <returns>The line.</returns>
    public static string Print(DataTable table)
        => string.Join(", ", table.Rows.Select(static row => string.Create(
            CultureInfo.InvariantCulture,
            $"step {row[0].FirstValue<byte>()} at {row[1].FirstValue<double>():0.0}")));

    private static ServiceError Unknown() => new(ServiceErrorCodes.UnknownObjectInstance, "There is one table, and that is not it.");
}
