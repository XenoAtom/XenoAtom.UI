// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;

namespace XenoAtom.UI.Sdl;

/// <summary>The windows of all programs on an X server, from the one on top.</summary>
internal static unsafe partial class X11Stack
{
    // The part of a window that takes the pointer. The one of a compositor over the whole screen takes nothing.
    private const int ShapeInput = 2;
    private const int InputOnly = 2;
    private const int IsViewable = 2;

    private static readonly bool s_hasShapes = NativeLibrary.TryLoad("libXext.so.6", out _);

    /// <summary>Finds the window of the window manager, or one without it, that is on top at a place when another one is left out.</summary>
    /// <param name="display">The connection.</param>
    /// <param name="root">The screen.</param>
    /// <param name="held">The window that is left out, together with what the window manager has put around it.</param>
    /// <param name="x">The place on the screen.</param>
    /// <param name="y">The same from above.</param>
    /// <returns>The window, or 0.</returns>
    public static nuint FindBelow(nint display, nuint root, nuint held, int x, int y)
    {
        nuint found = 0, above, parent;
        nuint* children;
        uint count;
        while (XQueryTree(display, held, &above, &parent, &children, &count) != 0)
        {
            Free(children);
            if (parent == 0 || parent == root)
            {
                break;
            }

            held = parent;
        }

        if (XQueryTree(display, root, &above, &parent, &children, &count) == 0)
        {
            return 0;
        }

        for (var i = (int)count - 1; i >= 0 && found == 0; i--)
        {
            if (children[i] != held && TakesPointer(display, children[i], x, y))
            {
                found = children[i];
            }
        }

        Free(children);
        return found;
    }

    private static bool TakesPointer(nint display, nuint window, int x, int y)
    {
        Attributes a;
        if (XGetWindowAttributes(display, window, &a) == 0 || a.MapState != IsViewable || a.Class == InputOnly || x < a.X || y < a.Y || x >= a.X + a.Width + (2 * a.Border) || y >= a.Y + a.Height + (2 * a.Border))
        {
            return false;
        }

        if (!s_hasShapes)
        {
            return true;
        }

        int count, order;
        var (left, top, isInside) = (x - a.X - a.Border, y - a.Y - a.Border, false);
        var parts = XShapeGetRectangles(display, window, ShapeInput, &count, &order);
        for (var i = 0; i < count && parts is not null && !isInside; i++)
        {
            var part = parts[i];
            isInside = left >= part.X && top >= part.Y && left < part.X + part.Width && top < part.Y + part.Height;
        }

        Free(parts);
        return isInside;
    }

    private static void Free(void* data)
    {
        if (data is not null)
        {
            XFree(data);
        }
    }

    // XRectangle
    private readonly record struct Part(short X, short Y, ushort Width, ushort Height);

    // XWindowAttributes
    [StructLayout(LayoutKind.Sequential)]
    private struct Attributes
    {
        public int X, Y, Width, Height, Border, Depth;
        public nint Visual;
        public nuint Root;
        public int Class, BitGravity, WindowGravity, BackingStore;
        public nuint BackingPlanes, BackingPixel;
        public int SaveUnder;
        public nuint Colormap;
        public int MapInstalled, MapState;
        public nint AllEvents, OwnEvents, StoppedEvents;
        public int IsOverride;
        public nint Screen;
    }

    [LibraryImport("libX11.so.6")]
    private static partial int XQueryTree(nint display, nuint window, nuint* root, nuint* parent, nuint** children, uint* count);

    [LibraryImport("libX11.so.6")]
    private static partial int XGetWindowAttributes(nint display, nuint window, Attributes* result);

    [LibraryImport("libX11.so.6")]
    private static partial int XFree(void* data);

    [LibraryImport("libXext.so.6")]
    private static partial Part* XShapeGetRectangles(nint display, nuint window, int kind, int* count, int* order);
}
