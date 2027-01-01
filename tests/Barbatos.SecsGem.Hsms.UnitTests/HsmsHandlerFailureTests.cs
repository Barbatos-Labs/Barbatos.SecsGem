// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Hsms.UnitTests;

/// <summary>Whose failure the log says it was, when a handler does not come to its end.</summary>
/// <remarks>
/// A link that drops while reports are coming in always finds one of them half handled. Its reply
/// has nowhere to go, and that is news of the link and no mistake in anybody's handler.
/// </remarks>
public class HsmsHandlerFailureTests
{
    [Theory(Timeout = 15_000)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_link_that_closes_under_a_handler_is_not_the_handlers_failure(bool saysSo)
    {
        var arrived = new TaskCompletionSource();
        var closed = new TaskCompletionSource();
        await using var link = TestLink.Start(
            active: false,
            routes => routes.OnPrimary(1, 1, async (transaction, _) =>
            {
                arrived.SetResult();
                await closed.Task;
                using var reply = new SecsMessage(1, 2, replyExpected: false);
                await transaction.ReplyAsync(reply, CancellationToken.None);
            }));
        await link.SelectAsync();
        using var request = new SecsMessage(1, 1);
        await link.SendDataAsync(request, 0x77);
        await arrived.Task.WaitAsync(TestContext.Current.CancellationToken);

        if (saysSo)
        {
            await link.HangUpAsync();
            await link.WaitForStateAsync(HsmsConnectionState.NotConnected);
        }
        else
        {
            // The connection has not heard of it yet. The reply is the first to find out.
            await link.StopReadingAsync();
        }

        closed.SetResult();
        await Frames.WaitUntilAsync(() => link.Log.Entries.Any(line => line.Message.Contains("S1F1 W", StringComparison.Ordinal)), "the log to speak of S1F1");

        var (level, text, _) = Assert.Single(link.Log.Entries, line => line.Message.Contains("S1F1 W", StringComparison.Ordinal));
        Assert.Equal(LogLevel.Warning, level);
        Assert.StartsWith("The link closed while S1F1 W", text, StringComparison.Ordinal);
        Assert.DoesNotContain(link.Log.Entries, line => line.Level >= LogLevel.Error);
    }

    [Fact(Timeout = 15_000)]
    public async Task Nobody_waits_out_T3_on_a_link_that_is_gone()
    {
        var arrived = new TaskCompletionSource();
        var closed = new TaskCompletionSource();
        TestLink? link = null;
        link = TestLink.Start(
            active: false,
            routes => routes.OnPrimary(1, 1, async (_, _) =>
            {
                // It asks for something first, and never gets as far as its reply.
                arrived.SetResult();
                await closed.Task;
                using var question = new SecsMessage(1, 3);
                (await link!.Connection.SendAsync(question, CancellationToken.None)).Dispose();
            }));

        try
        {
            await link.SelectAsync();
            using var request = new SecsMessage(1, 1);
            await link.SendDataAsync(request, 0x77);
            await arrived.Task.WaitAsync(TestContext.Current.CancellationToken);

            await link.HangUpAsync();
            await link.WaitForStateAsync(HsmsConnectionState.NotConnected);
            closed.SetResult();
            await Frames.WaitUntilAsync(() => link.Log.From(LogLevel.Warning).Any(line => line.StartsWith("The link closed while S1F1 W", StringComparison.Ordinal)), "the log to speak of S1F1")
                .WaitAsync(TestContext.Current.CancellationToken);
        }
        finally
        {
            // The connection goes to its end only when it has said all of this one.
            await link.DisposeAsync();
        }

        Assert.Empty(link.Log.From(LogLevel.Error));
    }

    [Fact(Timeout = 15_000)]
    public async Task What_a_handler_throws_on_a_link_that_is_there_is_its_own()
    {
        var token = TestContext.Current.CancellationToken;
        await using var link = TestLink.Start(
            active: false,
            routes => routes.OnPrimary(1, 1, (_, _) => throw new SecsException("This cannot be answered.")));
        await link.SelectAsync();
        using var request = new SecsMessage(1, 1);
        await link.SendDataAsync(request, 0x77);

        // That it threw, and that somebody waits out T3 for it.
        await Frames.WaitUntilAsync(() => link.Log.Entries.Count(line => line.Level == LogLevel.Error) == 2, "both errors in the log").WaitAsync(token);
        Assert.Contains(link.Log.Entries, line => line.Message.Contains("The handler for S1F1 W", StringComparison.Ordinal));
        Assert.Contains(link.Log.Entries, line => line.Message.Contains("The peer will wait out T3", StringComparison.Ordinal));
    }
}
