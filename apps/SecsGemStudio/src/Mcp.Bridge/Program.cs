// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.IO.Pipes;
using System.Text;
using Barbatos.SecsGemStudio.Headless;

if (args is ["run", ..])
{
    // The names in a project are in any language, and a log of a build server is UTF-8.
    Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
    return await HeadlessRun.RunAsync(args[1..], Console.Out, Console.Error);
}

// An MCP client starts a program and talks to it over stdin and stdout. Studio is running already and has a
// window, so this program stands in between. Nothing but the protocol may go to stdout.
var name = Array.IndexOf(args, "--pipe") is >= 0 and var at && at + 1 < args.Length ? args[at + 1] : "Barbatos.SecsGemStudio";

await using var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

try
{
    await pipe.ConnectAsync(TimeSpan.FromSeconds(5), CancellationToken.None);
}
catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException)
{
    await Console.Error.WriteLineAsync($"SecsGemStudio is not running, or is somebody else's: {ex.Message}");
    return 2;
}

var fromAgent = CopyAsync(Console.OpenStandardInput(), pipe);
var fromStudio = CopyAsync(pipe, Console.OpenStandardOutput());

if (await Task.WhenAny(fromAgent, fromStudio) == fromStudio)
{
    // A read of stdin cannot be cancelled, so the process ends with it.
    await Console.Error.WriteLineAsync("SecsGemStudio closed the connection.");
    Environment.Exit(3);
}

return 0;

static async Task CopyAsync(Stream from, Stream to)
{
    var buffer = new byte[16 * 1024];

    try
    {
        while (await from.ReadAsync(buffer) is > 0 and var read)
        {
            await to.WriteAsync(buffer.AsMemory(0, read));
            await to.FlushAsync();
        }
    }
    catch (IOException)
    {
        // The other side is gone, which is the end of the copy.
    }
}
