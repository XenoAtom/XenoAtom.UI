// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>
/// Changes the size of a window on Windows, and looks at its pixels. It takes the mouse only when <c>CHECK_MOUSE</c> is 1, because a person can sit at this computer. Wine also
/// runs it, whose windows are written after the documentation of Windows.
/// </summary>
internal sealed partial class WindowsUser(CheckRun run) : NoUser(run)
{
    private const uint NoMove = 0x0002, NoOrder = 0x0004, NoActivate = 0x0010;
    private const uint Moved = 0x0001, LeftDown = 0x0002, LeftUp = 0x0004, RightDown = 0x0008, RightUp = 0x0010, Absolute = 0x8000;
    private const int Maximize = 3, Normal = 9;

    public override void Move(Window window, PointF64 position)
    {
        VerifyMouse();
        var (native, scale) = (GetNative(window), window.Scale);
        var place = new Point { X = (int)(position.X * scale), Y = (int)(position.Y * scale) };
        Ask(() => ClientToScreen(native, ref place));
        MoveOnScreen(place.X, place.Y);
    }

    public override void MoveOnScreen(int x, int y)
    {
        VerifyMouse();

        // From one corner of the display to the other it is 65536 steps.
        SendMouse(Moved | Absolute, (int)(((x * 65536L) + 32768) / GetSystemMetrics(0)), (int)(((y * 65536L) + 32768) / GetSystemMetrics(1)));
    }

    public override void Press(PointerButton button) => Send(button, LeftDown, RightDown);

    public override void Release(PointerButton button) => Send(button, LeftUp, RightUp);

    public override void Resize(Window window, SizeF64 size)
    {
        var (native, scale) = (GetNative(window), window.Scale);
        Ask(() => SetSize(native, size, scale));
    }

    // The pictures of the GPU are not in the window itself, only on the screen.
    public override Bitmap? TakePicture(Window window)
    {
        var native = GetNative(window);
        return Run.IsSoftware ? Ask(() => TakePicture(native)) : null;
    }

    public override Bitmap? TakeLarger(Window window, SizeF64? size, ColorRgba8 background)
    {
        var (native, scale) = (GetNative(window), window.Scale);
        return Ask(() => Run.Platform.WithoutFrames(() =>
        {
            var isLarger = size is { } wanted ? SetSize(native, wanted, scale) : ShowWindow(native, Maximize) != 0;
            CheckRun.IsTrue(isLarger);
            return Run.IsSoftware ? TakePicture(native) : null;
        }));
    }

    public override void Restore(Window window)
    {
        var native = GetNative(window);
        Ask(() => ShowWindow(native, Normal));
    }

    private nint GetNative(Window window) => Ask(() => SdlWindow.FindPointer(GetHandle(window), SDL_PROP_WINDOW_WIN32_HWND_POINTER));

    private static void Send(PointerButton button, uint left, uint right)
    {
        VerifyMouse();
        SendMouse(button switch
        {
            PointerButton.Left => left,
            PointerButton.Right => right,
            _ => throw new CheckSkippedException("Only the left and the right button are written for Windows."),
        }, 0, 0);
    }

    private static void VerifyMouse()
    {
        if (Environment.GetEnvironmentVariable("CHECK_MOUSE") != "1")
        {
            throw new CheckSkippedException("CHECK_MOUSE does not say that nobody else needs the mouse.");
        }
    }

    // As the system does it while a user pulls the edge: all messages come before it returns.
    private static bool SetSize(nint native, SizeF64 size, double scale)
    {
        GetWindowRect(native, out var outside);
        GetClientRect(native, out var inside);
        var width = (int)Math.Round(size.Width * scale) + outside.Right - outside.Left - inside.Right;
        var height = (int)Math.Round(size.Height * scale) + outside.Bottom - outside.Top - inside.Bottom;
        return SetWindowPos(native, 0, 0, 0, width, height, NoMove | NoOrder | NoActivate) != 0;
    }

    private static unsafe Bitmap TakePicture(nint native)
    {
        const uint Copy = 0x00CC0020;
        GetClientRect(native, out var bounds);
        var (width, height) = (bounds.Right, bounds.Bottom);
        var source = GetDC(native);
        var target = CreateCompatibleDC(source);

        // The rows of a negative height go from above to below.
        var info = new BitmapInfo { Size = (uint)sizeof(BitmapInfo), Width = width, Height = -height, Planes = 1, BitCount = 32 };
        var bitmap = CreateDIBSection(source, in info, 0, out var bits, 0, 0);
        try
        {
            CheckRun.IsTrue(bits is not null);
            SelectObject(target, bitmap);
            CheckRun.IsTrue(BitBlt(target, 0, 0, width, height, source, 0, 0, Copy) != 0);
            return new Bitmap(new Size32(width, height), BitmapFormat.Bgra8Srgb, BitmapAlpha.Opaque, new ReadOnlySpan<byte>(bits, width * height * 4));
        }
        finally
        {
            DeleteDC(target);
            DeleteObject(bitmap);
            ReleaseDC(native, source);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    // BITMAPINFOHEADER
    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo
    {
        public uint Size;
        public int Width;
        public int Height;
        public ushort Planes;
        public ushort BitCount;
        public uint Compression;
        public uint ImageSize;
        public int DotsX;
        public int DotsY;
        public uint UsedColors;
        public uint ImportantColors;
    }

    [LibraryImport("user32.dll")]
    private static partial int ClientToScreen(nint window, ref Point place);

    [LibraryImport("user32.dll")]
    private static partial int GetSystemMetrics(int index);

    [LibraryImport("user32.dll", EntryPoint = "mouse_event")]
    private static partial void SendMouse(uint what, int x, int y, uint data = 0, nuint extra = 0);

    [LibraryImport("user32.dll")]
    private static partial int GetWindowRect(nint window, out Rect bounds);

    [LibraryImport("user32.dll")]
    private static partial int GetClientRect(nint window, out Rect bounds);

    [LibraryImport("user32.dll")]
    private static partial int SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [LibraryImport("user32.dll")]
    private static partial int ShowWindow(nint window, int command);

    [LibraryImport("user32.dll")]
    private static partial nint GetDC(nint window);

    [LibraryImport("user32.dll")]
    private static partial int ReleaseDC(nint window, nint device);

    [LibraryImport("gdi32.dll")]
    private static partial nint CreateCompatibleDC(nint device);

    [LibraryImport("gdi32.dll")]
    private static partial int DeleteDC(nint device);

    [LibraryImport("gdi32.dll")]
    private static unsafe partial nint CreateDIBSection(nint device, in BitmapInfo info, uint usage, out void* bits, nint section, uint offset);

    [LibraryImport("gdi32.dll")]
    private static partial nint SelectObject(nint device, nint value);

    [LibraryImport("gdi32.dll")]
    private static partial int DeleteObject(nint value);

    [LibraryImport("gdi32.dll")]
    private static partial int BitBlt(nint target, int x, int y, int width, int height, nint source, int sourceX, int sourceY, uint operation);
}
