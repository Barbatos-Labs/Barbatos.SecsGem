// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.Testing;
using Microsoft.Extensions.Time.Testing;

namespace Barbatos.SecsGem.Material.UnitTests;

/// <summary>Everything this package has, at both ends of one link, with a witness reading what crosses.</summary>
/// <remarks>
/// The timeouts run on a fake clock that nobody advances, so a reply that never comes hangs. Every test
/// has a timeout of its own.
/// </remarks>
internal sealed class MaterialPair : IAsyncDisposable
{
    private readonly InMemorySecsTransport _active;
    private readonly InMemorySecsTransport _passive;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _running;

    private MaterialPair(IMaterialSource? source, Func<SecsTransaction, SecsMessage>? script)
    {
        var options = new SecsGemOptions { DeviceId = 7 };
        var clock = new FakeTimeProvider();

        (_active, _passive) = InMemorySecsTransport.CreatePair();

        var machineRoutes = new SecsMessageRouterBuilder();
        var hostRoutes = new SecsMessageRouterBuilder();

        Route(machineRoutes, script, MaterialEquipment.HandledMessages, () => Equipment!.HandleAsync);
        Route(machineRoutes, script, MaterialHandoff.HandledMessages, () => MachineHandoff!.HandleAsync);
        Route(machineRoutes, script, MaterialTransferJobs.EquipmentMessages, () => MachineJobs!.HandleAsync);
        Route(machineRoutes, script, MaterialTransferPartner.HandledMessages, () => MachinePartner!.HandleAsync);
        Route(hostRoutes, script, MaterialHost.HandledMessages, () => Host!.HandleAsync);
        Route(hostRoutes, script, MaterialHandoff.HandledMessages, () => HostHandoff!.HandleAsync);
        Route(hostRoutes, script, MaterialTransferJobs.HostMessages, () => HostJobs!.HandleAsync);
        Route(hostRoutes, script, MaterialTransferPartner.HandledMessages, () => OtherPartner!.HandleAsync);

        MachineLink = new HsmsConnection(options, Witness.Wrap(_passive), machineRoutes.Build(), clock);
        HostLink = new HsmsConnection(options, Witness.Wrap(_active), hostRoutes.Build(), clock);

        Equipment = new MaterialEquipment(source ?? Source, MachineLink);
        MachineHandoff = new MaterialHandoff(MachineLink, HandoffLog);
        MachineJobs = new MaterialTransferJobs(MachineLink);
        MachinePartner = new MaterialTransferPartner(MachineLink, PartnerLog);
        Host = new MaterialHost(HostLink);
        HostHandoff = new MaterialHandoff(HostLink);
        HostJobs = new MaterialTransferJobs(HostLink);
        OtherPartner = new MaterialTransferPartner(HostLink);

        _running = Task.WhenAll(HostLink.RunAsync(_cts.Token), MachineLink.RunAsync(_cts.Token));
    }

    public CatalogueWitness Witness { get; } = new();

    public MaterialInMemorySource Source { get; } = new();

    public HsmsConnection HostLink { get; }

    public HsmsConnection MachineLink { get; }

    public MaterialEquipment Equipment { get; }

    public MaterialHost Host { get; }

    public MaterialHandoff MachineHandoff { get; }

    public MaterialHandoff HostHandoff { get; }

    public MaterialTransferJobs MachineJobs { get; }

    public MaterialTransferJobs HostJobs { get; }

    public MaterialTransferPartner MachinePartner { get; }

    /// <summary>Gets the other machine, which sits on the host's end of the link.</summary>
    public MaterialTransferPartner OtherPartner { get; }

    public RecordingLogger<MaterialHandoff> HandoffLog { get; } = new();

    public RecordingLogger<MaterialTransferPartner> PartnerLog { get; } = new();

    /// <summary>Starts a pair and waits until both ends are selected.</summary>
    /// <param name="source">What the machine answers from. Null is <see cref="Source"/>.</param>
    /// <param name="reply">The body of every reply, in place of the ends' own.</param>
    /// <param name="arrived">Told of every primary that such a reply answers, or that has none.</param>
    /// <returns>The pair.</returns>
    public static async Task<MaterialPair> OpenAsync(
        IMaterialSource? source = null,
        Func<SecsItem?>? reply = null,
        Action<SecsMessage>? arrived = null)
    {
        var pair = new MaterialPair(
            source,
            reply is null
                ? null
                : transaction =>
                {
                    arrived?.Invoke(transaction.Message);

                    return new SecsMessage(transaction.S, (byte)(transaction.F + 1), replyExpected: false) { Item = reply() };
                });

        await WaitUntilAsync(() => pair.MachineLink.IsSelected && pair.HostLink.IsSelected, "both ends to be selected");

        return pair;
    }

    /// <summary>Sends a body the test wrote, from the host's end.</summary>
    public static Task<SecsMessage> AskAsync(HsmsConnection link, byte stream, byte function, SecsItem? body, CancellationToken token)
        => SendAsync(link, stream, function, body, token);

    /// <summary>Posts a body the test wrote.</summary>
    public static async Task PostAsync(HsmsConnection link, byte stream, byte function, SecsItem? body, CancellationToken token)
    {
        using var message = new SecsMessage(stream, function, replyExpected: false) { Item = body };

        await link.PostAsync(message, token);
    }

    public static async Task WaitUntilAsync(Func<bool> condition, string what)
    {
        for (var attempt = 0; attempt < 400; attempt++)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(1, TestContext.Current.CancellationToken).ConfigureAwait(false);
        }

        Assert.Fail($"Timed out waiting for {what}.");
    }

    public async ValueTask DisposeAsync()
    {
        await _cts.CancelAsync().ConfigureAwait(false);

        try
        {
            await _running.WaitAsync(TimeSpan.FromSeconds(10), CancellationToken.None).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // That is how the loops stop.
        }

        await HostLink.DisposeAsync().ConfigureAwait(false);
        await MachineLink.DisposeAsync().ConfigureAwait(false);
        await _active.DisposeAsync().ConfigureAwait(false);
        await _passive.DisposeAsync().ConfigureAwait(false);
        _cts.Dispose();
    }

    private static async Task<SecsMessage> SendAsync(HsmsConnection link, byte stream, byte function, SecsItem? body, CancellationToken token)
    {
        using var message = new SecsMessage(stream, function, replyExpected: true) { Item = body };

        return await link.SendAsync(message, token);
    }

    private static void Route(
        SecsMessageRouterBuilder routes,
        Func<SecsTransaction, SecsMessage>? script,
        IReadOnlyList<(byte Stream, byte Function)> messages,
        Func<Func<SecsTransaction, CancellationToken, ValueTask>> end)
    {
        foreach (var (stream, function) in messages)
        {
            routes.OnPrimary(stream, function, async (transaction, token) =>
            {
                if (script is null)
                {
                    await end()(transaction, token).ConfigureAwait(false);
                    return;
                }

                using var reply = script(transaction);

                if (transaction.ReplyExpected)
                {
                    await transaction.ReplyAsync(reply, token).ConfigureAwait(false);
                }
            });
        }
    }
}
