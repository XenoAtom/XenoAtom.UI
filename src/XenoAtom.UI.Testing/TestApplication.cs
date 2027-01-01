// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Mcp;
using XenoAtom.UI.Mcp.Agents;

namespace XenoAtom.UI.Testing;

/// <summary>An application in a test. It has no window on the screen, and runs on the thread of the test.</summary>
/// <remarks>
/// <code>
/// using var app = new TestApplication(() => new Window("Counter") { Content = new CounterView() });
/// app.Find(Role.Button, "Click").Press();
/// Assert.AreEqual("Clicked 1 times", app.Find(Role.Text).Name);
/// </code>
/// <para>
/// Each method that does something runs the application until it is quiet: nothing is posted, no timer is due, and layout and frame are done. So a test
/// never waits. The clock of the application stands still until <see cref="Advance"/> moves it.
/// </para>
/// <para>
/// A test does not use <see langword="await"/> while an application runs, because it would go on on another thread. <see cref="WaitUntil(Func{bool}, string?)"/>
/// waits for work of other threads.
/// </para>
/// </remarks>
public sealed class TestApplication : TestScope, IDisposable, ITestDriver
{
    // An application that still has something to do then will never end.
    private const int MaxTurns = 10_000;

    // How many turns of such an application are looked at, and how many of its changes the message has.
    private const int ExplainedTurns = 5;
    private const int MaxExplained = 40;

    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(5);

    // A motion that takes longer is one without an end.
    private static readonly TimeSpan s_longestMotion = TimeSpan.FromSeconds(10);

    private readonly int _threadId = Environment.CurrentManagedThreadId;
    private readonly TestClock _clock;
    private readonly TestPlatform _platform;
    private readonly TestThreads _threads;
    private readonly ITestRunner _runner;
    private readonly SynchronizationContext? _context;
    private readonly SecretWatch _secrets;
    private readonly AppInspector? _inspector;

    // An application in the catch of another exception has not failed because of it.
    private readonly nint _outerException = Marshal.GetExceptionPointers();
    private readonly TestRecorder? _recorder;
    private readonly string? _recordFolder;
    private readonly Action _turn;
    private bool _isDisposed;

    // The one of the test, which comes back at the end.

    // What the application has allocated. The code of a test can run in the one of the application and the other way around, and each byte counts once.
    private ThreadAllocations _allocated;
    private int _countDepth;
    private bool _isCounting;

    private static readonly (PhysicalKey Key, KeyModifiers Modifier)[] s_modifierKeys =
    [
        (PhysicalKey.ControlLeft, KeyModifiers.Control), (PhysicalKey.AltLeft, KeyModifiers.Alt), (PhysicalKey.ShiftLeft, KeyModifiers.Shift), (PhysicalKey.SystemLeft, KeyModifiers.System),
        (PhysicalKey.AltRight, KeyModifiers.AltGr),
    ];

    private (NodeRef Window, PointF64 Place)? _pointer;
    private PointerButtons _heldButtons;
    private KeyModifiers _heldKeys;

    /// <summary>Starts an application, and draws its first frame.</summary>
    /// <param name="create">Creates the window.</param>
    /// <exception cref="ArgumentNullException"><paramref name="create"/> is <see langword="null"/>.</exception>
    public TestApplication(Func<Window> create) : this(create, new TestOptions())
    {
    }

    /// <summary>Starts an application on a display with another scale, and draws its first frame.</summary>
    /// <param name="create">Creates the window.</param>
    /// <param name="scale">The pixels in one unit.</param>
    /// <exception cref="ArgumentNullException"><paramref name="create"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="scale"/> is not a positive number.</exception>
    public TestApplication(Func<Window> create, double scale) : this(create, CreateOptions(scale))
    {
    }

    /// <summary>Starts an application with options, and draws its first frame.</summary>
    /// <param name="create">Creates the window.</param>
    /// <param name="options">How it runs.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public TestApplication(Func<Window> create, TestOptions options)
    {
        ArgumentNullException.ThrowIfNull(create);
        ArgumentNullException.ThrowIfNull(options);
        _clock = new TestClock { Start = options.Start };
        _platform = new TestPlatform(options, _clock);
        System = new TestSystem(this, _platform);
        var outer = SynchronizationContext.Current;
        Window? window = null;
        var info = new ApplicationInfo { TimeProvider = _clock, ShowsFailedParts = options.ShowsFailedParts, KeyboardStyle = options.KeyboardStyle, Culture = options.Culture, IsStill = !options.HasMotion };
        Func<Window> createWindow = () =>
        {
            if (options.WaitsForImages && window is null)
            {
                // The pictures of two runs are then the same. Hot reload creates the window again, and keeps the images.
                Application.Current.Images = new Controls.ImageCache(isInOrder: true);
            }

            return window = create();
        };
        _threads = options.Threads;
        _runner = _threads == TestThreads.Two ? new TwoThreadRunner(_platform, info, createWindow) : new OneThreadRunner(_platform, info, createWindow);
        _clock.TimerSet = due =>
        {
            if (due == TimeSpan.Zero)
            {
                // Nobody would look after it.
                _runner.Wake();
            }
        };
        _turn = _runner.Turn;
        Window = window!;
        try
        {
            // The runner has set the context by which an await in the application comes back to it. An await in the test would wait there forever.
            _context = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(outer);
            Application = Application.Current;
            _secrets = new SecretWatch(Application);
            _inspector = Inspector;
            _recordFolder = options.RecordFolder;
            _recorder = new TestRecorder(this, _platform, _clock, options.RecordsChanges);
            Turn();
            // The contract checks allocations and collection after removal. A file read in flight can affect both.
            if (options.WaitsForImages)
            {
                WaitForImages();
            }
        }
        catch
        {
            // The test has done nothing yet, so there is nothing to record.
            _recordFolder = null;
            Dispose();
            throw;
        }
    }

    /// <summary>Gets the application.</summary>
    public Application Application { get; }

    /// <summary>Gets the first window. <see cref="FindWindow(string)"/> finds others.</summary>
    public Window Window { get; }

