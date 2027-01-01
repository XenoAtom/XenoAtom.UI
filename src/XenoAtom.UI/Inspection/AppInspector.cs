// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.Reactive.Inspection;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI.Inspection;

/// <summary>
/// Looks into a running app: what is there, and what can be done with it. Tests, agents and screen readers use it, so they all see the same.
/// </summary>
/// <remarks>
/// All methods belong to the UI thread. What they return is a value that another thread can read. An app that never calls <see cref="Get"/> has nothing
/// of it.
/// </remarks>
public sealed class AppInspector
{
    private readonly Application _application;
    private readonly List<WaitingPicture> _waiting = [];

    // From the first picture on.
    private bool _keepsScenes;

    // The key that the overlay has used, until it goes up.
    private Key _pressedKey;

    // They go with the visuals.
    private readonly ConditionalWeakTable<Visual, Dictionary<string, PropertyOverride>> _overrides = [];
    private readonly SecretValues _secrets = new();
    private int _foundSecrets;

    private AppInspector(Application application)
        => (_application, Frames) = (application, new FrameLog(application));

    /// <summary>
    /// Called on the UI thread after each turn in which something ran: an event, code that was posted, a frame. So something can have changed, also when
    /// nothing was drawn. While the app rests, it is not called.
    /// </summary>
    public event Action TurnEnded
    {
        add
        {
            _application.Dispatcher.VerifyAccess();
            _application.TurnEnded += value;
        }

        remove
        {
            // Who listens can also leave after the end of the application.
            _application.Loop.Dispatcher?.VerifyAccess();
            _application.TurnEnded -= value;
        }
    }

    /// <summary>Gets what the scenes and frames of each window cost. It writes down nothing until somebody calls <see cref="FrameLog.Listen"/>.</summary>
    public FrameLog Frames { get; }

    /// <summary>Counts what there is in all windows. It looks at each visual, so it is for a tool and not for each frame.</summary>
    /// <returns>The counts.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public TreeStatistics CountTree()
    {
        _application.Dispatcher.VerifyAccess();
        var (visuals, groups, runs) = (0, 0, 0);
        foreach (var window in _application.SystemWindows)
        {
            Count(window);
            foreach (var layer in window.Layers)
            {
                Count(layer);
            }
        }

        return new TreeStatistics(_application.SystemWindows.Count, visuals, groups, runs);

        void Count(Visual visual)
        {
            visuals++;
            runs += visual.GetRuns().Count();
            if (visual.StartsGroup)
            {
                groups++;
                runs++;
            }

            foreach (var child in visual.UntrackedChildren)
            {
                Count(child);
            }
        }
    }

    /// <summary>Gets why something was measured or drawn. It writes down nothing until somebody calls <see cref="ChangeLog.Listen"/>.</summary>
    public ChangeLog Changes => field ??= new ChangeLog(_application);

    /// <summary>
    /// Gets what tells each change of the semantic trees. It does nothing until somebody calls <see cref="SemanticUpdates.Listen"/>. For one look, take
    /// <see cref="Capture"/>.
    /// </summary>
    public SemanticUpdates Semantics => field ??= new SemanticUpdates(_application);

    /// <summary>
    /// Gets or sets the key for the overlay of the window with the keyboard, usually <see cref="Key.F12"/>: first it shows the statistics, then the visual under
    /// the pointer too, and the third time it hides both. By default there is none. The app does not get this key any more.
    /// </summary>
    /// <exception cref="ArgumentException">The key is none of F1 to F24. Others type a text or move the focus.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public Key? OverlayKey
    {
        get;
        set
        {
            _application.Dispatcher.VerifyAccess();
            if (value is not (null or (>= Key.F1 and <= Key.F12) or (>= Key.F13 and <= Key.F24)))
            {
                throw new ArgumentException($"{value} is a key that an app needs. Choose one from F1 to F24.", nameof(value));
            }

            field = value;
            _application.PreviewKey = PreviewKey;
        }
    }

