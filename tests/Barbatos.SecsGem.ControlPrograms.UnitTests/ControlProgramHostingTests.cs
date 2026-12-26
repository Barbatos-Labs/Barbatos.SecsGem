// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.DependencyInjection;

namespace Barbatos.SecsGem.ControlPrograms.UnitTests;

/// <summary>The container wiring: one registration, whichever end it is.</summary>
public sealed class ControlProgramHostingTests
{
    [Fact]
    public async Task One_registration_gives_an_end_that_answers_both_requests()
    {
        await using var provider = Build(builder => builder.AddControlPrograms());
        var router = provider.GetRequiredService<ISecsMessageRouter>();

        Assert.NotNull(provider.GetRequiredService<ControlProgramPeer>());
        Assert.IsType<ControlProgramSource>(provider.GetRequiredService<IControlProgramSource>());

        for (byte function = 1; function <= 16; function++)
        {
            Assert.Equal(function is 1 or 3, router.TryGetHandler(8, function, out _));
        }
    }

    [Fact]
    public async Task A_source_somebody_registered_first_is_the_one_that_is_used()
    {
        var mine = new ControlProgramSource();

        await using var given = Build(builder => builder.AddControlPrograms(mine));
        await using var typed = Build(builder => builder.AddControlPrograms<OtherSource>());
        await using var first = Build(builder => builder.AddControlPrograms(), services => services.AddSingleton<IControlProgramSource>(mine));

        Assert.Same(mine, given.GetRequiredService<IControlProgramSource>());
        Assert.IsType<OtherSource>(typed.GetRequiredService<IControlProgramSource>());
        Assert.Same(mine, first.GetRequiredService<IControlProgramSource>());
    }

    [Fact]
    public async Task Adding_it_twice_is_not_a_start_up_failure()
    {
        await using var provider = Build(builder => builder.AddControlPrograms().AddControlPrograms());

        Assert.NotNull(provider.GetRequiredService<ControlProgramPeer>());
    }

    [Fact]
    public void Null_arguments_throw()
    {
        var builder = new ServiceCollection().AddSecsGem().UseInMemoryTransport();

        Assert.Throws<ArgumentNullException>("builder", () => ControlProgramServiceCollectionExtensions.AddControlPrograms(null!));
        Assert.Throws<ArgumentNullException>("builder", () => ControlProgramServiceCollectionExtensions.AddControlPrograms(null!, new ControlProgramSource()));
        Assert.Throws<ArgumentNullException>("source", () => builder.AddControlPrograms(null!));
    }

    private static ServiceProvider Build(Action<ISecsGemBuilder> configure, Action<IServiceCollection>? before = null)
    {
        var services = new ServiceCollection();

        before?.Invoke(services);
        configure(services.AddSecsGem().UseInMemoryTransport());

        return services.BuildServiceProvider();
    }

    private sealed class OtherSource : IControlProgramSource
    {
        public ValueTask<ReadOnlyMemory<byte>?> GetBootProgramAsync(CancellationToken cancellationToken) => default;

        public ValueTask<ReadOnlyMemory<byte>?> GetExecutiveProgramAsync(CancellationToken cancellationToken) => default;
    }
}
