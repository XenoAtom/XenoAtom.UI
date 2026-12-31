// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.JsonRpc;
using XenoAtom.UI.Mcp;

namespace XenoAtom.UI.Inspector.Model;

/// <summary>What the window knows of the app that it looks at. All of it belongs to the UI thread of the inspector.</summary>
/// <remarks>
/// It asks when the app has told that something is different, and only for what the window shows. A look takes time of the app, so the next one waits: the app
/// has at least nineteen of twenty parts of its time for itself.
/// </remarks>
internal sealed class InspectorSession : IDisposable
{
    // The version of the contract with a stream of states.
    private const int LeastVersion = 2;

    // The version that knows who is connected.
    private const int AgentsVersion = 3;
    private const int PartOfTime = 19;

    // An agent that has done something so long ago is not followed any more.
    private const int TimeToFollow = 1000;
    private const int MostOnlyChildren = 6;

    private static readonly TimeSpan s_longestWait = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan s_timeBetweenPictures = TimeSpan.FromMilliseconds(40);
    private static readonly TimeSpan s_timeBetweenAgents = TimeSpan.FromMilliseconds(250);

    // How long an app of which the system has not told stays unseen at most.
    private static readonly TimeSpan s_timeBetweenLooks = TimeSpan.FromSeconds(2);

    /// <summary>How long the pointer rests on a node before it is picked. Who goes on to the inspector does not rest on the way.</summary>
    internal static readonly TimeSpan PickTime = TimeSpan.FromMilliseconds(400);

    private readonly IAppSource _source;
    private readonly TimeProvider _time;
    private readonly Dispatcher _dispatcher;
    private readonly CancellationTokenSource _end = new();
    private readonly State<LinkState> _link = new(LinkState.None);
    private readonly State<string?> _problem = new(null);
    private readonly State<bool> _isReadOnly = new(false);
    private readonly State<AppState?> _state = new(null);
    private readonly State<bool> _isVisual = new(true);
    private readonly State<bool> _isPicking = new(false);
    private readonly State<DetailPage?> _details = new(null);
    private readonly State<string?> _selected = new(null);
    private readonly State<IReadOnlyList<string>> _explanation = new([]);
    private readonly State<AppPicture?> _picture = new(null);
    private readonly State<bool> _hasAgents = new(false);
    private readonly State<bool> _showsAgents = new(false);
    private readonly State<AgentLog> _agents = new(new AgentLog());
    private readonly State<DetailTab> _tab = new(DetailTab.Properties);
    private readonly State<InspectorPlace> _place = new(InspectorPlace.Tree);
    private readonly State<FrameHistory?> _frames = new(null);
    private readonly State<long?> _selectedFrame = new(null);
    private readonly State<FrameCauses?> _causes = new(null);

    private readonly State<bool> _isRecording = new(false);
    private readonly State<bool> _isRecorded = new(false);

    // The app that is shown, also after its end.
    private readonly State<AppRun?> _run = new(null);

    // Ends the stream, which begins again with another request.
    private CancellationTokenSource? _watching;

    // Ends the stream of a recording. It has one of its own, because what a window tells when it closes comes only once.
    private CancellationTokenSource? _keeping;

    // What the stream of the recording has told last.
    private AppState? _kept;

    private int _found;
    private Task _finding = Task.CompletedTask;
    private bool _isWaitingForApps;

    // The last look at the whole tree. One before it comes too late.
    private int _shown;
    private bool _isReading;
    private bool _isTreeOld;
    private bool _isNodeOld;

    // Ends the rest after a look, because somebody waits for the next one.
    private TaskCompletionSource? _hurry;
    private bool _isHurried;
    private int _pick;
    private bool _isReadingAgents;
    private bool _areAgentsOld;
    private bool _isReadingLive;
    private bool _isLiveOld;
    private bool _isLive;

    // The connection whose agents were read, and up to which change. A new one of the same program can count its changes to the same number.
    private AppRun? _agentsOf;
    private long _agentChange;
    private int _lastPicture;
    private long _agentActed = long.MinValue / 2;

    // The id of the selected node, by which it is found when the app runs again.
    private string? _selectedId;

    public InspectorSession(IAppSource source, Application application)
    {
        (_source, _time, _dispatcher) = (source, application.TimeProvider, application.Dispatcher);
        Tree = new InspectorTree(LoadAsync);
        _source.Changed += OnAppsChanged;
    }

    /// <summary>Gets the apps that run, the one that has started last first.</summary>
    public BindableList<RunningApp> Apps { get; } = [];

    /// <summary>Gets the app that the window shows, also after its end.</summary>
    public RunningApp? App => _run.Value?.App;

    public LinkState Link => _link.Value;

    /// <summary>Gets what is wrong in a sentence, or <see langword="null"/>.</summary>
    public string? Problem => _problem.Value;

    /// <summary>Gets whether the app only lets others look.</summary>
    public bool IsReadOnly => _isReadOnly.Value;

    /// <summary>Gets whether the window shows a file and no app.</summary>
    public bool IsRecorded => _isRecorded.Value;

    /// <summary>Gets or sets whether the frames and the changes of the app are read all the time, so that a recording has more than the app keeps.</summary>
    public bool IsRecording
    {
        get => _isRecording.Value;
        set
        {
            if (_isRecording.Peek() != value && (!value || CanAsk))
            {
                _isRecording.Value = value;
                if (value)
                {
                    Keep();
                }
                else
                {
                    StopKeeping();
                }

                Watch();
            }
        }
    }

    /// <summary>Gets whether a call can do something now.</summary>
    public bool CanAsk => _link.Value is LinkState.Connected or LinkState.Hanging;

    /// <summary>Gets what the app has told last of itself.</summary>
    public AppState? State => _state.Value;

    public InspectorTree Tree { get; }

    /// <summary>Gets whether the tree is read as a whole, such as after connecting. Then its first nodes open.</summary>
    public bool IsShowing { get; private set; }

