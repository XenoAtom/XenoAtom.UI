// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Hosting;

/// <summary>What a platform tells about a window. The framework implements it, and the platform calls it on the window thread.</summary>
public interface IWindowSink
{
    /// <summary>Gets what is in the window for a bridge to screen readers, or <see langword="null"/> when nobody knows it, such as in a test of the platform.</summary>
    IWindowSemantics? Semantics => null;

    /// <summary>The window has its first size, another one or another scale.</summary>
    /// <param name="metrics">The new ones.</param>
    void Resized(in WindowMetrics metrics);

    /// <summary>The window has got or lost the keyboard, was hidden, or fills the display.</summary>
    /// <param name="state">All that is true now. A window that was just created has none, also when it waits for its first frame.</param>
    void StateChanged(WindowState state);

    /// <summary>It is time to draw. It answers one <see cref="IPlatformWindow.RequestFrame"/>.</summary>
    /// <param name="timing">When the frame that is drawn now will be seen.</param>
    void FrameDue(in FrameTiming timing);

    /// <summary>A frame was seen for the first time. It comes for one with <see cref="WindowFrame.WantsShown"/>, and can come for others.</summary>
    /// <param name="frameId">The number of the frame.</param>
    /// <param name="timing">When it was seen.</param>
    void FrameShown(long frameId, in FrameTiming timing);

    /// <summary>The user has done something with the pointer or a key.</summary>
    /// <param name="input">What it was. A key that writes something while the window takes no text has it in <see cref="InputEvent.MissedCharacter"/>, and no <see cref="TextInput"/> follows.</param>
    void Input(in InputEvent input);

    /// <summary>
    /// Gives an event of the pointer or a key to the window and returns whether something in it has used it, for a host that passes unused events on to itself,
    /// such as a plug-in view.
    /// </summary>
    /// <param name="input">What it was. A key that writes something while the window takes no text has it in <see cref="InputEvent.MissedCharacter"/>, and no <see cref="TextInput"/> follows.</param>
    /// <returns>
    /// <see langword="true"/> when something in the window has used or claimed the event; <see langword="false"/> when the host can safely use it without double-handling.
    /// </returns>
    /// <remarks>
    /// In single-thread mode (<see cref="ApplicationRunner"/>), an unhandled exception from application code propagates unless <see cref="Application.Failed"/> handles it (in which case
    /// the event is conservatively reported as handled). The default implementation falls back to <see cref="Input"/> and returns <see langword="false"/> for test doubles that do not implement it.
    /// </remarks>
    bool HandleInput(in InputEvent input)
    {
        Input(input);
        return false;
    }

    /// <summary>
    /// The user drags something from another application over the window. It comes with <see cref="PlatformFeatures.DragAndDrop"/>, for a window with <see cref="WindowRequest.TakesDrops"/>.
    /// </summary>
    /// <param name="input">
    /// What happens, and where: <see cref="InputEventKind.DragEntered"/>, then <see cref="InputEventKind.DragMoved"/> for each move, and at the end <see cref="InputEventKind.DragLeft"/> or
    /// <see cref="InputEventKind.Dropped"/>.
    /// </param>
    /// <param name="content">What it is, or <see langword="null"/> while the system does not tell. With <see cref="InputEventKind.Dropped"/> it is always there.</param>
    void Drag(in InputEvent input, DropContent? content)
    {
    }

    /// <summary>A drag of the system that <see cref="IPlatformWindow.DragOut"/> has begun has ended.</summary>
    /// <param name="effect">What the other application has done, or <see cref="DropEffect.None"/> when the user has canceled or nobody has taken it.</param>
    void DragOutEnded(DropEffect effect)
    {
    }

    /// <summary>
    /// The user has written a text. The platform must copy it out of memory that the system uses again. It comes to the window that got
    /// <see cref="IPlatformWindow.SetTextInput"/>. A popup never does, because its owner keeps the keyboard.
    /// </summary>
    /// <param name="input">The text.</param>
    void TextInput(in TextInputEvent input);

    /// <summary>The user has chosen an item in a menu of the system.</summary>
    /// <param name="item">The item, as <see cref="IPlatformWindow.SetMenu"/> has got it.</param>
    void MenuChosen(SystemMenuItem item)
    {
    }

    /// <summary>Somebody wants to close the window. The application decides.</summary>
    /// <param name="reason">Who wants it.</param>
    void CloseRequested(CloseReason reason);

    /// <summary>
    /// The system has refused the window after <see cref="IWindowPlatform.Create"/> has returned. It is as when that method throws: what a popup shows goes into the window of its owner, and
    /// another window closes, with this error for the application. The platform gets <see cref="IDisposable.Dispose"/> soon after.
    /// </summary>
    /// <param name="exception">Why there is no window.</param>
    /// <exception cref="ArgumentNullException"><paramref name="exception"/> is <see langword="null"/>.</exception>
    void Failed(Exception exception)
    {
    }

    /// <summary>The window has lost its pixels. The last frame has to be presented again.</summary>
    void Exposed();

    /// <summary>
    /// The window needs a frame before this method returns: the system does not come back from an event while the user drags an edge of the window.
    /// Call it after <see cref="Resized"/>.
    /// </summary>
    void DrawNow();
}
