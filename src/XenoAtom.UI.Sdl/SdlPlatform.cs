// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl;

/// <summary>Windows and events of SDL.</summary>
internal sealed partial class SdlPlatform : IWindowPlatform
{
    // How long the window thread sleeps at first with X11, in milliseconds.
    private const int SecondLook = 50;

    private readonly List<SdlWindow> _windows = [];

    // What SDL gives back with an event.
    private GCHandle<SdlPlatform> _self;
    private ExceptionDispatchInfo? _nativeFailure;
    private uint _wakeEvent;
    private int _threadId;
    private volatile bool _isStarted;
    private int _isWoken;
    private SdlDrops? _drops;

    // Files that macOS opens with the application.
    private SdlOpening? _opening;

    // Two functions of SingleProcess and what it leaves, so that an application without it does not contain it.
    private Func<ApplicationInfo, bool>? _giveStart;
    private Func<ActivationRequest>? _getStart;
    private IDisposable? _singleProcess;
    private bool _knowsPlaces;
    private WaylandPresses? _presses;
    private MacLoop? _macLoop;

    // What a drag of the system has to do at the end of this turn.
    private Action? _afterDrops;

    // The windows that have closed during a drag of the system with a loop of its own, or null without one. The system can still call their targets until its end.
    private List<Action>? _closedInDrag;

    // Whether SDL or the system looks for events now. Then nothing here is in the middle of its work.
    private bool _isPumping;
    private EarlyKeys _earlyKeys;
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

    // The GPU has told that the pixels of a frame are missing.
    private volatile bool _hasFailedFrame;

    public SdlPlatform(WindowSurfaces surfaces) : this(surfaces, NativeSettings.Start)
    {
    }

    /// <summary>Creates the platform with other settings of the system, for a test.</summary>
    internal SdlPlatform(WindowSurfaces surfaces, Func<Action, NativeSettings?> startSettings)
    {
        _startSettings = startSettings;
        Surfaces = surfaces;
        surfaces.Lost += AskForFrames;
        surfaces.FrameFailed += () =>
        {
            _hasFailedFrame = true;
            Wake();
        };
    }

    public WindowSurfaces Surfaces { get; }

    public GraphicsInfo? Graphics => Surfaces.Graphics;

    public SdlCursors Cursors { get; } = new();

    /// <summary>Gets what connects each window with the screen readers of the system, or <see langword="null"/>.</summary>
    public IScreenReaderBridge? ScreenReaders { get; private set; }

    /// <summary>Gets or sets the menu bar of macOS, or <see langword="null"/> while no window has menus for it.</summary>
    public IAppMenus? Menus { get; set; }

    /// <summary>
    /// Gets whether a menu of macOS is open, or has closed and its item may still have to run. A change of the menus would close it, or take the item away.
    /// </summary>
    public bool IsMenuOpen => OperatingSystem.IsMacOS() && _macLoop is { HasRun: true };

    /// <summary>Gets what is remembered of the windows of earlier runs.</summary>
    public SdlPlacements Placements { get; set; } = new(null);

    public PlatformFeatures Features => PlatformFeatures.SeveralWindows | PlatformFeatures.TextInput | PlatformFeatures.DragAndDrop | SDL_GetCurrentVideoDriver() switch
    {
        "cocoa" => PlatformFeatures.HeldWindows | PlatformFeatures.Popups | PlatformFeatures.Transparency | PlatformFeatures.WindowParts | PlatformFeatures.SystemButtons | PlatformFeatures.Covered
            | PlatformFeatures.SystemMenu | PlatformFeatures.DragOut,
        "wayland" => PlatformFeatures.Popups | PlatformFeatures.Transparency | PlatformFeatures.WindowParts | PlatformFeatures.PlainEdges | PlatformFeatures.Covered | (HearsPresses ? 0 : PlatformFeatures.SilentTitle),

        // SDL does not know there when a window is covered.
        "windows" => PlatformFeatures.HeldWindows | PlatformFeatures.Popups | PlatformFeatures.Transparency | PlatformFeatures.WindowParts | PlatformFeatures.DragOut,
        "x11" => (CanFade ? PlatformFeatures.HeldWindows : 0) | PlatformFeatures.Popups | PlatformFeatures.Transparency | PlatformFeatures.WindowParts | PlatformFeatures.PlainEdges,
        _ => 0,
    };

