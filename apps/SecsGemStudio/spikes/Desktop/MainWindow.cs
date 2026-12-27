// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Barbatos.SecsGemStudio.Spikes.Desktop.Graph;
using Barbatos.SecsGemStudio.Spikes.Desktop.Scene;
using Microsoft.Extensions.DependencyInjection;

namespace Barbatos.SecsGemStudio.Spikes.Desktop;

/// <summary>Two tabs and a button.</summary>
internal sealed class MainWindow : Window
{
    private readonly SceneView _scene;
    private readonly TabControl _tabs = new();
    private readonly CheckBox _play = new() { Content = "Play", IsChecked = true, Margin = new Thickness(8), VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _status = new() { Margin = new Thickness(8), VerticalAlignment = VerticalAlignment.Center };
    private readonly Stopwatch _watch = Stopwatch.StartNew();

    public MainWindow(SceneView scene, GraphView graph, IServiceProvider services)
    {
        _scene = scene;
        Title = "SecsGemStudio - phase 0";

        // Centred by hand: on a screen that is smaller than the window, WPF centres the size that was asked
        // for and leaves a part of the window beside the screen.
        var room = SystemParameters.WorkArea;
        Width = Math.Min(1600, room.Width);
        Height = Math.Min(900, room.Height);
        Left = room.Left + ((room.Width - Width) / 2);
        Top = room.Top + ((room.Height - Height) / 2);

        _tabs.Items.Add(new TabItem { Header = "Scene", Content = scene });
        _tabs.Items.Add(new TabItem { Header = "Graph", Content = graph });

        var measure = new Button { Content = "Measure (about 40 s, keep the window in front)", Margin = new Thickness(8), Padding = new Thickness(12, 4, 12, 4) };
        measure.Click += async (_, _) =>
        {
            measure.IsEnabled = false;
            var directory = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "SecsGemStudio-phase0")).FullName;
            await services.GetRequiredService<Measuring.Measurement>().RunAsync(directory, driveMouse: false);
            _status.Text = $"The report is in {directory}";
            measure.IsEnabled = true;
        };

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Children = { _play, measure, _status } };
        DockPanel.SetDock(bar, Dock.Top);
        Content = new DockPanel { Children = { bar, _tabs } };

        // Nothing listens to the frames while nothing moves.
        _play.Checked += (_, _) => CompositionTarget.Rendering += OnRendering;
        _play.Unchecked += (_, _) => CompositionTarget.Rendering -= OnRendering;
        CompositionTarget.Rendering += OnRendering;
    }

    public string Status
    {
        set => _status.Text = value;
    }

    public void Show(int tab) => _tabs.SelectedIndex = tab;

    public void Play(bool isPlaying) => _play.IsChecked = isPlaying;

    private void OnRendering(object? sender, EventArgs e)
    {
        if (_scene.IsVisible)
        {
            _scene.Advance(_watch.Elapsed.TotalSeconds);
        }
    }
}
