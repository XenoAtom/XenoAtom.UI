// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl;

/// <summary>Windows and events of SDL.</summary>
internal sealed partial class SdlPlatform : IWindowPlatform
{
    // How long the window thread sleeps at first, in milliseconds.
    private const int SecondLook = 50;

    private readonly List<SdlWindow> _windows = [];

    // SDL keeps only a pointer to it.
    private readonly SDL.EventFilter _watch;
    private ExceptionDispatchInfo? _watchFailure;
    private uint _wakeEvent;
    private int _threadId;
    private volatile bool _isStarted;
    private int _isWoken;
    private WaylandPresses? _presses;
    private TimeSpan _clockOffset = TimeSpan.MinValue;
    private TimeSpan _clockCheck;
    private IPlatformSink? _sink;

    private readonly Func<Action, NativeSettings?> _startSettings;
    private NativeSettings? _settings;
    private volatile bool _hasNewSettings;

    // SDL would catch the signals itself, and tell of them only when it looks for events the next time, which can be never.
    private readonly PosixSignalRegistration?[] _signals = new PosixSignalRegistration?[2];
    private int _isAskedToEnd;

    // What the clipboard and the links ask for. It goes through delegates, so that NativeAOT leaves it out of an app that uses neither of them.
    private readonly Lock _requestsLock = new();
    private WindowThreadRequests? _requests;
    private volatile Action? _runRequests;
    private Action? _closeRequests;
    private bool _areRequestsClosed;

    public SdlPlatform(WindowSurfaces surfaces) : this(surfaces, NativeSettings.Start)
    {
    }

    /// <summary>Creates the platform with other settings of the system, for a test.</summary>
    internal SdlPlatform(WindowSurfaces surfaces, Func<Action, NativeSettings?> startSettings)
    {
        _startSettings = startSettings;
        Surfaces = surfaces;
        _watch = Watch;
        surfaces.Lost += () =>
        {
            foreach (var window in _windows)
            {
                window.Sink.Exposed();
            }
        };
    }

    public WindowSurfaces Surfaces { get; }

    public GraphicsInfo? Graphics => Surfaces.Graphics;

    public SdlCursors Cursors { get; } = new();

    /// <summary>Gets what connects each window with the screen readers of the system, or <see langword="null"/>.</summary>
    public IScreenReaderBridge? ScreenReaders { get; private set; }

    /// <summary>Gets or sets the menu bar of macOS, or <see langword="null"/> while no window has menus for it.</summary>
    public MacMenu? Menu { get; set; }

    /// <summary>
    /// Gets or sets what hears that the user works with a window now, or that the window has gone. It is there with the <see cref="Menu"/>, which a native app without menus
    /// does not contain: a direct call would bring it in.
    /// </summary>
    public Action<IWindowSink, bool>? MenuOwnerChanged { get; set; }

    /// <summary>Gets what is remembered of the windows of earlier runs.</summary>
    public SdlPlacements Placements { get; set; } = new(null);

    public PlatformFeatures Features => PlatformFeatures.SeveralWindows | PlatformFeatures.TextInput | SDL.GetCurrentVideoDriver() switch
    {
        "cocoa" => PlatformFeatures.Popups | PlatformFeatures.Transparency | PlatformFeatures.WindowParts | PlatformFeatures.SystemButtons | PlatformFeatures.Covered
            | PlatformFeatures.SystemMenu,
        "wayland" => PlatformFeatures.Popups | PlatformFeatures.Transparency | PlatformFeatures.WindowParts | PlatformFeatures.PlainEdges | PlatformFeatures.Covered | (HearsPresses ? 0 : PlatformFeatures.SilentTitle),

        // SDL does not know there when a window is covered.
        "windows" => PlatformFeatures.Popups | PlatformFeatures.Transparency | PlatformFeatures.WindowParts,
        "x11" => PlatformFeatures.Popups | PlatformFeatures.Transparency | PlatformFeatures.WindowParts | PlatformFeatures.PlainEdges,
        _ => 0,
    };

    public bool IsWayland { get; private set; }

    public bool IsX11 { get; private set; }

    /// <summary>Gets whether something here listens to a pointer of Wayland now, for a check.</summary>
    internal bool HearsPointer => OperatingSystem.IsLinux() && _presses is { HasPointer: true };

    /// <summary>Gets whether a press on a title comes to the application with Wayland.</summary>
    private bool HearsPresses => OperatingSystem.IsLinux() && _presses is not null;

    public bool IsCocoa { get; private set; }

    public AppIdentity? Identity => _sink?.Application.AppId is { } id ? SdlFolders.GetIdentity(id) : null;

    public IPlatformLauncher Launcher => field ??= new SdlLauncher(Requests);

    public IPlatformClipboard Clipboard => field ??= new SdlClipboard(Requests);