    /// <summary>Gets the inspector of an application. There is one for each.</summary>
    /// <param name="application">The application.</param>
    /// <returns>The inspector.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="application"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread, or the application has ended.</exception>
    public static AppInspector Get(Application application)
    {
        ArgumentNullException.ThrowIfNull(application);
        application.Dispatcher.VerifyAccess();
        return (AppInspector)(application.Inspector ??= new AppInspector(application));
    }

    /// <summary>Gets the inspector on any thread, for its logs that can be read there.</summary>
    /// <returns>The inspector, or <see langword="null"/> while nobody has asked for it on the UI thread.</returns>
    internal static AppInspector? Find(Application application) => (AppInspector?)application.Inspector;

    /// <summary>The largest number of cells that <see cref="GetCells"/> tells at once.</summary>
    public const int MostCells = 10_000;

    /// <summary>Gets the bytes that the copies of the scenes for pictures have allocated. They are none of the app.</summary>
    internal long AllocatedForScenes { get; private set; }

    /// <summary>Gets the value by which the outside knows a visual.</summary>
    /// <param name="visual">The visual.</param>
    /// <returns>The value, or none when the visual is not in a window of this application.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="visual"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public NodeRef GetNode(Visual visual)
    {
        ArgumentNullException.ThrowIfNull(visual);
        _application.Dispatcher.VerifyAccess();
        return ReferenceEquals(visual.SystemWindow?.Application, _application) ? visual.GetNodeRef() : default;
    }

    /// <summary>Finds a visual.</summary>
    /// <param name="target">The value from a snapshot or from <see cref="GetNode"/>.</param>
    /// <returns>The visual, or <see langword="null"/> when it has left its window since.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public Visual? GetVisual(NodeRef target)
    {
        _application.Dispatcher.VerifyAccess();
        foreach (var window in _application.SystemWindows)
        {
            if (window.FindVisual(target) is { } visual)
            {
                return visual;
            }
        }

        return null;
    }

    /// <summary>Describes what is there now.</summary>
    /// <param name="options">Which tree, from where, and how much of it.</param>
    /// <returns>The description. It has no nodes when <see cref="SnapshotOptions.Target"/> has left its window.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public UISnapshot Capture(in SnapshotOptions options)
    {
        if (options.Target.IsNone)
        {
            _application.Dispatcher.VerifyAccess();
            return SnapshotBuilder.Create([.. _application.SystemWindows], options);
        }

        return SnapshotBuilder.Create(GetVisual(options.Target) is { } visual ? [visual] : [], options);
    }

    /// <summary>Does something with a visual, without a pointer and without a key.</summary>
    /// <param name="target">The visual.</param>
    /// <param name="action">One of its <see cref="UINode.Actions"/>.</param>
    /// <param name="origin">Who asks.</param>
    /// <returns>Whether it was done. It is not when the visual has left its window, is behind a dialog, cannot be used now, or refuses.</returns>
    /// <exception cref="ArgumentException">The visual does not have this action, or the action needs a value.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public bool Perform(NodeRef target, SemanticActions action, in ActionOrigin origin) => Perform(target, action, value: null, origin);

    /// <summary>Does something with a visual, without a pointer and without a key.</summary>
    /// <param name="target">The visual.</param>
    /// <param name="action">One of its <see cref="UINode.Actions"/>.</param>
    /// <param name="value">The value for <see cref="SemanticActions.SetValue"/>, or the index for <see cref="SemanticActions.GoToItem"/>, otherwise <see langword="null"/>.</param>
    /// <param name="origin">Who asks.</param>
    /// <returns>Whether it was done. It is not when the visual has left its window, is behind a dialog, cannot be used now, or refuses, for example because of the value.</returns>
    /// <exception cref="ArgumentException">The visual does not have this action, or the value is missing or not expected.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public bool Perform(NodeRef target, SemanticActions action, string? value, in ActionOrigin origin) => Perform(target, new SemanticRequest(action, value, origin));

