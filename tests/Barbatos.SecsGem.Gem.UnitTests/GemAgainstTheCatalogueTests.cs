// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Gem.UnitTests;

/// <summary>Everything the two ends of GEM send each other, held against the catalogue's rows.</summary>
/// <remarks>
/// The rest of this project proves that the two ends agree. They were written by one hand, and
/// agreed for a hundred chapters on messages nobody else would have understood; this is the test
/// that asks somebody else.
/// </remarks>
public class GemAgainstTheCatalogueTests
{
    [Fact(Timeout = 15_000)]
    public async Task Every_message_that_crosses_is_the_one_the_catalogue_prints()
    {
        var matrix = new GemInMemoryProcessMatrix();

        await using var pair = GemPair.Start(
            builder =>
            {
                GemLink.DefaultModel(builder);
                builder
                    .AddStatusForm(1, 2)
                    .AddVariable(new GemVariable
                    {
                        Id = 7_100,
                        Name = "Temperature",
                        Units = "degC",
                        Kind = GemVariableKind.Status,
                        Read = () => SecsItem.F8(20d),
                        LimitEventId = 1_001,
                        LimitMinimum = 0d,
                        LimitMaximum = 100d,
                    })
                    .AddDataVariable(11, "Thickness", () => SecsItem.F8(1.5d), "um")
                    .AddConstant(new GemEquipmentConstant
                    {
                        Id = 101,
                        Name = "Setpoint",
                        Units = "mbar",
                        Read = () => SecsItem.F8(5d),
                        Minimum = () => SecsItem.F8(1d),
                        Maximum = () => SecsItem.F8(9d),
                        Default = () => SecsItem.F8(5d),
                    })
                    .AddRemoteCommand("START", (_, _) => ValueTask.FromResult(GemHostCommandAcknowledgement.Accepted));
            },
            programs: new GemInMemoryProcessProgramStore(),
            formatted: new GemInMemoryFormattedProcessProgramStore(),
            spool: new GemInMemorySpool(),
            terminal: new GemInMemoryTerminal(),
            traces: true,
            limits: true,
            servicePrograms: new GemInMemoryServiceProgramStore
            {
                Run = (_, _) =>
                {
                    using var results = SecsItem.F8(0.5d);
                    return GemServiceProgramRun.Completed(results);
                },
            },
            matrix: new GemInMemoryProcessMatrix(),
            verifier: new GemCapabilityVerifier(GemProcessProgramVerificationTests.Capabilities()),
            capabilities: GemProcessProgramVerificationTests.Capabilities(),
            hostPrograms: new GemInMemoryProcessProgramStore(),
            hostFormatted: new GemInMemoryFormattedProcessProgramStore(),
            hostMatrix: matrix);

        await matrix.UpdateAsync([new GemProcessMatrixEntry("FROM-HOST", ["LOT-7"])], TestContext.Current.CancellationToken);
        await pair.OpenAsync();
        var token = GemPair.Token;
        var host = pair.Host;
        var equipment = pair.Equipment;

        await host.AreYouThereAsync(token);
        await host.EstablishCommunicationsAsync(token);
        (await host.ReadStatusAsync([2], token)).Dispose();
        await host.ReadStatusNamelistAsync([2, 99], token);
        (await host.ReadFormattedStatusAsync(1, token)).Dispose();
        (await host.ReadFixedFormAsync(1, token)).Dispose();
        await host.RecoverExceptionAsync("E-1", "VENT", token);
        await host.AbortExceptionRecoveryAsync("E-1", token);
        await host.RequestOfflineAsync(token);
        await host.RequestOnlineAsync(token);
        (await host.ReadConstantsAsync([100], token)).Dispose();
        await host.WriteConstantsAsync([(100UL, SecsItem.U4(50u))], token);
        await host.ReadConstantNamelistAsync([100, 101], token);
        await host.ReadDataVariableNamelistAsync([10, 11], token);
        await host.ReadCollectionEventNamelistAsync([1_000], token);
        await host.SendRemoteCommandAsync("START", token);
        await host.LoopbackAsync(new byte[] { 1, 2, 3 }, token);
        await host.ReadClockAsync(token);
        await host.SetClockAsync(cancellationToken: token);
        await host.DeleteAllReportsAsync(token);
        await host.DefineReportsAsync([(5_000UL, [2UL, 10UL])], token);
        await host.LinkEventsAsync([(1_000UL, [5_000UL])], token);
        await host.EnableEventsAsync(true, [1_000UL], token);
        await host.SendCommandAsync("START", [("LOTID", "LOT-1")], token);
        await host.EnableAlarmAsync(true, 9_000, token);
        await equipment.SetAlarmAsync(9_000, token);
        await host.ListAlarmsAsync([9_000], token);
        await host.ListAlarmsAsync([], token);
        await host.ListEnabledAlarmsAsync(token);
        (await host.RequestEventReportAsync(1_000, token)).Dispose();
        (await host.RequestReportAsync(5_000, token)).Dispose();
        (await host.RequestAnnotatedReportAsync(5_000, token)).Dispose();
        equipment.AnswerDataTransfer = static id => id == 41 ? Data() : null;
        (await host.RequestDataTransferAsync(41, token)).Dispose();
        (await host.RequestAnnotatedEventReportAsync(1_000, token)).Dispose();
        (await host.RequestDataTransferAsync(9_999, token)).Dispose();
        await host.RequestSpooledDataAsync(GemSpooledDataRequest.Purge, token);
        await host.InquireProcessProgramAsync("RECIPE-1", 3, token);
        await host.SendProcessProgramAsync("RECIPE-1", new byte[] { 1, 2, 3 }, token);
        await host.RequestProcessProgramAsync("RECIPE-1", token);
        await host.UpdateProcessMatrixAsync([new GemProcessMatrixEntry("RECIPE-1", ["LOT-1", "LOT-2"])], token);
        await host.ReadProcessMatrixAsync(token);
        await host.ReadProgramForMaterialAsync("LOT-1", token);
        await host.RequestProgramForMaterialAsync("LOT-1", token);
        await host.DeleteProcessMatrixEntriesAsync([new GemProcessMatrixEntry("RECIPE-1", ["LOT-1"])], token);
        await host.SelectProcessMatrixModeAsync(1, token);
        await host.ReadProgramForMaterialAsync("LOT-1", token);
        await host.RequestProgramForMaterialAsync("LOT-1", token);
        await host.ListProcessProgramsAsync(token);
        await host.DeleteProcessProgramsAsync(["RECIPE-1"], token);
        await host.SendFormattedProcessProgramAsync(new GemFormattedProcessProgram("SHAPED", "BRBTOS-1", "0.1.0", []), token);
        await host.RequestFormattedProcessProgramAsync("SHAPED", token);
        await host.ReadProcessProgramAvailabilityAsync("SHAPED", token);
        await host.ReadProcessCapabilitiesAsync(token);
        await host.VerifyProcessProgramAsync(
            new GemFormattedProcessProgram("SHAPED", "BRBTOS-1", "0.1.0", [new GemProcessProgramCommand(12, [350.5, "RAMP", true])]),
            token);
        await host.DisplayTerminalMessageAsync("one block", 0, token);
        await host.DisplayTerminalMessageAsync(["two", "blocks"], 0, token);
        await host.BroadcastAsync("everybody", token);
        await host.InquireServiceProgramAsync("SP-7", 2, token);
        await host.SendServiceProgramAsync(new byte[] { 1, 2 }, token);
        await host.RequestServiceProgramAsync("SP-7", token);
        await host.RequestServiceProgramAsync("NOT-HERE", token);
        await host.RunServiceProgramAsync("SP-7", token);
        (await host.ReadServiceProgramResultsAsync("SP-7", token))?.Dispose();
        await host.ReadServiceProgramResultsAsync("NOT-HERE", token);
        await host.ListServiceProgramsAsync(token);
        await host.InitiateProcessingAsync("RECIPE-1", 1, ["LOT-1.01"], token);
        await host.InitiateProcessingAsync("RECIPE-1", cancellationToken: token);
        await host.InquireMultiBlockAsync(41, 70_000, token);
        await host.SelectSpoolingAsync([new GemSpoolSelection(6, [11, 12]), new GemSpoolSelection(77, [1])], token);
        await host.ReadReportIdsAsync(token);
        await host.ReadReportDefinitionsAsync([], token);
        await host.ReadReportDefinitionsAsync([5_000, 9_999], token);
        await host.ReadEventLinksAsync([], token);
        await host.ReadEventLinksAsync([1_000, 9_999], token);
        await host.ReadEnabledEventsAsync(token);
        await host.ReadSpoolingAsync(token);
        await host.RequestMaterialTransferStatusAsync(token);
        equipment.AnswerMaterialTransferStatus = static () => new(GemInputPortStatus.TrackOn, null);
        await host.RequestMaterialTransferStatusAsync(token);
        equipment.AnswerMaterialTransferStatus = static () => new(GemInputPortStatus.StuckInReceiver, GemOutputPortStatus.Complete);
        await host.RequestMaterialTransferStatusAsync(token);
        await host.ResetAsync(1, token);
        await host.DefineVariableLimitsAsync(
            [
                new GemVariableLimitDefinition(7_100, [new GemVariableLimit(1, 10, 30), new GemVariableLimit(1, 10, 30)], [2]),
                new GemVariableLimitDefinition(9_999, [new GemVariableLimit(1, 10, 30)]),
            ],
            token);
        await host.DefineVariableLimitsAsync([new GemVariableLimitDefinition(7_100, [new GemVariableLimit(1, 10, 30)])], token);
        await host.ReadVariableLimitsAsync([7_100, 9_999], token);
        await host.DeleteAllVariableLimitsAsync(token);
        await host.StartTraceAsync(new GemTraceRequest(1, TimeSpan.FromSeconds(1), 2, 2, [2]), token);
        await host.ReadTraceIdsAsync(token);
        await host.ReadTracesAsync([], token);
        await host.ReadTracesAsync([1, 9], token);
        await DataReportsAsync(host, token);

        for (var i = 0; i < 6; i++)
        {
            pair.Clock.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(20, token);
        }

        await equipment.TriggerEventAsync(1_000, token);
        await equipment.PostExceptionAsync("E-1", "ALARM", "text", ["VENT"], token);
        await equipment.SendDiscreteVariableDataAsync(1_000, token);
        await equipment.SendDiscreteVariableDataAsync(Data(), token);
        await equipment.SendFormattedVariableDataAsync(1, Data(), token);
        await equipment.ClearExceptionAsync("E-1", "ALARM", "gone", token);
        await equipment.NotifyExceptionRecoveryCompleteAsync("E-1", GemExceptionRecoveryResult.Refuse(4_000, "stuck"), token);
        await equipment.ReportMultiBlockNotAllowedAsync(0, token);
        await equipment.InquireProcessProgramVerificationAsync(900, token);
        await equipment.ReportProcessProgramVerificationAsync(new GemProcessProgramVerification("RECIPE-1", []), token);
        await equipment.InquireMultiBlockAsync(1_000, token);
        await equipment.SendTerminalRequestAsync("hi", 0, token);
        await equipment.SynchronizeClockAsync(token);

        // Stream 7 from the machine: the same rows, sent by the other end.
        var before = pair.Witness.Seen.Count;
        var kept = equipment.HostProcessPrograms;
        await kept.InquireAsync("FROM-HOST", 3, token);
        await kept.SendAsync("FROM-HOST", new byte[] { 1, 2, 3 }, token);
        await kept.RequestAsync("FROM-HOST", token);
        await kept.FindForMaterialAsync("LOT-7", token);
        await kept.RequestForMaterialAsync("LOT-7", token);
        await kept.ReadMatrixAsync(token);
        await kept.SendFormattedAsync(new GemFormattedProcessProgram("SHAPED", "BRBTOS-1", "0.1.0", [new GemProcessProgramCommand(12, [350.5])]), token);
        await kept.RequestFormattedAsync("SHAPED", token);
        await kept.ReadAvailabilityAsync("SHAPED", token);

        Assert.Empty(GemHost.ProcessProgramMessages
            .Concat(GemHost.FormattedProcessProgramMessages)
            .Concat(GemHost.SharedProcessProgramMessages)
            .Concat(GemHost.ProcessMatrixMessages)
            .Except(pair.Witness.Seen.Skip(before).Select(static one => (one.Stream, one.Function))));

        // The one primary the host answers and this machine never sends, so the body is the test's.
        using var annotated = new SecsMessage(6, 13, replyExpected: true)
        {
            Item = SecsItem.L(
                SecsItem.U4(1),
                SecsItem.U4(1_000),
                SecsItem.L(SecsItem.L(SecsItem.U4(5_000), SecsItem.L(SecsItem.L(SecsItem.U4(2), SecsItem.U1(5)))))),
        };
        using var answered = await pair.AskHostAsync(annotated);

        Assert.Empty(pair.Witness.Mismatches);

        // An empty item fits any row, so an item that was empty each time was not checked by the line
        // above: S1F10 went out as text for as long as this test sent it empty.
        Assert.Empty(pair.Witness.NeverFilled);
        Assert.Empty(pair.Witness.EmptyInAnotherFormat);

        // And nothing got past by not being sent: every primary either end answers was asked here,
        // and every one that was asked was answered.
        var seen = pair.Witness.Seen.Select(static one => (one.Stream, one.Function)).ToHashSet();

        Assert.Empty(GemEquipment.HandledMessages
            .Concat(GemEquipment.SpoolMessages)
            .Concat(GemEquipment.TraceMessages)
            .Concat(GemEquipment.DataReportMessages)
            .Concat(GemEquipment.LimitMessages)
            .Concat(GemEquipment.ProcessProgramMessages)
            .Concat(GemEquipment.SharedProcessProgramMessages)
            .Concat(GemEquipment.FormattedProcessProgramMessages)
            .Concat(GemEquipment.ProcessProgramVerificationMessages)
            .Concat(GemEquipment.ProcessCapabilitiesMessages)
            .Concat(GemEquipment.ProcessMatrixMessages)
            .Concat(GemHost.HandledMessages)
            .Where(static one => one.Stream != 9)
            .Except(seen));

        Assert.Empty(seen
            .Where(static one => one.Function % 2 == 1 && one is not (10, 7))
            .Select(static one => (one.Stream, (byte)(one.Function + 1)))
            .Except(seen));
    }