    /// <summary>Gets whether a window can be there and not be seen.</summary>
    private static bool CanFade => X11Transparency.HasCompositor();

    /// <summary>Gets whether the window system says where the windows are, and lets the application move them.</summary>
    public bool KnowsPlaces => _knowsPlaces;

    public bool IsWayland { get; private set; }

    public bool IsX11 { get; private set; }

    /// <summary>Gets whether something here listens to a pointer of Wayland now, for a check.</summary>
    internal bool HearsPointer => OperatingSystem.IsLinux() && _presses is { HasPointer: true };

    /// <summary>Gets whether a press on a title comes to the application with Wayland.</summary>
    private bool HearsPresses => OperatingSystem.IsLinux() && _presses is not null;

    public bool IsCocoa { get; private set; }

    /// <summary>Gets or sets whether the system can keep the window thread in an event while the user drags an edge, so that a frame is drawn there.</summary>
    internal bool DrawsInEvents { get; set; }

    public AppIdentity? Identity => _sink?.Application.AppId is { } id ? SdlFolders.GetIdentity(id) : null;

    public IPlatformLauncher Launcher => field ??= new SdlLauncher(Requests);

    public IPlatformClipboard Clipboard => field ??= new SdlClipboard(Requests);

    public IPlatformDialogs Dialogs => field ??= new SdlDialogs(Requests, Wake);

    public IPlatformTrash? Trash => field ??= SystemTrash.Create();

