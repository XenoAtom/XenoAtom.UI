// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Sdl;

internal static unsafe partial class SDL
{
    public struct Point
    {
        public int X;
        public int Y;
    }

    public struct Rect
    {
        public int X;
        public int Y;
        public int W;
        public int H;
    }

    public struct Surface
    {
        public uint Flags;
        public PixelFormat Format;
        public int Width;
        public int Height;
        public int Pitch;
        public nint Pixels;
        public int Refcount;
    }

    public struct DisplayMode
    {
        public uint DisplayID;
        public PixelFormat Format;
        public int W;
        public int H;
        public float PixelDensity;
        public float RefreshRate;
        public int RefreshRateNumerator;
        public int RefreshRateDenominator;
    }

    [Flags]
    public enum InitFlags : uint
    {
        Video = 0x20,
    }

    [Flags]
    public enum WindowFlags : ulong
    {
        Fullscreen = 1,
        Occluded = 4,
        Hidden = 8,
        Borderless = 0x10,
        Resizable = 0x20,
        Minimized = 0x40,
        Maximized = 0x80,
        HighPixelDensity = 0x2000,
        Metal = 0x20000000,
    }

    public enum PixelFormat : uint
    {
        XRGB8888 = 0x16161804,
        XBGR8888 = 0x16561804,
        ARGB8888 = 0x16362004,
        ABGR8888 = 0x16762004,
    }

    public enum SystemCursor
    {
        Default = 0,
        Text = 1,
        Wait = 2,
        Crosshair = 3,
        Progress = 4,
        NWSEResize = 5,
        NESWResize = 6,
        EWResize = 7,
        NSResize = 8,
        Move = 9,
        NotAllowed = 10,
        Pointer = 11,
    }

    public enum SystemTheme
    {
        Light = 1,
        Dark = 2,
    }

    public enum HitTestResult
    {
        Normal = 0,
        Draggable = 1,
        ResizeTopLeft = 2,
        ResizeTop = 3,
        ResizeTopRight = 4,
        ResizeRight = 5,
        ResizeBottomRight = 6,
        ResizeBottom = 7,
        ResizeBottomLeft = 8,
        ResizeLeft = 9,
    }

    public enum TextInputType
    {
        Text = 0,
        TextEmail = 2,
        TextPasswordHidden = 4,
        Number = 6,
    }

    public enum Capitalization
    {
        None = 0,
    }

    public static class Hints
    {
        public const string FramebufferAcceleration = "SDL_FRAMEBUFFER_ACCELERATION";
        public const string IMEImplementedUI = "SDL_IME_IMPLEMENTED_UI";
        public const string NoSignalHandlers = "SDL_NO_SIGNAL_HANDLERS";
        public const string QuitOnLastWindowClose = "SDL_QUIT_ON_LAST_WINDOW_CLOSE";
        public const string VideoAllowScreensaver = "SDL_VIDEO_ALLOW_SCREENSAVER";
        public const string VideoDriver = "SDL_VIDEO_DRIVER";
        public const string VideoX11WindowVisualID = "SDL_VIDEO_X11_WINDOW_VISUALID";
    }

    public static class Props
    {
        public const string GlobalVideoWaylandWLDisplayPointer = "SDL.video.wayland.wl_display";
        public const string TextInputAutoCorrectBoolean = "SDL.textinput.autocorrect";
        public const string TextInputCapitalizationNumber = "SDL.textinput.capitalization";
        public const string TextInputMultilineBoolean = "SDL.textinput.multiline";
        public const string TextInputTypeNumber = "SDL.textinput.type";
        public const string WindowCocoaWindowPointer = "SDL.window.cocoa.window";
        public const string WindowCreateBorderlessBoolean = "SDL.window.create.borderless";
        public const string WindowCreateConstrainPopupBoolean = "SDL.window.create.constrain_popup";
        public const string WindowCreateFocusableBoolean = "SDL.window.create.focusable";
        public const string WindowCreateHeightNumber = "SDL.window.create.height";
        public const string WindowCreateHiddenBoolean = "SDL.window.create.hidden";
        public const string WindowCreateHighPixelDensityBoolean = "SDL.window.create.high_pixel_density";
        public const string WindowCreateMenuBoolean = "SDL.window.create.menu";
        public const string WindowCreateMetalBoolean = "SDL.window.create.metal";
        public const string WindowCreateParentPointer = "SDL.window.create.parent";
        public const string WindowCreateTransparentBoolean = "SDL.window.create.transparent";
        public const string WindowCreateWidthNumber = "SDL.window.create.width";
        public const string WindowCreateXNumber = "SDL.window.create.x";
        public const string WindowCreateYNumber = "SDL.window.create.y";
        public const string WindowWaylandDisplayPointer = "SDL.window.wayland.display";
        public const string WindowWaylandSurfacePointer = "SDL.window.wayland.surface";
        public const string WindowWin32HWNDPointer = "SDL.window.win32.hwnd";
        public const string WindowWin32InstancePointer = "SDL.window.win32.instance";
        public const string WindowX11DisplayPointer = "SDL.window.x11.display";
        public const string WindowX11ScreenNumber = "SDL.window.x11.screen";
        public const string WindowX11WindowNumber = "SDL.window.x11.window";
    }
}
