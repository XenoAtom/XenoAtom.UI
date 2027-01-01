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
    private readonly List<PlayedWindow> _played = [];
    private bool _hasFailed;

    /// <param name="play">What the user does. After each step it returns what has to be true before the next one. The window is closed at the end.</param>
    private PlayedPlatform(Func<PlayedPlatform, IEnumerable<Func<bool>>> play)
    {
        SDL_SetHint(SDL_HINT_VIDEO_DRIVER, "dummy");
        _inner = Desktop.Software;
        _script = play(this).GetEnumerator();
    }

    public int FrameCount { get; private set; }

    /// <summary>Gets or sets what runs on the window thread after each frame.</summary>
    public Action? Presented { get; set; }

    /// <summary>Gets the platform of SDL.</summary>
    public SdlPlatform Platform => (SdlPlatform)_inner;

    /// <summary>Gets the windows of SDL that are open.</summary>
    public SDL_Window[] Windows { get; private set; } = [];

    public SDL_Window Window => Windows[0];

    /// <summary>Runs an application until the script ends.</summary>
    public static void Run(Func<Window> create, Func<PlayedPlatform, IEnumerable<Func<bool>>> play) => Application.Run(new PlayedPlatform(play), create);

    public static void Push(SDL_Event e) => Assert.IsTrue(SDL_PushEvent(ref e));

    public void Move(float x, float y)
    {
        var e = default(SDL_Event);
        e.motion.type = SDL_EventType.SDL_EVENT_MOUSE_MOTION;
        (e.motion.windowID, e.motion.x, e.motion.y) = (SDL_GetWindowID(Window), x, y);
        Push(e);
    }

    public void Press(float x, float y, byte button = 1)
    {
        var e = default(SDL_Event);
        (e.button.windowID, e.button.x, e.button.y, e.button.button) = (SDL_GetWindowID(Window), x, y, button);
        (e.button.type, e.button.down) = (SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, true);
        Push(e);
        (e.button.type, e.button.down) = (SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP, false);
        Push(e);
    }

    public void Type(SDL_Keycode key, SDL_Keymod modifiers = SDL_Keymod.SDL_KMOD_NONE)
    {
        var e = default(SDL_Event);
        (e.key.windowID, e.key.key, e.key.mod) = (SDL_GetWindowID(Window), key, modifiers);
        (e.key.type, e.key.down) = (SDL_EventType.SDL_EVENT_KEY_DOWN, true);
        Push(e);
        (e.key.type, e.key.down) = (SDL_EventType.SDL_EVENT_KEY_UP, false);
        Push(e);
    }

    /// <param name="text">A constant of the program, because SDL keeps only the pointer.</param>
    public unsafe void PushText(ReadOnlySpan<byte> text)
    {
        var e = default(SDL_Event);
        fixed (byte* start = text)
        {
            (e.text.type, e.text.windowID) = (SDL_EventType.SDL_EVENT_TEXT_INPUT, SDL_GetWindowID(Window));
            e.text.text = start;
        }

        Push(e);
    }

    public void PushWindowEvent(SDL_EventType type, int data = 0)
    {
        var e = default(SDL_Event);
        (e.window.type, e.window.windowID, e.window.data1) = (type, SDL_GetWindowID(Window), data);
        Push(e);
    }

    /// <summary>Gets the pixels that SDL shows: blue, green, red and something.</summary>
    public unsafe byte[] GetPixels()
    {
        ref readonly var surface = ref *(SDL_Surface*)SDL_GetWindowSurface(Window);
        Assert.AreEqual(SDL_PixelFormat.SDL_PIXELFORMAT_XRGB8888, surface.format);
        Assert.AreEqual(surface.w * 4, surface.pitch);
        return new ReadOnlySpan<byte>((void*)surface.pixels, surface.pitch * surface.h).ToArray();
    }

    public PlatformFeatures Features => _inner.Features;

    public AppIdentity? Identity => _inner.Identity;

    public IPlatformLauncher? Launcher => _inner.Launcher;

    public IPlatformTrash? Trash => _inner.Trash;

    public IPlatformClipboard? Clipboard => _inner.Clipboard;

    public IPlatformDialogs? Dialogs => _inner.Dialogs;

    public void Start(IPlatformSink sink) => _inner.Start(sink);

    public IPlatformWindow Create(in WindowRequest request, IWindowSink sink)
    {
        // An exception ends the application, and then its own is the one to show.
        var hadFailed = _hasFailed;
        _hasFailed = true;
        var window = new PlayedWindow(this, _inner.Create(request with { Owner = (request.Owner as PlayedWindow)?.Inner }, sink));
        _played.Add(window);
        Windows = SDL_GetWindows()!;
        _hasFailed = hadFailed;
        return window;
    }

    public void Wait(bool mayBlock)
    {
        // An exception ends the application, and then its own is the one to show.
        var hadFailed = _hasFailed;
        _hasFailed = true;
        Play(mayBlock);
        _inner.Wait(mayBlock);
        _hasFailed = hadFailed;
    }

    private void Play(bool mayBlock)
    {
        // The script goes on when the window is quiet, because showing a window gives events and frames of its own. The thread is not awake for the
        // script: when an event or a frame does not wake it, the test hangs, as a user would see it.
        while (!_isAtEnd && FrameCount > 0 && mayBlock && !SDL_HasEvents(SDL_EventType.SDL_EVENT_FIRST, SDL_EventType.SDL_EVENT_LAST) && _script.Current?.Invoke() != false)
        {
            if (!_script.MoveNext())
            {
                _isAtEnd = true;

                // A window can have gone later than its application has closed it.
                Windows = SDL_GetWindows()!;
                PushWindowEvent(SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED);
            }
        }
    }

    public void Wake() => _inner.Wake();

    public void Dispose()
    {
        _inner.Dispose();
        SDL_ResetHint(SDL_HINT_VIDEO_DRIVER);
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

        public IPlatformWindow? FindWindow(PointF64 position, out PointF64 place)
        {
            // The application knows only the windows of this platform.
            var found = inner.FindWindow(position, out place);
            return platform._played.Find(window => ReferenceEquals(window.Inner, found));
        }

        public bool DragOut(DropContent content) => inner.DragOut(content);

        public void Activate() => inner.Activate();

        public void RequestFrame() => inner.RequestFrame();

        public void SetCursor(CursorShape cursor) => inner.SetCursor(cursor);

        public void SetTextInput(in TextInputRequest? request) => inner.SetTextInput(request);

        public void SetMenu(ImmutableArray<SystemMenuItem> menus) => inner.SetMenu(menus);

        public void SetProgress(WindowProgress progress) => inner.SetProgress(progress);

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
            platform._played.Remove(this);
            platform.Windows = SDL_GetWindows()!;
        }
    }
}
