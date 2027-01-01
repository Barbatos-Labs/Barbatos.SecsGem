// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Threading;
using Barbatos.i18n.Wpf;
using Barbatos.SecsGemStudio.App.Services;
using Barbatos.SecsGemStudio.Codes;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Mcp;
using Barbatos.SecsGemStudio.Persistence;
using Barbatos.SecsGemStudio.Presentation;
using Barbatos.SecsGemStudio.Presentation.Agents;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Presentation.Updating;
using Barbatos.SecsGemStudio.SecsGem;
using Barbatos.SecsGemStudio.Simulation;
using Barbatos.SecsGemStudio.Updates;
using Barbatos.Wpf.Aquarius.Composition;
using Barbatos.Wpf.Hosting;
using Barbatos.Wpf.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGemStudio.App;

/// <summary>Puts Studio together and opens its window.</summary>
public partial class App : WpfApplication
{
    // Asked for once: the container is gone before the last message of the window is.
    private ILogger _logger = NullLogger.Instance;
    private IStudioDialogs? _dialogs;
    private bool _isTelling;

    /// <inheritdoc/>
    protected override WpfApp CreateWpfApp()
    {
        var builder = WpfApp.CreateBuilder();
        var settings = new StudioSettings(Preferences.Default);
        var log = new FileLoggerProvider(StudioHelp.Logs);

        builder.Logging.AddProvider(log);
        builder.Services
            .AddStudioPersistence()
            .AddSimulation()
            .AddStudioCodes()
            .AddStudioSecsGem()
            .AddStudioRunning()
            .AddStudioMcp()
            .AddStudioUpdates(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SecsGemStudio", "updates"))
            .AddStudioPresentation(SelfCheck.Culture(Environment.GetCommandLineArgs()) ?? settings.Culture)
            .AddSingleton(log)
            .AddSingleton<IStudioSettings>(settings)
            .AddSingleton<IStudioDialogs, StudioDialogs>()
            .AddSingleton<IStudioHelp, StudioHelp>()
            .AddSingleton<IStudioInstaller, StudioInstaller>()
            .AddSingleton<IStudioClipboard, StudioClipboard>()
            .AddSingleton<IUiThread>(new UiThread(Dispatcher))
            .AddSingleton<MainWindow>()
            .AddSingleton<SelfCheck>()
            .AddSingleton<Measurement>();

        // A check says the same with and without a network, today and in a year.
        if (SelfCheck.IsRunning)
        {
            builder.Services
                .AddSingleton<IStudioReleases, SelfCheck.OnPaper>()
                .AddSingleton<IStudioInstaller, SelfCheck.OnPaper>();
        }

        builder.Services.AddAquarius();

        var app = builder.Build();
        app.Services.UseAquarius();
        Presentation.Graph.Menu.ServeTextBoxes(app.Services.GetRequiredService<IStudioTexts>());
        app.Services.UseWpfLocalization().SetLocalizationCulture(app.Services.GetRequiredService<IStudioTexts>().Culture);
        return app;
    }

    /// <inheritdoc/>
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        (_logger, _dialogs) = (Services.GetRequiredService<ILogger<App>>(), Services.GetRequiredService<IStudioDialogs>());
        DispatcherUnhandledException += OnUnhandledException;

        // The windows of the panels are nothing without this one.
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        MainWindow = Services.GetRequiredService<MainWindow>();
        MainWindow.Show();
        Services.GetRequiredService<AgentsViewModel>().Start();

        if (SelfCheck.Folder(e.Args) is { } folder)
        {
            Shutdown(await Services.GetRequiredService<SelfCheck>().RunAsync((MainWindow)MainWindow, folder));
        }
        else if (Measurement.Folder(e.Args) is { } report)
        {
            Shutdown(await Services.GetRequiredService<Measurement>().RunAsync((MainWindow)MainWindow, report));
        }
        else if (e.Args is [{ } path, ..] && !path.StartsWith("--", StringComparison.Ordinal))
        {
            // What Windows passes on when somebody double-clicks a package.
            await Services.GetRequiredService<ShellViewModel>().OpenAtAsync(path);
        }

        if (!SelfCheck.IsRunning)
        {
            Services.GetRequiredService<VersionsViewModel>().Start();
        }
    }

    /// <summary>Windows is ending, or a newer Studio is being installed over this one.</summary>
    /// <remarks>
    /// WPF would close the window without waiting for an answer, and what is not saved would be gone. So
    /// Studio says no, asks, and closes by itself if it may. Both of them show that they wait for it.
    /// </remarks>
    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        base.OnSessionEnding(e);

        if (MainWindow is { } window)
        {
            Typing.End();

            if (!SelfCheck.IsRunning && !StudioInstaller.IsInstalling && Services.GetRequiredService<ShellViewModel>().HasSomethingToLose)
            {
                e.Cancel = true;

                // One question is enough if it is being asked already.
                if (!window.OwnedWindows.OfType<Views.AskWindow>().Any())
                {
                    _ = Dispatcher.InvokeAsync(window.Close);
                }
            }
        }
    }

    /// <inheritdoc/>
    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            base.OnExit(e);
        }
        catch (Exception exception)
        {
            // Nobody is there any longer to be told, but whoever started it to see whether it works is.
            LogWindowFailed(_logger, exception);
            e.ApplicationExitCode = SelfCheck.SomethingWentWrong;
        }
    }

    /// <summary>Tells what went wrong and goes on: the project that is open is worth more than a clean end.</summary>
    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogWindowFailed(_logger, e.Exception);

        // What goes wrong while somebody reads this is in the log, and not in one more window for each time.
        if (!SelfCheck.IsRunning && !_isTelling)
        {
            _isTelling = true;

            try
            {
                _dialogs?.Tell(e.Exception.Message);
            }
            finally
            {
                _isTelling = false;
            }
        }

        e.Handled = true;
    }

    [LoggerMessage(LogLevel.Error, "Something in the window went wrong")]
    private static partial void LogWindowFailed(ILogger logger, Exception exception);
}
