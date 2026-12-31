// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Mcp.Agents;

/// <summary>Somebody else has the pointer now, or the button was down for too long.</summary>
internal sealed class AgentBrokenException(string message) : Exception(message);

/// <summary>
/// The time in which one agent has the pointer and the keyboard of an application. What it does is input as that of a person: the pointer goes its way, and each frame shows it
/// where the application has it. A button can stay down until the next call of the agent.
/// </summary>
internal sealed class AgentTurn(AgentDesk desk, Agent agent)
{
    /// <summary>The steps of a drag that nobody sees: a hand does not jump, and what starts a drag waits for a small way.</summary>
    public const int UnseenSteps = 4;

    private static readonly TimeSpan s_rest = TimeSpan.FromMilliseconds(60);
    private static readonly TimeSpan s_step = TimeSpan.FromSeconds(1) / 60;

    // For one step of a played clock.
    private static readonly TimeSpan s_patienceWithUI = TimeSpan.FromMilliseconds(50);
    private static readonly TimeSpan s_letter = TimeSpan.FromMilliseconds(35);
    private static readonly TimeSpan s_maxText = TimeSpan.FromSeconds(1.5);

    // Together with the wait for another agent and the waits of the steps, this is less than the deadline of the call.
    private static readonly TimeSpan s_maxMotion = TimeSpan.FromSeconds(6);

    private readonly CancellationTokenSource _ended = new();
    private readonly Lock _lock = new();
    private string? _broken;
    private bool _isOpen;
    private int _opened;

    // Only on the window thread.
    private readonly List<HeldKey> _keys = [];
    private PointerButtons _buttons;
    private WindowView? _heldView;
    private PointF64 _heldPlace;

    // What the others know of it.
    private volatile Held _held = Held.Nothing;
    private TimeSpan _motion;

    public Agent Agent => agent;

    /// <summary>Begins a call.</summary>
    /// <param name="pace">How fast it is.</param>
    public void Begin(AgentPace pace) => (Pace, _motion) = (pace, TimeSpan.Zero);

    /// <summary>Gets how fast it is. After some seconds of motion in one call, the rest of its steps goes at once.</summary>
    public AgentPace Pace { get; private set; }

    /// <summary>Gets or sets whether the user sees a pointer of it.</summary>
    public bool IsSeen { get; set; }

    /// <summary>Gets or sets whether the user wants what moves. The window thread cannot ask the application.</summary>
    public bool HasMotion { get; set; } = true;

