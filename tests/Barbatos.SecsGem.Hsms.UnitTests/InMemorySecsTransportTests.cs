// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Buffers;
using System.Runtime.InteropServices;

namespace Barbatos.SecsGem.Hsms.UnitTests;

/// <summary>
/// What closing a link inside one process does to whoever is in the middle of using it.
/// </summary>
/// <remarks>
/// A test that failed once in a thousand runs led here. It lost a Select.rsp, because the memory that it was in
/// had been given back to the pool by a link of another test, which was closed while a caller was still writing a
/// frame into it. What is written here is that memory by itself, so that it fails each time.
/// </remarks>
public sealed class InMemorySecsTransportTests
{
    [Theory(Timeout = 15_000)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Nobody_gets_the_memory_that_a_frame_is_being_written_into(bool isActive)
    {
        _ = TestContext.Current.CancellationToken;
        var transport = new InMemorySecsTransport(isActive);
        Assert.True(MemoryMarshal.TryGetArray<byte>(transport.LocalPipe.Output.GetMemory(14), out var frame));

        // No await that leaves this thread, because the pool gives first what the same thread has given back.
        var closing = transport.DisposeAsync();
        Assert.True(closing.IsCompletedSuccessfully);
        var others = Enumerable.Range(0, 64).Select(_ => ArrayPool<byte>.Shared.Rent(frame.Array!.Length)).ToList();
        Assert.DoesNotContain(others, other => ReferenceEquals(other, frame.Array));
        others.ForEach(other => ArrayPool<byte>.Shared.Return(other));
        await closing;
    }

    [Fact(Timeout = 15_000)]
    public async Task What_was_sent_is_read_to_the_end()
    {
        var token = TestContext.Current.CancellationToken;
        var (active, passive) = InMemorySecsTransport.CreatePair();

        // More than a pipe takes at once, so this waits for room.
        var writing = active.LocalPipe.Output.WriteAsync(new byte[256 * 1024], token).AsTask();
        Assert.False(writing.IsCompleted);
        await active.DisposeAsync();
        Assert.True((await writing).IsCanceled);

        var read = 0L;

        while (true)
        {
            var result = await passive.LocalPipe.Input.ReadAsync(token);
            read += result.Buffer.Length;
            passive.LocalPipe.Input.AdvanceTo(result.Buffer.End);

            if (result.IsCompleted)
            {
                break;
            }
        }

        Assert.Equal(256 * 1024, read);
    }

    [Fact(Timeout = 15_000)]
    public async Task Who_waits_for_room_is_told_that_the_link_is_gone()
    {
        var token = TestContext.Current.CancellationToken;
        await using var link = TestLink.Start(active: true, configure: options => options.LinkTestInterval = TimeSpan.Zero);
        await link.SelectAsync();

        using var large = new SecsMessage(6, 11, replyExpected: false) { Item = SecsItem.B(new byte[256 * 1024]) };
        var sending = link.Connection.PostAsync(large, token).AsTask();
        await Task.Delay(20, token);
        Assert.False(sending.IsCompleted);

        await link.CloseAsync();
        Assert.Contains("closed before", (await Assert.ThrowsAsync<SecsException>(() => sending)).Message, StringComparison.Ordinal);
        await link.WaitForStateAsync(HsmsConnectionState.NotConnected);

        // It is the end of a link and no fault of it.
        Assert.DoesNotContain(link.Log.From(Microsoft.Extensions.Logging.LogLevel.Warning), text => !text.Contains("handlers", StringComparison.Ordinal));
    }
}
