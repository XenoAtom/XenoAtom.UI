// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI;

/// <summary>A window of an application, with a title bar and one visual that fills the rest.</summary>
/// <remarks>
/// <para>
/// <see cref="Visual.Width"/> and <see cref="Visual.Height"/> are the size with which it opens, 960 by 640 when they are not set. After this the user
/// decides, and <see cref="Visual.Size"/> says how large it is. All sizes of a window are the one of what the application draws: the <see cref="TitleBar"/> is in it, and
/// a frame of the system is not.
/// </para>
/// <para>It has a <see cref="TitleBar"/> without a line of code. <see cref="FrameKind"/> gives the frame back to the system.</para>
/// </remarks>
/// <example>
/// <code>
/// new Window("Notes") { Width = 640, Height = 480, Content = new TextArea() }
/// </code>
/// </example>
public sealed partial class Window : Visual
{
    private GroupRun? _groups;
    private Run? _requestRun;
    private RunQueue? _queue;
    private WindowRequest _request;
    private bool _isSceneInvalid;
    private (long Version, TimeSpan Duration) _lookOfScene;

    // Who counts the first layout already, when this window has come into the place of another one.
    private WindowFrameRecorder? _begun;
    private bool _isInFrame;
    private bool _isOverlayInvalid;
    private long _overlayVersion;

    // The one of the last scene, for the same scene with another picture of the overlay.
    private bool _hasSecretInScene;
    private volatile WindowFrameRecorder? _frames;

    /// <summary>Initializes a new instance of the <see cref="Window"/> class.</summary>
    /// <param name="title">The title.</param>
    /// <exception cref="ArgumentNullException"><paramref name="title"/> is <see langword="null"/>.</exception>
    public Window(string title)
    {
        ArgumentNullException.ThrowIfNull(title);
        Motions = new WindowMotions(this);
        Title = title;
        Scale = 1;
    }

    /// <summary>Gets or sets the title.</summary>
    [Bindable]
    public partial string Title { get; set; }

    /// <summary>Gets or sets the color behind everything. By default <see cref="ThemeColor.Plate"/>.</summary>
    [Bindable]
    public partial ThemeColor Background { get; set; } = ThemeColor.Plate;

    /// <summary>Gets or sets what is in the window.</summary>
    /// <exception cref="InvalidOperationException">The visual is in another one already.</exception>
    public Visual? Content
    {
        get
        {
            _ = Children;
            return UntrackedContent;
        }
        set
        {
            VerifyAccess();
            var old = UntrackedContent;
            if (ReferenceEquals(value, old))
            {
                return;
            }

            if (old is not null)
            {
                RemoveChild(old);
            }

            if (value is not null)
            {
                InsertChild(IndexOfContent, value);
            }
        }
    }

    /// <summary>Gets whether this is the window with which the user works.</summary>
    public bool IsActive => (State & WindowState.Active) != 0;

    /// <summary>Gets the pixels of the display in one unit.</summary>
    [Bindable(Kind = PropertyKind.Scale)]
    public partial double Scale { get; private set; }

    /// <summary>Gets the application, while the window is open.</summary>
    public Application? Application { get; private set; }

    /// <summary>Gets the runs of this window. While nobody can see it, they wait.</summary>
    internal RunQueue Queue => _queue!;

    /// <summary>Gets the number of the last scene that the window thread has got, or 0.</summary>
    internal long SceneNumber { get; private set; }

    /// <summary>Gets or sets who writes down what the scenes and frames of this window cost, while somebody listens. Both threads read it.</summary>
    internal WindowFrameRecorder? Frames
    {
        get => _frames;
        set => _frames = value;
    }

    /// <summary>
    /// Gets or sets a copy of the scene that the window thread has got last, or <see langword="null"/>. The inspector makes it for its pictures: a visual that is
    /// removed takes its recordings with it, and until the next scene the window still shows them.
    /// </summary>
    internal Scene? LastScene { get; set; }

