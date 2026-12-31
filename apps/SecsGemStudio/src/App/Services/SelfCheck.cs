// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Barbatos.SecsGemStudio.App.Views;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Presentation;
using Barbatos.SecsGemStudio.Presentation.Customers;
using Barbatos.SecsGemStudio.Presentation.Floor;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Presentation.Guides;
using Barbatos.SecsGemStudio.Presentation.Inspector;
using Barbatos.SecsGemStudio.Presentation.Messages;
using Barbatos.SecsGemStudio.Presentation.Projects;
using Barbatos.SecsGemStudio.Presentation.Running;

namespace Barbatos.SecsGemStudio.App.Services;

/// <summary>Opens the samples, runs them and keeps pictures of the window, so that a computer without anybody at it can tell whether Studio works.</summary>
/// <remarks><c>SecsGemStudio --self-check folder [--language vi-VN]</c> ends with 0 if every scenario passed and nothing went wrong.</remarks>
internal sealed class SelfCheck(ShellViewModel shell, RunViewModel run, TraceViewModel trace, FloorViewModel floor, ScenarioGraphViewModel graph, ProjectTreeViewModel tree, MessagesViewModel messages, CustomersViewModel customers, InspectorViewModel inspector, GuideViewModel guide, ISelection selection, IStudioTexts texts, FileLoggerProvider log)
{
    /// <summary>What Studio ends with when its log has an error.</summary>
    public const int SomethingWentWrong = 3;

    private const double Scale = 1.5;

    /// <summary>Gets a value indicating whether nobody is there to read a message.</summary>
    public static bool IsRunning { get; } = Folder(Environment.GetCommandLineArgs()) is not null || Measurement.Folder(Environment.GetCommandLineArgs()) is not null;

    public static string? Folder(string[] arguments) => After(arguments, "--self-check");

    public static string? Culture(string[] arguments) => After(arguments, "--language");

    public async Task<int> RunAsync(MainWindow window, string folder)
    {
        Directory.CreateDirectory(folder);

        try
        {
            await SettleAsync();
            Picture(window, folder, "1-welcome");

            await shell.OpenSampleCommand.ExecuteAsync(null);
            await SettleAsync();
            selection.Select(new SelectedNodes(graph.Scenario!.Id, [new("send")]));
            await SettleAsync();
            Picture(window, folder, "2-scenario");

            window.ShowSteps();
            graph.Show(graph.Scenario!.Id, new("send"));
            await SettleAsync();
            Picture(window, folder, "3-step");
            graph.ShowAllCommand.Execute(null);

            run.Speed = run.Speeds[^1];
            run.StartCommand.Execute(null);
            await UntilAsync(() => !run.IsRunning, TimeSpan.FromSeconds(30));
            trace.Selected = trace.Rows.FirstOrDefault(row => row.Name == "S2F41");
            await SettleAsync();
            Picture(window, folder, "4-run");

            // The messages go on for a while on the floor, and the lamps are what they are when all have arrived.
            await UntilAsync(() => !floor.IsMoving, TimeSpan.FromSeconds(30));
            var lamps = floor.Stations.Select(station => station.Lamp).ToList();
            floor.ReplayCommand.Execute(null);
            await UntilAsync(() => floor.Packets.Count > 0, TimeSpan.FromSeconds(5));
            await Task.Delay(PacketPlayer.Trip / 2);
            Picture(window, folder, "4-replay");

            window.ShowMachine();
            tree.SelectCommand.Execute(tree.Links[0]);
            await SettleAsync();
            Picture(window, folder, "5-machine");

            window.ShowMessages();
            messages.Selected = messages.Rows.First(row => row.Key == "S2F41");
            await SettleAsync();
            Picture(window, folder, "6-messages");

            var wire = trace.Rows.Select(row => $"{row.Time} {row.From} {row.To} {row.Name} {row.Text}").ToList();

            window.ShowCustomers();
            customers.Shown = customers.Choices[^1];
            tree.SelectCommand.Execute(tree.Links[0]);
            await SettleAsync();
            Picture(window, folder, "7-customer");

            window.ShowScenario();
            customers.Shown = customers.Choices[1];
            graph.Show(graph.Scenario!.Id, new("send"));
            await SettleAsync();
            Picture(window, folder, "8-step-of-a-customer");

            // Nothing is sent: a link that leads outside is only drawn here, and the switch stays off.
            graph.ShowAllCommand.Execute(null);
            tree.SelectCommand.Execute(tree.Endpoints[1]);
            ((EndpointPage)inspector.Page!).IsOutside = true;
            await SettleAsync();
            Picture(window, folder, "9-outside");

            await File.WriteAllLinesAsync(Path.Combine(folder, "wire.txt"), wire);
            var hasPassed = run.HasPassed == true && lamps.TrueForAll(lamp => lamp == LampState.Ready);

            // Nobody is there to say whether that may go, and with nothing changed nobody has to.
            while (shell.CanUndo)
            {
                shell.UndoCommand.Execute(null);
                await SettleAsync();
            }

            foreach (var sample in shell.Samples.Skip(1))
            {
                await shell.OpenSampleCommand.ExecuteAsync(sample);
                await SettleAsync();

                foreach (var scenario in tree.Scenarios.ToList())
                {
                    tree.SelectCommand.Execute(scenario);
                    await SettleAsync();
                    run.StartCommand.Execute(null);
                    await UntilAsync(() => !run.IsRunning, TimeSpan.FromSeconds(30));
                    hasPassed &= run.HasPassed == true;
                }

                tree.SelectCommand.Execute(tree.Scenarios[0]);
                guide.NextCommand.Execute(null);
                await SettleAsync();
                Picture(window, folder, $"10-{sample.Key}");
            }

            // Shown and not asked: nobody is there to answer.
            foreach (var (name, ask) in Asks())
            {
                ask.Owner = window;
                ask.Show();
                await SettleAsync();
                Picture(ask, folder, name);
                ask.Close();
            }

            // A window that is only half there has said so in the log, and nowhere else.
            if (!log.Errors.IsEmpty)
            {
                await File.WriteAllLinesAsync(Path.Combine(folder, "error.txt"), log.Errors);
                return SomethingWentWrong;
            }

            return hasPassed ? 0 : 1;
        }
        catch (Exception exception)
        {
            await File.WriteAllTextAsync(Path.Combine(folder, "error.txt"), exception.ToString());
            return 2;
        }
    }

