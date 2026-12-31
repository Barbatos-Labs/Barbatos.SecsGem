// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Barbatos.SecsGem.Hsms.UnitTests;

/// <summary>What closing a TCP connection does with what was written to it.</summary>
/// <remarks>
/// These use real sockets on the loopback address, because what is at stake is between the pipe and
/// the socket. The first of them opens a window again and again: before it was closed, 9 of 10
/// messages were lost in it.
/// </remarks>
public sealed class TcpSecsTransportTests : IDisposable
{
    private readonly TcpListener _peer = new(IPAddress.Loopback, 0);
    private readonly FakeTimeProvider _clock = new();

    public TcpSecsTransportTests() => _peer.Start();

    public void Dispose() => _peer.Dispose();

    [Theory(Timeout = 15_000)]
    [InlineData(14)]
    [InlineData(60_000)]
    public async Task What_was_written_before_closing_arrives(int size)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var sent = new byte[size];
        Random.Shared.NextBytes(sent);

        for (var attempt = 0; attempt < 50; attempt++)
        {
            await using var transport = Transport();
            var connection = await transport.ConnectAsync(cancellationToken);
            using var peer = await _peer.AcceptSocketAsync(cancellationToken);

            await connection.Pipe.Output.WriteAsync(sent, cancellationToken);
            var closing = connection.DisposeAsync().AsTask();

            Assert.Equal(sent, await ReadToEndAsync(peer, cancellationToken));
            await closing;
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task A_peer_that_takes_nothing_more_holds_closing_up_for_T8_and_no_longer()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var transport = Transport();
        var connection = await transport.ConnectAsync(cancellationToken);
        using var peer = await _peer.AcceptSocketAsync(cancellationToken);

        // More than the sockets of both ends hold, so that most of it stays in the pipe.
        var writing = connection.Pipe.Output.WriteAsync(new byte[64 * 1024 * 1024], cancellationToken);
        var closing = connection.DisposeAsync().AsTask();
        _clock.Advance(TimeSpan.FromSeconds(59.9));
        await Task.Delay(50, cancellationToken);
        Assert.False(closing.IsCompleted);

        _clock.Advance(TimeSpan.FromSeconds(0.2));
        await closing;
        Assert.True((await writing).IsCompleted);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_peer_that_has_gone_holds_nothing_up()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var transport = Transport();
        var connection = await transport.ConnectAsync(cancellationToken);
        var peer = await _peer.AcceptSocketAsync(cancellationToken);

        // Without lingering it says so at once.
        peer.LingerState = new LingerOption(enable: true, seconds: 0);
        peer.Dispose();

        try
        {
            await connection.Pipe.Output.WriteAsync(new byte[1024 * 1024], cancellationToken);
        }
        catch (SocketException)
        {
            // Whether the writer hears of it is a matter of who comes first.
        }

        // The clock stands still, so this ends by itself or not at all.
        await connection.DisposeAsync();
    }

    private static async Task<byte[]> ReadToEndAsync(Socket peer, CancellationToken cancellationToken)
    {
        using var all = new MemoryStream();
        var buffer = new byte[16 * 1024];

        while (await peer.ReceiveAsync(buffer.AsMemory(), cancellationToken) is > 0 and var read)
        {
            all.Write(buffer, 0, read);
        }

        return all.ToArray();
    }

    private TcpSecsTransport Transport()
    {
        var options = new SecsGemOptions
        {
            Mode = HsmsConnectionMode.Active,
            Port = ((IPEndPoint)_peer.LocalEndpoint).Port,
            
            // Longer than a test may take, so that no other clock will do.
            T8 = TimeSpan.FromMinutes(1),
        };

        return new TcpSecsTransport(Options.Create(options), NullLogger<TcpSecsTransport>.Instance, _clock);
    }
}
