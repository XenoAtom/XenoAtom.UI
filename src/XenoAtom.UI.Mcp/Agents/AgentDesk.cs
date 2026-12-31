// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Mcp.Agents;

/// <summary>
/// Knows who is connected to an application, gives the pointer and the keyboard to one of them at a time, and draws their pointers. The user is always first: a press of a button
/// ends what an agent does with the pointer.
/// </summary>
internal sealed class AgentDesk : WindowTool
{
    /// <summary>What an agent hears whose gesture the user has ended.</summary>
    public const string UserActed = "The user has used the mouse or the keyboard, so the gesture was canceled. Look at the window before you go on.";

    private static readonly ConditionalWeakTable<Application, AgentDesk> s_desks = [];

    // How often somebody who waits for the user looks again.
    private static readonly TimeSpan s_look = TimeSpan.FromMilliseconds(20);
    private static readonly TimeSpan s_timeToInstall = TimeSpan.FromSeconds(1);

    private readonly Application _application;
    private readonly Lock _lock = new();
    private readonly List<Agent> _agents = [];
    private int _lastNumber;
    private AgentTurn? _turn;
    private TaskCompletionSource? _turnEnded;
    private ITimer? _timer;
    private bool _hasEnded;
    private volatile bool _isMouseDown;
    private PointerKind _downKind;

    // Whether the desk sees the input of the user. A button can be down since before.
    private readonly TaskCompletionSource _isInstalled = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _isOver = new(TaskCreationOptions.RunContinuationsAsynchronously);

    // Somebody has a picture with the pointers, and hears once when it is old. So nobody who only looks at the app hears of each step of a pointer.
    // Who follows the pointers asks for the next picture before that. Who has gone asks for none.
    private const int TimeToLookAgain = 1000;

    private volatile bool _hasOnlooker;
    private long _lastLook;

    // Only on the window thread.
    private readonly List<AgentPointer> _pointers = [];
    private WindowLoop? _windows;

    // Where the mouse of the user is, and whether the application thinks that the pointer is somewhere else because of an agent.
    private (WindowView View, InputEvent Input)? _mouse;
    private WindowView? _agentView;
    private PointF64 _agentPlace;
    private long _changes;

    private readonly TaskCompletionSource _lastTurn = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private AgentDesk(Application application)
    {
        _application = application;
        application.Ending += () => _lastTurn.TrySetResult();
        application.Ended += End;
    }

    /// <summary>Gets what ends with the last turn of the UI thread. That one still takes a question after this, and nobody answers it.</summary>
    public Task LastTurn => _lastTurn.Task;

    /// <summary>Raised on any thread when an agent has come or gone, or has done something.</summary>
    public event Action? Changed;

    /// <summary>Gets a number that is another one after each <see cref="Changed"/>.</summary>
    public long Changes => Volatile.Read(ref _changes);

