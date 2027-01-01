// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI.Hosting;

/// <summary>
/// A view of an engine on the window thread, for a presenter: <see cref="WindowFrame.Scenes"/> has those of a frame. An application uses <see cref="SceneView{TState}"/>, and a platform that gives its
/// frames on to a presenter of the framework needs nothing of this.
/// </summary>
/// <remarks>
/// A presenter asks with <see cref="FindEngine"/> for an engine that it can use, and gives with <see cref="Use"/> what draws it. Then, for each view with <see cref="NeedsFrame"/>, it lets the engine draw
/// an image of the given <see cref="Size"/>, and gives it with <see cref="Show"/> before it draws the picture of the window.
/// </remarks>
public sealed class SceneDrawing
{
    // After a pause of any length, such as in a hidden window, something that moves goes on where it was.
    private static readonly TimeSpan s_longestStep = TimeSpan.FromMilliseconds(250);

    // A window that is hidden draws no frame. Then a tool gets the last image after so many milliseconds.
    private const int LongestReading = 1000;

    private readonly Lock _lock = new();
    private readonly Action _redraw;
    private readonly Action _present;

    // Nothing of the application while the view is in no window. The last scenes of a window can still have this object then.
    private SceneView? _view;
    private SceneEngine[] _engines = [];
    private int _connectedVisit;
    private SceneBoard? _board;
    private SceneRequest? _request;
    private ImageSlot? _slot;
    private int _visit;
    private int _attempt;
    private long _version = -1;
    private bool _isRetiring;
    private bool _isAwaited;
    private bool _isPostponed;
    private bool _wasRunning;
    private TimeSpan _lastTime;
    private TimeSpan _shownTime;
    private SceneStatus _status;
    private volatile int _closedVisit;
    private volatile bool _hasFailed;
    private volatile bool _isNotSupported;
    private volatile WritableBitmap? _readable;
    private long _readableVersion;
    private List<Reading>? _readings;

    internal SceneDrawing()
    {
        _present = () => View?.DrawEngine();
        _redraw = () =>
        {
            NeedsFrame = true;
            _present();
        };
    }

    /// <summary>Gets how many pixels the image has to have.</summary>
    public Size32 Size { get; private set; }

    /// <summary>Gets how many pixels of the image are in a unit of the window.</summary>
    public double Scale { get; private set; }

    /// <summary>Gets how long the view has been running until this frame. It stands still while <see cref="SceneView.IsRunning"/> is off, and while nobody sees the view.</summary>
    public TimeSpan Time { get; private set; }

    /// <summary>Gets how much of the <see cref="Time"/> has gone since the last image.</summary>
    public TimeSpan Elapsed => Time - _shownTime;

    /// <summary>Gets whether the engine has to draw a new image. Otherwise the last one is still right.</summary>
    public bool NeedsFrame { get; private set; }

    /// <summary>Gets what draws the engine, or <see langword="null"/> while nobody has taken it.</summary>
    public SceneSurface? Surface { get; private set; }

    /// <summary>Gets or sets the window that shows the view.</summary>
    internal WindowView? View { get; set; }

    /// <summary>Gets the number of the last frame that had the view.</summary>
    internal long SeenFrame { get; private set; }

    /// <summary>Gets or sets whether the frame that the user sees has the view.</summary>
    internal bool IsInFrame { get; set; }

    /// <summary>Gets whether the view has left its window for good.</summary>
    internal bool IsClosed => _visit <= _closedVisit;

    /// <summary>Finds the first engine of the view that the caller can use. One that draws into memory can be used everywhere, so nothing behind it counts.</summary>
    /// <typeparam name="TEngine">What the engine has to be.</typeparam>
    /// <returns>The engine, or <see langword="null"/> when there is none.</returns>
    public TEngine? FindEngine<TEngine>()
        where TEngine : class
    {
        foreach (var engine in _engines)
        {
            if (engine is TEngine found)
            {
                return found;
            }

            if (engine.IsForMemory)
            {
                return null;
            }
        }

        return null;
    }

