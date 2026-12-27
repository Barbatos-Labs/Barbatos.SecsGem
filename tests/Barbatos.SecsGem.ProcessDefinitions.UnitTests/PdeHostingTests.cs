// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.DependencyInjection;

namespace Barbatos.SecsGem.ProcessDefinitions.UnitTests;

/// <summary>What the registration declares, and what is made of what is in the container.</summary>
public sealed class PdeHostingTests
{
    private static readonly (byte Stream, byte Function)[] All = [.. Enumerable.Range(1, 10).Select(static number => ((byte)19, (byte)((number * 2) - 1)))];

    [Fact]
    public void Every_primary_of_the_stream_is_in_one_of_the_lists()
        => Assert.Equal(All, PdePeer.HandledMessages.Concat(PdePeer.LibraryMessages).Concat(PdePeer.ExecutorMessages).Order());

    [Fact]
    public async Task An_end_declares_what_it_can_answer()
    {
        await using var host = Build(static builder => builder.AddProcessDefinitions());
        Assert.Equal(PdePeer.HandledMessages, Declared(host));

        await using var library = Build(static builder => builder.AddPdeLibrary(static _ => new Application()));
        Assert.Equal(PdePeer.HandledMessages.Concat(PdePeer.LibraryMessages).Order(), Declared(library));

        await using var executor = Build(static builder => builder.AddPdeExecutor(static _ => new Application()));
        Assert.Equal(PdePeer.HandledMessages.Concat(PdePeer.ExecutorMessages).Order(), Declared(executor));

        await using var machine = Build(static builder => builder.AddPdeLibrary(static _ => new Application()).AddPdeExecutor(static _ => new Application()));
        Assert.Equal(All, Declared(machine));
        Assert.Same(machine.GetRequiredService<PdePeer>(), machine.GetRequiredService<PdePeer>());

        static IEnumerable<(byte Stream, byte Function)> Declared(ServiceProvider provider)
        {
            var router = provider.GetRequiredService<ISecsMessageRouter>();

            return All.Where(one => router.TryGetHandler(one.Stream, one.Function, out _));
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task What_is_in_the_container_is_what_answers()
    {
        var token = TestContext.Current.CancellationToken;
        var (active, passive) = InMemorySecsTransport.CreatePair();
        var application = new Application { Deletions = [new("a", PdeDeleteStatus.Locked)] };

        await using var host = Build(static builder => builder.AddProcessDefinitions(), active);
        await using var machine = Build(builder => builder.AddPdeLibrary(_ => application).AddPdeExecutor(_ => application), passive);

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(token);
        var hostLink = host.GetRequiredService<HsmsConnection>();
        var machineLink = machine.GetRequiredService<HsmsConnection>();
        var running = Task.WhenAll(hostLink.RunAsync(stop.Token), machineLink.RunAsync(stop.Token));

        await PdePair.WaitUntilAsync(() => hostLink.IsSelected && machineLink.IsSelected, "both ends to be selected");

        var peer = host.GetRequiredService<PdePeer>();
        Assert.True((await peer.ListAsync(new PdeQuery(), token)).IsSuccessful);
        Assert.Equal(application.Deletions, await peer.DeleteAsync(["a"], token));

        await stop.CancelAsync();
        await running;
    }

    [Fact(Timeout = 15_000)]
    public async Task An_end_without_what_would_answer_says_so_and_another_message_is_left_alone()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await PdePair.OpenAsync(new PdePair.Setup { MachineIsBare = true });

        foreach (var function in PdePeer.LibraryMessages.Concat(PdePeer.ExecutorMessages).Select(static one => one.Function))
        {
            using var primary = new SecsMessage(19, function, replyExpected: false);
            await pair.HostLink.PostAsync(primary, token);
        }

        foreach (var (stream, function) in new (byte, byte)[] { (1, 1), (19, 21) })
        {
            using var strange = new SecsMessage(stream, function, replyExpected: false);
            await pair.HostLink.PostAsync(strange, token);
        }

        Assert.Equal(PdeGrant.Granted, await pair.Host.InquireAsync(1, token));
        Assert.Equal(8, pair.Thrown.Count);
        Assert.All(pair.Thrown, static one => Assert.StartsWith("This end was made without", Assert.IsType<InvalidOperationException>(one).Message, StringComparison.Ordinal));
        Assert.Equal(
            ["S1F1 reached the handler of stream 19, which does not answer it.", "S19F21 reached the handler of stream 19, which does not answer it."],
            pair.MachineLog.From(Microsoft.Extensions.Logging.LogLevel.Warning));
    }

    [Fact]
    public void Null_arguments_throw()
    {
        var builder = new ServiceCollection().AddSecsGem().UseInMemoryTransport();

        Assert.Throws<ArgumentNullException>("builder", static () => ProcessDefinitionServiceCollectionExtensions.AddProcessDefinitions(null!));
        Assert.Throws<ArgumentNullException>("builder", static () => ProcessDefinitionServiceCollectionExtensions.AddPdeLibrary(null!, static _ => new Application()));
        Assert.Throws<ArgumentNullException>("builder", static () => ProcessDefinitionServiceCollectionExtensions.AddPdeExecutor(null!, static _ => new Application()));
        Assert.Throws<ArgumentNullException>("library", () => builder.AddPdeLibrary(null!));
        Assert.Throws<ArgumentNullException>("executor", () => builder.AddPdeExecutor(null!));
    }

    private static ServiceProvider Build(Action<ISecsGemBuilder> configure, ISecsTransport? transport = null)
    {
        var services = new ServiceCollection();

        configure(services.AddSecsGem().UseInMemoryTransport());

        if (transport is not null)
        {
            services.AddSingleton(transport);
        }

        return services.BuildServiceProvider();
    }
}