    /// <summary>Gets what waits for the window thread. It is made for the first one who asks.</summary>
    private WindowThreadRequests Requests
    {
        get
        {
            lock (_requestsLock)
            {
                if (_requests is null)
                {
                    var requests = new WindowThreadRequests(Wake);
                    if (_areRequestsClosed)
                    {
                        requests.Close();
                    }

                    _requests = requests;
                    _closeRequests = requests.Close;
                    _runRequests = requests.Run;
                }

                return _requests;
            }
        }
    }

    /// <summary>Gets when an event happened, on the clock of the application. SDL counts nanoseconds since its own start.</summary>
    public TimeSpan GetTime(ulong timestamp)
    {
        // The thread can stop between the two clocks, which makes the difference too small. So the largest one is right, but only for a while, because
        // the clocks do not run equally fast.
        var now = Now;
        var offset = now - GetSpan(SDL.GetTicksNS());
        if (offset > _clockOffset || now >= _clockCheck)
        {
            (_clockOffset, _clockCheck) = (offset, now + TimeSpan.FromSeconds(1));
        }

        var time = GetSpan(timestamp) + _clockOffset;
        return time < now ? time : now;

        static TimeSpan GetSpan(ulong nanoseconds) => new((long)(nanoseconds / 100));
    }

    /// <summary>Gets the time on the clock of the application.</summary>
    public TimeSpan Now => ApplicationInfo.GetTime(_sink!.TimeProvider);

    public IPlatformWindow Create(in WindowRequest request, IWindowSink sink)
    {
        var window = new SdlWindow(this, request, sink);
        _windows.Add(window);
        return window;
    }

    public void Remove(SdlWindow window) => _windows.Remove(window);

    /// <summary>Tells the window with a surface of Wayland that the left button goes down or up there.</summary>
    /// <param name="surface">The surface.</param>
    /// <param name="time">When, on the clock of SDL.</param>
    /// <param name="seat">Which pointer it is.</param>
    /// <param name="isDown">Whether it goes down.</param>
    public void TellPress(nint surface, ulong time, int seat, bool isDown)
    {
        foreach (var window in _windows)
        {
            if (window.TellPress(surface, time, seat, isDown))
            {
                return;
            }
        }
    }

    /// <summary>Places all popups over a window again. A popup in another one comes after it.</summary>
    public void PlacePopups(SdlWindow owner)
    {
        foreach (var window in _windows)
        {
            if (window.IsPopup && ReferenceEquals(window.Root, owner))
            {
                window.PlaceAgain();
            }
        }
    }

