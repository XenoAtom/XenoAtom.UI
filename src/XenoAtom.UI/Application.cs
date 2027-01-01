// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.ExceptionServices;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Scenes;
using XenoAtom.UI.Text;

namespace XenoAtom.UI;

/// <summary>An application with its windows. All its code runs on one thread, the UI thread, and never on the one of the window system.</summary>
/// <remarks>
/// <code>
/// Application.Run(Desktop.Vulkan, () =>
/// {
///     var count = new State&lt;int&gt;(0);
///     return new Window("Counter")
///     {
///         Content = new VStack(
///             new TextBlock(() => $"Clicked {count.Value} times"),
///             new Button("Click").Primary().Click(() => count.Value++))
///     };
/// });
/// </code>
/// </remarks>
public sealed class Application
{
    // A window can open the next one when it closes, such as a dialog that asks again. Without a limit the end would never come.
    internal const int MaxOpensAtEnd = 16;

    [ThreadStatic]
    private static Application? t_current;

    private readonly List<Window> _windows = [];

    // The same and those in areas, in the order in which they were opened, and a number that changes with it.
    private readonly List<Window> _open = [];
    private readonly State<int> _openVersion = new(0);

    // Those that are on their way out. Their visuals still run code because of the event that closes them.
    private readonly List<Window> _leavingWindows = [];

    // It counts the windows that were removed.
    private int _changes;

    // How many windows can still open while others close because of the end or of the window to which they belong, or null at any other time.
    private int? _opensLeft;

    // The window that comes into the place of the first one now, after a change of the code. What opens meanwhile belongs to it.
    private Window? _replacing;

    // How many windows of the system are about to close, and one that waits for them, where the window system shows only one.
    private int _goingViews;

    // Opens the first window over those before it, which only Show can have opened. So an app that never calls it does not contain what stands over a window.
    private Action<Window>? _openOver;

    // How many windows close now. Each of them can still open another one before it has gone.
    private int _closing;
    private bool _isShuttingDown;
    private WindowView? _waiting;

    private readonly WindowLoop _windowLoop;
    private readonly State<SystemSettings> _settings;
    private readonly State<bool?> _reducesMotion = new(null);
    private readonly State<MotionSettings> _motions = new(MotionSettings.Default);

    // What the app has chosen, before the settings of the system count. With one theme for both modes, it has chosen the mode too.
    private Theme? _theme;
    private Theme _lightTheme = Theme.Aubade;
    private Theme _darkTheme = Theme.Nocturne;
    private int _lastNumber;
    private TimerQueue? _timers;
    private Controls.ImageCache? _images;

    // What the user has opened before somebody listened.
    private Action<ActivationRequest>? _opened;
    private List<ActivationRequest>? _requests;

    internal Application(UILoop loop, WindowLoop windowLoop)
    {
        Loop = loop;
        _windowLoop = windowLoop;
        _settings = new State<SystemSettings>(windowLoop.FirstSettings);
        Queue = CreateQueue();
        Dispatcher.LoopDetected += WarnOfLoop;
        FrameClock = new FrameClock(this);
        t_current = this;
        Context = SynchronizationContext.Current;
        UpdateTheme();
    }

    /// <summary>
    /// Called with an exception of a handler, or of a visual that measures, arranges or draws. With a method here the application goes on, without one
    /// it ends, and <c>Run</c> throws the exception.
    /// </summary>
    /// <remarks>
    /// It is also called for a <see cref="Controls.Component"/> that has failed and shows this in its place. Then the application goes on in any case.
    /// </remarks>
    public event Action<Exception>? Failed;

    /// <summary>
    /// Called when the user opens files or a link with the application, or starts it again. The window that was active last comes to the front before.
    /// </summary>
    /// <remarks>
    /// <para>What came before the first method was here waits for it. So files with which the user has started the application come here too.</para>
    /// <para>
    /// macOS tells it an application that is a bundle. On Windows and Linux the system starts another process for each file, and a platform with only one process, such as
    /// <c>Desktop.Default.WithSingleProcess()</c>, gives the files to the first one.
    /// </para>
    /// <code>
    /// Application.Current.Opened += request => notes.Open(request.Files);
    /// </code>
    /// </remarks>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public event Action<ActivationRequest>? Opened
    {
        add
        {
            Dispatcher.VerifyAccess();
            _opened += value;
            if (_requests is { } requests)
            {
                _requests = null;
                foreach (var request in requests)
                {
                    Dispatcher.Post(() => TellOpened(request));
                }
            }
        }

        remove
        {
            Dispatcher.VerifyAccess();
            _opened -= value;
        }
    }

    /// <summary>Gets or sets who listens to <see cref="Opened"/> and to <see cref="Failed"/>. For hot reload.</summary>
    internal (Action<ActivationRequest>? Opened, Action<Exception>? Failed) Listeners
    {
        get => (_opened, Failed);
        set => (_opened, Failed) = value;
    }

    /// <summary>Gets the application of the calling thread.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread of an application.</exception>
    public static Application Current => t_current ?? throw new InvalidOperationException("No application runs on this thread.");

    /// <summary>Gets the application of the calling thread, or <see langword="null"/>.</summary>
    internal static Application? CurrentOrNull => t_current;

    /// <summary>Gets what brings an await back to the UI thread, see <see cref="LoopContext"/>.</summary>
    internal SynchronizationContext? Context { get; }

    /// <summary>
    /// Gets or sets what gives another window system to each application that runs from now on, and changes what it says about itself. Only the start hook of <c>XenoAtom.UI.Mcp</c>
    /// sets it, for an application without a window.
    /// </summary>
    internal static Func<ApplicationInfo, (IWindowPlatform Platform, ApplicationInfo Info)>? Replacement { get; set; }

    /// <summary>Gets the way to the UI thread from another one.</summary>
    public Dispatcher Dispatcher => Loop.Dispatcher ?? throw new InvalidOperationException("The application has ended.");

