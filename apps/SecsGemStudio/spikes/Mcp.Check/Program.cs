// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Diagnostics;
using System.Text.Json;
using Barbatos.SecsGemStudio.Spikes.Mcp;
using ModelContextProtocol.Client;

// Phase 0, question 4: an agent reaches a running application through the bridge.
// "--serve" only runs the server, for a real agent to connect to.
var pipeName = args.Contains("--serve") ? StudioMcpServer.DefaultPipeName : $"studio-check-{Environment.ProcessId}";
var bridge = Path.Combine(AppContext.BaseDirectory, "Barbatos.SecsGemStudio.Spikes.Mcp.Bridge.dll");
var revision = 41L;
var failed = 0;

var studio = new StudioMcpServer(pipeName, _ => Task.FromResult(
    new ProjectState(Interlocked.Read(ref revision), "Wafer line A", ["EQP-01", "EQP-02"], 12)));
using var stop = new CancellationTokenSource();
var running = studio.RunAsync(stop.Token);

if (args.Contains("--serve"))
{
    Console.WriteLine($"serving on {pipeName}; the bridge is {bridge}");
    await running;
    return 0;
}

using var patience = new CancellationTokenSource(TimeSpan.FromSeconds(45));
var token = patience.Token;

await using (var first = await ConnectAsync("first"))
{
    Console.WriteLine($"connected to {first.ServerInfo?.Name} {first.ServerInfo?.Version}, protocol {first.NegotiatedProtocolVersion}");

    var tools = await first.ListToolsAsync(cancellationToken: token);
    That(tools is [{ Name: "project_get_state" }], "one tool is listed, and it is the one");
    That(tools.Single().ProtocolTool.Annotations?.ReadOnlyHint == true, "the tool says that it only reads");
    That(await RevisionAsync(first) == 41, "the tool answers with the state of the project");

    Interlocked.Increment(ref revision);
    That(await RevisionAsync(first) == 42, "an edit in the application shows in the next answer");

    await using (var second = await ConnectAsync("second"))
    {
        var watch = Stopwatch.StartNew();
        var answers = await Task.WhenAll(Enumerable.Range(0, 200).Select(n => RevisionAsync(n % 2 == 0 ? first : second)));
        That(answers.All(answer => answer == 42), $"two agents at once, 200 calls in {watch.ElapsedMilliseconds} ms");
        That(studio.Clients == 2, "the application counts two agents");
    }

    await UntilAsync(() => studio.Clients == 1);
    That(studio.Clients == 1 && await RevisionAsync(first) == 42, "one agent leaving does not disturb the other");
}

await UntilAsync(() => studio.Clients == 0);
That(studio.Clients == 0, "nobody is left connected");

// What an agent's user sees when Studio is not running: a sentence on stderr, and a clean stdout.
var (code, output, error) = await RunBridgeAsync($"{pipeName}-nobody", whenStarted: null);
That(code == 2 && output.Length == 0 && error.Contains("not running", StringComparison.Ordinal), "without the application the bridge says so and ends");

(code, output, error) = await RunBridgeAsync(pipeName, whenStarted: async () =>
{
    await UntilAsync(() => studio.Clients == 1);
    await stop.CancelAsync();
});
That(code == 3 && output.Length == 0 && error.Contains("closed", StringComparison.Ordinal), "the bridge ends when the application does");
await running;

Console.WriteLine(failed == 0 ? "OK" : $"{failed} checks failed");
return failed == 0 ? 0 : 1;

Task<McpClient> ConnectAsync(string name) => McpClient.CreateAsync(
    new StdioClientTransport(new StdioClientTransportOptions { Name = name, Command = "dotnet", Arguments = [bridge, "--pipe", pipeName] }),
    cancellationToken: token);

async Task<long> RevisionAsync(McpClient client)
{
    var result = await client.CallToolAsync("project_get_state", cancellationToken: token);
    return result.StructuredContent is JsonElement content ? content.GetProperty("revision").GetInt64() : -1;
}

async Task<(int Code, string Output, string Error)> RunBridgeAsync(string pipe, Func<Task>? whenStarted)
{
    using var process = Process.Start(new ProcessStartInfo("dotnet", [bridge, "--pipe", pipe])
    {
        RedirectStandardInput = true,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
    })!;

    var output = process.StandardOutput.ReadToEndAsync(token);
    var error = process.StandardError.ReadToEndAsync(token);

    if (whenStarted is not null)
    {
        await whenStarted();
    }

    await process.WaitForExitAsync(token);
    return (process.ExitCode, await output, await error);
}

async Task UntilAsync(Func<bool> condition)
{
    while (!condition())
    {
        await Task.Delay(10, token);
    }
}

void That(bool holds, string what)
{
    failed += holds ? 0 : 1;
    Console.WriteLine($"{(holds ? "ok    " : "FAILED")} {what}");
}
