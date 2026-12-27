// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.ProcessJobs.UnitTests;

/// <summary>Stream 16 over a link, both ends, every transaction.</summary>
public sealed class ProcessJobPairTests
{
    private const string Recipe = "RECIPE-7";

    [Fact(Timeout = 15_000)]
    public async Task A_host_runs_a_whole_process_job()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = ProcessJobPair.Start();
        await pair.OpenAsync();

        List<ProcessJobAlertEventArgs> alerts = [];
        pair.Host.Alerted += (_, alert) => alerts.Add(alert);

        // The application's half: the event is raised inside the manager's lock, so what it says is kept
        // and sent afterwards.
        Queue<ProcessJobStateChangedEventArgs> changes = new();
        pair.Manager.JobStateChanged += (_, change) => changes.Enqueue(change);

        using var pressure = SecsItem.F4(1013.5f);

        var created = await pair.Host.CreateAsync(
            new ProcessJobDefinition
            {
                ProcessJobId = "PJ-1",
                RecipeId = Recipe,
                Material = ProcessJobMaterial.InCarriers(new ProcessJobCarrier("CAR-1", [1, 25]), new ProcessJobCarrier("CAR-2")),
                RecipeMethod = ProcessJobRecipeMethod.WithVariableTuning,
                Parameters = [new("TEMP", "250"), new("PRESSURE", pressure)],
                StartsAutomatically = false,
                PauseEventIds = [2_500, 0],
            },
            token);

        Assert.True(created.IsAccepted);
        Assert.Equal("PJ-1", created.ProcessJobId);
        Assert.Empty(created.Errors);

        var job = pair.Job();

        Assert.Equal(Recipe, job.RecipeId);
        Assert.Equal("Carriers CAR-1[1,25], CAR-2", job.Material.ToString());
        Assert.False(job.StartsAutomatically);
        Assert.Equal([2_500u, 0u], job.PauseEventIds);
        Assert.Equal(["TEMP", "PRESSURE"], job.Parameters.Select(parameter => parameter.Name));

        using (var kept = job.Parameters[1].CreateValue())
        {
            Assert.Equal(SecsFormat.F4, kept.Format);
            Assert.Equal(1013.5f, kept.FirstValueOrDefault<float>());
        }

        Assert.True(pair.Manager.BeginSetup("PJ-1").IsAccepted);
        Assert.True(pair.Manager.SetupComplete("PJ-1").IsAccepted);
        Assert.True((await pair.Host.CommandAsync("PJ-1", ProcessJobCommands.Start, cancellationToken: token)).IsAccepted);
        Assert.True((await pair.Host.CommandAsync("PJ-1", ProcessJobCommands.Pause, cancellationToken: token)).IsAccepted);
        Assert.True(pair.Manager.PauseComplete("PJ-1").IsAccepted);
        Assert.True((await pair.Host.CommandAsync("PJ-1", ProcessJobCommands.Resume, cancellationToken: token)).IsAccepted);
        Assert.True((await pair.Host.CommandAsync("PJ-1", ProcessJobCommands.Stop, cancellationToken: token)).IsAccepted);
        Assert.True(pair.Manager.StopComplete("PJ-1").IsAccepted);
        Assert.True(pair.Manager.Remove("PJ-1").IsAccepted);

        while (changes.TryDequeue(out var change))
        {
            await pair.Equipment.AlertAsync(change, token);
        }

        Assert.Equal(
            [
                ProcessJobMilestone.Setup,
                ProcessJobMilestone.WaitingForStart,
                ProcessJobMilestone.Processing,
                ProcessJobMilestone.Complete,
            ],
            alerts.Select(alert => alert.Milestone));
        Assert.All(alerts, alert => Assert.Equal("PJ-1", alert.ProcessJobId));
        Assert.All(alerts.Take(3), alert => Assert.True(alert.IsSuccessful && alert.Errors.Count == 0));

