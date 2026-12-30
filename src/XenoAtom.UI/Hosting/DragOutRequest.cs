// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>
/// What goes on as a drag of the system when the pointer leaves all windows of the application. Only the drag of the application creates one, so NativeAOT leaves the drag of the system out of an
/// application that drags nothing.
/// </summary>
internal abstract class DragOutRequest
{
    /// <summary>Begins the drag of the system, on the window thread.</summary>
    /// <param name="window">The window of the press.</param>
    /// <returns>Whether it has begun.</returns>
    public abstract bool TryStart(IPlatformWindow window);
}

/// <summary>The files and the text of what is dragged.</summary>
internal sealed class ContentDragOut(DropContent content) : DragOutRequest
{
    public override bool TryStart(IPlatformWindow window) => window.DragOut(content);
}
