// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Barbatos.SecsGemStudio.App.Views;

/// <summary>How an answer looks, for what it does.</summary>
public enum AnswerKind
{
    /// <summary>One like any other.</summary>
    Plain,

    /// <summary>What somebody most likely wants.</summary>
    Good,

    /// <summary>What cannot be taken back.</summary>
    Risky,
}

/// <summary>What a question is about.</summary>
public enum AskKind
{
    /// <summary>Something to decide.</summary>
    Question,

    /// <summary>Something to decide with care.</summary>
    Warning,

    /// <summary>Something that did not work.</summary>
    Trouble,
}

/// <summary>An answer to choose.</summary>
/// <param name="Text">What it does, and never only "yes".</param>
/// <param name="Kind">How it looks.</param>
/// <param name="IsDefault">Whether it is the one that Enter gives.</param>
public sealed record AskAnswer(string Text, AnswerKind Kind = AnswerKind.Plain, bool IsDefault = false);

/// <summary>Asks something, in the looks and the language of Studio. What Windows has for this is in neither.</summary>
public partial class AskWindow : Window
{
    private AskWindow(AskKind kind, string title, string text, string details, IReadOnlyList<AskAnswer> answers)
    {
        InitializeComponent();
        (Title, Heading.Text, Message.Text, Details.Text) = (title, title, text, details);
        Message.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        DetailsBox.Visibility = details.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        Sign.Text = kind switch
        {
            AskKind.Question => "?",
            AskKind.Warning => "!",
            _ => "×",
        };
        Disc.Fill = (Brush)FindResource(kind switch
        {
            AskKind.Question => "Look.Accent",
            AskKind.Warning => "Look.Wait",
            _ => "Look.Bad",
        });

        for (var index = 0; index < answers.Count; index++)
        {
            var (answer, chosen) = (answers[index], index);
            var button = new Button
            {
                Content = answer.Text,
                Style = (Style)Resources[$"Answer.{answer.Kind}"],
                IsDefault = answer.IsDefault,
            };
            button.Click += (_, _) =>
            {
                Chosen = chosen;
                Close();
            };
            Answers.Children.Add(button);

            if (answer.IsDefault)
            {
                FocusManager.SetFocusedElement(this, button);
            }
        }

        Chosen = answers.Count - 1;
    }

    /// <summary>Gets which answer was given. Whoever closes the window gives the last one.</summary>
    public int Chosen { get; private set; }

    /// <summary>Asks, and waits for the answer.</summary>
    /// <param name="owner">The window that it is in front of. It is darker for as long. One that is not there, or not shown yet, owns nothing.</param>
    /// <param name="kind">What it is about.</param>
    /// <param name="title">The question in a few words.</param>
    /// <param name="text">What somebody has to know to answer.</param>
    /// <param name="details">A list, or the words of whoever refused, to be copied. Nothing if there are none.</param>
    /// <param name="answers">The answers. The last one changes nothing.</param>
    /// <returns>The place of the answer among them.</returns>
    public static int Ask(Window? owner, AskKind kind, string title, string text, string details, params IReadOnlyList<AskAnswer> answers)
    {
        var window = Make(kind, title, text, details, answers);
        window.WaitBefore(owner);
        return window.Chosen;
    }

    /// <summary>Shows it and waits for a few words.</summary>
    /// <param name="owner">The window that it is in front of.</param>
    /// <returns>What is in the field, or null if nothing is or another answer than the first one was given.</returns>
    public string? AskForText(Window? owner)
    {
        WaitBefore(owner);
        return Chosen == 0 && !string.IsNullOrWhiteSpace(Field.Text) ? Field.Text.Trim() : null;
    }

    /// <summary>Makes a window that asks for a few words.</summary>
    /// <param name="title">The question in a few words.</param>
    /// <param name="text">What somebody has to know to answer.</param>
    /// <param name="proposed">What is in the field at first. It is marked, so that whoever types has something else.</param>
    /// <param name="answers">The answers. The first one takes what is in the field.</param>
    internal static AskWindow MakeForText(string title, string text, string proposed, params IReadOnlyList<AskAnswer> answers)
    {
        var window = Make(AskKind.Question, title, text, string.Empty, answers);
        (window.Field.Text, window.Field.Visibility) = (proposed, Visibility.Visible);
        window.Field.SelectAll();
        FocusManager.SetFocusedElement(window, window.Field);
        return window;
    }

    /// <summary>Makes the window and does not show it, for a picture of it.</summary>
    internal static AskWindow Make(AskKind kind, string title, string text, string details, params IReadOnlyList<AskAnswer> answers) => new(kind, title, text, details, answers);

    private void WaitBefore(Window? owner)
    {
        var behind = owner?.Content as UIElement;

        if (owner is { IsVisible: true })
        {
            Owner = owner;
        }
        else
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        behind?.Opacity = 0.45;

        try
        {
            ShowDialog();
        }
        finally
        {
            behind?.Opacity = 1;
        }
    }

    /// <summary>Leaves with the last answer, the one that changes nothing.</summary>
    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
        }
    }

    private void OnDrag(object sender, MouseButtonEventArgs e) => DragMove();
}
