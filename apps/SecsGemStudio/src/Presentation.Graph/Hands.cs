// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.IO;
using System.Windows;
using System.Windows.Input;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>The hand that Windows does not have: open over what can be moved, and closed while it is.</summary>
/// <remarks>Drawn by <c>eng/make-hands.py</c>. They are in <c>Look.xaml</c> as well, for the views that do not know this project.</remarks>
public static class Hands
{
    /// <summary>Gets the open one.</summary>
    public static Cursor Open { get; } = Of("Open", Cursors.Hand);

    /// <summary>Gets the closed one.</summary>
    public static Cursor Closed { get; } = Of("Closed", Cursors.SizeAll);

    private static Cursor Of(string name, Cursor otherwise)
    {
        try
        {
            var file = Application.GetResourceStream(new Uri($"pack://application:,,,/Barbatos.SecsGemStudio.Presentation.Graph;component/Hands/{name}.cur"));
            return new Cursor(file.Stream, scaleWithDpi: true);
        }
        catch (Exception exception) when (exception is IOException or ArgumentException or System.ComponentModel.Win32Exception)
        {
            // WPF writes a cursor to the folder for temporary files to load it from there. Without one there is still a hand.
            return otherwise;
        }
    }
}
