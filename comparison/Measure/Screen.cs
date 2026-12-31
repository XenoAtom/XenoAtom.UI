// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Measure;

/// <summary>The screen as a person sees it: its pixels, and the moment at which some of them change.</summary>
internal sealed unsafe class Screen : IDisposable
{
    private readonly nint _display;
    private readonly nint _root;
    private readonly int _damageEvent;
    private nint _window;

    public Screen()
    {
        _display = X.XOpenDisplay(0);
        if (_display == 0)
        {
            throw new InvalidOperationException("There is no X server.");
        }

        X.XSetErrorHandler(&IgnoreError); // A window can be gone when it is asked for its name.
        _root = X.XDefaultRootWindow(_display);
        X.XDamageQueryExtension(_display, out var first, out _);
        _damageEvent = first;
        X.XDamageCreate(_display, _root, X.DamageRaw);
        X.XSync(_display, 0);
    }

    public void Dispose() => X.XCloseDisplay(_display);

    [UnmanagedCallersOnly]
    private static int IgnoreError(nint display, nint error) => 0;

    public int Left { get; private set; }

    public int Top { get; private set; }

    public int Width { get; private set; }

    public int Height { get; private set; }

    /// <summary>Waits until something on the screen changes. Returns the moment, or 0 when nothing has changed until then.</summary>
    public long WaitForChange(long until)
    {
        var e = stackalloc byte[192];
        while (true)
        {
            long changed = 0;
            while (X.XPending(_display) > 0)
            {
                X.XNextEvent(_display, e);
                if ((*(int*)e & 0x7F) == _damageEvent)
                {
                    changed = Stopwatch.GetTimestamp();
                }
            }

            if (changed != 0)
            {
                return changed;
            }

            var left = (until - Stopwatch.GetTimestamp()) * 1000.0 / Stopwatch.Frequency;
            if (left <= 0)
            {
                return 0;
            }

            var fd = new X.PollFd { Fd = X.XConnectionNumber(_display), Events = 1 };
            X.poll(&fd, 1, (int)Math.Ceiling(left));
        }
    }

    /// <summary>Finds the window of the app. Its place is the one of its content, without the frame of the window manager.</summary>
    public bool FindWindow()
    {
        _window = Find(_root, 0);
        return _window != 0 && ReadPlace();
    }

    private bool ReadPlace()
    {
        if (X.XGetWindowAttributes(_display, _window, out var attributes) == 0 || attributes.MapState != 2)
        {
            return false;
        }

        X.XTranslateCoordinates(_display, _window, _root, 0, 0, out var x, out var y, out _);
        (Left, Top, Width, Height) = (x, y, attributes.Width, attributes.Height);
        return true;
    }

    private nint Find(nint parent, int depth)
    {
        if (X.XQueryTree(_display, parent, out _, out _, out var children, out var count) == 0 || children == 0)
        {
            return 0;
        }

        var found = (nint)0;
        for (var i = (int)count - 1; i >= 0 && found == 0; i--)
        {
            var child = ((nint*)children)[i];
            if (X.XFetchName(_display, child, out var name) != 0 && name != 0)
            {
                var isApp = Marshal.PtrToStringUTF8(name) == "Compare";
                X.XFree(name);
                if (isApp && X.XGetWindowAttributes(_display, child, out var attributes) != 0 && attributes.Width > 100)
                {
                    found = child;
                    break;
                }
            }

            if (depth < 2)
            {
                found = Find(child, depth + 1);
            }
        }

        X.XFree(children);
        return found;
    }

    public void Resize(int width, int height)
    {
        X.XResizeWindow(_display, _window, (uint)width, (uint)height);
        X.XFlush(_display);
    }

    public void MoveTo(int x, int y, int width, int height)
    {
        X.XMoveResizeWindow(_display, _window, x, y, (uint)width, (uint)height);
        X.XSync(_display, 0);
        Thread.Sleep(500);
        ReadPlace();
    }

    /// <summary>Reads a part of the window, in pixels from its upper left corner.</summary>
    public uint[] Read(int x, int y, int width, int height)
    {
        var pixels = new uint[width * height];
        var image = X.XGetImage(_display, _root, Left + x, Top + y, (uint)width, (uint)height, nuint.MaxValue, 2);
        if (image is null)
        {
            return pixels;
        }

        for (var row = 0; row < height; row++)
        {
            new ReadOnlySpan<uint>(image->Data + (row * image->BytesPerLine), width).CopyTo(pixels.AsSpan(row * width));
        }

        foreach (ref var pixel in pixels.AsSpan())
        {
            pixel &= 0xFFFFFF;
        }

        X.XDestroyImage(image);
        return pixels;
    }

    public void Move(int x, int y)
    {
        X.XTestFakeMotionEvent(_display, 0, Left + x, Top + y, 0);
        X.XFlush(_display);
    }

    public void MoveOut()
    {
        X.XTestFakeMotionEvent(_display, 0, 1, 1, 0);
        X.XFlush(_display);
    }

    public void Click(int x, int y)
    {
        Move(x, y);
        Thread.Sleep(50);
        X.XTestFakeButtonEvent(_display, 1, 1, 0);
        X.XTestFakeButtonEvent(_display, 1, 0, 50);
        X.XFlush(_display);
        Thread.Sleep(150);
    }

    /// <summary>One step of the wheel, down or up. Returns the moment in which it was sent.</summary>
    public long Wheel(bool isDown)
    {
        var button = isDown ? 5u : 4u;
        X.XTestFakeButtonEvent(_display, button, 1, 0);
        X.XTestFakeButtonEvent(_display, button, 0, 0);
        return Send();
    }

    public long Key(nuint keysym)
    {
        var key = X.XKeysymToKeycode(_display, keysym);
        X.XTestFakeKeyEvent(_display, key, 1, 0);
        X.XTestFakeKeyEvent(_display, key, 0, 0);
        return Send();
    }

    private long Send()
    {
        var sent = Stopwatch.GetTimestamp();
        X.XFlush(_display);
        return sent;
    }
}
