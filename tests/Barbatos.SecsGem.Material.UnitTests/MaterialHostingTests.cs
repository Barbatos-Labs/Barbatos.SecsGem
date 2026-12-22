// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.DependencyInjection;

namespace Barbatos.SecsGem.Material.UnitTests;

/// <summary>The container wiring: an end needs the connection, which needs the router the end is registered into.</summary>
public sealed class MaterialHostingTests
{
    public static TheoryData<string> Registrations => ["equipment", "host", "handoff", "jobs", "job host", "partner"];

    /// <summary>Called twice, because a second call used to fail at start-up with a route already taken.</summary>
    [Theory]
    [MemberData(nameof(Registrations))]
    public async Task Each_registration_answers_its_own_messages_and_no_others(string name)
    {
        var (add, end, messages) = Registration(name);
        await using var provider = Build(builder => add(add(builder)));

        Assert.Same(provider.GetRequiredService(end), provider.GetRequiredService(end));

        var router = provider.GetRequiredService<ISecsMessageRouter>();
        var answered =
            from stream in (byte[])[3, 4]
            from function in Enumerable.Range(1, 63)
            where router.TryGetHandler(stream, (byte)function, out _)
            select (stream, (byte)function);

        Assert.Equal(messages.Order(), answered.Order());
    }

    [Fact]
    public async Task Everything_a_machine_has_goes_on_one_link()
    {
        await using var provider = Build(static builder => builder
            .AddMaterialEquipment()
            .AddMaterialHandoff()
            .AddMaterialTransferJobs()
            .AddMaterialTransferPartner());

        Assert.NotNull(provider.GetRequiredService<HsmsConnection>());
        Assert.IsType<MaterialInMemorySource>(provider.GetRequiredService<IMaterialSource>());
    }

    [Fact]
    public async Task A_source_already_registered_is_used()
    {
        var mine = new MaterialInMemorySource();
        await using var provider = Build(static builder => builder.AddMaterialEquipment(), services => services.AddSingleton<IMaterialSource>(mine));

        Assert.Same(mine, provider.GetRequiredService<IMaterialSource>());
    }

    private static (Func<ISecsGemBuilder, ISecsGemBuilder> Add, Type End, IReadOnlyList<(byte Stream, byte Function)> Messages) Registration(string name)
        => name switch
        {
            "equipment" => (static builder => builder.AddMaterialEquipment(), typeof(MaterialEquipment), MaterialEquipment.HandledMessages),
            "host" => (static builder => builder.AddMaterialHost(), typeof(MaterialHost), MaterialHost.HandledMessages),
            "handoff" => (static builder => builder.AddMaterialHandoff(), typeof(MaterialHandoff), MaterialHandoff.HandledMessages),
            "jobs" => (static builder => builder.AddMaterialTransferJobs(), typeof(MaterialTransferJobs), MaterialTransferJobs.EquipmentMessages),
            "job host" => (static builder => builder.AddMaterialTransferJobHost(), typeof(MaterialTransferJobs), MaterialTransferJobs.HostMessages),
            _ => (static builder => builder.AddMaterialTransferPartner(), typeof(MaterialTransferPartner), MaterialTransferPartner.HandledMessages),
        };

    private static ServiceProvider Build(Func<ISecsGemBuilder, ISecsGemBuilder> add, Action<IServiceCollection>? before = null)
    {
        var services = new ServiceCollection();
        before?.Invoke(services);

        _ = add(services
            .AddSecsGem(configure: static link => link.Mode = HsmsConnectionMode.Passive)
            .UseInMemoryTransport(isActive: false));

        return services.BuildServiceProvider();
    }
}
