// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Inspection;

/// <summary>
/// Who writes down why something changes. The core only knows this class, so an application that never asks for a <see cref="ChangeLog"/> does not contain
/// one. The UI thread calls all methods.
/// </summary>
internal abstract class ChangeRecorder
{
    /// <summary>Called before a window handles an event.</summary>
    public abstract void BeginInput(Window window, in InputEvent input);

    /// <summary>Called before a window handles a text.</summary>
    public abstract void BeginText(Window window);

    /// <summary>Called before a tool does something with a visual.</summary>
    public abstract void BeginTool(string name, Visual visual);

    /// <summary>Called after each of them, also when a handler has failed.</summary>
    public abstract void EndInput();

    /// <summary>Called before the runs of a window.</summary>
    public abstract void BeginUpdate();

    /// <summary>Called when a visual has come into a window. It can go again before the next frame.</summary>
    public abstract void Attached(Visual visual);

    /// <summary>Called when a visual has been measured.</summary>
    /// <param name="run">The run.</param>
    /// <param name="visual">The visual.</param>
    /// <param name="old">The size before, or <see langword="null"/> for the first time.</param>
    /// <param name="now">The size now.</param>
    public abstract void Measured(Run run, Visual visual, SizeF64? old, SizeF64 now);

    /// <summary>Called when a visual has given their places to those in it.</summary>
    public abstract void Arranged(Visual visual);

    /// <summary>Called when a group has been recorded.</summary>
    /// <param name="run">The run.</param>
    /// <param name="visuals">The number of visuals in the group.</param>
    public abstract void Recorded(Run run, int visuals);

    /// <summary>Called when the window thread has got a scene.</summary>
    public abstract void Published(Window window, long scene);

    /// <summary>
    /// Gets how long ago the last input or action of a tool in a window began. When there was none in it, the last one in another window counts, because this can have
    /// changed something here. It is <see langword="null"/> when there was none at all.
    /// </summary>
    public abstract TimeSpan? GetTimeSinceCause(Window window);

    /// <summary>Gets how many keys and texts have gone to a secret until now. Any thread can ask.</summary>
    public abstract long SecretInputs { get; }

    /// <summary>
    /// Gets what the UI thread works on, such as <c>PointerReleased on Button #save [4]</c>, and for how long. Any thread can ask, also while the UI thread hangs.
    /// It is <see langword="null"/> for work that has no input, such as what follows an <see langword="await"/>.
    /// </summary>
    public abstract (string Text, TimeSpan Time)? GetActivity();
}