    // Windows has no call for it.
    public IPlatformColorSampler? ColorSampler => field ??= OperatingSystem.IsMacOS() ? new MacColorSampler(Requests) : OperatingSystem.IsLinux() ? PortalColorSampler.Create(Requests.Closing) : null;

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
        var offset = now - GetSpan(SDL_GetTicksNS());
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
        using var pool = new MacPool();
        var window = new SdlWindow(this, request, sink);
        _windows.Add(window);
        return window;
    }

    public void Remove(SdlWindow window)
    {
        _windows.Remove(window);
        _drops?.Forget(window);
    }

    /// <summary>Offers the windows for what the user drags from another application, as soon as one of them wants it.</summary>
    public void OfferDrops(in WindowRequest request)
    {
        if (request.TakesDrops && _drops is null)
        {
            _drops = new SdlDrops(this);
            if (!IsCocoa)
            {
                SdlDrops.SetEnabled(true);
            }
        }
    }

    /// <summary>Finds the window of the application that is on top at a place in a window.</summary>
    /// <param name="from">The window.</param>
    /// <param name="position">The place, in its units.</param>
    /// <param name="place">The place in the window that was found, in the units of that one.</param>
    public SdlWindow? FindWindow(SdlWindow from, PointF64 position, out PointF64 place)
    {
        place = position;
        if (!_knowsPlaces)
        {
            // Nobody tells an application of Wayland where its windows are.
            return RectF64.FromSize(0, 0, from.Size.Width, from.Size.Height).Contains(position) ? from : null;
        }

        var units = from.UnitsPerPoint;
        var (x, y) = (position.X / units, position.Y / units);
        var held = FindHeld();
        if (held is not null)
        {
            // The window of the event can have moved since then. So only the pointer itself says where it is.
            SDL_GetGlobalMouseState(out var mouseX, out var mouseY);
            var (ownLeft, ownTop) = from.GetOrigin();
            (x, y) = (mouseX - ownLeft, mouseY - ownTop);
            place = new PointF64(x * units, y * units);
        }

        var found = WindowsOnTop.Find(_windows, from.NativeWindow, x, y, held);
        if (found is not null && !ReferenceEquals(found, from))
        {
            var (left, top) = from.GetOrigin();
            var (foundLeft, foundTop) = found.GetOrigin();
            var foundUnits = found.UnitsPerPoint;
            place = new PointF64((left + x - foundLeft) * foundUnits, (top + y - foundTop) * foundUnits);
        }

        return found;
    }

    /// <summary>Finds the window that goes with the pointer, if there is one. It is never the one that is below the pointer.</summary>
    private SdlWindow? FindHeld()
    {
        foreach (var window in _windows)
        {
            if (window.IsHeld)
            {
                return window;
            }
        }

        return null;
    }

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

        while (Poll(out var next))
        {
            Handle(next);
        }

        _opening?.Tell(_sink!);
        if (OperatingSystem.IsMacOS() && _macLoop is { HasRun: true } loop)
        {
            loop.HasRun = false;
            Menus?.OnClosed();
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

        TellFrames();
        if (_afterDrops is { } afterDrops)
        {
            _afterDrops = null;
            HandleDrops();
            afterDrops();
        }

        if (_nativeFailure is { } failure)
        {
            _nativeFailure = null;
            failure.Throw();
        }
    }

    /// <summary>Answers the clipboard and the links, and tells the windows for which it is time for a frame.</summary>
    private void TellFrames()
    {
        _runRequests?.Invoke();
        if (_hasFailedFrame)
        {
            _hasFailedFrame = false;
            AskForFrames();
        }

        foreach (var window in _windows)
        {
            window.TellFrameDue();
        }
    }

    private void AskForFrames()
    {
        foreach (var window in _windows)
        {
            window.Sink.Exposed();
        }
    }

    public void Wake()
    {
        // Before the start, and while the last one is not taken, Wait does not block anyway.
        if (Interlocked.Exchange(ref _isWoken, 1) != 0 || !_isStarted)
        {
            return;
        }

        if (OperatingSystem.IsMacOS() && _macLoop is { IsRunning: true } loop)
        {
            loop.Wake();
        }
        else
        {
            PushWake();
        }
    }

    private void PushWake()
    {
        // Not with PushEvent: it calls the watches, and SDL holds a lock for as long as one runs. The window thread draws in a watch while the user pulls an edge, and
        // waits for the application there, which can be the one that calls this.
        var wake = new SDL_Event { type = (SDL_EventType)_wakeEvent };
        SDL_PeepEvents(new Span<SDL_Event>(ref wake), SDL_EventAction.SDL_ADDEVENT, SDL_EventType.SDL_EVENT_FIRST, SDL_EventType.SDL_EVENT_LAST);
    }

    /// <summary>A turn while macOS has a loop of its own for a menu.</summary>
    /// <returns>How long the thread can wait then, or <see langword="null"/> when nothing is planned.</returns>
    private TimeSpan? TurnInMenu()
    {
        if (!_isPumping || !OperatingSystem.IsMacOS())
        {
            return null;
        }

        if (!TryTurnInside(out var rest))
        {
            // Wait has to come back.
            _macLoop!.Close();
        }

        return rest;
    }

    /// <summary>Gets what handles the drops, or <see langword="null"/> while no window has wanted any.</summary>
    public SdlDrops? Drops => _drops;

    /// <summary>Does something at the end of this turn, when the windows have heard of all that was dragged over them or dropped there.</summary>
    public void AfterDrops(Action action)
    {
        _afterDrops = action;

        // The system can call this while SDL waits for an event.
        Wake();
    }

    /// <summary>Lets a drag of the system with a loop of its own run at the end of this turn.</summary>
    public void DragLater(Action<SystemDrag> drag) => AfterDrops(() =>
    {
        var closed = _closedInDrag = [];
        _isPumping = true;
        try
        {
            drag(new SystemDrag(this));
        }
        finally
        {
            _isPumping = false;
            _closedInDrag = null;
            _drops?.EndOwn();
            foreach (var destroy in closed)
            {
                destroy();
            }
        }
    });

    /// <summary>Destroys the native window of a window that closes, but not during a drag of the system with a loop of its own.</summary>
    /// <returns>Whether it waits for the end of the drag.</returns>
    public bool DestroyAfterDrag(Action destroy)
    {
        _closedInDrag?.Add(destroy);
        return _closedInDrag is not null;
    }

    /// <summary>Finds the window of the application that is on top below the pointer, wherever the pointer is.</summary>
    public SdlWindow? FindWindowBelowPointer()
    {
        if (_windows.Count == 0)
        {
            return null;
        }

        var from = _windows[0];
        SDL_GetGlobalMouseState(out var x, out var y);
        var (left, top) = from.GetOrigin();
        return WindowsOnTop.Find(_windows, from.NativeWindow, x - left, y - top, held: null);
    }

    /// <summary>A turn while Windows has a loop of its own for a drag.</summary>
    /// <returns>Whether the drag can go on.</returns>
    public bool TurnInDrag()
    {
        if (!_isPumping)
        {
            // This turn waits for something, and Windows handles a message meanwhile.
            return true;
        }

        _isPumping = false;
        try
        {
            HandleDrops();
        }
        catch (Exception exception)
        {
            FailLater(exception);
        }
        finally
        {
            _isPumping = true;
        }

        return TryTurnInside(out _);
    }

    /// <summary>Handles what SDL has put into its queue about drags over the windows and drops, and leaves the other events there.</summary>
    private void HandleDrops()
    {
        SDL_Event e = default;
        while (SDL_PeepEvents(new Span<SDL_Event>(ref e), SDL_EventAction.SDL_GETEVENT, SDL_EventType.SDL_EVENT_DROP_FILE, SDL_EventType.SDL_EVENT_DROP_POSITION) > 0)
        {
            Handle(e);
        }
    }

    /// <summary>
    /// Does what <see cref="Wait"/> and the window thread do after it, but looks for no event: the system has a loop of its own now, inside of one event, and all others are
    /// for that loop.
    /// </summary>
    /// <param name="rest">How long the thread can wait then, or <see langword="null"/> when nothing is planned.</param>
    /// <returns><see langword="false"/> when <see cref="Wait"/> has to come back.</returns>
    private bool TryTurnInside(out TimeSpan? rest)
    {
        rest = null;
        _isPumping = false;
        try
        {
            TakeWake();
            if (_nativeFailure is null)
            {
                if (_hasNewSettings)
                {
                    TellSettings();
                }

                TellFrames();
                var hasWork = _sink!.Turn();
                if (_windows.Count > 0 && Volatile.Read(ref _isAskedToEnd) == 0)
                {
                    rest = hasWork ? TimeSpan.Zero : GetWakeTime() is { } due ? TimeSpan.FromTicks(Math.Max(0, (due - Now).Ticks)) : null;
                    return true;
                }
            }
        }
        catch (Exception exception)
        {
            FailLater(exception);
        }
        finally
        {
            _isPumping = true;
        }

        return false;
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

        _singleProcess?.Dispose();
        _settings?.Dispose();
        Menus?.Dispose();
        Surfaces.Dispose();
        if (_isStarted)
        {
            _isStarted = false;
            RemoveWatch();
            if (OperatingSystem.IsMacOS())
            {
                _macLoop?.Dispose();
            }

            if (OperatingSystem.IsLinux())
            {
                // SDL closes the connection below.
                _presses?.Dispose();
            }

            Cursors.Dispose();
            SDL_QuitSubSystem(SDL_InitFlags.SDL_INIT_VIDEO);
        }
    }

    /// <summary>Waits for an event, or until it is time for a frame of a window.</summary>
    private void WaitForEvent()
    {
        if (GetWakeTime() is not { } time)
        {
            // With X11, Vulkan reads from the connection of SDL while it waits until the display has a frame, and can take the event with it that would wake SDL. The
            // application answers soon after an event, so a second look finds such an answer. Without it, SDL looks again only after three seconds. The driver reads nothing
            // while the window rests. This can go when SDL listens for its wake on a connection of its own.
            SDL_Event e;
            if (!IsX11 || !WaitForEvent(SecondLook, out e))
            {
                SdlException.Check(WaitForEvent(-1, out e));
            }

            TakeWake();
            Handle(e);
        }
        else if (time - Now is var rest && rest > TimeSpan.Zero && WaitForEvent((int)Math.Min(Math.Ceiling(rest.TotalMilliseconds), 1000), out var e))
        {
            TakeWake();
            Handle(e);
        }
    }

    /// <summary>Gets when the next window has something to do, or <see langword="null"/> when none has.</summary>
    private TimeSpan? GetWakeTime()
    {
        TimeSpan? due = null;
        foreach (var window in _windows)
        {
            due = window.WakeAt is { } next && !(due < next) ? next : due;
        }

        return due;
    }

    private bool WaitForEvent(int milliseconds, out SDL_Event e)
    {
        _isPumping = true;
        bool result = milliseconds < 0 ? SDL_WaitEvent(out e) : SDL_WaitEventTimeout(out e, milliseconds);
        _isPumping = false;
        return result;
    }

    private bool Poll(out SDL_Event e)
    {
        _isPumping = true;
        bool result = SDL_PollEvent(out e);
        _isPumping = false;
        return result;
    }

    private bool TakeWake() => Interlocked.Exchange(ref _isWoken, 0) != 0;

    public void UseScreenReaders(IScreenReaderBridge bridge)
    {
        ArgumentNullException.ThrowIfNull(bridge);
        ScreenReaders = bridge;
    }

    /// <summary>Lets the application run only once.</summary>
    public void UseSingleProcess(SingleProcess process)
    {
        _singleProcess = process;
        _getStart = () => process.Request;
        _giveStart = info =>
        {
            var id = info.AppId ?? throw new InvalidOperationException("An application with a single process needs an AppId, by which the second start finds the first one.");

            // Without a folder of the user nobody can find the other one.
            return SdlFolders.GetIdentity(id).CacheFolder is { } folder && process.GiveAway(folder, (request, cancellationToken) => Requests.Ask(
                () =>
                {
                    _sink!.Activated(request);
                    return true;
                },
                cancellationToken));
        };
    }

    public bool GivesStartAway(ApplicationInfo info) => _giveStart?.Invoke(info) == true;

    public void Start(IPlatformSink sink)
    {
        _sink = sink;
        Placements = new SdlPlacements(Identity?.SettingsFolder);
        SDL_SetMainReady();
        if (OperatingSystem.IsMacOS() && !IsMainThreadOfMacOS() && (SDL_GetHint(SDL_HINT_VIDEO_DRIVER) is null or "" or "cocoa"))
        {
            // Otherwise macOS ends the program without a word. SDL knows its main thread only after its start.
            throw new InvalidOperationException("On macOS, windows need the main thread of the program. Call Application.Run there, and not after an await.");
        }

        // The application decides itself when it ends.
        SDL_SetHint(SDL_HINT_QUIT_ON_LAST_WINDOW_CLOSE, "0"u8);
        SDL_SetHint(SDL_HINT_VIDEO_ALLOW_SCREENSAVER, "1"u8);
        SDL_SetHint(SDL_HINT_NO_SIGNAL_HANDLERS, "1"u8);

        // The application draws a text in work itself. Otherwise Windows shows it a second time.
        SDL_SetHint(SDL_HINT_IME_IMPLEMENTED_UI, "composition"u8);
        if (OperatingSystem.IsWindows())
        {
            // The click that activates a window also does what is below it, as in the other programs there. SDL drops it otherwise.
            SDL_SetHint(SDL_HINT_MOUSE_FOCUS_CLICKTHROUGH, "1"u8);
        }

        var info = sink.Application;
        if (info is not { AppId: null, Name: null, Version: null })
        {
            // SDL takes null for what is not known, and the span of null is one.
            SdlException.Check(SDL_SetAppMetadata(info.Name.AsSpan(), info.Version.AsSpan(), info.AppId.AsSpan()));
        }

        _settings = _startSettings(() =>
        {
            _hasNewSettings = true;
            Wake();
        });

        // The driver of the GPU starts on another thread, and before SDL: on macOS it takes 0.2 seconds longer when the application object is there.
        Surfaces.Start(Identity?.CacheFolder);
        if (OperatingSystem.IsWindows())
        {
            WindowsApartment.Enter();
        }

        SdlException.Check(SDL_InitSubSystem(SDL_InitFlags.SDL_INIT_VIDEO));
        _threadId = Environment.CurrentManagedThreadId;
        _wakeEvent = SDL_RegisterEvents(1);

        AddWatch();
        _isStarted = true;
        _signals[0] = PosixSignalRegistration.Create(PosixSignal.SIGTERM, HandleSignal);
        _signals[1] = PosixSignalRegistration.Create(PosixSignal.SIGINT, HandleSignal);
        var driver = SDL_GetCurrentVideoDriver();
        (IsWayland, IsX11, IsCocoa) = (driver == "wayland", driver == "x11", driver == "cocoa");
        _knowsPlaces = driver is "x11" or "cocoa" or "windows";
        DrawsInEvents = driver is "windows" or "cocoa";
        if (!IsCocoa)
        {
            // Otherwise the system offers each window for a drop, also where nothing takes one. With macOS files come this way that the user opens, and each window says it itself.
            SdlDrops.SetEnabled(false);
        }

        if (OperatingSystem.IsMacOS() && IsCocoa)
        {
            _macLoop = new MacLoop(TurnInMenu, PushWake);
        }

        if (OperatingSystem.IsLinux() && IsX11)
        {
            X11Errors.IgnoreEventsToDeadWindows();
        }

        if (OperatingSystem.IsLinux() && IsWayland)
        {
            _presses = WaylandPresses.TryStart(this);
        }

        TellSettings();
        if (_getStart?.Invoke() is { Arguments.IsEmpty: false } start)
        {
            sink.Activated(start);
        }
    }

    private void TellSettings()
    {
        _hasNewSettings = false;
        var settings = _settings?.Read() ?? default;
        _sink!.SettingsChanged(settings with
        {
            IsDark = SDL_GetSystemTheme() switch
            {
                SDL_SystemTheme.SDL_SYSTEM_THEME_DARK => true,
                SDL_SystemTheme.SDL_SYSTEM_THEME_LIGHT => false,
                _ => null,
            },

            // On X11 the scale of the display, which SDL reads, already has the size of texts in it.
            TextScale = IsX11 ? null : settings.TextScale,
        });
    }

    private void Handle(in SDL_Event e)
    {
        switch (e.type)
        {
            case SDL_EventType.SDL_EVENT_QUIT:
                // The command of the system that ends an application, such as Command+Q on a Mac.
                CloseWindows();
                break;
            case SDL_EventType.SDL_EVENT_TERMINATING:
                _sink!.Stopping();
                break;
            case SDL_EventType.SDL_EVENT_DISPLAY_CURRENT_MODE_CHANGED:
                foreach (var window in _windows)
                {
                    window.UpdateInterval();
                }

                break;
            case SDL_EventType.SDL_EVENT_SYSTEM_THEME_CHANGED:
                TellSettings();
                break;
            case >= SDL_EventType.SDL_EVENT_WINDOW_FIRST and <= SDL_EventType.SDL_EVENT_WINDOW_LAST:
                FindWindow(e.window.windowID)?.Handle(e.window);
                break;
            case >= SDL_EventType.SDL_EVENT_DROP_FILE and <= SDL_EventType.SDL_EVENT_DROP_POSITION:
                if (e.drop.windowID == 0)
                {
                    (_opening ??= new SdlOpening()).Handle(e.drop);
                }
                else
                {
                    _drops?.Handle(FindWindow(e.drop.windowID), e.drop);
                }

                break;
            default:
                if (SdlInput.GetWindowId(e) is var id and not 0)
                {
                    // Keys and text belong to the owner of a popup, also where the system gives them to the popup.
                    var window = FindWindow(id);
                    (SdlInput.IsKeyboard(e) ? window?.Root : window)?.Input.Handle(e);
                    if (e.type == SDL_EventType.SDL_EVENT_MOUSE_MOTION)
                    {
                        FindHeld()?.FollowPointer();
                    }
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

    /// <summary>Finds a window that is open by its number in SDL.</summary>
    public SdlWindow? FindWindow(uint id)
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
    /// SDL calls this method when an event happens, and not only when <see cref="Wait"/> takes it. Windows and macOS do not come back from an event while the user drags the edge
    /// of a window, so this draws inside of the drag: for each new size, before the system goes on, and sometimes between them.
    /// </summary>
    private void Watch(in SDL_Event e)
    {
        // SDL sends several events for a new size. Only at this one, the last, it has also dropped the old pixels of the window.
        var isNewSize = e.type == SDL_EventType.SDL_EVENT_WINDOW_SAFE_AREA_CHANGED && DrawsInEvents;
        if ((isNewSize || (e.type == SDL_EventType.SDL_EVENT_WINDOW_EXPOSED && e.window.data1 == 1)) && _nativeFailure is null && Environment.CurrentManagedThreadId == _threadId)
        {
            // A window can get its new size while a menu is open. Then its frame and the turn of the menu do not run inside of each other.
            var wasPumping = _isPumping;
            _isPumping = false;
            try
            {
                FindWindow(e.window.windowID)?.DrawInEvent(isNewSize);
            }
            catch (Exception exception)
            {
                FailLater(exception);
            }

            _isPumping = wasPumping;
            if (OperatingSystem.IsMacOS() && _macLoop is { IsRunning: true } loop)
            {
                // A turn that came meanwhile was refused, and this is the next one.
                loop.Wake();
            }
        }
        else if (e.type == SDL_EventType.SDL_EVENT_KEY_DOWN && e.key.windowID != 0)
        {
            Menus?.OnKeyHeard();
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe byte Watch(void* data, SDL_Event* e)
    {
        var platform = GCHandle<SdlPlatform>.FromIntPtr((nint)data).Target;
        if (e->type is SDL_EventType.SDL_EVENT_KEY_DOWN or SDL_EventType.SDL_EVENT_KEY_UP)
        {
            // SDL decides now whether a text follows, and by the time that the event is handled, the window can take texts or not take them any more. So the event
            // carries the answer itself, in a field that SDL does not use and does not clear.
            var isOurs = Environment.CurrentManagedThreadId == platform._threadId && SDL_GetWindowFromID(e->key.windowID) != default;
            e->key.reserved = isOurs ? (uint)platform._earlyKeys.Find(e->key, SDL_TextInputActive(SDL_GetWindowFromID(e->key.windowID)), platform.IsWayland, platform.IsCocoa).Value : 0;
        }

        platform.Watch(*e);

        // SDL ignores the answer of a watch.
        return 1;
    }

    private unsafe void AddWatch()
    {
        _self = new GCHandle<SdlPlatform>(this);
        SdlException.Check(SDL_AddEventWatch(new(&Watch), (void*)GCHandle<SdlPlatform>.ToIntPtr(_self)));
    }

    private unsafe void RemoveWatch()
    {
        SDL_RemoveEventWatch(new(&Watch), (void*)GCHandle<SdlPlatform>.ToIntPtr(_self));
        _self.Dispose();
    }

    /// <summary>Keeps an exception that must not go through the code of the system. <see cref="Wait"/> throws the first one.</summary>
    public void FailLater(Exception exception) => _nativeFailure ??= ExceptionDispatchInfo.Capture(exception);

    private static bool IsMainThreadOfMacOS() => pthread_main_np() != 0;

    [LibraryImport("libSystem")]
    private static partial int pthread_main_np();
}
