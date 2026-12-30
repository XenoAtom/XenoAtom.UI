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
    private const int PartOfTime = 19;
    private const int MostOnlyChildren = 6;

    private static readonly TimeSpan s_longestWait = TimeSpan.FromSeconds(5);

    /// <summary>How long the pointer rests on a node before it is picked. Who goes on to the inspector does not rest on the way.</summary>
    internal static readonly TimeSpan PickTime = TimeSpan.FromMilliseconds(400);

    private readonly IAppSource _source;
    private readonly TimeProvider _time;
    private readonly Dispatcher _dispatcher;
    private readonly CancellationTokenSource _end = new();
    private readonly State<RunningApp?> _app = new(null);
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
    private readonly State<DetailTab> _tab = new(DetailTab.Properties);
    private readonly State<InspectorPlace> _place = new(InspectorPlace.Tree);
    private readonly State<FrameHistory?> _frames = new(null);
    private readonly State<long?> _selectedFrame = new(null);
    private readonly State<FrameCauses?> _causes = new(null);

    // The frames of each window that somebody has looked at.
    private readonly Dictionary<string, FrameHistory> _histories = [];

    private readonly State<bool> _isRecording = new(false);
    private readonly State<bool> _isRecorded = new(false);

    // The changes since the recording was turned on, without values: a value can become a secret later, and then nobody tells it to the inspector.
    private readonly List<ChangeInfo> _kept = [];
    private bool _isKeeping;
    private bool _isReadingFrames;
    private bool _hasNewFrames;

    private IInspectedApp? _client;

    // One for the connection, and one in it for the stream, which begins again with another request.
    private CancellationTokenSource? _connected;
    private CancellationTokenSource? _watching;
    private bool _isReading;
    private bool _isShowing;
    private bool _isTreeOld;
    private bool _isNodeOld;

    // Ends the rest after a look, because somebody waits for the next one.
    private TaskCompletionSource? _hurry;
    private bool _isHurried;
    private int _pick;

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
    public RunningApp? App => _app.Value;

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
    public bool IsShowing => _isShowing;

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

    /// <summary>Gets the frames of the window in <see cref="FramesWindow"/>, or <see langword="null"/> before somebody has looked at them.</summary>
    public FrameHistory? Frames => _frames.Value;

    /// <summary>Gets or sets the window whose frames are shown. By default it is the first one.</summary>
    public string? FramesWindow
    {
        get => _frames.Value?.Window;
        set
        {
            if (value is not null && value != _frames.Peek()?.Window)
            {
                if (!_histories.TryGetValue(value, out var history))
                {
                    _histories.Add(value, history = new FrameHistory(value));
                }

                SelectFrame(null);
                _frames.Value = history;
                ReadFrames();
            }
        }
    }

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
                ReadNow();
            }
        }
    }

    /// <summary>Reads the list of the apps that run.</summary>
    public async Task FindAppsAsync()
    {
        var apps = await Task.Run(_source.Find);
        if (!_end.IsCancellationRequested && !Apps.SequenceEqual(apps.Reverse()))
        {
            Apps.Clear();
            Apps.AddRange(apps.Reverse());
        }
    }

    /// <summary>Shows an app.</summary>
    /// <param name="app">The app.</param>
    /// <returns>A task that ends when its tree is here, or when that was not possible. It does not fail.</returns>
    public Task ConnectAsync(RunningApp app) => ConnectAsync(app, recorded: null);

    /// <summary>Shows a recording in the place of an app.</summary>
    /// <param name="file">The file.</param>
    /// <returns>A task that ends when it is here. It does not fail: <see cref="Problem"/> says what is wrong, and what was shown before stays.</returns>
    public async Task OpenAsync(FileGrant file)
    {
        try
        {
            var recording = await Task.Run(async () =>
            {
                await using var stream = await file.OpenReadAsync(_end.Token);
                return RecordingFile.Read(stream);
            }, _end.Token);
            await OpenAsync(recording);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            _problem.Value = $"{file.Name} cannot be opened. {exception.Message}";
        }
        catch (OperationCanceledException)
        {
            // The window has closed.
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
        var isSame = _app.Peek() is { } before && IsSameProgram(before, app);
        var selected = isSame ? _selectedId : null;
        Leave();
        var connected = _connected = CancellationTokenSource.CreateLinkedTokenSource(_end.Token);
        ForgetFrames();
        (_app.Value, _link.Value, _problem.Value, _isRecorded.Value) = (app, LinkState.Connecting, null, recorded is not null);
        if (recorded is not null)
        {
            // It has no other tree.
            _isVisual.Value = true;
        }

        try
        {
            var link = recorded?.Connect() ?? await _source.ConnectAsync(app, connected.Token);
            if (connected.IsCancellationRequested)
            {
                await link.Connection.DisposeAsync();
                return;
            }

            // Whoever ends the connection, the app or the window, comes here.
            connected.Token.Register(() => _ = link.Connection.DisposeAsync().AsTask());
            link.Closed.Register(() => Post(() => Lose(connected)));
            var info = await link.App.GetInfoAsync(connected.Token);
            if (info.Version < LeastVersion)
            {
                Leave();
                (_link.Value, _problem.Value) = (LinkState.Ended, $"{app.Name} uses an older version of XenoAtom.UI.Mcp than the inspector. Update the package in the app.");
                return;
            }

            (_client, _isReadOnly.Value, _link.Value) = (link.App, info.IsReadOnly, LinkState.Connected);
            Watch();
            await ShowTreeAsync(selected is null ? null : $"#{selected}");
        }
        catch (OperationCanceledException) when (connected.IsCancellationRequested)
        {
            // Another app was chosen, or the window has closed.
        }
        catch (Exception exception) when (exception is IOException or JsonRpcException or ObjectDisposedException)
        {
            if (ReferenceEquals(connected, _connected))
            {
                Leave();
                (_link.Value, _problem.Value) = (LinkState.Ended, exception.Message);
            }
        }
    }

    /// <summary>Connects to the same app again, or to the one that runs in its place.</summary>
    public async Task ConnectAgainAsync()
    {
        await FindAppsAsync();
        if (_app.Peek() is not { } app)
        {
            return;
        }

        if ((Apps.FirstOrDefault(other => other.Instance == app.Instance) ?? Apps.FirstOrDefault(other => IsSameProgram(app, other))) is { } running)
        {
            await ConnectAsync(running);
        }
        else if (_link.Peek() == LinkState.Ended)
        {
            _problem.Value = $"{app.Name} does not run. When it starts, the inspector connects by itself.";
        }
    }

    /// <summary>Goes back to the list of the apps.</summary>
    public void Disconnect()
    {
        Leave();
        (_app.Value, _link.Value, _problem.Value, _state.Value, _isRecorded.Value) = (null, LinkState.None, null, null, false);
        Tree.Clear();
        (_selected.Value, _selectedId) = (null, null);
        ForgetNode();
        ForgetFrames();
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
        // The app keeps only its last changes, so the answer can be that they are gone.
        var changes = new List<ChangeInfo>();
        try
        {
            if (_client is { } client && _connected is { } connected)
            {
                for (var (page, after) = (default(ChangePage), 0L); page is null || page.HasMore; after = page.Changes[^1].Number)
                {
                    page = await client.GetChangesAsync(new ChangeQuery(after, history.Window, scene), connected.Token);
                    changes.AddRange(page.Changes);
                    if (page.Changes.Count == 0)
                    {
                        break;
                    }
                }
            }
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            // Then nobody knows them.
        }

        if (_selectedFrame.Peek() == key)
        {
            _causes.Value = new FrameCauses(scene, changes.Count > 0 ? changes : FrameCauses.Select(_kept, history.Window, scene));
        }
    }

    /// <summary>Opens the tree to a node and selects it.</summary>
    /// <param name="node">The node as a call names it.</param>
    /// <returns>The keys from its window to the node in the tree, or <see langword="null"/> when it is gone.</returns>
    public async Task<IReadOnlyList<string>?> FindWayAsync(string node)
    {
        try
        {
            if (_client is not { } client || _connected is not { } connected)
            {
                return null;
            }

            var (first, nodes) = await client.ReadTreeAsync(new TreeQuery(IsVisual: _isVisual.Peek(), MaxNodes: MostNodes, Open: [], Reveal: node), connected.Token);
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
            if (term.Length == 0 || _client is not { } client || _connected is not { } connected)
            {
                return false;
            }

            var (_, nodes) = await client.ReadTreeAsync(new TreeQuery(IsVisual: _isVisual.Peek(), MaxNodes: MostNodes), connected.Token);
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
            if (_client is { } client && _connected is { } connected
                && (await client.PickAsync(new PickRequest([new Place(place.X, place.Y)], picture.Window, _isVisual.Peek()), connected.Token)).Nodes is [{ } node])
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
        if (_client is not { } client || _connected is not { } connected)
        {
            return "There is no connection to the app.";
        }

        try
        {
            var result = await client.SetPropertyAsync(new PropertyRequest(node, property, value, change), connected.Token);
            await ReadDetailsAsync(client, connected.Token);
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
        _end.Cancel();
        _source.Dispose();
    }

    // Deep trees in a program that shows a million of something are not for the eye.
    private const int MostNodes = 100_000;

    private static bool IsSameProgram(RunningApp one, RunningApp other) => one.Name == other.Name && one.Program == other.Program;

    /// <summary>Gets whether a call can end so when the app hangs, has ended or has nothing at this place any more.</summary>
    private static bool IsExpected(Exception exception) => exception is JsonRpcException or OperationCanceledException or IOException or ObjectDisposedException;

    private void OnAppsChanged() => Post(async () =>
    {
        await FindAppsAsync();
        if (_link.Peek() == LinkState.Ended && _app.Peek() is { } app && Apps.FirstOrDefault(other => other.Instance != app.Instance && IsSameProgram(app, other)) is { } next)
        {
            await ConnectAsync(next);
        }
    });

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

    /// <summary>The app has closed the connection. What was read stays.</summary>
    private void Lose(CancellationTokenSource connected)
    {
        if (ReferenceEquals(connected, _connected))
        {
            Leave();
            (_link.Value, _problem.Value) = (LinkState.Ended, $"{_app.Peek()?.Name} has ended. What you see is its last state.");
            Post(async () => await FindAppsAsync());
        }
    }

    private void Leave()
    {
        var connected = _connected;
        (_client, _connected, _watching) = (null, null, null);
        connected?.Cancel();
    }

    /// <summary>Each run of an app has a clock and numbers of its own.</summary>
    private void ForgetFrames()
    {
        _histories.Clear();
        _kept.Clear();
        _isRecording.Value = false;
        (_frames.Value, _selectedFrame.Value, _causes.Value) = (null, null, null);
    }

    private void ForgetNode()
    {
        (_details.Value, _explanation.Value) = (null, []);
    }

    /// <summary>Reads the tree anew, with what was open when it is there.</summary>
    /// <param name="node">The node to show, or <see langword="null"/>.</param>
    private async Task ShowTreeAsync(string? node)
    {
        if (_client is not { } client || _connected is not { } connected)
        {
            return;
        }

        _isShowing = true;
        try
        {
            var query = new TreeQuery(IsVisual: _isVisual.Peek(), MaxNodes: MostNodes, Open: []);
            var (_, nodes) = await client.ReadTreeAsync(query, connected.Token);
            Tree.Clear();
            Tree.Update(nodes);
            foreach (var root in Tree.Roots.ToArray())
            {
                // What is alone in a window is only around the rest.
                var next = root;
                for (var i = 0; i < MostOnlyChildren && next.Children is { } children; i++)
                {
                    Tree.Expanded.Add(next.Key);
                    await children.LoadAsync();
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
        catch (JsonRpcException exception) when (exception.Code is InspectedAppErrors.NotAnswering)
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
            _isShowing = false;
        }
    }

    /// <summary>Reads what is in a node that somebody opens.</summary>
    private async Task<IReadOnlyList<TreeNode>> LoadAsync(TreeNode node, CancellationToken cancellationToken)
    {
        if (_client is not { } client)
        {
            throw new IOException("There is no connection to the app.");
        }

        var (_, nodes) = await client.ReadTreeAsync(new TreeQuery(node.Key, _isVisual.Peek(), MaxNodes: MostNodes, Open: [node.Number]), cancellationToken);
        return Tree.Create(nodes, node.Number);
    }

    /// <summary>Follows the state of the app, with what the window needs now.</summary>
    private void Watch()
    {
        _watching?.Cancel();
        if (_client is { } client && _connected is { } connected)
        {
            _isHurried = true;
            _hurry?.TrySetResult();
            _watching = CancellationTokenSource.CreateLinkedTokenSource(connected.Token);
            Follow(client, new WatchRequest(_isPicking.Peek(), _place.Peek() == InspectorPlace.TimeLine || _isRecording.Peek()), _watching.Token);
        }
    }

    // Like a handler of an event: nobody waits for its end.
    private async void Follow(IInspectedApp client, WatchRequest request, CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var state in client.WatchAsync(request, cancellationToken))
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                var before = _state.Peek();
                _state.Value = state;
                (_link.Value, _problem.Value) = state.Activity is { } activity
                    ? (LinkState.Hanging, $"{_app.Peek()?.Name} does not answer. Its UI thread works on this: {activity}")
                    : (LinkState.Connected, null);
                if (request.HasPointer && state.PointerTarget is { } target && target != before?.PointerTarget)
                {
                    Pick(target);
                }

                if (request.HasFrames)
                {
                    FramesWindow ??= state.Windows.FirstOrDefault()?.Window;
                    ReadFrames();
                    KeepChanges();
                }

                if (state.Activity is null)
                {
                    Read();
                }
            }
        }
        catch (JsonRpcException exception) when (!cancellationToken.IsCancellationRequested && _link.Peek() != LinkState.Ended)
        {
            // Without a word the window would look as if nothing happened in the app. When the connection has ended, that is said right after this.
            _problem.Value = $"{_app.Peek()?.Name} does not tell of its changes any more: {exception.Message}";
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            // The connection has ended, which is heard of in another way.
        }
    }

    /// <summary>Reads the frames that are new. This does not touch the UI thread of the app, so it also works while that one hangs.</summary>
    private async void ReadFrames()
    {
        _hasNewFrames = true;
        if (_isReadingFrames)
        {
            return;
        }

        _isReadingFrames = true;
        try
        {
            var hasWaited = false;
            while ((_place.Peek() == InspectorPlace.TimeLine || _isRecording.Peek()) && _frames.Peek() is { } history && _client is { } client && _connected is { } connected && (_hasNewFrames || (history.IsWaiting && !hasWaited)))
            {
                if (!_hasNewFrames)
                {
                    // The GPU and the display tell of the last frame when it is over, and no other one says that the app has more.
                    hasWaited = true;
                    await Task.Delay(TimeSpan.FromMilliseconds(250), _end.Token);
                }

                _hasNewFrames = false;
                if (_isRecording.Peek())
                {
                    await ReadAllFramesAsync(client, connected.Token);
                }
                else
                {
                    await ReadFramesAsync(client, history, connected.Token);
                }
            }
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            // The window of the app has closed, or the connection.
        }
        finally
        {
            _isReadingFrames = false;
        }
    }

    private static async Task ReadFramesAsync(IInspectedApp client, FrameHistory history, CancellationToken cancellationToken)
    {
        FramePage page;
        do
        {
            page = await client.GetFramesAsync(history.Next, cancellationToken);
            history.Add(page);
        }
        while (page.HasMore);
    }

    private async Task ReadAllFramesAsync(IInspectedApp client, CancellationToken cancellationToken)
    {
        foreach (var window in _state.Peek()?.Windows ?? [])
        {
            if (!_histories.TryGetValue(window.Window, out var history))
            {
                _histories.Add(window.Window, history = new FrameHistory(window.Window));
            }

            try
            {
                await ReadFramesAsync(client, history, cancellationToken);
            }
            catch (JsonRpcException exception) when (exception.Code == InspectedAppErrors.NotFound)
            {
                // It has closed meanwhile. Its frames until now stay.
            }
        }
    }

    /// <summary>Reads the changes that are new, while the recording is on.</summary>
    private async void KeepChanges()
    {
        if (!_isRecording.Peek() || _isKeeping || _client is not { } client || _connected is not { } connected)
        {
            return;
        }

        _isKeeping = true;
        try
        {
            while (_isRecording.Peek() && _state.Peek()?.Change is { } newest && GetLast() is var last && newest > last)
            {
                var changes = await ReadChangesAsync(client, last, connected.Token);
                if (changes.Count == 0 || connected.IsCancellationRequested)
                {
                    break;
                }

                _kept.AddRange(changes.Select(RecordingDraft.WithoutValues));
                if (_kept.Count > RecordingFile.MaxEntries)
                {
                    _kept.RemoveRange(0, _kept.Count - (RecordingFile.MaxEntries * 9 / 10));
                }
            }
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            // The app hangs or has ended, which the bar says.
        }
        finally
        {
            _isKeeping = false;
        }

        long GetLast() => _kept is [.., var last] ? last.Number : 0;
    }

    private static async Task<List<ChangeInfo>> ReadChangesAsync(IInspectedApp client, long after, CancellationToken cancellationToken)
    {
        var changes = new List<ChangeInfo>();
        ChangePage page;
        do
        {
            page = await client.GetChangesAsync(new ChangeQuery(after), cancellationToken);
            changes.AddRange(page.Changes);
            after = page.Changes is [.., var last] ? last.Number : after;
        }
        while (page is { HasMore: true, Changes.Count: > 0 });
        return changes;
    }

    /// <summary>Reads what a recording would have now, or <see langword="null"/> when there is no app. What an app that has ended had told before is still there.</summary>
    public async Task<RecordingDraft?> CreateDraftAsync()
    {
        if (_app.Peek() is not { } app)
        {
            return null;
        }

        IReadOnlyList<ChangeInfo> changes = [];
        IReadOnlyList<string> messages = [];
        List<RecordedNode>? nodes = null;
        var hasApp = false;
        try
        {
            if (_client is { } client && _connected is { } connected)
            {
                await ReadAllFramesAsync(client, connected.Token);
                nodes = [.. (await client.ReadTreeAsync(new TreeQuery(IsVisual: true, MaxNodes: MostNodes), connected.Token)).Nodes.Select(RecordingDraft.CreateNode)];
                changes = await ReadChangesAsync(client, 0, connected.Token);
                messages = (await client.GetMessagesAsync(connected.Token)).Lines;
                hasApp = true;
            }
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            // Without the app there is no text of it.
            (changes, messages) = ([], []);
        }

        var first = changes is [var oldest, ..] ? oldest.Number : long.MaxValue;
        var windows = _state.Peek()?.Windows ?? [];
        var histories = _histories.Values.Where(static history => history.Frames.Count > 0).ToArray();
        return new RecordingDraft(
            new Recording(
                Recording.FormatName,
                Recording.NewestVersion,
                app.Name,
                windows,
                [.. histories.Select(history => RecordingDraft.CreateFrames(history, RecordingFile.MaxEntries / histories.Length))],
                [.. _kept.TakeWhile(change => change.Number < first), .. changes],
                messages,
                nodes ?? (_isVisual.Peek() ? Tree.GetAll().ConvertAll(RecordingDraft.CreateNode) : [])),
            hasApp);
    }

    /// <summary>Writes a recording into a file.</summary>
    /// <param name="draft">What the person has seen.</param>
    /// <param name="texts">The texts that may be in it.</param>
    /// <param name="file">The file.</param>
    /// <returns>What is wrong in a sentence, or <see langword="null"/>.</returns>
    public async Task<string?> SaveAsync(RecordingDraft draft, RecordingTexts texts, FileGrant file)
    {
        try
        {
            // The dialogs can have been open for a long time.
            var recording = draft.Create(texts, await CreateDraftAsync() ?? draft with { HasApp = false });
            await Task.Run(async () =>
            {
                var bytes = RecordingFile.Write(recording);
                await using var stream = await file.OpenWriteAsync(_end.Token);
                await stream.WriteAsync(bytes, _end.Token);
            }, _end.Token);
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
            return _client is { } client && _connected is { } connected ? (await client.GetMessagesAsync(connected.Token)).Lines : [];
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
            if (pick == _pick && _isPicking.Peek() && _state.Peek()?.PointerTarget == target)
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
            while (_place.Peek() == InspectorPlace.Tree && (_isTreeOld || _isNodeOld) && _client is { } client && _connected is { } connected)
            {
                (var isTreeOld, _isTreeOld, _isNodeOld, _isHurried) = (_isTreeOld, false, false, false);
                var start = Stopwatch.GetTimestamp();
                try
                {
                    if (isTreeOld)
                    {
                        await ReadTreeAsync(client, connected.Token);
                    }

                    await ReadDetailsAsync(client, connected.Token);
                    if (isTreeOld && !_isTreeOld && _link.Peek() == LinkState.Hanging && _state.Peek()?.Activity is null)
                    {
                        (_link.Value, _problem.Value) = (LinkState.Connected, null);
                    }
                }
                catch (JsonRpcException exception) when (exception.Code is InspectedAppErrors.NotAnswering && ReferenceEquals(connected, _connected))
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
            (_link.Value, _problem.Value) = (LinkState.Hanging, $"{_app.Peek()?.Name} does not answer. {exception.Message}");
        }
    }

    private async Task ReadTreeAsync(IInspectedApp client, CancellationToken cancellationToken)
    {
        if (Tree.Roots.Count == 0)
        {
            // The app has hung when somebody connected, or had no window.
            if (!_isShowing)
            {
                await ShowTreeAsync(_selectedId is null ? null : $"#{_selectedId}");
            }

            return;
        }

        var isVisual = _isVisual.Peek();
        var (_, nodes) = await client.ReadTreeAsync(new TreeQuery(IsVisual: isVisual, MaxNodes: MostNodes, Open: Tree.GetOpen()), cancellationToken);
        if (isVisual != _isVisual.Peek() || !ReferenceEquals(client, _client))
        {
            return;
        }

        // An app ends with its last window. When it has none it is about to end, and its last state stays.
        if (nodes.Count > 0)
        {
            Tree.Update(nodes);
        }
    }

    /// <summary>Reads what the window shows of the selected node.</summary>
    private async Task ReadDetailsAsync(IInspectedApp client, CancellationToken cancellationToken)
    {
        var (node, tab) = (_selected.Peek(), _tab.Peek());
        if (node is null && tab != DetailTab.Picture)
        {
            return;
        }

        try
        {
            var details = node is null ? null : await client.ReadDetailsAsync(node, cancellationToken);
            var lines = tab == DetailTab.Why && node is not null ? (await client.ExplainAsync(new ExplainQuery(node), cancellationToken)).Lines : null;
            var picture = tab == DetailTab.Picture ? await ReadPictureAsync(client, node, cancellationToken) : null;
            if (node != _selected.Peek() || !ReferenceEquals(client, _client))
            {
                return;
            }

            _details.Value = details;
            _explanation.Value = lines ?? _explanation.Peek();
            _picture.Value = picture ?? _picture.Peek();
        }
        catch (JsonRpcException exception) when (exception.Code is InspectedAppErrors.NotFound && node is not null)
        {
            if (node == _selected.Peek() && (await client.GetTreeAsync(new TreeQuery(IsVisual: true, Open: []), cancellationToken)).Nodes.Count > 0)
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

    private async Task<AppPicture?> ReadPictureAsync(IInspectedApp client, string? node, CancellationToken cancellationToken)
    {
        // The whole window, so that somebody can pick another node in it.
        var window = GetWindow(node) ?? _state.Peek()?.Windows.FirstOrDefault()?.Window;
        if (window is null)
        {
            return null;
        }

        var (data, info) = await client.ReadPictureAsync(new CaptureRequest(window, Padding: 0), cancellationToken);
        return new AppPicture(window, info, Bitmap.Decode(data));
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
internal sealed record AppPicture(string Window, CaptureInfo Info, Bitmap Bitmap);