    /// <summary>Gets the settings of the system, which a test can change.</summary>
    public TestSystem System { get; }

    /// <summary>Gets what looks into the application, such as its trees with all nodes.</summary>
    /// <exception cref="InvalidOperationException">The application has ended.</exception>
    public AppInspector Inspector => AppInspector.Get(Application);

    /// <summary>Gets whether the application goes on. It ends with its last window.</summary>
    public bool IsRunning => _runner.IsRunning;

    /// <summary>Gets the number of frames that were shown until now. An application with nothing to do shows none.</summary>
    public int FrameCount => _platform.FrameCount;

    /// <summary>Gets the picture that the pointer has now. Outside of all windows it is <see cref="CursorShape.Default"/>.</summary>
    public CursorShape Cursor => _platform.Cursor;

    private protected override ITestDriver Driver => this;

    internal override string? Description => null;

    internal TestPlatform Platform => _platform;

    internal TimeSpan Now => _clock.Now;

    /// <summary>Gets when the next timer runs, or <see langword="null"/> when there is none.</summary>
    internal TimeSpan? NextTimer => _clock.NextTimer;

    /// <summary>Gets or sets whether the test goes on while the window thread still works, to find races. What looks at a window waits for its thread.</summary>
    internal bool IsRestless
    {
        get => _runner.IsRestless;
        set => _runner.IsRestless = value;
    }

    private TestWindow OnlyWindow => new(this, title: null);

    /// <summary>Starts an application whose window has only one control in it.</summary>
    /// <param name="content">The control. Create it on the thread of the test.</param>
    /// <returns>The application.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="content"/> is <see langword="null"/>.</exception>
    public static TestApplication Show(Visual content) => Show(content, new TestOptions());

    /// <summary>Shows one visual in a window, with options for how the application runs.</summary>
    /// <param name="content">The visual.</param>
    /// <param name="options">The options, such as <see cref="TestOptions.HasMotion"/>.</param>
    /// <returns>The application.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static TestApplication Show(Visual content, TestOptions options)
    {
        ArgumentNullException.ThrowIfNull(content);
        return new TestApplication(() => new Window("Test") { Content = content }, options);
    }

    /// <summary>Uses an application at random, as a person does who tries everything, and looks for what is wrong in each application.</summary>
    /// <param name="create">Creates the window, each time with a new model. Give it one without real files or a real network.</param>
    /// <param name="seed">Chooses the actions. The same number gives the same ones.</param>
    /// <param name="actions">The number of actions.</param>
    /// <remarks>
    /// It clicks, drags, scrolls, writes, presses keys, acts as a screen reader, changes the window and lets time go by. After it, no exception has come, the
    /// application rests, the layout and the picture are those of a new window, and Tab has only gone to what can be seen. When something fails, the message
    /// has a short list of actions that still shows it: none of them can be left out.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="create"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="actions"/> is negative.</exception>
    /// <exception cref="TestFailedException">Something is wrong. The inner exception is the first one.</exception>
    public static void Explore(Func<Window> create, int seed, int actions) => Explore(create, seed, actions, new TestOptions { HasMotion = true });

    /// <summary>Uses an application at random, with options for how it runs.</summary>
    /// <param name="create">Creates the window, each time with a new model. Give it one without real files or a real network.</param>
    /// <param name="seed">Chooses the actions. The same number gives the same ones.</param>
    /// <param name="actions">The number of actions.</param>
    /// <param name="options">How it runs. With <see cref="TestOptions.RecordFolder"/>, the short list leaves a record.</param>
    /// <inheritdoc cref="Explore(Func{Window}, int, int)" path="/remarks"/>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="actions"/> is negative.</exception>
    /// <exception cref="TestFailedException">Something is wrong. The inner exception is the first one.</exception>
    public static void Explore(Func<Window> create, int seed, int actions, TestOptions options)
    {
        ArgumentNullException.ThrowIfNull(create);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentOutOfRangeException.ThrowIfNegative(actions);
        Explorer.Run(create, options, seed, actions, looksAtFocus: true);
    }

    /// <summary>Finds the only window with a title.</summary>
    /// <param name="title">The title, or the <see cref="Visual.Name"/> when the window has one.</param>
    /// <returns>The window.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="title"/> is <see langword="null"/>.</exception>
    /// <exception cref="TestFailedException">There is none, or more than one. The message has the titles of all windows.</exception>
    public TestWindow FindWindow(string title)
    {
        ArgumentNullException.ThrowIfNull(title);
        var window = new TestWindow(this, title);
        window.Verify();
        return window;
    }

    /// <summary>Gets whether a turn also waits for what the library itself does on another thread, such as a sort of very many items. Random actions then go the same way each time.</summary>
    internal bool WaitsForOtherWork { get; init; }

    /// <summary>Runs the application until nothing is left to do. Call it after a test has changed a value itself.</summary>
    /// <remarks>It does not wait for later timers, for the next frame of something that moves, or for work of other threads.</remarks>
    /// <exception cref="TestFailedException">The application always finds something to do.</exception>
    public void Turn()
    {
        VerifyThread();
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        if (!_runner.IsRunning)
        {
            // The code of the test has closed the last window. What this has posted still runs.
            RunAsApplication(_runner.Turn);
            return;
        }

        var before = BeginCount();
        IDisposable? listening = null;
        try
        {
            var (turns, known) = (0, 0L);
            do
            {
                if (++turns == MaxTurns - ExplainedTurns)
                {
                    // Somebody else can listen already.
                    listening = Inspector.Changes.Listen();
                    known = Inspector.Changes.GetEntries() is [.., var last] ? last.Number : 0;
                }
                else if (turns > MaxTurns)
                {
                    var changes = Inspector.Changes.GetEntries(known);
                    throw new TestFailedException(string.Create(CultureInfo.InvariantCulture, $"The application is not quiet after {MaxTurns} turns: in each one it posts something, sets a timer for now, or changes a value that asks for a frame.\n{(changes.IsEmpty ? "No value has changed in the last turns." : $"The last changes:\n{ChangeLog.Write([.. changes.TakeLast(MaxExplained)])}")}"));
                }

                _clock.RunDueTimers();
                RunAsApplication(_turn);
            }
            while (_runner.IsRunning && (_runner.HasWork || _clock.HasDueTimer || HasWaitedForOtherWork()));
        }
        finally
        {
            listening?.Dispose();
            EndCount(before);
        }
    }

