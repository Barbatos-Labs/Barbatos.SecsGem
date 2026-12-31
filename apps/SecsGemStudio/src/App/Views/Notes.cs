// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Presentation.Updating;

namespace Barbatos.SecsGemStudio.App.Views;

/// <summary>Shows the notes of a release as a text that can be marked and copied.</summary>
public static class Notes
{
    private const double MarkWidth = 22;

    /// <summary>What they say.</summary>
    public static readonly DependencyProperty BlocksProperty = DependencyProperty.RegisterAttached("Blocks", typeof(ValueList<NoteBlock>), typeof(Notes), new PropertyMetadata(default(ValueList<NoteBlock>), OnChanged));

    /// <summary>What is done with a link. It gets the page.</summary>
    public static readonly DependencyProperty FollowProperty = DependencyProperty.RegisterAttached("Follow", typeof(ICommand), typeof(Notes), new PropertyMetadata(null, OnChanged));

    /// <summary>Gets what they say.</summary>
    public static ValueList<NoteBlock> GetBlocks(FlowDocumentScrollViewer viewer) => (ValueList<NoteBlock>)viewer.GetValue(BlocksProperty);

    /// <summary>Sets what they say.</summary>
    public static void SetBlocks(FlowDocumentScrollViewer viewer, ValueList<NoteBlock> value) => viewer.SetValue(BlocksProperty, value);

    /// <summary>Gets what is done with a link.</summary>
    public static ICommand? GetFollow(FlowDocumentScrollViewer viewer) => (ICommand?)viewer.GetValue(FollowProperty);

    /// <summary>Sets what is done with a link.</summary>
    public static void SetFollow(FlowDocumentScrollViewer viewer, ICommand? value) => viewer.SetValue(FollowProperty, value);

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var viewer = (FlowDocumentScrollViewer)d;

        Brush Of(string name) => (Brush)viewer.FindResource(name);

        var document = new FlowDocument
        {
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 14,
            Foreground = Of("Look.Text"),
            PagePadding = new Thickness(16, 0, 16, 8),
            TextAlignment = TextAlignment.Left,
        };

        foreach (var block in GetBlocks(viewer))
        {
            var lines = new Paragraph { Margin = new Thickness(0, 0, 0, 8) };

            switch (block.Kind)
            {
                case NoteKind.Heading:
                    (lines.FontSize, lines.FontWeight, lines.Margin) = (block.Level switch { 1 => 19, 2 => 17, _ => 15 }, FontWeights.SemiBold, new Thickness(0, 10, 0, 6));
                    break;

                case NoteKind.Item:
                    // The mark hangs in front of the lines, and all of them begin at the same place, however wide it is.
                    lines.Margin = new Thickness(MarkWidth * block.Level, 0, 0, 5);

                    if (block.Mark.Length > 0)
                    {
                        lines.TextIndent = -MarkWidth;
                        lines.Inlines.Add(new InlineUIContainer(new TextBlock { Width = MarkWidth, Text = block.Mark, FontSize = document.FontSize, Foreground = Of("Look.Dim") }) { BaselineAlignment = BaselineAlignment.TextBottom });
                    }

                    break;

                case NoteKind.Code:
                    (lines.Background, lines.Padding, lines.FontFamily, lines.FontSize) = (Of("Look.Raised"), new Thickness(10, 7, 10, 7), new FontFamily("Consolas"), 13);
                    break;

                case NoteKind.Quote:
                    (lines.BorderBrush, lines.BorderThickness, lines.Padding, lines.Foreground) = (Of("Look.Line"), new Thickness(3, 0, 0, 0), new Thickness(12, 0, 0, 0), Of("Look.Dim"));
                    break;

                case NoteKind.Rule:
                    (lines.BorderBrush, lines.BorderThickness, lines.Margin) = (Of("Look.Line"), new Thickness(0, 1, 0, 0), new Thickness(0, 8, 0, 8));
                    break;
            }

            foreach (var part in block.Parts)
            {
                var run = new Run(part.Text);

                if (part.IsBold)
                {
                    run.FontWeight = FontWeights.SemiBold;
                }

                if (part.IsItalic)
                {
                    run.FontStyle = FontStyles.Italic;
                }

                if (part.IsCode && block.Kind != NoteKind.Code)
                {
                    (run.FontFamily, run.Background) = (new FontFamily("Consolas"), Of("Look.Raised"));
                }

                lines.Inlines.Add(part.Link is { } link
                    ? new Hyperlink(run) { Command = GetFollow(viewer), CommandParameter = link, Foreground = Of("Look.Accent"), ToolTip = link.ToString(), Focusable = false }
                    : run);
            }

            document.Blocks.Add(lines);
        }

        viewer.Document = document;
    }
}
