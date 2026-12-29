// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>
/// A window system: it creates windows, waits for events and shows frames. The framework knows none, and an application names the one that it wants.
/// </summary>
/// <remarks>All members except <see cref="Wake"/> are called on one thread, the window thread. No code of the application runs there.</remarks>
public interface IWindowPlatform : IDisposable
{
    /// <summary>Creates a window. It can stay hidden until its first frame.</summary>
    /// <param name="request">What the application asks for.</param>
    /// <param name="sink">What the platform tells about the window. It is called in <see cref="Wait"/>, and never in this method.</param>
    /// <returns>The window.</returns>
    IPlatformWindow Create(in WindowRequest request, IWindowSink sink);

    /// <summary>
    /// Waits for an event, handles all that are there, and returns. It also returns after a <see cref="Wake"/>, and at once when that came before.
    /// </summary>
    /// <param name="mayBlock">Whether to wait. Otherwise only what is there already is handled.</param>
    void Wait(bool mayBlock);

    /// <summary>Ends a <see cref="Wait"/>, the next one when none runs. Any thread can call it.</summary>
    void Wake();
}
