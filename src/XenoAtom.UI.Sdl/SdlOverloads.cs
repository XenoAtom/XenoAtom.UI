// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace XenoAtom.UI.Sdl;

/// <summary>Functions of SDL without pointers. They go away when XenoAtom.Interop.sdl3 has them.</summary>
internal static unsafe class SdlOverloads
{
    public static bool SDL_PollEvent(out SDL_Event e)
    {
        Unsafe.SkipInit(out e);
        fixed (SDL_Event* p = &e) return sdl3.SDL_PollEvent(p);
    }

    public static bool SDL_WaitEvent(out SDL_Event e)
    {
        Unsafe.SkipInit(out e);
        fixed (SDL_Event* p = &e) return sdl3.SDL_WaitEvent(p);
    }

    public static bool SDL_WaitEventTimeout(out SDL_Event e, int timeout)
    {
        Unsafe.SkipInit(out e);
        fixed (SDL_Event* p = &e) return sdl3.SDL_WaitEventTimeout(p, timeout);
    }

    public static bool SDL_PushEvent(ref SDL_Event e)
    {
        fixed (SDL_Event* p = &e) return sdl3.SDL_PushEvent(p);
    }

    public static bool SDL_GetWindowSize(SDL_Window window, out int w, out int h)
    {
        fixed (int* pw = &w, ph = &h) return sdl3.SDL_GetWindowSize(window, pw, ph);
    }

    public static bool SDL_GetWindowSizeInPixels(SDL_Window window, out int w, out int h)
    {
        fixed (int* pw = &w, ph = &h) return sdl3.SDL_GetWindowSizeInPixels(window, pw, ph);
    }

    public static bool SDL_GetWindowMinimumSize(SDL_Window window, out int w, out int h)
    {
        fixed (int* pw = &w, ph = &h) return sdl3.SDL_GetWindowMinimumSize(window, pw, ph);
    }

    public static bool SDL_GetWindowMaximumSize(SDL_Window window, out int w, out int h)
    {
        fixed (int* pw = &w, ph = &h) return sdl3.SDL_GetWindowMaximumSize(window, pw, ph);
    }

    public static bool SDL_GetWindowPosition(SDL_Window window, out int x, out int y)
    {
        fixed (int* px = &x, py = &y) return sdl3.SDL_GetWindowPosition(window, px, py);
    }

    public static bool SDL_GetWindowBordersSize(SDL_Window window, out int top, out int left, out int bottom, out int right)
    {
        fixed (int* pt = &top, pl = &left, pb = &bottom, pr = &right) return sdl3.SDL_GetWindowBordersSize(window, pt, pl, pb, pr);
    }

    public static bool SDL_GetDisplayUsableBounds(SDL_DisplayID display, out SDL_Rect rect)
    {
        fixed (SDL_Rect* p = &rect) return sdl3.SDL_GetDisplayUsableBounds(display, p);
    }

    public static SDL_DisplayID SDL_GetDisplayForPoint(in SDL_Point point)
    {
        fixed (SDL_Point* p = &point) return sdl3.SDL_GetDisplayForPoint(p);
    }

    public static bool SDL_SetTextInputArea(SDL_Window window, in SDL_Rect rect, int cursor)
    {
        fixed (SDL_Rect* p = &rect) return sdl3.SDL_SetTextInputArea(window, p, cursor);
    }

    public static bool SDL_GetTextInputArea(SDL_Window window, out SDL_Rect rect, out int cursor)
    {
        fixed (SDL_Rect* p = &rect)
        fixed (int* c = &cursor) return sdl3.SDL_GetTextInputArea(window, p, c);
    }

    public static bool SDL_WaitProcess(SDL_Process process, bool block, out int exitcode)
    {
        fixed (int* p = &exitcode) return sdl3.SDL_WaitProcess(process, block, p);
    }

    public static SDL_DisplayID[] SDL_GetDisplays()
    {
        int count;
        var list = sdl3.SDL_GetDisplays(&count);
        var copy = new ReadOnlySpan<SDL_DisplayID>(list, list is null ? 0 : count).ToArray();
        SDL_free(list);
        return copy;
    }

    public static SDL_Window[] SDL_GetWindows()
    {
        int count;
        var list = sdl3.SDL_GetWindows(&count);
        var copy = new ReadOnlySpan<SDL_Window>(list, list is null ? 0 : count).ToArray();
        SDL_free(list);
        return copy;
    }
}