    /// <summary>Says what draws an engine from now on. It is called while a frame is presented, when <see cref="Surface"/> is <see langword="null"/>.</summary>
    /// <param name="surface">What draws it.</param>
    /// <exception cref="ArgumentNullException"><paramref name="surface"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">There is one already, or no frame is presented.</exception>
    public void Use(SceneSurface surface)
    {
        ArgumentNullException.ThrowIfNull(surface);
        if (Surface is not null || _request is not { } request)
        {
            throw new InvalidOperationException(_request is null ? "An engine is taken only while a frame is presented." : "The view has an engine already.");
        }

        (Surface, NeedsFrame) = (surface, true);
        surface.Engine.Begin(this);
        request.GiveState(surface.Engine);
    }

    /// <summary>Shows a new image of the engine.</summary>
    /// <param name="image">The image. When it is the same object as before, its pixels have to tell themselves that they have changed.</param>
    /// <exception cref="ArgumentNullException"><paramref name="image"/> is <see langword="null"/>.</exception>
    public void Show(ImageSource image)
    {
        ArgumentNullException.ThrowIfNull(image);
        _slot?.SetContent(image);
        if (!_isPostponed)
        {
            (NeedsFrame, _shownTime) = (false, Time);
        }

        _isPostponed = false;
        Tell(SceneStatus.Shown, null);
    }

    /// <summary>
    /// Says that the engine has begun an image, and that <see cref="Show"/> comes with a later frame. Until then the last image stays. <see cref="NeedsFrame"/> is off after it, and on again as soon as the
    /// image that was begun is not the right one any more.
    /// </summary>
    public void Postpone() => (_isPostponed, NeedsFrame, _shownTime) = (true, false, Time);

    /// <summary>Lets the window draw a frame, because an image has come that was <see cref="Postpone">postponed</see>. Any thread can call it.</summary>
    public void Present() => _board?.Windows.Post(_present);

    /// <summary>Says that the code of an engine has thrown. The view says it in its place, and the engine is released.</summary>
    /// <param name="exception">What it has thrown.</param>
    /// <exception cref="ArgumentNullException"><paramref name="exception"/> is <see langword="null"/>.</exception>
    public void Fail(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        if (_hasFailed)
        {
            return;
        }

        (_hasFailed, _isRetiring, NeedsFrame) = (true, true, false);
        Empty();
        Tell(SceneStatus.Failed, exception);
    }

    /// <summary>Gives the view to the windows of an application. The UI thread calls it before the first picture with the view.</summary>
    internal void Connect(SceneBoard board, SceneView view, SceneEngine[] engines, int visit)
    {
        lock (_lock)
        {
            (_board, _view, _engines, _connectedVisit) = (board, view, engines, visit);
        }
    }

    /// <summary>Says on the window thread that the view has left. What comes later with a greater number counts.</summary>
    internal void Close(int visit) => _closedVisit = Math.Max(_closedVisit, visit);

    /// <summary>Gets whether a view that runs needs the next frame. The UI thread asks too, for a picture.</summary>
    internal bool CanRun(SceneRequest request) => request.Visit >= _visit && request.Visit > _closedVisit && !_hasFailed && !_isNotSupported;

    /// <summary>Lets the engine draw again with the next frame. Any thread can call it.</summary>
    internal void Redraw() => _board?.Windows.Post(_redraw);

    /// <summary>Runs something on the UI thread, when the application has not ended.</summary>
    internal void PostToUI(Action<Application> action) => _board?.Windows.UI.PostWithApplication(action);

    /// <summary>Lets the window thread look after what has waited for another one.</summary>
    internal void Wake() => _board?.Wake();

    /// <summary>Gets the image that a tool can read at once, or <see langword="null"/>. Any thread can ask.</summary>
    /// <param name="version">The state that it has to show, or a later one.</param>
    internal ImageSource? GetSnapshot(long version) => Volatile.Read(ref _readableVersion) >= version ? _readable?.Snapshot() : null;

