// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Carriers;
using Barbatos.SecsGem.MaterialFlow.UnitTests.TestSupport;
using Barbatos.SecsGem.ControlJobs;
using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.Objects;
using Barbatos.SecsGem.ProcessJobs;
using Barbatos.SecsGem.Substrates;
using Microsoft.Extensions.DependencyInjection;

namespace Barbatos.SecsGem.MaterialFlow.UnitTests;

/// <summary>
/// The container wiring, where a bridge with one end would be a bridge to nowhere.
/// </summary>
public class MaterialFlowHostingTests
{
    private static readonly CarrierSlotState[] SlotMap = CarrierArrival.Slots(1, 1, 0, 1);

    private static ServiceProvider Build(Action<CarrierSubstrateOptions>? configure = null)
    {
        var services = new ServiceCollection();

        services
            .AddSecsGem(configure: link =>
            {
                link.DeviceId = 7;
                link.Mode = HsmsConnectionMode.Passive;
            })
            .UseInMemoryTransport(isActive: false)
            .AddCarrierEquipment(manager =>
            {
                manager.AddPort(1);
                manager.SetServiceStatus(1, inService: true);
            })
            .AddSubstrateTracking(tracker => tracker.AddLocation("CHUCK"))
            .AddCarrierSubstrateBridge(configure);

        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task The_bridge_resolves_attached_so_a_slot_map_needs_no_other_code()
    {
        await using var provider = Build();

        var bridge = provider.GetRequiredService<CarrierSubstrateBridge>();

        Assert.True(bridge.IsAttached);
        Assert.Same(bridge, provider.GetRequiredService<CarrierSubstrateBridge>());

        var carriers = provider.GetRequiredService<CarrierManager>();

        Assert.True(carriers.SetTransferState(1, PortTransferState.ReadyToLoad).IsAccepted);
        carriers.Arrive(1, "CAR-001", SlotMap);

        // Three wafers out of a four-slot carrier, and not a line of application code between the
        // mapper and the tracker.
        Assert.Equal(3, provider.GetRequiredService<SubstrateTracker>().Substrates.Count);
        Assert.Equal("CAR-001", Assert.Single(bridge.OpenCarriers));
    }

    [Fact]
    public async Task The_convention_comes_from_the_registration()
    {
        await using var provider = Build(options =>
        {
            options.SubstrateName = (carrier, slot) => $"{carrier}.{slot}";
            options.SubstrateKind = SubstrateKind.FlatPanel;
            options.ReturnsToItsOwnSlot = false;
        });

        var bridge = provider.GetRequiredService<CarrierSubstrateBridge>();

        Assert.Equal("CAR-001.3", bridge.Options.SubstrateName("CAR-001", 3));
        Assert.Equal(SubstrateKind.FlatPanel, bridge.Options.SubstrateKind);
        Assert.False(bridge.Options.ReturnsToItsOwnSlot);

        // And the options object in the container is the one the bridge is using, so an
        // application can read it back rather than keeping its own copy.
        Assert.Same(provider.GetRequiredService<CarrierSubstrateOptions>(), bridge.Options);
    }

    [Fact]
    public async Task The_bridge_declares_no_message_of_its_own()
    {
        await using var provider = Build();

        _ = provider.GetRequiredService<CarrierSubstrateBridge>();

        var router = provider.GetRequiredService<ISecsMessageRouter>();

        // E87's primaries and stream 14's eleven are there because those two registrations put
        // them there. The join itself is behaviour between two state machines, not a transaction,
        // and a package that invented a message for it would be inventing a standard.
        //
        // Asserted as the whole table, derived from what the two registrations declare, rather
        // than by naming one message the bridge might have invented. This test used to end with
        // "and S3F19 is nobody's", which was true until E87's own chapter on S3F19 made it the
        // equipment's - so a true statement about MaterialFlow started failing for a reason that
        // had nothing to do with MaterialFlow. A derived set cannot go stale that way.
        HashSet<(byte Stream, byte Function)> declared =
        [
            .. CarrierEquipment.HandledMessages,
            .. ObjectServices.HandledMessages,
            .. ObjectServices.HandledCompletions,
        ];

        Assert.NotEmpty(declared);
        Assert.False(router.IsEmpty);

        for (byte stream = 0; stream < 128; stream++)
        {
            for (var function = 1; function < 256; function += 2)
            {
                Assert.Equal(
                    declared.Contains((stream, (byte)function)),
                    router.TryGetHandler(stream, (byte)function, out _));
            }
        }
    }

    [Fact]
    public async Task Registering_the_bridge_twice_adds_one()
    {
        var services = new ServiceCollection();

        services
            .AddSecsGem(configure: link => link.Mode = HsmsConnectionMode.Passive)
            .UseInMemoryTransport(isActive: false)
            .AddCarrierEquipment(manager => manager.AddPort(1))
            .AddSubstrateTracking()
            .AddCarrierSubstrateBridge()
            .AddCarrierSubstrateBridge();

        await using var provider = services.BuildServiceProvider();

        var bridge = provider.GetRequiredService<CarrierSubstrateBridge>();

        Assert.Same(bridge, provider.GetRequiredService<CarrierSubstrateBridge>());
        Assert.True(bridge.IsAttached);
    }

    [Fact]
    public async Task A_bridge_with_nothing_to_bridge_says_so_when_it_is_resolved()
    {
        var services = new ServiceCollection();

        services
            .AddSecsGem(configure: link => link.Mode = HsmsConnectionMode.Passive)
            .UseInMemoryTransport(isActive: false)
            .AddCarrierEquipment(manager => manager.AddPort(1))
            .AddCarrierSubstrateBridge();

        await using var provider = services.BuildServiceProvider();

        // E87 is registered and E90 is not, so there is no tracker to bridge to. Failing at
        // resolve is the right moment to find out: the alternative is a machine that reads slot
        // maps and silently tracks nothing.
        var thrown = Assert.Throws<InvalidOperationException>(
            () => provider.GetRequiredService<CarrierSubstrateBridge>());

        Assert.Contains(nameof(SubstrateTracker), thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>The E40 bridge resolves attached, so a job that ends settles its lot.</summary>
    /// <remarks>
    /// This test exists because a negative control went looking for it and found nothing: the
    /// registration could have been leaving the bridge detached and the whole suite would have
    /// passed.
    /// </remarks>
    [Fact]
    public async Task The_process_job_bridge_resolves_attached_and_settles_a_stopped_job()
    {
        var services = new ServiceCollection();

        services
            .AddSecsGem(configure: link => link.Mode = HsmsConnectionMode.Passive)
            .UseInMemoryTransport(isActive: false)
            .AddSubstrateTracking(tracker =>
            {
                tracker.AddLocation("CHUCK");
                tracker.AddLocation("SLOT-1");
            })
            .AddProcessJobEquipment()
            .AddProcessJobSubstrateBridge();

        await using var provider = services.BuildServiceProvider();

        var bridge = provider.GetRequiredService<ProcessJobSubstrateBridge>();

        Assert.True(bridge.IsAttached);
        Assert.Same(bridge, provider.GetRequiredService<ProcessJobSubstrateBridge>());

        var substrates = provider.GetRequiredService<SubstrateTracker>();
        var jobs = provider.GetRequiredService<ProcessJobManager>();

        Assert.True(substrates.Add("W01", "SLOT-1", slotId: 1).IsAccepted);
        Assert.True(jobs.Create(new ProcessJobDefinition
        {
            ProcessJobId = "PJ-1",
            RecipeId = "RECIPE-7",
            Material = ProcessJobMaterial.Substrates("W01"),
        }).IsAccepted);
        Assert.True(jobs.BeginSetup("PJ-1").IsAccepted);
        Assert.True(jobs.SetupComplete("PJ-1").IsAccepted);
        Assert.True(substrates.MoveTo("W01", "CHUCK").IsAccepted);
        Assert.True(substrates.BeginProcessing("W01").IsAccepted);

        Assert.True(jobs.Command("PJ-1", ProcessJobCommands.Stop).IsAccepted);
        Assert.True(jobs.StopComplete("PJ-1").IsAccepted);

        // Not a line of application code between E40's ending and E90's.
        Assert.Equal(SubstrateProcessingState.Stopped, substrates.FindSubstrate("W01")?.ProcessingState);
    }

    [Fact]
    public async Task The_process_job_bridge_takes_its_convention_from_the_registration()
    {
        var services = new ServiceCollection();

        services
            .AddSecsGem(configure: link => link.Mode = HsmsConnectionMode.Passive)
            .UseInMemoryTransport(isActive: false)
            .AddSubstrateTracking()
            .AddProcessJobEquipment()
            .AddProcessJobSubstrateBridge(options => options.SkipsUntouched = false);

        await using var provider = services.BuildServiceProvider();

        var bridge = provider.GetRequiredService<ProcessJobSubstrateBridge>();

        Assert.False(bridge.Options.SkipsUntouched);
        Assert.True(bridge.Options.EndsWorkInProgress);
        Assert.Same(provider.GetRequiredService<ProcessJobSubstrateOptions>(), bridge.Options);
    }

    [Fact]
    public async Task A_process_job_bridge_with_no_tracker_says_so_when_it_is_resolved()
    {
        var services = new ServiceCollection();

        services
            .AddSecsGem(configure: link => link.Mode = HsmsConnectionMode.Passive)
            .UseInMemoryTransport(isActive: false)
            .AddProcessJobEquipment()
            .AddProcessJobSubstrateBridge();

        await using var provider = services.BuildServiceProvider();

        var thrown = Assert.Throws<InvalidOperationException>(
            () => provider.GetRequiredService<ProcessJobSubstrateBridge>());

        Assert.Contains(nameof(SubstrateTracker), thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_control_job_bridge_resolves_attached_so_a_lot_starts_itself()
    {
        var services = new ServiceCollection();

        services
            .AddSecsGem(configure: link => link.Mode = HsmsConnectionMode.Passive)
            .UseInMemoryTransport(isActive: false)
            .AddCarrierEquipment(manager =>
            {
                manager.AddPort(1);
                manager.SetServiceStatus(1, inService: true);
                manager.SetTransferState(1, PortTransferState.ReadyToLoad);
            })
            .AddControlJobs(jobs => jobs.Create("CJ-1", ["CAR-001"]))
            .AddControlJobCarrierBridge();

        await using var provider = services.BuildServiceProvider();

        var bridge = provider.GetRequiredService<ControlJobCarrierBridge>();

        Assert.True(bridge.IsAttached);
        Assert.Same(bridge, provider.GetRequiredService<ControlJobCarrierBridge>());

        var jobs = provider.GetRequiredService<ControlJobManager>();
        var carriers = provider.GetRequiredService<CarrierManager>();

        Assert.True(jobs.Select("CJ-1").IsAccepted);
        carriers.Arrive(1, "CAR-001", SlotMap);

        // A carrier arrived, was agreed, and the lot is running - with no application code
        // between the two standards.
        Assert.Equal(ControlJobState.Executing, jobs.Find("CJ-1")!.State);
    }

    [Fact]
    public async Task The_control_job_conventions_come_from_the_registration()
    {
        var services = new ServiceCollection();

        services
            .AddSecsGem(configure: link => link.Mode = HsmsConnectionMode.Passive)
            .UseInMemoryTransport(isActive: false)
            .AddCarrierEquipment()
            .AddControlJobs()
            .AddControlJobCarrierBridge(options => options.RequiresCarrierAtPort = false);

        await using var provider = services.BuildServiceProvider();

        var bridge = provider.GetRequiredService<ControlJobCarrierBridge>();

        Assert.False(bridge.Options.RequiresCarrierAtPort);
        Assert.True(bridge.Options.IsCarrier("CAR-001"));
        Assert.Same(provider.GetRequiredService<ControlJobCarrierOptions>(), bridge.Options);
    }

    [Fact]
    public async Task A_control_job_bridge_with_no_carrier_manager_says_so_when_it_is_resolved()
    {
        var services = new ServiceCollection();

        services
            .AddSecsGem(configure: link => link.Mode = HsmsConnectionMode.Passive)
            .UseInMemoryTransport(isActive: false)
            .AddControlJobs()
            .AddControlJobCarrierBridge();

        await using var provider = services.BuildServiceProvider();

        var thrown = Assert.Throws<InvalidOperationException>(
            () => provider.GetRequiredService<ControlJobCarrierBridge>());

        Assert.Contains(nameof(CarrierManager), thrown.Message, StringComparison.Ordinal);
    }

    private static ISecsGemBuilder BothJobs(IServiceCollection services)
        => services
            .AddSecsGem(configure: link => link.Mode = HsmsConnectionMode.Passive)
            .UseInMemoryTransport(isActive: false)
            .AddProcessJobEquipment()
            .AddControlJobs();

    private static ProcessJobDefinition In(string processJobId, string carrierId) => new()
    {
        ProcessJobId = processJobId,
        RecipeId = "RECIPE-7",
        Material = ProcessJobMaterial.InCarriers(new ProcessJobCarrier(carrierId)),
    };

    [Fact]
    public async Task A_control_job_and_its_process_jobs_are_joined_by_the_registration_alone()
    {
        var services = new ServiceCollection();

        BothJobs(services)
            .AddCarrierEquipment(manager =>
            {
                manager.AddPort(1);
                manager.SetServiceStatus(1, inService: true);
                manager.SetTransferState(1, PortTransferState.ReadyToLoad);
            })
            .AddControlJobProcessBridge()
            .AddControlJobProcessBridge();

        await using var provider = services.BuildServiceProvider();

        var bridge = provider.GetRequiredService<ControlJobProcessBridge>();
        var processes = provider.GetRequiredService<ProcessJobManager>();
        var controls = provider.GetRequiredService<ControlJobManager>();
        var equipment = provider.GetRequiredService<ControlJobEquipment>();

        Assert.True(bridge.IsAttached);
        Assert.Same(bridge, Assert.Single(provider.GetServices<ControlJobProcessBridge>()));
        Assert.Same(provider.GetRequiredService<ControlJobProcessOptions>(), bridge.Options);

        var properties = new ControlJobProperties { Processing = [new ControlJobProcessing("PJ-1"), new ControlJobProcessing("PJ-2")] };

        Assert.Equal(ServiceErrorCodes.UnknownObjectInstance, controls.Create("CJ-1", properties).Error!.Code);
        Assert.True(processes.Create(In("PJ-1", "CAR-001")).IsAccepted);
        Assert.True(processes.Create(In("PJ-2", "CAR-002")).IsAccepted);
        Assert.True(controls.Create("CJ-1", properties).IsAccepted);
        Assert.True(controls.Select("CJ-1").IsAccepted);
        Assert.True(controls.MaterialReady("CJ-1").IsAccepted);
        Assert.Equal(new ControlJobProcessStatus(0, IsFinished: false), controls.ProcessJobStatus!("PJ-1"));

        // The first one waits until its carrier is there and agreed, and its identifier alone is not enough.
        var carriers = provider.GetRequiredService<CarrierManager>();

        Assert.Equal(["PJ-1"], bridge.BeginNext("CJ-1").Refused.Keys);
        carriers.ArriveUnread(1, "CAR-001");
        Assert.Empty(bridge.BeginNext("CJ-1").ProcessJobs);
        Assert.True(carriers.ReadSlotMap("CAR-001", SlotMap).IsAccepted);
        Assert.True(carriers.Proceed("CAR-001").IsAccepted);
        Assert.Equal(["PJ-1"], bridge.BeginNext("CJ-1").ProcessJobs);
        Assert.True(processes.SetupComplete("PJ-1").IsAccepted);

        // One with two carriers needs both.
        Assert.True(processes.Create(new ProcessJobDefinition
        {
            ProcessJobId = "PJ-3",
            RecipeId = "RECIPE-7",
            Material = ProcessJobMaterial.InCarriers(new ProcessJobCarrier("CAR-001"), new ProcessJobCarrier("CAR-002")),
        }).IsAccepted);
        Assert.False(bridge.Options.MaterialIsReady!(processes.Find("PJ-3")!));

        // And S16F27 reaches the process jobs.
        var refused = equipment.PerformCommand!("CJ-1", ControlJobCommand.Cancel, null);

        Assert.Equal((false, ServiceErrorCodes.CommandNotValidForState), (refused.IsAccepted, refused.Error!.Code));
        Assert.True(equipment.PerformCommand("CJ-1", ControlJobCommand.Stop, ControlJobAction.RemoveJobs).IsAccepted);
        Assert.Equal(ProcessJobState.Stopping, processes.Find("PJ-1")!.State);
        Assert.Null(processes.Find("PJ-2"));
        Assert.True(processes.StopComplete("PJ-1").IsAccepted);
        Assert.Equal(ControlJobCompletion.Stopped, controls.Find("CJ-1")!.Completion);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task The_output_of_a_control_job_is_checked_beside_its_process_jobs(bool withProcesses, bool isProcessBridgeFirst)
    {
        var services = new ServiceCollection();
        var builder = BothJobs(services)
            .AddCarrierEquipment(manager => manager.AddPort(1))
            .AddSubstrateTracking(static _ => { })
            .AddCarrierSubstrateBridge()
            .AddControlJobSubstrateBridge()
            .AddControlJobSubstrateBridge();

        if (withProcesses)
        {
            builder.AddControlJobProcessBridge();
        }

        await using var provider = services.BuildServiceProvider();

        if (isProcessBridgeFirst)
        {
            _ = provider.GetRequiredService<ControlJobProcessBridge>();
        }

        var bridge = provider.GetRequiredService<ControlJobSubstrateBridge>();
        var controls = provider.GetRequiredService<ControlJobManager>();

        Assert.True(bridge.IsAttached);
        Assert.Same(bridge, Assert.Single(provider.GetServices<ControlJobSubstrateBridge>()));
        Assert.True(provider.GetRequiredService<ProcessJobManager>().Create(In("PJ-1", "CAR-001")).IsAccepted);

        static ControlJobProperties Says(string processJobId, params ControlJobMaterialMove[] moves)
            => new() { Processing = [new ControlJobProcessing(processJobId)], MaterialOutput = moves };

        Assert.Equal(
            ServiceErrorCodes.ParametersImproperlySpecified,
            controls.Create("CJ-1", Says("PJ-1", new ControlJobMaterialMove(null, new("CAR-002")))).Error!.Code);
        Assert.Equal(!withProcesses, controls.Create("CJ-2", Says("PJ-9")).IsAccepted);
        Assert.True(controls.Create("CJ-3", Says("PJ-1")).IsAccepted);
    }

    [Fact]
    public async Task A_check_of_the_machines_own_stands_alone()
    {
        var services = new ServiceCollection();
        Func<string, ControlJobProperties, ServiceError?> check = static (_, _) => null;

        BothJobs(services)
            .AddCarrierEquipment(manager => manager.AddPort(1))
            .AddSubstrateTracking(static _ => { })
            .AddCarrierSubstrateBridge()
            .AddControlJobProcessBridge()
            .AddControlJobSubstrateBridge();

        await using var provider = services.BuildServiceProvider();
        var controls = provider.GetRequiredService<ControlJobManager>();

        controls.CheckProperties = check;
        _ = provider.GetRequiredService<ControlJobSubstrateBridge>();

        Assert.Same(check, controls.CheckProperties);
    }

    [Fact]
    public async Task What_the_machine_set_itself_is_left_alone()
    {
        var services = new ServiceCollection();
        Func<string, ControlJobProperties, ServiceError?> check = static (_, _) => null;
        Func<string, ControlJobCommand, ControlJobAction?, ControlJobResult> perform = static (_, _, _) => new ControlJobResult { IsAccepted = true };
        Func<ProcessJob, bool> ready = static _ => true;
        Func<string, ControlJobProcessStatus?> status = static _ => null;

        BothJobs(services)
            .AddCarrierEquipment()
            .AddControlJobProcessBridge(options =>
            {
                options.MaterialIsReady = ready;
                options.ActionWhenUnsaid = ControlJobAction.RemoveJobs;
            });

        await using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<ControlJobManager>().CheckProperties = check;
        provider.GetRequiredService<ControlJobManager>().ProcessJobStatus = status;
        provider.GetRequiredService<ControlJobEquipment>().PerformCommand = perform;

        var bridge = provider.GetRequiredService<ControlJobProcessBridge>();

        Assert.Same(ready, bridge.Options.MaterialIsReady);
        Assert.Equal(ControlJobAction.RemoveJobs, bridge.Options.ActionWhenUnsaid);
        Assert.Same(check, provider.GetRequiredService<ControlJobManager>().CheckProperties);
        Assert.Same(status, provider.GetRequiredService<ControlJobManager>().ProcessJobStatus);
        Assert.Same(perform, provider.GetRequiredService<ControlJobEquipment>().PerformCommand);
    }

    [Fact]
    public async Task Without_carrier_management_no_process_job_waits_for_a_carrier()
    {
        var services = new ServiceCollection();

        BothJobs(services).AddControlJobProcessBridge();

        await using var provider = services.BuildServiceProvider();

        Assert.Null(provider.GetRequiredService<ControlJobProcessBridge>().Options.MaterialIsReady);
    }

    [Fact]
    public async Task The_registration_adds_no_message_of_its_own()
    {
        static ISecsGemBuilder Compose(IServiceCollection services)
            => services
                .AddSecsGem(configure: link => link.Mode = HsmsConnectionMode.Passive)
                .UseInMemoryTransport(isActive: false)
                .AddCarrierEquipment()
                .AddControlJobs();

        var without = new ServiceCollection();
        var with = new ServiceCollection();

        Compose(without);
        Compose(with).AddControlJobCarrierBridge();

        await using var alone = without.BuildServiceProvider();
        await using var bridged = with.BuildServiceProvider();

        var bare = alone.GetRequiredService<ISecsMessageRouter>();
        var joined = bridged.GetRequiredService<ISecsMessageRouter>();

        Assert.NotNull(bridged.GetRequiredService<ControlJobCarrierBridge>());

        // Both ends declare what they declare - E87's S3F17, E94's stream 14 - and the join
        // declares nothing, because a join is behaviour and not a transaction. Comparing the two
        // graphs is the honest form of that claim: asserting an empty router would be false about
        // the container and would say nothing at all about this registration.
        foreach (var stream in new byte[] { 1, 2, 3, 6, 14, 16, 17 })
        {
            for (byte function = 1; function < 64; function += 2)
            {
                Assert.Equal(
                    bare.TryGetHandler(stream, function, out _),
                    joined.TryGetHandler(stream, function, out _));
            }
        }
    }

    [Fact]
    public void A_null_builder_is_rejected()
    {
        Assert.Throws<ArgumentNullException>(
            () => MaterialFlowServiceCollectionExtensions.AddCarrierSubstrateBridge(null!));

        Assert.Throws<ArgumentNullException>(
            () => MaterialFlowServiceCollectionExtensions.AddProcessJobSubstrateBridge(null!));

        Assert.Throws<ArgumentNullException>(
            () => MaterialFlowServiceCollectionExtensions.AddControlJobCarrierBridge(null!));

        Assert.Throws<ArgumentNullException>(
            () => MaterialFlowServiceCollectionExtensions.AddControlJobProcessBridge(null!));

        Assert.Throws<ArgumentNullException>(
            () => MaterialFlowServiceCollectionExtensions.AddControlJobSubstrateBridge(null!));
    }
}
