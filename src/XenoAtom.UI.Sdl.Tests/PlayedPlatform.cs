// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>
/// The platform of SDL with a user who plays a script. SDL runs with its driver without a display, so everything else is as in a real program: the
/// events, the two threads and the pixels.
/// </summary>
internal sealed class PlayedPlatform : IWindowPlatform
{
    private readonly IWindowPlatform _inner;
    private readonly IEnumerator<Func<bool>> _script;
    private bool _isAtEnd;
    private bool _hasFailed;

    /// <param name="play">What the user does. After each step it returns what has to be true before the next one. The window is closed at the end.</param>
    private PlayedPlatform(Func<PlayedPlatform, IEnumerable<Func<bool>>> play)
    {
        SDL.SetHint(SDL.Hints.VideoDriver, "dummy");
        _inner = Desktop.Software;
        _script = play(this).GetEnumerator();
    }

    public int FrameCount { get; private set; }

    /// <summary>Gets or sets what runs on the window thread after each frame.</summary>
    public Action? Presented { get; set; }

    /// <summary>Gets the windows of SDL that are open.</summary>
    public nint[] Windows { get; private set; } = [];

    public nint Window => Windows[0];

    /// <summary>Runs an application until the script ends.</summary>
    public static void Run(Func<Window> create, Func<PlayedPlatform, IEnumerable<Func<bool>>> play) => Application.Run(new PlayedPlatform(play), create);

    public static void Push(SDL.Event e) => Assert.IsTrue(SDL.PushEvent(ref e));

    public void Move(float x, float y)
    {
        var e = default(SDL.Event);
        e.Motion.Type = SDL.EventType.MouseMotion;
        (e.Motion.WindowID, e.Motion.X, e.Motion.Y) = (SDL.GetWindowID(Window), x, y);
        Push(e);
    }

    public void Press(float x, float y, byte button = 1)
    {
        var e = default(SDL.Event);
        (e.Button.WindowID, e.Button.X, e.Button.Y, e.Button.Button) = (SDL.GetWindowID(Window), x, y, button);
        (e.Button.Type, e.Button.Down) = (SDL.EventType.MouseButtonDown, true);
        Push(e);
        (e.Button.Type, e.Button.Down) = (SDL.EventType.MouseButtonUp, false);
        Push(e);
    }

    public void Type(SDL.Keycode key, SDL.Keymod modifiers = SDL.Keymod.None)
    {
        var e = default(SDL.Event);
        (e.Key.WindowID, e.Key.Key, e.Key.Mod) = (SDL.GetWindowID(Window), key, modifiers);
        (e.Key.Type, e.Key.Down) = (SDL.EventType.KeyDown, true);
        Push(e);
        (e.Key.Type, e.Key.Down) = (SDL.EventType.KeyUp, false);
        Push(e);
    }

    /// <param name="text">A constant of the program, because SDL keeps only the pointer.</param>
    public unsafe void PushText(ReadOnlySpan<byte> text)
    {
        var e = default(SDL.Event);
        fixed (byte* start = text)
        {
            (e.Text.Type, e.Text.WindowID, e.Text.Text) = (SDL.EventType.TextInput, SDL.GetWindowID(Window), (nint)start);
        }

        Push(e);
    }

    public void PushWindowEvent(SDL.EventType type, int data = 0)
    {
        var e = default(SDL.Event);
        (e.Window.Type, e.Window.WindowID, e.Window.Data1) = (type, SDL.GetWindowID(Window), data);
        Push(e);
    }

    /// <summary>Gets the pixels that SDL shows: blue, green, red and something.</summary>
    public unsafe byte[] GetPixels()
    {
        ref readonly var surface = ref *(SDL.Surface*)SDL.GetWindowSurface(Window);
        Assert.AreEqual(SDL.PixelFormat.XRGB8888, surface.Format);
        Assert.AreEqual(surface.Width * 4, surface.Pitch);
        return new ReadOnlySpan<byte>((void*)surface.Pixels, surface.Pitch * surface.Height).ToArray();
    }

    public PlatformFeatures Features => _inner.Features;

    public AppIdentity? Identity => _inner.Identity;

    public IPlatformLauncher? Launcher => _inner.Launcher;

    public IPlatformClipboard? Clipboard => _inner.Clipboard;

    public void Start(IPlatformSink sink) => _inner.Start(sink);

    public IPlatformWindow Create(in WindowRequest request, IWindowSink sink)
    {
        var window = new PlayedWindow(this, _inner.Create(request with { Owner = (request.Owner as PlayedWindow)?.Inner }, sink));
        Windows = SDL.GetWindows(out _) ?? [];
        return window;
    }

    public void Wait(bool mayBlock)
    {
        // An exception ends the application, and then its own is the one to show.
        _hasFailed = true;
        Play(mayBlock);
        _inner.Wait(mayBlock);
        _hasFailed = false;
    }

    private void Play(bool mayBlock)
    {
        // The script goes on when the window is quiet, because showing a window gives events and frames of its own. The thread is not awake for the
        // script: when an event or a frame does not wake it, the test hangs, as a user would see it.
        while (!_isAtEnd && FrameCount > 0 && mayBlock && !SDL.HasEvents((uint)SDL.EventType.First, (uint)SDL.EventType.Last) && _script.Current?.Invoke() != false)
        {
            if (!_script.MoveNext())
            {
                _isAtEnd = true;
                PushWindowEvent(SDL.EventType.WindowCloseRequested);
            }
        }
    }

    public void Wake() => _inner.Wake();

    public void Dispose()
    {
        _inner.Dispose();
        SDL.ResetHint(SDL.Hints.VideoDriver);
        Assert.IsTrue(_isAtEnd || _hasFailed, "The application has ended before the script.");
    }

    private sealed class PlayedWindow(PlayedPlatform platform, IPlatformWindow inner) : IPlatformWindow
    {
        public IPlatformWindow Inner => inner;

        public WindowMetrics? Metrics => inner.Metrics;

        public bool CanPresent => inner.CanPresent;

        public void Update(in WindowRequest request) => inner.Update(request);

        public void SetState(WindowState state) => inner.SetState(state);

        public void SetSize(SizeF64 size) => inner.SetSize(size);

        public void Activate() => inner.Activate();

        public void RequestFrame() => inner.RequestFrame();

        public void SetCursor(CursorShape cursor) => inner.SetCursor(cursor);

        public void SetTextInput(in TextInputRequest? request) => inner.SetTextInput(request);

        public void SetMenu(ImmutableArray<SystemMenuItem> menus) => inner.SetMenu(menus);

        public void SetResponding(bool isResponding) => inner.SetResponding(isResponding);

        public PresentResult Present(in WindowFrame frame)
        {
            var result = inner.Present(frame);
            platform.FrameCount++;
            platform.Presented?.Invoke();
            return result;
        }

        public void Dispose()
        {
            inner.Dispose();
            platform.Windows = SDL.GetWindows(out _) ?? [];
        }
    }
}