    /// <summary>Gets what comes after an argument, or null if it is not there.</summary>
    public static string? After(string[] arguments, string name)
        => Array.IndexOf(arguments, name) is >= 0 and var at && at + 1 < arguments.Length ? arguments[at + 1] : null;

    private IEnumerable<(string Name, AskWindow Window)> Asks()
    {
        yield return ("11-ask-save", AskWindow.Make(
            AskKind.Question,
            texts["dialog.save-first.title"],
            texts.Fill("dialog.save-first.text", ("project", "Lot Start")),
            string.Empty,
            new AskAnswer(texts["dialog.save-first.save"], AnswerKind.Good, IsDefault: true),
            new AskAnswer(texts["dialog.save-first.discard"]),
            new AskAnswer(texts["dialog.cancel"])));
        yield return ("11-ask-outside", AskWindow.Make(
            AskKind.Warning,
            texts["dialog.go-outside.title"],
            texts["dialog.go-outside.text"],
            "192.0.2.10:5000\n192.0.2.11:5000",
            new AskAnswer(texts["dialog.go-outside.yes"], AnswerKind.Risky),
            new AskAnswer(texts["dialog.go-outside.no"], IsDefault: true)));
    }

    /// <summary>Waits until the window has nothing left to do, twice: a layout can ask for another.</summary>
    private static async Task SettleAsync()
    {
        for (var time = 0; time < 2; time++)
        {
            await Task.Delay(300);
            await Dispatcher.CurrentDispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        }
    }

    private static async Task UntilAsync(Func<bool> isSo, TimeSpan most)
    {
        for (var end = DateTime.UtcNow + most; !isSo() && DateTime.UtcNow < end;)
        {
            await Task.Delay(50);
        }
    }

    private static void Picture(Window window, string folder, string name)
    {
        var content = (FrameworkElement)window.Content;

        // What is drawn begins where the content does, so its margin is in the picture.
        var (width, height) = (content.ActualWidth + content.Margin.Left + content.Margin.Right, content.ActualHeight + content.Margin.Top + content.Margin.Bottom);
        var picture = new RenderTargetBitmap((int)(width * Scale), (int)(height * Scale), 96 * Scale, 96 * Scale, PixelFormats.Pbgra32);

        try
        {
            picture.Render(content);
        }
        catch (FileNotFoundException)
        {
            // WPF draws a picture without the graphics card, and Wine does not have what it needs to do that in 3D.
            return;
        }

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(picture));
        using var file = File.Create(Path.Combine(folder, $"{name}.png"));
        encoder.Save(file);
    }
}
