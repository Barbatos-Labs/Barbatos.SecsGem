// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.Objects;
using Microsoft.Extensions.DependencyInjection;

namespace Barbatos.SecsGem.DataSets.UnitTests;

/// <summary>The container wiring.</summary>
public sealed class DataSetHostingTests
{
    [Fact]
    public async Task Each_registration_answers_what_it_should()
    {
        await using var sets = Build(static builder => builder.AddDataSets(new DataSetInMemoryStore()));
        await using var tables = Build(static builder => builder.AddDataTables(new NoTables()));
        await using var asking = Build(static builder => builder.AddDataTables());
        await using var both = Build(static builder => builder.AddDataSets(new DataSetInMemoryStore()).AddDataTables(static _ => new NoTables()));

        Assert.NotNull(sets.GetRequiredService<DataSetPeer>());
        Assert.Null(sets.GetService<DataTablePeer>());
        Assert.NotNull(asking.GetRequiredService<DataTablePeer>());

        for (byte function = 1; function <= 16; function++)
        {
            var (isSet, isTable) = (function % 2 == 1 && function < 10, function % 2 == 1 && function > 10);

            Assert.Equal(isSet, Answers(sets, 13, function));
            Assert.Equal(isTable, Answers(tables, 13, function));
            Assert.False(Answers(asking, 13, function));
            Assert.Equal(isSet || isTable, Answers(both, 13, function));
        }

        for (byte function = 36; function <= 46; function++)
        {
            Assert.Equal(function is 37 or 39 or 41 or 43, Answers(sets, 7, function));
        }

        static bool Answers(ServiceProvider provider, byte stream, byte function)
            => provider.GetRequiredService<ISecsMessageRouter>().TryGetHandler(stream, function, out _);
    }

    [Fact]
    public async Task A_store_that_was_handed_over_is_not_the_containers_to_dispose()
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        using var mine = new DataSetFileStore(directory.Path);
        DataSetFileStore? theirs = null;

        await using (var provider = Build(builder => builder.AddDataSets(mine).AddDataSets(new DataSetInMemoryStore())))
        {
            Assert.Same(mine, provider.GetRequiredService<IDataSetStore>());
        }

        await using (var provider = Build(builder => builder.AddDataSets(_ => theirs = new DataSetFileStore(directory.Path))))
        {
            var made = provider.GetRequiredService<IDataSetStore>();

            Assert.Same(theirs, made);
        }

        await mine.PutAsync(Sets.Of("A", "1"), token);
        await Assert.ThrowsAsync<ObjectDisposedException>(async () => await theirs!.PutAsync(Sets.Of("A", "1"), token));
    }

    [Fact(Timeout = 15_000)]
    public async Task What_is_configured_is_what_is_used()
    {
        var token = TestContext.Current.CancellationToken;
        var (active, passive) = InMemorySecsTransport.CreatePair();

        await using var host = Build(
            static builder => builder.AddDataSets(new DataSetInMemoryStore(), static options => options.ReadLength = 2).AddDataTables(),
            transport: active);
        await using var machine = Build(static builder => builder.AddDataSets(Sets.Store(Sets.Of("A", "abcde"))).AddDataTables(new NoTables()), transport: passive);

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(token);
        var hostLink = host.GetRequiredService<HsmsConnection>();
        var machineLink = machine.GetRequiredService<HsmsConnection>();
        var running = Task.WhenAll(hostLink.RunAsync(stop.Token), machineLink.RunAsync(stop.Token));

        await DataSetPair.WaitUntilAsync(() => hostLink.IsSelected && machineLink.IsSelected, "both ends to be selected");

        var before = hostLink.FastPathFrames + hostLink.SlowPathFrames;

        Assert.Equal("abcde", (await host.GetRequiredService<DataSetPeer>().ReceiveAsync("A", cancellationToken: token)).DataSet!.Content.GetText());

        // Opened, three reads and the end, and closed.
        Assert.Equal(6, hostLink.FastPathFrames + hostLink.SlowPathFrames - before);
        Assert.Equal(ObjectServiceGrant.Granted, await host.GetRequiredService<DataTablePeer>().InquireAsync(1, 1, cancellationToken: token));

        await stop.CancelAsync();
        await running;
    }

    [Fact]
    public void Null_arguments_throw()
    {
        var builder = new ServiceCollection().AddSecsGem().UseInMemoryTransport();

        Assert.Throws<ArgumentNullException>("builder", static () => DataSetServiceCollectionExtensions.AddDataSets(null!, new DataSetInMemoryStore()));
        Assert.Throws<ArgumentNullException>("builder", static () => DataSetServiceCollectionExtensions.AddDataTables(null!));
        Assert.Throws<ArgumentNullException>("builder", static () => DataSetServiceCollectionExtensions.AddDataTables(null!, new NoTables()));
        Assert.Throws<ArgumentNullException>("store", () => builder.AddDataSets((IDataSetStore)null!));
        Assert.Throws<ArgumentNullException>("store", () => builder.AddDataSets((Func<IServiceProvider, IDataSetStore>)null!));
        Assert.Throws<ArgumentNullException>("tables", () => builder.AddDataTables((IDataTableService)null!));
        Assert.Throws<ArgumentNullException>("tables", () => builder.AddDataTables((Func<IServiceProvider, IDataTableService>)null!));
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

    private sealed class NoTables : IDataTableService
    {
        public ValueTask<ObjectServiceGrant> InquireAsync(uint dataId, string objectSpecification, uint length, CancellationToken cancellationToken)
            => ValueTask.FromResult(ObjectServiceGrant.Granted);

        public ValueTask<DataTableReply> ReceiveAsync(DataTableTransfer transfer, CancellationToken cancellationToken)
            => ValueTask.FromResult(DataTableReply.Refused());

        public ValueTask<DataTableResult> GetAsync(DataTableRequest request, CancellationToken cancellationToken)
            => ValueTask.FromResult(DataTableResult.Refused());
    }
}