    /// <summary>Does what is asked for, also with a number.</summary>
    internal bool Perform(NodeRef target, in SemanticRequest request)
    {
        var (action, value, origin) = request;
        if (action == SemanticActions.None || (action & (action - 1)) != 0)
        {
            throw new ArgumentException($"{action} is not one action.", nameof(action));
        }

        if ((action is SemanticActions.SetValue or SemanticActions.GoToItem) != (value is not null))
        {
            throw new ArgumentException($"A value belongs to {nameof(SemanticActions.SetValue)} and {nameof(SemanticActions.GoToItem)}, and to no other action.", nameof(value));
        }

        GetVisual(target)?.SystemWindow!.UpdateWatches();
        if (GetVisual(target) is not { } visual)
        {
            return false;
        }

        var semantics = SnapshotBuilder.Describe(visual);
        if ((semantics.Actions & action) == 0)
        {
            throw new ArgumentException($"{visual.GetType().Name} does not have the action {action}.", nameof(action));
        }

        // What cannot be used can still be looked at.
        var isEnabled = (semantics.States & SemanticStates.Disabled) == 0 && visual.IsEffectivelyEnabled;
        if ((!isEnabled && action != SemanticActions.ScrollIntoView) || !visual.IsEffectivelyVisible || !visual.SystemWindow!.CanUse(visual))
        {
            return false;
        }

        _application.Changes?.BeginTool(action.ToString(), visual);
        var window = visual.SystemWindow!;
        var actedAt = window.PersonActedAt;
        window.PersonActedAt = origin.IsFromProgram ? null : ApplicationInfo.GetTime(_application.TimeProvider);
        try
        {
            visual.MarkUsed();
            return visual.OnAction(request);
        }
        finally
        {
            window.PersonActedAt = actedAt;
            _application.Changes?.EndInput();
        }
    }

    /// <summary>Tells what a developer asks about one visual.</summary>
    /// <param name="target">The visual.</param>
    /// <returns>The details, or <see langword="null"/> when the visual has left its window.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public VisualDetails? GetDetails(NodeRef target)
    {
        if (GetVisual(target) is not { } visual)
        {
            return null;
        }

        return Read(secrets => DetailsReader.Read(visual, secrets));
    }

    /// <summary>Tells what is in some cells of a <see cref="CellGrid"/> or a <see cref="DataGrid{T, TKey}"/>, also of those that nobody sees. Nothing is scrolled for it, and nothing is loaded.</summary>
    /// <param name="target">The grid.</param>
    /// <param name="range">Which cells. Of a data grid these are the items in their order now, and the visible columns.</param>
    /// <returns>The texts of at most <see cref="MostCells"/> cells, or <see langword="null"/> when the visual has left its window, is no such grid, or is a secret.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public CellTexts? GetCells(NodeRef target, CellRange range)
    {
        if (GetVisual(target) is not ICellTexts grid || SnapshotBuilder.IsSecret((Visual)grid))
        {
            return null;
        }

        using var untracked = Run.Untracked();
        var (rows, columns) = grid.CountCells();
        var (row, column) = (Math.Min(range.Row, rows), Math.Min(range.Column, columns));
        var columnCount = Math.Min(Math.Min(range.ColumnCount, columns - column), MostCells);
        var rowCount = Math.Min(Math.Min(range.RowCount, rows - row), MostCells / Math.Max(1, columnCount));
        return new CellTexts
        {
            RowCount = rows,
            ColumnCount = columns,
            Range = new CellRange(row, column, rowCount, columnCount),
            ColumnTitles = [.. Enumerable.Range(column, columnCount).Select(grid.GetColumnTitle)],
            Rows = [.. Enumerable.Range(row, rowCount).Select(r => new CellRowTexts(grid.GetRowTitle(r), [.. Enumerable.Range(column, columnCount).Select(c => grid.GetCellText(r, c))]))],
        };
    }

    /// <summary>
    /// Tells what can be done in a window now: the commands of the visual with the keyboard, of those around it, of the window, and of the application. The
    /// inner ones come first, and those behind a dialog are not there. A command of a secret, or with a text that is made from one, is not told.
    /// </summary>
    /// <param name="window">The window.</param>
    /// <returns>The commands. There is none when the window is not open any more.</returns>
    /// <exception cref="ArgumentException"><paramref name="window"/> is a visual that is no window.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public IReadOnlyList<CommandInfo> GetCommands(NodeRef window)
    {
        if (GetVisual(window) is not { } visual)
        {
            return [];
        }

        if (visual is not Window opened)
        {
            throw new ArgumentException($"{visual} is no window.", nameof(window));
        }

        return Read(secrets => ReadCommands(opened, secrets));
    }

