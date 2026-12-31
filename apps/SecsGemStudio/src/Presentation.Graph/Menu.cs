// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Barbatos.SecsGemStudio.Presentation.Dragging;
using Barbatos.SecsGemStudio.Presentation.Menus;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>Shows what there is to choose from, where the pointer is.</summary>
public static class Menu
{
    /// <summary>Does the only thing that can become of something that was let go, or asks.</summary>
    /// <param name="aim">What can become of it.</param>
    /// <param name="over">Where it was let go.</param>
    /// <remarks>Afterwards, because whoever dragged it is waiting until it is said to have arrived.</remarks>
    public static void Drop(DropAim aim, FrameworkElement over)
    {
        ArgumentNullException.ThrowIfNull(aim);
        ArgumentNullException.ThrowIfNull(over);
        over.Dispatcher.InvokeAsync(
            () =>
            {
                if (aim.Ways is [var only])
                {
                    only.Do?.Invoke();
                }
                else if (aim.IsGood)
                {
                    Show(aim.Ways, over);
                }
            },
            DispatcherPriority.Input);
    }

    /// <summary>Shows a menu.</summary>
    /// <param name="entries">What is in it.</param>
    /// <param name="over">What it is about.</param>
    public static void Show(IReadOnlyList<MenuEntry> entries, FrameworkElement over)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(over);
        var menu = new ContextMenu { Style = (Style)over.FindResource("Look.Menu"), PlacementTarget = over, Placement = PlacementMode.MousePoint };

        foreach (var entry in entries)
        {
            var item = new MenuItem { Style = (Style)over.FindResource("Look.MenuItem"), Header = entry.Title, InputGestureText = entry.Detail, ToolTip = entry.Tip, IsEnabled = entry.Do is not null };

            if (entry.Category is { } category)
            {
                item.Icon = new Border { Width = 4, Height = 16, CornerRadius = new CornerRadius(2), Background = Colours.OfCategory(category) };
            }

            item.Click += (_, _) => entry.Do?.Invoke();
            menu.Items.Add(item);
        }

        menu.IsOpen = true;
    }
}
