// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Floor;
using Barbatos.SecsGemStudio.Presentation.Running;
using Barbatos.SecsGemStudio.Presentation.Samples;

namespace Barbatos.SecsGemStudio.App.Services;

/// <summary>Runs a large factory and writes down how many pictures a second this computer draws of it.</summary>
/// <remarks><c>SecsGemStudio --measure folder</c> writes <c>floor.md</c>. A slow computer is no error: how fast it is, is the answer.</remarks>
internal sealed class Measurement(IProjectSession session, RunViewModel run, FloorViewModel floor)
{
    private const int Machines = 50;

    private readonly List<string> _rows = [];

    public static string? Folder(string[] arguments) => SelfCheck.After(arguments, "--measure");

    public async Task<int> RunAsync(MainWindow window, string folder)
    {
        Directory.CreateDirectory(folder);
        session.New(LargeFactorySample.Make(Machines));
        window.WindowState = WindowState.Maximized;
        window.Activate();
        await Task.Delay(2000);

        var (cpu, began) = (Environment.CpuUsage.TotalTime, DateTime.UtcNow);
        await Task.Delay(3000);
        var still = (Environment.CpuUsage.TotalTime - cpu) / (DateTime.UtcNow - began);

        run.StartCommand.Execute(null);

        // Until everybody is connected, and there are as many messages on their way as there will be.
        for (var wait = 0; wait < 200 && floor.Packets.Count < floor.MostPackets * 0.9; wait++)
        {
            await Task.Delay(50);
        }

        await FramesAsync("The machines are asked", 10, _ => { });
        await FramesAsync("The same, and the camera moves", 10, seconds =>
        {
            // There and back again.
            floor.Pan(6 * Math.Cos(seconds * 2), 4 * Math.Cos(seconds * 3));
            floor.Zoom(0.05 * Math.Cos(seconds), new ScreenPoint(floor.Camera.Width / 2, floor.Camera.Height / 2));
        });
        run.StopCommand.Execute(null);

        var text = new StringBuilder("# SecsGemStudio: the floor\n\n");
        text.Append(CultureInfo.InvariantCulture, $"- {RuntimeInformation.OSDescription}, {RuntimeInformation.FrameworkDescription}, {Environment.ProcessorCount} processors\n");
        text.Append(CultureInfo.InvariantCulture, $"- render tier {RenderCapability.Tier >> 16}, the floor has {floor.Camera.Width:F0} x {floor.Camera.Height:F0} at {VisualTreeHelper.GetDpi(window).DpiScaleX:P0}\n");
        text.Append(CultureInfo.InvariantCulture, $"- {Machines} machines, up to {floor.MostPackets} messages at once\n");
        text.Append(CultureInfo.InvariantCulture, $"- nothing moves: {still:P1} of one processor\n\n");
        text.Append("| What | Pictures a second | 95 of 100 came within | The longest took | Messages at once | Processors busy |\n| --- | --- | --- | --- | --- | --- |\n");
        text.AppendJoin(string.Empty, _rows);
        await File.WriteAllTextAsync(Path.Combine(folder, "floor.md"), text.ToString());
        return 0;
    }

    private async Task FramesAsync(string name, double seconds, Action<double> everyPicture)
    {
        List<double> waits = [];
        List<int> packets = [];
        var (first, last) = (TimeSpan.Zero, TimeSpan.Zero);
        var done = new TaskCompletionSource();
        var cpu = Environment.CpuUsage.TotalTime;

        void OnRendering(object? sender, EventArgs e)
        {
            // WPF asks more than once for the same picture now and then.
            var now = ((RenderingEventArgs)e).RenderingTime;

            if (now == last)
            {
                return;
            }

            if (last == TimeSpan.Zero)
            {
                first = now;
            }
            else
            {
                waits.Add((now - last).TotalMilliseconds);
                packets.Add(floor.Packets.Count);
            }

            last = now;
            everyPicture((now - first).TotalSeconds);

            if ((now - first).TotalSeconds > seconds)
            {
                done.TrySetResult();
            }
        }

        CompositionTarget.Rendering += OnRendering;
        await done.Task;
        CompositionTarget.Rendering -= OnRendering;

        var took = last - first;
        waits.Sort();
        _rows.Add(string.Create(
            CultureInfo.InvariantCulture,
            $"| {name} | {waits.Count / took.TotalSeconds:F1} | {waits[(int)(waits.Count * 0.95)]:F1} ms | {waits[^1]:F1} ms | {packets.Average():F0} | {(Environment.CpuUsage.TotalTime - cpu) / took:F2} |\n"));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
    }
}
