// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Numerics;
using System.Runtime.InteropServices;

namespace XenoAtom.UI.Sdl;

/// <summary>
/// The background of a window on an X server. SDL gives a window none, so the server leaves in a new part what was on the screen there or black. It also drops the
/// whole picture at each new size, until it is told to keep it in the upper left corner.
/// </summary>
internal sealed unsafe partial class X11Background : WindowBackground
{
    private const nuint BackPixel = 1 << 1, BitGravity = 1 << 4;
    private const int NorthWest = 1;

    private readonly nint _display;
    private readonly nuint _window;
    private readonly nuint _red;
    private readonly nuint _green;
    private readonly nuint _blue;

    // A window that can be transparent has 8 bits more, and those are opaque.
    private readonly nuint _alpha;
    private readonly bool _isKnown;

    public X11Background(nint window)
    {
        var properties = SDL.GetWindowProperties(window);
        _display = SDL.GetPointerProperty(properties, SDL.Props.WindowX11DisplayPointer, 0);
        _window = (nuint)SDL.GetNumberProperty(properties, SDL.Props.WindowX11WindowNumber, 0);
        WindowAttributes attributes;
        if (_display != 0 && XGetWindowAttributes(_display, _window, &attributes) != 0 && attributes.Visual is not null)
        {
            (_red, _green, _blue) = (attributes.Visual->RedMask, attributes.Visual->GreenMask, attributes.Visual->BlueMask);
            _alpha = attributes.Depth == 32 ? uint.MaxValue & ~(_red | _green | _blue) : 0;
            _isKnown = _red != 0 && _green != 0 && _blue != 0;
        }
    }

    public override void SetColor(ColorRgba8 color)
    {
        if (_isKnown)
        {
            var changes = new Changes { BackgroundPixel = GetPixel(color, _red, _green, _blue) | _alpha, BitGravity = NorthWest };
            XChangeWindowAttributes(_display, _window, BackPixel | BitGravity, &changes);
        }
    }

    /// <summary>Gets a color as the pixels of a window have it.</summary>
    internal static nuint GetPixel(ColorRgba8 color, nuint red, nuint green, nuint blue)
    {
        return Convert(color.R, red) | Convert(color.G, green) | Convert(color.B, blue);

        // A display can have fewer or more than 8 bits for a color.
        static nuint Convert(byte value, nuint mask)
        {
            var shift = BitOperations.TrailingZeroCount(mask);
            var max = mask >> shift;
            return ((((nuint)value * max) + 127) / 255) << shift;
        }
    }

    // Visual
    [StructLayout(LayoutKind.Sequential)]
    private struct VisualType
    {
        public nint Data;
        public nuint Id;
        public int Class;
        public nuint RedMask;
        public nuint GreenMask;
        public nuint BlueMask;
        public int BitsPerColor;
        public int ColormapSize;
    }

    // XWindowAttributes
    [StructLayout(LayoutKind.Sequential)]
    private struct WindowAttributes
    {
        public int X;
        public int Y;
        public int Width;
        public int Height;
        public int Border;
        public int Depth;
        public VisualType* Visual;
        public nuint Root;
        public int Class;
        public int BitGravity;
        public int WindowGravity;
        public int BackingStore;
        public nuint BackingPlanes;
        public nuint BackingPixel;
        public int SavesUnder;
        public nuint Colormap;
        public int IsColormapInstalled;
        public int MapState;
        public nint AllEvents;
        public nint OwnEvents;
        public nint BlockedEvents;
        public int OverridesRedirect;
        public nint Screen;
    }

    // XSetWindowAttributes
    [StructLayout(LayoutKind.Sequential)]
    private struct Changes
    {
        public nuint BackgroundPixmap;
        public nuint BackgroundPixel;
        public nuint BorderPixmap;
        public nuint BorderPixel;
        public int BitGravity;
        public int WindowGravity;
        public int BackingStore;
        public nuint BackingPlanes;
        public nuint BackingPixel;
        public int SavesUnder;
        public nint Events;
        public nint BlockedEvents;
        public int OverridesRedirect;
        public nuint Colormap;
        public nuint Cursor;
    }

    [LibraryImport("libX11.so.6")]
    private static partial int XGetWindowAttributes(nint display, nuint window, WindowAttributes* result);

    [LibraryImport("libX11.so.6")]
    private static partial int XChangeWindowAttributes(nint display, nuint window, nuint mask, Changes* changes);
}
