// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Barbatos.SecsGemStudio.Spikes.Desktop.Graph;
using Barbatos.SecsGemStudio.Spikes.Desktop.Scene;
using ModelContextProtocol.Client;

namespace Barbatos.SecsGemStudio.Spikes.Desktop.Measuring;

/// <summary>Runs through everything once and writes down how it went.</summary>
/// <remarks>
/// A slow machine does not fail it: how fast it was is in the report, beside what was asked for. What
/// fails is something that does not do what it should.
/// </remarks>
internal sealed class Measurement(MainWindow window, SceneView scene, GraphView graph, string pipe)
{
    private const int NodesWanted = 200;

    private readonly List<FrameResult> _frames = [];
    private readonly List<(bool Holds, string What)> _checks = [];
    private readonly List<string> _notes = [];

    public async Task<int> RunAsync(string directory, bool driveMouse)
    {
        _frames.Clear();
        _checks.Clear();
        _notes.Clear();
        window.Activate();

        await SceneAsync(directory);
        await GraphAsync(directory);
        await AgentAsync();

        if (driveMouse)
        {
            await PointerAsync(directory);
        }

        var report = Report();
        await File.WriteAllTextAsync(Path.Combine(directory, "phase0-report.md"), report);
        window.Status = report.Split('\n')[^2];
        return _checks.All(check => check.Holds) ? 0 : 1;
    }

    private async Task SceneAsync(string directory)
    {
        window.Show(tab: 0);
        window.Play(isPlaying: false);
        await SettledAsync();
        scene.FitAll();
        await SettledAsync();

        // Our own projection against WPF's, and back again.
        var worst = 0.0;
        var missed = 0;

        for (var machine = 0; machine < SceneView.Machines; machine++)
        {
            var at = scene.CentreOnScreen(machine);
            worst = Math.Max(worst, scene.CentreByWpf(machine) is { } wpf ? (at - wpf).Length : double.MaxValue);
            missed += scene.Pick(at) == machine ? 0 : 1;
        }

        That(worst < 0.5, $"the projection agrees with WPF's for {SceneView.Machines} machines (at most {worst:F3} px apart)");
        That(missed == 0, $"a machine is picked where it is drawn ({missed} missed)");

        var pointer = scene.CentreOnScreen(23);
        var before = scene.View.FloorAt(pointer);
        scene.View.Zoom(6, pointer);
        var moved = (scene.View.FloorAt(pointer) - before).Length;
        That(moved < 1e-6, $"zooming keeps the point under the pointer ({moved:E1} m)");
        scene.FitAll();

        var (cpu, watch) = (Native.ThreadTime(), Stopwatch.StartNew());
        await Task.Delay(3000);
        _notes.Add($"Standing still: {(Native.ThreadTime() - cpu).TotalMilliseconds / watch.Elapsed.TotalMilliseconds:P1} of one core on the window's thread.");

        scene.Advance(3);
        await SettledAsync();
        Picture(Path.Combine(directory, "phase0-scene.png"), scene);

        _frames.Add(await FrameMeter.RunAsync($"Scene, {SceneView.Machines} machines, {SceneView.Packets} packets", 8, scene.Advance));
        _frames.Add(await FrameMeter.RunAsync("The same, and the camera moving", 8, seconds =>
        {
            scene.Advance(seconds);
            scene.View.LookAt(17 + (12 * Math.Sin(seconds)), 12 + (6 * Math.Cos(seconds)), 45 + (20 * Math.Sin(seconds / 2)));
            scene.PlaceLabels();
        }));
        _notes.Add($"The scene has {scene.Triangles} triangles in {1 + (2 * SceneView.Machines) + 2 + SceneView.Packets} models.");
        scene.FitAll();
    }