    /// <summary>
    /// Sets a property, as code does. A property that follows a source that can be written, such as a <c>State</c>, writes to this source, and goes on
    /// following it.
    /// </summary>
    /// <param name="target">The visual.</param>
    /// <param name="property">The name of the property, see <see cref="VisualDetails.Properties"/>.</param>
    /// <param name="value">The value as text, in the form in which <see cref="PropertyDetails.Value"/> shows it.</param>
    /// <returns>Whether it was set. It is not when the visual has left its window.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="property"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The visual has no such property, or the property refuses the value.</exception>
    /// <exception cref="FormatException">The text is no value of the type of the property.</exception>
    /// <exception cref="InvalidOperationException">
    /// The property has no public setter, a type that no text can say, or a source that can only be read. Or the visual is a secret, or the calling thread
    /// is not the UI thread.
    /// </exception>
    public bool SetProperty(NodeRef target, string property, string? value)
    {
        ArgumentNullException.ThrowIfNull(property);
        return Edit(target, nameof(SetProperty), property, (visual, _) => PropertySetter.Set(visual, property, value));
    }

    /// <summary>
    /// Gives a property another value for a while, whatever it follows, also a function. The app and the user can write it meanwhile, and the source does not
    /// hear of it. <see cref="ResetProperty"/> gives the source back.
    /// </summary>
    /// <param name="target">The visual.</param>
    /// <param name="property">The name of the property.</param>
    /// <param name="value">The value as text, see <see cref="SetProperty"/>.</param>
    /// <returns>Whether it has the value. It has not when the visual has left its window.</returns>
    /// <remarks>
    /// The override ends when the app binds the property again. A second one replaces the first, and the reset gives back what was there before both.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="property"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The visual has no such property.</exception>
    /// <exception cref="FormatException">The text is no value of the type of the property.</exception>
    /// <exception cref="InvalidOperationException">
    /// The property has no public setter, or a type that no text can say. Or the visual is a secret, or the calling thread is not the UI thread.
    /// </exception>
    public bool OverrideProperty(NodeRef target, string property, string? value)
    {
        ArgumentNullException.ThrowIfNull(property);
        return Edit(target, nameof(OverrideProperty), property, (visual, overrides) => overrides[property] = PropertySetter.Override(visual, property, value));
    }

    /// <summary>Ends an override: the property follows its source again, or has the value of its own again.</summary>
    /// <param name="target">The visual.</param>
    /// <param name="property">The name of the property.</param>
    /// <returns>Whether there was an override. There is none any more when the app has bound the property since.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="property"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">
    /// The source follows this property meanwhile: the override stays. Or the visual is a secret, or the calling thread is not the UI thread.
    /// </exception>
    public bool ResetProperty(NodeRef target, string property)
    {
        ArgumentNullException.ThrowIfNull(property);
        var isDone = false;
        Edit(target, nameof(ResetProperty), property, (_, overrides) =>
        {
            isDone = overrides.TryGetValue(property, out var change) && change.Restore();
            overrides.Remove(property);
        });
        return isDone;
    }

    private bool Edit(NodeRef target, string tool, string property, Action<Visual, Dictionary<string, PropertyOverride>> edit)
    {
        if (GetVisual(target) is not { } visual)
        {
            return false;
        }

        if (SnapshotBuilder.IsSecret(visual))
        {
            throw new InvalidOperationException($"{visual.GetType().Name} is a secret, so its properties are neither read nor set by name.");
        }

        _application.Changes?.BeginTool($"{tool} {property}", visual);
        try
        {
            edit(visual, _overrides.GetOrCreateValue(visual));
            return true;
        }
        finally
        {
            _application.Changes?.EndInput();
        }
    }