    /// <summary>Gets or sets what a tool shows above everything, or <see langword="null"/>.</summary>
    internal SceneOverlay? Overlay { get; set; }

    /// <summary>Gets everything that moves in the window.</summary>
    internal WindowMotions Motions { get; }

    /// <summary>Gets the <see cref="Scene.Look"/> for the next scene.</summary>
    internal (long Version, TimeSpan Duration) Look { get; private set; }

    // How often the layout has given something another place, and how often it had when the renderers became other ones. It is -1 when the sizes are other ones.
    private long _places;
    private long? _placesOfLook;

    /// <summary>Gets the pictures that can be used again.</summary>
    internal SegmentPool Segments { get; } = new();

    /// <summary>Gets the window on the other side.</summary>
    internal WindowView? View { get; private set; }

    /// <summary>Describes what is in the window, as a screen reader or a test sees it.</summary>
    /// <returns>The nodes. The first one is the window. <see cref="AppInspector.Capture"/> gives more than this.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread, or the window is not open.</exception>
    public UISnapshot GetSemanticTree()
    {
        VerifyAccess();
        return Application is null
            ? throw new InvalidOperationException($"{this} is not open.")
            : SnapshotBuilder.Create([this], new SnapshotOptions { MaxNodes = int.MaxValue, MaxTextLength = int.MaxValue });
    }

    /// <summary>
    /// Lets a screen reader say something that a person who sees the window notices by themself, such as "Saved". It does not interrupt what the screen reader
    /// says now.
    /// </summary>
    /// <param name="text">A short text in the language of the user.</param>
    /// <remarks>
    /// Without a screen reader, and while the window is not open, nothing happens. A toast, an error of a field and a <see cref="Role.Alert"/> are
    /// said without this.
    /// </remarks>
    /// <exception cref="ArgumentException"><paramref name="text"/> is empty.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void Announce(string text) => Announce(text, isUrgent: false);

    /// <summary>Lets a screen reader say something. See <see cref="Announce(string)"/>.</summary>
    /// <param name="text">A short text in the language of the user.</param>
    /// <param name="isUrgent">Whether it interrupts what the screen reader says now. This is only for what cannot wait, such as a lost connection.</param>
    /// <exception cref="ArgumentException"><paramref name="text"/> is empty.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void Announce(string text, bool isUrgent)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        VerifyAccess();
        Application?.Announce(SystemWindow ?? this, new SemanticAnnouncement(text, isUrgent));
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        semantics.Role = Role.Window;
        semantics.Name = Title;
        if (IsModal)
        {
            semantics.States |= SemanticStates.Modal;
        }

        if (IsInner)
        {
            semantics.Actions |= SemanticActions.Focus | SemanticActions.Dismiss;
        }

