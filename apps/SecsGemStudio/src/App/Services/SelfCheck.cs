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
using Barbatos.SecsGemStudio.Presentation.Arranging;
using Barbatos.SecsGemStudio.Presentation.Customers;
using Barbatos.SecsGemStudio.Presentation.Floor;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Presentation.Guides;
using Barbatos.SecsGemStudio.Presentation.Inspector;
using Barbatos.SecsGemStudio.Presentation.Messages;
using Barbatos.SecsGemStudio.Presentation.Production;
using Barbatos.SecsGemStudio.Presentation.Projects;
using Barbatos.SecsGemStudio.Presentation.Running;
using Barbatos.SecsGemStudio.Presentation.Updating;

namespace Barbatos.SecsGemStudio.App.Services;

/// <summary>Opens the samples, runs them and keeps pictures of the window, so that a computer without anybody at it can tell whether Studio works.</summary>
/// <remarks>
/// <c>SecsGemStudio --self-check folder [--language vi-VN]</c> ends with 0 if every scenario passed and nothing went wrong.
/// The pictures that the manual has are in <c>manual</c> below that folder, under the names that it has for them.
/// </remarks>
internal sealed partial class SelfCheck(ShellViewModel shell, PanelsViewModel panels, RunViewModel run, TraceViewModel trace, FloorViewModel floor, ScenarioGraphViewModel graph, ProjectTreeViewModel tree, MessagesViewModel messages, CustomersViewModel customers, ProductionViewModel production, LotsViewModel lots, InspectorViewModel inspector, GuideViewModel guide, VersionsViewModel versions, ISelection selection, IStudioTexts texts, FileLoggerProvider log)
{
    /// <summary>What Studio ends with when its log has an error.</summary>
    public const int SomethingWentWrong = 3;

    /// <summary>Where the pictures of the manual go.</summary>
    private const string Manual = "manual";

    private const double Scale = 1.5;

    /// <summary>Gets a value indicating whether nobody is there to read a message.</summary>
    public static bool IsRunning { get; } = Folder(Environment.GetCommandLineArgs()) is not null || Measurement.Folder(Environment.GetCommandLineArgs()) is not null;

    public static string? Folder(string[] arguments) => After(arguments, "--self-check");

    public static string? Culture(string[] arguments) => After(arguments, "--language");

