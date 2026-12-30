// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.DragDrop;

/// <summary>What the windows know of the drag of an application. Only one in which something can be dragged has one.</summary>
internal abstract class DragController
{
    /// <summary>Begins a drag, when the visual that was pressed, or one around it, is a source.</summary>
    /// <param name="window">The window of the press.</param>
    /// <param name="pressed">The visual that was pressed.</param>
    /// <param name="input">The event because of which it begins.</param>
    /// <returns>Whether it has begun. Then the press does nothing else.</returns>
    public abstract bool TryStart(Window window, Visual pressed, in InputEvent input);

    /// <summary>Takes an event of the pointer or a key while the user drags something of the application.</summary>
    /// <returns>Whether nobody else gets it.</returns>
    public abstract bool Handle(Window window, in InputEvent input);

    /// <summary>Handles what the system says about something from another application.</summary>
    /// <param name="window">The window over which it is.</param>
    /// <param name="input">The event, with a place in the window.</param>
    /// <param name="content">What it is, or <see langword="null"/> when the system does not tell it.</param>
    public abstract void HandleOutside(Window window, in InputEvent input, DropContent? content);

    /// <summary>The drag of the application that began in the window goes on as a drag of the system. Its events do not come any more.</summary>
    /// <param name="window">The window of the press.</param>
    public abstract void DraggedOut(Window window);

    /// <summary>The drag of the system has ended.</summary>
    /// <param name="window">The window of the press.</param>
    /// <param name="effect">What the other application has done.</param>
    public abstract void DragOutEnded(Window window, DropEffect effect);

    /// <summary>The pointer or the window goes away. The drag ends without a drop.</summary>
    /// <param name="window">The window.</param>
    /// <param name="isClosing">Whether it closes, so that nothing can be over it.</param>
    public abstract void Cancel(Window window, bool isClosing);
}