    /// <summary>Gets or sets how long the window thread can take.</summary>
    public TimeSpan Patience { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>Gets or sets what moves the pointer.</summary>
    public PointerKind PointerKind { get; set; }

    /// <summary>Gets or sets the modifier keys that belong to the step of now, without a key that is down.</summary>
    public KeyModifiers StepModifiers { get; set; }

    /// <summary>Gets or sets the window of the last step.</summary>
    public Window? Window { get; set; }

    /// <summary>Gets the modifier keys that are down.</summary>
    public KeyModifiers Modifiers { get; private set; }

    /// <summary>Gets or sets whether a key or a text of the call of now goes to a secret, or was meant for one.</summary>
    public bool IsAboutSecret { get; set; }

    /// <summary>Gets whether a button or a key is down.</summary>
    public bool IsHolding => _held is not { Buttons: PointerButtons.None, Keys: "" };

    /// <summary>Gets the buttons that are down.</summary>
    public PointerButtons Buttons => _held.Buttons;

    /// <summary>Gets whether a call works on it now. Otherwise it waits for the next one with a button or a key down.</summary>
    public bool IsRunning
    {
        get
        {
            lock (_lock)
            {
                return !_isOpen;
            }
        }
    }

    /// <summary>Tells which buttons and keys are down, in words that follow a name, or nothing.</summary>
    public string DescribeHeld()
    {
        var held = _held;
        return held.Buttons != 0 ? $", with the {held.Buttons.ToString().ToLowerInvariant()} button down" : held.Keys.Length > 0 ? ", with a key down" : "";
    }

    /// <summary>Tells all that is down, or <see langword="null"/>. A key of a secret has no name.</summary>
    public string? DescribeAll()
    {
        var held = _held;
        var button = held.Buttons == PointerButtons.None ? "" : $"{held.Buttons} button";
        return !IsHolding ? null : held.Keys.Length == 0 ? button : button.Length == 0 ? held.Keys : $"{button}, {held.Keys}";
    }

    /// <summary>Goes on with a turn that has waited for the next call.</summary>
    public bool TryGoOn()
    {
        lock (_lock)
        {
            if (!_isOpen || _broken is not null)
            {
                return false;
            }

            _isOpen = false;
            _opened++;
            return true;
        }
    }

    /// <summary>Waits for the next call of the agent, because a button is down.</summary>
    public void StayOpen()
    {
        int opened;
        lock (_lock)
        {
            _isOpen = true;
            opened = ++_opened;
        }

        // The next call can be here already.
        desk.LookAgain();
        _ = EndLaterAsync();

        async Task EndLaterAsync()
        {
            await Task.Delay(desk.MaxOpenTime, _ended.Token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            lock (_lock)
            {
                if (!_isOpen || opened != _opened)
                {
                    return;
                }
            }

            desk.Post(_ => Break(string.Create(CultureInfo.InvariantCulture, $"The button or key was down for {desk.MaxOpenTime.TotalSeconds} seconds without a call, so the gesture was canceled."), opened));
        }
    }

    /// <summary>Lets go of everything, and ends the turn. On the window thread.</summary>
    /// <param name="reason">Why, for the agent.</param>
    /// <param name="opened">When it counts only while nobody has gone on with the turn: the number of its last end.</param>
    public void Break(string reason, int? opened = null)
    {
        lock (_lock)
        {
            if (_broken is not null || (opened is { } number && (!_isOpen || number != _opened)))
            {
                return;
            }

            _broken = reason;
            if (_isOpen)
            {
                // Nobody hears of it now. The next call says it.
                agent.Interrupt(reason);
            }
        }

        LetGo();
        var pointer = desk.GetPointer(agent);
        pointer.Way?.Done.TrySetResult();
        (pointer.Way, pointer.IsDown, pointer.IsDragging, pointer.IsActing, pointer.ActedAt) = (null, false, false, false, desk.Now);
        desk.Update(pointer);
        _ended.Cancel();
        desk.End(this);
    }

    /// <summary>The application has ended, and with it the window thread.</summary>
    public void Abandon()
    {
        lock (_lock)
        {
            _broken ??= "The app has ended.";
        }

        _ended.Cancel();
        desk.End(this);
    }

    /// <summary>Ends the turn after the last act.</summary>
    public void End()
    {
        desk.Post(_ =>
        {
            var pointer = desk.GetPointer(agent);
            (pointer.Way, pointer.IsActing, pointer.ActedAt) = (null, false, desk.Now);
            desk.Update(pointer);
        });
        _ended.Cancel();
        desk.End(this);
    }

    /// <exception cref="AgentBrokenException">The user or the time has ended the turn.</exception>
    public void ThrowIfBroken()
    {
        lock (_lock)
        {
            if (_broken is { } reason)
            {
                throw new AgentBrokenException(reason);
            }
        }
    }

    /// <summary>Shows who acts, before it acts. The pictures were made on the UI thread.</summary>
    public void Show(AgentPicture? label, AgentPicture? keys)
    {
        if (!IsSeen)
        {
            return;
        }

        desk.Post(_ =>
        {
            var pointer = desk.GetPointer(agent);
            (pointer.Label, pointer.Keys, pointer.HasMotion) = (label, keys, HasMotion);
            (pointer.IsActing, pointer.ActedAt) = (true, desk.Now);
            desk.Update(pointer);
        });
    }

    /// <summary>Brings the pointer to a place.</summary>
    /// <param name="window">The window.</param>
    /// <param name="to">The place in it.</param>
    /// <param name="node">The node that the agent uses, or <see langword="null"/>.</param>
    /// <param name="sends">Whether the application hears of the pointer. When it does not, the node has corners around it, because the control shows nothing by itself.</param>
    /// <param name="isForKeyboard">Whether it only goes to where the keys go.</param>
    /// <param name="isMove">Whether the application hears of it also when the pointer is there already, because somebody has asked for a move and not for a click there.</param>
    /// <param name="finishStep">Waits until the application has done what was sent.</param>
    /// <param name="cancellationToken">Ends it.</param>
    public async Task MoveAsync(Window window, PointF64 to, RectF64? node, bool sends, bool isForKeyboard, bool isMove, Func<Task> finishStep, CancellationToken cancellationToken)
    {
        if (sends && Buttons != 0 && await FindExitAsync(window, cancellationToken).ConfigureAwait(false) is var (left, exit))
        {
            // A hand that drags leaves the first window over its edge. Without this way, the window with the press never hears of a move, and no drag begins.
            await MoveAsync(left, exit, null, sends: true, isForKeyboard: false, isMove: false, finishStep, cancellationToken).ConfigureAwait(false);
        }

        AgentWay? way = null;
        var from = to;
        await RunAsync(_ =>
        {
            var pointer = desk.GetPointer(agent);
            var isHere = ReferenceEquals(pointer.Window, window);
            if (!ReferenceEquals(pointer.Window, window))
            {
                desk.DrawAgain(pointer.Window);
            }

            var size = window.View?.Scenes.Front.Metrics.Size ?? default;
            from = isHere ? pointer.Position : new PointF64(size.Width / 2, size.Height / 2);
            (pointer.Window, pointer.Node, pointer.IsMarked, pointer.IsShown) = (window, node, !sends && !isForKeyboard, IsSeen);
            var distance = Math.Sqrt(((to.X - from.X) * (to.X - from.X)) + ((to.Y - from.Y) * (to.Y - from.Y)));
            pointer.Position = from;
            (pointer.IsWriting, pointer.IsDragging) = (false, _buttons != 0);
            if (Pace != AgentPace.Now && distance >= 1 && window.View is not null)
            {
                pointer.Way = way = new AgentWay(from, to, Take(AgentWay.GetDuration(distance)), sends);
            }

            desk.Update(pointer);
        }, cancellationToken).ConfigureAwait(false);
        if (way is not null)
        {
            await FollowAsync(way, window, cancellationToken).ConfigureAwait(false);
            return;
        }

        var steps = sends && Buttons != 0 ? UnseenSteps : 1;
        for (var i = 1; i <= steps; i++)
        {
            ThrowIfBroken();
            var place = i == steps ? to : new PointF64(from.X + ((to.X - from.X) * i / steps), from.Y + ((to.Y - from.Y) * i / steps));
            await RunAsync(windows =>
            {
                var pointer = desk.GetPointer(agent);
                pointer.Position = place;
                if (sends)
                {
                    SendMove(windows, place, isMove && i == steps);
                }

                desk.DrawAgain(window);
            }, cancellationToken).ConfigureAwait(false);
            if (Buttons != 0)
            {
                await finishStep().ConfigureAwait(false);
            }
        }
    }

    /// <summary>Finds the window that the pointer leaves on its way to another one, and the place at the edge where it does.</summary>
    private async Task<(Window Window, PointF64 Place)?> FindExitAsync(Window next, CancellationToken cancellationToken)
    {
        const double leastWay = 16;
        (Window, PointF64)? exit = null;
        await RunAsync(_ =>
        {
            var pointer = desk.GetPointer(agent);
            if (pointer.Window is not { View: { } view } window || ReferenceEquals(window, next))
            {
                return;
            }

            var size = view.Scenes.Front.Metrics.Size;
            var (x, y) = (pointer.Position.X, pointer.Position.Y);
            ReadOnlySpan<PointF64> sides = [new(1, y), new(size.Width - 1, y), new(x, 1), new(x, size.Height - 1)];
            var best = double.PositiveInfinity;
            foreach (var side in sides)
            {
                // An edge that is very near is too near to begin a drag.
                var way = Math.Abs(side.X - x) + Math.Abs(side.Y - y);
                if (way >= leastWay && way < best)
                {
                    (best, exit) = (way, (window, side));
                }
            }
        }, cancellationToken).ConfigureAwait(false);
        return exit;
    }

    /// <summary>Tells the application where the pointer is, on the window thread.</summary>
    public void SendMove(WindowLoop windows, PointF64 place, bool isRepeated = false)
    {
        if (desk.GetPointer(agent).Window?.View is { } root)
        {
            Send(windows, root, new InputEvent { Kind = InputEventKind.PointerMoved }, place, isRepeated);
        }
    }

    /// <summary>Waits as a hand does before it presses.</summary>
    public Task RestAsync(CancellationToken cancellationToken) => DelayAsync(Take(s_rest), cancellationToken);

    public Task PressAsync(PointerButton button, CancellationToken cancellationToken, bool hasRested = false) => RunRestedAsync(hasRested ? TimeSpan.Zero : s_rest, windows =>
    {
        var pointer = desk.GetPointer(agent);
        if (pointer.Window?.View is not { } root)
        {
            return;
        }

        _buttons |= GetFlag(button);
        SeeHeld();
        (pointer.IsDown, pointer.IsWriting) = (true, false);
        Send(windows, root, new InputEvent { Kind = InputEventKind.PointerPressed, Button = button }, pointer.Position);
        desk.DrawAgain(pointer.Window);
    }, cancellationToken);

    public Task ReleaseAsync(PointerButton button, CancellationToken cancellationToken) => RunRestedAsync(s_rest, windows =>
    {
        var pointer = desk.GetPointer(agent);
        if (pointer.Window?.View is null && _heldView is not null)
        {
            // The window under the pointer has closed, so there is no place where the button could go up. The one with the press must not wait for it.
            LetGo();
        }

        _buttons &= ~GetFlag(button);
        SeeHeld();
        (pointer.IsDown, pointer.IsDragging) = (_buttons != 0, false);
        pointer.Click(desk.Now);
        if (pointer.Window?.View is { } root)
        {
            Send(windows, root, new InputEvent { Kind = InputEventKind.PointerReleased, Button = button }, pointer.Position);
        }

        desk.DrawAgain(pointer.Window);
    }, cancellationToken);

    public Task WheelAsync(ScrollDelta scroll, CancellationToken cancellationToken) => RunRestedAsync(s_step, windows =>
    {
        var pointer = desk.GetPointer(agent);
        if (pointer.Window?.View is { } root)
        {
            Send(windows, root, new InputEvent { Kind = InputEventKind.PointerScrolled, Scroll = scroll }, pointer.Position);
        }
    }, cancellationToken);

    /// <summary>Presses a key.</summary>
    /// <param name="window">The window that gets it.</param>
    /// <param name="key">The key.</param>
    /// <param name="isSecret">Whether a secret gets it, so that nobody may hear which one it is.</param>
    /// <param name="cancellationToken">Ends it.</param>
    public Task KeyDownAsync(Window window, InputEvent key, bool isSecret, CancellationToken cancellationToken) => RunRestedAsync(s_step, _ =>
    {
        var down = key with { Kind = InputEventKind.KeyDown, Modifiers = key.Modifiers | StepModifiers | Modifiers | GetModifier(key.PhysicalKey) };
        if (window.View is not { } view)
        {
            return;
        }

        Modifiers |= GetModifier(key.PhysicalKey);
        _keys.RemoveAll(held => held.Is(key));
        _keys.Add(new HeldKey(window, down, isSecret));
        SeeHeld();
        desk.Send(view, down);
    }, cancellationToken);

    public Task KeyUpAsync(Window window, InputEvent key, CancellationToken cancellationToken) => RunAsync(_ =>
    {
        Modifiers &= ~GetModifier(key.PhysicalKey);
        if (_keys.FindIndex(held => held.Is(key)) is >= 0 and var index)
        {
            window = _keys[index].Window;
            _keys.RemoveAt(index);
        }

        SeeHeld();
        if (window.View is { } view)
        {
            desk.Send(view, key with { Kind = InputEventKind.KeyUp, Modifiers = (key.Modifiers | StepModifiers | Modifiers) & ~GetModifier(key.PhysicalKey) });
        }
    }, cancellationToken);

    /// <summary>Writes a text into the node with the keyboard, one letter after the other. A long text has several in a step, so that nobody waits for it.</summary>
    /// <param name="window">The window.</param>
    /// <param name="letters">What the window gets for each letter.</param>
    /// <param name="writer">The number of the only visual that may get the letters, or 0 for the one that has the keyboard then.</param>
    /// <param name="cancellationToken">Ends it.</param>
    public async Task TextAsync(Window window, IReadOnlyList<(InputEvent? Key, TextInputEvent Text)> letters, int writer, CancellationToken cancellationToken)
    {
        var time = Take(TimeSpan.FromTicks(Math.Min(s_maxText.Ticks, s_letter.Ticks * letters.Count)));
        var rest = time / letters.Count;
        rest = rest < s_step ? s_step : rest;
        var start = desk.Now;
        for (var written = 0; written < letters.Count;)
        {
            await DelayAsync(time == TimeSpan.Zero ? time : rest, cancellationToken).ConfigureAwait(false);

            // It goes by the clock: an app that needs long for a letter gets more of them at once.
            var due = time == TimeSpan.Zero ? letters.Count : (int)Math.Min(letters.Count, Math.Ceiling((letters.Count * ((desk.Now - start) / time)) - .01));
            var end = Math.Max(written + 1, due);
            await WriteAsync(written, end).ConfigureAwait(false);
            written = end;
        }

        Task WriteAsync(int first, int end) => RunAsync(
            _ =>
            {
                if (window.View is not { } view)
                {
                    return;
                }

                desk.GetPointer(agent).IsWriting = true;
                for (var letter = first; letter < end; letter++)
                {
                    var (key, text) = letters[letter];
                    if (key is { } down)
                    {
                        desk.Send(view, down with { Kind = InputEventKind.KeyDown, Target = writer });
                    }

                    view.TextInput(text with { Time = desk.Now, IsFromProgram = true, Target = writer });
                    if (key is { } up)
                    {
                        desk.Send(view, up with { Kind = InputEventKind.KeyUp });
                    }
                }
            },
            cancellationToken);
    }

    /// <summary>Lets time pass, as an act that somebody has asked for. It is not shorter with another pace.</summary>
    public Task WaitAsync(TimeSpan time, CancellationToken cancellationToken) => DelayAsync(time, cancellationToken);

    /// <summary>Lets go of all buttons and keys, on the window thread. The application hears that the gesture was canceled.</summary>
    public void LetGo()
    {
        if (_buttons != 0 && _heldView is { } view)
        {
            desk.Send(view, new InputEvent { Kind = InputEventKind.PointerCanceled, PointerKind = PointerKind });
        }

        foreach (var held in _keys)
        {
            if (held.Window.View is { } keyView)
            {
                desk.Send(keyView, held.Key with { Kind = InputEventKind.KeyUp, Modifiers = KeyModifiers.None, IsCanceled = true });
            }
        }

        _keys.Clear();
        (_buttons, _heldView, Modifiers) = (0, null, KeyModifiers.None);
        SeeHeld();
    }

    /// <summary>Lets go of all buttons and keys, and waits for it. When the window thread is busy, it does this later.</summary>
    public async Task LetGoAsync()
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        desk.Post(_ =>
        {
            LetGo();
            done.TrySetResult();
        });
        await done.Task.WaitAsync(Patience, _ended.Token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    /// <summary>Runs something on the window thread, and waits for it. What has not begun when nobody waits any more never runs: the turn can belong to somebody else then.</summary>
    public async Task RunAsync(Action<WindowLoop> action, CancellationToken cancellationToken)
    {
        const int isWaiting = 0, runs = 1, isOver = 2;
        ThrowIfBroken();
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var state = isWaiting;
        desk.Post(windows =>
        {
            if (Interlocked.CompareExchange(ref state, runs, isWaiting) != isWaiting)
            {
                return;
            }

            try
            {
                bool isBroken;
                lock (_lock)
                {
                    isBroken = _broken is not null;
                }

                if (!isBroken)
                {
                    action(windows);
                }
            }
            finally
            {
                done.TrySetResult();
            }
        });
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _ended.Token);
        try
        {
            await done.Task.WaitAsync(Patience, linked.Token).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is OperationCanceledException or TimeoutException)
        {
            if (Interlocked.CompareExchange(ref state, isOver, isWaiting) == runs)
            {
                // It works at this moment. What it presses has to be known before somebody lets go of all.
                await done.Task.WaitAsync(Patience, CancellationToken.None).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }

            if (exception is TimeoutException || cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            // The turn has ended, and says why.
        }

        ThrowIfBroken();
    }

    private async Task RunRestedAsync(TimeSpan rest, Action<WindowLoop> action, CancellationToken cancellationToken)
    {
        await DelayAsync(Take(rest), cancellationToken).ConfigureAwait(false);
        await RunAsync(action, cancellationToken).ConfigureAwait(false);
    }

    private async Task DelayAsync(TimeSpan time, CancellationToken cancellationToken)
    {
        if (time <= TimeSpan.Zero)
        {
            return;
        }

        if (desk.Application.TimeProvider is IPlayedClock clock && !desk.IsWatched)
        {
            for (var rest = time; rest > TimeSpan.Zero; rest -= s_step)
            {
                await StepAsync(clock, rest < s_step ? rest : s_step, cancellationToken).ConfigureAwait(false);
            }

            return;
        }

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _ended.Token);
        await Task.Delay(time, desk.Application.TimeProvider, linked.Token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        cancellationToken.ThrowIfCancellationRequested();
        ThrowIfBroken();
    }

    /// <summary>Moves a played clock forward, and lets both threads do what is due then. An app that hangs falls behind, as it would with a real clock.</summary>
    private async Task StepAsync(IPlayedClock clock, TimeSpan time, CancellationToken cancellationToken)
    {
        await clock.SkipAsync(time).ConfigureAwait(false);
        await RunAsync(static _ => { }, cancellationToken).ConfigureAwait(false);
        try
        {
            await desk.Application.Dispatcher.InvokeAsync(static () => { }).WaitAsync(s_patienceWithUI, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is TimeoutException or InvalidOperationException)
        {
            // It hangs, or it has ended. The next step tells the latter.
        }
    }

    /// <summary>Waits until the frames have brought the pointer to the end of its way. When the system shows no frames, it goes there at once.</summary>
    private async Task FollowAsync(AgentWay way, Window window, CancellationToken cancellationToken)
    {
        var patience = TimeSpan.FromSeconds(1);
        try
        {
            if (desk.Application.TimeProvider is IPlayedClock clock && !desk.IsWatched)
            {
                for (var i = 0; i < 100 && !way.Done.Task.IsCompleted; i++)
                {
                    await StepAsync(clock, s_step, cancellationToken).ConfigureAwait(false);
                }
            }

            await way.Done.Task.WaitAsync(patience, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            await RunAsync(_ =>
            {
                var pointer = desk.GetPointer(agent);
                if (ReferenceEquals(pointer.Way, way))
                {
                    desk.MoveTo(pointer, way, way.To, isAtEnd: true);
                    desk.DrawAgain(window);
                }
            }, cancellationToken).ConfigureAwait(false);
        }

        ThrowIfBroken();
    }

    private void Send(WindowLoop windows, WindowView root, InputEvent input, PointF64 place, bool isRepeated = false)
    {
        var (view, position) = _heldView is { CanShowFrames: true } held ? (held, _heldPlace) : windows.FindPointerView(root, place);
        if (_heldView is { CanShowFrames: true })
        {
            // The window with the press gets everything until the button is up. Nobody knows how far another window is from it, so a drag says in which one it is and where.
            var (own, origin) = view.GetPlace();
            if (ReferenceEquals(own, root))
            {
                position = new PointF64(place.X - origin.X, place.Y - origin.Y);
            }
            else
            {
                input = input with { TargetWindow = root.Number, TargetPosition = place };
            }
        }

        if (!isRepeated && input is { Kind: InputEventKind.PointerMoved, TargetWindow: 0 } && desk.HasPointerAt(view, position))
        {
            // A pointer that is there already does not move.
            return;
        }

        if (root.Window is { } window)
        {
            agent.LastPlace = (window, place);
        }

        (_heldView, _heldPlace) = (_buttons != 0 ? view : null, position);
        desk.Send(view, input with { Position = position, HeldButtons = _buttons, Modifiers = Modifiers | StepModifiers, PointerKind = PointerKind, Pressure = PointerKind != PointerKind.Mouse && _buttons != 0 ? .5f : 0 });
    }

    private void SeeHeld()
    {
        var keys = _keys.Count == 0 ? "" : string.Join(", ", _keys.Select(static key => key.Describe()));
        _held = _buttons == 0 && keys.Length == 0 ? Held.Nothing : new Held(_buttons, keys);
    }

    /// <summary>Gets how long something takes at the pace of now, and counts it.</summary>
    private TimeSpan Take(TimeSpan time)
    {
        if (Pace == AgentPace.Now)
        {
            return TimeSpan.Zero;
        }

        time = Pace == AgentPace.Fast ? time / 3 : time;
        _motion += time;
        if (_motion >= s_maxMotion)
        {
            Pace = AgentPace.Now;
        }

        return time;
    }

    public static PointerButtons GetFlag(PointerButton button) => button switch
    {
        PointerButton.Left => PointerButtons.Left,
        PointerButton.Middle => PointerButtons.Middle,
        PointerButton.Right => PointerButtons.Right,
        PointerButton.Back => PointerButtons.Back,
        PointerButton.Forward => PointerButtons.Forward,
        _ => PointerButtons.None,
    };

    private static KeyModifiers GetModifier(PhysicalKey key) => key switch
    {
        PhysicalKey.ShiftLeft or PhysicalKey.ShiftRight => KeyModifiers.Shift,
        PhysicalKey.ControlLeft or PhysicalKey.ControlRight => KeyModifiers.Control,
        PhysicalKey.AltLeft => KeyModifiers.Alt,
        PhysicalKey.AltRight => KeyModifiers.AltGr,
        PhysicalKey.SystemLeft or PhysicalKey.SystemRight => KeyModifiers.System,
        _ => KeyModifiers.None,
    };

    /// <summary>A key that is down.</summary>
    private readonly record struct HeldKey(Window Window, InputEvent Key, bool IsSecret)
    {
        public bool Is(in InputEvent key) => key.Key == Key.Key && key.PhysicalKey == Key.PhysicalKey;

        public string Describe() => IsSecret ? "a key" : $"key {(Key.Key == Input.Key.None ? Key.PhysicalKey.ToString() : Key.Key.ToString())}";
    }

    /// <summary>What is down, for all threads.</summary>
    private sealed record Held(PointerButtons Buttons, string Keys)
    {
        public static readonly Held Nothing = new(PointerButtons.None, "");
    }
}