    /// <summary>Gets or sets how long a button or a key can be down without a call of the agent.</summary>
    public TimeSpan MaxOpenTime { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>Gets or sets how long an agent waits for another one, or for the user. A gesture that nobody goes on with ends in this time too.</summary>
    public TimeSpan Patience { get; set; } = TimeSpan.FromSeconds(11);

    public Application Application => _application;

    public TimeSpan Now => ApplicationInfo.GetTime(_application.TimeProvider);

    /// <summary>Gets the one of an application.</summary>
    public static AgentDesk Get(Application application) => s_desks.GetValue(application, static application => new AgentDesk(application));

    /// <summary>Gets the one of an application when there is one.</summary>
    public static AgentDesk? Find(Application application) => s_desks.TryGetValue(application, out var desk) ? desk : null;

    /// <summary>Adds somebody who has connected and has not said who it is.</summary>
    public Agent Join()
    {
        lock (_lock)
        {
            var agent = new Agent(++_lastNumber);
            _agents.Add(agent);
            return agent;
        }
    }

    /// <summary>Says who an agent is. Two never have the same name or, up to eight, the same color. A later call gives another name and keeps the color.</summary>
    public void Introduce(Agent agent, string? name, bool isPerson)
    {
        lock (_lock)
        {
            var others = _agents.Where(other => !ReferenceEquals(other, agent) && other.IsKnown).ToArray();
            var clean = AgentNames.Clean(name);
            var shortName = AgentNames.GetShort(clean);
            agent.ShortName = AgentNames.MakeUnique(shortName, others.Select(static other => other.ShortName).ToArray());
            agent.Name = agent.ShortName + clean[shortName.Length..];
            agent.IsPerson = isPerson;
            var agents = others.Where(static other => !other.IsPerson).ToArray();
            if (!isPerson && (!agent.IsKnown || agents.Any(other => other.Color == agent.Color)))
            {
                var colors = agents.Select(static other => other.Color).ToHashSet();
                var color = 0;
                while (colors.Contains(color))
                {
                    color++;
                }

                agent.Color = color;
            }

            agent.IsKnown = true;
        }

        if (!isPerson)
        {
            // From now on the desk sees where the mouse of the user is, so that it can give the pointer back.
            Post(static _ => { });
        }

        TellChange();
    }

    /// <summary>Takes back what an agent holds, and its pointer.</summary>
    public void Leave(Agent agent)
    {
        AgentTurn? turn;
        lock (_lock)
        {
            _agents.Remove(agent);
            turn = ReferenceEquals(_turn?.Agent, agent) ? _turn : null;
        }

        Post(windows =>
        {
            turn?.Break("The agent has gone.");
            if (_pointers.FindIndex(pointer => ReferenceEquals(pointer.Agent, agent)) is >= 0 and var index)
            {
                var window = _pointers[index].Window;
                _pointers.RemoveAt(index);
                DrawAgain(window);
            }

            ReturnMouse(isLast: !_pointers.Exists(static pointer => pointer.IsShown));
        });
        TellChange();
    }

    /// <summary>Gets who is connected, with copies of what they have done.</summary>
    public IReadOnlyList<(Agent Agent, string Name, IReadOnlyList<AgentAct> Acts)> GetAgents()
    {
        lock (_lock)
        {
            return [.. _agents.Select(static agent => (agent, agent.Name, (IReadOnlyList<AgentAct>)[.. agent.Acts]))];
        }
    }

    /// <summary>Writes down what an agent begins to do.</summary>
    public AgentAct BeginAct(Agent agent, string what, string? node, string window)
    {
        AgentAct act;
        lock (_lock)
        {
            // Who reads them knows an act by its start, also when the clock stands still in a test.
            var now = Now;
            var least = agent.Acts is [.., var last] ? last.Start + TimeSpan.FromMicroseconds(1) : now;
            act = new AgentAct(what, node, window, now > least ? now : least, End: null);
            if (agent.Acts.Count == Agent.MaxActs)
            {
                agent.Acts.RemoveAt(0);
            }

            agent.Acts.Add(act);
        }

        TellChange();
        return act;
    }

    /// <summary>Writes down that it has ended.</summary>
    public void EndAct(Agent agent, AgentAct act)
    {
        lock (_lock)
        {
            if (agent.Acts.IndexOf(act) is >= 0 and var index)
            {
                agent.Acts[index] = act with { End = Now is var now && now > act.Start ? now : act.Start };
            }
        }

        TellChange();
    }

    /// <summary>
    /// Gets whether somebody follows the pointers in pictures. A gesture then takes its time also in an application without a window, whose clock could go faster.
    /// </summary>
    public bool IsWatched => _hasOnlooker || Environment.TickCount64 - Volatile.Read(ref _lastLook) < TimeToLookAgain;

    private void TellOnlooker()
    {
        if (_hasOnlooker)
        {
            _hasOnlooker = false;
            TellChange();
        }
    }

    private void TellChange()
    {
        Interlocked.Increment(ref _changes);
        Changed?.Invoke();
    }

    /// <summary>Waits until nobody else uses the pointer and the keyboard, and takes them.</summary>
    /// <param name="agent">Who wants them. When a button of it is still down, its turn goes on.</param>
    /// <param name="patience">How long to wait.</param>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns>The turn, or why there is none.</returns>
    public async Task<(AgentTurn? Turn, string? Refusal)> BeginAsync(Agent agent, TimeSpan patience, CancellationToken cancellationToken)
    {
        var end = Environment.TickCount64 + (long)patience.TotalMilliseconds;
        if (!_isInstalled.Task.IsCompleted)
        {
            Post(static _ => { });
            await _isInstalled.Task.WaitAsync(s_timeToInstall, cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            cancellationToken.ThrowIfCancellationRequested();
        }

        while (true)
        {
            Task waiting;
            string refusal;
            lock (_lock)
            {
                if (_turn is { } own && ReferenceEquals(own.Agent, agent) && own.TryGoOn())
                {
                    return (own, null);
                }

                if (_turn is null && !_isMouseDown)
                {
                    return (_turn = new AgentTurn(this, agent), null);
                }

                refusal = _turn is { } turn
                    ? $"\"{turn.Agent.Name}\" uses the pointer{turn.DescribeHeld()}. Try again when it is done."
                    : "The user holds a button of the mouse. Try again when it is up.";
                waiting = _turn is null ? Task.Delay(s_look, cancellationToken) : GetTurnEnded();
            }

            var rest = end - Environment.TickCount64;
            if (rest <= 0)
            {
                return (null, refusal);
            }

            try
            {
                await waiting.WaitAsync(TimeSpan.FromMilliseconds(rest), cancellationToken).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                return (null, refusal);
            }
        }
    }

    /// <summary>Waits until no call of another agent uses the pointer or the keyboard, for an act that needs neither. One that waits with a button down does not count.</summary>
    /// <param name="agent">Who acts.</param>
    /// <param name="patience">How long to wait at most.</param>
    /// <param name="cancellationToken">Ends the wait.</param>
    public async Task WaitForOthersAsync(Agent agent, TimeSpan patience, CancellationToken cancellationToken)
    {
        var end = Environment.TickCount64 + (long)patience.TotalMilliseconds;
        while (true)
        {
            Task waiting;
            lock (_lock)
            {
                if (_turn is not { IsRunning: true } turn || ReferenceEquals(turn.Agent, agent))
                {
                    return;
                }

                waiting = GetTurnEnded();
            }

            var rest = end - Environment.TickCount64;
            if (rest <= 0)
            {
                return;
            }

            await waiting.WaitAsync(TimeSpan.FromMilliseconds(rest), cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            cancellationToken.ThrowIfCancellationRequested();
        }
    }

    /// <summary>Tells those who wait that they should look again: a turn has ended, or waits for the next call of its agent.</summary>
    public void LookAgain()
    {
        TaskCompletionSource? ended;
        lock (_lock)
        {
            (ended, _turnEnded) = (_turnEnded, null);
        }

        ended?.TrySetResult();
    }

    private Task GetTurnEnded() => (_turnEnded ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).Task;

    /// <summary>Gives the pointer and the keyboard to the next one.</summary>
    public void End(AgentTurn turn)
    {
        lock (_lock)
        {
            if (!ReferenceEquals(_turn, turn))
            {
                return;
            }

            _turn = null;
        }

        LookAgain();
    }

    /// <summary>Runs something on the window thread, unless the application has ended.</summary>
    public void Post(Action<WindowLoop> action)
    {
        lock (_lock)
        {
            if (_hasEnded)
            {
                return;
            }

            _application.WindowLoop.Post(() =>
            {
                if (_windows is null)
                {
                    _isMouseDown = _application.WindowLoop.HasButtonDown;
                }

                _windows = _application.WindowLoop;
                _windows.Tool = this;
                _isInstalled.TrySetResult();
                action(_windows);
            });
        }
    }

    /// <summary>Gets the pointer of an agent, on the window thread.</summary>
    public AgentPointer GetPointer(Agent agent)
    {
        if (_pointers.Find(pointer => ReferenceEquals(pointer.Agent, agent)) is not { } found)
        {
            _pointers.Add(found = new AgentPointer(agent));
        }

        return found;
    }

    /// <summary>Gets whether the application thinks that the pointer is where an agent has it, on the window thread.</summary>
    public bool HasPointerAt(WindowView view, PointF64 position) => ReferenceEquals(_agentView, view) && _agentPlace == position;

    /// <summary>Sends an input of an agent, on the window thread.</summary>
    public void Send(WindowView view, in InputEvent input)
    {
        if (input.IsPointer)
        {
            if (_agentView is { } old && !ReferenceEquals(old, view) && old.CanShowFrames)
            {
                old.Input(new InputEvent { Kind = InputEventKind.PointerLeft, Time = Now, IsFromProgram = true });
            }

            (_agentView, _agentPlace) = (view, input.Position);
        }

        view.Input(input with { Time = Now, IsFromProgram = true });
    }

    /// <summary>Draws the windows of a pointer again, and looks again when something of it goes. On the window thread.</summary>
    public void Update(AgentPointer pointer)
    {
        DrawAgain(pointer.Window);
        Schedule();
    }

    public void DrawAgain(Window? window)
    {
        if (window?.View is { } view)
        {
            _windows?.DrawAgain(view);
        }

        TellOnlooker();
    }

    public override bool Keeps(WindowView view, in InputEvent input)
    {
        AgentTurn? turn;
        lock (_lock)
        {
            turn = _turn;
        }

        switch (input.Kind)
        {
            case InputEventKind.PointerMoved or InputEventKind.PointerLeft or InputEventKind.PointerCanceled:
                _mouse = input.Kind == InputEventKind.PointerMoved && input.PointerKind == PointerKind.Mouse ? (view, input) : null;
                LookUnderMouse();
                if (_isMouseDown && input.Kind == InputEventKind.PointerCanceled)
                {
                    _isMouseDown = false;
                    return false;
                }

                if (_isMouseDown && input is { Kind: InputEventKind.PointerMoved, HeldButtons: PointerButtons.None } && input.PointerKind == _downKind)
                {
                    // A drag of the system has taken the button, and nobody has told when it went up.
                    _isMouseDown = false;
                }

                if (turn is not null && !_isMouseDown)
                {
                    // It would pull the pointer away from the agent. The mouse gets its place back when the agent rests.
                    return true;
                }

                _agentView = null;
                return false;
            case InputEventKind.PointerPressed or InputEventKind.PointerScrolled:
                (_isMouseDown, _downKind) = (input.HeldButtons != 0, input.PointerKind);
                turn?.Break(UserActed);
                _agentView = null;
                return false;
            case InputEventKind.PointerReleased:
                _isMouseDown = input.HeldButtons != 0;
                return false;
            case InputEventKind.KeyDown when input.PhysicalKey is not (>= PhysicalKey.ShiftLeft and <= PhysicalKey.SystemRight):
                turn?.Break(UserActed);
                return false;
            default:
                return false;
        }
    }

    public override void BeginFrame(WindowView view, TimeSpan time)
    {
        for (var i = 0; i < _pointers.Count; i++)
        {
            if (_pointers[i] is { Way: { } way, Window: { } window } pointer && ReferenceEquals(window, view.Window) && way.TryMove(time, out var place, out var isAtEnd))
            {
                MoveTo(pointer, way, place, isAtEnd);
            }
        }
    }

    /// <summary>Brings a pointer to a place on its way, on the window thread.</summary>
    public void MoveTo(AgentPointer pointer, AgentWay way, PointF64 place, bool isAtEnd)
    {
        pointer.Position = place;
        TellOnlooker();
        if (isAtEnd)
        {
            pointer.Way = null;
        }

        AgentTurn? turn;
        lock (_lock)
        {
            turn = ReferenceEquals(_turn?.Agent, pointer.Agent) ? _turn : null;
        }

        if (way.Sends && turn is not null && _windows is { } windows)
        {
            turn.SendMove(windows, place);
        }

        if (isAtEnd)
        {
            way.Done.TrySetResult();
        }
    }

    public override bool Draw(WindowView view, PictureRecorder frame, TimeSpan time)
    {
        var isMoving = false;
        for (var i = 0; i < _pointers.Count; i++)
        {
            var pointer = _pointers[i];
            if (pointer.IsShown && ReferenceEquals(pointer.Window, view.Window))
            {
                var (root, place) = view.GetPlace();
                isMoving |= pointer.Draw(frame, root.Scenes.Front.Metrics.Size, Matrix3x2F64.CreateTranslation(-place.X, -place.Y), time, pointer.HasMotion);
            }
        }

        return isMoving;
    }

    /// <summary>Records the pointers of a window, for a picture that somebody has asked for with them.</summary>
    public Task<Picture?> RecordAsync(Window window)
    {
        var recorded = new TaskCompletionSource<Picture?>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_lock)
        {
            if (_hasEnded)
            {
                return Task.FromResult<Picture?>(null);
            }
        }

        Post(_ =>
        {
            _hasOnlooker = true;
            Volatile.Write(ref _lastLook, Environment.TickCount64);
            var recorder = new PictureRecorder();
            foreach (var pointer in _pointers)
            {
                if (pointer.IsShown && ReferenceEquals(pointer.Window, window) && window.View is { } view)
                {
                    pointer.Draw(recorder, view.Scenes.Front.Metrics.Size, Matrix3x2F64.Identity, Now, hasMotion: true);
                }
            }

            recorded.TrySetResult(recorder.IsEmpty ? null : recorder.Finish());
        });

        // The window thread does nothing any more after the end.
        return GetAsync();

        async Task<Picture?> GetAsync() => await Task.WhenAny(recorded.Task, _isOver.Task).ConfigureAwait(false) == recorded.Task ? await recorded.Task.ConfigureAwait(false) : null;
    }

    /// <summary>Gives the pointer of the application back to the mouse of the user, when an agent had it and now rests.</summary>
    /// <param name="isLast">Whether no pointer of an agent is seen any more. Then an application over which there is no mouse has no pointer either.</param>
    private void ReturnMouse(bool isLast)
    {
        lock (_lock)
        {
            if (_turn is not null)
            {
                return;
            }
        }

        if (_agentView is not { } agentView)
        {
            return;
        }

        if (_mouse is var (view, input) && view.CanShowFrames)
        {
            Send(view, input);
            _agentView = null;
        }
        else if (isLast && agentView.CanShowFrames)
        {
            agentView.Input(new InputEvent { Kind = InputEventKind.PointerLeft, Time = Now, IsFromProgram = true });
            _agentView = null;
        }
    }

    private void LookUnderMouse()
    {
        foreach (var pointer in _pointers)
        {
            var isUnder = pointer.IsShown && _mouse is var (view, input) && ReferenceEquals(view.Window, pointer.Window) && view.GetPlace().Place is var place
                && AgentPainter.IsOnDrop(pointer.Position, new PointF64(place.X + input.Position.X, place.Y + input.Position.Y));
            if (isUnder != pointer.IsUnderMouse)
            {
                pointer.IsUnderMouse = isUnder;
                DrawAgain(pointer.Window);
            }
        }
    }

    private void Schedule()
    {
        TimeSpan? next = null;
        var now = Now;
        foreach (var pointer in _pointers)
        {
            next = pointer.GetNextChange(now) is { } change && !(change >= next) ? change : next;
        }

        lock (_lock)
        {
            if (_hasEnded)
            {
                return;
            }

            // It cannot be early, or the frame would show nothing new.
            var wait = next is null ? Timeout.InfiniteTimeSpan : TimeSpan.FromMilliseconds(Math.Max(1, Math.Ceiling((next.Value - now).TotalMilliseconds)));
            _timer ??= _application.TimeProvider.CreateTimer(static desk => ((AgentDesk)desk!).Post(((AgentDesk)desk!).OnTimer), this, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            _timer.Change(wait, Timeout.InfiniteTimeSpan);
        }
    }

    private void OnTimer(WindowLoop windows)
    {
        var now = Now;
        var hasGone = false;
        foreach (var pointer in _pointers)
        {
            if (!pointer.IsShown || pointer.IsActing)
            {
                continue;
            }

            DrawAgain(pointer.Window);
            var end = pointer.ActedAt + AgentPointer.RestTime;
            if (now >= end)
            {
                hasGone = true;
                if (now >= end + AgentPointer.FadeTime)
                {
                    pointer.IsShown = false;
                    TellOnlooker();
                }
            }
        }

        if (hasGone)
        {
            ReturnMouse(isLast: false);
        }

        Schedule();
    }

    private void End()
    {
        AgentTurn? turn;
        lock (_lock)
        {
            _hasEnded = true;
            _timer?.Dispose();
            turn = _turn;
        }

        _isOver.TrySetResult();
        _isInstalled.TrySetResult();
        turn?.Abandon();
    }
}
