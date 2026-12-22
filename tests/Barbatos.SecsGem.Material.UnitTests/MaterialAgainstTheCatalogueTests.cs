// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGem.Catalog;
using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.Material.UnitTests;

/// <summary>Everything both ends send, held against the catalogue: the body, the formats and the codes.</summary>
public sealed class MaterialAgainstTheCatalogueTests
{
    [Fact(Timeout = 15_000)]
    public async Task Everything_both_ends_send_fits_its_row()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await MaterialPair.OpenAsync();
        var errors = new[] { new ServiceError(null, "no code"), new ServiceError(ServiceErrorCodes.Busy, string.Empty) };
        var parameters = new[] { new MaterialCommandParameter("SPEED", "SLOW"), new MaterialCommandParameter("PASSES", SecsItem.U2(3)) };

        pair.Source.AddPort(1, 11);
        pair.Source.Load(11, string.Empty, 25, timeToCompletion: 90);
        pair.Source.Load(12, "LOT-2", 5, timeToCompletion: 30);
        await pair.Host.RequestStatusAsync(token);
        await pair.Host.RequestTimeToCompletionAsync(token);
        pair.Source.Units = "trays";
        await pair.Host.RequestStatusAsync(token);
        pair.Source.Clear();
        await pair.Host.RequestStatusAsync(token);
        await pair.Host.SendMaterialIdAsync(1, "LOT-1", token);
        await pair.Host.InquireMultiBlockAsync(1, 9000, token);

        await pair.Equipment.ReportFoundAsync(new MaterialCount { Format = MaterialFormat.Wafers, Quantity = 1 }, token);
        await pair.Equipment.ReportFoundAsync(new MaterialCount(), token);
        await pair.Equipment.ReportLostAsync(new MaterialCount { Units = "trays", Quantity = 1, MaterialId = "T-1" }, token);
        await pair.Equipment.EquateAsync("LOT-1", "LOT-1A", token);
        await pair.Equipment.RequestMaterialIdAsync(1, token);
        pair.Host.AnswerMaterialIdRequest = static _ => new MaterialIdAnswer
        {
            Acknowledgement = MaterialIdRequestAcknowledgement.Accepted,
            MaterialId = "LOT-1",
        };
        await pair.Equipment.RequestMaterialIdAsync(1, token);

        await pair.HostHandoff.OfferAsync(1, "LOT-1", token);
        await pair.HostHandoff.RequestMaterialAsync(1, string.Empty, token);
        await pair.HostHandoff.RequestMaterialAsync(1, "LOT-9", token);

        foreach (var step in Enum.GetValues<MaterialHandoffStep>().Where(step => step is not (MaterialHandoffStep.ReadyToSend or MaterialHandoffStep.RequestToReceive)))
        {
            await pair.MachineHandoff.ReportAsync(step, 1, "LOT-1", token);
        }

        await pair.HostJobs.CreateAsync(Movements.Job(2), token);
        pair.MachineJobs.AnswerCreate = static _ => new MaterialTransferJobCreated { IsAccepted = true, JobId = 3, TransferIds = [31, 32] };
        await pair.HostJobs.CreateAsync(Movements.Job(2), token);
        await pair.HostJobs.SendCommandAsync(3, MaterialTransferCommands.StartHandoff, parameters, token);
        await pair.HostJobs.SendCommandAsync(3, MaterialTransferCommands.Pause, cancellationToken: token);
        await pair.HostJobs.InquireMultiBlockAsync(1, 9000, token);
        await pair.MachineJobs.AlertAsync(3, "JOB-1", MaterialTransferJobMilestone.Started, cancellationToken: token);
        await pair.MachineJobs.AlertAsync(3, "JOB-1", MaterialTransferJobMilestone.Completed, errors, token);

        var partner = pair.MachinePartner;
        await partner.ReportReadyAsync("ETCH-1", Movements.One(7), cancellationToken: token);
        await partner.ReportReadyAsync("ETCH-1", Movements.One(7), SecsItem.L(SecsItem.U4(1)), token);
        await partner.SendCommandAsync(7, 1, "LOAD", parameters, token);
        await partner.ReportCommandCompleteAsync(7, 1, cancellationToken: token);
        await partner.ReportCommandCompleteAsync(7, 1, errors, token);
        await partner.ReportVerifiedAsync(7, errors, token);
        await partner.RequestCancelAsync(7, token);
        await partner.AnswerCancelAsync(7, MaterialTransferCancelAcknowledgement.AlreadyStarted, token);
        await partner.RequestHaltAsync(7, token);
        await partner.AnswerHaltAsync(7, MaterialTransferHaltAcknowledgement.UnknownLink, token);

        // What is answered to a request nobody could read has the same layout. An empty list fits any
        // row of a list, so what the witness holds here is the replies.
        foreach (var (stream, function) in MaterialEquipment.HandledMessages.Concat(MaterialTransferJobs.EquipmentMessages).Append(((byte)4, (byte)1)))
        {
            using var reply = await MaterialPair.AskAsync(pair.HostLink, stream, function, function is 1 or 3 && stream == 3 ? null : SecsItem.L(), token);
        }

