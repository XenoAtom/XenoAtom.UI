// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Inspection;

/// <summary>
/// Hears what an application does for its frames. Only <see cref="FrameLog"/> creates one, so an application that never asks for the log does not
/// contain it: the rest of the framework knows this class alone.
/// </summary>
internal abstract class FrameRecorder
{
    /// <summary>Called on the UI thread when a window opens.</summary>
    public abstract WindowFrameRecorder Open(Window window);

    /// <summary>Called on the UI thread when a window has got the place of another one, with its other side and what was written down about it.</summary>
    public abstract void Replace(Window old, Window window);

    /// <summary>Called on the UI thread after a turn in which something ran.</summary>
    public abstract void EndTurn(WakeReasons reasons);
}

/// <summary>Hears what happens for the frames of one window.</summary>
internal abstract class WindowFrameRecorder(WindowView view)
{
    /// <summary>Gets the other side of the window. When the window is opened again it has another one.</summary>
    public WindowView View => view;

    /// <summary>Gets or sets what is called once with the next frame of the app that is shown. The window thread calls it.</summary>
    public abstract Action? FrameCame { set; }

    /// <summary>Called on the UI thread before a window handles an event.</summary>
    /// <param name="kind">What the user has done, or <see langword="null"/> for a text.</param>
    /// <param name="time">When, on the clock of the application, or zero when nobody knows it.</param>
    /// <param name="newest">When the newest move came that is in the event. Without other moves in it this is the same time.</param>
    public abstract void BeginInput(InputEventKind? kind, TimeSpan time, TimeSpan newest);

    /// <summary>Called on the UI thread after it, unless a handler has failed.</summary>
    public abstract void EndInput();

    /// <summary>Called on the UI thread before the runs of a window.</summary>
    public abstract void BeginUpdate();

    /// <summary>Called on the UI thread after them, when none has failed.</summary>
    public abstract void EndUpdate();

    /// <summary>Called on the UI thread when a visual is measured.</summary>
    /// <param name="isAsked">Whether the visual around it asks. Otherwise something has changed that the visual has read.</param>
    public abstract void Measured(bool isAsked);

    /// <summary>Called on the UI thread when a visual gives those in it their places, or would if there were some.</summary>
    public abstract void Arranged(Visual visual);

    /// <summary>Called on the UI thread when a group is about to be recorded.</summary>
    public abstract void Recorded();

    /// <summary>Called on the UI thread when it was recorded.</summary>
    /// <param name="root">The root of the group.</param>
    /// <param name="visuals">The number of its visuals.</param>
    public abstract void EndGroup(Visual root, int visuals);

    /// <summary>Called on the UI thread when a group comes into a scene, recorded now or before.</summary>
    public abstract void Added();

    /// <summary>Called on the UI thread when all of a scene is there, before the window thread gets it.</summary>
    public abstract void Finished(long scene);

    /// <summary>Called on the window thread for a view that has no recorder of this log yet: the <see cref="View"/>, or the one of a popup with a window of its own.</summary>
    public abstract ViewFrameRecorder OpenView(WindowView view);
}

/// <summary>Hears what happens for the frames of a window of the system. This is on the window thread.</summary>
internal abstract class ViewFrameRecorder(WindowFrameRecorder owner)
{
    /// <summary>Gets the recorder of the window of the application. When the log begins again it is another one.</summary>
    public WindowFrameRecorder Owner => owner;

    /// <summary>Called before a scene is drawn.</summary>
    /// <param name="window">The window that will show it.</param>
    /// <param name="scene">The number of the scene.</param>
    /// <param name="overlay">What has another picture than in the last frame.</param>
    /// <param name="interval">The time between two frames of the display, or zero when nobody has told it.</param>
    public abstract void BeginFrame(IPlatformWindow window, long scene, OverlayPart overlay, TimeSpan interval);

    /// <summary>Called after this when the window thread has answered inputs itself, such as those that scroll.</summary>
    public abstract void AddInput(in FrameInput input);

    /// <summary>Called before the frame is given to the window system.</summary>
    /// <param name="frame">The number of the frame.</param>
    /// <param name="time">When it will be seen, as far as anybody knows.</param>
    /// <param name="leftOut">How many refreshes of the display between this frame and the one before needed none, because all that moved was slow.</param>
    /// <param name="isMoving">Whether something moves after it, so that the next frame should come directly.</param>
    /// <param name="missesRows">Whether a list is scrolled to where its rows are not made yet.</param>
    public abstract void BeginPresent(long frame, TimeSpan time, int leftOut, bool isMoving, bool missesRows);

    /// <summary>Called after this.</summary>
    /// <returns>Whether it wants a call of <see cref="FrameDue"/>, because the GPU still works.</returns>
    public abstract bool EndFrame(PresentResult result);

    /// <summary>Called when it is time for another frame, also when there is nothing to draw.</summary>
    /// <returns>Whether it wants the next call too.</returns>
    public abstract bool FrameDue();

    /// <summary>Called when nobody sees the window any more. Until the next frame nothing is missed.</summary>
    public abstract void Pause();

    /// <summary>Called when the display has shown a frame.</summary>
    public abstract void Shown(long frame, TimeSpan time);

    /// <summary>Gets what can have changed on the screen with the last frame of the app. Any thread can call this.</summary>
    /// <param name="size">The size of the window in this frame, in pixels.</param>
    /// <returns>The pixels, or <see langword="null"/> when nobody knows them.</returns>
    public abstract PixelArea? GetLastChanges(out Size32 size);

    /// <summary>Called when nobody listens any more, or before the window goes.</summary>
    public abstract void End();
}

/// <summary>The inputs that a frame answers.</summary>
/// <param name="Kind">What the first one was.</param>
/// <param name="First">When the first one came, on the clock of the application.</param>
/// <param name="Newest">When the newest one came.</param>
internal readonly record struct FrameInput(InputEventKind Kind, TimeSpan First, TimeSpan Newest);

/// <summary>What the overlay of a tool has to do with a frame.</summary>
internal enum OverlayPart
{
    /// <summary>It is the same as in the last frame, or there is none.</summary>
    None,

    /// <summary>It has another picture, and the app too.</summary>
    Some,

    /// <summary>Only the overlay has another picture. The frame does not count.</summary>
    All,
}