    /// <summary>Gets what the application says about itself. Where the system gives the id, it is in it.</summary>
    public ApplicationInfo Info => _windowLoop.Application;

    /// <summary>Gets the folders of the application, or <see langword="null"/> when the system or the application gives no id.</summary>
    public AppIdentity? Identity => _windowLoop.Identity;

    /// <summary>Gets what the window system can do.</summary>
    public PlatformFeatures Features => _windowLoop.Features;

    /// <summary>Gets what draws the frames, for a page about the application or its log. It is <see langword="null"/> before the first window is there, or when the window system does not tell.</summary>
    /// <remarks>It changes when the driver of the GPU stops working and something else goes on, as with <c>Desktop.Default</c>.</remarks>
    public GraphicsInfo? Graphics => _windowLoop.Platform.Graphics;

    /// <summary>Gets the clipboard, or <see langword="null"/> when the window system has none.</summary>
    /// <remarks>What a person has copied can be a secret. Read it only when somebody asks for it.</remarks>
    public IPlatformClipboard? Clipboard => _windowLoop.Platform.Clipboard;

    /// <summary>Gets what opens a link or a file with another application, or <see langword="null"/> when nothing does.</summary>
    /// <remarks>It opens everything that the system knows, also a program. Give it no address that comes from outside of the application.</remarks>
    public IPlatformLauncher? Launcher => _windowLoop.Platform.Launcher;

    /// <summary>Gets the trash of the system, or <see langword="null"/> when it has none.</summary>
    public IPlatformTrash? Trash => _windowLoop.Platform.Trash;

    /// <summary>Gets the pipette of the system, which takes a color from the screen, or <see langword="null"/> when it has none, as Windows. A <see cref="Controls.ColorPanel"/> has a button for it.</summary>
    public IPlatformColorSampler? ColorSampler => _windowLoop.Platform.ColorSampler;

    /// <summary>
    /// Gets or sets who waits for a color of the screen, or <see langword="null"/>. The pipette takes the keyboard from the window, and the popup that has asked must stay open meanwhile.
    /// </summary>
    internal object? ColorRequest { get; set; }

    /// <summary>Gets whether a <see cref="FileDialog"/> can ask the user for a file. Not each window system has one.</summary>
    public bool HasFileDialogs => Dialogs is not null;

    /// <summary>Gets or sets the window that was active last, while it is open.</summary>
    internal Window? LastActive { get; set; }

    /// <summary>Gets or sets what the user drags, or <see langword="null"/> when nothing in the application was ever a source or a target.</summary>
    internal DragDrop.DragController? Drags { get; set; }

    /// <summary>
    /// Gets the work that takes long: what runs, what has failed, and what a <see cref="Controls.TaskList"/> still shows. A function that reads it runs again after a change.
    /// </summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public IReadOnlyList<BackgroundTask> BackgroundTasks
    {
        get
        {
            Dispatcher.VerifyAccess();
            return XenoAtom.UI.Tasks.TaskBoard.Get(this).All;
        }
    }

    /// <summary>Gets or sets all tasks, when the application has had one. The type is not named here, so that an app without tasks does not contain it.</summary>
    internal object? Tasks { get; set; }

    /// <summary>Finds a window by the number that it has for the window thread.</summary>
    internal Window? FindWindow(int number) => _windows.Find(window => window.View?.Number == number);

    /// <summary>Gets the dialogs of the system for files, or <see langword="null"/>.</summary>
    internal IPlatformDialogs? Dialogs => _windowLoop.Platform.Dialogs;

    /// <summary>Gets the only clock of the application.</summary>
    public TimeProvider TimeProvider => _windowLoop.TimeProvider;

    /// <summary>Gets what the user has chosen for all applications. What reads it runs again after a change.</summary>
    public SystemSettings SystemSettings => _settings.Value;

    /// <summary>
    /// Gets or sets what the look of the application takes from the <see cref="SystemSettings"/>. By default it is everything. A theme that the application uses keeps
    /// its own <see cref="Theme.TextScale"/> and <see cref="Theme.Density"/> when they are not the normal ones.
    /// </summary>
    /// <remarks>
    /// <c>Use(theme)</c> chooses the mode and the accent, so these two are off then. A user who needs strong contrasts or larger texts still gets them. To choose
    /// everything, set <see cref="SystemLook.None"/>.
    /// </remarks>
    public SystemLook FollowSystem
    {
        get;
        set
        {
            Dispatcher.VerifyAccess();
            field = value;

            // Without the mode of the system, it stays as it is now.
            _theme = (value & SystemLook.Mode) != 0 ? null : _theme ?? ThemeOfSystem;
            UpdateTheme();
        }
    } = SystemLook.All;