        foreach (var (stream, function) in MaterialHost.HandledMessages.Where(one => one.Function != 11).Append(((byte)4, (byte)23)))
        {
            using var reply = await MaterialPair.AskAsync(pair.MachineLink, stream, function, SecsItem.L(), token);
        }

        using (await MaterialPair.AskAsync(pair.MachineLink, 3, 11, SecsItem.U1(), token))
        {
        }

        Assert.Empty(pair.Witness.Mismatches);
        Assert.Empty(pair.Witness.NeverFilled);
        Assert.Empty(pair.Witness.EmptyInAnotherFormat);

        // F28 to F42 are not there: nothing is replied to between two machines.
        Assert.Equal(
            [
                .. Enumerable.Range(1, 16).Select(static function => (3, function)),
                .. Enumerable.Range(1, 26).Where(static function => function is 2 or 18 || function % 2 == 1 || function > 18).Select(static function => (4, function)),
                .. Enumerable.Range(27, 15).Where(static function => function % 2 == 1).Select(static function => (4, function)),
            ],
            pair.Witness.Seen.Select(static one => ((int)one.Stream, (int)one.Function)).Distinct().Order());
    }

    /// <summary>The carrier messages have a package of their own, and stream 4 is all here.</summary>
    [Fact]
    public void No_primary_of_either_stream_is_left_but_those_of_carriers()
    {
        (byte Stream, byte Function)[] served =
        [
            .. MaterialEquipment.HandledMessages,
            .. MaterialHost.HandledMessages,
            .. MaterialHandoff.HandledMessages,
            .. MaterialTransferJobs.EquipmentMessages,
            .. MaterialTransferJobs.HostMessages,
            .. MaterialTransferPartner.HandledMessages,
        ];

        Assert.Equal(served.Length, served.Distinct().Count());

        foreach (byte stream in (byte[])[3, 4])
        {
            Assert.True(SecsCatalog.TryGetStream(stream, out var info));

            var printed = info!.Messages.Where(static row => row.IsPrimary && (row.Stream == 4 || row.Function < 17));

            Assert.Equal(
                printed.Select(static row => row.Function).Order(),
                served.Where(one => one.Stream == stream).Select(static one => one.Function).Order());
        }
    }

    /// <summary>What the README warns about, no more and no less.</summary>
    [Fact]
    public void Two_rows_and_five_tables_have_one_source()
    {
        var rows =
            from stream in (byte[])[3, 4]
            from function in Enumerable.Range(1, stream == 3 ? 16 : 41)
            let row = SecsCatalog.TryGetMessage(stream, (byte)function, out var found) ? found : null
            where row is { IsConfirmed: false }
            select $"S{stream}F{function}";

        Assert.Equal(["S4F27", "S4F33"], rows);

        string[] items = ["MF", "ACKC3", "GRANT", "MIDRA", "MIDAC", "RSACK", "RRACK", "TRROLE", "TRDIR", "TRTYPE", "TRJOBMS", "TRCMDNAME", "HOCANCELACK", "HOHALTACK"];

        Assert.Equal(
            ["MIDAC", "RSACK", "RRACK", "HOCANCELACK", "HOHALTACK"],
            items.Where(static name => SecsCatalog.TryGetDataItem(name, out var item) && !item!.AreCodesConfirmed));
    }

    [Theory]
    [InlineData("MF", typeof(MaterialFormat), false)]
    [InlineData("ACKC3", typeof(MaterialAcknowledgement), false)]
    [InlineData("GRANT", typeof(MaterialGrant), false)]
    [InlineData("MIDRA", typeof(MaterialIdRequestAcknowledgement), false)]
    [InlineData("MIDAC", typeof(MaterialIdAcknowledgement), true)]
    [InlineData("RSACK", typeof(MaterialSendAcknowledgement), false)]
    [InlineData("RRACK", typeof(MaterialReceiveAcknowledgement), false)]
    [InlineData("TRROLE", typeof(MaterialTransferRole), false)]
    [InlineData("TRDIR", typeof(MaterialTransferDirection), false)]
    [InlineData("TRTYPE", typeof(MaterialTransferType), false)]
    [InlineData("TRJOBMS", typeof(MaterialTransferJobMilestone), false)]
    [InlineData("HOCANCELACK", typeof(MaterialTransferCancelAcknowledgement), true)]
    [InlineData("HOHALTACK", typeof(MaterialTransferHaltAcknowledgement), true)]
    public void Every_code_is_one_its_item_prints_and_none_is_missing(string name, Type codes, bool hasOneMore)
    {
        Assert.True(SecsCatalog.TryGetDataItem(name, out var item));

        // The first reserved code is the last member, which every later one is read as. An item that
        // prints no reserved range has one member more, for a code its table does not have.
        var printed = item!.Codes.Select(static code => int.Parse(code.Value.Split('-')[0], CultureInfo.InvariantCulture)).ToList();

        if (hasOneMore)
        {
            printed.Add(printed[^1] + 1);
        }

        Assert.Equal(printed, Enum.GetValues(codes).Cast<object>().Select(static code => Convert.ToInt32(code, CultureInfo.InvariantCulture)));
    }

    [Theory]
    [InlineData("MF", (int)MaterialFormat.Wafers, "Wafers")]
    [InlineData("MF", (int)MaterialFormat.Cassettes, "Cassettes")]
    [InlineData("MF", (int)MaterialFormat.Die, "Die")]
    [InlineData("MF", (int)MaterialFormat.Boats, "Boats")]
    [InlineData("MF", (int)MaterialFormat.Ingots, "Ingots")]
    [InlineData("MF", (int)MaterialFormat.Leadframes, "Leadframes")]
    [InlineData("MF", (int)MaterialFormat.Lots, "Lots")]
    [InlineData("MF", (int)MaterialFormat.Magazines, "Magazines")]
    [InlineData("MF", (int)MaterialFormat.Packages, "Packages")]
    [InlineData("MF", (int)MaterialFormat.Plates, "Plates")]
    [InlineData("MF", (int)MaterialFormat.Tubes, "Tubes")]
    [InlineData("MF", (int)MaterialFormat.Waterframes, "Waterframes")]
    [InlineData("MF", (int)MaterialFormat.Carriers, "Carriers")]
    [InlineData("MF", (int)MaterialFormat.Substrates, "Substrates")]
    [InlineData("MIDRA", (int)MaterialIdRequestAcknowledgement.Accepted, "Accepted")]
    [InlineData("MIDRA", (int)MaterialIdRequestAcknowledgement.Rejected, "Rejected")]
    [InlineData("MIDRA", (int)MaterialIdRequestAcknowledgement.WillBeSent, "S3F13")]
    [InlineData("MIDAC", (int)MaterialIdAcknowledgement.InvalidPort, "port")]
    [InlineData("MIDAC", (int)MaterialIdAcknowledgement.MaterialNotPresent, "not present")]
    [InlineData("GRANT", (int)MaterialGrant.Busy, "busy")]
    [InlineData("GRANT", (int)MaterialGrant.NoSpace, "space")]
    [InlineData("GRANT", (int)MaterialGrant.DuplicateDataId, "duplicate")]
    [InlineData("RSACK", (int)MaterialSendAcknowledgement.InvalidPort, "invalid")]
    [InlineData("RSACK", (int)MaterialSendAcknowledgement.PortOccupied, "occupied")]
    [InlineData("RSACK", (int)MaterialSendAcknowledgement.Busy, "busy")]
    [InlineData("RRACK", (int)MaterialReceiveAcknowledgement.InvalidPort, "invalid")]
    [InlineData("RRACK", (int)MaterialReceiveAcknowledgement.PortNotOccupied, "not occupied")]
    [InlineData("RRACK", (int)MaterialReceiveAcknowledgement.Busy, "busy")]
    [InlineData("TRROLE", (int)MaterialTransferRole.Primary, "Primary")]
    [InlineData("TRROLE", (int)MaterialTransferRole.Secondary, "Secondary")]
    [InlineData("TRDIR", (int)MaterialTransferDirection.Send, "Send")]
    [InlineData("TRDIR", (int)MaterialTransferDirection.Receive, "Receive")]
    [InlineData("TRTYPE", (int)MaterialTransferType.Active, "Active")]
    [InlineData("TRTYPE", (int)MaterialTransferType.Passive, "Passive")]
    [InlineData("TRJOBMS", (int)MaterialTransferJobMilestone.Started, "started")]
    [InlineData("TRJOBMS", (int)MaterialTransferJobMilestone.Completed, "complete")]
    [InlineData("HOCANCELACK", (int)MaterialTransferCancelAcknowledgement.UnknownLink, "unknown")]
    [InlineData("HOCANCELACK", (int)MaterialTransferCancelAcknowledgement.AlreadyStarted, "started")]
    [InlineData("HOHALTACK", (int)MaterialTransferHaltAcknowledgement.UnknownLink, "unknown")]
    public void Every_code_means_what_its_item_says(string name, int code, string word)
    {
        Assert.True(SecsCatalog.TryGetDataItem(name, out var item));

        var text = code.ToString(CultureInfo.InvariantCulture);
        var printed = Assert.Single(item!.Codes, one => one.Value == text);

        Assert.Contains(word, printed.Meaning, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Every_command_of_a_transfer_job_is_one_its_item_prints()
    {
        Assert.True(SecsCatalog.TryGetDataItem("TRCMDNAME", out var item));

        Assert.Equal(
            item!.Codes.Select(static code => code.Value).Order(StringComparer.Ordinal),
            new[]
            {
                MaterialTransferCommands.Cancel,
                MaterialTransferCommands.Pause,
                MaterialTransferCommands.Resume,
                MaterialTransferCommands.Abort,
                MaterialTransferCommands.Stop,
                MaterialTransferCommands.StartHandoff,
            }.Order(StringComparer.Ordinal));
    }
}
