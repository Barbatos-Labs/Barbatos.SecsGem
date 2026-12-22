// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;
using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.Objects;
using Barbatos.SecsGem.Testing;
using Microsoft.Extensions.Time.Testing;

namespace Barbatos.SecsGem.Carriers.UnitTests;

/// <summary>
/// A real <see cref="CarrierEquipment"/> and a real <see cref="CarrierHost"/> on one transport
/// pair, with object services on both halves.
/// </summary>
/// <remarks>
/// <para>
/// Both halves, because E87 needs both: what a host decides crosses on stream 3, and what the machine
/// found out about a carrier - the slot map among it - is read as attributes over stream 14.
/// </para>
/// <para>
/// The state machines themselves are tested without any of this, in
/// <c>CarrierManagerTests</c>. What a link adds is the part a link can break: a body that does not
/// decode, a refusal that has to survive being turned into <c>CAACK</c> and read back, and an
/// attribute that has to survive being an item.
/// </para>
/// </remarks>
internal sealed class CarrierPair : IAsyncDisposable
{
    private readonly InMemorySecsTransport _active;
    private readonly InMemorySecsTransport _passive;
    private readonly CancellationTokenSource _cts = new();
    private readonly ConcurrentQueue<(byte Stream, byte Function)> _asked;

    private CarrierPair(
        InMemorySecsTransport active,
        InMemorySecsTransport passive,
        HsmsConnection hostLink,
        HsmsConnection equipmentLink,
        CarrierHost host,
        CarrierEquipment equipment,
        CarrierManager manager,
        ObjectServices hostObjects,
        ConcurrentQueue<(byte Stream, byte Function)> asked,
        CatalogueWitness witness)
    {
        _active = active;
        _passive = passive;
        _asked = asked;
        Witness = witness;
        HostLink = hostLink;
        EquipmentLink = equipmentLink;
        Host = host;
        Equipment = equipment;
        Manager = manager;
        HostObjects = hostObjects;

        Running = Task.WhenAll(
            hostLink.RunAsync(_cts.Token),
            equipmentLink.RunAsync(_cts.Token));
    }

    /// <summary>Gets what crossed the link, held against the catalogue.</summary>
    public CatalogueWitness Witness { get; }

    /// <summary>Gets the host end: the one that decides.</summary>
    public CarrierHost Host { get; }

    /// <summary>Gets the equipment end.</summary>
    public CarrierEquipment Equipment { get; }

    /// <summary>Gets the state machines behind the equipment.</summary>
    public CarrierManager Manager { get; }

    /// <summary>Gets the host's object services, for reading carrier attributes over stream 14.</summary>
    public ObjectServices HostObjects { get; }

    /// <summary>Gets the host's connection.</summary>
    public HsmsConnection HostLink { get; }

    /// <summary>Gets the equipment's connection.</summary>
    public HsmsConnection EquipmentLink { get; }

    /// <summary>Gets the task both connections are running under.</summary>
    public Task Running { get; }

    /// <summary>Gets every stream and function the equipment has been asked, in order.</summary>
    public IReadOnlyCollection<(byte Stream, byte Function)> Asked => _asked;

