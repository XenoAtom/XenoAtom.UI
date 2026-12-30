// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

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

    /// <summary>Shows a frame.</summary>
    /// <param name="frame">The frame. It is valid during the call. The platform finds out what differs from the last one.</param>
    /// <returns>What has become of it.</returns>
    PresentResult Present(in WindowFrame frame);

    /// <summary>
    /// Asks for one <see cref="IWindowSink.FrameDue"/>, when it is time to draw the next frame. A second call before it changes nothing. The request ends
    /// when the window is hidden.
    /// </summary>
    void RequestFrame();

    /// <summary>Changes the picture of the pointer over the window.</summary>
    /// <param name="cursor">The picture.</param>
    void SetCursor(CursorShape cursor);

    /// <summary>Starts or changes the input of text, or ends it.</summary>
    /// <param name="request">Where the text goes, or <see langword="null"/> when nothing takes text.</param>
    void SetTextInput(in TextInputRequest? request);

    /// <summary>
    /// Tells whether the application takes its messages. The window thread answers the system also while the application hangs, so the system does not
    /// see it.
    /// </summary>
    /// <param name="isResponding">Whether it does.</param>
    void SetResponding(bool isResponding)
    {
    }
}