    /// <summary>Waits for what the library itself does on another thread, if it has to.</summary>
    /// <returns>Whether there can be something to do now.</returns>
    private bool HasWaitedForOtherWork()
    {
        if (!WaitsForOtherWork || Application.Loop.OtherWork == 0)
        {
            return false;
        }

        _runner.WaitForWork(s_patience);
        return true;
    }

    /// <summary>Runs code as the application does, and then the application until it is quiet: an <see langword="await"/> in the code comes back to it.</summary>
    /// <param name="action">The code. A test needs this only when it calls an asynchronous method of a model or a control itself.</param>
    /// <exception cref="ArgumentNullException"><paramref name="action"/> is <see langword="null"/>.</exception>
    public void Run(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        VerifyThread();
        Record("run code of the test");
        var before = BeginCount();
        try
        {
            RunAsApplication(action);
        }
        finally
        {
            EndCount(before);
        }

        Turn();
    }

    /// <summary>Moves the clock of the application.</summary>
    /// <param name="time">How far. The test does not take this time.</param>
    /// <remarks>
    /// It goes from one timer and one frame to the next, in their order, and the application is quiet after each. The display shows 60 frames in a second
    /// of this clock, when the application asks for them.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="time"/> is negative.</exception>
    public void Advance(TimeSpan time)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(time, TimeSpan.Zero);
        Record(string.Create(CultureInfo.InvariantCulture, $"move the clock by {time.TotalMilliseconds} ms"));
        Turn();
        var end = _clock.Now + time;
        while (IsRunning && GetNextDeadline() is { } next && next <= end)
        {
            // A timer can call this method too.
            MoveClock(next);
            Turn();
        }

