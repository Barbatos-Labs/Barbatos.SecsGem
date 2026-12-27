// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using Barbatos.SecsGemStudio.Spikes.Desktop.Graph;
using Barbatos.SecsGemStudio.Spikes.Desktop.Scene;
using Barbatos.SecsGemStudio.Spikes.Mcp;
using Barbatos.Wpf.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Barbatos.SecsGemStudio.Spikes.Desktop;

/// <summary>Phase 0, questions 3 to 5, in one window: the scene, the graph, and an agent that reads both.</summary>
internal sealed class App : WpfApplication
{
    private readonly CancellationTokenSource _stop = new();

    [STAThread]
    private static int Main() => new App().Run();

    protected override WpfApp CreateWpfApp()
    {
        var builder = WpfApp.CreateBuilder();
        var pipe = $"studio-spike-{Environment.ProcessId}";

        builder.Services.AddSingleton<SceneView>();
        builder.Services.AddSingleton<GraphView>();
        builder.Services.AddSingleton<MainWindow>();

        // The project belongs to the thread of the window, so that is where an agent's question is answered.
        builder.Services.AddSingleton(provider => new StudioMcpServer(pipe, token => Dispatcher.InvokeAsync(() =>
        {
            var graph = provider.GetRequiredService<GraphView>().Graph;
            return new ProjectState(
                graph.Edges.Count,
                "Phase 0",
                [.. Enumerable.Range(1, SceneView.Machines).Select(n => $"EQP-{n:00}")],
                graph.Nodes.Count);
        }, System.Windows.Threading.DispatcherPriority.Normal, token).Task));
        builder.Services.AddSingleton(provider => new Measuring.Measurement(
            provider.GetRequiredService<MainWindow>(),
            provider.GetRequiredService<SceneView>(),
            provider.GetRequiredService<GraphView>(),
            pipe));

        return builder.Build();
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // WpfApp starts no hosted service, so whatever has to run is started here.
        var server = Services.GetRequiredService<StudioMcpServer>();
        _ = Task.Run(() => server.RunAsync(_stop.Token));

        MainWindow = Services.GetRequiredService<MainWindow>();
        MainWindow.Show();

        if (e.Args.Contains("--measure"))
        {
            var directory = Array.IndexOf(e.Args, "--out") is >= 0 and var at ? e.Args[at + 1] : Environment.CurrentDirectory;

            try
            {
                Shutdown(await Services.GetRequiredService<Measuring.Measurement>().RunAsync(directory, e.Args.Contains("--drive-mouse")));
            }
            catch (Exception ex)
            {
                await File.WriteAllTextAsync(Path.Combine(directory, "phase0-error.txt"), ex.ToString());
                Shutdown(3);
            }
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _stop.Cancel();
        base.OnExit(e);
    }
}
