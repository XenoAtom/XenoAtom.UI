// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using SDL3;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl;

/// <summary>Windows and events of SDL. It starts SDL when it is used for the first time, because only then it is on the window thread.</summary>
internal sealed partial class SdlPlatform : IWindowPlatform
{
    private readonly List<SdlWindow> _windows = [];

    // SDL keeps only a pointer to it.
    private readonly SDL.EventFilter _watch;
    private ExceptionDispatchInfo? _watchFailure;
    private uint _wakeEvent;
    private int _threadId;
    private volatile bool _isStarted;
    private int _isWoken;

    public SdlPlatform(WindowSurfaces surfaces)
    {
        Surfaces = surfaces;
        _watch = Watch;
    }

    public WindowSurfaces Surfaces { get; }

    public IPlatformWindow Create(in WindowRequest request, IWindowSink sink)
    {
        Start();
        var window = new SdlWindow(this, request, sink);
        _windows.Add(window);
        return window;
    }

    public void Remove(SdlWindow window) => _windows.Remove(window);

    public void Wait(bool mayBlock)
    {
        Start();
        var isWoken = TakeWake();
        if (mayBlock && !isWoken)
        {
            SdlException.Check(SDL.WaitEvent(out var first));
            TakeWake();
            Handle(first);
        }

        while (SDL.PollEvent(out var next))
        {
            Handle(next);
        }

        if (_watchFailure is { } failure)
        {
            _watchFailure = null;
            failure.Throw();
        }
    }

    public void Wake()
    {
        // Before the start, and while the last one is not taken, Wait does not block anyway.
        if (Interlocked.Exchange(ref _isWoken, 1) == 0 && _isStarted)
        {
            var wake = new SDL.Event { Type = _wakeEvent };
            SDL.PushEvent(ref wake);
        }
    }

    public void Dispose()
    {
        while (_windows.Count > 0)
        {
            _windows[^1].Dispose();
        }

        Surfaces.Dispose();
        if (_isStarted)
        {
            _isStarted = false;
            SDL.RemoveEventWatch(_watch, 0);
            SDL.QuitSubSystem(SDL.InitFlags.Video);
        }
    }

    private bool TakeWake() => Interlocked.Exchange(ref _isWoken, 0) != 0;

    private void Start()
    {
        if (_isStarted)
        {
            return;
        }

        SDL.SetMainReady();
        if (OperatingSystem.IsMacOS() && !IsMainThreadOfMacOS() && (SDL.GetHint(SDL.Hints.VideoDriver) is null or "" or "cocoa"))
        {
            // Otherwise macOS ends the program without a word. SDL knows its main thread only after its start.
            throw new InvalidOperationException("On macOS, windows need the main thread of the program. Call Application.Run there, and not after an await.");
        }

        // The application decides itself when it ends.
        SDL.SetHint(SDL.Hints.QuitOnLastWindowClose, "0");
        SDL.SetHint(SDL.Hints.VideoAllowScreensaver, "1");
        SdlException.Check(SDL.InitSubSystem(SDL.InitFlags.Video));
        _threadId = Environment.CurrentManagedThreadId;
        _wakeEvent = SDL.RegisterEvents(1);
        SdlException.Check(SDL.AddEventWatch(_watch, 0));
        _isStarted = true;
    }

    private void Handle(in SDL.Event e)
    {
        switch ((SDL.EventType)e.Type)
        {
            case SDL.EventType.Quit:
                // The command of the system that ends an application, such as Command+Q on a Mac.
                foreach (var window in _windows)
                {
                    window.Sink.CloseRequested();
                }

                break;
            case >= SDL.EventType.WindowFirst and <= SDL.EventType.WindowLast:
                Find(e.Window.WindowID)?.Handle(e.Window);
                break;
            case SDL.EventType.MouseMotion:
                Find(e.Motion.WindowID)?.Handle(e.Motion);
                break;
            case SDL.EventType.MouseButtonDown or SDL.EventType.MouseButtonUp:
                Find(e.Button.WindowID)?.Handle(e.Button);
                break;
            case SDL.EventType.KeyDown or SDL.EventType.KeyUp:
                Find(e.Key.WindowID)?.Handle(e.Key);
                break;
        }
    }

    private SdlWindow? Find(uint id)
    {
        foreach (var window in _windows)
        {
            if (window.Id == id)
            {
                return window;
            }
        }

        return null;
    }

    /// <summary>
    /// Windows and macOS do not come back from an event while the user drags the edge of a window. SDL calls this method inside of the drag.
    /// </summary>
    private bool Watch(nint data, ref SDL.Event e)
    {
        if (e.Type == (uint)SDL.EventType.WindowExposed && e.Window.Data1 == 1 && _watchFailure is null && Environment.CurrentManagedThreadId == _threadId)
        {
            try
            {
                Find(e.Window.WindowID)?.DrawInDrag();
            }
            catch (Exception exception)
            {
                // It must not go through the code of SDL.
                _watchFailure = ExceptionDispatchInfo.Capture(exception);
            }
        }

        return true;
    }

    private static bool IsMainThreadOfMacOS() => pthread_main_np() != 0;

    [LibraryImport("libSystem")]
    private static partial int pthread_main_np();
}
