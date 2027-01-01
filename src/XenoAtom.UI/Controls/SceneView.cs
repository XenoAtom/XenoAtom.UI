// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI.Controls;

/// <summary>Shows what an engine draws, such as the view of a 3D editor. An application makes a <see cref="SceneView{TState}"/>.</summary>
/// <remarks>It is a visual like each other one: it can be cut off, fade, and lie below other controls. The app handles its pointer and keys, and finds itself what was hit in the scene.</remarks>
public abstract partial class SceneView : Control
{
    private SceneEngine[] _engines = [];
    private UILoop? _loop;

    private protected SceneView()
    {
        (HorizontalAlignment, VerticalAlignment) = (HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
    }

    /// <summary>
    /// Gets or sets whether the engine draws an image for each refresh of the display, with the <c>Time</c> of its frame. By default it does not: then it draws only after a change of its state, its size
    /// or after <see cref="Redraw"/>, and costs nothing else. It rests while nobody can see the view.
    /// </summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial bool IsRunning { get; set; }

    /// <summary>
    /// Gets or sets how many pixels the engine draws for one of the screen, in each direction. By default 1. With 0.5 it has a quarter of the work, and its image is drawn larger, such as while the
    /// user moves the camera of a heavy scene.
    /// </summary>
    /// <remarks>It is between 0.1 and 4.</remarks>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial double ResolutionScale { get; set; } = 1;

    /// <summary>Gets or sets the radius of the corners, in units. By default they are square.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial double CornerRadius { get; set; }

    /// <summary>Gets or sets what a person who does not see it has to know: what is there, and what it says. A screen reader reads it after the name.</summary>
    [Bindable]
    public partial string? Description { get; set; }

    /// <summary>Gets whether the engine draws, and if not, why.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial SceneStatus Status { get; private set; }

    /// <summary>Gets what the engine has thrown, or <see langword="null"/>.</summary>
    [Bindable]
    public partial Exception? Error { get; private set; }

    /// <summary>Grows with each call of <see cref="Redraw"/>.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    internal partial int Revision { get; private set; }

    /// <summary>Grows with each call of <see cref="Retry"/>.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    internal partial int Attempt { get; private set; }

    /// <summary>Gets what stands in the place of the scene when there is none, or <see langword="null"/>. A renderer gives it its place and draws it.</summary>
    public Visual? Notice => UntrackedChildren is [var notice, ..] ? notice : null;

    /// <summary>Gets the side of the view on the window thread.</summary>
    private protected SceneDrawing Drawing { get; } = new();

    /// <summary>Gets the number of the time that the view is in a window now. A time in the past never counts again.</summary>
    private protected int Visit { get; private set; }

    internal bool IsInWindow => SystemWindow is not null;

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => true;

    /// <inheritdoc/>
    /// <remarks>Only when the app listens to its keys.</remarks>
    protected internal override bool IsFocusable => HasListener(KeyDownEvent);

    /// <inheritdoc/>
    /// <remarks>A finger turns the scene when the app takes the press.</remarks>
    protected internal override DragDirections TouchDrag => HasListener(PointerPressedEvent) ? DragDirections.Horizontal | DragDirections.Vertical : DragDirections.None;

    /// <summary>Lets the engine draw again, because something other than its state has changed.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread. The engine itself has a method for all threads.</exception>
    public void Redraw()
    {
        VerifyAccess();
        Revision = Bind.Revision.Peek() + 1;
    }

    /// <summary>Begins again after <see cref="SceneStatus.Failed"/>: the engine is made anew. Otherwise it does nothing.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void Retry()
    {
        VerifyAccess();
        if (Bind.Status.Peek() == SceneStatus.Failed)
        {
            SetStatus(SceneStatus.Waiting, null);
            Attempt = Bind.Attempt.Peek() + 1;
        }
    }

    /// <summary>Draws the scene, for a renderer of this control.</summary>
    /// <param name="context">What the renderer draws with.</param>
    /// <param name="place">The place. The engine gets as many pixels as it has on the screen.</param>
    /// <param name="radius">The radius of its corners.</param>
    public void DrawScene(DrawContext context, RectF64 place, double radius)
    {
        if (place is { Width: > 0, Height: > 0 })
        {
            context.Scene(GetRequest(radius > 0 ? radius : 0), place);
        }
    }

    /// <summary>Called when the window thread has something to say. What belongs to an older time in a window does not count.</summary>
    internal void OnStatus(int visit, SceneStatus status, Exception? error)
    {
        if (visit != Visit || !IsInWindow)
        {
            return;
        }

        if (error is not null)
        {
            SystemWindow!.Application?.ReportPart(error, ToString());
        }

        SetStatus(status, error);
    }

    /// <summary>Gets what the picture that is made now shows.</summary>
    private protected abstract SceneRequest GetRequest(double radius);

    /// <summary>Called when no new picture needs the last request.</summary>
    private protected abstract void DropRequest();

    private protected void SetEngines(SceneEngine[] engines)
    {
        if (engines.Length == 0)
        {
            throw new ArgumentException("A view needs an engine.", nameof(engines));
        }

        for (var i = 0; i < engines.Length; i++)
        {
            ArgumentNullException.ThrowIfNull(engines[i], nameof(engines));
            if (engines[i].Owner is not null || Array.IndexOf(engines, engines[i]) != i)
            {
                throw new ArgumentException($"{engines[i].GetType().Name} belongs to another view, or stands here twice. Each view needs an engine of its own.", nameof(engines));
            }
        }

        // Only now, because an engine whose view was never made can be used for another one.
        foreach (var engine in engines)
        {
            engine.Owner = this;
        }

        _engines = engines;
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetSceneView(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        (semantics.Role, semantics.Value) = (Role.Image, Description);
        if (Status is SceneStatus.NotSupported or SceneStatus.Failed)
        {
            semantics.Role = Role.Group;
        }
    }

    /// <inheritdoc/>
    protected override void OnAttached()
    {
        base.OnAttached();
        var application = SystemWindow!.Application!;
        _loop = application.Loop;
        if (application.WindowLoop.Scenes is not SceneBoard board)
        {
            application.WindowLoop.Scenes = board = new SceneBoard(application.WindowLoop);
        }

        Drawing.Connect(board, this, _engines, ++Visit);
    }

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        base.OnDetached();

        // It can come back in this turn, also into another window. Then the engine goes on.
        var (visit, drawing) = (Visit, Drawing);
        _loop?.PostWithApplication(application =>
        {
            if (Visit == visit && !IsInWindow)
            {
                DropRequest();
                SetStatus(SceneStatus.Waiting, null);
                application.WindowLoop.Post(() => drawing.Close(visit));
            }
        });
    }

    private void SetStatus(SceneStatus status, Exception? error)
    {
        (Status, Error) = (status, error);
        SetChildren(status is SceneStatus.NotSupported or SceneStatus.Failed ? [new SceneNotice(this, error)] : []);
    }
}

/// <summary>Shows what an engine draws from a state: with the GPU, or into memory.</summary>
/// <typeparam name="TState">
/// What the engine gets: a value with all that one frame needs from the UI, such as the camera and the colors. Best is a <see langword="readonly"/> <see langword="record"/> <see langword="struct"/>.
/// It goes to another thread, so nothing in it can change later.
/// </typeparam>
/// <remarks>
/// <code>
/// new SceneView&lt;Camera&gt;(() =&gt; new Camera(turn.Value, zoom.Value), new MetalCubes(), new VulkanCubes())
/// {
///     Name = "Cubes",
///     IsRunning = true,
/// }
/// </code>
/// <para>The first engine that the window can use draws. The engine draws again when the state is another one. Nothing else of the window is drawn again for it.</para>
/// </remarks>
public sealed partial class SceneView<TState> : SceneView
{
    private readonly Stack<SceneRequest<TState>> _free = new();
    private SceneRequest<TState>? _last;
    private int _revision;
    private long _version;

