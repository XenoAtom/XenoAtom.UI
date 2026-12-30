// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Hosting;

/// <summary>A window of an <see cref="IWindowPlatform"/>. It is used on the window thread only.</summary>
public interface IPlatformWindow : IDisposable
{
    /// <summary>
    /// Gets how large the window is, or <see langword="null"/> while no screen shows it. Then <see cref="IWindowSink.Resized"/> tells the first size, and
    /// until then nothing is laid out.
    /// </summary>
    WindowMetrics? Metrics { get; }

    /// <summary>Gets what tells how much work the frames are, or <see langword="null"/> when the platform does not know it. It is the same object each time.</summary>
    IFrameMeter? Meter => null;

    /// <summary>Changes what the application asks for. The kind, the key, the owner and the state stay as they are, and the size of a window
    /// too, except with <see cref="WindowRequest.SizeToContent"/>. <see cref="SetSize"/> changes it.</summary>
    /// <param name="request">All that it asks for now. The platform finds out what differs.</param>
    void Update(in WindowRequest request);

    /// <summary>Changes how the window is shown. It is not a part of <see cref="Update"/>, because the user changes it too.</summary>
    /// <param name="state"><see cref="WindowState.Hidden"/> to minimize it, <see cref="WindowState.Maximized"/>, <see cref="WindowState.FullScreen"/> or none of them.</param>
    void SetState(WindowState state);

    /// <summary>
    /// Asks for another size, as when the user drags an edge. <see cref="IWindowSink.Resized"/> tells the size that the window gets. The system can refuse it,
    /// and a popup, a window with <see cref="WindowRequest.SizeToContent"/> and one that is maximized or fills the screen stay as they are. A window system
    /// in which nobody chooses the size does nothing.
    /// </summary>
    /// <param name="size">The size in units, within the limits of the request.</param>
    void SetSize(SizeF64 size)
    {
    }

    /// <summary>Brings the window to the front and gives it the keyboard, where the system allows it.</summary>
    void Activate();

    /// <summary>
    /// Gets whether a frame that is presented now is the next one that the display shows. While another one still waits for the display, a new one would only wait behind
    /// it and get old. Then the framework asks for a frame with <see cref="RequestFrame"/>, and <see cref="IWindowSink.FrameDue"/> has to come when this is
    /// <see langword="true"/> again. Meanwhile it keeps the moves of the pointer, so that the next frame has the newest one.
    /// </summary>
    /// <remarks>After a rest it is always <see langword="true"/>, so that a click is drawn at once. A platform that shows each frame at once, or replaces one that waits, needs nothing here.</remarks>
    bool CanPresent => true;

    /// <summary>Shows a frame.</summary>
    /// <param name="frame">The frame. It is valid during the call. The platform finds out what differs from the last one.</param>
    /// <returns>What has become of it.</returns>
    PresentResult Present(in WindowFrame frame);

    /// <summary>
    /// Asks for one <see cref="IWindowSink.FrameDue"/>, when it is time to draw the next frame. A second call before it changes nothing. The request ends
    /// when the window is hidden.
    /// </summary>
    void RequestFrame();

    /// <summary>
    /// Finds the window of the application that is on top at a place, while the user drags something out of this one. When a window of another application covers the place, there is none, or a
    /// drop would go through it. By default there is only this window.
    /// </summary>
    /// <param name="position">The place in this window, in units. It can be outside of it.</param>
    /// <param name="place">The same place in the window that was found, in its units.</param>
    /// <returns>The window, which can be a popup, or <see langword="null"/>.</returns>
    IPlatformWindow? FindWindow(PointF64 position, out PointF64 place)
    {
        place = position;
        return Metrics is { Size: var size } && RectF64.FromSize(0, 0, size.Width, size.Height).Contains(position) ? this : null;
    }

    /// <summary>
    /// Begins a drag of the system, while the user drags something of the application and the pointer has left all its windows. It comes with <see cref="PlatformFeatures.DragOut"/>, on the
    /// window thread, during the event of the pointer that has left. The end comes with <see cref="IWindowSink.DragOutEnded"/>, after the call has returned, also when the drag of the system
    /// runs inside of it, and after what the system has dropped meanwhile on a window of the application. By default there is none.
    /// </summary>
    /// <param name="content">What other applications can take: files with a path, a text, and what the source allows.</param>
    /// <returns>Whether it has begun. Otherwise the drag stays in the application.</returns>
    bool DragOut(DropContent content) => false;

    /// <summary>Changes the picture of the pointer over the window.</summary>
    /// <param name="cursor">The picture.</param>
    void SetCursor(CursorShape cursor);

    /// <summary>Starts or changes the input of text, or ends it.</summary>
    /// <param name="request">Where the text goes, or <see langword="null"/> when nothing takes text.</param>
    void SetTextInput(in TextInputRequest? request);

    /// <summary>
    /// Shows menus in the menu bar of the system while the user works with this window, in the place of those from before. It is called only with
    /// <see cref="PlatformFeatures.SystemMenu"/>. When the user has chosen an item, the platform calls <see cref="IWindowSink.MenuChosen"/>.
    /// </summary>
    /// <param name="menus">The menus with their <see cref="SystemMenuItem.Items"/>, or nothing when the window has none any more.</param>
    void SetMenu(ImmutableArray<SystemMenuItem> menus)
    {
    }

    /// <summary>
    /// Tells whether the application takes its messages. The window thread answers the system also while the application hangs, so the system does not
    /// see it.
    /// </summary>
    /// <param name="isResponding">Whether it does.</param>
    void SetResponding(bool isResponding)
    {
    }

    /// <summary>Shows how far the work of the window is, at its button in the task bar. By default it does nothing: the user sees it in the window too.</summary>
    /// <param name="progress">How far it is.</param>
    void SetProgress(WindowProgress progress)
    {
    }
}
