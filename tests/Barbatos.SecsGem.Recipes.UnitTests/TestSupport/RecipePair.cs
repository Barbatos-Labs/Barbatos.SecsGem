// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;
using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.Testing;
using Microsoft.Extensions.Time.Testing;

namespace Barbatos.SecsGem.Recipes.UnitTests;

/// <summary>Both ends of stream 15 on one link, with a witness reading what crosses.</summary>
/// <remarks>
/// The timeouts run on a fake clock that nothing advances, so a reply that never comes hangs. Every test has a
/// timeout of its own.
/// </remarks>
internal sealed class RecipePair : IAsyncDisposable
{
    private readonly InMemorySecsTransport _active;
    private readonly InMemorySecsTransport _passive;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _running;

    private RecipePair(Setup setup)
    {
        var options = new SecsGemOptions { DeviceId = 7, MaxMessageLength = setup.MaxMessageLength, T3 = TimeSpan.FromMinutes(10) };
        var clock = new FakeTimeProvider();

        (_active, _passive) = InMemorySecsTransport.CreatePair();

        var hostRoutes = new SecsMessageRouterBuilder();
        var machineRoutes = new SecsMessageRouterBuilder();

        foreach (var (stream, function) in RecipePeer.HandledMessages)
        {
            hostRoutes.OnPrimary(stream, function, (transaction, token) => Host!.HandleAsync(transaction, token));
        }

        foreach (var (stream, function) in RecipePeer.HandledMessages.Concat(RecipePeer.NamespaceMessages).Concat(RecipePeer.ExecutorMessages))
        {
            machineRoutes.OnPrimary(stream, function, (transaction, token) => setup.Script is { } script
                ? ScriptAsync(script, transaction, token)
                : Machine!.HandleAsync(transaction, token));
        }

        MachineLink = new HsmsConnection(options, Witness.Wrap(_passive), machineRoutes.Build(), clock);
        HostLink = new HsmsConnection(options, Witness.Wrap(_active), hostRoutes.Build(), clock);

        Host = new RecipePeer(HostLink, logger: HostLog);
        Machine = new RecipePeer(MachineLink, setup.Namespaces ?? new Namespaces(), setup.Executor ?? new RecipeStore(), setup.Large, MachineLog);

        Host.Notified += (_, args) => Notified.Enqueue(args.Notification);
        Host.Verified += (_, args) => Verified.Enqueue(args);

        _running = Task.WhenAll(HostLink.RunAsync(_cts.Token), MachineLink.RunAsync(_cts.Token));
    }

    public CatalogueWitness Witness { get; } = new();

    public HsmsConnection HostLink { get; }

    public HsmsConnection MachineLink { get; }

    public RecipePeer Host { get; }

    public RecipePeer Machine { get; }

    public ConcurrentQueue<RecipeNotification> Notified { get; } = new();

    public ConcurrentQueue<RecipeVerifiedEventArgs> Verified { get; } = new();

    public RecordingLogger<RecipePeer> HostLog { get; } = new();

    public RecordingLogger<RecipePeer> MachineLog { get; } = new();

    public static async Task<RecipePair> OpenAsync(Setup? setup = null)
    {
        var pair = new RecipePair(setup ?? new Setup());

        await WaitUntilAsync(() => pair.HostLink.IsSelected && pair.MachineLink.IsSelected, "both ends to be selected");

        return pair;
    }

    /// <summary>Starts a pair whose machine answers with one body, whatever it is asked.</summary>
    public static Task<RecipePair> OpenWithAnswerAsync(Func<SecsItem?> answer)
        => OpenAsync(new Setup { Script = (_, _) => answer() });

    /// <summary>Sends the machine a body of the test's own, and gives back what was answered.</summary>
    public Task<SecsMessage> SendAsync(byte function, SecsItem? body, CancellationToken token)
        => SendAsync(HostLink, 15, function, body, token);

    public static async Task<SecsMessage> SendAsync(HsmsConnection from, byte stream, byte function, SecsItem? body, CancellationToken token)
    {
        using var primary = new SecsMessage(stream, function, replyExpected: true) { Item = body };

        return await from.SendAsync(primary, token);
    }

    public static async Task WaitUntilAsync(Func<bool> condition, string what)
    {
        for (var attempt = 0; attempt < 5_000; attempt++)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(1, TestContext.Current.CancellationToken);
        }

        Assert.Fail($"Timed out waiting for {what}.");
    }

    public async ValueTask DisposeAsync()
    {
        await _cts.CancelAsync();

        try
        {
            await _running.WaitAsync(TimeSpan.FromSeconds(10), CancellationToken.None);
        }
        catch (OperationCanceledException)
        {
            // That is how the loops stop.
        }

        await HostLink.DisposeAsync();
        await MachineLink.DisposeAsync();
        await _active.DisposeAsync();
        await _passive.DisposeAsync();
        _cts.Dispose();
    }

    private static async ValueTask ScriptAsync(Func<byte, SecsItem?, SecsItem?> script, SecsTransaction transaction, CancellationToken token)
    {
        using var reply = new SecsMessage(transaction.S, (byte)(transaction.F + 1), replyExpected: false)
        {
            Item = script(transaction.F, transaction.Message.Item),
        };

        await transaction.ReplyAsync(reply, token);
    }

    internal sealed record Setup
    {
        public IRecipeNamespaceService? Namespaces { get; init; }

        public IRecipeExecutor? Executor { get; init; }

        public ILargeRecipeService? Large { get; init; }

        /// <summary>Gets what the machine answers instead of its own library, given the function and the body.</summary>
        public Func<byte, SecsItem?, SecsItem?>? Script { get; init; }

        public int MaxMessageLength { get; init; } = 16 * 1024 * 1024;
    }
}
