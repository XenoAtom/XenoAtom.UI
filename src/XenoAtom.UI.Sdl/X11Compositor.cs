// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using SDL3;

namespace XenoAtom.UI.Sdl;

/// <summary>Finds out whether an X server has a compositor. Without one, what is transparent in a window is black.</summary>
internal static partial class X11Compositor
{
    public static bool IsThere(nint window)
    {
        var properties = SDL.GetWindowProperties(window);
        var display = SDL.GetPointerProperty(properties, SDL.Props.WindowX11DisplayPointer, 0);
        if (display == 0)
        {
            return false;
        }

        // The compositor of a screen owns this selection.
        var screen = SDL.GetNumberProperty(properties, SDL.Props.WindowX11ScreenNumber, 0);
        var name = XInternAtom(display, $"_NET_WM_CM_S{screen}", 0);
        return XGetSelectionOwner(display, name) != 0;
    }

    [LibraryImport("libX11.so.6", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nuint XInternAtom(nint display, string name, int onlyIfExists);

    [LibraryImport("libX11.so.6")]
    private static partial nuint XGetSelectionOwner(nint display, nuint selection);
}
