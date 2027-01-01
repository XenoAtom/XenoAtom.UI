// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using XenoAtom.JsonRpc;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Mcp;
using XenoAtom.UI.Mcp.Agents;

namespace XenoAtom.UI.Testing;

/// <summary>
/// An application that runs elsewhere, such as the published program with its real window. A test finds, presses and compares as with a
/// <see cref="TestApplication"/>, through the endpoint of <c>XenoAtom.UI.Mcp</c> that the application has started.
/// </summary>
/// <remarks>
/// <para>
/// Time is real here. Each action waits until the application is at rest, at most for a second. After work that takes longer use
/// <see cref="WaitUntil(Func{bool}, string?)"/>.
/// </para>
/// <para>
/// Nobody gets the visuals themselves, so <c>Find&lt;T&gt;</c> throws a <see cref="NotSupportedException"/>, and so does what only a test platform can do: the
/// scale, the state, the progress, the activation and the closing of a window. The system can refuse another size, and then <see cref="TestWindow.Resize"/> fails. A picture always covers secrets.
/// A control gets each action from an agent, <see cref="ActionSource.Agent"/>, because it comes through the endpoint for them.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// using var app = RemoteApplication.Start("bin/publish/Settings");
/// app.Find(Role.TextBox, "Host name").Fill("melody");
/// app.Find(Role.Button, "Save").Click();
/// app.WaitUntil(() => app.Exists(Role.Status, "Saved"));
/// </code>
/// </example>
public sealed class RemoteApplication : TestScope, IDisposable, ITestDriver
{
    private static readonly TimeSpan s_startTime = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan s_timeToRest = TimeSpan.FromSeconds(1);

    // A motion that takes longer is one without an end.
    private static readonly TimeSpan s_longestMotion = TimeSpan.FromSeconds(10);

    private readonly JsonRpcConnection _connection;
    private readonly IInspectedApp _client;
    private readonly AppProcess? _process;
    private bool _hasEnded;
    private bool _isDisposed;
    private PointerButtons _heldButtons;
    private KeyModifiers _heldKeys;

    private RemoteApplication(JsonRpcConnection connection, AppProcess? process)
        => (_connection, _client, _process) = (connection, connection.GetClient<IInspectedApp>(), process);

    /// <summary>Gets whether the application runs. It ends with its last window.</summary>
    public bool IsRunning => !_isDisposed && !_hasEnded && !_connection.Closed.IsCancellationRequested;

    private protected override ITestDriver Driver => this;

    internal override string? Description => null;

    private TestWindow OnlyWindow => new(this, title: null);

    /// <summary>Starts a program, and waits at most a minute for its first picture.</summary>
    /// <param name="path">The path of a program, of a .dll, or of a .csproj.</param>
    /// <returns>The application. <see cref="Dispose"/> ends its process.</returns>
    /// <exception cref="ArgumentException"><paramref name="path"/> is empty.</exception>
    /// <exception cref="TestFailedException">It has not started, or has no endpoint. The message has its last lines.</exception>
    public static RemoteApplication Start(string path) => Start(path, []);

    /// <summary>Starts a program with arguments, and waits at most a minute for its first picture.</summary>
    /// <param name="path">The path of a program, of a .dll, or of a .csproj.</param>
    /// <param name="arguments">The arguments of the program.</param>
    /// <returns>The application. <see cref="Dispose"/> ends its process.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="arguments"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="path"/> is empty.</exception>
    /// <exception cref="TestFailedException">It has not started, or has no endpoint. The message has its last lines.</exception>
    public static RemoteApplication Start(string path, IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        return StartProcess(path, arguments, offline: null);
    }

