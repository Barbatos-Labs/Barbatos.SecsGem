// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using Barbatos.SecsGemStudio.Presentation;
using Barbatos.SecsGemStudio.Presentation.Finding;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Presentation.Guides;
using Barbatos.SecsGemStudio.Presentation.Running;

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
    private bool _mayClose;
    private (string? Path, bool IsProject) _dropped;

    /// <summary>Makes it.</summary>
    public MainWindow(ShellViewModel shell, RunViewModel run, ScenarioGraphViewModel graph, StudioPages pages, HelpViewModel help, FinderViewModel finder, KeysViewModel keys)
    {
        ArgumentNullException.ThrowIfNull(pages);
        (_shell, _run, _graph, _help, _finder, _keys) = (shell, run, graph, help, finder, keys);
        InitializeComponent();
        pages.Wanted += OnPageWanted;

        // On a small screen all of it is to be seen. "Maximized" from the start would lose the size to go back to.
        (Width, Height) = (Math.Min(Width, SystemParameters.WorkArea.Width), Math.Min(Height, SystemParameters.WorkArea.Height));
    }

    /// <summary>Gets the floor, for a picture of it alone.</summary>
    internal FrameworkElement FloorPart => Factory;

    /// <summary>Gets what is below the floor, for a picture of it alone.</summary>
    internal FrameworkElement MiddlePart => Middle;

    /// <summary>Shows what is in the project.</summary>
    internal void ShowProject() => Side.SelectedIndex = 0;

    /// <summary>Shows what the machine has.</summary>
    internal void ShowMachine() => Middle.SelectedItem = MachineTab;

    /// <summary>Shows who the customers are, and what is different for them.</summary>
    internal void ShowCustomers() => Middle.SelectedItem = CustomersTab;

    /// <summary>Shows the drawing.</summary>
    internal void ShowScenario() => Middle.SelectedIndex = 0;

    /// <summary>Shows the kinds of steps there are.</summary>
    internal void ShowSteps() => Side.SelectedItem = StepsTab;

    /// <summary>Shows the messages of the standards.</summary>
    internal void ShowMessages() => Side.SelectedItem = MessagesTab;

    /// <inheritdoc/>
    protected override async void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);

        if (_mayClose || Services.SelfCheck.IsRunning)
        {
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
            (ModifierKeys.Control, Key.K) => _finder.OpenCommand,
            (ModifierKeys.Control, Key.F) => _finder.OpenDrawingCommand,
            (ModifierKeys.None, Key.F3) => _finder.NextCommand,
            (ModifierKeys.Shift, Key.F3) => _finder.BeforeCommand,
            (ModifierKeys.Control, Key.Tab) => _graph.NextScenarioCommand,
            (ModifierKeys.Control | ModifierKeys.Shift, Key.Tab) => _graph.ScenarioBeforeCommand,
            (ModifierKeys.None, Key.Escape) when _keys.IsOpen => _keys.CloseCommand,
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
                ShowScenario();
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
            _keys.ToggleCommand.Execute(null);
            e.Handled = true;
        }
    }

    /// <summary>Goes where a guide or a menu points to.</summary>
    private void OnPageWanted(object? sender, PageWantedEventArgs e)
    {
        switch (e.Page)
        {
            case StudioPage.Project:
                ShowProject();
                break;

            case StudioPage.Steps:
                ShowSteps();
                break;

            case StudioPage.Messages:
                ShowMessages();
                break;

            case StudioPage.Scenario:
                ShowScenario();
                Drawing.TakeKeyboard();
                break;

            case StudioPage.Machine:
                ShowMachine();
                break;

            case StudioPage.Customers:
                ShowCustomers();
                break;

            case StudioPage.Trace:
                Below.SelectedItem = TraceTab;
                break;

            case StudioPage.Issues:
                Below.SelectedItem = IssuesTab;
                break;
        }
    }

    private void OnShowCustomers(object sender, RoutedEventArgs e) => ShowCustomers();

    /// <summary>What a difference is about is on the drawing if it is a step. A machine and a link are beside it, and on the floor.</summary>
    private void OnDifferenceOpened(object? sender, EventArgs e) => ShowScenario();

    private void OnStepChosen(object? sender, StepChosenEventArgs e)
    {
        ShowScenario();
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
