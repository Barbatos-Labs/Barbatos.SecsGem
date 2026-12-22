// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Catalog;

namespace Barbatos.SecsGem.WaferMap.UnitTests;

/// <summary>
/// Everything both ends send, held against the catalogue: the body, the formats and the codes.
/// </summary>
/// <remarks>
/// The two ends share one codec, so they agree with each other whatever it writes. For a hundred
/// chapters they agreed that the third number of a row was a step and the first was the row, and
/// that an <c>S12F19</c> of nought meant the map had arrived.
/// </remarks>
public sealed class WaferMapAgainstTheCatalogueTests
{
    [Theory(Timeout = 15_000)]
    [InlineData(WaferMapBinFormat.Number)]
    [InlineData(WaferMapBinFormat.Text)]
    public async Task Everything_both_ends_send_fits_its_row(WaferMapBinFormat format)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = WaferMapPair.Start();
        await pair.OpenAsync();

        var bins = "1 2"u8.ToArray();
        var request = new WaferMapDataRequest { MaterialId = "W01", IdType = WaferMapIdType.FilmFrameId };

        // Once with nothing kept, and once with the map the machine sent.
        await AskAsync();

        await pair.Equipment.SendSetupAsync(Setup(), token);

        // S12F1 has no room for these two, and the host adds what it knows to what it answers.
        await pair.Store.SaveSetupAsync(Setup(bins, 400), token);

        await pair.Equipment.SendRowDataAsync(
            new WaferMapRowData
            {
                MaterialId = "W01",
                Rows = [new() { Start = new(0, 1), Bins = bins }, new() { Start = new(2, 2), IsDecreasing = true, Bins = bins }],
                BinFormat = format,
            },
            token);

        await pair.Equipment.SendArrayDataAsync(new WaferMapArrayData { MaterialId = "W01", Bins = bins, BinFormat = format }, token);

        await pair.Equipment.SendPointDataAsync(
            new WaferMapPointData { MaterialId = "W01", Points = [new() { Position = new(1, 2), Bins = bins }], BinFormat = format },
            token);

        await AskAsync();
        await pair.Equipment.InquireTransmitAsync(
            new WaferMapTransmitInquiry { MaterialId = "W01", MapFormat = WaferMapFormat.Array, MessageLength = 400 },
            token);

        await pair.Equipment.ReportErrorAsync(WaferMapError.InvalidData, 4, token);
        await pair.Host.ReportErrorAsync(WaferMapError.IdNotFound, cancellationToken: token);

        await WaferMapPair.WaitUntilAsync(
            () => pair.Witness.Seen.Count(one => one.Function == 19) == 2,
            "both error reports to be written");

        Assert.Empty(pair.Witness.Mismatches);
        Assert.Empty(pair.Witness.NeverFilled);
        Assert.Empty(pair.Witness.EmptyInAnotherFormat);
        Assert.True(SecsCatalog.TryGetStream(12, out var rows));
        Assert.NotNull(rows);
        Assert.Equal(
            rows.Messages.Select(row => row.Function).Order(),
            pair.Witness.Seen.Select(one => one.Function).Distinct().Order());

        WaferMapSetup Setup(ReadOnlyMemory<byte> equivalents = default, uint? length = null) => new()
        {
            MaterialId = "W01",
            IdType = WaferMapIdType.FilmFrameId,
            FlatNotchLocation = 180,
            FilmFrameRotation = 90,
            Origin = WaferMapOrigin.UpperLeft,
            ReferencePointSelection = 1,
            ReferencePoints = [new(-1, 2), new(3, 4)],
            DieUnits = "mm",
            DieSizeX = 5,
            DieSizeY = 5.5,
            RowCount = 41,
            ColumnCount = 37,
            NullBinCode = (byte)' ',
            ProcessDieCount = 1_290,
            ProcessAxis = WaferMapProcessAxis.RowsFromTopIncreasing,
            BinFormat = format,
            BinCodeEquivalents = equivalents,
            MessageLength = length,
        };

        async Task AskAsync()
        {
            await pair.Equipment.RequestSetupAsync(
                new WaferMapSetupRequest
                {
                    MaterialId = "W01",
                    IdType = WaferMapIdType.FilmFrameId,
                    MapFormat = WaferMapFormat.Rows,
                    FlatNotchLocation = 0,
                    FilmFrameRotation = 0,
                    Origin = WaferMapOrigin.CenterDie,
                    ProcessAxis = WaferMapProcessAxis.RowsFromTopIncreasing,
                    BinCodeEquivalents = bins,
                    NullBinCode = (byte)' ',
                    BinFormat = format,
                },
                token);

            await pair.Equipment.RequestRowDataAsync(request, token);
            await pair.Equipment.RequestArrayDataAsync(request, token);
            await pair.Equipment.RequestPointDataAsync(request, token);
        }
    }

    [Theory]
    [InlineData("IDTYP", typeof(WaferMapIdType), "WaferId,WaferCassetteId,FilmFrameId")]
    [InlineData("MAPFT", typeof(WaferMapFormat), "Rows,Array,Coordinates")]
    [InlineData("ORLOC", typeof(WaferMapOrigin), "CenterDie,UpperRight,UpperLeft,LowerLeft,LowerRight")]
    [InlineData(
        "PRAXI",
        typeof(WaferMapProcessAxis),
        "RowsFromTopIncreasing,RowsFromTopDecreasing,RowsFromBottomIncreasing,RowsFromBottomDecreasing,"
        + "ColumnsFromLeftIncreasing,ColumnsFromLeftDecreasing,ColumnsFromRightIncreasing,ColumnsFromRightDecreasing")]
    [InlineData("SDBIN", typeof(WaferMapBinSelection), "WithBins,WithoutBins")]
    [InlineData("SDACK", typeof(WaferMapSetupAcknowledgement), "Accepted,Rejected")]
    [InlineData("MDACK", typeof(WaferMapDataAcknowledgement), "Accepted,FormatError,NoIdMatch,Discarded,Other")]
    [InlineData("MAPER", typeof(WaferMapError), "IdNotFound,InvalidData,FormatError,Other")]
    [InlineData(
        "GRNT1",
        typeof(WaferMapTransmitGrant),
        "Granted,Busy,NoSpace,MapTooLarge,DuplicateId,MaterialNotFound,UnknownFormat,Other")]
    public void Every_code_is_the_one_its_item_prints(string name, Type codes, string members)
    {
        Assert.True(SecsCatalog.TryGetDataItem(name, out var item));
        Assert.NotNull(item);

        // The members in the order of their codes, which is the order the table prints them in. The
        // words are compared by eye, once, against the table this prints when it fails.
        Assert.Equal(members, string.Join(",", Enum.GetNames(codes)));
        Assert.Equal(Enumerable.Range(0, Enum.GetNames(codes).Length), Enum.GetValues(codes).Cast<object>().Select(code => (int)(byte)code));

        // A reply or a report folds the reserved range onto its last member; a setup refuses it.
        var folds = codes == typeof(WaferMapSetupAcknowledgement)
            || codes == typeof(WaferMapDataAcknowledgement)
            || codes == typeof(WaferMapError)
            || codes == typeof(WaferMapTransmitGrant);

        Assert.Equal(item.Codes.Count - (folds ? 0 : 1), Enum.GetNames(codes).Length);
    }
}