    /// <summary>Gets the key of the selected node, or <see langword="null"/>.</summary>
    public string? Selected => _selected.Value;

    /// <summary>
    /// Gets the details of the selected node, or <see langword="null"/>. For the moment until those of another node are here, they are still those of the one before, so
    /// that the window does not flash. They say themselves of which node they are.
    /// </summary>
    public DetailPage? Details => _details.Value is { } details && (_link.Value == LinkState.Connected || details.Node.Node == _selected.Value) ? details : null;

    /// <summary>Gets what has led to the last runs of the node in <see cref="Details"/>, when <see cref="Tab"/> shows it.</summary>
    public IReadOnlyList<string> Explanation => _explanation.Value;

    /// <summary>Gets the picture of the window with the selected node, when <see cref="Tab"/> shows it.</summary>
    public AppPicture? Picture => _picture.Value;

    /// <summary>Gets or sets whether the tree has each visual, and not only what a person perceives.</summary>
    public bool IsVisual
    {
        get => _isVisual.Value;
        set
        {
            if (_isVisual.Peek() != value)
            {
                _isVisual.Value = value;
                _ = ShowTreeAsync(_selected.Peek());
            }
        }
    }

    /// <summary>Gets or sets whether the node is selected on which the pointer rests in the app.</summary>
    public bool IsPicking
    {
        get => _isPicking.Value;
        set
        {
            if (_isPicking.Peek() != value)
            {
                _isPicking.Value = value;
                Watch();
            }
        }
    }

    /// <summary>Gets or sets which part of the app the window shows. Nothing is asked for the other one.</summary>
    public InspectorPlace Place
    {
        get => _place.Value;
        set
        {
            if (_place.Peek() != value)
            {
                _place.Value = value;
                Watch();
                if (value == InspectorPlace.Tree)
                {
                    _isTreeOld = true;
                    ReadNow();
                }
            }
        }
    }

    /// <summary>Gets or sets what says of an instance of an app that somebody looks at it in another tab. Then this one does not go to it by itself.</summary>
    public Func<string, bool> IsElsewhere { get; set; } = static _ => false;