    /// <summary>Every request of stream 17, done and refused, and a trace that sends while the clock moves on.</summary>
    private static async Task DataReportsAsync(GemHost host, CancellationToken token)
    {
        await host.CreateReportAsync(5_100, [2], cancellationToken: token);
        await host.CreateReportAsync(5_101, [2], "Chamber", token);
        await host.LinkReportsAsync(1_000, [5_100], cancellationToken: token);
        await host.LinkReportsAsync(1_000, [5_100], "Chamber", token);
        await host.UnlinkReportAsync(1_000, 5_100, cancellationToken: token);
        await host.UnlinkReportAsync(1_000, 5_100, "Chamber", token);
        await host.CreateTraceAsync(new GemReportTrace { Id = 7, ReportIds = [5_100], Period = TimeSpan.FromSeconds(1), TotalSamples = 2 }, token);
        await host.CreateTraceAsync(
            new GemReportTrace
            {
                Id = 8, ReportIds = [5_100], Period = TimeSpan.FromSeconds(1), StartEventId = 1_000, StopEventId = 1_001,
                StartEventSource = "Chamber", StopEventSource = "Chamber",
            },
            token);
        await host.ResetTracesAsync([7, 9], token);

        using (await host.RequestTraceReportAsync(7, token))
        {
        }

        using (await host.RequestTraceReportAsync(9, token))
        {
        }

        await host.DeleteTracesAsync([9], token);
        await host.DeleteReportsAsync([5_109], token);
    }

    private static GemDiscreteData Data() => new(
        1_000,
        [
            new GemDiscreteDataSet("Chamber", [new GemDiscreteValue("Pressure", SecsItem.F8(1.5d))]),
            new GemDiscreteDataSet(2, []),
        ]);
}
