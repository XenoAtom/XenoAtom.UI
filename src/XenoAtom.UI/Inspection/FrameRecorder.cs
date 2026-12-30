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
    public abstract void BeginInput(InputEventKind? kind, TimeSpan time);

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

    /// <summary>Called on the window thread before it draws a scene.</summary>
    /// <param name="scene">The number of the scene.</param>
    /// <param name="isOfOverlay">Whether only the overlay has another picture than in the last frame. Then the frame does not count.</param>
    /// <param name="interval">The time between two frames of the display, or zero when nobody has told it.</param>
    public abstract void BeginFrame(long scene, bool isOfOverlay, TimeSpan interval);

    /// <summary>Called on the window thread before it gives the frame to the window system.</summary>
    /// <param name="frame">The number of the frame.</param>
    /// <param name="time">When it will be seen, as far as anybody knows.</param>
    /// <param name="isMoving">Whether something moves after it, so that the next frame should come directly.</param>
    public abstract void BeginPresent(long frame, TimeSpan time, bool isMoving);

    /// <summary>Called on the window thread after this.</summary>
    public abstract void EndFrame(bool isShown);

    /// <summary>Called on the window thread when nobody sees the window any more. Until the next frame nothing is missed.</summary>
    public abstract void Pause();

    /// <summary>Called on the window thread when the display has shown a frame.</summary>
    public abstract void Shown(long frame, TimeSpan time);
}
