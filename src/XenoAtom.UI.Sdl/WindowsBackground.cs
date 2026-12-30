// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;

namespace XenoAtom.UI.Sdl;

/// <summary>
/// The background of a window on Windows. When a window becomes larger, Windows asks it to erase the new part, before the window hears of its size. SDL 3.4 paints
/// that black for the first window of a program, and not at all later, so that it is black too. Windows lets this class paint only the new part.
/// </summary>
/// <remarks>Written by the documentation of Microsoft and the source of SDL 3.4. The check <c>new-strip</c> has run with Wine. Nobody has looked at it on a computer with Windows yet.</remarks>
internal sealed partial class WindowsBackground : WindowBackground
{
    private const uint EraseBackground = 0x0014;

    private readonly nint _next;

    // Windows keeps only a pointer to it.
    private readonly WindowsFrame.Procedure _procedure;
    private nint _brush;

    public WindowsBackground(nint window)
    {
        _procedure = Handle;
        var native = SDL.GetPointerProperty(SDL.GetWindowProperties(window), SDL.Props.WindowWin32HWNDPointer, 0);
        _next = WindowsFrame.SetProcedure(native, Marshal.GetFunctionPointerForDelegate(_procedure));
    }

    public override void SetColor(ColorRgba8 color)
    {
        var last = _brush;
        _brush = CreateSolidBrush((uint)(color.R | (color.G << 8) | (color.B << 16)));
        if (last != 0)
        {
            DeleteObject(last);
        }
    }

    // So the next size and its picture have a whole refresh to come to the screen together, and no more sizes are drawn than the screen can show. Each one
    // needs new images of the driver. Flutter does the same.
    public override void WaitForScreen() => DwmFlush();

    /// <summary>Lets all messages go on. The procedure stays: <see cref="WindowsFrame"/> or another program has put one of its own before it, and the window ends right after this.</summary>
    public override void Dispose()
    {
        if (_brush != 0)
        {
            DeleteObject(_brush);
            _brush = 0;
        }
    }

    private nint Handle(nint window, uint message, nint wide, nint @long)
    {
        if (message == EraseBackground && _brush != 0 && GetClientRect(window, out var bounds) != 0)
        {
            FillRect(wide, in bounds, _brush);
            return 1;
        }

        return WindowsFrame.CallWindowProcW(_next, window, message, wide, @long);
    }

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmFlush();

    [LibraryImport("gdi32.dll")]
    private static partial nint CreateSolidBrush(uint color);

    [LibraryImport("gdi32.dll")]
    private static partial int DeleteObject(nint value);

    [LibraryImport("user32.dll")]
    private static partial int GetClientRect(nint window, out WindowsFrame.Rect bounds);

    [LibraryImport("user32.dll")]
    private static partial int FillRect(nint device, in WindowsFrame.Rect bounds, nint brush);
}