    public async Task<int> RunAsync(MainWindow window, string folder)
    {
        Directory.CreateDirectory(Path.Combine(folder, Manual));
        List<string> missing = [];

        try
        {
            await SettleAsync();
            Picture(window, folder, "1-welcome");

            await shell.OpenSampleCommand.ExecuteAsync(null);
            await SettleAsync();
            selection.Select(new SelectedNodes(graph.Scenario!.Id, [new("send")]));
            await SettleAsync();
            Picture(window, folder, "2-scenario");

            window.Show(StudioPage.Steps);
            graph.Show(graph.Scenario!.Id, new("send"));
            await SettleAsync();
            Picture(window, folder, "3-step");
            graph.ShowAllCommand.Execute(null);

            // At its own pace until the machine is at work, to see how long that still takes.
            selection.Select(null);
            run.StartCommand.Execute(null);
            await UntilAsync(() => graph.Nodes.Any(node => node.Id.Value == "etch" && node.Countdown is not null), TimeSpan.FromSeconds(30));
            await Task.Delay(700);
            Picture(window, folder, "4-waiting");
            Picture(window, folder, $"{Manual}/waiting", window.MiddlePart);
            Expect(graph.Nodes.Any(node => node.WaitPart > 0), "a step that waits has a countdown");

            // The machine begins on the floor when what it was told has come to it there.
            await UntilAsync(() => floor.Stations.Any(station => station.WorkPart > 0), TimeSpan.FromSeconds(20));
            Expect(floor.Stations.Any(station => station.WorkPart > 0), "a machine at work has a bar");

            run.Speed = run.Speeds[^1];
            await UntilAsync(() => !run.IsRunning, TimeSpan.FromSeconds(30));
            trace.Selected = trace.Rows.FirstOrDefault(row => row.Name == "S2F41");
            await SettleAsync();
            Picture(window, folder, "4-run");
            window.Show(StudioPage.Project);
            await SettleAsync();
            Picture(window, folder, $"{Manual}/window");

            // The messages go on for a while on the floor, and the lamps are what they are when all have arrived.
            await UntilAsync(() => !floor.IsMoving, TimeSpan.FromSeconds(30));
            Expect(run.HasPassed == true, "the first lot passes");
            Expect(floor.Stations.All(station => station.Lamp == LampState.Ready), "every lamp is green afterwards");
            floor.ReplayCommand.Execute(null);
            await UntilAsync(() => floor.Packets.Count > 0, TimeSpan.FromSeconds(5));
            await Task.Delay(PacketPlayer.Trip / 2);
            Picture(window, folder, "4-replay");
            Picture(window, folder, $"{Manual}/run");

            window.Show(StudioPage.Machine);
            tree.SelectCommand.Execute(tree.Links[0]);
            await SettleAsync();
            Picture(window, folder, "5-machine");
            Picture(window, folder, $"{Manual}/machine", window.MiddlePart);

            window.Show(StudioPage.Messages);
            messages.Selected = messages.Rows.First(row => row.Key == "S2F41");
            await SettleAsync();
            Picture(window, folder, "6-messages");

            var wire = trace.Rows.Select(row => $"{row.Time} {row.From} {row.To} {row.Name} {row.Text}").ToList();

            window.Show(StudioPage.Customers);
            customers.Shown = customers.Choices[^1];
            tree.SelectCommand.Execute(tree.Links[0]);
            await SettleAsync();
            Picture(window, folder, "7-customer");
            Picture(window, folder, $"{Manual}/customers", window.MiddlePart);

            window.Show(StudioPage.Scenario);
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

            // Nobody is there to say whether that may go, and with nothing changed nobody has to.
            while (shell.CanUndo)
            {
                shell.UndoCommand.Execute(null);
                await SettleAsync();
            }

            foreach (var sample in shell.Lessons.Skip(1))
            {
                await shell.OpenSampleCommand.ExecuteAsync(sample);
                await SettleAsync();

                foreach (var scenario in tree.Scenarios.ToList())
                {
                    tree.SelectCommand.Execute(scenario);
                    await SettleAsync();
                    run.StartCommand.Execute(null);
                    await UntilAsync(() => !run.IsRunning, TimeSpan.FromSeconds(30));
                    Expect(run.HasPassed == true, $"{scenario.Name} of {sample.Key} passes");

                    if (sample.Key == "trouble" && scenario == tree.Scenarios[0])
                    {
                        // The floor shows it at its own pace, so it comes there after the run is over.
                        await UntilAsync(() => floor.Strikes.Count > 0, TimeSpan.FromSeconds(10));
                        await SettleAsync();
                        Picture(window, folder, $"{Manual}/faults", window.FloorPart);
                    }
                }

                tree.SelectCommand.Execute(tree.Scenarios[0]);
                guide.NextCommand.Execute(null);
                await SettleAsync();
                Picture(window, folder, $"10-{sample.Key}");
            }

            if (await RunLinesAsync(window, folder) is { Count: > 0 } left)
            {
                await File.WriteAllLinesAsync(Path.Combine(folder, "error.txt"), left);
                return SomethingWentWrong;
            }

            if (await LookAtVersionsAsync(window, folder) is { Count: > 0 } about)
            {
                await File.WriteAllLinesAsync(Path.Combine(folder, "error.txt"), about);
                return SomethingWentWrong;
            }

            if (await ArrangeAsync(window, folder) is { Count: > 0 } wrong)
            {
                await File.WriteAllLinesAsync(Path.Combine(folder, "error.txt"), wrong);
                return SomethingWentWrong;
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

            // F1 has to have something to open, in whichever language Studio is.
            foreach (var culture in shell.Languages.Select(language => language.Culture.Name))
            {
                if (!File.Exists(StudioHelp.PageOf(culture, "index")))
                {
                    await File.WriteAllTextAsync(Path.Combine(folder, "error.txt"), $"There is no manual in {culture}.");
                    return SomethingWentWrong;
                }
            }

            if (missing.Count > 0)
            {
                await File.WriteAllLinesAsync(Path.Combine(folder, "error.txt"), missing.Select(what => $"It is not so that {what}."));
                return 1;
            }

            // A window that is only half there has said so in the log, and nowhere else.
            if (!log.Errors.IsEmpty)
            {
                await File.WriteAllLinesAsync(Path.Combine(folder, "error.txt"), log.Errors);
                return SomethingWentWrong;
            }

            return 0;

            void Expect(bool isSo, string what)
            {
                if (!isSo)
                {
                    missing.Add(what);
                }
            }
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
        yield return ("11-ask-name", StudioDialogs.WhatToCallArrangement(texts, texts.Fill("view.own-name", ("number", "1"))));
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

    /// <summary>Keeps a picture of a window, or of a part of it.</summary>
    private static void Picture(Window window, string folder, string name, FrameworkElement? part = null)
    {
        var content = (FrameworkElement)window.Content;

        // What is drawn begins where the content does, so its margin is in the picture.
        var size = new Size(content.ActualWidth + content.Margin.Left + content.Margin.Right, content.ActualHeight + content.Margin.Top + content.Margin.Bottom);

        try
        {
            var picture = Drawn(content, size);
            Keep(part is null ? picture : new CroppedBitmap(picture, PlaceOf(part, window)), folder, name);
        }
        catch (FileNotFoundException)
        {
            // WPF draws a picture without the graphics card, and Wine does not have what it needs to do that in 3D.
        }
    }

    private static RenderTargetBitmap Drawn(FrameworkElement element) => Drawn(element, element.RenderSize);

    private static RenderTargetBitmap Drawn(Visual visual, Size size)
    {
        var picture = new RenderTargetBitmap((int)(size.Width * Scale), (int)(size.Height * Scale), 96 * Scale, 96 * Scale, PixelFormats.Pbgra32);
        picture.Render(visual);
        return picture;
    }

    private static void Keep(BitmapSource picture, string folder, string name)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(picture));
        using var file = File.Create(Path.Combine(folder, $"{name}.png"));
        encoder.Save(file);
    }

    /// <summary>Gets where a part is in the picture of its window. Half a dot at the edge is left out.</summary>
    private static Int32Rect PlaceOf(FrameworkElement part, Window window)
    {
        var at = part.TransformToAncestor(window).TransformBounds(new Rect(part.RenderSize));
        var (left, top) = ((int)Math.Ceiling(at.Left * Scale), (int)Math.Ceiling(at.Top * Scale));
        return new Int32Rect(left, top, (int)(at.Right * Scale) - left, (int)(at.Bottom * Scale) - top);
    }
}