    private async Task GraphAsync(string directory)
    {
        var model = graph.Graph;

        if (model.Nodes.Count == 0)
        {
            model.Fill(NodesWanted);
        }

        var watch = Stopwatch.StartNew();
        window.Show(tab: 1);
        await SettledAsync();
        _notes.Add($"Opening {model.Nodes.Count} nodes and {model.Edges.Count} connections took {watch.ElapsedMilliseconds} ms.");
        That(model.Edges.All(edge => edge.Source.Type == edge.Target.Type && !edge.Source.IsInput && edge.Target.IsInput), "every connection joins an output to an input of its type");

        var (value, message) = (model.Nodes.SelectMany(node => node.Outputs).First(port => port.Type == PortType.Value), model.Nodes.SelectMany(node => node.Inputs).First(port => port.Type == PortType.Message));
        That(!model.TryConnect(value, message) && model.LastRefusal == "Value does not go into Message", $"a value is refused by a message port: {model.LastRefusal}");

        var canvas = graph.Canvas;
        canvas.FitToScreen();
        await Task.Delay(700);
        Picture(Path.Combine(directory, "phase0-graph.png"), graph);

        canvas.ViewportZoom = 0.8;
        _frames.Add(await FrameMeter.RunAsync($"Graph, {model.Nodes.Count} nodes, moving over it at zoom 0.8", 6, seconds =>
            canvas.ViewportLocation = new Point(1200 + (1100 * Math.Sin(seconds)), 500 + (450 * Math.Cos(seconds)))));
        _frames.Add(await FrameMeter.RunAsync("Graph, zooming in and out", 6, seconds =>
            canvas.ZoomAtPosition(1 + (0.02 * Math.Cos(seconds * 2)), new Point(2200, 1000))));

        canvas.ViewportZoom = 0.8;
        canvas.ViewportLocation = new Point(0, 0);
        var dragged = model.Nodes.Where((_, n) => n % 20 < 5 && n < 100).Select(node => (Node: node, From: node.Location)).ToList();
        _frames.Add(await FrameMeter.RunAsync($"Graph, {dragged.Count} nodes moving with their connections", 6, seconds =>
        {
            foreach (var (node, from) in dragged)
            {
                node.Location = from + new Vector(40 * Math.Sin(seconds * 3), 40 * Math.Cos(seconds * 3));
            }
        }));

        foreach (var (node, from) in dragged)
        {
            node.Location = from;
        }
    }

    /// <summary>An agent asks through the bridge while the scene is moving.</summary>
    private async Task AgentAsync()
    {
        window.Show(tab: 0);
        await SettledAsync();
        var bridge = Path.Combine(AppContext.BaseDirectory, "Barbatos.SecsGemStudio.Spikes.Mcp.Bridge.dll");
        var waits = new List<double>();
        var nodes = 0;

        var asking = Task.Run(async () =>
        {
            await using var client = await McpClient.CreateAsync(new StdioClientTransport(
                new StdioClientTransportOptions { Name = "measurement", Command = "dotnet", Arguments = [bridge, "--pipe", pipe] }));

            for (var n = 0; n < 100; n++)
            {
                var asked = Stopwatch.GetTimestamp();
                var answer = await client.CallToolAsync("project_get_state");
                waits.Add(Stopwatch.GetElapsedTime(asked).TotalMilliseconds);
                nodes = answer.StructuredContent is JsonElement content ? content.GetProperty("nodes").GetInt32() : -1;
                await Task.Delay(20);
            }
        });

        _frames.Add(await FrameMeter.RunAsync("Scene, while an agent asks", 4, scene.Advance));
        await asking.WaitAsync(TimeSpan.FromSeconds(20));
        That(nodes == graph.Graph.Nodes.Count, "the agent is told what the window has");
        _notes.Add($"An agent waits {FrameMeter.Part(waits, 0.5):F1} ms for an answer (median), {FrameMeter.Part(waits, 0.95):F1} ms (95 of 100).");
    }