    /// <summary>
    /// Draws the last scene of a window again, with the CPU, so it needs no display. A change that has not been drawn yet is not in it:
    /// <see cref="RenderAsync"/> waits for it. Only the first picture of a window can have one already: before it nobody has kept the scene, and what is in
    /// the window now is recorded again, so that no secret which was just removed is in the picture.
    /// </summary>
    /// <param name="request">What to draw.</param>
    /// <returns>The picture, or why there is none.</returns>
    /// <remarks>
    /// It draws on the UI thread, and a large picture takes a while. <see cref="RenderAsync"/> does not hold it up. The same request gives the same pixels.
    /// A part has those of the whole window, but single ones can be rounded in another way, by one step of 255. A <see cref="Controls.SceneView{TState}"/> that a GPU draws is empty: only
    /// <see cref="RenderAsync"/> waits for a copy of its image.
    /// </remarks>
    /// <exception cref="ArgumentException">
    /// A number of the request makes no sense, the picture would have more than <see cref="PictureRequest.MaxPixels"/>, or the request names no window and
    /// the app does not have exactly one.
    /// </exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public PictureResult Render(in PictureRequest request)
    {
        _application.Dispatcher.VerifyAccess();
        PictureDrawing.Verify(request);
        return CreateDrawing(request, scenes: null).Draw();
    }

