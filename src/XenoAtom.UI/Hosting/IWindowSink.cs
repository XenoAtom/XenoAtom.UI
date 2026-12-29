// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Hosting;

/// <summary>What a platform tells about a window. The framework implements it, and the platform calls it on the window thread.</summary>
public interface IWindowSink
{
    /// <summary>The window has another size or another scale.</summary>
    /// <param name="metrics">The new ones.</param>
    void Resized(in WindowMetrics metrics);

    /// <summary>The user has done something.</summary>
    /// <param name="input">What it was.</param>
    void Input(in InputEvent input);

    /// <summary>The user wants to close the window.</summary>
    void CloseRequested();

    /// <summary>The window has lost its pixels, or can be seen again. The last frame has to be presented again.</summary>
    void Exposed();

    /// <summary>
    /// The window needs a frame before this method returns: the system does not come back from an event while the user drags an edge of the window.
    /// Call it after <see cref="Resized"/>.
    /// </summary>
    void DrawNow();
}