    /// <summary>Gets the running test's own cancellation token.</summary>
    public static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>Starts a pair with one port, in service.</summary>
    /// <param name="answer">Replaces the equipment with bodies the test writes itself.</param>
    /// <param name="configure">Sets the machine up before anything is asked of it.</param>
    /// <param name="tags">What reads and writes the tags of carriers, or null for a machine that cannot.</param>
    /// <param name="equipment">An equipment made elsewhere, in place of one around the pair's own manager.</param>
    /// <returns>The pair.</returns>
    public static CarrierPair Start(
        Func<SecsTransaction, SecsMessage?>? answer = null,
        Action<CarrierManager>? configure = null,
        ICarrierTagAccess? tags = null,
        CarrierEquipment? equipment = null)
    {
        var options = new SecsGemOptions
        {
            DeviceId = 7,
            T3 = TimeSpan.FromSeconds(45),
            LinkTestInterval = TimeSpan.FromMinutes(5),
        };

        var clock = new FakeTimeProvider();
        var (active, passive) = InMemorySecsTransport.CreatePair();

        var manager = new CarrierManager();

        manager.AddPort(1);
        manager.SetServiceStatus(1, inService: true);

        configure?.Invoke(manager);

        CarrierEquipment? pendingEquipment = null;
        ObjectServices? pendingEquipmentObjects = null;

        ConcurrentQueue<(byte Stream, byte Function)> asked = new();
        CatalogueWitness witness = new();
        var equipmentRoutes = new SecsMessageRouterBuilder();

        foreach (var (stream, function) in CarrierEquipment.HandledMessages)
        {
            equipmentRoutes.OnPrimary(stream, function, async (transaction, token) =>
            {
                asked.Enqueue((transaction.S, transaction.F));

                if (answer is null)
                {
                    await pendingEquipment!.HandleAsync(transaction, token).ConfigureAwait(false);
                    return;
                }

                var reply = answer(transaction);

                if (reply is null)
                {
                    return;
                }

                using (reply)
                {
                    if (transaction.ReplyExpected)
                    {
                        await transaction.ReplyAsync(reply, token).ConfigureAwait(false);
                    }
                }
            });
        }

        // And stream 14, out of the same state machines: this is how a host reads a slot map.
        foreach (var (stream, function) in ObjectServices.HandledMessages)
        {
            equipmentRoutes.OnPrimary(stream, function, (transaction, token) =>
            {
                asked.Enqueue((transaction.S, transaction.F));

                return pendingEquipmentObjects!.HandleAsync(transaction, token);
            });
        }

        var equipmentLink = new HsmsConnection(options, witness.Wrap(passive), equipmentRoutes.Build(), clock);

        // The host declares nothing at all, which is what E87 gives it.
        var hostLink = new HsmsConnection(options, witness.Wrap(active), new SecsMessageRouterBuilder().Build(), clock);

        pendingEquipment = equipment ?? new CarrierEquipment(manager, tags);
        pendingEquipmentObjects = new ObjectServices(equipmentLink, new CarrierObjectProvider(manager));

        return new CarrierPair(
            active,
            passive,
            hostLink,
            equipmentLink,
            new CarrierHost(hostLink),
            pendingEquipment,
            manager,
            new ObjectServices(hostLink),
            asked,
            witness);
    }

    /// <summary>Waits for both ends of the link to select.</summary>
    /// <returns>A task that completes once they have.</returns>
    public Task OpenAsync()
        => WaitUntilAsync(() => EquipmentLink.IsSelected && HostLink.IsSelected, "both ends to be selected");

    /// <summary>Sends the equipment a stream 3 primary this library would not write.</summary>
    /// <param name="token">The running test's own token.</param>
    /// <param name="function">F.</param>
    /// <param name="body">What is in it.</param>
    /// <returns>The reply, which is the caller's to dispose.</returns>
    public async Task<SecsMessage> AskAsync(CancellationToken token, byte function, SecsItem? body)
    {
        using var primary = new SecsMessage(3, function, replyExpected: true) { Item = body };

        return await HostLink.SendAsync(primary, token).ConfigureAwait(false);
    }

    /// <summary>Waits for a condition, polling rather than sleeping on a wall clock.</summary>
    /// <param name="condition">The condition.</param>
    /// <param name="what">What is being waited for, for the failure message.</param>
    /// <returns>A task that completes when the condition holds.</returns>
    public static async Task WaitUntilAsync(Func<bool> condition, string what)
    {
        for (var attempt = 0; attempt < 5_000; attempt++)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(1, Token).ConfigureAwait(false);
        }

        Assert.Fail($"Timed out waiting for {what}.");
    }

    /// <summary>Stops everything and waits for the loops to finish.</summary>
    /// <returns>A task that completes once the pair is down.</returns>
    public async ValueTask DisposeAsync()
    {
        await _cts.CancelAsync().ConfigureAwait(false);

        try
        {
            await Running.WaitAsync(TimeSpan.FromSeconds(10), CancellationToken.None).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Expected: that is how the loops stop.
        }
        catch (TimeoutException)
        {
            Assert.Fail("A loop did not stop within ten seconds of being cancelled.");
        }

        await HostLink.DisposeAsync().ConfigureAwait(false);
        await EquipmentLink.DisposeAsync().ConfigureAwait(false);
        await _active.DisposeAsync().ConfigureAwait(false);
        await _passive.DisposeAsync().ConfigureAwait(false);
        _cts.Dispose();
    }
}
