// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.ControlJobs.UnitTests;

/// <summary>A control job with every property said, and none of them at its default.</summary>
internal static class TestJob
{
    /// <summary>Everything a host can say, as this library's own types.</summary>
    public static ControlJobProperties Everything => new()
    {
        Processing =
        [
            new ControlJobProcessing(
                "PJ-1",
                [ControlJobControlRule.Of("SKIP", SecsItem.U2(300))],
                [ControlJobOutputRule.Of(4, SecsItem.A("BAD"))]),
            new ControlJobProcessing("PJ-2"),
        ],
        Carriers = ["CAR-001", "CAR-002"],
        StartMethod = ControlJobStartMethod.HostInitiated,
        ProcessOrder = ControlJobProcessOrder.Optimize,
        MaterialOutput =
        [
            new ControlJobMaterialMove(new ControlJobSlots("CAR-001", [1, 2]), new ControlJobSlots("CAR-002", [3, 4])),
            new ControlJobMaterialMove(null, new ControlJobSlots("CAR-002")),
        ],
        MaterialOutputByStatus = [new ControlJobStatusOutput(4, new ControlJobSlots("CAR-003")), new ControlJobStatusOutput(5, null)],
        PauseEventIds = [70_000, 7],
        DataCollectionPlan = "PLAN-A",
    };

    /// <summary>The same, attribute by attribute, as two manuals print them.</summary>
    public static (string Name, SecsItem Value)[] Attributes() =>
    [
        ("ProcessingCtrlSpec", SecsItem.L(
            SecsItem.L(
                SecsItem.A("PJ-1"),
                SecsItem.L(SecsItem.L(SecsItem.A("SKIP"), SecsItem.U2(300))),
                SecsItem.L(SecsItem.L(SecsItem.U1(4), SecsItem.A("BAD")))),
            SecsItem.L(SecsItem.A("PJ-2"), SecsItem.L(), SecsItem.L()))),
        ("CarrierInputSpec", SecsItem.L(SecsItem.A("CAR-001"), SecsItem.A("CAR-002"))),
        ("ProcessOrderMgmt", SecsItem.U1(2)),
        ("MtrlOutSpec", SecsItem.L(
            SecsItem.L(
                SecsItem.L(SecsItem.A("CAR-001"), SecsItem.L(SecsItem.U1(1), SecsItem.U1(2))),
                SecsItem.L(SecsItem.A("CAR-002"), SecsItem.L(SecsItem.U1(3), SecsItem.U1(4)))),
            SecsItem.L(SecsItem.L(), SecsItem.L(SecsItem.A("CAR-002"), SecsItem.L())))),
        ("MtrlOutByStatus", SecsItem.L(
            SecsItem.L(SecsItem.U1(4), SecsItem.L(SecsItem.A("CAR-003"), SecsItem.L())),
            SecsItem.L(SecsItem.U1(5), SecsItem.L()))),
        ("PauseEvent", SecsItem.L(SecsItem.U4(70_000), SecsItem.U4(7))),
        ("DataCollectionPlan", SecsItem.A("PLAN-A")),
    ];

    /// <summary>The least a create over stream 14 can say.</summary>
    public static (string Name, SecsItem Value) Processing(string processJobId = "PJ-1")
        => ("ProcessingCtrlSpec", SecsItem.L(SecsItem.L(SecsItem.A(processJobId), SecsItem.L(), SecsItem.L())));

    /// <summary>Holds a job against <see cref="Everything"/>, property by property.</summary>
    /// <param name="job">The job.</param>
    public static void AssertEverything(ControlJob job)
    {
        Assert.Equal(["PJ-1", "PJ-2"], job.Processing.Select(static one => one.ProcessJobId));

        var control = Assert.Single(job.Processing[0].ControlRules);
        var output = Assert.Single(job.Processing[0].OutputRules);

        Assert.Equal(("SKIP", SecsItem.U2(300)), (control.Name, control.CreateValue()));
        Assert.Equal((4, SecsItem.A("BAD")), (output.MaterialStatus, output.CreateValue()));
        Assert.Empty(job.Processing[1].ControlRules);
        Assert.Empty(job.Processing[1].OutputRules);

        Assert.Equal(["CAR-001", "CAR-002"], job.Carriers);
        Assert.Equal(ControlJobStartMethod.HostInitiated, job.StartMethod);
        Assert.Equal(ControlJobProcessOrder.Optimize, job.ProcessOrder);
        Assert.Equal(
            ["CAR-001[1,2] -> CAR-002[3,4]", " -> CAR-002"],
            job.MaterialOutput.Select(static one => one.ToString()));
        Assert.Equal(["4 -> CAR-003", "5 -> "], job.MaterialOutputByStatus.Select(static one => one.ToString()));
        Assert.Equal([70_000U, 7U], job.PauseEventIds.ToArray());
        Assert.Equal("PLAN-A", job.DataCollectionPlan);
    }
}