    /// <summary>Gets or sets whether somebody sees this. Otherwise the app is asked for nothing, except for what a recording needs.</summary>
    public bool IsShown
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                Watch();
                if (value)
                {
                    _isTreeOld = true;
                    ReadNow();
                    if (_areAgentsOld)
                    {
                        ReadAgents();
                    }

                    _ = FollowProgramAsync();
                    WaitForApps();
                }
            }
        }
    } = true;

    /// <summary>Gets the frames of the window in <see cref="FramesWindow"/>, or <see langword="null"/> before somebody has looked at them.</summary>
    public FrameHistory? Frames => _frames.Value;

    /// <summary>Gets or sets the window whose frames are shown. By default it is the first one.</summary>
    public string? FramesWindow
    {
        get => _frames.Value?.Window;
        set
        {
            if (value is not null && value != _frames.Peek()?.Window && _run.Peek() is { } run)
            {
                SelectFrame(null);
                _frames.Value = run.GetHistory(value);
                ReadFrames();
            }
        }
    }

    /// <summary>Gets the windows whose frames can be shown: those that are open, and those that have closed since somebody looks.</summary>
    public IReadOnlyList<string> FrameWindows
        => [.. (State?.Windows ?? []).Select(static window => window.Window).Union(_run.Value?.Histories.Where(static history => history.Version > 0).Select(static history => history.Window) ?? [])];

    /// <summary>Gets the number of changes that a recording has so far.</summary>
    public int KeptChanges => _run.Peek()?.Kept.Count ?? 0;

    /// <summary>Gets the key of the selected frame, or <see langword="null"/>.</summary>
    public long? SelectedFrame => _selectedFrame.Value;

    /// <summary>Gets what has led to the scene of the selected frame, or <see langword="null"/> while that is not here.</summary>
    public FrameCauses? Causes => _causes.Value;

    /// <summary>Gets or sets what the window shows of the selected node. Only this is asked for.</summary>
    public DetailTab Tab
    {
        get => _tab.Value;
        set
        {
            if (_tab.Peek() != value)
            {
                _tab.Value = value;
                WatchPicture();
                ReadNow();
            }
        }
    }

    /// <summary>Gets or sets whether the picture is shown beside the details, whatever <see cref="Tab"/> is.</summary>
    public bool ShowsPicture
    {
        get;
        set
        {
            field = value;
            if (value)
            {
                // It is set while the window is built.
                Post(ReadNow);
            }

            Post(WatchPicture);
        }
    }

    /// <summary>Gets whether the app can show the pointers of its agents in a picture.</summary>
    public bool CanShowAgents => _hasAgents.Value && CanAsk && !IsRecorded;

    /// <summary>Gets or sets whether the picture has the pointers of the agents. They are over the app, so the picture is without them at first.</summary>
    public bool ShowsAgents
    {
        get => _showsAgents.Value;
        set
        {
            _showsAgents.Value = value;
            WatchPicture();
            ReadNow();
        }
    }

    /// <summary>Gets who is connected, and what the agents have done.</summary>
    public AgentLog Agents => _agents.Value;

    /// <summary>Reads the list of the apps that run.</summary>
    /// <returns>A task that ends when <see cref="Apps"/> has what runs now, also when another call has read it.</returns>
    public Task FindAppsAsync() => _finding = FindAsync();

    private async Task FindAsync()
    {
        var find = ++_found;
        var apps = await Task.Run(_source.Find);
        if (find != _found)
        {
            await _finding;
        }
        else if (!_end.IsCancellationRequested && !Apps.SequenceEqual(apps.Reverse()))
        {
            Apps.Clear();
            Apps.AddRange(apps.Reverse());
        }
    }

    /// <summary>Shows an app.</summary>
    /// <param name="app">The app.</param>
    /// <returns>A task that ends when its tree is here, or when that was not possible. It does not fail.</returns>
    public Task ConnectAsync(RunningApp app) => ConnectAsync(app, recorded: null);

    /// <summary>Reads a recording, which a session can show.</summary>
    /// <param name="file">The file.</param>
    /// <returns>The recording, or what is wrong in a sentence. It does not fail.</returns>
    public static async Task<(Recording? Recording, string? Problem)> ReadAsync(FileGrant file)
    {
        try
        {
            return (await Task.Run(async () =>
            {
                await using var stream = await file.OpenReadAsync(CancellationToken.None);
                return RecordingFile.Read(stream);
            }), null);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return (null, exception.Message);
        }
    }

    /// <summary>Shows a recording in the place of an app.</summary>
    public Task OpenAsync(Recording recording)
    {
        var recorded = new RecordedApp(recording);
        return ConnectAsync(recorded.App, recorded);
    }

    private async Task ConnectAsync(RunningApp app, RecordedApp? recorded)
    {
        var isSame = recorded is null && _run.Peek()?.App is { } before && IsSameProgram(before, app);
        var selected = isSame ? _selectedId : null;
        Leave();
        if (!isSame)
        {
            // The same program shows its last state until the new one is here.
            ForgetApp();
        }

        ForgetFrames();
        var run = new AppRun(app, _end.Token);
        (_run.Value, _link.Value, _problem.Value, _isRecorded.Value) = (run, LinkState.Connecting, null, recorded is not null);
        if (recorded is not null)
        {
            // It has no other tree.
            _isVisual.Value = true;
        }

        try
        {
            var link = recorded is not null ? new AppLink(recorded, recorded.Closed, recorded) : await _source.ConnectAsync(app, run.Token);
            if (run.Token.IsCancellationRequested)
            {
                await link.Connection.DisposeAsync();
                return;
            }

            // Whoever ends the connection, the app or the window, comes here.
            run.Token.Register(() => _ = link.Connection.DisposeAsync().AsTask());
            link.Closed.Register(() => Post(() => Lose(run)));
            run.Client = link.App;
            var info = await run.AskAsync(static (client, token) => client.GetInfoAsync(token));
            if (info.Version < LeastVersion)
            {
                Leave();
                (_link.Value, _problem.Value) = (LinkState.Ended, $"{app.Name} uses an older version of XenoAtom.UI.Mcp than the inspector. Update the package in the app.");
                WaitForApps();
                return;
            }

            _hasAgents.Value = info.Version >= AgentsVersion;
            if (_hasAgents.Peek())
            {
                // Agents on the same app hear that a person looks at it too.
                await run.AskAsync(static (client, token) => client.IntroduceAsync(new AgentRequest("Inspector", IsPerson: true), token));
            }

            (_isReadOnly.Value, _link.Value) = (info.IsReadOnly, LinkState.Connected);
            foreach (var window in recorded?.FrameWindows ?? [])
            {
                await run.ReadFramesAsync(run.GetHistory(window));
            }

            Watch();
            if (IsShown)
            {
                await ShowTreeAsync(selected is null ? null : $"#{selected}");
            }
            else
            {
                // It is read when somebody looks.
                Tree.Clear();
            }
        }
        catch (OperationCanceledException) when (run.Token.IsCancellationRequested)
        {
            // Another app was chosen, or the window has closed.
        }
        catch (Exception exception) when (exception is IOException or JsonRpcException or ObjectDisposedException)
        {
            if (ReferenceEquals(run, _run.Peek()))
            {
                Leave();
                (_link.Value, _problem.Value) = (LinkState.Ended, exception.Message);
                WaitForApps();
            }
        }
    }

    /// <summary>Connects to the same app again, or to the one that runs in its place.</summary>
    public async Task ConnectAgainAsync()
    {
        await FindAppsAsync();
        if (_run.Peek()?.App is not { } app)
        {
            return;
        }

        if ((Apps.FirstOrDefault(other => other.Instance == app.Instance) ?? FindNext(app)) is { } running)
        {
            await ConnectAsync(running);
        }
        else if (_link.Peek() == LinkState.Ended)
        {
            _problem.Value = $"{app.Name} does not run. When it starts, the inspector connects by itself.";
        }
    }

    /// <summary>Gets or sets whether the window can be seen. Before that, behind others and as an icon it does not look for apps by itself.</summary>
    public bool IsWindowSeen
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                WaitForApps();
            }
        }
    }

    /// <summary>Goes back to the list of the apps.</summary>
    public void Disconnect()
    {
        Leave();
        (_run.Value, _link.Value, _problem.Value, _isRecorded.Value) = (null, LinkState.None, null, false);
        ForgetApp();
        ForgetFrames();
        WaitForApps();
    }

    /// <summary>Selects a node that is in the tree.</summary>
    /// <param name="key">The node, or <see langword="null"/> for none.</param>
    public void Select(string? key)
    {
        if (key == _selected.Peek())
        {
            return;
        }

        _selected.Value = key;
        _selectedId = key is null ? null : Tree.Find(key)?.Info.Id;
        if (key is null)
        {
            ForgetNode();
        }

        ReadNow();
    }

    /// <summary>Selects a frame, and asks what has led to it.</summary>
    /// <param name="key">The frame, or <see langword="null"/> for none.</param>
    public async void SelectFrame(long? key)
    {
        if (key == _selectedFrame.Peek())
        {
            return;
        }

        (_selectedFrame.Value, _causes.Value) = (key, null);
        if (key is not { } frame || _frames.Peek() is not { } history || history.IndexOf(frame) is not (>= 0 and var index))
        {
            return;
        }

        var scene = history.Frames[index].Frame.Scene;
        var run = _run.Peek()!;
        FrameCauses causes;
        try
        {
            causes = await run.ReadCausesAsync(history.Window, scene, () => _selectedFrame.Peek() == key);
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            // Then only the recording knows them.
            causes = run.GetKeptCauses(history.Window, scene);
        }

        // The same number can be a frame of another window by now.
        if (_selectedFrame.Peek() == key && ReferenceEquals(_frames.Peek(), history))
        {
            _causes.Value = causes;
        }
    }

    /// <summary>Opens the tree to a node and selects it.</summary>
    /// <param name="node">The node as a call names it.</param>
    /// <returns>The keys from its window to the node in the tree, or <see langword="null"/> when it is gone.</returns>
    public async Task<IReadOnlyList<string>?> FindWayAsync(string node)
    {
        try
        {
            if (Current is not { } run)
            {
                return null;
            }

            var isVisual = _isVisual.Peek();
            var (first, nodes) = await run.AskAsync((client, token) => client.ReadTreeAsync(new TreeQuery(IsVisual: isVisual, MaxNodes: MostNodes, Open: [], Reveal: node), token));
            if (isVisual != _isVisual.Peek())
            {
                return null;
            }

            var way = new List<string>();
            for (var found = nodes.Find(other => other.Node == first.Revealed); found is not null; found = nodes.Find(other => other.Number == found.Parent))
            {
                way.Insert(0, found.Node);
            }

            return way.Count == 0 ? null : way;
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            return null;
        }
    }

    /// <summary>Called with the way to a node that somebody has picked, so that the tree shows it.</summary>
    public event Action<IReadOnlyList<string>>? Revealed;

    /// <summary>Shows a node in the tree.</summary>
    public async Task RevealAsync(string node)
    {
        if (await FindWayAsync(node) is { } way)
        {
            Revealed?.Invoke(way);
        }
    }

    /// <summary>Shows the next node after the selected one whose type, role, name or <c>Id</c> has a text. After the last one it goes on with the first.</summary>
    /// <returns>Whether there is one.</returns>
    public async Task<bool> FindNextAsync(string term)
    {
        try
        {
            if (term.Length == 0 || Current is not { } run)
            {
                return false;
            }

            var (_, nodes) = await run.AskAsync((client, token) => client.ReadTreeAsync(new TreeQuery(IsVisual: _isVisual.Peek(), MaxNodes: MostNodes), token));
            var start = nodes.FindIndex(node => node.Node == _selected.Peek()) + 1;
            for (var i = 0; i < nodes.Count; i++)
            {
                var node = nodes[(start + i) % nodes.Count];
                if (Has(node.Type) || Has(node.Role) || Has(node.Name) || Has(node.Id) || node.Node == term)
                {
                    await RevealAsync(node.Node);
                    return true;
                }
            }
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            // The bar says that the app does not answer.
        }

        return false;

        bool Has(string? text) => text?.Contains(term, StringComparison.OrdinalIgnoreCase) == true;
    }

    /// <summary>Shows the node at a place of the window in the picture.</summary>
    public async Task PickAsync(AppPicture picture, PointF64 place)
    {
        try
        {
            if (Current is { } run
                && (await run.AskAsync((client, token) => client.PickAsync(new PickRequest([new Place(place.X, place.Y)], picture.Window, _isVisual.Peek()), token))).Nodes is [{ } node])
            {
                await RevealAsync(node.Node);
            }
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            // The window of the app has closed.
        }
    }

    /// <summary>Changes a property.</summary>
    /// <param name="node">The node.</param>
    /// <param name="property">The name of the property.</param>
    /// <param name="value">The text of the value.</param>
    /// <param name="change">A name of <see cref="PropertyChange"/>.</param>
    /// <returns>What is wrong, or <see langword="null"/>.</returns>
    public async Task<string?> ChangeAsync(string node, string property, string? value, string change)
    {
        if (Current is not { } run)
        {
            return "There is no connection to the app.";
        }

        try
        {
            var result = await run.AskAsync((client, token) => client.SetPropertyAsync(new PropertyRequest(node, property, value, change), token));
            await ReadDetailsAsync(run);
            return result.IsDone ? null : "The app has refused it.";
        }
        catch (JsonRpcException exception)
        {
            return exception.Message;
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            return "The app has ended.";
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _source.Changed -= OnAppsChanged;
        Leave();
        _end.Cancel();
    }

    // Deep trees in a program that shows a million of something are not for the eye.
    private const int MostNodes = 100_000;

    private static bool IsSameProgram(RunningApp one, RunningApp other) => one.Name == other.Name && one.Program == other.Program;

    /// <summary>Gets whether a call can end so when the app hangs, has ended or has nothing at this place any more.</summary>
    private static bool IsExpected(Exception exception) => exception is JsonRpcException or OperationCanceledException or IOException or ObjectDisposedException;

    private void OnAppsChanged() => Post(async () =>
    {
        await FindAppsAsync();
        await FollowProgramAsync();
    });

    /// <summary>Gets whether somebody sees the list of the apps, or an app that has ended and may start again.</summary>
    private bool IsWaitingForApps => IsShown && IsWindowSeen && !_end.IsCancellationRequested && _link.Peek() is LinkState.None or LinkState.Ended;

    /// <summary>Looks for apps now, and again and again as long as somebody waits for one: the system can tell of them late or never.</summary>
    private async void WaitForApps()
    {
        if (!IsWaitingForApps)
        {
            return;
        }

        await LookForAppsAsync();
        if (_isWaitingForApps)
        {
            return;
        }

        _isWaitingForApps = true;
        while (IsWaitingForApps)
        {
            try
            {
                await Task.Delay(s_timeBetweenLooks, _time, _end.Token);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            if (IsWaitingForApps)
            {
                await LookForAppsAsync();
            }
        }

        _isWaitingForApps = false;
    }

    private async Task LookForAppsAsync()
    {
        var before = Apps.ToArray();
        await FindAppsAsync();

        // One that is there for longer was not the next run, or takes no connection.
        if (!Apps.SequenceEqual(before))
        {
            await FollowProgramAsync();
        }
    }

    /// <summary>Goes on with the next run of a program that has ended. A recording would be lost by this, so it stays until somebody chooses something else.</summary>
    private async Task FollowProgramAsync()
    {
        if (IsShown && !_isRecording.Peek() && _link.Peek() == LinkState.Ended && _run.Peek()?.App is { } app && FindNext(app) is { } next)
        {
            await ConnectAsync(next);
        }
    }

    /// <summary>Gets another run of the same program that nobody looks at yet.</summary>
    private RunningApp? FindNext(RunningApp app) => Apps.FirstOrDefault(other => other.Instance != app.Instance && IsSameProgram(app, other) && !IsElsewhere(other.Instance));

    private void Post(Action action)
    {
        try
        {
            _dispatcher.Post(() =>
            {
                if (!_end.IsCancellationRequested)
                {
                    action();
                }
            });
        }
        catch (InvalidOperationException)
        {
            // The inspector ends too.
        }
    }

    /// <summary>Gets the app when it can be asked.</summary>
    private AppRun? Current => _run.Peek() is { CanAsk: true } run ? run : null;

    /// <summary>The app has closed the connection. What was read stays.</summary>
    private void Lose(AppRun run)
    {
        if (ReferenceEquals(run, _run.Peek()) && !run.Token.IsCancellationRequested)
        {
            Leave();
            (_link.Value, _problem.Value) = (LinkState.Ended, $"{run.App.Name} has ended. What you see is its last state.");
            Post(WaitForApps);
        }
    }

    private void Leave()
    {
        StopWatching();
        StopKeeping();
        if (_run.Peek() is { Token.IsCancellationRequested: false } run)
        {
            run.End();
            _agents.Peek().End();
        }
    }

    /// <summary>Each run of an app has a clock and numbers of its own.</summary>
    private void ForgetFrames()
    {
        (_isRecording.Value, _agents.Value) = (false, new AgentLog());
        (_frames.Value, _selectedFrame.Value, _causes.Value) = (null, null, null);
    }

    private void ForgetApp()
    {
        Tree.Clear();
        (_state.Value, _picture.Value, _selected.Value, _selectedId) = (null, null, null, null);
        ForgetNode();
    }

    private void ForgetNode()
    {
        (_details.Value, _explanation.Value) = (null, []);
    }

    /// <summary>Reads the tree anew, with what was open when it is there.</summary>
    /// <param name="node">The node to show, or <see langword="null"/>.</param>
    private async Task ShowTreeAsync(string? node)
    {
        if (Current is not { } run)
        {
            return;
        }

        var shown = ++_shown;
        IsShowing = true;
        try
        {
            var query = new TreeQuery(IsVisual: _isVisual.Peek(), MaxNodes: MostNodes, Open: []);
            var (_, nodes) = await run.AskAsync((client, token) => client.ReadTreeAsync(query, token));
            if (shown != _shown)
            {
                return;
            }

            Tree.Clear();
            Tree.Update(nodes, []);
            foreach (var root in Tree.Roots.ToArray())
            {
                // What is alone in a window is only around the rest.
                var next = root;
                for (var i = 0; i < MostOnlyChildren && next.Children is { } children; i++)
                {
                    Tree.Expanded.Add(next.Key);
                    await children.LoadAsync();
                    if (shown != _shown || run.Token.IsCancellationRequested)
                    {
                        return;
                    }

                    if (children.Items is not [var only])
                    {
                        break;
                    }

                    next = only;
                }
            }

            if (node is not null)
            {
                await RevealAsync(node);
            }
        }
        catch (JsonRpcException exception) when (exception.Code is InspectedAppErrors.NotAnswering && shown == _shown && run.CanAsk)
        {
            TellHang(exception);
            Run();
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            // The end of the connection says it.
        }
        finally
        {
            if (shown == _shown)
            {
                IsShowing = false;
            }
        }
    }

    /// <summary>Reads what is in a node that somebody opens.</summary>
    private async Task<IReadOnlyList<TreeNode>> LoadAsync(TreeNode node, CancellationToken cancellationToken)
    {
        if (Current is not { } run)
        {
            throw new IOException("There is no connection to the app.");
        }

        var (_, nodes) = await run.AskAsync(async (client, token) =>
        {
            using var either = CancellationTokenSource.CreateLinkedTokenSource(token, cancellationToken);
            return await client.ReadTreeAsync(new TreeQuery(node.Key, _isVisual.Peek(), MaxNodes: MostNodes, Open: [node.Number]), either.Token);
        });
        return Tree.Create(nodes, node.Number);
    }

    /// <summary>
    /// Gets whether the picture follows the pointers of the agents. Then it is read as often as something moves, which costs the app more than a look now and then, and somebody
    /// has asked for that.
    /// </summary>
    private bool HasLivePicture => IsShown && _hasAgents.Peek() && _showsAgents.Peek() && _place.Peek() == InspectorPlace.Tree && (ShowsPicture || _tab.Peek() == DetailTab.Picture);

    private bool IsFollowing => _isLive && Environment.TickCount64 - _agentActed < TimeToFollow;

    private bool NeedsFrames => _isRecording.Peek() || (IsShown && _place.Peek() == InspectorPlace.TimeLine);

    /// <summary>Follows the app faster or slower when the picture needs it.</summary>
    private void WatchPicture()
    {
        if (_isLive != HasLivePicture && _watching is not null)
        {
            Watch();
        }
    }

    /// <summary>Follows the state of the app, with what the window needs now.</summary>
    private void Watch()
    {
        StopWatching();
        _isLive = HasLivePicture;
        if (Current is { } run)
        {
            _isHurried = true;
            _hurry?.TrySetResult();
            _watching = CancellationTokenSource.CreateLinkedTokenSource(run.Token);

            // A recording hears of the frames itself.
            var request = new WatchRequest(IsShown && _isPicking.Peek(), NeedsFrames && !_isRecording.Peek(), _isLive);
            Follow(run, request, state => Show(run, request, state), _watching.Token);
        }
    }

    /// <summary>Follows what the app does as long as it is recorded, whatever the window shows.</summary>
    private void Keep()
    {
        if (Current is { } run)
        {
            _keeping = CancellationTokenSource.CreateLinkedTokenSource(run.Token);
            Follow(run, new WatchRequest(HasFrames: true), state =>
            {
                _kept = state;
                ShowFrames();
                KeepChanges(state.Change);
            }, _keeping.Token);
        }
    }

    private void StopKeeping()
    {
        _keeping?.Cancel();
        _keeping?.Dispose();
        (_keeping, _kept) = (null, null);
    }

    private void StopWatching()
    {
        _watching?.Cancel();
        _watching?.Dispose();
        _watching = null;
    }

    // Like a handler of an event: nobody waits for its end.
    private async void Follow(AppRun run, WatchRequest request, Action<AppState> show, CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var state in run.Client!.WatchAsync(request, cancellationToken))
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                if (state.Last is { } last)
                {
                    run.Add(last);
                    if (last.IsEnd)
                    {
                        // The app waits for this.
                        break;
                    }

                    // It can be the first that is heard of its window.
                    ShowFrames();
                    continue;
                }

                show(state);
            }
        }
        catch (JsonRpcException exception) when (!cancellationToken.IsCancellationRequested && _link.Peek() != LinkState.Ended)
        {
            // Without a word the window would look as if nothing happened in the app. When the connection has ended, that is said right after this.
            _problem.Value = $"{run.App.Name} does not tell of its changes any more: {exception.Message}";
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            // The connection has ended, which is heard of in another way.
        }
    }

    /// <summary>Shows what the app has told of itself, and reads what is different.</summary>
    private void Show(AppRun run, WatchRequest request, AppState state)
    {
        var before = _state.Peek();
        _state.Value = state;
        (_link.Value, _problem.Value) = state.Activity is { } activity
            ? (LinkState.Hanging, $"{run.App.Name} does not answer. Its UI thread works on this: {activity}")
            : (LinkState.Connected, null);
        if (request.HasPointer && state.PointerTarget is { } target && target != before?.PointerTarget)
        {
            Pick(target);
        }

        if (request.HasFrames)
        {
            ShowFrames();
        }

        var isAgent = state.Agents != _agentChange || !ReferenceEquals(_agentsOf, run);
        if (isAgent && IsShown)
        {
            (_agentsOf, _agentChange) = (run, state.Agents);
            _agentActed = Environment.TickCount64;
            ReadAgents();
        }

        if (state.Activity is null)
        {
            if (IsFollowing)
            {
                ReadLivePicture();
            }

            if (!isAgent || before is null || !before.Windows.SequenceEqual(state.Windows) || before with { Windows = state.Windows, Agents = state.Agents, Frames = state.Frames } != state)
            {
                Read();
            }
        }
    }

    /// <summary>Reads the frames of the window that somebody has chosen, or of the first one.</summary>
    private void ShowFrames()
    {
        if (NeedsFrames)
        {
            FramesWindow ??= FrameWindows.FirstOrDefault();
            ReadFrames();
        }
    }

    /// <summary>Reads who is connected and what they do. This does not touch the UI thread of the app either.</summary>
    private async void ReadAgents()
    {
        _areAgentsOld = true;
        if (_isReadingAgents || !_hasAgents.Peek() || !IsShown)
        {
            return;
        }

        _isReadingAgents = true;
        try
        {
            while (_areAgentsOld && _hasAgents.Peek() && IsShown && Current is { } run)
            {
                _areAgentsOld = false;
                try
                {
                    _agents.Peek().Add(await run.AskAsync(static (client, token) => client.GetAgentsAsync(token)));
                }
                catch (Exception exception) when (IsExpected(exception))
                {
                    // The connection has ended, or there is another one, which is asked in the next round.
                }

                await Task.Delay(s_timeBetweenAgents, _end.Token);
            }
        }
        catch (OperationCanceledException)
        {
            // The window has closed.
        }
        finally
        {
            _isReadingAgents = false;
        }
    }

    /// <summary>Reads the picture as often as an agent moves in it.</summary>
    private async void ReadLivePicture()
    {
        _isLiveOld = true;
        if (_isReadingLive)
        {
            return;
        }

        _isReadingLive = true;
        try
        {
            while (_isLiveOld && _isLive && Current is { } run)
            {
                _isLiveOld = false;
                var start = Stopwatch.GetTimestamp();
                try
                {
                    Show(await ReadPictureAsync(run, _selected.Peek()));
                }
                catch (Exception exception) when (IsExpected(exception))
                {
                    // The window is hidden or the app has ended. The next state brings the picture.
                }

                var rest = s_timeBetweenPictures - Stopwatch.GetElapsedTime(start);
                await Task.Delay(rest > TimeSpan.Zero ? rest : TimeSpan.Zero, _end.Token);
            }
        }
        catch (OperationCanceledException)
        {
            // The window has closed.
        }
        finally
        {
            _isReadingLive = false;
        }
    }

    /// <summary>Reads the frames that are new. This does not touch the UI thread of the app, so it also works while that one hangs.</summary>
    private async void ReadFrames()
    {
        if (Current is not { } run)
        {
            return;
        }

        run.HasNewFrames = true;
        if (run.IsReadingFrames)
        {
            return;
        }

        run.IsReadingFrames = true;
        try
        {
            var hasWaited = false;
            while (NeedsFrames && run.CanAsk && _frames.Peek() is { } history && (run.HasNewFrames || (history.IsWaiting && !hasWaited)))
            {
                hasWaited = !run.HasNewFrames;
                if (hasWaited)
                {
                    // The GPU and the display tell of the last frame when it is over, and no other one says that the app has more.
                    await Task.Delay(TimeSpan.FromMilliseconds(250), run.Token);
                    if (!NeedsFrames)
                    {
                        break;
                    }
                }

                // Somebody can have chosen another window meanwhile.
                run.HasNewFrames = false;
                await (_isRecording.Peek() ? run.ReadAllFramesAsync((_kept ?? _state.Peek())?.Windows ?? []) : run.ReadFramesAsync(_frames.Peek() ?? history));
            }
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            // The window of the app has closed, or the connection.
        }
        finally
        {
            run.IsReadingFrames = false;
        }
    }

    /// <summary>Reads the changes that are new, while the recording is on.</summary>
    /// <param name="newest">The number of the newest one.</param>
    private async void KeepChanges(long newest)
    {
        if (!_isRecording.Peek() || Current is not { IsKeeping: false } run)
        {
            return;
        }

        run.IsKeeping = true;
        try
        {
            await run.KeepChangesAsync(newest, _isRecording.Peek);
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            // The app hangs or has ended, which the bar says.
        }
        finally
        {
            run.IsKeeping = false;
        }
    }

    /// <summary>
    /// Reads what a recording would have now, or <see langword="null"/> when there is no app, or another one meanwhile. What an app that has ended had told before is
    /// still there.
    /// </summary>
    public async Task<RecordingDraft?> CreateDraftAsync()
    {
        if (_run.Peek() is not { } run)
        {
            return null;
        }

        var draft = await run.CreateDraftAsync(() => _state.Peek()?.Windows ?? [], () => _isVisual.Peek() ? Tree.GetAll().ConvertAll(RecordingDraft.CreateNode) : [], IsExpected);
        return ReferenceEquals(run, _run.Peek()) && !_end.IsCancellationRequested ? draft : null;
    }

    /// <summary>Writes a recording into a file.</summary>
    /// <param name="draft">What the person has seen.</param>
    /// <param name="texts">The texts that may be in it.</param>
    /// <param name="file">The file.</param>
    /// <returns>What is wrong in a sentence, or <see langword="null"/>. It goes on when the tab closes: somebody has chosen to keep this.</returns>
    public Task<string?> SaveAsync(RecordingDraft draft, RecordingTexts texts, FileGrant file)
    {
        var saving = WriteAsync(draft, texts, file);
        Saving = Task.WhenAll(Saving, saving);
        return saving;
    }

    /// <summary>Gets what ends when each file is written.</summary>
    public Task Saving { get; private set; } = Task.CompletedTask;

    private async Task<string?> WriteAsync(RecordingDraft draft, RecordingTexts texts, FileGrant file)
    {
        try
        {
            // The dialogs can have been open for a long time.
            var now = await CreateDraftAsync();
            var recording = draft.Create(texts, now is not null && ReferenceEquals(now.Run, draft.Run) ? now : draft with { HasApp = false });
            await Task.Run(async () =>
            {
                var bytes = RecordingFile.Write(recording);
                await using var stream = await file.OpenWriteAsync(CancellationToken.None);
                await stream.WriteAsync(bytes);
            });
            return null;
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return exception.Message;
        }
    }

    /// <summary>Reads the exceptions and warnings of the app.</summary>
    public async Task<IReadOnlyList<string>> ReadMessagesAsync()
    {
        try
        {
            return Current is { } run ? (await run.AskAsync(static (client, token) => client.GetMessagesAsync(token))).Lines : [];
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            return [];
        }
    }

    /// <summary>Shows a node when the pointer stays on it.</summary>
    private async void Pick(string target)
    {
        var pick = ++_pick;
        try
        {
            await Task.Delay(PickTime, _time, _end.Token);
            if (pick == _pick && IsShown && _isPicking.Peek() && _state.Peek()?.PointerTarget == target)
            {
                await RevealAsync(target);
            }
        }
        catch (OperationCanceledException)
        {
            // The window has closed.
        }
    }

    /// <summary>Reads what the window shows of the node without a rest before it: somebody has asked for it.</summary>
    private void ReadNow()
    {
        (_isNodeOld, _isHurried) = (true, true);
        _hurry?.TrySetResult();
        Run();
    }

    /// <summary>Reads all that the window shows, now or after the last look has paid for itself.</summary>
    private void Read()
    {
        (_isTreeOld, _isNodeOld) = (true, true);
        Run();
    }

    private async void Run()
    {
        if (_isReading)
        {
            return;
        }

        _isReading = true;
        try
        {
            while (IsShown && _place.Peek() == InspectorPlace.Tree && (_isTreeOld || _isNodeOld) && Current is { } run)
            {
                (var isTreeOld, _isTreeOld, _isNodeOld, _isHurried) = (_isTreeOld, false, false, false);
                var start = Stopwatch.GetTimestamp();
                try
                {
                    if (isTreeOld)
                    {
                        await ReadTreeAsync(run);
                    }

                    await ReadDetailsAsync(run);
                    if (isTreeOld && !_isTreeOld && _link.Peek() == LinkState.Hanging && _state.Peek()?.Activity is null)
                    {
                        (_link.Value, _problem.Value) = (LinkState.Connected, null);
                    }
                }
                catch (JsonRpcException exception) when (exception.Code is InspectedAppErrors.NotAnswering && run.CanAsk)
                {
                    TellHang(exception);
                }
                catch (Exception exception) when (IsExpected(exception))
                {
                    // The end of the connection says it, or the next state brings another look.
                }

                if (!_isHurried)
                {
                    _hurry = new TaskCompletionSource();
                    var rest = Stopwatch.GetElapsedTime(start) * PartOfTime;
                    await Task.WhenAny(Task.Delay(rest < s_longestWait ? rest : s_longestWait, _end.Token), _hurry.Task);
                    _hurry = null;
                    _end.Token.ThrowIfCancellationRequested();
                }
            }
        }
        catch (OperationCanceledException)
        {
            // The window has closed.
        }
        finally
        {
            _isReading = false;
        }
    }

    /// <summary>
    /// The UI thread of the app does not answer. The stream names the input on which it works, but it knows only of inputs. So the inspector asks again until there is an
    /// answer, which takes nothing from an app that hangs.
    /// </summary>
    private void TellHang(JsonRpcException exception)
    {
        (_isTreeOld, _isNodeOld) = (true, true);
        if (_link.Peek() == LinkState.Connected)
        {
            (_link.Value, _problem.Value) = (LinkState.Hanging, $"{App?.Name} does not answer. {exception.Message}");
        }
    }

    private async Task ReadTreeAsync(AppRun run)
    {
        if (Tree.Roots.Count == 0)
        {
            // The app has hung when somebody connected, or had no window.
            if (!IsShowing)
            {
                await ShowTreeAsync(_selectedId is null ? null : $"#{_selectedId}");
            }

            return;
        }

        var (isVisual, open) = (_isVisual.Peek(), Tree.GetOpen());
        var (_, nodes) = await run.AskAsync((client, token) => client.ReadTreeAsync(new TreeQuery(IsVisual: isVisual, MaxNodes: MostNodes, Open: open), token));
        if (isVisual != _isVisual.Peek())
        {
            return;
        }

        // An app ends with its last window. When it has none it is about to end, and its last state stays.
        if (nodes.Count > 0)
        {
            Tree.Update(nodes, open);

            // What was opened meanwhile can be older than the change for which the tree is read.
            _isTreeOld |= Tree.GetOpen().Except(open).Any();
        }
    }

    /// <summary>Reads what the window shows of the selected node.</summary>
    private async Task ReadDetailsAsync(AppRun run)
    {
        var (node, tab) = (_selected.Peek(), _tab.Peek());
        var hasPicture = ShowsPicture || tab == DetailTab.Picture;
        if (!IsShown || (node is null && !hasPicture))
        {
            return;
        }

        try
        {
            var details = node is null ? null : await run.AskAsync((client, token) => client.ReadDetailsAsync(node, token));
            if (!IsShown)
            {
                return;
            }

            var lines = tab == DetailTab.Why && node is not null ? (await run.AskAsync((client, token) => client.ExplainAsync(new ExplainQuery(node), token))).Lines : null;
            var picture = hasPicture && !IsFollowing ? await ReadPictureAsync(run, node) : null;
            if (node != _selected.Peek())
            {
                return;
            }

            _details.Value = details;
            _explanation.Value = lines ?? _explanation.Peek();
            Show(picture);
        }
        catch (JsonRpcException exception) when (exception.Code is InspectedAppErrors.NotFound && node is not null)
        {
            if (node == _selected.Peek() && (await run.AskAsync(static (client, token) => client.GetTreeAsync(new TreeQuery(IsVisual: true, Open: []), token))).Nodes.Count > 0)
            {
                // It has left its window. The tree says so too.
                ForgetNode();
            }
        }
        catch (JsonRpcException exception) when (exception.Code is InspectedAppErrors.NotReady or InspectedAppErrors.NotVisible)
        {
            // The window is hidden or new. The next state brings the picture.
        }
    }

    /// <summary>Shows a picture, but not in the place of one that was asked for later.</summary>
    private void Show(AppPicture? picture)
    {
        if (picture is not null && picture.Number > (_picture.Peek()?.Number ?? 0))
        {
            _picture.Value = picture;
        }
    }

    private async Task<AppPicture?> ReadPictureAsync(AppRun run, string? node)
    {
        var number = ++_lastPicture;

        // The whole window, so that somebody can pick another node in it.
        var own = GetWindow(node);
        var windows = _state.Peek()?.Windows ?? [];

        // Who follows the agents sees the window in which one of them works.
        var window = _isLive && _agents.Peek() is { Connected.Count: > 0 } agents && agents.Work is [.., var last] && windows.Any(other => other.Window == last.Step.Window)
            ? last.Step.Window : own ?? windows.FirstOrDefault()?.Window;
        if (window is null)
        {
            return null;
        }

        // An older app does not know the word.
        bool? hasPointers = _hasAgents.Peek() && _showsAgents.Peek() ? true : null;
        var (data, info) = await run.AskAsync((client, token) => client.ReadPictureAsync(new CaptureRequest(window, Padding: 0, HasPointers: hasPointers), token));
        var bitmap = _isLive ? await Task.Run(() => Bitmap.Decode(data)) : Bitmap.Decode(data);
        run.Token.ThrowIfCancellationRequested();
        return new AppPicture(window, info, bitmap, window == own, number, hasPointers == true);
    }

    /// <summary>Gets the window of a node of the tree.</summary>
    private string? GetWindow(string? node)
    {
        foreach (var root in Tree.Roots)
        {
            if (node is not null && (root.Key == node || (root.Children is { } children && Contains(children.Items, node))))
            {
                return root.Key;
            }
        }

        return null;

        static bool Contains(BindableList<TreeNode> nodes, string key)
            => nodes.Any(node => node.Key == key || (node.Children is { } children && Contains(children.Items, key)));
    }
}