        // Another thread can have set a timer meanwhile.
        MoveClock(end);
        Turn();
    }

    /// <summary>Moves the clock of the application until everything that moves or fades has arrived. When nothing moves, the clock stands still.</summary>
    /// <remarks>
    /// Timers that are due until then run too. What repeats, such as a <see cref="Pulse"/> or a progress bar that waits, never ends and does not count. Use <see cref="Advance"/> to look at something on
    /// its way.
    /// </remarks>
    /// <exception cref="TestFailedException">Something still moves after 10 seconds.</exception>
    public void FinishMotion()
    {
        Turn();
        var end = _clock.Now + s_longestMotion;
        while (IsRunning && _platform.IsAnythingMoving && _platform.NextFrame is { } next)
        {
            if (next > end)
            {
                throw new TestFailedException(string.Create(CultureInfo.InvariantCulture, $"Something still moves after {s_longestMotion.TotalSeconds} seconds. Does a function read {nameof(Clock)}.{nameof(Clock.Seconds)}? It never ends. Use {nameof(Advance)} for it."));
            }

            Advance(next - _clock.Now);
        }
    }

    /// <summary>Waits for file images to have enough pixels for their current place. Avoid an extra turn when nothing loads, so the idle check can detect a stray frame.</summary>
    internal void WaitForImages()
    {
        if (!Ready(Window))
        {
            WaitUntil(() => Ready(Window));
        }

        bool Ready(Visual visual)
        {
            // An image that nobody sees does not load, such as one in a tile that waits to be used again
            if (!visual.IsEffectivelyVisible)
            {
                return true;
            }

            if (visual is Controls.Image { Path: not null, Source: null, Error: null } image
                && image.Loaded?.IsEnoughFor(image.Fit, new SizeF64(image.Size.Width * Window.Scale, image.Size.Height * Window.Scale)) != true)
            {
                return false;
            }

            foreach (var child in visual.UntrackedChildren)
            {
                if (!Ready(child))
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>Waits for work of other threads, at most 5 seconds of real time.</summary>
    /// <param name="condition">What has to become true.</param>
    /// <param name="text">The compiler writes the text of <paramref name="condition"/> here, for the message.</param>
    /// <remarks>
    /// It sleeps until something is posted to the application, so it takes no longer than the work. The clock of the application stands still. A fake
    /// service that returns the task of a <see cref="TaskCompletionSource"/> is better: it needs no waiting.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="condition"/> is <see langword="null"/>.</exception>
    /// <exception cref="TestFailedException">It did not become true.</exception>
    public void WaitUntil(Func<bool> condition, [CallerArgumentExpression(nameof(condition))] string? text = null) => WaitUntil(condition, s_patience, text);

    /// <summary>Waits for work of other threads.</summary>
    /// <param name="condition">What has to become true.</param>
    /// <param name="timeout">How long to wait at most, in real time.</param>
    /// <param name="text">The compiler writes the text of <paramref name="condition"/> here, for the message.</param>
    /// <exception cref="ArgumentNullException"><paramref name="condition"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="timeout"/> is negative.</exception>
    /// <exception cref="TestFailedException">It did not become true.</exception>
    public void WaitUntil(Func<bool> condition, TimeSpan timeout, [CallerArgumentExpression(nameof(condition))] string? text = null)
    {
        ArgumentNullException.ThrowIfNull(condition);
        ArgumentOutOfRangeException.ThrowIfLessThan(timeout, TimeSpan.Zero);
        var start = Stopwatch.GetTimestamp();
        var (loop, takesLiveAtOnce) = (Application.Loop, Application.Loop.TakesLiveAtOnce);
        loop.TakesLiveAtOnce = true;
        try
        {
            while (true)
            {
                Turn();
                if (condition())
                {
                    return;
                }

                var rest = timeout - Stopwatch.GetElapsedTime(start);
                if (rest <= TimeSpan.Zero)
                {
                    var loading = IsRunning ? LoadingValues.Find(Application) : [];
                    var waits = loading.Count == 0 ? "" : $"\nThese still load:{string.Concat(loading.Select(static value => $"\n  {value}"))}";
                    var tree = IsRunning ? $"The tree:\n{NodeQuery.WriteTree(this, scope: default, SnapshotTree.Semantic)}" : "The application has ended.";
                    throw new TestFailedException(string.Create(CultureInfo.InvariantCulture, $"This was not true after {timeout.TotalSeconds} seconds: {text}{waits}\n{tree}"));
                }

                _runner.WaitForWork(rest);
            }
        }
        finally
        {
            loop.TakesLiveAtOnce = takesLiveAtOnce;
        }
    }

    /// <summary>Moves the pointer. It works while one window is open, as all methods here that have a place.</summary>
    /// <param name="position">The place in the window.</param>
    /// <exception cref="TestFailedException">There is no window, or more than one.</exception>
    public void MovePointer(PointF64 position) => ((ITestDriver)this).MovePointer(OnlyWindow.GetTarget(), position);

    /// <summary>Presses the left button of the pointer where it is, and holds it. Moves are a drag then, until <see cref="PointerUp()"/>.</summary>
    /// <exception cref="TestFailedException">Nothing has moved the pointer to a window yet.</exception>
    public void PointerDown() => PointerDown(PointerButton.Left);

    /// <summary>Presses a button of the pointer where it is, and holds it.</summary>
    /// <param name="button">The button.</param>
    /// <exception cref="TestFailedException">Nothing has moved the pointer to a window yet.</exception>
    public void PointerDown(PointerButton button)
    {
        var (window, place) = _pointer ?? throw new TestFailedException("Move the pointer to a window first.");
        _heldButtons |= AgentTurn.GetFlag(button);
        SendPointer(window, InputEventKind.PointerPressed, place, button);
    }

    /// <summary>Lets the left button go where the pointer is.</summary>
    /// <exception cref="TestFailedException">The button is not down.</exception>
    public void PointerUp() => PointerUp(PointerButton.Left);

    /// <summary>Lets a button go where the pointer is.</summary>
    /// <param name="button">The button.</param>
    /// <exception cref="TestFailedException">The button is not down.</exception>
    public void PointerUp(PointerButton button)
    {
        var flag = AgentTurn.GetFlag(button);
        if ((_heldButtons & flag) == 0 || _pointer is not var (window, place))
        {
            throw new TestFailedException($"The {button} button is not down.");
        }

        _heldButtons &= ~flag;
        SendPointer(window, InputEventKind.PointerReleased, place, button);
    }

    /// <summary>Holds modifier keys down from now on, for clicks, drags and other keys, and lets go of those that it does not name.</summary>
    /// <param name="modifiers">The keys. <see cref="KeyModifiers.None"/> lets all go.</param>
    /// <exception cref="TestFailedException">No window can get a key.</exception>
    public void HoldKeys(KeyModifiers modifiers)
    {
        foreach (var (key, modifier) in s_modifierKeys)
        {
            if (((_heldKeys ^ modifiers) & modifier) != 0)
            {
                var isDown = (modifiers & modifier) != 0;
                _heldKeys ^= modifier;
                Send(new InputEvent { Kind = isDown ? InputEventKind.KeyDown : InputEventKind.KeyUp, PhysicalKey = key, Modifiers = _heldKeys });
            }
        }
    }

    /// <summary>Moves the pointer out of the window.</summary>
    /// <exception cref="TestFailedException">There is no window, or more than one.</exception>
    public void LeavePointer() => Send(new InputEvent { Kind = InputEventKind.PointerLeft });

    /// <summary>Presses a key and lets it go. It goes to the only window, or to the active one of several.</summary>
    /// <param name="key">The key.</param>
    /// <exception cref="TestFailedException">There is no window, or none of several is active.</exception>
    public void PressKey(Key key) => PressKey(key, KeyModifiers.None);

    /// <summary>Presses a key together with others, and lets it go. It goes to the only window, or to the active one of several.</summary>
    /// <param name="key">The key.</param>
    /// <param name="modifiers">The keys that are held.</param>
    /// <exception cref="TestFailedException">There is no window, or none of several is active.</exception>
    public void PressKey(Key key, KeyModifiers modifiers)
    {
        modifiers |= _heldKeys;
        Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = key, Modifiers = modifiers });

        // The key can have closed the window. Then it goes up in another one, or nowhere.
        if (IsRunning && GetKeyWindow() is { } window)
        {
            Send(window, new InputEvent { Kind = InputEventKind.KeyUp, Key = key, Modifiers = modifiers });
        }
    }

    /// <summary>
    /// Gives an event to the window, as the window system does. With several windows a key goes to the active one, and an event with a place needs
    /// <see cref="TestNode"/>.
    /// </summary>
    /// <param name="input">The event. Without a time it gets the one of the clock.</param>
    /// <exception cref="TestFailedException">There is no window for it.</exception>
    public void Send(in InputEvent input)
    {
        SyncWindows();
        var isKey = input.Kind is InputEventKind.KeyDown or InputEventKind.KeyUp;
        var window = isKey ? GetKeyWindow() ?? throw CreateNoKeyWindow() : FindPlatformWindow(OnlyWindow.GetTarget());
        Send(window, input);
    }

    /// <summary>
    /// Gets where the text goes that the user writes, as the control with the keyboard has told the system. It is <see langword="null"/> when no control takes
    /// text.
    /// </summary>
    public TextInputRequest? TextInput => GetKeyWindow()?.TextInput;

    /// <summary>Writes a text with the keyboard, one character after the other.</summary>
    /// <param name="text">The text, without new lines and tabs: these are keys. A letter without a key of its own comes alone, as from an input method.</param>
    /// <remarks>When a key itself moves the keyboard to a control that takes no text, its character goes nowhere.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    /// <exception cref="TestFailedException">No control takes text now, or the text has a character that is a key.</exception>
    public void Type(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Any(char.IsControl))
        {
            // The text can be for a secret, so it is not told.
            throw new TestFailedException("The text has a character such as a new line or a tab. Press Enter or Tab as a key, or use Fill.");
        }

        var characters = StringInfo.GetTextElementEnumerator(text);
        while (characters.MoveNext())
        {
            var character = characters.GetTextElement();
            var (key, modifiers) = TypedKey.Find(character);
            var commit = new TextInputEvent { Kind = TextInputEventKind.Commit, Text = character, Caret = character.Length };
            if (key == Key.None)
            {
                Send(commit);
                continue;
            }

            _ = FindTextWindow();
            Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = key, Modifiers = modifiers });
            if (IsRunning && TextInput is not null)
            {
                Send(commit);
            }

            if (IsRunning && GetKeyWindow() is { } window)
            {
                Send(window, new InputEvent { Kind = InputEventKind.KeyUp, Key = key, Modifiers = modifiers });
            }
        }
    }

    /// <summary>Gives a text to the window with the keyboard, as an input method does. <see cref="Type"/> is for usual letters.</summary>
    /// <param name="text">The event. Without a time it gets the one of the clock.</param>
    /// <exception cref="TestFailedException">No control takes text now, so the system would send none.</exception>
    public void Send(in TextInputEvent text)
    {
        var window = FindTextWindow();
        if (!_isCounting)
        {
            _recorder?.Add(text);
        }

        _platform.Send(window, text.Time == default ? text with { Time = _clock.Now } : text);
        Turn();
    }

    private TestPlatform.PlatformWindow FindTextWindow()
    {
        Turn();
        SyncWindows();
        var window = GetKeyWindow() ?? throw CreateNoKeyWindow();
        return window.TextInput is not null
            ? window
            : throw new TestFailedException($"Nobody can write now: the control with the keyboard takes no text. The tree:\n{NodeQuery.WriteTree(this, scope: default, SnapshotTree.Semantic)}");
    }

    /// <summary>Changes the size of the window, as a user does. It works while one window is open.</summary>
    /// <param name="size">The new size.</param>
    /// <exception cref="TestFailedException">There is no window, or more than one.</exception>
    public void Resize(SizeF64 size) => OnlyWindow.Resize(size);

    /// <summary>Moves the window to a display with another scale. It works while one window is open.</summary>
    /// <param name="scale">The pixels in one unit.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="scale"/> is not a positive number.</exception>
    /// <exception cref="TestFailedException">There is no window, or more than one.</exception>
    public void SetScale(double scale) => OnlyWindow.SetScale(scale);

    /// <summary>
    /// Tells the window how it is shown, as the system does: whether it has the keyboard, is hidden or covered. It works while one window is open.
    /// </summary>
    /// <param name="state">All that is true now.</param>
    /// <exception cref="TestFailedException">There is no window, or more than one.</exception>
    public void ChangeState(WindowState state) => OnlyWindow.ChangeState(state);

    /// <summary>Gives the window the keyboard, as a user does. It works while one window is open.</summary>
    /// <exception cref="TestFailedException">There is no window, or more than one.</exception>
    public void Activate() => OnlyWindow.Activate();

    /// <summary>Closes the window, as a user does. The application can say no. It works while one window is open.</summary>
    /// <exception cref="TestFailedException">There is no window, or more than one.</exception>
    public void RequestClose() => OnlyWindow.RequestClose();

    /// <summary>
    /// Draws what the window shows now, without a GPU. A secret is covered, see <see cref="CaptureOptions.ShowSecrets"/>. It works while one window is open.
    /// </summary>
    /// <returns>The picture, in pixels of the display.</returns>
    /// <exception cref="TestFailedException">There is no window, or more than one.</exception>
    public Bitmap Capture() => OnlyWindow.Capture();

    /// <summary>Draws a part of the window, without a GPU. It works while one window is open.</summary>
    /// <param name="region">The part, in units of the window.</param>
    /// <returns>The picture, in pixels of the display.</returns>
    /// <exception cref="ArgumentException">The region makes no sense.</exception>
    /// <exception cref="TestFailedException">There is no window, more than one, or nothing to see.</exception>
    public Bitmap Capture(RectF64 region) => OnlyWindow.Capture(region);

    /// <summary>Draws the window with options, without a GPU. It works while one window is open.</summary>
    /// <param name="options">The scale, the part and the masks.</param>
    /// <returns>The picture.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">A number of the options makes no sense, or the picture would be too large.</exception>
    /// <exception cref="TestFailedException">There is no window, more than one, or nothing to see.</exception>
    public Bitmap Capture(CaptureOptions options) => OnlyWindow.Capture(options);

    /// <summary>Counts the bytes that the application allocates for something that a user does again and again.</summary>
    /// <param name="action">What the user does. It runs until it has allocated nothing for 8 times, or 64 times.</param>
    /// <returns>
    /// The bytes that both parts have allocated: events, handlers and layout of the UI thread, and the frames of the window thread. When it is not nothing, it
    /// is the smallest number of the last runs that is not 0.
    /// </returns>
    /// <remarks>
    /// What the test itself allocates does not count. An action of a screen reader such as <see cref="TestNode.Press"/> cannot be counted, because it looks
    /// into the application first: use the pointer, a key or <see cref="Run"/>, and look for a <see cref="TestNode"/> before.
    /// <para>
    /// Set two properties in the project of the tests to <c>false</c>. With <c>ConcurrentGarbageCollection</c>, a collection in the background changes
    /// the counter of .NET. With <c>TieredCompilation</c>, a method is compiled quickly at first, and such code allocates more.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="action"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The action uses one of a screen reader.</exception>
    public long Allocations(Action action) => CountAllocations(action).Total;

    /// <summary>Counts the bytes as <see cref="Allocations"/> does, and says which thread has allocated them.</summary>
    /// <param name="action">What the user does.</param>
    /// <returns>The bytes of each thread.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="action"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">
    /// The application does not run with <see cref="TestThreads.Two"/>, or the action uses one of a screen reader.
    /// </exception>
    public ThreadAllocations AllocationsByThread(Action action)
        => _threads == TestThreads.Two
            ? CountAllocations(action)
            : throw new InvalidOperationException($"This application has one thread. Set {nameof(TestOptions)}.{nameof(TestOptions.Threads)} to {nameof(TestThreads)}.{nameof(TestThreads.Two)}.");

    /// <summary>Counts what the application does for an action, in all windows that are open after it.</summary>
    /// <param name="action">What the user does. It runs once.</param>
    /// <returns>The counts.</returns>
    /// <remarks>
    /// <code>
    /// Assert.AreEqual(1, app.CountWork(() => button.Hover()).RecordedGroups);
    /// </code>
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="action"/> is <see langword="null"/>.</exception>
    public WorkCount CountWork(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        Turn();

        var log = Inspector.Frames;
        using var listener = log.Listen();

        // A window that closes and opens again gets another recorder, and its counts start again. After a hot reload it is the same one in another window.
        var before = Application.SystemWindows.ToDictionary(static window => window.Frames!, Read);
        action();
        Turn();
        var work = default(WorkCount);
        foreach (var window in Application.SystemWindows)
        {
            var (start, end) = (before.GetValueOrDefault(window.Frames!), Read(window));
            work = new WorkCount
            {
                Scenes = work.Scenes + end.Scenes - start.Scenes,
                Frames = work.Frames + end.Frames - start.Frames,
                Rounds = work.Rounds + end.Rounds - start.Rounds,
                Measured = work.Measured + end.Measured - start.Measured,
                Arranged = work.Arranged + end.Arranged - start.Arranged,
                RecordedGroups = work.RecordedGroups + end.RecordedGroups - start.RecordedGroups,
                ReusedGroups = work.ReusedGroups + end.ReusedGroups - start.ReusedGroups,
                DrawnPixels = work.DrawnPixels + end.DrawnPixels - start.DrawnPixels,
            };
        }

        return work;

        WorkCount Read(Window window)
        {
            var statistics = log.GetStatistics(window, TimeSpan.MaxValue);
            return new WorkCount
            {
                Scenes = (int)statistics.AllScenes,
                Frames = FindPlatformWindow(Inspector.GetNode(window)).FrameCount,
                Rounds = statistics.AllUpdates.Rounds,
                Measured = statistics.AllUpdates.Measured,
                Arranged = statistics.AllUpdates.Arranged,
                RecordedGroups = statistics.AllUpdates.RecordedGroups,
                ReusedGroups = statistics.AllUpdates.ReusedGroups,
                DrawnPixels = statistics.AllDrawings.DrawnPixels,
            };
        }
    }

    /// <summary>Verifies that nothing keeps an object in memory, such as a window after it was closed.</summary>
    /// <param name="reference">
    /// The object. It cannot be the first window, because <see cref="Window"/> keeps it. Create it and this reference in a method of its own with
    /// <see cref="MethodImplOptions.NoInlining"/>, because a local variable of the test keeps it too.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="reference"/> is <see langword="null"/>.</exception>
    /// <exception cref="TestFailedException">The object is still there.</exception>
    public void ExpectCollected(WeakReference reference)
    {
        ArgumentNullException.ThrowIfNull(reference);
        Turn();

        // A finalizer can hold on to it until the next collection.
        for (var i = 0; i < 3 && reference.IsAlive; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        if (reference.Target is { } target)
        {
            throw new TestFailedException($"{target} is still in memory: something that lives longer has a reference to it, such as a handler of an event or a value of the application.");
        }
    }

    /// <summary>Ends the application.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the one of the application.</exception>
    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        // Another thread could end only a half of it. So it goes on, and its own thread can still end it.
        VerifyThread();
        SaveRecordOfFailure();
        _isDisposed = true;
        _recorder?.Dispose();

        // The application ends as it runs, and takes its context away itself.
        var outer = Enter();
        try
        {
            _runner.Dispose();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(outer);
        }
    }

    /// <summary>
    /// Writes a record of what the test has done, and of what is there now: the last actions, the trees, a picture of each window and, with
    /// <see cref="TestOptions.RecordsChanges"/>, the change log. What is secret is not in it.
    /// </summary>
    /// <param name="folder">The folder with all records.</param>
    /// <returns>The new folder of this record. It has a file <c>record.md</c> that names the others.</returns>
    /// <remarks>A test that fails does this itself when <see cref="TestOptions.RecordFolder"/> is set.</remarks>
    /// <exception cref="ArgumentException"><paramref name="folder"/> is <see langword="null"/> or empty.</exception>
    /// <exception cref="IOException">The folder cannot be written.</exception>
    /// <exception cref="ObjectDisposedException">The application is disposed.</exception>
    public string SaveRecord(string folder)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        VerifyThread();
        return _recorder!.Write(folder, "The test has asked for it.");
    }

    /// <summary>Gets the last frame of a window, or <see langword="null"/> when something of a secret can be in it.</summary>
    /// <remarks>It makes no turn, so the answer is for this frame. A visual can also have become a secret since it was drawn.</remarks>
    internal Bitmap? CaptureFrame(TestPlatform.PlatformWindow window)
    {
        var hasSecret = window.HasSecret
            || (window.Window is { Application: not null } open && NodeQuery.Capture(this, Inspector.GetNode(open), SnapshotTree.Visual).Nodes.Any(static node => node.IsSecret));
        return hasSecret ? null : window.Capture();
    }

    internal override NodeRef GetTarget() => default;

    UISnapshot ITestDriver.Capture(in SnapshotOptions options)
    {
        VerifyThread();
        return Inspector.Capture(options);
    }

    Visual? ITestDriver.GetVisual(NodeRef target) => Inspector.GetVisual(target);

    NodeRef ITestDriver.GetPointerTarget(NodeRef window)
    {
        // The visuals under the pointer are around each other, and the inner one comes later in the tree.
        var over = default(NodeRef);
        foreach (var node in NodeQuery.Capture(this, window, SnapshotTree.Visual).Nodes)
        {
            if (Inspector.GetVisual(node.Target) is { IsHovered: true })
            {
                over = node.Target;
            }
        }

        return over;
    }

    bool ITestDriver.HasPointer(NodeRef target) => Inspector.GetVisual(target) is { IsHovered: true };

    bool ITestDriver.IsShown(NodeRef target) => Inspector.GetVisual(target) is { IsEffectivelyVisible: true };

    bool ITestDriver.IsEnabled(NodeRef target) => Inspector.GetVisual(target) is { IsEffectivelyEnabled: true };

    WindowState ITestDriver.GetState(NodeRef window) => FindPlatformWindow(window).State;

    WindowProgress ITestDriver.GetProgress(NodeRef window) => FindPlatformWindow(window).Progress;

    CellTexts? ITestDriver.GetCells(NodeRef target, CellRange range)
    {
        VerifyThread();
        ((ITestDriver)this).Turn();
        return Inspector.GetCells(target, range);
    }

    bool ITestDriver.Perform(NodeRef target, SemanticActions action, string? value)
    {
        var isDone = false;
        VerifyThread();
        if (_isCounting)
        {
            throw new InvalidOperationException($"{nameof(Allocations)} cannot count what {action} allocates. Use the pointer, a key or {nameof(Run)}.");
        }

        if (Inspector.GetVisual(target) is { } visual)
        {
            Record($"{action} {visual}{(value is null ? "" : SnapshotBuilder.IsSecret(visual) ? " with a secret" : $" with \"{value}\"")}");
        }

        RunAsApplication(() => isDone = Inspector.Perform(target, action, value, ActionOrigin.Test));
        Turn();
        return isDone;
    }

    bool ITestDriver.IsPointerDown => _heldButtons != 0;

    void ITestDriver.MovePointer(NodeRef window, PointF64 place) => SendPointer(window, InputEventKind.PointerMoved, place, PointerButton.None);

    void ITestDriver.MovePointerToText(NodeRef target, int index)
    {
        (NodeRef Window, PointF64? Place) found = default;
        RunAsApplication(() => found = Inspector.GetVisual(target) is { SystemWindow: { } window } visual ? (Inspector.GetNode(window), InspectedApp.FindCaretPlace(visual, index)) : default);
        SendPointer(found.Window, InputEventKind.PointerMoved, found.Place ?? throw new TestFailedException($"[{target}] shows no text that can be selected."), PointerButton.None);
    }

    void ITestDriver.Click(NodeRef window, PointF64 place, PointerButton button, int count)
    {
        var held = button == PointerButton.Right ? PointerButtons.Right : PointerButtons.Left;
        for (var i = 0; i < count; i++)
        {
            SendPointer(window, InputEventKind.PointerPressed, place, button, held);
            SendPointer(window, InputEventKind.PointerReleased, place, button);
        }
    }

    void ITestDriver.Drag(NodeRef window, PointF64 start, PointF64 end)
    {
        SendPointer(window, InputEventKind.PointerPressed, start, PointerButton.Left, PointerButtons.Left);

        // A person does not jump, and what starts a drag waits for a small way.
        for (var i = 1; i <= AgentTurn.UnseenSteps; i++)
        {
            var place = new PointF64(start.X + (end.X - start.X) * i / AgentTurn.UnseenSteps, start.Y + (end.Y - start.Y) * i / AgentTurn.UnseenSteps);
            SendPointer(window, InputEventKind.PointerMoved, place, PointerButton.None, PointerButtons.Left);
        }

        SendPointer(window, InputEventKind.PointerReleased, end, PointerButton.Left);
    }

    PointF64 ITestDriver.GetPlace(NodeRef window, NodeRef other, PointF64 place)
        => new(FindPlatformWindow(other).Left - FindPlatformWindow(window).Left + place.X, place.Y);

    void ITestDriver.Wheel(NodeRef window, PointF64 place, double x, double y)
        => Send(window, new InputEvent { Kind = InputEventKind.PointerScrolled, Position = place, HeldButtons = _heldButtons, Modifiers = _heldKeys, Scroll = new ScrollDelta(x, y) { Source = ScrollSource.Wheel } });

    void ITestDriver.Resize(NodeRef window, SizeF64 size)
    {
        var platformWindow = FindPlatformWindow(window);
        Record(string.Create(CultureInfo.InvariantCulture, $"resize a window to {size.Width},{size.Height}"));
        _platform.Do(() => platformWindow.Resize(size));
        Turn();
    }

    void ITestDriver.SetScale(NodeRef window, double scale)
    {
        var platformWindow = FindPlatformWindow(window);
        Record(string.Create(CultureInfo.InvariantCulture, $"scale a window by {scale}"));
        _platform.Do(() => platformWindow.SetScale(scale));
        Turn();
    }

    void ITestDriver.ChangeState(NodeRef window, WindowState state)
    {
        var platformWindow = FindPlatformWindow(window);
        Record($"the state of a window is {state}");
        _platform.Do(() => platformWindow.ChangeState(state));
        Turn();
    }

    void ITestDriver.Activate(NodeRef window)
    {
        var activate = FindPlatformWindow(window).Activate;
        Record("activate a window");
        _platform.Do(activate);
        Turn();
    }

    void ITestDriver.RequestClose(NodeRef window)
    {
        var sink = FindPlatformWindow(window).Sink;
        Record("ask a window to close");
        _platform.Do(() => sink.CloseRequested(CloseReason.User));
        Turn();
    }

    Bitmap? ITestDriver.Capture(NodeRef window) => CaptureFrame(FindPlatformWindow(window));

    PictureResult ITestDriver.Render(in PictureRequest request)
    {
        VerifyThread();
        return Inspector.Render(request);
    }

    /// <summary>When an exception leaves the using statement of the application, the test has failed.</summary>
    private void SaveRecordOfFailure()
    {
        // What the window thread does now can fail too.
        var exception = Marshal.GetExceptionPointers();
        _platform.CanLook(TimeSpan.FromSeconds(1));
        var hasFailed = (exception != 0 && exception != _outerException) || _runner.HasFailed;
        if (_recorder is null || _recordFolder is null || !hasFailed)
        {
            return;
        }

        try
        {
            // The message of the exception can have a secret in it, and the output of the test has it anyway.
            Console.WriteLine($"XenoAtom.UI: the record of the failure is in {_recorder.Write(_recordFolder, "An exception has ended the test. The output of the test has its message.")}");
        }
        catch (Exception failure)
        {
            // The one of the test is more important.
            Console.WriteLine($"XenoAtom.UI: there is no record of the failure: {failure.Message}");
        }
    }

    internal void Record(string action)
    {
        if (!_isCounting)
        {
            _recorder?.Add(action);
        }
    }

    private static TestOptions CreateOptions(double scale)
    {
        TestOptions.VerifyScale(scale, nameof(scale));
        return new TestOptions { Scale = scale };
    }

    private void SendPointer(NodeRef window, InputEventKind kind, PointF64 place, PointerButton button, PointerButtons held = PointerButtons.None)
    {
        if (_heldButtons != 0 && _pointer is var (holder, _) && holder != window)
        {
            // The system gives a drag to the window in which it has begun.
            place = ((ITestDriver)this).GetPlace(holder, window, place);
            window = holder;
        }

        _pointer = (window, place);
        Send(window, new InputEvent { Kind = kind, Position = place, Button = button, HeldButtons = held | _heldButtons, Modifiers = _heldKeys });
    }

    /// <summary>Gives an event to a window. When the event before it has closed the window, nothing gets it.</summary>
    internal void Send(NodeRef window, in InputEvent input)
    {
        if (TryFindPlatformWindow(window) is { } platformWindow)
        {
            Send(platformWindow, input);
        }
    }

    private void Send(TestPlatform.PlatformWindow window, in InputEvent input)
    {
        if (!_isCounting)
        {
            _recorder?.Add(input);
        }

        _platform.Send(window, input.Time == default ? input with { Time = _clock.Now } : input);
        Turn();
    }

    private void MoveClock(TimeSpan time)
    {
        if (time > _clock.Now)
        {
            _clock.MoveTo(time);
        }
    }

    private ThreadAllocations CountAllocations(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        Turn();
        _isCounting = true;
        try
        {
            // Pictures use their memory again in turn, so it takes some runs until each one is large enough. Then nothing may come for several runs: some
            // memory is only needed each second or third time.
            const int mostRuns = 64;
            const int firstRuns = 4;
            const int quietRuns = 8;
            const int lastRuns = 16;
            var quiet = 0;
            var least = default(ThreadAllocations);
            for (var i = 0; i < mostRuns; i++)
            {
                // The window thread begins with an event before the turn that follows, and nothing of the test runs there. So all that it does counts.
                _allocated = default;
                var before = _runner.AllocatedByWindowThread;
                action();
                Turn();
                _allocated = new ThreadAllocations(_allocated.UIThread, _runner.AllocatedByWindowThread - before);
                if (_allocated.Total != 0)
                {
                    // Something else can allocate once, so it is the smallest of the last runs, but never one without any.
                    quiet = 0;
                    least = i >= mostRuns - lastRuns && (least.Total == 0 || _allocated.Total < least.Total) ? _allocated : least;
                }
                else if (i >= firstRuns && ++quiet == quietRuns)
                {
                    return default;
                }
            }

            return least;
        }
        finally
        {
            _isCounting = false;
        }
    }

    private long BeginCount()
    {
        _countDepth++;
        return GetAllocated();
    }

    private void EndCount(long before)
    {
        if (--_countDepth == 0)
        {
            _allocated = _allocated with { UIThread = _allocated.UIThread + GetAllocated() - before };
        }
    }

    /// <summary>Gets the bytes of this thread without those of the tools.</summary>
    private long GetAllocated() => GC.GetAllocatedBytesForCurrentThread() - (_secrets?.AllocatedBytes ?? 0) - (_inspector?.AllocatedForScenes ?? 0);

    private TimeSpan? GetNextDeadline()
    {
        var (timer, frame) = (_clock.NextTimer, _platform.NextFrame);
        return timer is null || frame < timer ? frame : timer;
    }

    private void RunAsApplication(Action action)
    {
        var outer = Enter();
        try
        {
            action();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(outer);
        }
    }

    /// <summary>Makes an await of what runs now come back to the application.</summary>
    /// <returns>The context to set after it.</returns>
    private SynchronizationContext? Enter()
    {
        var outer = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(_context);
        return outer;
    }

    /// <summary>Lets the platform create and close the windows that a test has opened or closed itself.</summary>
    private void SyncWindows()
    {
        // Equal numbers do not tell that both have the same ones.
        var isRestless = _runner.IsRestless;
        _runner.IsRestless = false;
        try
        {
            Turn();
        }
        finally
        {
            _runner.IsRestless = isRestless;
        }
    }

    internal TestPlatform.PlatformWindow FindPlatformWindow(NodeRef target)
        => TryFindPlatformWindow(target) ?? throw new TestFailedException($"The window {target} is closed.");

    /// <summary>Both sides have the same windows in the same order: the platform creates and closes them in the order in which the application asks.</summary>
    private TestPlatform.PlatformWindow? TryFindPlatformWindow(NodeRef target)
    {
        SyncWindows();
        for (var i = 0; i < Application.SystemWindows.Count; i++)
        {
            if (Inspector.GetNode(Application.SystemWindows[i]) == target)
            {
                return _platform.Windows[i];
            }
        }

        return null;
    }

    /// <summary>Gets the window that gets the keys: the only one, or the active one of several.</summary>
    private TestPlatform.PlatformWindow? GetKeyWindow()
        => _platform.Windows is [var only] ? only : _platform.Windows.FirstOrDefault(static window => (window.State & WindowState.Active) != 0);

    private TestFailedException CreateNoKeyWindow() => new(_platform.Windows.Count == 0
        ? "No window is open that could get a key."
        : $"Several windows are open, and none is active to get a key. Call Activate of one:{string.Concat(Application.SystemWindows.Select(static window => $"\n  Window \"{window.Name ?? window.Title}\""))}");

    private void VerifyThread()
    {
        if (Environment.CurrentManagedThreadId != _threadId)
        {
            throw new InvalidOperationException("The test runs on another thread than its application. This is so after an await in the test: call WaitUntil instead.");
        }
    }
}
