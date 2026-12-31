// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Barbatos.SecsGemStudio.App.Services;

/// <summary>The screens of this computer. There may be one less than yesterday.</summary>
internal static class Screens
{
    /// <summary>Says whether somebody can take hold of a window: whether the middle of its title is on a screen.</summary>
    /// <param name="window">The window. It has to be there for Windows, and need not be seen yet.</param>
    public static bool CanReach(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        return GetWindowRect(handle, out var place) && MonitorFromPoint(new Dot((place.Left + place.Right) / 2, place.Top + 12), 0) != 0;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint window, out Place place);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromPoint(Dot dot, uint otherwise);

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct Dot(int X, int Y);

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct Place(int Left, int Top, int Right, int Bottom);
}
