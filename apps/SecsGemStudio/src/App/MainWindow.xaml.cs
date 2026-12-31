// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using Barbatos.SecsGemStudio.App.Services;
using Barbatos.SecsGemStudio.Presentation;
using Barbatos.SecsGemStudio.Presentation.Arranging;
using Barbatos.SecsGemStudio.Presentation.Docking;
using Barbatos.SecsGemStudio.Presentation.Finding;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Presentation.Guides;
using Barbatos.SecsGemStudio.Presentation.Running;
using Barbatos.SecsGemStudio.Presentation.Updating;

namespace Barbatos.SecsGemStudio.App;

/// <summary>The window.</summary>
public partial class MainWindow : Window
{
    private readonly ShellViewModel _shell;
    private readonly RunViewModel _run;
    private readonly ScenarioGraphViewModel _graph;
    private readonly HelpViewModel _help;
    private readonly FinderViewModel _finder;
    private readonly KeysViewModel _keys;
    private readonly VersionsViewModel _versions;
    private readonly PanelsViewModel _panels;
    private bool _mayClose;
    private (string? Path, bool IsProject) _dropped;

    /// <summary>Makes it.</summary>
    public MainWindow(ShellViewModel shell, RunViewModel run, ScenarioGraphViewModel graph, StudioPages pages, HelpViewModel help, FinderViewModel finder, KeysViewModel keys, VersionsViewModel versions, PanelsViewModel panels)
    {
        ArgumentNullException.ThrowIfNull(pages);
        ArgumentNullException.ThrowIfNull(panels);
        (_shell, _run, _graph, _help, _finder, _keys, _versions, _panels) = (shell, run, graph, help, finder, keys, versions, panels);
        InitializeComponent();
        pages.Wanted += OnPageWanted;

        // On a small screen all of it is to be seen. "Maximized" from the start would lose the size to go back to.
        (Width, Height) = (Math.Min(Width, SystemParameters.WorkArea.Width), Math.Min(Height, SystemParameters.WorkArea.Height));

        if (panels.Begin(Panels) is { } place)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            (Left, Top, Width, Height) = (place.Left, place.Top, place.Width, place.Height);
            WindowState = place.IsMaximized ? WindowState.Maximized : WindowState.Normal;
        }
    }

    /// <summary>Gets the floor, for a picture of it alone.</summary>
    internal FrameworkElement FloorPart => Factory;

    /// <summary>Gets what the drawing is in, for a picture of it alone.</summary>
    internal FrameworkElement MiddlePart => Panels.PaneOf(StudioPage.Scenario)!;

    /// <summary>Gets the versions, for a picture of them alone.</summary>
    internal FrameworkElement VersionsPart => Versions.Sheet;

    /// <summary>Shows a panel. The keyboard stays where it is.</summary>
    internal void Show(StudioPage page) => Panels.Show(page);

    /// <inheritdoc/>
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        if (WindowStartupLocation == WindowStartupLocation.Manual && !Screens.CanReach(this))
        {
            // It was on a screen that is not there today.
            var screen = SystemParameters.WorkArea;
            (Width, Height) = (Math.Min(Width, screen.Width), Math.Min(Height, screen.Height));
            (Left, Top) = (screen.Left + ((screen.Width - Width) / 2), screen.Top + ((screen.Height - Height) / 2));
        }
    }

    /// <inheritdoc/>
    protected override async void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);

        if (!SelfCheck.IsRunning)
        {
            // Now, because the windows of the panels go with this one. Whoever goes on after all has lost nothing by it.
            var bounds = WindowState == WindowState.Normal ? new Rect(Left, Top, ActualWidth, ActualHeight) : RestoreBounds;
            _panels.End(new WindowPlace(bounds.Left, bounds.Top, bounds.Width, bounds.Height, WindowState == WindowState.Maximized));
        }

        if (_mayClose || SelfCheck.IsRunning || StudioInstaller.IsInstalling)
        {
            // To stop everything takes a moment too, and a panel would be on the screen alone for as long.
            foreach (var window in Panels.Windows.ToList())
            {
                window.Hide();
            }

            return;
        }

        // To save takes a moment, and this has to be answered now: it stays open and is closed again afterwards.
        e.Cancel = true;
        Typing.End();

        if (await _shell.CanLeaveAsync())
        {
            _mayClose = true;
            _ = Dispatcher.InvokeAsync(Close);
        }
    }

    /// <summary>The keys that are about the window, wherever the keyboard is. What is being typed is taken over first.</summary>
    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control && Around.Of(e.OriginalSource).OfType<IHasSearch>().FirstOrDefault() is { } list)
        {
            // Whoever is in a list looks in that one.
            list.BeginSearch();
            e.Handled = true;
            return;
        }

        var command = (Keyboard.Modifiers, e.Key == Key.System ? e.SystemKey : e.Key) switch
        {
            (ModifierKeys.None, Key.F1) => _help.ShowManualCommand,
            (ModifierKeys.None, Key.F5) => _run.StartCommand,
            (ModifierKeys.Shift, Key.F5) => _run.StopCommand,
            (ModifierKeys.None, Key.F6) => _run.PauseCommand,
            (ModifierKeys.None, Key.F9) => _graph.ToggleBreakpointCommand,
            (ModifierKeys.None, Key.F10) => _run.StepCommand,
            (ModifierKeys.Control, Key.F10) => _run.RunToHereCommand,
            (ModifierKeys.Control, Key.N) => _shell.NewCommand,
            (ModifierKeys.Control, Key.O) => _shell.OpenCommand,
            (ModifierKeys.Control, Key.K) => _finder.OpenCommand,
            (ModifierKeys.Control, Key.F) => _finder.OpenDrawingCommand,
            (ModifierKeys.None, Key.F3) => _finder.NextCommand,
            (ModifierKeys.Shift, Key.F3) => _finder.BeforeCommand,
            (ModifierKeys.Control, Key.Tab) => _graph.NextScenarioCommand,
            (ModifierKeys.Control | ModifierKeys.Shift, Key.Tab) => _graph.ScenarioBeforeCommand,
            (ModifierKeys.None, Key.Escape) when _keys.IsOpen => _keys.CloseCommand,
            (ModifierKeys.None, Key.Escape) when _versions.IsOpen => _versions.CloseCommand,
            (ModifierKeys.Control, Key.S) => _shell.SaveCommand,
            (ModifierKeys.Control | ModifierKeys.Shift, Key.S) => _shell.SaveAsCommand,

            // In a field these take back what is typed there.
            (ModifierKeys.Control, Key.Z) when e.OriginalSource is not System.Windows.Controls.Primitives.TextBoxBase => _shell.UndoCommand,
            (ModifierKeys.Control, Key.Y) when e.OriginalSource is not System.Windows.Controls.Primitives.TextBoxBase => _shell.RedoCommand,
            _ => (ICommand?)null,
        };

        if (command is not null)
        {
            // What lies over the window is out of the way before anything happens behind it.
            _finder.CloseCommand.Execute(null);
            _keys.CloseCommand.Execute(null);
            Typing.End();

            if (e.Key == Key.Tab)
            {
                Show(StudioPage.Scenario);
            }

            if (sender != this && (command == _finder.OpenCommand || command == _finder.OpenDrawingCommand))
            {
                // It comes up in this window, and that may be on another screen than the one of a panel.
                Activate();
            }

            if (command.CanExecute(null))
            {
                command.Execute(null);
            }

            e.Handled = true;
        }
    }

    /// <summary>A question mark is another key on each keyboard, and the same letter on all of them.</summary>
    private void OnPreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (e.Text == "?" && e.OriginalSource is not System.Windows.Controls.Primitives.TextBoxBase)
        {
            if (sender != this)
            {
                Activate();
            }

            _keys.ToggleCommand.Execute(null);
            e.Handled = true;
        }
    }

    /// <summary>What a guide or a menu points to is shown by now. In the drawing somebody goes on with the keys.</summary>
    private void OnPageWanted(object? sender, PageWantedEventArgs e)
    {
        if (e.Page == StudioPage.Scenario)
        {
            Drawing.TakeKeyboard();
        }
    }

    /// <summary>In a window of a panel the keys do what they do in this one, and a project can be let go there too.</summary>
    private void OnPanelWindowOpened(object? sender, WindowOpenedEventArgs e)
    {
        var window = e.Window;
        window.AllowDrop = true;
        window.PreviewKeyDown += OnPreviewKeyDown;
        window.PreviewTextInput += OnPreviewTextInput;
        window.PreviewDragEnter += OnPreviewDragOver;
        window.PreviewDragOver += OnPreviewDragOver;
        window.PreviewDrop += OnPreviewDrop;
        window.DragEnter += OnDragOver;
        window.DragOver += OnDragOver;
    }

    private void OnShowCustomers(object sender, RoutedEventArgs e) => Show(StudioPage.Customers);

    /// <summary>What a difference is about is on the drawing if it is a step. A machine and a link are beside it, and on the floor.</summary>
    private void OnDifferenceOpened(object? sender, EventArgs e) => Show(StudioPage.Scenario);

    private void OnStepChosen(object? sender, StepChosenEventArgs e)
    {
        Show(StudioPage.Scenario);
        _graph.AddNext(e.Item.Type);
    }

    /// <summary>A project that somebody drags here out of a folder is opened, wherever it is let go.</summary>
    private void OnPreviewDragOver(object sender, DragEventArgs e)
    {
        if (ProjectIn(e) is not null)
        {
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        }
    }

    private void OnPreviewDrop(object sender, DragEventArgs e)
    {
        if (ProjectIn(e) is { } path)
        {
            // The folder that it came out of waits until this is over, and there may be something to ask first.
            e.Handled = true;
            Activate();
            Dispatcher.InvokeAsync(() => _shell.OpenAtAsync(path));
        }
    }

    /// <summary>What nobody under the pointer has taken nobody takes.</summary>
    private void OnDragOver(object sender, DragEventArgs e) => (e.Effects, e.Handled) = (DragDropEffects.None, true);

    private string? ProjectIn(DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] { Length: 1 } files)
        {
            return null;
        }

        // With each move of the mouse this is asked again, and the folder may be on another computer.
        if (_dropped.Path != files[0])
        {
            _dropped = (files[0], ShellViewModel.IsProject(files[0]));
        }

        return _dropped.IsProject ? files[0] : null;
    }

    private void OnNoticeRead(object sender, RoutedEventArgs e) => _shell.Notice.Clear();
}