        // Complete, and not well: the code says it was stopped.
        Assert.False(alerts[3].IsSuccessful);
        Assert.Equal(ServiceErrorCodes.JobStopped, Assert.Single(alerts[3].Errors).Code);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_job_the_host_does_not_name_is_named_by_the_machine()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = ProcessJobPair.Start();
        await pair.OpenAsync();

        var created = await pair.Host.CreateUnnamedAsync(
            new ProcessJobDefinition
            {
                RecipeId = Recipe,
                Material = ProcessJobMaterial.InCarriers(new ProcessJobCarrier("CAR-1")),
            },
            token);

        Assert.True(created.IsAccepted);
        Assert.Equal("Carriers CAR-1", pair.Job(created.ProcessJobId).Material.ToString());

        // What this message has no room for is said at once and not left out on the way.
        foreach (var definition in new[]
        {
            new ProcessJobDefinition { ProcessJobId = "PJ-1", RecipeId = Recipe },
            new ProcessJobDefinition { RecipeId = Recipe, PauseEventIds = [7] },
            new ProcessJobDefinition
            {
                RecipeId = Recipe,
                Material = ProcessJobMaterial.InCarriers(new ProcessJobCarrier("CAR-1", [1])),
            },
        })
        {
            await Assert.ThrowsAsync<ArgumentException>(async () => await pair.Host.CreateUnnamedAsync(definition, token));
        }

        await Assert.ThrowsAsync<ArgumentException>(
            async () => await pair.Host.CreateAsync(new ProcessJobDefinition { RecipeId = Recipe }, token));
        await Assert.ThrowsAsync<ArgumentException>(
            async () => await pair.Host.CreateAllAsync([new ProcessJobDefinition { RecipeId = Recipe }], token));
        Assert.Single(pair.Manager.Jobs);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_refusal_says_what_was_wrong()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = ProcessJobPair.Start(manager => manager.Create("PJ-1", Recipe));
        await pair.OpenAsync();

        var twice = await pair.Host.CreateAsync(new ProcessJobDefinition { ProcessJobId = "PJ-1", RecipeId = Recipe }, token);
        var early = await pair.Host.CommandAsync("PJ-1", ProcessJobCommands.Start, cancellationToken: token);
        var unknown = await pair.Host.CommandAsync("PJ-1", "TELEPORT", cancellationToken: token);
        var missing = await pair.Host.CommandAsync("PJ-404", ProcessJobCommands.Start, cancellationToken: token);
        var untuned = await pair.Host.SetRecipeVariablesAsync("PJ-1", [new("TEMP", "1")], token);

