// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Hosting;

/// <summary>Handles events of the pointer on the window thread, before the application gets them.</summary>
internal abstract class PointerFilter
{
    /// <summary>Handles an event of the pointer.</summary>
    /// <param name="input">The event.</param>
    /// <param name="now">The time.</param>
    /// <returns>Whether it is used up, so that the application does not get it.</returns>
    public abstract bool Handle(in InputEvent input, TimeSpan now);

    /// <summary>Lets go what the user holds, such as when the window is hidden.</summary>
    /// <returns><see langword="false"/>, because the application gets the event too.</returns>
    public abstract bool Cancel();
}