    /// <summary>Starts a program without a window, so that the test needs no display, and waits at most a minute for its first picture.</summary>
    /// <param name="path">The path of a .dll or of a .csproj. A native program cannot run without a window.</param>
    /// <param name="arguments">The arguments of the program.</param>
    /// <param name="offline">The size, the scale and the colors.</param>
    /// <returns>The application. <see cref="Dispose"/> ends its process.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="arguments"/> or <paramref name="offline"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="path"/> is empty.</exception>
    /// <exception cref="TestFailedException">It has not started, has no endpoint, or cannot run without a window. The message has its last lines.</exception>
    public static RemoteApplication Start(string path, IReadOnlyList<string> arguments, OfflineOptions offline)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(offline);
        return StartProcess(path, arguments, offline);
    }

    private static RemoteApplication StartProcess(string path, IReadOnlyList<string> arguments, OfflineOptions? offline)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return Wait(StartAsync);

        async Task<RemoteApplication> StartAsync()
        {
            JsonRpcConnection? connection = null;
            try
            {
                var process = await AppProcess.StartAsync(RunningApp.DefaultFolder, path, arguments, configuration: null, offline, s_startTime, ConnectAsync, CancellationToken.None).ConfigureAwait(false);
                return new RemoteApplication(connection!, process);
            }
            catch (AppStartException exception)
            {
                if (connection is not null)
                {
                    await connection.DisposeAsync().ConfigureAwait(false);
                }

                throw new TestFailedException(exception.Message, exception);
            }

            async Task<IInspectedApp> ConnectAsync(RunningApp app, CancellationToken cancellationToken)
            {
                if (connection is { Closed.IsCancellationRequested: true } closed)
                {
                    connection = null;
                    await closed.DisposeAsync().ConfigureAwait(false);
                }

                connection ??= await app.ConnectAsync(cancellationToken).ConfigureAwait(false);
                return connection.GetClient<IInspectedApp>();
            }
        }
    }

    /// <summary>Connects to an application that runs already, over a connection that somebody has opened to its <c>McpEndpoint.Serve</c>.</summary>
    /// <param name="transport">The connection. It is closed with this object, and the application goes on.</param>
    /// <returns>The application.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="transport"/> is <see langword="null"/>.</exception>
    /// <exception cref="TestFailedException">Nobody answers.</exception>
    public static RemoteApplication Connect(IJsonRpcTransport transport)
    {
        ArgumentNullException.ThrowIfNull(transport);
        var connection = new JsonRpcConnection(transport);
        connection.Start();
        var app = new RemoteApplication(connection, process: null);
        try
        {
            app.Call(static client => client.GetInfoAsync());
            return app;
        }
        catch
        {
            app.Dispose();
            throw;
        }
    }

    /// <inheritdoc cref="TestApplication.FindWindow"/>
    public TestWindow FindWindow(string title)
    {
        ArgumentNullException.ThrowIfNull(title);
        var window = new TestWindow(this, title);
        window.Verify();
        return window;
    }

    /// <summary>Waits until nothing moves any more, at most for ten seconds.</summary>
    /// <exception cref="TestFailedException">Something still moves then, or the application has ended.</exception>
    public void FinishMotion()
    {
        if (!WaitForRest(s_longestMotion))
        {
            throw new TestFailedException(string.Create(CultureInfo.InvariantCulture, $"Something still moves after {s_longestMotion.TotalSeconds} seconds."));
        }
    }

    /// <summary>Waits at most 5 seconds until something is true.</summary>
    /// <param name="condition">What has to be true, such as <c>() => app.Exists(Role.Status, "Saved")</c>.</param>
    /// <param name="text">The text of the condition, which the compiler writes.</param>
    /// <exception cref="ArgumentNullException"><paramref name="condition"/> is <see langword="null"/>.</exception>
    /// <exception cref="TestFailedException">It did not become true. The message has the tree.</exception>
    public void WaitUntil(Func<bool> condition, [CallerArgumentExpression(nameof(condition))] string? text = null) => WaitUntil(condition, s_patience, text);

    /// <summary>Waits until something is true.</summary>
    /// <param name="condition">What has to be true.</param>
    /// <param name="timeout">How long to wait.</param>
    /// <param name="text">The text of the condition, which the compiler writes.</param>
    /// <exception cref="ArgumentNullException"><paramref name="condition"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="timeout"/> is negative.</exception>
    /// <exception cref="TestFailedException">It did not become true. The message has the tree.</exception>
    public void WaitUntil(Func<bool> condition, TimeSpan timeout, [CallerArgumentExpression(nameof(condition))] string? text = null)
    {
        ArgumentNullException.ThrowIfNull(condition);
        ArgumentOutOfRangeException.ThrowIfLessThan(timeout, TimeSpan.Zero);
        var start = Stopwatch.GetTimestamp();
        while (true)
        {
            try
            {
                if (condition())
                {
                    return;
                }
            }
            catch (TestFailedException exception) when (IsGone(exception))
            {
                // The application goes on between two questions, so a node can go away in the middle of the condition.
            }

            if (Stopwatch.GetElapsedTime(start) >= timeout)
            {
                var tree = IsRunning ? $"The tree:\n{NodeQuery.WriteTree(this, scope: default, SnapshotTree.Semantic)}" : "The application has ended.";
                throw new TestFailedException(string.Create(CultureInfo.InvariantCulture, $"This was not true after {timeout.TotalSeconds} seconds: {text}\n{tree}"));
            }

            Thread.Sleep(20);
        }
    }

    /// <summary>Moves the pointer. It works while one window is open.</summary>
    /// <param name="position">The place in the window.</param>
    /// <exception cref="TestFailedException">The place is outside of the window, or there is not exactly one window.</exception>
    public void MovePointer(PointF64 position) => OnlyWindow.MovePointer(position);

    /// <summary>Presses the left button of the pointer where it is, and holds it. Moves are a drag then, until <see cref="PointerUp()"/>, at most 10 seconds from one to the next.</summary>
    /// <exception cref="TestFailedException">Nothing has moved the pointer to a window yet.</exception>
    public void PointerDown() => PointerDown(PointerButton.Left);

    /// <summary>Presses a button of the pointer where it is, and holds it.</summary>
    /// <param name="button">The button.</param>
    /// <exception cref="TestFailedException">Nothing has moved the pointer to a window yet.</exception>
    public void PointerDown(PointerButton button)
    {
        PlayStep(new InputStep(InputStepKind.Press, Button: button.ToString()));
        _heldButtons |= AgentTurn.GetFlag(button);
    }

    /// <summary>Lets the left button go where the pointer is.</summary>
    /// <exception cref="TestFailedException">The button is not down.</exception>
    public void PointerUp() => PointerUp(PointerButton.Left);

    /// <summary>Lets a button go where the pointer is.</summary>
    /// <param name="button">The button.</param>
    /// <exception cref="TestFailedException">The button is not down.</exception>
    public void PointerUp(PointerButton button)
    {
        PlayStep(new InputStep(InputStepKind.Release, Button: button.ToString()));
        _heldButtons &= ~AgentTurn.GetFlag(button);
    }

    /// <summary>Holds modifier keys down from now on, for clicks, drags and other keys, and lets go of those that it does not name.</summary>
    /// <param name="modifiers">The keys. <see cref="KeyModifiers.None"/> lets all go.</param>
    /// <exception cref="TestFailedException">No window can get a key.</exception>
    public void HoldKeys(KeyModifiers modifiers)
    {
        foreach (var modifier in (ReadOnlySpan<KeyModifiers>)[KeyModifiers.Control, KeyModifiers.Alt, KeyModifiers.Shift, KeyModifiers.System, KeyModifiers.AltGr])
        {
            if (((_heldKeys ^ modifiers) & modifier) != 0)
            {
                PlayStep(new InputStep((modifiers & modifier) != 0 ? InputStepKind.KeyDown : InputStepKind.KeyUp, Key: modifier.ToString()));
                _heldKeys ^= modifier;
            }
        }
    }

    /// <summary>Presses a key and lets it go. The active window gets it.</summary>
    /// <param name="key">The key.</param>
    /// <exception cref="TestFailedException">No window can get a key.</exception>
    public void PressKey(Key key) => PressKey(key, KeyModifiers.None);

    /// <summary>Presses a key with others that are held, and lets it go. The active window gets it.</summary>
    /// <param name="key">The key.</param>
    /// <param name="modifiers">The keys that are held.</param>
    /// <exception cref="TestFailedException">No window can get a key.</exception>
    public void PressKey(Key key, KeyModifiers modifiers) => Input(new InputRequest(InputKind.Key, GetKeyWindow(), Key: key.ToString(), Modifiers: modifiers.ToString()));

    /// <summary>Writes a text with keys, as a person does. The control with the keyboard gets it.</summary>
    /// <param name="text">The text, without new lines and tabs: these are keys.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    /// <exception cref="TestFailedException">Nobody can write now, or the text has a character that is a key.</exception>
    public void Type(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var part = new StringBuilder();
        var characters = StringInfo.GetTextElementEnumerator(text);
        while (characters.MoveNext())
        {
            var character = characters.GetTextElement();
            if (part.Length > 0 && part.Length + character.Length > InputRequest.MaxTextLength)
            {
                Send();
            }

            part.Append(character);
        }

        if (part.Length > 0)
        {
            Send();
        }

        void Send()
        {
            Input(new InputRequest(InputKind.Text, GetKeyWindow(), Text: part.ToString()));
            part.Clear();
        }
    }

    /// <summary>Draws the window as it is now. It works while one window is open.</summary>
    /// <returns>The picture. It covers secrets.</returns>
    /// <exception cref="TestFailedException">There is not exactly one window, or it has shown nothing yet.</exception>
    public Bitmap Capture() => OnlyWindow.Capture();

    /// <summary>Draws a part of the window. It works while one window is open.</summary>
    /// <param name="region">The part, in units of the window.</param>
    /// <returns>The picture. It covers secrets.</returns>
    /// <exception cref="TestFailedException">There is not exactly one window, or nothing of the part can be seen.</exception>
    public Bitmap Capture(RectF64 region) => OnlyWindow.Capture(region);

    /// <summary>Draws the window with options. It works while one window is open.</summary>
    /// <param name="options">The options.</param>
    /// <returns>The picture. It covers secrets.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is <see langword="null"/>.</exception>
    /// <exception cref="NotSupportedException">The options ask for secrets.</exception>
    /// <exception cref="TestFailedException">There is not exactly one window, or nothing can be seen.</exception>
    public Bitmap Capture(CaptureOptions options) => OnlyWindow.Capture(options);

    /// <summary>Ends the connection, and the process when <see cref="Start(string)"/> has started it.</summary>
    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        Wait(async () =>
        {
            await _connection.DisposeAsync().ConfigureAwait(false);
            return _process is null || await _process.StopAsync().ConfigureAwait(false);
        });
    }

    internal override NodeRef GetTarget() => default;

    void ITestDriver.Turn() => WaitForRest(s_timeToRest);

    UISnapshot ITestDriver.Capture(in SnapshotOptions options)
    {
        var tree = options.Tree;
        var query = new TreeQuery(options.Target.IsNone ? null : options.Target.ToString(), tree == SnapshotTree.Visual, MaxNodes: options.MaxNodes, HasSemantics: true);
        var (first, nodes) = Call(client => client.ReadTreeAsync(query, CancellationToken.None));
        var windows = (first.Windows ?? []).Select(static window =>
            new SnapshotWindow(Parse(window.Window), window.Scene, new SizeF64(window.Width, window.Height), window.Scale, window.IsActive, Parse(window.Focus)));
        return new UISnapshot(tree, [.. windows], [.. nodes.Select(CreateNode)]) { OmittedVisuals = first.Omitted };
    }

    Visual? ITestDriver.GetVisual(NodeRef target) => throw new NotSupportedException("The application runs elsewhere, so a test does not get its visuals. Find a node by its role and name, or by its id.");

    NodeRef ITestDriver.GetPointerTarget(NodeRef window) => Parse(Probe(window).PointerTarget);

    bool ITestDriver.HasPointer(NodeRef target) => Probe(target).HasPointer;

    bool ITestDriver.IsShown(NodeRef target) => Probe(target).IsShown;

    bool ITestDriver.IsEnabled(NodeRef target) => Probe(target).IsEnabled;

    WindowState ITestDriver.GetState(NodeRef window) => ParseNames<WindowState>(Probe(window).WindowState);

    WindowProgress ITestDriver.GetProgress(NodeRef window) => throw CreateNotSupported("progress");

    bool ITestDriver.Perform(NodeRef target, SemanticActions action, string? value) => Change(client => client.ActAsync(new ActRequest(target.ToString(), action.ToString(), value)));

    CellTexts? ITestDriver.GetCells(NodeRef target, CellRange range)
    {
        CellPage page;
        try
        {
            page = Call(client => client.GetCellsAsync(new CellQuery(target.ToString(), range.Row, range.Column, range.RowCount, range.ColumnCount)));
        }
        catch (TestFailedException exception) when (GetCode(exception) == InspectedAppErrors.Refused)
        {
            return null;
        }

        return new CellTexts
        {
            RowCount = page.TotalRows,
            ColumnCount = page.TotalColumns,
            Range = new CellRange(page.Row, page.Column, page.Rows.Count, page.ColumnTitles.Count),
            ColumnTitles = [.. page.ColumnTitles],
            Rows = [.. page.Rows.Select(static row => new CellRowTexts(row.Title, [.. row.Texts]))],
        };
    }

    bool ITestDriver.IsPointerDown => _heldButtons != 0;

    void ITestDriver.MovePointerToText(NodeRef target, int index) => PlayStep(new InputStep(InputStepKind.Move, target.ToString(), Index: index));

    void ITestDriver.MovePointer(NodeRef window, PointF64 place) => Input(new InputRequest(InputKind.Hover, window.ToString(), place.X, place.Y));

    void ITestDriver.Click(NodeRef window, PointF64 place, PointerButton button, int count)
        => Input(new InputRequest(InputKind.Click, window.ToString(), place.X, place.Y, Count: count, Button: button.ToString()));

    void ITestDriver.Drag(NodeRef window, PointF64 start, PointF64 end) => Input(new InputRequest(InputKind.Drag, window.ToString(), start.X, start.Y, end.X, end.Y));

    PointF64 ITestDriver.GetPlace(NodeRef window, NodeRef other, PointF64 place) => throw new TestFailedException("A test of an application that runs elsewhere drags only in one window.");

    void ITestDriver.Wheel(NodeRef window, PointF64 place, double x, double y) => Input(new InputRequest(InputKind.Wheel, window.ToString(), place.X, place.Y, DeltaX: x, DeltaY: y));

    void ITestDriver.Resize(NodeRef window, SizeF64 size)
    {
        var look = Call(client => client.LookAsync(new LookRequest(window.ToString(), Width: size.Width, Height: size.Height)));
        var now = ((ITestDriver)this).Capture(new SnapshotOptions { Target = window, MaxNodes = 1 }).Windows.FirstOrDefault(other => other.Target == window).Size;
        if (Math.Abs(now.Width - size.Width) >= 1.5 || Math.Abs(now.Height - size.Height) >= 1.5)
        {
            throw new TestFailedException(string.Create(CultureInfo.InvariantCulture, $"The window has not got the size {size.Width} × {size.Height}. The app says:\n{string.Join('\n', look.Lines)}"));
        }
    }

    void ITestDriver.SetScale(NodeRef window, double scale) => throw CreateNotSupported("scale");

    void ITestDriver.ChangeState(NodeRef window, WindowState state) => throw CreateNotSupported("state");

    void ITestDriver.Activate(NodeRef window) => throw CreateNotSupported("activation");

    void ITestDriver.RequestClose(NodeRef window) => throw CreateNotSupported("closing");

    Bitmap? ITestDriver.Capture(NodeRef window) => null;

    PictureResult ITestDriver.Render(in PictureRequest request)
    {
        if (request.ShowSecrets)
        {
            throw new NotSupportedException("An application that runs elsewhere never shows its secrets in a picture.");
        }

        PictureDrawing.Verify(request);
        var region = request.Region is { } part ? new Box(part.Left, part.Top, part.Width, part.Height) : null;
        var query = new CaptureRequest(request.Target.IsNone ? null : request.Target.ToString(), region, request.Scale, request.ShowNumbers, PictureRequest.MaxPixels, request.Padding);
        try
        {
            var (data, info) = Call(client => client.ReadPictureAsync(query, CancellationToken.None));
            if (request.Scale > 0 && info.Scale < request.Scale * .999)
            {
                // An agent gets a smaller picture, and a test one that it has not asked for.
                throw new ArgumentException($"A picture with the scale {request.Scale.ToString(CultureInfo.InvariantCulture)} is too large. The limit is {PictureRequest.MaxPixels} pixels.", nameof(request));
            }

            return new PictureResult(PictureStatus.Ready)
            {
                Bitmap = Bitmap.Decode(data),
                Window = Parse(info.Window),
                Scene = info.Scene,
                Origin = new PointF64(info.X, info.Y),
                Scale = info.Scale,
                IsCut = info.IsCut,
                CoveredBy = Parse(info.CoveredBy),
            };
        }
        catch (TestFailedException exception) when (GetCode(exception) is InspectedAppErrors.NotVisible or InspectedAppErrors.NotReady or InspectedAppErrors.NotFound)
        {
            return new PictureResult(GetCode(exception) switch
            {
                InspectedAppErrors.NotVisible => PictureStatus.NotVisible,
                InspectedAppErrors.NotReady => PictureStatus.NotReady,
                _ => PictureStatus.Gone,
            });
        }
    }

    private static NotSupportedException CreateNotSupported(string what)
        => new($"The {what} of a window belongs to the system of the application, which runs elsewhere. Test this with a {nameof(TestApplication)}.");

    private static UINode CreateNode(NodeInfo node)
    {
        var semantics = node.Semantics ?? new NodeSemantics();
        return new UINode
        {
            Target = Parse(node.Node),
            Parent = node.Parent,
            Type = node.Type,
            Id = node.Id,
            Role = ParseNames<Role>(node.Role),
            Name = node.Name,
            Value = node.Value,
            ValuePart = semantics is { ValueStart: { } valueStart, TextLength: { } textLength } ? new SemanticValuePart(valueStart, textLength) : null,
            Range = semantics.Range is { } range ? new SemanticRange(range.Value, range.Minimum, range.Maximum, range.Step) : null,
            Toggle = ParseNames<SemanticToggle>(semantics.Toggle),
            Selection = semantics is { SelectionStart: { } start, SelectionLength: { } length } ? new SemanticSelection(start, length) { IsBackward = semantics.IsSelectionBackward } : null,
            Position = semantics is { Position: { } index, PositionCount: { } count } ? new SemanticPosition(index, count) : null,
            Level = semantics.Level,
            ItemCount = semantics.ItemCount,
            ActiveItem = Parse(semantics.ActiveItem),
            Help = semantics.Help,
            Error = semantics.Error,
            LabeledBy = Parse(semantics.LabeledBy),
            IsSecret = semantics.IsSecret,
            States = ParseNames<SemanticStates>(semantics.States),
            Actions = ParseNames<SemanticActions>(node.Actions),
            Bounds = RectF64.FromSize(node.Bounds.X, node.Bounds.Y, node.Bounds.Width, node.Bounds.Height),
            IsVisible = semantics.IsVisible,
            IsCut = node.IsCut,
        };
    }

    /// <summary>Reads the text of <see cref="NodeRef.ToString"/>.</summary>
    private static NodeRef Parse(string? node)
    {
        if (node is null)
        {
            return default;
        }

        var dot = node.IndexOf('.', StringComparison.Ordinal);
        return dot < 0
            ? new NodeRef(int.Parse(node, CultureInfo.InvariantCulture), 0)
            : new NodeRef(int.Parse(node.AsSpan(0, dot), CultureInfo.InvariantCulture), int.Parse(node.AsSpan(dot + 1), CultureInfo.InvariantCulture));
    }

    /// <summary>Reads names of an enum. An application with a newer version can have one that is not known here, and the others still count.</summary>
    private static T ParseNames<T>(string? names) where T : struct, Enum
    {
        _ = EnumNames.TryParseFlags<T>(names, out var value);
        return value;
    }

    private static bool IsGone(TestFailedException exception) => GetCode(exception) == InspectedAppErrors.NotFound;

    private static int? GetCode(TestFailedException exception) => (exception.InnerException as JsonRpcException)?.Code;

    /// <summary>Runs a call without the context of the test, which can wait for this thread.</summary>
    private static T Wait<T>(Func<Task<T>> call) => Task.Run(call).GetAwaiter().GetResult();

    private string? GetKeyWindow()
    {
        var windows = NodeQuery.Capture(this, scope: default, SnapshotTree.Semantic).Windows;
        var active = windows.Where(window => window.IsActive || windows.Length == 1).Take(1).ToArray();
        return active is [var found]
            ? found.Target.ToString()
            : throw new TestFailedException(windows.Length == 0 ? "No window is open that could get a key." : "Several windows are open, and none is active to get a key.");
    }

    /// <summary>What a node that has gone away knows is nothing, as in a <see cref="TestApplication"/>.</summary>
    private ProbeResult Probe(NodeRef target)
    {
        try
        {
            return Call(client => client.ProbeAsync(new ProbeRequest(target.ToString())));
        }
        catch (TestFailedException exception) when (IsGone(exception))
        {
            return new ProbeResult();
        }
    }

    private bool WaitForRest(TimeSpan time) => Call(client => client.WaitAsync(new WaitQuery(Seconds: time.TotalSeconds))).IsMet;

    private void PlayStep(InputStep step) => Input(new InputRequest(InputKind.Steps, Steps: [step]));

    private void Input(InputRequest request) => Change(client => client.InputAsync(request));

    /// <summary>Changes something. That the application ends because of it is no failure, but a crash is one.</summary>
    private bool Change(Func<IInspectedApp, Task<ActResult>> call)
    {
        ActResult result;
        try
        {
            result = Call(call);
        }
        catch (TestFailedException exception) when (GetCode(exception) == JsonRpcErrorCodes.Unavailable && _connection.Closed.IsCancellationRequested)
        {
            // It has not said that it ends. Without a code this can be a crash.
            VerifyEnd(hasTold: false);
            return true;
        }

        if (result.HasEnded)
        {
            VerifyEnd(hasTold: true);
        }

        return result.IsDone;
    }

    private void VerifyEnd(bool hasTold)
    {
        _hasEnded = true;
        if (_process is not null && FindEnd() is { } end && (end.Code ?? (hasTold ? 0 : -1)) != 0)
        {
            throw CreateEnded(innerException: null);
        }
    }

    /// <summary>Gets the end of the process, or <see langword="null"/> when it goes on or somebody else has started it. The connection ends before the process.</summary>
    private AppEnd? FindEnd()
    {
        if (_process is null)
        {
            return null;
        }

        Wait(() => AppProcess.WaitForEndAsync(_process.App.ProcessId, CancellationToken.None));
        return Wait(() => _process.FindEndAsync(CancellationToken.None));
    }

    private TestFailedException CreateEnded(Exception? innerException) => new(
        FindEnd() switch
        {
            null => "The application has ended.",
            { Code: { } code } => string.Create(CultureInfo.InvariantCulture, $"The application has ended with the code {code}. Its last lines:\n{_process!.GetOutput()}"),
            _ => $"The application has ended, and nobody knows with which code, because the program that has started it was gone before. Its last lines:\n{_process!.GetOutput()}",
        },
        innerException);

    private T Call<T>(Func<IInspectedApp, Task<T>> call)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        if (_hasEnded)
        {
            throw CreateEnded(innerException: null);
        }

        try
        {
            return Wait(() => call(_client));
        }
        catch (JsonRpcException exception) when (exception.Code == JsonRpcErrorCodes.Unavailable)
        {
            throw CreateEnded(exception);
        }
        catch (Exception exception) when (exception is JsonRpcException or InvalidDataException)
        {
            throw new TestFailedException(exception.Message, exception);
        }
    }
}
