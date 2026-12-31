// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;

namespace Measure;

/// <summary>The functions of X11 that see the screen and play the user.</summary>
internal static unsafe partial class X
{
    public const int DamageRaw = 0;
    public const int SubstructureNotify = 1 << 19;

    [StructLayout(LayoutKind.Sequential)]
    public struct Image
    {
        public int Width, Height, Offset, Format;
        public byte* Data;
        public int ByteOrder, Unit, BitOrder, Pad, Depth, BytesPerLine, BitsPerPixel;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Attributes
    {
        public int X, Y, Width, Height, Border, Depth;
        public nint Visual, Root;
        public int Class, BitGravity, WinGravity, BackingStore;
        public nuint BackingPlanes, BackingPixel;
        public int SaveUnder;
        public nint Colormap;
        public int MapInstalled, MapState;
        public nint AllEventMasks, YourEventMask, DoNotPropagate;
        public int OverrideRedirect;
        public nint Screen;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PollFd
    {
        public int Fd;
        public short Events, Revents;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct TimeSpec
    {
        public long Seconds, Nanoseconds;
    }

    [LibraryImport("libX11.so.6")] public static partial int XInitThreads();
    [LibraryImport("libX11.so.6")] public static partial nint XOpenDisplay(nint name);
    [LibraryImport("libX11.so.6")] public static partial int XCloseDisplay(nint display);
    [LibraryImport("libX11.so.6")] public static partial nint XDefaultRootWindow(nint display);
    [LibraryImport("libX11.so.6")] public static partial int XConnectionNumber(nint display);
    [LibraryImport("libX11.so.6")] public static partial int XPending(nint display);
    [LibraryImport("libX11.so.6")] public static partial int XNextEvent(nint display, byte* e);
    [LibraryImport("libX11.so.6")] public static partial int XFlush(nint display);
    [LibraryImport("libX11.so.6")] public static partial int XSync(nint display, int discard);
    [LibraryImport("libX11.so.6")] public static partial int XFree(nint data);
    [LibraryImport("libX11.so.6")] public static partial int XQueryTree(nint display, nint window, out nint root, out nint parent, out nint children, out uint count);
    [LibraryImport("libX11.so.6")] public static partial int XFetchName(nint display, nint window, out nint name);
    [LibraryImport("libX11.so.6")] public static partial int XGetWindowAttributes(nint display, nint window, out Attributes attributes);
    [LibraryImport("libX11.so.6")] public static partial int XTranslateCoordinates(nint display, nint from, nint to, int x, int y, out int toX, out int toY, out nint child);
    [LibraryImport("libX11.so.6")] public static partial Image* XGetImage(nint display, nint window, int x, int y, uint width, uint height, nuint planes, int format);
    [LibraryImport("libX11.so.6")] public static partial int XDestroyImage(Image* image);
    [LibraryImport("libX11.so.6")] public static partial int XMoveResizeWindow(nint display, nint window, int x, int y, uint width, uint height);
    [LibraryImport("libX11.so.6")] public static partial int XResizeWindow(nint display, nint window, uint width, uint height);
    [LibraryImport("libX11.so.6")] public static partial byte XKeysymToKeycode(nint display, nuint keysym);
    [LibraryImport("libX11.so.6")] public static partial nint XSetErrorHandler(delegate* unmanaged<nint, nint, int> handler);
    [LibraryImport("libXtst.so.6")] public static partial int XTestFakeMotionEvent(nint display, int screen, int x, int y, nuint delay);
    [LibraryImport("libXtst.so.6")] public static partial int XTestFakeButtonEvent(nint display, uint button, int isPress, nuint delay);
    [LibraryImport("libXtst.so.6")] public static partial int XTestFakeKeyEvent(nint display, uint key, int isPress, nuint delay);
    [LibraryImport("libXdamage.so.1")] public static partial int XDamageQueryExtension(nint display, out int eventBase, out int errorBase);
    [LibraryImport("libXdamage.so.1")] public static partial nint XDamageCreate(nint display, nint window, int level);
    [LibraryImport("libc")] public static partial int poll(PollFd* fds, nuint count, int timeout);
    [LibraryImport("libc")] public static partial int clock_gettime(int clock, out TimeSpec time);

    /// <summary>The processor time that all threads of a process have used, also those that have ended.</summary>
    public static double GetProcessorMilliseconds(int process)
        => clock_gettime((~process << 3) | 2, out var time) == 0 ? (time.Seconds * 1e3) + (time.Nanoseconds / 1e6) : double.NaN;
}