/// <summary>How the inspector and the app stand to each other.</summary>
internal enum LinkState
{
    /// <summary>Nobody has chosen an app.</summary>
    None,

    /// <summary>The connection opens.</summary>
    Connecting,

    /// <summary>The app answers.</summary>
    Connected,

    /// <summary>The app is there, and its UI thread does not answer.</summary>
    Hanging,

    /// <summary>The app has ended, or there was no connection.</summary>
    Ended,
}

/// <summary>What the window shows.</summary>
internal enum InspectorPlace
{
    /// <summary>The tree and one node.</summary>
    Tree,

    /// <summary>The frames and one of them.</summary>
    TimeLine,
}

/// <summary>What the window shows of the selected node.</summary>
internal enum DetailTab
{
    Properties,
    Layout,
    Why,
    Picture,
}

/// <summary>A picture of a window of the app.</summary>
/// <param name="Window">The window.</param>
/// <param name="Info">Which part of it.</param>
/// <param name="Bitmap">The picture.</param>
/// <param name="HasNode">Whether the selected node is in this window.</param>
/// <param name="Number">Which one it is, in the order in which they were asked for.</param>
/// <param name="HasPointers">Whether it was asked for with the pointers of the agents.</param>
internal sealed record AppPicture(string Window, CaptureInfo Info, Bitmap Bitmap, bool HasNode = true, int Number = 0, bool HasPointers = false);
