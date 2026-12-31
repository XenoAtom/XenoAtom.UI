// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Testing;

/// <summary>Something that the user drags from another application into a window of a <see cref="TestApplication"/>. The application is quiet again after each call.</summary>
/// <remarks>
/// <code>
/// app.System.Drag.MoveTo(app.Find(Role.List, "Files"));
/// app.System.Drag.Drop("/tmp/a.txt", "/tmp/b.txt");
/// </code>
/// </remarks>
public sealed class TestDrag
{
    private readonly TestApplication _app;
    private readonly TestPlatform _platform;
    private NodeRef _window;
    private PointF64 _position;

    internal TestDrag(TestApplication app, TestPlatform platform) => (_app, _platform) = (app, platform);

    /// <summary>
    /// Gets or sets what the system tells while the pointer moves, or <see langword="null"/> when it tells it only at the drop. This is so with SDL, on each system.
    /// </summary>
    public DropContent? Known { get; set; }

    /// <summary>Gets or sets the keys that the user holds.</summary>
    public KeyModifiers Modifiers { get; set; }

    /// <summary>Moves the pointer to the center of a visual, with what it drags.</summary>
    /// <param name="target">The visual.</param>
    /// <exception cref="ArgumentNullException"><paramref name="target"/> is <see langword="null"/>.</exception>
    /// <exception cref="TestFailedException">Nobody can point at it, or nothing in its window takes a drop.</exception>
    public void MoveTo(TestNode target)
    {
        ArgumentNullException.ThrowIfNull(target);
        _app.Turn();
        var (window, center) = target.GetVisiblePlace();
        MoveTo(window, center);
    }

    /// <summary>Moves the pointer to a place in a window, with what it drags.</summary>
    /// <param name="window">The window.</param>
    /// <param name="position">The place, in units of the window.</param>
    /// <exception cref="ArgumentNullException"><paramref name="window"/> is <see langword="null"/>.</exception>
    /// <exception cref="TestFailedException">There is no such window, or nothing in it takes a drop.</exception>
    public void MoveTo(TestWindow window, PointF64 position)
    {
        ArgumentNullException.ThrowIfNull(window);
        _app.Turn();
        MoveTo(window.GetTarget(), position);
    }

    /// <summary>Drops files where the pointer is. Nothing has to be there on the disk.</summary>
    /// <param name="paths">The paths.</param>
    /// <exception cref="InvalidOperationException">The pointer is over no window.</exception>
    public void Drop(params ReadOnlySpan<string> paths) => Drop(new DropContent { Files = new FileList(paths.ToArray()) });

    /// <summary>Drops something where the pointer is.</summary>
    /// <param name="content">What it is.</param>
    /// <exception cref="ArgumentNullException"><paramref name="content"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The pointer is over no window.</exception>
    public void Drop(DropContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        Send(TakeWindow(), InputEventKind.Dropped, content);
    }

    /// <summary>
    /// Gets what the user drags from the application to another one, after the pointer has left all windows of the application with something that other applications know, or
    /// <see langword="null"/>. <see cref="EndOut"/> says what the other application does with it.
    /// </summary>
    public DropContent? Out => _platform.PeekDraggedOut()?.Content;

    /// <summary>Ends a drag to another application.</summary>
    /// <param name="effect">What the other application has done, or <see cref="DropEffect.None"/> when the user has canceled.</param>
    /// <exception cref="InvalidOperationException">Nothing is dragged to another application.</exception>
    public void EndOut(DropEffect effect)
    {
        _app.Turn();
        var dragged = _platform.TakeDraggedOut() ?? throw new InvalidOperationException("Nothing is dragged to another application. The pointer leaves all windows of the application first.");
        _app.Record($"Another application ends the drag with {effect}");
        _platform.Do(() => dragged.Window.Sink.DragOutEnded(effect));
        _app.Turn();
    }

    /// <summary>Moves the pointer out of the window, or cancels the drag.</summary>
    /// <exception cref="InvalidOperationException">The pointer is over no window.</exception>
    public void Leave() => Send(TakeWindow(), InputEventKind.DragLeft, null);

    private void MoveTo(NodeRef window, PointF64 position)
    {
        if (!_app.FindPlatformWindow(window).TakesDrops)
        {
            throw new TestFailedException("Nothing in this window takes what is dropped from another application, so the system does not offer the window.");
        }

        if (!_window.IsNone && _window != window)
        {
            Leave();
        }

        var kind = _window.IsNone ? InputEventKind.DragEntered : InputEventKind.DragMoved;
        (_window, _position) = (window, position);
        Send(window, kind, Known);
    }

    private NodeRef TakeWindow()
    {
        var window = _window.IsNone ? throw new InvalidOperationException("Nothing is dragged over a window. MoveTo comes first.") : _window;
        _window = default;
        return window;
    }

    private void Send(NodeRef window, InputEventKind kind, DropContent? content)
    {
        _app.Record($"{kind} from another application at {_position}");
        var target = _app.FindPlatformWindow(window);
        var input = new InputEvent { Kind = kind, Position = _position, Modifiers = Modifiers, Time = _app.Now };
        _platform.Do(() => target.Sink.Drag(input, content));
        _app.Turn();
    }
}