    public void Wait(bool mayBlock)
    {
        var isWoken = TakeWake();
        if (mayBlock && !isWoken && !(_windows.Count > 0 && Volatile.Read(ref _isAskedToEnd) != 0))
        {
            WaitForEvent();
        }

        while (SDL.PollEvent(out var next))
        {
            Handle(next);
        }

        // Before the first window there is nothing to close yet.
        if (_windows.Count > 0 && Interlocked.Exchange(ref _isAskedToEnd, 0) != 0)
        {
            CloseWindows();
        }

        if (_hasNewSettings)
        {
            TellSettings();
        }

        _runRequests?.Invoke();
        foreach (var window in _windows)
        {
            window.TellFrameDue();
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

        lock (_requestsLock)
        {
            _areRequestsClosed = true;
            _closeRequests?.Invoke();
        }

        foreach (var signal in _signals)
        {
            signal?.Dispose();
        }

        _settings?.Dispose();
        Surfaces.Dispose();
        if (_isStarted)
        {
            _isStarted = false;
            SDL.RemoveEventWatch(_watch, 0);
            if (OperatingSystem.IsLinux())
            {
                // SDL closes the connection below.
                _presses?.Dispose();
            }

            Cursors.Dispose();
            SDL.QuitSubSystem(SDL.InitFlags.Video);
        }
    }

    /// <summary>Waits for an event, or until it is time for a frame of a window.</summary>
    private void WaitForEvent()
    {
        TimeSpan? due = null;
        foreach (var window in _windows)
        {
            due = window.FrameDueAt is { } next && !(due < next) ? next : due;
        }

        if (due is not { } time)
        {
            // SDL sleeps through an event that another thread pushes after its last look at the queue, and before it notes which window to wake. The application
            // answers soon after an event, so a second look finds such an answer. Without it, the window would not show it until the user moves the pointer.
            if (!SDL.WaitEventTimeout(out var e, SecondLook))
            {
                SdlException.Check(SDL.WaitEvent(out e));
            }

            TakeWake();
            Handle(e);
        }
        else if (time - Now is var rest && rest > TimeSpan.Zero && SDL.WaitEventTimeout(out var e, (int)Math.Min(Math.Ceiling(rest.TotalMilliseconds), 1000)))
        {
            TakeWake();
            Handle(e);
        }
    }

    private bool TakeWake() => Interlocked.Exchange(ref _isWoken, 0) != 0;

    public void UseScreenReaders(IScreenReaderBridge bridge)
    {
        ArgumentNullException.ThrowIfNull(bridge);
        ScreenReaders = bridge;
    }

    public void Start(IPlatformSink sink)
    {
        _sink = sink;
        Placements = new SdlPlacements(Identity?.SettingsFolder);
        SDL.SetMainReady();
        if (OperatingSystem.IsMacOS() && !IsMainThreadOfMacOS() && (SDL.GetHint(SDL.Hints.VideoDriver) is null or "" or "cocoa"))
        {
            // Otherwise macOS ends the program without a word. SDL knows its main thread only after its start.
            throw new InvalidOperationException("On macOS, windows need the main thread of the program. Call Application.Run there, and not after an await.");
        }

        // The application decides itself when it ends.
        SDL.SetHint(SDL.Hints.QuitOnLastWindowClose, "0");
        SDL.SetHint(SDL.Hints.VideoAllowScreensaver, "1");
        SDL.SetHint(SDL.Hints.NoSignalHandlers, "1");

        // The application draws a text in work itself. Otherwise Windows shows it a second time.
        SDL.SetHint(SDL.Hints.IMEImplementedUI, "composition");
        var info = sink.Application;
        if (info is not { AppId: null, Name: null, Version: null })
        {
            // SDL takes null for what is not known. Its binding does not say so.
            SdlException.Check(SDL.SetAppMetadata(info.Name!, info.Version!, info.AppId!));
        }

        _settings = _startSettings(() =>
        {
            _hasNewSettings = true;
            Wake();
        });

        // The driver of the GPU starts on another thread, and before SDL: on macOS it takes 0.2 seconds longer when the application object is there.
        Surfaces.Start(Identity?.CacheFolder);
        SdlException.Check(SDL.InitSubSystem(SDL.InitFlags.Video));
        _threadId = Environment.CurrentManagedThreadId;
        _wakeEvent = SDL.RegisterEvents(1);
        SdlException.Check(SDL.AddEventWatch(_watch, 0));
        _isStarted = true;
        _signals[0] = PosixSignalRegistration.Create(PosixSignal.SIGTERM, HandleSignal);
        _signals[1] = PosixSignalRegistration.Create(PosixSignal.SIGINT, HandleSignal);
        var driver = SDL.GetCurrentVideoDriver();
        (IsWayland, IsX11, IsCocoa) = (driver == "wayland", driver == "x11", driver == "cocoa");
        if (OperatingSystem.IsLinux() && IsX11)
        {
            X11Errors.IgnoreEventsToDeadWindows();
        }

        if (OperatingSystem.IsLinux() && IsWayland)
        {
            _presses = WaylandPresses.TryStart(this);
        }

        TellSettings();
    }

    private void TellSettings()
    {
        _hasNewSettings = false;
        var settings = _settings?.Read() ?? default;
        _sink!.SettingsChanged(settings with
        {
            IsDark = SDL.GetSystemTheme() switch
            {
                SDL.SystemTheme.Dark => true,
                SDL.SystemTheme.Light => false,
                _ => null,
            },

            // On X11 the scale of the display, which SDL reads, already has the size of texts in it.
            TextScale = IsX11 ? null : settings.TextScale,
        });
    }

    private void Handle(in SDL.Event e)
    {
        switch ((SDL.EventType)e.Type)
        {
            case SDL.EventType.Quit:
                // The command of the system that ends an application, such as Command+Q on a Mac.
                CloseWindows();
                break;
            case SDL.EventType.Terminating:
                _sink!.Stopping();
                break;
            case SDL.EventType.DisplayCurrentModeChanged:
                foreach (var window in _windows)
                {
                    window.UpdateInterval();
                }

                break;
            case SDL.EventType.SystemThemeChanged:
                TellSettings();
                break;
            case >= SDL.EventType.WindowFirst and <= SDL.EventType.WindowLast:
                Find(e.Window.WindowID)?.Handle(e.Window);
                break;
            default:
                if (SdlInput.GetWindowId(e) is var id and not 0)
                {
                    // Keys and text belong to the owner of a popup, also where the system gives them to the popup.
                    var window = Find(id);
                    (SdlInput.IsKeyboard(e) ? window?.Root : window)?.Input.Handle(e);
                }

                break;
        }
    }

    private void CloseWindows()
    {
        foreach (var window in _windows)
        {
            window.Sink.CloseRequested(CloseReason.System);
        }
    }

    /// <summary>Gets or sets whether the thread of the app answers. The thread of the windows says so, and signals come on others.</summary>
    public bool IsResponding
    {
        get => Volatile.Read(ref field);
        set => Volatile.Write(ref field, value);
    } = true;

    /// <summary>
    /// Somebody wants the program to end: a script, a service manager, or Ctrl+C in a terminal. The windows close as with a command of the system, so they can
    /// ask whether to save. When the thread of the app hangs, nobody would answer, and the system ends the program at once. It also does with a second signal before
    /// the thread of the windows has taken the first one, because then that one hangs.
    /// </summary>
    /// <remarks>It comes on a thread of its own.</remarks>
    internal void HandleSignal(PosixSignalContext context)
    {
        if (IsResponding && Interlocked.Exchange(ref _isAskedToEnd, 1) == 0)
        {
            context.Cancel = true;
            Wake();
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