    /// <summary>Draws connections with the real pointer. It takes the mouse away from whoever is there.</summary>
    private async Task PointerAsync(string directory)
    {
        window.Show(tab: 1);
        var model = graph.Graph;
        var (item, reader) = (model.Add(4, new Point(100, -500)), model.Add(5, new Point(500, -500)));
        graph.Canvas.ViewportZoom = 1;
        graph.Canvas.ViewportLocation = new Point(-100, -700);
        await SettledAsync();
        await Task.Delay(300);

        var edges = model.Edges.Count;

        // An item goes into an item, and not into a message.
        var view = graph.Canvas.ViewportLocation;
        var shown = await DrawAsync(reader.Outputs[1], item.Inputs[0], Path.Combine(directory, "phase0-refused.png"));
        var moved = (graph.Canvas.ViewportLocation - view).Length;
        That(moved < 1, $"the view stays where it is at the first click into it (it moved by {moved:F0})");
        That(model.Edges.Count == edges && shown == "Value does not go into Message", $"drawn with the pointer, a value into a message is refused, and it says so before the button is up: {shown}");

        shown = await DrawAsync(item.Outputs[0], reader.Inputs[0]);
        That(model.Edges.Count == edges + 1 && shown == "allowed", $"drawn with the pointer, an item into an item is joined: {shown}");

        shown = await DrawAsync(reader.Outputs[0], reader.Inputs[0]);
        That(model.Edges.Count == edges + 1 && shown == "a node is not joined to itself", $"drawn with the pointer, a node is not joined to itself: {shown}");

        async Task<string> DrawAsync(Port from, Port to, string? picture = null)
        {
            if (graph.HandleOnScreen(from) is not { } start || graph.HandleOnScreen(to) is not { } end)
            {
                return "the handles are not on the screen";
            }

            var said = "the pointer did not arrive";
            await Native.DragAsync(start, end, async () =>
            {
                // Input waits behind whatever else the thread has to do, the first line more than the next.
                for (var watch = Stopwatch.StartNew(); watch.ElapsedMilliseconds < 3000 && model.Pending.Over != to;)
                {
                    await Task.Delay(20);
                }

                if (model.Pending.Over == to)
                {
                    said = model.Pending.Refusal ?? "allowed";
                }

                await SettledAsync();

                if (picture is not null)
                {
                    Picture(picture, graph);
                }
            });
            await SettledAsync();
            return said;
        }
    }

    private string Report()
    {
        var text = new StringBuilder();
        var size = VisualTreeHelper.GetDpi(window);
        text.AppendLine("# SecsGemStudio, phase 0: the window").AppendLine();
        text.AppendLine(CultureInfo.InvariantCulture, $"- {RuntimeInformation.OSDescription}, {RuntimeInformation.FrameworkDescription}, {Environment.ProcessorCount} processors");
        text.AppendLine(CultureInfo.InvariantCulture, $"- {Native.Display()}, render tier {RenderCapability.Tier >> 16}, {Native.RefreshRate()} Hz");
        text.AppendLine(CultureInfo.InvariantCulture, $"- window {window.ActualWidth:F0} x {window.ActualHeight:F0} at {size.DpiScaleX:P0}");

        foreach (var note in _notes)
        {
            text.AppendLine($"- {note}");
        }

        text.AppendLine();
        text.AppendLine("| What | FPS | Interval 95% | Longest | Thread busy, median | Thread busy 95% | Processor per frame |");
        text.AppendLine("| --- | --- | --- | --- | --- | --- | --- |");

        foreach (var frame in _frames)
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"| {frame.Name} | {frame.FramesPerSecond:F1} | {frame.Interval95:F1} ms | {frame.Longest:F1} ms | {frame.Busy50:F2} ms | {frame.Busy95:F2} ms | {frame.Cpu:F2} ms |");
        }

        text.AppendLine().AppendLine("Asked for: 60 FPS on render tier 2, and at most 8 ms of the thread for a frame.").AppendLine();

        foreach (var (holds, what) in _checks)
        {
            text.AppendLine($"- {(holds ? "ok" : "**FAILED**")}: {what}");
        }

        text.AppendLine();
        text.AppendLine(_checks.All(check => check.Holds) ? $"OK, {_checks.Count} checks" : $"{_checks.Count(check => !check.Holds)} of {_checks.Count} checks failed");
        return text.ToString().ReplaceLineEndings("\n");
    }

    private void That(bool holds, string what) => _checks.Add((holds, what));

    private async Task SettledAsync() => await window.Dispatcher.InvokeAsync(static () => { }, DispatcherPriority.ApplicationIdle);

    private static void Picture(string path, FrameworkElement of)
    {
        var picture = new RenderTargetBitmap((int)of.ActualWidth, (int)of.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        picture.Render(of);
        var encoder = new PngBitmapEncoder { Frames = { BitmapFrame.Create(picture) } };
        using var file = File.Create(path);
        encoder.Save(file);
    }
}
