// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.ControlJobs.UnitTests;

/// <summary>A host with a control job over a link: created and read on stream 14, commanded on stream 16.</summary>
public class ControlJobWireTests
{
    private const string Type = ControlJobObjectProvider.ControlJobType;

    private static ObjectAttribute Processing(string processJobId)
    {
        var (name, value) = TestJob.Processing(processJobId);

        return new ObjectAttribute { Name = name, Value = value };
    }

    private static ObjectAttribute Text(string name, string value) => new() { Name = name, Value = SecsItem.A(value) };

    private static async Task<SecsItem> ReadAsync(ControlJobPair pair, string attribute, CancellationToken token)
    {
        SecsItem value = SecsItem.L();

        var status = await pair.Host.GetAttributesAsync(
            Type,
            "CJ-1",
            [attribute],
            read => value = SecsItem.Decode(Assert.Single(read.Attributes).Value.ToByteArray()),
            token);

        Assert.True(status.IsSuccessful);

        return value;
    }

    [Fact(Timeout = 15_000)]
    public async Task A_host_runs_a_whole_control_job()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = ControlJobPair.Start();
        await pair.OpenAsync();

        var made = await pair.Host.CreateAsync(
            Type,
            [
                Text("ObjID", "CJ-1"),
                new ObjectAttribute { Name = "CarrierInputSpec", Value = SecsItem.L(SecsItem.A("CAR-001"), SecsItem.A("CAR-002")) },
                new ObjectAttribute { Name = "StartMethod", Value = SecsItem.Boolean(false) },
                Processing("PJ-1"),
            ],
            cancellationToken: token);

        Assert.True(made.Status.IsSuccessful);
        Assert.Equal("ControlJob:CJ-1>", made.ObjectSpecification);
        Assert.Equal(ControlJobState.Queued, pair.Job().State);
        Assert.Equal(2, pair.Job().Carriers.Count);

        // Taking the job up and seeing its carriers arrive are the machine's, and no message stands for them.
        Assert.True(pair.Manager.Select("CJ-1").IsAccepted);
        Assert.True(pair.Manager.MaterialReady("CJ-1").IsAccepted);
        Assert.Equal(SecsItem.U1(2), await ReadAsync(pair, "State", token));

        foreach (var command in new[] { ControlJobCommand.Start, ControlJobCommand.Pause, ControlJobCommand.Resume })
        {
            Assert.True((await pair.Commands.CommandAsync("CJ-1", command, cancellationToken: token)).IsAccepted);
        }

        Assert.Equal(ControlJobState.Executing, pair.Job().State);
        Assert.True(pair.Manager.MaterialFinished("CJ-1").IsAccepted);
        Assert.Equal(SecsItem.A("Completed"), await ReadAsync(pair, "Completion", token));

        Assert.True((await pair.Host.DeleteAsync("ControlJob:CJ-1>", cancellationToken: token)).IsSuccessful);
        Assert.Empty(pair.Manager.Jobs);

        pair.AssertAsked(14, 9);
        pair.AssertAsked(14, 1);
        pair.AssertAsked(16, 27);
        pair.AssertAsked(14, 11);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_host_can_change_a_job_and_is_told_which_state_refused_it_once_it_runs()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = ControlJobPair.Start(static manager => Assert.True(manager.Create("CJ-1", ["CAR-001"]).IsAccepted));
        await pair.OpenAsync();

        Assert.True((await pair.Host.SetAttributesAsync(Type, "CJ-1", [Processing("PJ-2")], token)).IsSuccessful);
        Assert.Equal("PJ-2", Assert.Single(pair.Job().Processing).ProcessJobId);

        Assert.True(pair.Manager.Select("CJ-1").IsAccepted);
        Assert.True(pair.Manager.MaterialReady("CJ-1").IsAccepted);

        var refused = await pair.Host.SetAttributesAsync(Type, "CJ-1", [Processing("PJ-3")], token);
        var error = Assert.Single(refused.Errors);

        // What a running job runs is not a thing a host may change, and the words that say so reach it.
        Assert.Equal(ServiceErrorCodes.CommandNotValidForState, error.Code);
        Assert.Contains(nameof(ControlJobState.Executing), error.Text, StringComparison.Ordinal);
        Assert.Equal("PJ-2", Assert.Single(pair.Job().Processing).ProcessJobId);

        Assert.True(pair.Manager.Pause("CJ-1").IsAccepted);
        Assert.True((await pair.Host.SetAttributesAsync(Type, "CJ-1", [Processing("PJ-3")], token)).IsSuccessful);
        Assert.Equal("PJ-3", Assert.Single(pair.Job().Processing).ProcessJobId);

        // Nor may one start a job by saying that it has started.
        refused = await pair.Host.SetAttributesAsync(Type, "CJ-1", [Text("State", "Executing")], token);
        Assert.Equal(ServiceErrorCodes.ReadOnlyAttribute, Assert.Single(refused.Errors).Code);
        Assert.Equal(ControlJobState.Paused, pair.Job().State);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_host_discovers_the_jobs_and_their_attributes_rather_than_assuming_them()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = ControlJobPair.Start(static manager => Assert.True(manager.Create("CJ-1").IsAccepted));
        await pair.OpenAsync();

        Assert.Equal([Type], (await pair.Host.GetObjectTypesAsync(cancellationToken: token)).Names);
        Assert.Equal(["CJ-1"], (await pair.Host.GetObjectIdsAsync(Type, cancellationToken: token)).Names);

        var names = (await pair.Host.GetAttributeNamesAsync([Type], cancellationToken: token))[Type];

        Assert.Contains("State", names);
        Assert.Contains("StartMethod", names);

        // One name each, which is the one every object has.
        Assert.Equal(["ObjType", "ObjID"], names.Where(static name => name.StartsWith("Obj", StringComparison.Ordinal)));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_job_that_could_not_be_queued_as_asked_is_not_queued()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = ControlJobPair.Start(static manager => Assert.True(manager.Create("CJ-1").IsAccepted));
        await pair.OpenAsync();

        async Task<uint?> CreateAsync(string objectType, params ObjectAttribute[] attributes)
        {
            var reply = await pair.Host.CreateAsync(objectType, attributes, cancellationToken: token);

            Assert.Equal(string.Empty, reply.ObjectSpecification);

            return Assert.Single(reply.Status.Errors).Code;
        }

        Assert.Equal(ServiceErrorCodes.UnknownObjectType, await CreateAsync("Chamber"));
        Assert.Equal(ServiceErrorCodes.ObjectIdentifierInUse, await CreateAsync(Type, Text("ObjID", "CJ-1"), Processing("PJ-1")));
        Assert.Equal(ServiceErrorCodes.InvalidAttributeValue, await CreateAsync(Type, Text("StartMethod", "HostInitiated"), Processing("PJ-1")));
        Assert.Equal(ServiceErrorCodes.InsufficientParameters, await CreateAsync(Type));
        Assert.Single(pair.Manager.Jobs);
    }
}