    /// <summary>Initializes a new instance of the <see cref="SceneView{TState}"/> class.</summary>
    /// <param name="engines">What can draw it. The first one that the window can use does.</param>
    /// <exception cref="ArgumentException">There is no engine, or one belongs to another view.</exception>
    /// <exception cref="ArgumentNullException">An engine is <see langword="null"/>.</exception>
    public SceneView(params ReadOnlySpan<SceneEngine<TState>> engines)
    {
        var all = new SceneEngine[engines.Length];
        for (var i = 0; i < all.Length; i++)
        {
            all[i] = engines[i];
        }

        SetEngines(all);
    }

    /// <summary>Initializes a new instance of the <see cref="SceneView{TState}"/> class.</summary>
    /// <param name="state">Gives the state. It runs again when something changes that it has read.</param>
    /// <param name="engines">What can draw it. The first one that the window can use does.</param>
    /// <exception cref="ArgumentException">There is no engine, or one belongs to another view.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="state"/> or an engine is <see langword="null"/>.</exception>
    public SceneView(Func<TState> state, params ReadOnlySpan<SceneEngine<TState>> engines) : this(engines)
    {
        ArgumentNullException.ThrowIfNull(state);
        this.State(state);
    }

    /// <summary>Gets or sets what the engine shows.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial TState State { get; set; } = default!;

    private protected override SceneRequest GetRequest(double radius)
    {
        var (state, isRunning, scale) = (State, IsRunning, ResolutionScale);
        var (revision, attempt) = (Revision, Attempt);
        scale = scale > 0 ? Math.Clamp(scale, .1, 4) : 1;
        var last = _last;
        var isSame = last is not null && revision == _revision && EqualityComparer<TState>.Default.Equals(last.State, state);
        if (isSame && last!.Visit == Visit && last.Attempt == attempt && last.IsRunning == isRunning && last.ResolutionScale == scale && last.Radius == radius)
        {
            return last;
        }

        _version += isSame ? 0 : 1;
        _revision = revision;
        var next = _free.Count > 0 ? _free.Pop() : new SceneRequest<TState>(_free);
        (next.Drawing, next.Visit, next.Version, next.Attempt, next.IsRunning, next.ResolutionScale, next.Radius, next.State) = (Drawing, Visit, _version, attempt, isRunning, scale, radius, state);
        next.AddUse();
        last?.Release();
        _last = next;
        return next;
    }

    private protected override void DropRequest()
    {
        _last?.Release();
        _last = null;
    }
}
