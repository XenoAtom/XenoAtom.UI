// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Hosting;

/// <summary>
/// What a tool does in the windows of an application, on the window thread: it sees the input before the application, and draws above a finished frame. The application has no visual
/// of it, and a frame that comes only because of it is not one of the application.
/// </summary>
internal abstract class WindowTool
{
    /// <summary>Called for each input that does not come from a program, before the window gets it.</summary>
    /// <param name="view">The window, or the one of a popup.</param>
    /// <param name="input">The input, with a place in this window.</param>
    /// <returns>Whether the tool keeps it, and the window does not hear of it.</returns>
    public abstract bool Keeps(WindowView view, in InputEvent input);

    /// <summary>Called before a frame waits for the answer to the newest input. What the tool sends now is in this frame.</summary>
    /// <param name="view">The window, or the one of a popup.</param>
    /// <param name="time">When the frame will be seen.</param>
    public abstract void BeginFrame(WindowView view, TimeSpan time);

    /// <summary>Draws above everything in a window.</summary>
    /// <param name="view">The window, or the one of a popup.</param>
    /// <param name="frame">The frame.</param>
    /// <param name="time">When the frame will be seen.</param>
    /// <returns>Whether the next frame has something else, so the window has to ask for it.</returns>
    public abstract bool Draw(WindowView view, PictureRecorder frame, TimeSpan time);
}