    /// <summary>Draws a window as it is after everything that has changed until now. Any thread can call it.</summary>
    /// <param name="request">What to draw.</param>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns>The picture, or why there is none.</returns>
    /// <remarks>
    /// The UI thread only copies what it has recorded, at the end of a turn. The pixels are made on another thread. A window that nobody can see is laid
    /// out once for it. When the application ends before, the task is canceled.
    /// </remarks>
    /// <exception cref="ArgumentException">As with <see cref="Render"/>.</exception>
    /// <exception cref="InvalidOperationException">The application has ended.</exception>
    /// <exception cref="OperationCanceledException">The token was canceled, or the application has ended meanwhile.</exception>
    public async Task<PictureResult> RenderAsync(PictureRequest request, CancellationToken cancellationToken = default)
    {
        PictureDrawing.Verify(request);
        cancellationToken.ThrowIfCancellationRequested();
        var completion = new TaskCompletionSource<PictureDrawing>(TaskCreationOptions.RunContinuationsAsynchronously);
        await _application.Dispatcher.InvokeAsync(() => Wait(new WaitingPicture(request, completion, cancellationToken))).WaitAsync(cancellationToken).ConfigureAwait(false);
        var drawing = await completion.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        if (drawing.Wait is { } wait)
        {
            await wait.WaitAsync(cancellationToken).ConfigureAwait(false);
        }

        return await Task.Run(drawing.Draw, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Shows the statistics of a window above everything in it: how long its frames took, what the last update did, the memory, and whether the app is at
    /// rest.
    /// </summary>
    /// <param name="window">The window.</param>
    /// <remarks>
    /// It is no part of the app: it takes no pointer and no focus, is in no tree and in no picture of <see cref="Render"/>, and <see cref="Frames"/> does not
    /// count it. It changes at most four times a second, and once more when the app comes to rest.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="window"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The window is not open in this application.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void ShowOverlay(Window window) => ShowOverlay(window, OverlayContent.Statistics);

    /// <summary>Shows something about a window above everything in it: its statistics, the visual under the pointer, what was recorded again.</summary>
    /// <param name="window">The window.</param>
    /// <param name="content">What it shows. It can change while the overlay is there.</param>
    /// <remarks>See <see cref="ShowOverlay(Window)"/>.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="window"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The window is not open in this application, or the content is none of the enum.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void ShowOverlay(Window window, OverlayContent content)
    {
        Verify(window);
        if (content == 0 || (content & ~(OverlayContent.Statistics | OverlayContent.Visual | OverlayContent.Redraws)) != 0)
        {
            throw new ArgumentException($"There is no content {(int)content}.", nameof(content));
        }

        if (window.Overlay is StatisticsOverlay overlay)
        {
            overlay.Content = content;
        }
        else
        {
            window.Overlay = new StatisticsOverlay(window, this, content);
        }
    }

    /// <summary>Hides what <see cref="ShowOverlay(Window)"/> has shown.</summary>
    /// <param name="window">The window.</param>
    /// <exception cref="ArgumentNullException"><paramref name="window"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The window is not open in this application.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void HideOverlay(Window window)
    {
        Verify(window);
        if (window.Overlay is { } overlay)
        {
            window.Overlay = null;
            overlay.Dispose();
            window.InvalidateOverlay();
        }
    }

    /// <summary>Gets whether a window shows its statistics.</summary>
    /// <param name="window">The window.</param>
    /// <returns>Whether it does.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="window"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The window is not open in this application.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public bool IsOverlayShown(Window window)
    {
        Verify(window);
        return window.Overlay is not null;
    }

    private List<CommandInfo> ReadCommands(Window window, SecretValues secrets)
    {
        var infos = new List<CommandInfo>();
        window.FindCommands((owner, commands) =>
        {
            if (owner is not null && SnapshotBuilder.IsSecret(owner))
            {
                return;
            }

            foreach (var command in commands)
            {
                // A function that nobody has called yet does not know what it reads.
                var (text, description) = (command.Text, command.Description);
                if (!secrets.IsMadeFromOne(command.Bind.Text) && !secrets.IsMadeFromOne(command.Bind.Description))
                {
                    infos.Add(new CommandInfo
                    {
                        Text = text,
                        Description = description,
                        Gesture = command.Gesture.IsEmpty ? null : command.Gesture.ToString(_application.KeyboardStyle),
                        IsEnabled = command.IsEnabled,
                        IsRunning = command.IsRunning,
                        IsChecked = command.IsChecked,
                        Importance = command.Importance,
                        Owner = owner?.GetNodeRef() ?? default,
                    });
                }
            }
        });
        return infos;
    }

    /// <summary>Reads something for a tool, with all that is a secret now. The function can call it again for a part.</summary>
    /// <param name="read">Reads it, without what it must not tell.</param>
    internal T Read<T>(Func<SecretValues, T> read)
    {
        FindSecrets();
        T result;
        int before;
        do
        {
            // A function of the app can run for this, and then a secret follows another value than before. A part can have found it already.
            before = _foundSecrets;
            result = read(_secrets);
            FindSecrets();
        }
        while (_foundSecrets != before);
        return result;
    }

    /// <summary>Gets whether a text that the application has made, such as the message of an exception, has the text of a secret in it as it is now.</summary>
    internal bool QuotesSecret(string text)
    {
        FindSecrets();
        return _secrets.IsQuotedIn(text);
    }

    /// <summary>
    /// Remembers from now on each secret that leaves its window. A handler can close a dialog and quote its password after that. Who keeps messages calls this once.
    /// </summary>
    internal void RememberSecrets()
    {
        _application.Leaving += visual =>
        {
            if (SnapshotBuilder.IsSecret(visual) && _secrets.Add(visual))
            {
                _foundSecrets++;
            }
        };
    }

    private void FindSecrets()
    {
        if (_secrets.Find(_application))
        {
            _foundSecrets++;
        }
    }

    private void Verify(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        _application.Dispatcher.VerifyAccess();
        if (!ReferenceEquals(window.Application, _application))
        {
            throw new ArgumentException($"{window} is not open in this application.", nameof(window));
        }
    }

    private bool PreviewKey(Window window, InputEvent input)
    {
        if (input.Kind == InputEventKind.KeyUp)
        {
            // Who has got the first half of a key press gets the second one too, whatever has happened to the modifiers.
            var isOurs = _pressedKey != Key.None && input.Key == _pressedKey;
            _pressedKey = isOurs ? Key.None : _pressedKey;
            return isOurs;
        }

        if (input.IsRepeat)
        {
            return _pressedKey != Key.None && input.Key == _pressedKey;
        }

        if (OverlayKey is null || input.Key != OverlayKey || input.Modifiers is not (KeyModifiers.None or KeyModifiers.Shift))
        {
            return false;
        }

        _pressedKey = input.Key;
        var content = window.Overlay is StatisticsOverlay overlay ? overlay.Content : default;
        content = input.Modifiers == KeyModifiers.Shift
            ? content ^ OverlayContent.Redraws
            : (content & (OverlayContent.Statistics | OverlayContent.Visual)) switch
            {
                0 => content | OverlayContent.Statistics,
                OverlayContent.Statistics => content | OverlayContent.Visual,
                _ => content & OverlayContent.Redraws,
            };
        if (content == 0)
        {
            HideOverlay(window);
        }
        else
        {
            ShowOverlay(window, content);
        }

        return true;
    }

    private void Wait(WaitingPicture picture)
    {
        if (_waiting.Count == 0)
        {
            _application.SceneIsReady += CopyScenes;
            _application.Ended += CancelWaiting;
            _application.Loop.RequestTurn();
        }

        _waiting.Add(picture);
    }

    /// <summary>At the end of a turn the scene has all that has changed.</summary>
    private void CopyScenes()
    {
        foreach (var (request, completion, cancellationToken) in TakeWaiting())
        {
            if (cancellationToken.IsCancellationRequested)
            {
                completion.TrySetCanceled(cancellationToken);
                continue;
            }

            try
            {
                // A window that nobody can see was left out in the turn.
                FindTarget(request)?.SystemWindow?.FrameUnseen();
                completion.TrySetResult(CreateDrawing(request, new SceneReading()));
            }
            catch (Exception exception)
            {
                completion.TrySetException(exception);
            }
        }

        // The turn has ended for the log already, and this work ends here.
        _application.Changes?.EndInput();
    }

    private void CancelWaiting()
    {
        foreach (var (_, completion, _) in TakeWaiting())
        {
            completion.TrySetCanceled();
        }
    }

    private WaitingPicture[] TakeWaiting()
    {
        _application.SceneIsReady -= CopyScenes;
        _application.Ended -= CancelWaiting;
        var waiting = _waiting.ToArray();
        _waiting.Clear();
        return waiting;
    }

    private PictureDrawing CreateDrawing(in PictureRequest request, SceneReading? scenes)
    {
        var target = FindTarget(request);
        if (target?.SystemWindow is { LastScene: null } window)
        {
            KeepLastScene(window);
        }

        // From the first picture on, each window keeps a copy of its last scene. The recordings are shared, so it costs little.
        if (!_keepsScenes)
        {
            _keepsScenes = true;
            _application.SceneIsMade += KeepScene;
        }

        return PictureDrawing.Create(target, request, scenes);
    }

    /// <summary>Keeps a scene that was just made.</summary>
    private void KeepScene(Window window, Scene scene)
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        var copy = window.LastScene ?? new Scene();
        var aroundSecrets = copy.AroundSecrets;
        window.LastScene = null;
        copy.CopyFrom(scene);
        try
        {
            window.AddPopupsTo(copy);
            PictureDrawing.CoverSecrets(copy, window, aroundSecrets);
            window.LastScene = copy;
        }
        catch (Exception)
        {
            // Code of a visual has failed, and the app must not end because of a tool. There is no scene then, and who asks for the next picture gets the
            // exception.
            copy.Reset(default, default, 0, 0);
        }

        AllocatedForScenes += GC.GetAllocatedBytesForCurrentThread() - before;
    }

    /// <summary>Makes a copy of the last scene afterwards, from what the visuals have recorded.</summary>
    private static void KeepLastScene(Window window)
    {
        if (window is not { SceneNumber: > 0, Group: { } group, View: { } view })
        {
            return;
        }

        var scene = new Scene();
        try
        {
            scene.Reset(group.Background, view.Metrics, view.MetricsVersion, window.SceneNumber);
            window.AddTo(scene);
            window.AddPopupsTo(scene);
            PictureDrawing.CoverSecretsAfterwards(scene, window);
            window.LastScene = scene;
        }
        catch
        {
            scene.Reset(default, default, 0, 0);
            throw;
        }
    }

    private Visual? FindTarget(in PictureRequest request)
    {
        if (!request.Target.IsNone)
        {
            return GetVisual(request.Target);
        }

        return _application.SystemWindows is [var window]
            ? window
            : throw new ArgumentException($"The app has {_application.SystemWindows.Count} windows. Name one as the target.", nameof(request));
    }

    private readonly record struct WaitingPicture(PictureRequest Request, TaskCompletionSource<PictureDrawing> Completion, CancellationToken CancellationToken);
}