    /// <summary>Gets a slot into which the image comes that belongs to a picture, for a tool on the UI thread.</summary>
    /// <param name="request">What the picture says.</param>
    /// <param name="size">The place, in pixels.</param>
    /// <param name="isDone">Completed when the slot has the image, or when there is none.</param>
    /// <returns>The slot, or <see langword="null"/> while the view is in no window.</returns>
    internal ImageSlot? Read(SceneRequest request, Size32 size, out Task isDone)
    {
        var board = _board;
        if (board is null)
        {
            isDone = Task.CompletedTask;
            return null;
        }

        var reading = new Reading(request.Visit, request.Version, new ImageSlot(size), new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously), Environment.TickCount64 + LongestReading);
        isDone = reading.IsDone.Task;
        board.Windows.Post(() =>
        {
            board.Add(this);
            (_readings ??= []).Add(reading);
        });
        return reading.Slot;
    }

    /// <summary>Finds what a frame needs of the engine.</summary>
    /// <param name="request">What the picture says.</param>
    /// <param name="size">The place, in pixels.</param>
    /// <param name="scale">The pixels in a unit.</param>
    /// <param name="time">The time of the frame.</param>
    /// <returns>What is drawn at the place, or <see langword="null"/>.</returns>
    internal ImageSource? Update(SceneRequest request, Size32 size, double scale, TimeSpan time)
    {
        var board = _board!;
        SeenFrame = board.FrameNumber;
        if (request.Visit < _visit || request.Visit <= _closedVisit || board.IsNested)
        {
            // A picture of it fades out, and shows what there is. Or the system wants a frame of one window while another one is drawn.
            return _slot;
        }

        View = board.View;
        if (_isRetiring)
        {
            _isAwaited = true;
            return null;
        }

        if (request.Visit != _visit)
        {
            (_visit, _hasFailed, _isNotSupported, _status, _wasRunning) = (request.Visit, false, false, SceneStatus.Waiting, false);
            board.Add(this);
        }

        if (request.Attempt != _attempt)
        {
            (_attempt, _hasFailed, _status) = (request.Attempt, false, SceneStatus.Waiting);
        }

        if (_hasFailed || _isNotSupported)
        {
            return null;
        }

        if (_slot?.Size != size)
        {
            // Another picture can still have the old one, whose texture goes soon. The last image fills the new place until the next one is there.
            var (last, slot) = (_slot?.GetContent(out _), new ImageSlot(size));
            slot.SetContent(last);
            Empty();
            (_slot, NeedsFrame) = (slot, true);
        }

        var resolution = request.ResolutionScale;
        var wanted = resolution == 1 ? size : new Size32(Math.Max(1, (int)Math.Round(size.Width * resolution)), Math.Max(1, (int)Math.Round(size.Height * resolution)));
        NeedsFrame |= wanted != Size || scale * resolution != Scale;
        (Size, Scale) = (wanted, scale * resolution);
        if (request.Version != _version)
        {
            (_version, NeedsFrame) = (request.Version, true);
            if (Surface is { } surface)
            {
                request.GiveState(surface.Engine);
            }
        }

        // Nobody has seen it meanwhile when the last frame did not have it.
        if (request.IsRunning && _wasRunning && IsInFrame && time > _lastTime)
        {
            var step = time - _lastTime;
            Time += step < s_longestStep ? step : s_longestStep;
            NeedsFrame = true;
        }

        (_wasRunning, _lastTime, _request) = (request.IsRunning, time, request);
        board.AddToFrame(this);
        if (Surface is null && _engines[0].IsForMemory)
        {
            Use(_engines[0].CreateSurface(this));
        }

        return DrawInMemory() ? _slot : null;
    }

    /// <summary>The presenter has the frame. Who has not taken the view cannot draw it.</summary>
    /// <returns>Whether the window has to be drawn again.</returns>
    internal bool EndFrame(PresentResult result)
    {
        var isLeft = Surface is null && !_hasFailed && result is PresentResult.Shown;
        try
        {
            if (!isLeft)
            {
                return false;
            }

            if (Array.Find(_engines, static engine => engine.IsForMemory) is { } engine)
            {
                Use(engine.CreateSurface(this));
                return true;
            }

            _isNotSupported = true;
            Tell(SceneStatus.NotSupported, null);
            return false;
        }
        finally
        {
            _request = null;
        }
    }

    /// <summary>Does what can be done now of what has waited.</summary>
    /// <returns>Whether something still waits for the GPU.</returns>
    internal bool Tend()
    {
        var isRead = _readings is { Count: > 0 } && TendReadings();
        return TendSurface() || isRead;
    }

    /// <summary>Tells each tool that waits for an image that there is none.</summary>
    internal void EndReadings()
    {
        if (_readings is { } readings)
        {
            readings.ForEach(static reading => reading.IsDone.TrySetResult());
            readings.Clear();
        }
    }

    // Returns whether a tool still waits for the frame with its picture.
    private bool TendReadings()
    {
        for (var i = _readings!.Count - 1; i >= 0; i--)
        {
            var reading = _readings[i];
            var isGone = _isRetiring || _hasFailed || _isNotSupported || reading.Visit <= _closedVisit;
            if (!isGone && (NeedsFrame || _isPostponed || reading.Visit != _visit || reading.Version > _version) && Environment.TickCount64 < reading.End)
            {
                continue;
            }

            try
            {
                reading.Slot.SetContent(isGone ? null : _readable?.Snapshot() ?? Surface?.Capture());
            }
            catch (Exception) when (Surface is not null)
            {
                // The next frame finds out what is wrong with the device. The picture has no image then.
            }

            reading.IsDone.TrySetResult();
            _readings.RemoveAt(i);
        }

        return _readings.Count > 0;
    }

    private bool TendSurface()
    {
        if (IsClosed && !_isRetiring && (!IsInFrame || View is not { CanShowFrames: true }))
        {
            _isRetiring = true;
        }

        if (!_isRetiring)
        {
            // What has waited can have failed. Then the engine is released without another frame.
            return Surface?.RunCompleted() == true || _isRetiring;
        }

        if (Surface?.TryRelease() == false)
        {
            return true;
        }

        var view = View;
        _isRetiring = false;
        if (IsClosed)
        {
            Empty();
            (_slot, View, IsInFrame) = (null, null, false);
            if (_readings is not { Count: > 0 })
            {
                // Otherwise a tool waits for a view that no frame has had yet.
                _board!.Remove(this);
            }

            lock (_lock)
            {
                if (_connectedVisit <= _closedVisit)
                {
                    (_view, _engines) = (null, []);
                }
            }
        }

        if (_isAwaited)
        {
            _isAwaited = false;
            view?.DrawEngine();
        }

        return false;
    }

    /// <summary>The surface is released. When the view is still there, the next frame needs another one.</summary>
    internal void OnReleased()
    {
        Empty();
        (Surface, NeedsFrame, _isPostponed) = (null, true, false);
    }

    /// <summary>Sets what a tool reads.</summary>
    internal void SetReadable(WritableBitmap image)
    {
        _readable = image;
        Volatile.Write(ref _readableVersion, _version);
    }

    /// <summary>Lets an engine draw that draws into memory.</summary>
    /// <returns>Whether nothing went wrong.</returns>
    private bool DrawInMemory()
    {
        if (!NeedsFrame || Surface is not BitmapSceneSurface surface)
        {
            return true;
        }

        try
        {
            Show(surface.Draw());
            return true;
        }
        catch (Exception exception)
        {
            Fail(exception);
            return false;
        }
    }

    // No picture draws a texture that is gone.
    private void Empty()
    {
        _slot?.SetContent(null);
        _readable = null;
    }

    private void Tell(SceneStatus status, Exception? error)
    {
        if (_status != status)
        {
            _status = status;
            Send(_view, _visit, status, error);
        }
    }

    // A frame that changes nothing makes no object for the function.
    private void Send(SceneView? view, int visit, SceneStatus status, Exception? error) => PostToUI(_ => view?.OnStatus(visit, status, error));

    /// <summary>A tool that waits for the image of a picture.</summary>
    private sealed record Reading(int Visit, long Version, ImageSlot Slot, TaskCompletionSource IsDone, long End);
}
