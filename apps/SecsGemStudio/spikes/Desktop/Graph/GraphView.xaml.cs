// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Nodify;

namespace Barbatos.SecsGemStudio.Spikes.Desktop.Graph;

/// <summary>The scenario editor, on Nodify.</summary>
internal sealed partial class GraphView : UserControl
{
    static GraphView()
    {
        // By default the first click into the editor gives the focus to its first node, and the view moves
        // there. A connection that was being drawn then ends somewhere else.
        NodifyEditor.AutoFocusFirstElement = false;
        NodifyEditor.AutoPanOnNodeFocus = false;
    }

    public GraphView()
    {
        InitializeComponent();
        DataContext = Graph;
    }

    public ScenarioGraph Graph { get; } = new();

    public NodifyEditor Canvas => Editor;

    /// <summary>Gets where on the screen the handle of a port is, for a pointer to go there.</summary>
    public Point? HandleOnScreen(Port port)
    {
        var connector = Descendants(Editor).OfType<Connector>().FirstOrDefault(candidate => candidate.DataContext == port);
        var handle = connector is null ? null : Descendants(connector).OfType<FrameworkElement>().FirstOrDefault(element => element.Name == "PART_Connector");
        return handle?.PointToScreen(new Point(handle.ActualWidth / 2, handle.ActualHeight / 2));
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject from)
    {
        for (var n = 0; n < VisualTreeHelper.GetChildrenCount(from); n++)
        {
            var child = VisualTreeHelper.GetChild(from, n);
            yield return child;

            foreach (var further in Descendants(child))
            {
                yield return further;
            }
        }
    }
}
