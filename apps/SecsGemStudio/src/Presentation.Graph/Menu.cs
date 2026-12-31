// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using Barbatos.SecsGemStudio.Presentation.Dragging;
using Barbatos.SecsGemStudio.Presentation.Menus;
using Barbatos.Wpf.Aquarius.Composition;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>Shows what there is to choose from: where something was let go, and wherever somebody clicks with the button on the right.</summary>
/// <remarks>
/// What is in a menu is said by an <see cref="IMenuSource"/>, which knows no window. Here is only how it looks, where it
/// comes up, and which row it is about.
/// </remarks>
public static class Menu
{
    /// <summary>What says what is in the menu of a list, or of whatever else has one.</summary>
    public static readonly DependencyProperty SourceProperty = DependencyProperty.RegisterAttached(
        "Source", typeof(Type), typeof(Menu), new PropertyMetadata(null, OnSourceChanged));

    /// <summary>What a menu is about that is asked for here, if that is no row of a list.</summary>
    public static readonly DependencyProperty AboutProperty = DependencyProperty.RegisterAttached(
        "About", typeof(object), typeof(Menu), new PropertyMetadata(null));

    /// <summary>Whether a menu is open that is about the row that something is in.</summary>
    public static readonly DependencyProperty IsOpenProperty = DependencyProperty.RegisterAttached(
        "IsOpen", typeof(bool), typeof(Menu), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));

    /// <summary>Gets what says what is in the menu.</summary>
    public static Type? GetSource(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (Type?)element.GetValue(SourceProperty);
    }

    /// <summary>Sets what says what is in the menu. It is an <see cref="IMenuSource"/> that the application has registered.</summary>
    public static void SetSource(DependencyObject element, Type? value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(SourceProperty, value);
    }

    /// <summary>Gets what a menu is about that is asked for here.</summary>
    public static object? GetAbout(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return element.GetValue(AboutProperty);
    }

    /// <summary>Sets what a menu is about that is asked for here.</summary>
    public static void SetAbout(DependencyObject element, object? value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(AboutProperty, value);
    }

    /// <summary>Gets whether a menu is open that is about the row that something is in.</summary>
    public static bool GetIsOpen(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (bool)element.GetValue(IsOpenProperty);
    }

    /// <summary>Sets whether a menu is open that is about it.</summary>
    public static void SetIsOpen(DependencyObject element, bool value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(IsOpenProperty, value);
    }

    /// <summary>Gives every text box a menu that looks like the others and speaks the language of the window, with what its row has as well.</summary>
    /// <param name="texts">The texts.</param>
    public static void ServeTextBoxes(IStudioTexts texts)
    {
        ArgumentNullException.ThrowIfNull(texts);

        // A text box shows a menu of its own, unless it was told to have none. It has to be told before it is asked.
        EventManager.RegisterClassHandler(typeof(TextBoxBase), UIElement.PreviewMouseRightButtonDownEvent, new MouseButtonEventHandler((box, _) => HaveNone(box)), handledEventsToo: true);
        EventManager.RegisterClassHandler(typeof(TextBoxBase), UIElement.GotKeyboardFocusEvent, new KeyboardFocusChangedEventHandler((box, _) => HaveNone(box)), handledEventsToo: true);
        EventManager.RegisterClassHandler(typeof(TextBoxBase), FrameworkElement.ContextMenuOpeningEvent, new ContextMenuEventHandler((box, e) =>
        {
            if (box is TextBox { ContextMenu: null } text)
            {
                var (around, mark) = AskAround(text);
                var own = OfText(text, texts);

                // Somebody who has marked some of the text wants to do something with that. Otherwise it is about the row.
                Show(text.SelectionLength > 0 ? MenuEntry.Groups(own, around) : MenuEntry.Groups(around, own), text, e.CursorLeft < 0 ? new Point(0, text.ActualHeight) : null, mark);
                e.Handled = true;
            }
        }));

        static void HaveNone(object box)
        {
            if (box is TextBox text && text.ReadLocalValue(FrameworkElement.ContextMenuProperty) == DependencyProperty.UnsetValue)
            {
                text.ContextMenu = null;
            }
        }
    }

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
    /// <param name="entries">What is in it. With nothing in it there is none.</param>
    /// <param name="over">What it is about.</param>
    /// <param name="at">Where in that it comes up, or null for where the pointer is.</param>
    /// <param name="marked">The row that is marked for as long as it is open, or null.</param>
    public static void Show(IReadOnlyList<MenuEntry> entries, FrameworkElement over, Point? at = null, DependencyObject? marked = null)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(over);

        if (entries.Count == 0)
        {
            return;
        }

        var menu = new ContextMenu { Style = (Style)over.FindResource("Look.Menu"), PlacementTarget = over, Placement = PlacementMode.MousePoint };

        if (at is { } place)
        {
            (menu.Placement, menu.HorizontalOffset, menu.VerticalOffset) = (PlacementMode.Relative, place.X, place.Y);
        }

        Fill(menu.Items, entries, over);

        if (marked is not null)
        {
            SetIsOpen(marked, true);
            menu.Closed += (_, _) => marked.ClearValue(IsOpenProperty);
        }

        menu.IsOpen = true;
    }

    private static void Fill(ItemCollection items, IReadOnlyList<MenuEntry> entries, FrameworkElement over)
    {
        foreach (var entry in entries)
        {
            if (ReferenceEquals(entry, MenuEntry.Line))
            {
                items.Add(new Separator { Style = (Style)over.FindResource("Look.MenuLine") });
                continue;
            }

            var item = new MenuItem
            {
                Style = (Style)over.FindResource("Look.MenuItem"),
                Header = entry.Title,
                InputGestureText = entry.Detail,
                ToolTip = entry.Tip,
                IsEnabled = entry.IsEnabled,
                IsChecked = entry.IsChecked,
                Icon = entry.Colour is { } colour ? new Border { Width = 12, Height = 12, CornerRadius = new CornerRadius(6), Background = Colours.OfPaper(colour) }
                    : entry.Category is { } category ? new Border { Width = 4, Height = 16, CornerRadius = new CornerRadius(2), Background = Colours.OfCategory(category) }
                    : null,
            };

            if (entry.Children.Count > 0)
            {
                // A machine may have hundreds of events, and most often nobody looks at them.
                item.Items.Add(new MenuItem());
                item.SubmenuOpened += OnOpened;
            }
            else
            {
                item.Click += (_, _) => entry.Do?.Invoke();
            }

            items.Add(item);

            void OnOpened(object sender, RoutedEventArgs e)
            {
                if (e.Source == item)
                {
                    item.SubmenuOpened -= OnOpened;
                    item.Items.Clear();
                    Fill(item.Items, entry.Children, over);
                }
            }
        }
    }

    private static void OnSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is FrameworkElement element)
        {
            element.ContextMenuOpening -= OnOpening;

            if (e.NewValue is not null)
            {
                element.ContextMenuOpening += OnOpening;
            }
        }
    }

    private static void OnOpening(object sender, ContextMenuEventArgs e)
    {
        var over = (FrameworkElement)sender;
        var (entries, row) = AskAround(e.OriginalSource);
        var isByKey = e.CursorLeft < 0;

        // With a key it comes up below the row that has the keyboard, and in the middle where there are no rows.
        Show(entries, (isByKey ? row : null) ?? over, !isByKey ? null : row is null ? new Point(over.ActualWidth / 2, over.ActualHeight / 2) : new Point(0, row.ActualHeight), row);
        e.Handled = true;
    }

    /// <summary>Asks the nearest one that an element is in and that has a menu, and says which row it is about.</summary>
    private static (IReadOnlyList<MenuEntry> Entries, FrameworkElement? Row) AskAround(object? clicked)
    {
        (object What, FrameworkElement? Row)? about = null;

        foreach (var element in Around.Of(clicked))
        {
            if (about is null && element is FrameworkElement { DataContext: { } item } row and not DataGridCell && ItemsControl.ItemsControlFromItemContainer(row) is not null)
            {
                about = (item, row);
            }

            about ??= GetAbout(element) is { } said ? (said, null) : null;

            if (GetSource(element) is { } source)
            {
                return ((Setup.Resolve(source) as IMenuSource)?.MenuFor(about?.What) ?? [], about?.Row);
            }
        }

        return ([], null);
    }

    private static IReadOnlyList<MenuEntry> OfText(TextBox box, IStudioTexts texts)
    {
        var hasMarked = box.SelectionLength > 0;

        return
        [
            .. box.IsReadOnly ? [] : new[] { new MenuEntry(texts["menu.cut"], hasMarked ? () => Try(box.Cut) : null) { Detail = "Ctrl+X" } },
            new MenuEntry(texts["menu.copy"], hasMarked ? () => Try(box.Copy) : null) { Detail = "Ctrl+C" },
            .. box.IsReadOnly ? [] : new[] { new MenuEntry(texts["menu.paste"], () => Try(box.Paste)) { Detail = "Ctrl+V" } },
            new MenuEntry(texts["menu.select-all"], box.Text.Length > 0 ? () =>
            {
                box.Focus();
                box.SelectAll();
            } : null)
            {
                Detail = "Ctrl+A",
            },
        ];

        // Another program may hold the clipboard at this moment. With the key it is the same: nothing happens, and somebody tries again.
        static void Try(Action act)
        {
            try
            {
                act();
            }
            catch (COMException)
            {
            }
        }
    }
}
