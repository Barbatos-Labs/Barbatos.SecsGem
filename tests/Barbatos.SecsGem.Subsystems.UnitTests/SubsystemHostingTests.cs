// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.DependencyInjection;

namespace Barbatos.SecsGem.Subsystems.UnitTests;

/// <summary>The container wiring of the two ends.</summary>
public sealed class SubsystemHostingTests
{
    [Fact]
    public async Task The_subsystems_end_answers_the_eight_primaries_and_the_hosts_none()
    {
        await using var machine = Build(static builder => builder.AddSubsystemEquipment<SubsystemInMemoryService>());
        await using var host = Build(static builder => builder.AddSubsystemHost());

        Assert.NotNull(machine.GetRequiredService<SubsystemEquipment>());
        Assert.NotNull(host.GetRequiredService<SubsystemHost>());

        for (byte function = 1; function <= 18; function++)
        {
            Assert.Equal(
                function is <= 15 && function % 2 == 1,
                machine.GetRequiredService<ISecsMessageRouter>().TryGetHandler(18, function, out _));
            Assert.False(host.GetRequiredService<ISecsMessageRouter>().TryGetHandler(18, function, out _));
        }
    }

    [Fact]
    public async Task A_service_somebody_registered_first_is_the_one_that_is_used()
    {
        var mine = new SubsystemInMemoryService();

        await using var given = Build(builder => builder.AddSubsystemEquipment(mine));
        await using var typed = Build(static builder => builder.AddSubsystemEquipment<RecordingService>());
        await using var first = Build(
            static builder => builder.AddSubsystemEquipment<RecordingService>(),
            services => services.AddSingleton<ISubsystemService>(mine));

        Assert.Same(mine, given.GetRequiredService<ISubsystemService>());
        Assert.IsType<RecordingService>(typed.GetRequiredService<ISubsystemService>());
        Assert.Same(mine, first.GetRequiredService<ISubsystemService>());
    }

    [Fact]
    public async Task Both_ends_and_either_twice_is_not_a_start_up_failure()
    {
        await using var provider = Build(static builder => builder
            .AddSubsystemEquipment<SubsystemInMemoryService>()
            .AddSubsystemEquipment<SubsystemInMemoryService>()
            .AddSubsystemHost()
            .AddSubsystemHost());

        Assert.NotNull(provider.GetRequiredService<SubsystemEquipment>());
        Assert.NotNull(provider.GetRequiredService<SubsystemHost>());
        Assert.NotNull(provider.GetRequiredService<ISecsMessageRouter>());
    }

    [Fact]
    public void Null_arguments_throw()
    {
        var builder = new ServiceCollection().AddSecsGem().UseInMemoryTransport();

        Assert.Throws<ArgumentNullException>("builder", static () => SubsystemServiceCollectionExtensions.AddSubsystemHost(null!));
        Assert.Throws<ArgumentNullException>(
            "builder", static () => SubsystemServiceCollectionExtensions.AddSubsystemEquipment(null!, new SubsystemInMemoryService()));
        Assert.Throws<ArgumentNullException>(
            "builder", static () => SubsystemServiceCollectionExtensions.AddSubsystemEquipment<SubsystemInMemoryService>(null!));
        Assert.Throws<ArgumentNullException>("service", () => builder.AddSubsystemEquipment(null!));
        Assert.Throws<ArgumentNullException>("service", static () => new SubsystemEquipment(null!));
        Assert.Throws<ArgumentNullException>("connection", static () => new SubsystemHost(null!));
    }

    private static ServiceProvider Build(Action<ISecsGemBuilder> configure, Action<IServiceCollection>? before = null)
    {
        var services = new ServiceCollection();

        before?.Invoke(services);
        configure(services.AddSecsGem().UseInMemoryTransport());

        return services.BuildServiceProvider();
    }
}