        Assert.Equal(ServiceErrorCodes.ObjectIdentifierInUse, twice.Code());
        Assert.Equal(ServiceErrorCodes.CommandNotValidForState, early.Code());
        Assert.Contains("Queued", early.Reason, StringComparison.Ordinal);
        Assert.Equal(ServiceErrorCodes.InvalidCommand, unknown.Code());
        Assert.Equal(ServiceErrorCodes.UnknownObjectInstance, missing.Code());
        Assert.Equal("PJ-404", missing.ProcessJobId);
        Assert.Equal(ServiceErrorCodes.UnsupportedOption, untuned.Code());
        Assert.Equal("PJ-1", untuned.ProcessJobId);
    }

    [Fact(Timeout = 15_000)]
    public async Task Parameters_of_a_command_are_taken_by_somebody_or_refused()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = ProcessJobPair.Start(manager => manager.Create("PJ-1", Recipe));
        await pair.OpenAsync();

        ProcessJobParameter[] reason = [new("REASON", "recipe recall")];

        Assert.Equal(
            ServiceErrorCodes.ParametersImproperlySpecified,
            (await pair.Host.CommandAsync("PJ-1", ProcessJobCommands.Cancel, reason, token)).Code());
        Assert.Equal(ProcessJobState.Queued, pair.Job().State);

        var asked = string.Empty;
        pair.Equipment.AcceptCommandParameters = (job, command, parameters) =>
        {
            asked = $"{job} {command} {Assert.Single(parameters).Name}";

            return null;
        };

        Assert.True((await pair.Host.CommandAsync("PJ-1", ProcessJobCommands.Cancel, reason, token)).IsAccepted);
        Assert.Equal("PJ-1 CANCEL REASON", asked);
        Assert.Null(pair.Manager.Find("PJ-1"));

        // And somebody who takes them can say no.
        Assert.True(pair.Manager.Create("PJ-1", Recipe).IsAccepted);
        pair.Equipment.AcceptCommandParameters = (_, _, _) => new ServiceError(70, "not that reason.");
        Assert.Equal(70u, (await pair.Host.CommandAsync("PJ-1", ProcessJobCommands.Cancel, reason, token)).Code());
        Assert.Equal(ProcessJobState.Queued, pair.Job().State);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_host_is_told_that_the_processing_is_complete_before_the_job_is()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = ProcessJobPair.Start();
        await pair.OpenAsync();

        List<string> alerts = [];
        Queue<ProcessJobStateChangedEventArgs> changes = new();

        pair.Host.Alerted += (_, alert) => alerts.Add($"{alert.ProcessJobId} {alert.Milestone} {alert.IsSuccessful}");
        pair.Manager.JobStateChanged += (_, change) => changes.Enqueue(change);

        Assert.True(pair.Manager.Create("PJ-1", Recipe).IsAccepted);
        Assert.True(pair.Manager.Create("PJ-2", Recipe).IsAccepted);
        Assert.True(pair.Manager.BeginSetup("PJ-1").IsAccepted);
        Assert.True(pair.Manager.SetupComplete("PJ-1").IsAccepted);
        Assert.True(pair.Manager.MaterialProcessed("PJ-1").IsAccepted);
        Assert.True((await pair.Host.DequeueAsync(["PJ-2"], token)).IsAccepted);
        Assert.True(pair.Manager.Remove("PJ-1").IsAccepted);

        while (changes.TryDequeue(out var change))
        {
            await pair.Equipment.AlertAsync(change, token);
        }

        Assert.Equal(
            ["PJ-1 Setup True", "PJ-1 Processing True", "PJ-1 ProcessingComplete True", "PJ-2 Complete False", "PJ-1 Complete True"],
            alerts);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_request_for_several_jobs_says_which_it_worked_for()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = ProcessJobPair.Start(manager => manager.Create("PJ-2", Recipe));
        await pair.OpenAsync();

        ProcessJobDefinition Definition(string id) => new() { ProcessJobId = id, RecipeId = Recipe };

        var created = await pair.Host.CreateAllAsync([Definition("PJ-1"), Definition("PJ-2"), Definition("PJ-3")], token);

        Assert.False(created.IsAccepted);
        Assert.Equal(["PJ-1", "PJ-3"], created.ProcessJobIds);
        Assert.Equal(ServiceErrorCodes.ObjectIdentifierInUse, Assert.Single(created.Errors).Code);

        Assert.True(pair.Manager.BeginSetup("PJ-1").IsAccepted);
        Assert.True(pair.Manager.SetupComplete("PJ-1").IsAccepted);

        var manual = await pair.Host.SetStartMethodAsync(["PJ-1", "PJ-2"], startsAutomatically: false, token);

        Assert.False(manual.IsAccepted);
        Assert.Equal(["PJ-2"], manual.ProcessJobIds);
        Assert.False(pair.Job("PJ-2").StartsAutomatically);
        Assert.True(pair.Job("PJ-1").StartsAutomatically);

        var dequeued = await pair.Host.DequeueAsync(["PJ-1", "PJ-3"], token);

        Assert.False(dequeued.IsAccepted);
        Assert.Equal(["PJ-3"], dequeued.ProcessJobIds);

        var clean = await pair.Host.DequeueAsync(["PJ-2"], token);

        Assert.True(clean.IsAccepted);
        Assert.Empty(clean.Errors);
        Assert.Equal("PJ-1", Assert.Single(pair.Manager.Jobs).ProcessJobId);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_empty_list_is_neither_every_job_nor_a_success()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = ProcessJobPair.Start(manager => manager.Create("PJ-1", Recipe));
        await pair.OpenAsync();

        foreach (var result in new[]
        {
            await pair.Host.DequeueAsync([], token),
            await pair.Host.SetStartMethodAsync([], startsAutomatically: false, token),
            await pair.Host.CreateAllAsync([], token),
        })
        {
            Assert.False(result.IsAccepted);
            Assert.Empty(result.ProcessJobIds);
            Assert.Equal(ServiceErrorCodes.InsufficientParameters, Assert.Single(result.Errors).Code);
        }

        Assert.True(pair.Job().StartsAutomatically);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_host_reads_the_jobs_the_room_and_sets_the_order()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = ProcessJobPair.Start(manager => manager.JobSpace = 3);
        await pair.OpenAsync();

        Assert.Empty(await pair.Host.ListAsync(token));
        Assert.Equal(3, await pair.Host.GetSpaceAsync(token));

        Assert.True(pair.Manager.Create("PJ-1", Recipe).IsAccepted);
        Assert.True(pair.Manager.Create("PJ-2", Recipe).IsAccepted);
        Assert.True(pair.Manager.BeginSetup("PJ-2").IsAccepted);

        Assert.Equal(
            [("PJ-1", ProcessJobState.Queued), ("PJ-2", ProcessJobState.SettingUp)],
            (await pair.Host.ListAsync(token)).Select(job => (job.ProcessJobId, job.State!.Value)));
        Assert.Equal(1, await pair.Host.GetSpaceAsync(token));

        Assert.True(await pair.Host.SetMaterialOrderAsync(ProcessJobMaterialOrder.ListedSequence, token));
        Assert.Equal(ProcessJobMaterialOrder.ListedSequence, pair.Manager.MaterialOrder);

        pair.Manager.SupportedMaterialOrders = [];
        Assert.False(await pair.Host.SetMaterialOrderAsync(ProcessJobMaterialOrder.ArrivalSequence, token));
        Assert.Equal(ProcessJobMaterialOrder.ListedSequence, pair.Manager.MaterialOrder);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_long_message_is_asked_about_first()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = ProcessJobPair.Start();
        await pair.OpenAsync();

        Assert.Equal(ProcessJobGrant.Granted, await pair.Host.InquireAsync(4, 9_000, token));

        pair.Equipment.AnswerMultiBlockInquiry = (dataId, length)
            => (dataId, length) == (5, 9_000) ? ProcessJobGrant.NoSpace : ProcessJobGrant.Busy;

        Assert.Equal(ProcessJobGrant.NoSpace, await pair.Host.InquireAsync(5, 9_000, token));
        Assert.Equal(ProcessJobGrant.Busy, await pair.Host.InquireAsync(9_000, 5, token));
    }

    [Theory(Timeout = 15_000)]
    [InlineData(SecsTimeFormat.Characters12, 0)]
    [InlineData(SecsTimeFormat.Characters16, 120)]
    [InlineData(SecsTimeFormat.Extended, 123)]
    public async Task Both_reports_have_the_form_of_time_the_machine_was_given(SecsTimeFormat format, int milliseconds)
    {
        var token = TestContext.Current.CancellationToken;
        var second = new DateTimeOffset(2026, 12, 22, 23, 59, 58, TimeSpan.FromHours(7));
        await using var pair = ProcessJobPair.Start(at: second.AddMilliseconds(123));
        await pair.OpenAsync();
        Assert.Equal(SecsTimeFormat.Characters16, pair.Equipment.TimeFormat);
        pair.Equipment.TimeFormat = format;

        List<DateTime?> seen = [];
        pair.Host.EventNotified += (_, happened) => seen.Add(happened.At);
        pair.Host.Alerted += (_, alert) => seen.Add(alert.At);
        await pair.Equipment.NotifyAsync("PJ-1", ProcessJobEvent.StateChange, cancellationToken: token);
        await pair.Equipment.AlertAsync("PJ-1", ProcessJobMilestone.Setup, cancellationToken: token);

        var expected = second.AddMilliseconds(milliseconds).UtcDateTime;
        Assert.Equal([expected, expected], seen);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_event_carries_what_the_machine_reports_with_it()
    {
        var token = TestContext.Current.CancellationToken;
        var at = new DateTimeOffset(2026, 12, 22, 23, 59, 58, 120, TimeSpan.FromHours(7));
        await using var pair = ProcessJobPair.Start(at: at);
        await pair.OpenAsync();

        // Nobody listening is still confirmed.
        await pair.Equipment.NotifyAsync("PJ-1", ProcessJobEvent.StateChange, cancellationToken: token);

        ProcessJobEventEventArgs? seen = null;
        pair.Host.EventNotified += (_, happened) => seen = happened;

        using var value = SecsItem.L(SecsItem.U2(3), SecsItem.A("LOAD-1"));

        await pair.Equipment.NotifyAsync("PJ-1", ProcessJobEvent.WaitingForMaterial, [new(1_001, value)], token);

        Assert.NotNull(seen);
        Assert.Equal(at.UtcDateTime, seen.At);
        Assert.Equal(DateTimeKind.Utc, seen.At!.Value.Kind);
        Assert.Equal("PJ-1", seen.ProcessJobId);
        Assert.Equal(ProcessJobEvent.WaitingForMaterial, seen.Event);
        Assert.Equal(1u, seen.EventCode);

        var variable = Assert.Single(seen.Variables);
        using var arrived = variable.CreateValue();

        Assert.Equal(1_001u, variable.VariableId);
        Assert.Equal(value, arrived);
    }

    [Fact(Timeout = 15_000)]
    public async Task Null_arguments_are_rejected()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = ProcessJobPair.Start();

        await Assert.ThrowsAsync<ArgumentNullException>(async () => await pair.Host.CreateAsync(null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await pair.Host.CreateUnnamedAsync(null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await pair.Host.CreateAllAsync(null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await pair.Host.CommandAsync(null!, "START", cancellationToken: token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await pair.Host.DequeueAsync(null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await pair.Host.SetStartMethodAsync(null!, true, token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await pair.Host.SetRecipeVariablesAsync("PJ-1", null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await pair.Equipment.AlertAsync(null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await pair.Equipment.NotifyAsync(null!, ProcessJobEvent.StateChange, cancellationToken: token));
        Assert.Throws<ArgumentNullException>(() => new ProcessJobEquipment(null!, pair.EquipmentLink));
        Assert.Throws<ArgumentNullException>(() => new ProcessJobEquipment(pair.Manager, null!));
        Assert.Throws<ArgumentNullException>(() => new ProcessJobHost(null!));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_job_is_read_over_stream_14_and_not_written()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = ProcessJobPair.Start(manager => manager.Create("PJ-1", Recipe));
        await pair.OpenAsync();

        var recipe = string.Empty;
        var read = await pair.HostObjects.GetAttributesAsync(
            ProcessJobObjectProvider.ProcessJobType,
            "PJ-1",
            ["RecID"],
            values => recipe = Assert.Single(values.Attributes).Value.GetString(),
            token);

        Assert.True(read.IsSuccessful);
        Assert.Equal(Recipe, recipe);

        var refused = await pair.HostObjects.SetAttributesAsync(
            ProcessJobObjectProvider.ProcessJobType,
            "PJ-1",
            [new ObjectAttribute { Name = "RecID", Value = SecsItem.A("RECIPE-9") }],
            token);

        Assert.Equal(ServiceErrorCodes.ReadOnlyAttribute, Assert.Single(refused.Errors).Code);
        Assert.Equal(Recipe, pair.Job().RecipeId);
    }
}
