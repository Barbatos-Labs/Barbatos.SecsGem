// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.Objects;
using Microsoft.Extensions.DependencyInjection;

namespace Barbatos.SecsGem.Carriers.UnitTests;

/// <summary>
/// The container wiring, where E87 needing two streams becomes one registration or two bugs.
/// </summary>
public class CarrierHostingTests
{
    private static ServiceProvider BuildEquipment(Action<CarrierManager>? configure = null)
    {
        var services = new ServiceCollection();

        services
            .AddSecsGem(configure: link =>
            {
                link.DeviceId = 7;
                link.Mode = HsmsConnectionMode.Passive;
            })
            .UseInMemoryTransport(isActive: false)
            .AddCarrierEquipment(configure ?? (manager =>
            {
                manager.AddPort(1);
                manager.AddPort(2);
            }));

        return services.BuildServiceProvider();
    }

    private static ServiceProvider BuildHost()
    {
        var services = new ServiceCollection();

        services
            .AddSecsGem(configure: link =>
            {
                link.DeviceId = 7;
                link.Mode = HsmsConnectionMode.Active;
            })
            .UseInMemoryTransport(isActive: true)
            .AddCarrierHost();

        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task The_equipment_graph_resolves_despite_the_cycle()
    {
        await using var provider = BuildEquipment();

        var equipment = provider.GetRequiredService<CarrierEquipment>();

        Assert.NotNull(equipment);
        Assert.Same(provider.GetRequiredService<CarrierEquipment>(), equipment);
        Assert.Same(provider.GetRequiredService<CarrierManager>(), provider.GetRequiredService<CarrierManager>());
    }

    [Fact]
    public async Task The_equipment_declares_both_halves_of_E87()
    {
        await using var provider = BuildEquipment();

        var router = provider.GetRequiredService<ISecsMessageRouter>();

        // A machine that registered only the actions would answer every S3F17 and never give up a
        // slot map.
        foreach (var (stream, function) in CarrierEquipment.HandledMessages)
        {
            Assert.True(router.TryGetHandler(stream, function, out _), $"S{stream}F{function} should have a handler");
        }

        foreach (var (stream, function) in ObjectServices.HandledMessages)
        {
            Assert.True(router.TryGetHandler(stream, function, out _), $"S{stream}F{function} should have a handler");
        }

        Assert.Equal([17, 19, 25, 27, 29, 31], CarrierEquipment.HandledMessages.Select(one => (int)one.Function));
    }

    [Fact]
    public async Task The_object_provider_the_equipment_registers_is_the_carrier_one()
    {
        await using var provider = BuildEquipment();

        // Which is what makes the attributes E87 defines readable: the generic in-memory provider
        // would answer stream 14 with objects nobody put there.
        Assert.IsType<CarrierObjectProvider>(provider.GetRequiredService<IObjectProvider>());
        Assert.True(provider.GetRequiredService<ObjectServices>().CanAnswer);
    }

    [Fact]
    public async Task The_ports_declared_at_registration_are_there_and_out_of_service()
    {
        await using var provider = BuildEquipment();

        var manager = provider.GetRequiredService<CarrierManager>();

        Assert.Equal(2, manager.Ports.Count);
        Assert.All(manager.Ports, port => Assert.Equal(PortTransferState.OutOfService, port.TransferState));
    }

    [Fact]
    public async Task A_machine_that_declares_no_port_refuses_every_action_that_names_one()
    {
        await using var provider = BuildEquipment(configure: _ => { });

        var manager = provider.GetRequiredService<CarrierManager>();

        Assert.Empty(manager.Ports);

        var refusal = manager.Perform(new PortActionRequest { Action = PortActions.ReserveAtPort, PortId = 1 });

        // Ports are hardware: a host cannot invent one by naming it.
        Assert.Equal(ServiceErrorCodes.LoadPortDoesNotExist, Assert.Single(refusal.Errors).Code);
    }

    [Fact]
    public async Task The_host_resolves_can_ask_and_declares_nothing()
    {
        await using var provider = BuildHost();

        var host = provider.GetRequiredService<CarrierHost>();
        var router = provider.GetRequiredService<ISecsMessageRouter>();

        Assert.NotNull(host);

        // E87 gives a host no primary to answer, so an empty routing table is the correct outcome.
        foreach (var (stream, function) in CarrierEquipment.HandledMessages)
        {
            Assert.False(router.TryGetHandler(stream, function, out _), $"a host should not answer S{stream}F{function}");
        }

        // But it does get object services, because a host that cannot read a carrier's attributes
        // is half of one - and with no provider of its own it declares nothing for those either.
        var objects = provider.GetRequiredService<ObjectServices>();

        Assert.False(objects.CanAnswer);
        Assert.False(router.TryGetHandler(14, 1, out _));
    }

    /// <summary>What reads the tags of carriers is the application's, and is found when there is one.</summary>
    [Theory(Timeout = 15_000)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_equipment_takes_the_tag_reader_that_is_registered(bool isRegistered)
    {
        var tags = new RecordingTags();
        var services = new ServiceCollection();

        if (isRegistered)
        {
            services.AddSingleton<ICarrierTagAccess>(tags);
        }

        services
            .AddSecsGem(configure: link => link.Mode = HsmsConnectionMode.Passive)
            .UseInMemoryTransport(isActive: false)
            .AddCarrierEquipment();

        await using var provider = services.BuildServiceProvider();

        // Through the resolved equipment and not the container's connection, which nobody runs here.
        var equipment = provider.GetRequiredService<CarrierEquipment>();
        await using var pair = CarrierPair.Start(equipment: equipment);
        await pair.OpenAsync();

        var read = await pair.Host.ReadTagAsync(
            new CarrierTagRequest { LocationId = "LP1" },
            TestContext.Current.CancellationToken);

        Assert.Equal(isRegistered, read.Result.IsAccepted);
        Assert.Equal(isRegistered ? 1 : 0, tags.Asked.Count);
    }

    [Fact]
    public async Task A_provider_already_registered_is_composed_with_the_carrier_one()
    {
        var services = new ServiceCollection();
        var mine = new ObjectInMemoryProvider();

        mine.Add(new ObjectName("ControlJob", "JOB-7"));

        services.AddSingleton<IObjectProvider>(mine);

        services
            .AddSecsGem(configure: link => link.Mode = HsmsConnectionMode.Passive)
            .UseInMemoryTransport(isActive: false)
            .AddCarrierEquipment(manager => manager.AddPort(1));

        await using var provider = services.BuildServiceProvider();

        // An application whose objects go beyond carriers and ports keeps them: stream 14 answers
        // for both, because the providers compose rather than replacing each other.
        var composite = Assert.IsType<CompositeObjectProvider>(
            provider.GetRequiredService<ObjectServices>().Provider);

        Assert.Contains(mine, composite.Providers);
        Assert.Contains(composite.Providers, candidate => candidate is CarrierObjectProvider);

        var types = await composite.GetObjectTypesAsync(TestContext.Current.CancellationToken);

        Assert.Contains("ControlJob", types);
        Assert.Contains(CarrierObjectProvider.CarrierType, types);
    }

    /// <summary>Registering the equipment twice declares both halves of E87 once.</summary>
    /// <remarks>
    /// Both halves is what makes this worth a test here: the carrier primaries are this package's own
    /// set and stream 14 is the object services package's, so a second call has two chances to
    /// collide. The services were already idempotent through
    /// <c>TryAdd</c>; <c>DeclareOnce</c> on the builder is where the routes caught up.
    /// </remarks>
    [Fact]
    public async Task Registering_the_equipment_twice_declares_both_halves_once()
    {
        var services = new ServiceCollection();

        services
            .AddSecsGem(configure: link => link.Mode = HsmsConnectionMode.Passive)
            .UseInMemoryTransport(isActive: false)
            .AddCarrierEquipment(manager => manager.AddPort(1))
            .AddCarrierEquipment(manager => manager.AddPort(2));

        await using var provider = services.BuildServiceProvider();

        var router = provider.GetRequiredService<ISecsMessageRouter>();

        foreach (var (stream, function) in CarrierEquipment.HandledMessages.Concat(ObjectServices.HandledMessages))
        {
            Assert.True(router.TryGetHandler(stream, function, out _), $"S{stream}F{function} should have a handler");
        }

        // And the first registration's configure is the one that ran, because the manager is a
        // TryAdd singleton: one port, not two, which is the same "first one wins" the services
        // have always had.
        Assert.Equal(1, Assert.Single(provider.GetRequiredService<CarrierManager>().Ports).PortId);
    }
}