        if (SystemDialog is not null)
        {
            // Nothing in the window tells it otherwise, and a tool would wonder why nobody answers.
            semantics.Help = UIStrings.Of(this).SystemDialogIsOpen;
        }
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        switch (request.Action)
        {
            case SemanticActions.Focus when IsInner:
                Activate();
                return ReferenceEquals(SystemWindow?.Inner?.Active, this);
            case SemanticActions.Dismiss when IsInner:
                RequestClose();
                return true;
            default:
                return base.OnAction(request);
        }
    }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        // How large the content can be is known when the title has its place. One in an area answers in MeasureInner.
        return new SizeHints(Size);
    }

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        if (_place is null)
        {
            MeasureContent(context);
        }

        var bounds = context.Bounds;
        var top = MeasureTitle(context).Height;
        if (_titlePlace is { } title)
        {
            top = Math.Min(top, bounds.Height);
            context.Arrange(title, new RectF64(bounds.Left, bounds.Top, bounds.Right, bounds.Top + top), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }

        if (Content is { } content)
        {
            context.Arrange(content, new RectF64(bounds.Left, bounds.Top + top, bounds.Right, bounds.Bottom));
        }

        if (_over is { } over)
        {
            context.Arrange(over, new RectF64(bounds.Left, bounds.Top + top, bounds.Right, bounds.Bottom), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }
    }

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        if (_place is not null && !IsTransparent)
        {
            // On the screen the scene has this color.
            context.Fill(context.Bounds, Background);
        }

        base.OnRender(context);
        if (HasPlainEdge)
        {
            context.Outline(context.Bounds, 0, 1, ThemeColor.LineStrong);
        }
    }

    /// <summary>Gets or sets where the window gets its look, or <see langword="null"/> for the application. A part of another window that has its own window looks as it did there.</summary>
    internal StyleScope? ScopeAround
    {
        get;
        set
        {
            field = value;
            if (value is not null && Scope is not null)
            {
                SetScopeAround(value);
            }
        }
    }

    internal void Open(Application application, WindowView view)
    {
        Application = application;
        View = view;
        _queue = application.CreateQueue();

        // In an area it had a place, and nothing lays it out in the window of the system.
        Position = default;
        if (ReferenceEquals(view.Window, this))
        {
            // Otherwise it comes into the place of another window, whose frames are still drawn.
            Motions.Main = view.Motions;
        }

        try
        {
            MakeTitleBar();
            Attach(this, 0, ScopeAround ?? application.Scope);
        }
        catch
        {
            // Code of the app has failed when the visuals were in the window already.
            try
            {
                DetachAll();
            }
            finally
            {
                Overlay?.Dispose();
                (Application, View, Frames, Overlay) = (null, null, null, null);
            }

            throw;
        }

        if (!ReferenceEquals(View, view))
        {
            // Code in it has closed the window to which it belongs, so it has closed too.
            return;
        }

        Frames ??= application.Frames?.Open(this);
        _groups = new GroupRun(this);
        Queue.Enqueue(_groups);
        _requestRun = application.Queue.Add(SendRequest);
    }

    /// <summary>Lets the visuals go. After this the window can be opened again.</summary>
    internal void Leave()
    {
        try
        {
            try
            {
                Application?.Drags?.Cancel(this, isClosing: true);
            }
            finally
            {
                _groups?.Dispose();
                _requestRun?.Dispose();
                (_groups, _requestRun, _begun) = (null, null, null);
                try
                {
                    DetachAll();
                }
                finally
                {
                    ForgetLost();
                }
            }
        }
        finally
        {
            Overlay?.Dispose();
            LastScene?.Reset(default, default, 0, 0);
            (Application, View, Frames, Overlay, LastScene, Inner) = (null, null, null, null, null, null);
            LeaveInput();
            LeaveHosting();
        }
    }

    // Work that the app begins while the visuals leave does not belong to this window any more.
    private void DetachAll()
    {
        var wasClosing = IsClosing;
        IsClosing = true;
        try
        {
            Detach();
        }
        finally
        {
            IsClosing = wasClosing;
        }
    }

    internal void Resize(in WindowMetrics metrics)
    {
        Scale = metrics.Scale;
        Size = metrics.Size;
        SystemButtons = metrics.SystemButtons;
        foreach (var layer in _layers)
        {
            layer.Size = metrics.Size;
        }

        Inner?.Mirror();
        InvalidateScene();
    }

    /// <summary>
    /// The theme or the skin is another one, here or in a part of the window. The look from before fades, over the whole window, when everything stays at its place. Otherwise the new
    /// one is there at once.
    /// </summary>
    /// <param name="scope">What has another one, or <see langword="null"/> when it is in no window.</param>
    /// <param name="changed">What is another one.</param>
    internal void FadeLook(StyleScope? scope, LookPart changed)
    {
        if (changed != LookPart.None && scope is not null && Application is { ControlMotions.Look: var motion } application && motion != Motion.None)
        {
            Look = (Look.Version + 1, motion.GetDuration(application.MotionSpeed));
            _placesOfLook = changed switch
            {
                LookPart.Sizes => -1,
                LookPart.Renderers => _placesOfLook ?? _places,
                _ => _placesOfLook,
            };

            // Perhaps nothing in the window reads it. Only a frame can tell.
            application.Loop.RequestFrame();
        }
    }

    /// <summary>Ends the fade of an old look, such as when everything goes to the other side: each text would be there twice.</summary>
    internal void EndLookFade() => (Look, _placesOfLook) = ((Look.Version + 1, Look.Duration), -1);

    /// <summary>The layout gives a visual another place or size.</summary>
    internal void OnPlaced() => _places++;

    internal void InvalidateGroups() => _groups?.Invalidate();

    /// <summary>Makes this frame give a new scene to the window thread.</summary>
    internal void InvalidateScene()
    {
        _isSceneInvalid = true;

        // This frame shows what it records itself. If it asked for another one, runs that do not settle would keep the app busy.
        if (!_isInFrame)
        {
            Application?.Loop.RequestFrame();
        }
    }

    /// <summary>Lays out and records what has changed, when somebody can see it.</summary>
    internal void Frame()
    {
        if (CanFrame)
        {
            Update();
            FocusModal();
        }
    }

    /// <summary>Does the same for a window that nobody can see, when somebody wants a picture of it.</summary>
    internal void FrameUnseen()
    {
        if (View is { MetricsVersion: not 0 } && !CanFrame)
        {
            Update();
        }
    }

    /// <summary>
    /// Shows what has changed until now, in the middle of an event. A field calls this before it tells the app about a new text, so a slow handler does not
    /// keep the letter from the screen.
    /// </summary>
    internal void FrameNow()
    {
        if (!_isInFrame && Application is not null)
        {
            Frame();
        }
    }

    private void Update()
    {
        var frames = Frames;
        if (!ReferenceEquals(frames, _begun))
        {
            frames?.BeginUpdate();
        }

        _begun = null;
        try
        {
            UpdateContent(frames);
        }
        catch
        {
            // Nobody knows what the window says now, so no answer counts for what it has said before.
            LeaveContent();
            throw;
        }

        Motions.IsUnseen = _isHidden;
    }

    private void UpdateContent(WindowFrameRecorder? frames)
    {
        Application!.Changes?.BeginUpdate();
        ReleaseHidden();
        _isInFrame = true;
        try
        {
            Queue.Flush();
            if (ReleaseHidden())
            {
                // The frame itself has hidden it, such as with another item in a list.
                Queue.Flush();
            }

            if (ScrollNow() | CloseScrolledLayers())
            {
                Queue.Flush();
            }

            if (FocusNeighbor())
            {
                Queue.Flush();
            }

            if (UpdatePopups())
            {
                Queue.Flush();
            }
        }
        finally
        {
            _isInFrame = false;
        }

        // What the pointer shows can follow a value of the app.
        UpdateCursor();
        UpdateTextInput();
        frames?.EndUpdate();
        if (FitContent())
        {
            Publish();
        }
    }

    /// <summary>Gives the pictures to the window thread when there are other ones than in the last frame.</summary>
    private void Publish()
    {
        // With another picture of the overlay alone it is the same scene for the app.
        var isNew = _isSceneInvalid;
        if (!isNew)
        {
            // Nothing looks another way, so there is nothing that could fade with a later scene.
            Look = _lookOfScene;
        }
        else if (_placesOfLook is { } places && places != _places)
        {
            Look = (Look.Version, TimeSpan.Zero);
        }

        FieldHelper.Clear(ref _placesOfLook);

        if ((!isNew && !(_isOverlayInvalid && SceneNumber > 0)) || Group is null || View is not { } view)
        {
            return;
        }

        (_isSceneInvalid, _isOverlayInvalid) = (false, false);
        var scene = view.Scenes.Back;
        scene.Reset(IsTransparent && view.Metrics.IsTransparent ? default : Group.Background, view.Metrics, view.MetricsVersion, isNew ? ++SceneNumber : SceneNumber);
        scene.Look = _lookOfScene = Look;
        Motions.BeginScene(Motions.Main, view.MetricsVersion);
        AddTo(scene);
        Motions.EndScene(scene);
        if (isNew)
        {
            foreach (var layer in _layers)
            {
                layer.MakeScene(SceneNumber);
            }

            // From here on nothing is work of the app, and the window thread can draw the scene before this thread goes on.
            Frames?.Finished(SceneNumber);
            Application!.OnSceneMade(this, scene);
            _hasSecretInScene = scene.HasSecret;
        }
        else
        {
            // It is the same picture again, and nobody looks into it a second time.
            scene.HasSecret = _hasSecretInScene;
        }

        scene.IsBlocked = IsBlocked;
        scene.IsMovedByContent = Bind.IsMovedByContent.Peek();
        scene.TakesTitle = (Application!.Features & PlatformFeatures.SilentTitle) != 0 && HasDismissed;
        Overlay?.AddTo(scene);
        scene.OverlayVersion = Overlay?.Version ?? 0;
        if (isNew)
        {
            WatchScene(view);
        }
        else
        {
            foreach (var layer in _layers)
            {
                layer.MakeMarks(SceneNumber);
            }
        }

        view.Publish();
        _hasPublished = true;
        foreach (var layer in _layers)
        {
            layer.PublishScene();
        }

        Segments.EndScene();

        if (isNew)
        {
            Application!.Changes?.Published(this, SceneNumber);
            Overlay?.OnSceneMade();
        }
    }

    /// <summary>Gives the next <see cref="SceneOverlay.Version"/>.</summary>
    internal long TakeOverlayVersion() => ++_overlayVersion;

    /// <summary>Makes this frame show another picture of the overlay, or none.</summary>
    internal void InvalidateOverlay()
    {
        _isOverlayInvalid = true;
        Application?.Loop.RequestFrame();
    }

    /// <summary>Takes a visual out of all that the window knows of it.</summary>
    internal void Forget(Visual visual)
    {
        CloseLayersOf(visual);
        ForgetInput(visual);
        ForgetNumber(visual);
        Motions.Forget(visual);
        Inner?.Forget(visual);
    }

    /// <summary>A visual shows something else from now on, and nobody has used it. Whoever knows it from before does not find it any more.</summary>
    internal void Renew(Visual visual)
    {
        CloseLayersOf(visual);
        ForgetInput(visual);
        ForgetNumber(visual);
        if (_scrollsTo is var (wanted, _, _) && ReferenceEquals(wanted, visual))
        {
            // Somebody wanted to see the item before.
            FieldHelper.Clear(ref _scrollsTo);
        }
    }

    /// <summary>Gets whether a person works with something in a visual, or a layer of it is open. Then it has to stay.</summary>
    internal bool IsUsing(Visual visual)
    {
        if (HasFocusPlaceIn(visual) || (_captured is not null && visual.IsSelfOrAround(_captured)) || (_press.Source is { } source && visual.IsSelfOrAround(source)))
        {
            return true;
        }

        foreach (var layer in _layers)
        {
            if (visual.IsSelfOrAround(layer.Parent) || visual.IsSelfOrAround(layer.Anchor))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Lets nobody find a visual by its number.</summary>
    internal void ForgetNumber(Visual visual) => _targets.Remove(visual.Number);

    /// <summary>Gets the number of a visual for somebody outside of the UI thread, and remembers whose number it is while the visual is here.</summary>
    internal int GetNumber(Visual visual)
    {
        _targets.TryAdd(visual.Number, visual);
        return visual.Number;
    }

    /// <summary>Finds the visual to which the window thread sends an event of the pointer.</summary>
    internal Visual? FindTarget(int number) => _targets.GetValueOrDefault(number);

    /// <summary>Finds a visual that is still where it was when the outside heard of it.</summary>
    internal Visual? FindVisual(NodeRef target)
        => _targets.GetValueOrDefault(target.Number) is { } visual && visual.NodeVersion == target.Version ? visual : null;
}
