// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.DependencyInjection;

namespace Barbatos.SecsGem.Objects.UnitTests;

/// <summary>
/// The container wiring for E39's enhanced stream 2, and the decision it encodes: which end this
/// is.
/// </summary>
public class EnhancedHostingTests
{
    private static ServiceProvider Build(
        bool answering,
        bool twice = false,
        bool alsoStreamFourteen = false,
        IEnhancedServiceProvider? mine = null)
    {
        var services = new ServiceCollection();

        if (mine is not null)
        {
            services.AddSingleton(mine);
        }

        var builder = services
            .AddSecsGem(configure: link =>
            {
                link.DeviceId = 7;
                link.Mode = answering ? HsmsConnectionMode.Passive : HsmsConnectionMode.Active;
            })
            .UseInMemoryTransport(isActive: !answering);

        if (answering)
        {
            builder.AddEnhancedServiceProvider<EnhancedInMemoryProvider>();

            if (twice)
            {
                builder.AddEnhancedServiceProvider<EnhancedInMemoryProvider>();
            }
        }
        else
        {
            builder.AddEnhancedServices();
        }

        if (alsoStreamFourteen)
        {
            builder.AddObjectProvider();
        }

        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task The_asking_end_resolves_and_declares_nothing()
    {
        await using var provider = Build(answering: false);

        var host = provider.GetRequiredService<EnhancedServicesHost>();
        var router = provider.GetRequiredService<ISecsMessageRouter>();

        Assert.NotNull(host);
        Assert.Same(host, provider.GetRequiredService<EnhancedServicesHost>());

        foreach (var (stream, function) in EnhancedServicesEquipment.HandledMessages)
        {
            Assert.False(
                router.TryGetHandler(stream, function, out _),
                $"S{stream}F{function} should have no handler on a host");
        }
    }

    [Fact]
    public async Task The_answering_end_declares_the_command()
    {
        await using var provider = Build(answering: true);

        var router = provider.GetRequiredService<ISecsMessageRouter>();

        Assert.Single(EnhancedServicesEquipment.HandledMessages);
        Assert.IsType<EnhancedInMemoryProvider>(provider.GetRequiredService<IEnhancedServiceProvider>());

        foreach (var (stream, function) in EnhancedServicesEquipment.HandledMessages)
        {
            Assert.True(
                router.TryGetHandler(stream, function, out var handler),
                $"S{stream}F{function} should have a handler");

            Assert.NotNull(handler);
        }
    }

    [Fact]
    public async Task A_provider_already_registered_keeps_its_place()
    {
        var mine = new EnhancedInMemoryProvider();

        mine.AddObject("PM1");

        var services = new ServiceCollection();

        services.AddSingleton<IEnhancedServiceProvider>(mine);

        services
            .AddSecsGem(configure: link => link.Mode = HsmsConnectionMode.Passive)
            .UseInMemoryTransport(isActive: false)
            .AddEnhancedServiceProvider<EnhancedInMemoryProvider>();

        await using var provider = services.BuildServiceProvider();

        Assert.Same(mine, provider.GetRequiredService<IEnhancedServiceProvider>());
        Assert.Same(mine, provider.GetRequiredService<EnhancedServicesEquipment>().Provider);
    }

    [Fact]
    public async Task Adding_it_twice_is_not_a_start_up_failure()
    {
        await using var provider = Build(answering: true, twice: true);

        var router = provider.GetRequiredService<ISecsMessageRouter>();

        Assert.True(router.TryGetHandler(2, 49, out _));
        Assert.NotNull(provider.GetRequiredService<EnhancedServicesEquipment>());
    }

    [Fact]
    public async Task Both_halves_of_E39_answer_on_one_machine()
    {
        await using var provider = Build(answering: true, alsoStreamFourteen: true);

        var router = provider.GetRequiredService<ISecsMessageRouter>();

        foreach (var (stream, function) in EnhancedServicesEquipment.HandledMessages.Concat(ObjectServices.HandledMessages))
        {
            Assert.True(
                router.TryGetHandler(stream, function, out _),
                $"S{stream}F{function} should have a handler");
        }

        Assert.NotNull(provider.GetRequiredService<ObjectServices>());
        Assert.NotNull(provider.GetRequiredService<EnhancedServicesEquipment>());
    }

    [Fact]
    public void A_builder_nobody_passed_throws()
    {
        Assert.Throws<ArgumentNullException>(() => ((ISecsGemBuilder)null!).AddEnhancedServices());
        Assert.Throws<ArgumentNullException>(() =>
            ((ISecsGemBuilder)null!).AddEnhancedServiceProvider<EnhancedInMemoryProvider>());
    }
}