    /// <summary>
    /// Gets or sets how fast everything moves in all windows, and how long what controls do by themselves takes. By default <see cref="MotionSettings.Default"/>. It counts from the next motion on:
    /// what is on its way arrives as it has begun.
    /// </summary>
    /// <remarks>
    /// <code>
    /// app.Motions = app.Motions with { Speed = 1.5 };
    /// app.Motions = MotionSettings.None;
    /// </code>
    /// </remarks>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public MotionSettings Motions
    {
        get => _motions.Value;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            Dispatcher.VerifyAccess();
            _motions.Value = value;
        }
    }

    /// <summary>
    /// Gets or sets whether motion is reduced: what moves is at its place at once, what comes and goes fades, and what repeats stands still. With <see langword="null"/>,
    /// which is the default, the system decides.
    /// </summary>
    public bool? ReducesMotion
    {
        get => _reducesMotion.Value;
        set
        {
            Dispatcher.VerifyAccess();
            var hadReducedMotion = PeekReducedMotion;
            _reducesMotion.Value = value;
            UpdateMotions(hadReducedMotion);
        }
    }

    /// <summary>
    /// Gets whether motion is reduced now: what <see cref="ReducesMotion"/> says, or else the system. Ask it before you start a motion of your own. A function that
    /// reads it runs again after a change.
    /// </summary>
    public bool HasReducedMotion => _reducesMotion.Value ?? _settings.Value.HasReducedMotion == true;

    /// <summary>Gets the main modifier key for shortcuts, and how keys are written.</summary>
    public KeyboardStyle KeyboardStyle => Info.KeyboardStyle;

    /// <summary>Gets the commands of the application. Their keys work in all its windows, after those of the window, and not behind or in a dialog.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public CommandCollection Commands
    {
        get
        {
            Dispatcher.VerifyAccess();
            return (CommandCollection)(OwnCommands ??= new CommandCollection());
        }
    }

    /// <summary>Gets the images of files. An application that shows none has no such cache.</summary>
    internal Controls.ImageCache Images
    {
        get => _images ??= new Controls.ImageCache();
        set => _images = value;
    }

    /// <summary>Gets the timers that run.</summary>
    internal TimerQueue Timers => _timers ??= new TimerQueue(this);

    /// <summary>Gets the commands when somebody has asked for them.</summary>
    internal IKeyTable? OwnCommands { get; private set; }

    /// <summary>Gets the same as <see cref="HasReducedMotion"/>. A run does not depend on it: it counts for the next motion.</summary>
    internal bool PeekReducedMotion => _reducesMotion.Peek() ?? _settings.Peek().HasReducedMotion == true;

    /// <summary>
    /// Gets the windows that are open, also those in a <see cref="Controls.WindowArea"/>, in the order in which they were opened. A function that reads it runs again when a window opens or closes.
    /// </summary>
    public IReadOnlyList<Window> Windows
    {
        get
        {
            _ = _openVersion.Value;
            return _open;
        }
    }

    /// <summary>Gets the same without a dependency of the current run.</summary>
    internal IReadOnlyList<Window> OpenWindows => _open;

    /// <summary>Gets how long what a control does by itself takes for this user. Every such motion comes from here. What reads it runs again after a change.</summary>
    internal MotionSettings ControlMotions => IsStill || HasReducedMotion ? MotionSettings.None : _motions.Value;

    /// <summary>Gets <see cref="MotionSettings.Speed"/>, which also counts for what the application lets move. What reads it runs again after a change.</summary>
    internal double MotionSpeed => _motions.Value.Speed;

    /// <summary>Gets whether everything is at its place at once, as in a test.</summary>
    internal bool IsStill => Info.IsStill;

    /// <summary>Gets the windows that the window system knows. Each one has its own queue, scene and keyboard.</summary>
    internal IReadOnlyList<Window> SystemWindows => _windows;

    /// <summary>Gets the theme of the application. A window or a visual can use another one.</summary>
    public Theme Theme => Scope.Theme;

    /// <summary>Gets or sets who writes down why something changes, while somebody listens.</summary>
    internal ChangeRecorder? Changes { get; set; }

    /// <summary>Called at the end of a turn, before <see cref="TurnEnded"/>: each scene has all that has changed. Who listens must not throw.</summary>
    internal event Action? SceneIsReady;

    /// <summary>Called after a turn in which something ran.</summary>
    internal event Action? TurnEnded;

    /// <summary>Called with each new scene, before the window thread gets it. Who listens must not throw.</summary>
    internal event Action<Window, Scene>? SceneIsMade;

    /// <summary>
    /// Called on the UI thread with each exception that is reported, with the part that has failed when it is known, and with each warning of the framework.
    /// Unlike <see cref="Failed"/> it does not decide whether the application goes on. Who listens must not throw.
    /// </summary>
    internal event Action<string?, Exception?>? Noticed;

    /// <summary>Called with each visual that leaves its window, while it is still in it. Who listens must not throw.</summary>
    internal event Action<Visual>? Leaving;

    /// <summary>Called with each window that has closed, before the app hears of it. Who listens must not throw.</summary>
    internal event Action<Window>? WindowClosed;

    internal void OnWindowClosed(Window window) => WindowClosed?.Invoke(window);

    /// <summary>Called when the application wants a screen reader to say something. While nobody listens, nobody reads the app.</summary>
    internal event Action<Window, SemanticAnnouncement>? Announced;

    /// <summary>Gets or sets who gets each key before the visuals of a window. It returns whether the key is used up.</summary>
    internal Func<Window, InputEvent, bool>? PreviewKey { get; set; }

    /// <summary>Called with each window that closes, while what was written down about it is still there. Who listens must not throw.</summary>
    internal event Action<Window>? WindowClosing;

    /// <summary>Called when the application ends, after each window has closed and before <see cref="Ended"/>. Who listens must not throw.</summary>
    internal event Action? Ending;

    /// <summary>Called when the application ends.</summary>
    internal event Action? Ended;

    /// <summary>Gets or sets the inspector, when somebody has asked for it. The type is not named here, so that an app without one does not contain it.</summary>
    internal object? Inspector { get; set; }

    internal UILoop Loop { get; }

    /// <summary>Gets what gives the time to functions that run in each frame.</summary>
    internal FrameClock FrameClock { get; }

    internal WindowLoop WindowLoop => _windowLoop;

    /// <summary>Gets the queue for what goes on while a window is hidden, such as its title. All other runs are in the queue of their window.</summary>
    internal RunQueue Queue { get; }

    internal StyleScope Scope { get; } = new();

    internal TextService Texts { get; } = new();

    /// <summary>Gets or sets who writes down what each frame costs, while somebody listens.</summary>
    internal FrameRecorder? Frames { get; set; }

    /// <summary>Runs an application, until its last window is closed.</summary>
    /// <param name="platform">The window system, such as <c>Desktop.Vulkan</c>. It is disposed at the end.</param>
    /// <param name="create">Creates the first window. It runs on the UI thread, as all other code of the application.</param>
    /// <remarks>
    /// Call this method on the main thread of the program. It becomes the thread of the window system, which shows the frames, and the application gets
    /// a thread of its own. So a slow handler never stops a window that is moved.
    /// </remarks>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static void Run(IWindowPlatform platform, Func<Window> create) => Run(platform, new ApplicationInfo(), create);

    /// <summary>Runs an application that says something about itself, until its last window is closed.</summary>
    /// <param name="platform">The window system, such as <c>Desktop.Vulkan</c>. It is disposed at the end.</param>
    /// <param name="info">What the application says about itself.</param>
    /// <param name="create">Creates the first window. It runs on the UI thread, as all other code of the application.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The system knows the application by another id than <see cref="ApplicationInfo.AppId"/>.</exception>
    public static void Run(IWindowPlatform platform, ApplicationInfo info, Func<Window> create)
    {
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(info);
        ArgumentNullException.ThrowIfNull(create);
        if (Replacement is { } replace)
        {
            platform.Dispose();
            (platform, info) = replace(info);
        }

        using (platform)
        {
            var windows = new WindowLoop(platform, info);
            using var loop = new UILoop(windows, create);
            if (platform.GivesStartAway(info))
            {
                return;
            }

            windows.Start();
            var thread = new Thread(loop.RunThread) { Name = "XenoAtom.UI", IsBackground = true };
            thread.Start();
            try
            {
                windows.Run();
            }
            finally
            {
                // The window system can have failed, and then the application does not know yet that it has to end.
                loop.RequestShutdown();
                thread.Join();
                windows.CloseAll();
            }

            loop.ThrowIfFailed();
        }
    }

    /// <summary>Changes the theme of all windows. The mode and the accent of the system do not count any more, see <see cref="FollowSystem"/>.</summary>
    /// <param name="theme">The theme.</param>
    /// <returns>The application.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="theme"/> is <see langword="null"/>.</exception>
    public Application Use(Theme theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        Dispatcher.VerifyAccess();
        _theme = theme;
        FollowSystem &= ~(SystemLook.Mode | SystemLook.Accent);
        return this;
    }

    /// <summary>Changes the themes of all windows. The system says which of the two counts, and its accent does not count any more, see <see cref="FollowSystem"/>.</summary>
    /// <param name="light">The theme for a system with light colors.</param>
    /// <param name="dark">The theme for one with dark colors, and for one that does not say it.</param>
    /// <returns>The application.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public Application Use(Theme light, Theme dark)
    {
        ArgumentNullException.ThrowIfNull(light);
        ArgumentNullException.ThrowIfNull(dark);
        Dispatcher.VerifyAccess();
        (_lightTheme, _darkTheme) = (light, dark);
        FollowSystem = (FollowSystem | SystemLook.Mode) & ~SystemLook.Accent;
        return this;
    }

    /// <summary>Changes how all controls look, in all windows.</summary>
    /// <param name="skin">The skin.</param>
    /// <returns>The application.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="skin"/> is <see langword="null"/>.</exception>
    public Application Use(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        FadeLook(Scope.Use(skin));
        return this;
    }

    /// <summary>Changes the numbers and colors of one type of control, in all windows.</summary>
    /// <param name="style">The style. It replaces one of the same type.</param>
    /// <returns>The application.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="style"/> is <see langword="null"/>.</exception>
    public Application Use(IControlStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        Scope.Use(style);
        return this;
    }

    /// <summary>Changes how one type of control looks, in all windows.</summary>
    /// <param name="renderer">The renderer. It replaces one for the same type of control.</param>
    /// <returns>The application.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="renderer"/> is <see langword="null"/>.</exception>
    public Application Use(ControlRenderer renderer)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        Scope.Use(renderer);
        return this;
    }

    /// <summary>Changes the words that controls show by themselves, in all windows.</summary>
    /// <param name="strings">The words, such as those of another language.</param>
    /// <returns>The application.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="strings"/> is <see langword="null"/>.</exception>
    public Application Use(UIStrings strings)
    {
        ArgumentNullException.ThrowIfNull(strings);
        Scope.Use(strings);
        return this;
    }

    private Theme ThemeOfSystem => _settings.Peek().IsDark == false ? _lightTheme : _darkTheme;

    /// <summary>Makes the theme of the choices of the app and of the settings of the system.</summary>
    private void UpdateTheme()
    {
        var (theme, settings) = (_theme ?? ThemeOfSystem, _settings.Peek());
        if (Follows(SystemLook.Contrast) && settings.IsHighContrast == true && theme.Mode != ThemeMode.HighContrast)
        {
            theme = Theme.Marcato with { Density = theme.Density, TextScale = theme.TextScale, Fonts = theme.Fonts };
        }

        // The system can say anything, and an app does not end because of it.
        if (Follows(SystemLook.Accent) && settings.Accent is { } accent && ThemeColors.IsFinite(accent))
        {
            theme = theme.WithAccent(accent);
        }

        if (Follows(SystemLook.TextScale) && theme.TextScale == 1 && settings.TextScale is { } textScale && double.IsFinite(textScale))
        {
            theme = theme with { TextScale = Math.Clamp(textScale, .5, 3) };
        }

        if (Follows(SystemLook.Density) && theme.Density == Density.Regular && settings.Density is Density.Compact or Density.Touch)
        {
            theme = theme with { Density = settings.Density.Value };
        }

        FadeLook(Scope.Use(theme));

        bool Follows(SystemLook look) => (FollowSystem & look) != 0;
    }

    private void FadeLook(LookPart changed)
    {
        foreach (var window in _windows)
        {
            window.FadeLook(window.Scope, changed);
        }
    }

    /// <summary>Opens a window on the screen, or in the <see cref="Controls.WindowArea"/> in which its <see cref="Window.Owner"/> stands.</summary>
    /// <param name="window">The window. One that stands in an area goes to the screen with all that is in it, and with the windows that belong to it. It does not close for this.</param>
    /// <exception cref="ArgumentNullException"><paramref name="window"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">
    /// The window or its owner cannot be opened now, the calling thread is not the UI thread, or the windows open new ones again and again while the application ends.
    /// </exception>
    /// <remarks>
    /// The window opens later. When the system cannot create it, <see cref="Failed"/> gets the error, and the window is closed.
    /// <para>
    /// A window system without <see cref="PlatformFeatures.SeveralWindows"/> shows only the first window. The others then stand over the content of this one, as in a
    /// <see cref="Controls.WindowArea"/>, and close with it.
    /// </para>
    /// </remarks>
    public void Show(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        Dispatcher.VerifyAccess();
        _openOver ??= OpenOver;
        if (window.IsInner)
        {
            VerifyCanOpen(window);
            if (GetOver() is { } area)
            {
                if (window.InnerPlace is Controls.WindowBorder { Area: var current } && ReferenceEquals(current, area))
                {
                    throw new InvalidOperationException($"{window} is open already.");
                }

                area.Show(window);
                return;
            }

            new WindowMove(this, OpenAgain).Run(window);
        }
        else if (window.IsOpen)
        {
            throw new InvalidOperationException($"{window} is open already.");
        }
        else if (window.Owner?.InnerPlace is { } place)
        {
            place.ShowBeside(window);
        }
        else if (GetOver() is { } over)
        {
            over.Show(window);
        }
        else
        {
            Open(window);
        }
    }

    private void OpenAgain(Window window)
    {
        Open(window);
        window.FocusLast();
    }

    /// <summary>Gets the place for one more window where the window system shows only one: over the content of the first one. Elsewhere it is <see langword="null"/>.</summary>
    private WindowArea? GetOver()
        => (Features & PlatformFeatures.SeveralWindows) == 0 && (_replacing ?? _windows.Find(static window => !window.IsClosing)) is { } first ? InnerWindows.GetOver(first) : null;

    /// <summary>Opens a window that belongs to another one beside a visual, such as a tool beside the button that opens it.</summary>
    /// <param name="window">The window. It is not open yet, and has an <see cref="Window.Owner"/>.</param>
    /// <param name="beside">A visual in the owner. The window opens at its end, or at its start when there is no room. Without this it opens in the middle of its owner.</param>
    /// <remarks>
    /// A place that the system or the area has kept for the <see cref="Window.PlacementKey"/> comes first. With Wayland the system chooses the place, and an application never learns it.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="window"/> or <paramref name="beside"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="beside"/> is not in the owner of the window.</exception>
    /// <exception cref="InvalidOperationException">The window is open already, or <see cref="Show(Window)"/> cannot open it.</exception>
    public void Show(Window window, Visual beside)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(beside);
        Dispatcher.VerifyAccess();
        if (window.IsOpen)
        {
            throw new InvalidOperationException($"{window} is open already.");
        }

        if (window.Owner is not { } owner || !owner.IsSelfOrAround(beside))
        {
            throw new ArgumentException($"{beside} is not in the owner of {window}.", nameof(beside));
        }

        window.Beside = beside;
        try
        {
            Show(window);
        }
        catch
        {
            window.Beside = null;
            throw;
        }
    }

    /// <summary>Opens a window where a part of a visual is seen, such as a pane that the user tears out. With Wayland the system chooses the place.</summary>
    /// <param name="window">The window. It is not open yet.</param>
    /// <param name="visual">The visual.</param>
    /// <param name="place">The place of the window, with its title, from the corner of the visual.</param>
    internal void ShowAt(Window window, Visual visual, RectF64 place)
    {
        if (window.IsOpen)
        {
            throw new InvalidOperationException($"{window} is open already.");
        }

        window.Seen = visual.SystemWindow?.View is { } view ? (view, new RectF64(visual.GetPositionInWindow() + new SizeF64(place.Left, place.Top), place.Size)) : null;
        try
        {
            Show(window);
        }
        finally
        {
            window.Seen = null;
        }
    }

    /// <summary>Opens a window as <see cref="Show(Window)"/> does, and waits until it has closed.</summary>
    /// <param name="window">The window. It is not open yet.</param>
    /// <returns>A task that ends after <see cref="Window.Closed"/>, also when the system cannot create the window.</returns>
    /// <remarks>
    /// This is for a window with an answer. The answer is a variable, which a button sets before it closes the window:
    /// <code>
    /// int? copies = null;
    /// var window = new Window("Print") { Owner = Application.Current.Windows[0], IsModal = true, SizeToContent = true };
    /// window.Content = new Button("Print").Click(() => { copies = 1; window.Close(); });
    /// await Application.Current.ShowAsync(window);
    /// </code>
    /// <see cref="Dialog"/> has the questions with a text and some buttons.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="window"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The window is open already, or <see cref="Show(Window)"/> cannot open it.</exception>
    public Task ShowAsync(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        Dispatcher.VerifyAccess();
        if (window.IsOpen)
        {
            throw new InvalidOperationException($"{window} is open already.");
        }

        // Who waits goes on at once, as with a dialog. The window is gone when it tells that it has closed.
        var closed = new TaskCompletionSource();
        window.Closed += OnClosed;
        try
        {
            Show(window);
        }
        catch
        {
            window.Closed -= OnClosed;
            throw;
        }

        return closed.Task;

        void OnClosed(object? sender, EventArgs e)
        {
            window.Closed -= OnClosed;
            closed.TrySetResult();
        }
    }

    /// <summary>Gets or sets the move that brings windows to another place now.</summary>
    internal WindowMove? Move { get; set; }

    /// <summary>Opens the window that the app returns at its start, when the app has not shown it itself. Where the window system shows only one, those that the app has opened before stand over it.</summary>
    /// <exception cref="InvalidOperationException">The window stands in an area, and none is on the screen.</exception>
    internal void OpenFirst(Window window)
    {
        if (window.IsOpen)
        {
            if (_windows.Count == 0)
            {
                throw new InvalidOperationException($"{window} stands in a window area that is in no window, so nobody would see it. Return the window with the area.");
            }
        }
        else if (_openOver is not { } openOver)
        {
            Open(window);
        }
        else
        {
            openOver(window);
        }
    }

    private void OpenOver(Window window)
    {
        if (GetOver() is null)
        {
            Open(window);
            return;
        }

        var early = _windows.Find(static window => !window.IsClosing)!;
        var others = InnerWindows.GetOver(early).Borders.ConvertAll(static border => border.ShownWindow);
        var over = InnerWindows.GetOver(window);
        try
        {
            // The system shows the first one until it has gone, and what opens on the way belongs into the new window.
            _replacing = window;
            over.Show(early);
            foreach (var other in others)
            {
                if (other.IsOpen && !ReferenceEquals((other.InnerPlace as WindowBorder)?.Area, over))
                {
                    over.Show(other);
                }
            }

            Open(window);
        }
        finally
        {
            _replacing = null;
        }

        over.ActiveWindow?.Activate();
    }

    /// <summary>Opens a window on the screen.</summary>
    internal void Open(Window window)
    {
        VerifyCanOpen(window);
        var view = new WindowView(window, Loop, _windowLoop, window.CreateRequest(this), window.Owner is { } owner ? (owner.SystemWindow ?? owner).View : null) { PlacedIn = window.Seen?.View };
        window.Seen = null;

        // It counts from here on, because its visuals can open and close windows while they come into it.
        window.BeginOpen();
        _windows.Add(window);
        AddOpen(window);
        if (_goingViews > 0 && (Features & PlatformFeatures.SeveralWindows) == 0)
        {
            _waiting = view;
        }
        else
        {
            _windowLoop.Post(view.Create);
        }

        window.IsOpening = true;
        try
        {
            window.Open(this, view);
        }
        catch
        {
            window.IsOpening = false;
            window.EndOpen();
            RemoveOwned(window);
            WindowArea.CloseIn(window);
            _windows.Remove(window);
            RemoveOpen(window);
            _changes++;
            Drop(view);
            EndWhenEmpty();
            throw;
        }

        FinishOpen(window);
    }

    /// <summary>The visuals of a window are there, on the screen or in an area.</summary>
    internal void FinishOpen(Window window)
    {
        window.IsOpening = false;
        if (window.HasToClose)
        {
            Remove(window);
        }
        else if (window is { IsOpen: true, IsModal: true })
        {
            UpdateBlocked();
            if (window.Owner is { } owner)
            {
                (owner.SystemWindow ?? owner).OnModalOpened(owner);
            }
        }
    }

    /// <summary>A window in an area counts as the others.</summary>
    internal void VerifyCanOpen(Window window)
    {
        window.VerifyCanGo();

        if (window.NativeParent is not null && window.Owner is not null)
        {
            throw new InvalidOperationException($"{window} cannot have both an Owner and a NativeParent.");
        }

        if (window.Owner is { IsOpen: false } owner)
        {
            throw new InvalidOperationException($"{owner}, the owner of {window}, is not open.");
        }

        if (_opensLeft <= 0)
        {
            throw new InvalidOperationException($"{window} cannot be opened: others close, and open new ones again and again.");
        }
    }

    /// <summary>A window is open, and it or the one around its area is on the screen.</summary>
    internal void AddOpen(Window window)
    {
        _opensLeft--;
        _openVersion.Value = _openVersion.Peek() + 1;

        // One that comes from another place keeps its turn, because the one that was opened last closes first. But it comes after the one to which it belongs.
        var index = _open.Count;
        while (index > 0 && _open[index - 1] is var before && before.OpenedAt > window.OpenedAt && !ReferenceEquals(before, window.Owner) && !ReferenceEquals(before, window.InnerPlace?.Around))
        {
            index--;
        }

        _open.Insert(index, window);
    }

    internal void RemoveOpen(Window window)
    {
        if (_open.Remove(window))
        {
            _openVersion.Value = _openVersion.Peek() + 1;
        }
    }

    /// <summary>Takes a window from the screen without closing it. It opens somewhere else at once.</summary>
    internal void TakeFromScreen(Window window)
    {
        var view = window.View;
        try
        {
            LeaveScreen(window);
        }
        finally
        {
            if (view is not null)
            {
                Drop(view);
            }

            UpdateBlocked();
        }
    }

    /// <summary>Closes the other side of a window. When the system has never seen it, it never will.</summary>
    private void Drop(WindowView view)
    {
        if (ReferenceEquals(_waiting, view))
        {
            _waiting = null;
        }

        view.Close();
    }

    /// <summary>Ends the application after its last window. The function that creates the first one can open and close others before.</summary>
    private void EndWhenEmpty()
    {
        if (_windows.Count == 0 && _closing == 0 && (Loop.HasFirstWindow || _isShuttingDown))
        {
            Loop.End();
        }
    }

    private void CloseView(WindowView view)
    {
        Drop(view);
        if (--_goingViews == 0 && _waiting is { } waiting)
        {
            _waiting = null;
            _windowLoop.Post(waiting.Create);
        }
    }

    /// <summary>Takes the visuals out of a window of the system. The caller closes its other side.</summary>
    private void LeaveScreen(Window window)
    {
        _windows.Remove(window);
        RemoveOpen(window);
        if (ReferenceEquals(window, LastActive))
        {
            LastActive = null;
        }

        _leavingWindows.Add(window);
        _changes++;
        WindowClosing?.Invoke(window);
        try
        {
            window.Leave();
        }
        finally
        {
            _leavingWindows.Remove(window);
        }
    }

    /// <summary>Finds the window in which something runs because of a person.</summary>
    internal Window? FindActing()
        => _windows.Find(static window => window.PersonActedAt is not null) ?? _leavingWindows.Find(static window => window.PersonActedAt is not null);

    /// <summary>Closes all windows and ends the application. The first error of a window comes out when all have closed.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void Shutdown()
    {
        Dispatcher.VerifyAccess();
        _isShuttingDown = true;
        ExceptionDispatchInfo? error = null;
        var opensLeft = _opensLeft;
        _opensLeft ??= MaxOpensAtEnd;
        try
        {
            while (_windows.FindLast(static window => !window.IsClosing && !window.HasToClose) is { } window)
            {
                try
                {
                    Remove(window);
                }
                catch (Exception exception)
                {
                    error ??= ExceptionDispatchInfo.Capture(exception);
                }
            }
        }
        finally
        {
            // One can begin in another one, which counts on.
            _opensLeft = opensLeft is null ? null : _opensLeft;
        }

        if (_windows.Count == 0)
        {
            // Else a window is on its way in or out, and the application ends with it.
            Loop.End();
        }

        error?.Throw();
    }

    internal void Remove(Window window)
    {
        if (window.IsOpening || window.IsMoving)
        {
            window.HasToClose = true;
            return;
        }

        if (!window.IsOpen || window.IsClosing)
        {
            return;
        }

        // A visual that leaves can close other windows, or fail. The window goes in each case, and the first error comes at the end.
        window.IsClosing = true;
        _closing++;
        var view = window.View;
        _goingViews += view is null ? 0 : 1;
        var error = RemoveOwned(window);
        try
        {
            if (window.InnerPlace is { } place)
            {
                place.Remove();
            }
            else
            {
                LeaveScreen(window);
            }
        }
        catch (Exception exception)
        {
            error ??= ExceptionDispatchInfo.Capture(exception);
        }

        // What has left can have opened another one that belongs to it.
        var late = RemoveOwned(window);
        error ??= late;
        late = WindowArea.CloseIn(window);
        error ??= late;
        window.IsClosing = false;
        window.EndOpen();
        UpdateBlocked();
        if (view is not null)
        {
            CloseView(view);
        }

        try
        {
            window.TellClosed();
        }
        catch (Exception exception)
        {
            error ??= ExceptionDispatchInfo.Capture(exception);
        }

        _closing--;
        EndWhenEmpty();
        error?.Throw();
    }

    /// <summary>Puts a window that is not open into the place of an open one. The caller lets the old one leave.</summary>
    /// <remarks>When the new window fails, nothing has changed.</remarks>
    internal void Replace(Window old, Window window)
    {
        if (window.IsOpen || old.IsOpening || old.IsClosing || window.NativeParent != old.NativeParent)
        {
            throw new InvalidOperationException($"{window} cannot take the place of {old} now.");
        }

        for (var owner = window.Owner; owner is not null && !ReferenceEquals(window.Owner, old); owner = owner.Owner)
        {
            if (ReferenceEquals(owner, old))
            {
                // That one would belong to the new window.
                throw new InvalidOperationException($"{window} cannot take the place of {old}, because it belongs to {window.Owner}, which belongs to that one.");
            }
        }

        window.IsOpening = true;
        window.BeginOpen();
        int index;
        try
        {
            _replacing = window;
            window.OpenInPlaceOf(old);
            index = _windows.IndexOf(old);
            if (index < 0)
            {
                // Code in the new window has closed the old one.
                window.Leave();
                throw new InvalidOperationException($"{old} was closed meanwhile.");
            }
        }
        catch
        {
            RemoveOwned(window);
            WindowArea.CloseIn(window);
            window.EndOpen();
            throw;
        }
        finally
        {
            _replacing = null;
            window.IsOpening = false;
        }

        WindowClosing?.Invoke(old);
        _windows[index] = window;
        _open[_open.IndexOf(old)] = window;
        _openVersion.Value = _openVersion.Peek() + 1;
        LastActive = ReferenceEquals(LastActive, old) ? window : LastActive;
        window.TakePlaceOf(old);
        if (ReferenceEquals(window.Owner, old))
        {
            window.ChangeOwner(old.Owner);
        }

        foreach (var other in _open)
        {
            if (ReferenceEquals(other.Owner, old))
            {
                other.ChangeOwner(window);
            }
        }

        UpdateBlocked();
    }

    /// <summary>A modal window has opened or closed, or another one has its owner now.</summary>
    private void UpdateBlocked()
    {
        foreach (var window in _windows)
        {
            window.UpdateBlocked();
        }
    }

    /// <summary>Closes the windows that belong to another one or stand in an area of it, the last one first.</summary>
    /// <returns>The first error.</returns>
    internal ExceptionDispatchInfo? RemoveOwned(Window window)
    {
        ExceptionDispatchInfo? error = null;

        // The application does not know those that are on their way to another place.
        Move?.CloseOwned(window);

        // Each one can open another one that belongs to the window too.
        var opensLeft = _opensLeft;
        _opensLeft ??= MaxOpensAtEnd;
        while (_open.FindLast(other => ReferenceEquals(other.BelongsTo, window) && other is { IsClosing: false, IsMoving: false }) is { } owned)
        {
            try
            {
                owned.IsOpening = false;
                Remove(owned);
            }
            catch (Exception exception)
            {
                error ??= ExceptionDispatchInfo.Capture(exception);
            }
        }

        _opensLeft = opensLeft is null ? null : _opensLeft;
        return error;
    }

    /// <summary>Runs what has changed, and gives the new pictures to the window thread.</summary>
    internal void Frame()
    {
        var isDone = false;
        try
        {
            Queue.Flush();
            var changes = _changes;
            for (var i = 0; i < _windows.Count; i++)
            {
                _windows[i].Frame();
            }

            // When a window was closed meanwhile, another one can have been left out.
            isDone = changes == _changes;
        }
        finally
        {
            if (!isDone)
            {
                // The windows after one that has failed still wait, and their queues do not ask a second time.
                Loop.RequestFrame();
            }
        }
    }

    internal RunQueue CreateQueue()
    {
        // The first layout of a list in a new window can need more than the 8 rounds of a queue: its size, the height of a row and the scroll bars follow each other.
        var queue = new RunQueue(Loop.RequestFrame) { MaxRounds = UILoop.MaxRounds };
        queue.LoopDetected += WarnOfLoop;
        return queue;
    }

    /// <summary>The user opens something with the application, or starts it again.</summary>
    internal void Open(in ActivationRequest request)
    {
        if ((LastActive ?? _windows.FirstOrDefault()) is { } window)
        {
            window.State &= ~WindowState.Hidden;
            window.Activate();
        }

        TellOpened(request);
    }

    private void TellOpened(ActivationRequest request)
    {
        if (_opened is { } opened)
        {
            opened(request);
        }
        else
        {
            (_requests ??= []).Add(request);
        }
    }

    internal void ChangeSettings(in SystemSettings settings)
    {
        var hadReducedMotion = PeekReducedMotion;
        _settings.Value = settings;
        UpdateTheme();
        UpdateMotions(hadReducedMotion);
    }

    private void UpdateMotions(bool hadReducedMotion)
    {
        if (PeekReducedMotion != hadReducedMotion)
        {
            // What moves now stops too, and what repeats runs again.
            foreach (var window in _windows)
            {
                window.EndLookFade();
                window.InvalidateScene();
            }
        }
    }

    /// <summary>Gets a number for a visual that comes into a window for the first time.</summary>
    internal int TakeNumber() => ++_lastNumber;

    /// <summary>Gives input of a program to a window. It takes the way of the input of a person, over the window thread, which finds what is under the pointer.</summary>
    /// <returns>A task that ends when the window thread has passed it on. The result is <see langword="false"/> when the window has closed before.</returns>
    internal Task<bool> SendInput(Window window, InputEvent input) => Send(window, view => view.Input(input with { IsFromProgram = true }));

    /// <summary>Gives a text of a program to a window, on the same way as <see cref="SendInput"/>. It goes to the visual with the keyboard.</summary>
    /// <returns>A task as that of <see cref="SendInput"/>.</returns>
    internal Task<bool> SendText(Window window, TextInputEvent input) => Send(window, view => view.TextInput(input with { IsFromProgram = true }));

    private Task<bool> Send(Window window, Action<WindowView> send)
    {
        var sent = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _windowLoop.Post(() =>
        {
            var view = window.View;
            if (view is not null)
            {
                send(view);
            }

            sent.SetResult(view is not null);
        });
        return sent.Task;
    }

    /// <summary>Waits until a window shows all that the UI thread has given to it until now. It does not wait for a window that is closed or that nobody can see.</summary>
    internal Task WaitForFrameAsync(Window window)
    {
        var shown = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _windowLoop.Post(() =>
        {
            if (window.View is { } view)
            {
                _windowLoop.TellWhenShown(view, shown.SetResult);
            }
            else
            {
                shown.SetResult();
            }
        });
        return shown.Task;
    }

    /// <summary>Asks the window thread whether something moves in a window without the UI thread.</summary>
    internal Task<bool> IsMovingAsync()
    {
        var answer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _windowLoop.Post(() => answer.SetResult(_windowLoop.IsMoving));
        return answer.Task;
    }

    internal void Announce(Window window, in SemanticAnnouncement announcement) => Announced?.Invoke(window, announcement);

    internal void OnSceneMade(Window window, Scene scene) => SceneIsMade?.Invoke(window, scene);

    internal void OnLeaving(Visual visual) => Leaving?.Invoke(visual);

    internal void EndTurn()
    {
        FrameClock.Update();
        SceneIsReady?.Invoke();
        foreach (var handler in Delegate.EnumerateInvocationList(TurnEnded))
        {
            try
            {
                handler();
            }
            catch (Exception exception) when (Report(exception))
            {
                // The others hear of the turn too.
            }
        }
    }

    /// <summary>Tells the application about an exception.</summary>
    /// <returns>Whether the application goes on.</returns>
    internal bool Report(Exception exception) => Report(exception, part: null);

    private bool Report(Exception exception, string? part)
    {
        Noticed?.Invoke(part, exception);
        if (Failed is not { } failed)
        {
            return false;
        }

        failed(exception);
        return true;
    }

    /// <summary>Tells the application about a part of a window that has failed, after the frame that runs now.</summary>
    internal void ReportPart(Exception exception, string part)
    {
        DebugOutput.WriteError($"{part} has failed. {exception}");
        Dispatcher.Post(() => Report(exception, part));
    }

    /// <summary>Tells a developer that the application does something that it should not.</summary>
    internal void Warn(string message)
    {
        DebugOutput.WriteWarning(message);
        Noticed?.Invoke(message, null);
    }

    private void WarnOfLoop(RunLoop loop) => Warn($"values change each other without an end. {loop}");

    /// <summary>The end on the UI thread, also after an exception.</summary>
    internal void Release()
    {
        // A window goes before its owner, which was open before it.
        for (var i = _windows.Count - 1; i >= 0; i--)
        {
            WindowClosing?.Invoke(_windows[i]);
            var layers = _windows[i].Layers;
            for (var j = layers.Count - 1; j >= 0; j--)
            {
                layers[j].CloseWindow();
            }

            _windows[i].View!.Close();
            _windows[i].Abandon();
        }

        foreach (var window in _open)
        {
            // Those in areas have nothing on the other side.
            window.Abandon();
        }

        _open.Clear();
        _windows.Clear();
        _timers?.Dispose();
        Ending?.Invoke();
        Ended?.Invoke();
        Texts.Dispose();
        Dispatcher.LoopDetected -= WarnOfLoop;
        t_current = null;
    }
}
