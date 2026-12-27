// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Runtime.InteropServices;
using System.Windows;

namespace Barbatos.SecsGemStudio.Spikes.Desktop.Measuring;

/// <summary>What WPF does not say: the time of a thread, the name of the graphics card, and a real pointer.</summary>
internal static partial class Native
{
    private const uint LeftDown = 0x0002;
    private const uint LeftUp = 0x0004;

    public static TimeSpan ThreadTime()
        => GetThreadTimes(GetCurrentThread(), out _, out _, out var kernel, out var user) ? new TimeSpan(kernel + user) : TimeSpan.Zero;

    public static string Display()
    {
        var device = new DisplayDevice { Size = Marshal.SizeOf<DisplayDevice>() };
        return EnumDisplayDevices(null, 0, ref device, 0) ? device.Description : "unknown";
    }

    public static int RefreshRate()
    {
        var screen = GetDC(0);

        try
        {
            return GetDeviceCaps(screen, 116);
        }
        finally
        {
            _ = ReleaseDC(0, screen);
        }
    }

    /// <summary>Draws from one place on the screen to another with the left button held.</summary>
    /// <param name="from">Where the button goes down.</param>
    /// <param name="to">Where the pointer goes.</param>
    /// <param name="arrived">Ends when the window has seen the pointer at the end. The button goes up after it.</param>
    public static async Task DragAsync(Point from, Point to, Func<Task> arrived)
    {
        Move(from);
        await Task.Delay(80);
        MouseEvent(LeftDown, 0, 0, 0, 0);
        await Task.Delay(80);

        for (var step = 1; step <= 12; step++)
        {
            Move(from + ((to - from) * step / 12));
            await Task.Delay(20);
        }

        await arrived();
        MouseEvent(LeftUp, 0, 0, 0, 0);
        await Task.Delay(120);
    }

    private static void Move(Point to) => SetCursorPos((int)Math.Round(to.X), (int)Math.Round(to.Y));

    [LibraryImport("kernel32.dll")]
    private static partial nint GetCurrentThread();

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetThreadTimes(nint thread, out long created, out long exited, out long kernel, out long user);

    [LibraryImport("user32.dll")]
    private static partial nint GetDC(nint window);

    [LibraryImport("user32.dll")]
    private static partial int ReleaseDC(nint window, nint context);

    [LibraryImport("gdi32.dll")]
    private static partial int GetDeviceCaps(nint context, int index);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetCursorPos(int x, int y);

    [LibraryImport("user32.dll", EntryPoint = "mouse_event")]
    private static partial void MouseEvent(uint flags, int x, int y, uint data, nuint extra);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "EnumDisplayDevicesW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayDevices(string? device, uint number, ref DisplayDevice found, uint flags);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayDevice
    {
        public int Size;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string Name;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Description;

        public uint State;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Id;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Key;
    }
}
