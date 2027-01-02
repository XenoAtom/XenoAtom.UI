// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;

namespace Videos.Capture;

/// <summary>The window of a sample on the screens of somebody who perhaps works meanwhile. It looks for a free screen, and sees when the mouse of the person comes into the picture.</summary>
/// <remarks>Only Windows needs it: Tiny Clips records the mouse that is over a window there.</remarks>
internal sealed partial class FilmedWindow : IAsyncDisposable
{
    private const uint NoSizeNoOrder = 0x0001 | 0x0004 | 0x0010;
    private const uint NearestMonitor = 2;

    private readonly nint _handle;
    private readonly CancellationTokenSource _end = new();
    private readonly Task _watch;

    private FilmedWindow(nint handle)
    {
        _handle = handle;
        _watch = WatchAsync();
    }

    /// <summary>Gets whether the mouse was over the window since the last <see cref="Reset"/>.</summary>
    public bool HasSeenMouse { get; private set; }

    /// <summary>Forgets what was before the recording.</summary>
    public void Reset() => HasSeenMouse = false;

    /// <summary>Brings the window to a screen on which nobody works, when there is one, and the mouse out of it.</summary>
    /// <param name="handle">The window.</param>
    /// <param name="foreground">The window in which the person has worked before this one has opened.</param>
    public static async Task<FilmedWindow> PlaceAsync(nint handle, nint foreground)
    {
        if (OperatingSystem.IsWindows() && GetWindowRect(handle, out var window))
        {
            var used = MonitorFromWindow(foreground, NearestMonitor);
            var screens = GetScreens();
            var screen = screens.FirstOrDefault(screen => screen.Handle != used, screens[0]).Area;
            var (width, height) = (window.Right - window.Left, window.Bottom - window.Top);
            SetWindowPos(handle, 0, screen.Left + Math.Max(0, (screen.Right - screen.Left - width) / 2), screen.Top + Math.Max(0, (screen.Bottom - screen.Top - height) / 2), 0, 0, NoSizeNoOrder);
            await Task.Delay(200);
            if (IsMouseOver(handle))
            {
                SetCursorPos(screen.Right - 1, screen.Bottom - 1);
            }
        }

        return new FilmedWindow(handle);
    }

    /// <summary>Gets the window that has the keyboard now.</summary>
    public static nint GetForeground() => OperatingSystem.IsWindows() ? GetForegroundWindow() : 0;

    public async ValueTask DisposeAsync()
    {
        await _end.CancelAsync();
        await _watch;
        _end.Dispose();
    }

    private async Task WatchAsync()
    {
        while (OperatingSystem.IsWindows() && !_end.IsCancellationRequested)
        {
            HasSeenMouse |= IsMouseOver(_handle);
            await Task.Delay(30, _end.Token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    private static bool IsMouseOver(nint handle)
        => GetCursorPos(out var mouse) && GetWindowRect(handle, out var window) && mouse.X >= window.Left && mouse.X < window.Right && mouse.Y >= window.Top && mouse.Y < window.Bottom;

    private static unsafe List<(nint Handle, Rect Area)> GetScreens()
    {
        var screens = new List<(nint, Rect)>();
        var list = GCHandle.Alloc(screens);
        try
        {
            EnumDisplayMonitors(0, 0, &Add, GCHandle.ToIntPtr(list));
        }
        finally
        {
            list.Free();
        }

        return screens;

        [UnmanagedCallersOnly]
        static int Add(nint monitor, nint context, Rect* area, nint list)
        {
            ((List<(nint, Rect)>)GCHandle.FromIntPtr(list).Target!).Add((monitor, *area));
            return 1;
        }
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool EnumDisplayMonitors(nint context, nint clip, delegate* unmanaged<nint, nint, Rect*, nint, int> add, nint data);

    [LibraryImport("user32.dll")]
    private static partial nint MonitorFromWindow(nint window, uint flags);

    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(nint window, out Rect rect);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetCursorPos(out Point point);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetCursorPos(int x, int y);

    private struct Point
    {
        public int X;
        public int Y;
    }

    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
