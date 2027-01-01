// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Scenes;

namespace XenoAtom.UI.Hosting;

/// <summary>All views of engines in the windows of an application. Only the window thread uses it.</summary>
internal sealed class SceneBoard(WindowLoop windows) : SceneHost
{
    // How soon it looks again whether the GPU has finished something. Nothing else tells it.
    private static readonly TimeSpan s_patience = TimeSpan.FromMilliseconds(2);

    private readonly List<SceneDrawing> _all = [];
    private readonly Action _nothing = static () => { };
    private SceneDrawing[] _frame = new SceneDrawing[4];
    private int _frameCount;
    private int _depth;
    private Timer? _timer;
    private volatile bool _isClosed;

    public WindowLoop Windows => windows;

    /// <summary>Gets the window that is drawn.</summary>
    public WindowView? View { get; private set; }

    /// <summary>Gets the number of the frame that is drawn.</summary>
    public long FrameNumber { get; private set; }

    /// <summary>Gets whether the system has asked for the frame of a window while another one is drawn.</summary>
    public bool IsNested => _depth > 1;

    /// <inheritdoc/>
    public override ReadOnlySpan<SceneDrawing> Frame => IsNested ? default : _frame.AsSpan(0, _frameCount);

    /// <summary>Notes a view that has come into a window.</summary>
    public void Add(SceneDrawing drawing)
    {
        if (!_all.Contains(drawing))
        {
            _all.Add(drawing);
        }
    }

    public void Remove(SceneDrawing drawing) => _all.Remove(drawing);

    /// <summary>Gives a view to the presenter.</summary>
    public void AddToFrame(SceneDrawing drawing)
    {
        if (_frameCount == _frame.Length)
        {
            Array.Resize(ref _frame, 2 * _frameCount);
        }

        _frame[_frameCount++] = drawing;
    }

    /// <summary>Lets the window thread look after the views. Any thread can call it.</summary>
    public void Wake()
    {
        if (!_isClosed)
        {
            windows.Post(_nothing);
        }
    }

    /// <inheritdoc/>
    public override ImageSource? GetImage(SceneRequest request, Size32 size, double scale, TimeSpan time) => request.Drawing.Update(request, size, scale, time);

    /// <inheritdoc/>
    public override void BeginFrame(WindowView view, TimeSpan time)
    {
        if (++_depth == 1)
        {
            (View, _frameCount) = (view, 0);
            FrameNumber++;
        }
    }

    /// <inheritdoc/>
    public override void EndFrame(WindowView view, PresentResult result)
    {
        if (--_depth > 0)
        {
            return;
        }

        foreach (var drawing in _frame.AsSpan(0, _frameCount))
        {
            if (drawing.EndFrame(result))
            {
                view.DrawEngine();
            }
        }

        if (result is PresentResult.Shown or PresentResult.Hidden)
        {
            foreach (var drawing in _all)
            {
                if (ReferenceEquals(drawing.View, view))
                {
                    drawing.IsInFrame = result == PresentResult.Shown && drawing.SeenFrame == FrameNumber;
                }
            }
        }

        Array.Clear(_frame, 0, _frameCount);
        (_frameCount, View) = (0, null);
    }

    /// <inheritdoc/>
    public override void OnClosed(WindowView view)
    {
        foreach (var drawing in _all)
        {
            if (ReferenceEquals(drawing.View, view))
            {
                (drawing.View, drawing.IsInFrame) = (null, false);
            }
        }
    }

    /// <inheritdoc/>
    public override void Turn()
    {
        if (_depth > 0 || _isClosed)
        {
            return;
        }

        var waits = false;
        for (var i = _all.Count - 1; i >= 0; i--)
        {
            waits |= _all[i].Tend();
        }

        if (waits)
        {
            _timer ??= new Timer(static board => ((SceneBoard)board!).Wake(), this, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            _timer.Change(s_patience, Timeout.InfiniteTimeSpan);
        }
    }

    /// <inheritdoc/>
    public override void CloseAll()
    {
        _isClosed = true;
        _timer?.Dispose();
        foreach (var drawing in _all)
        {
            drawing.EndReadings();
            drawing.Surface?.Release();
        }

        _all.Clear();
    }
}
