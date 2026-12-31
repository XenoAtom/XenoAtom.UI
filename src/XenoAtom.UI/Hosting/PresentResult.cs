// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>What has become of a frame that a platform should show. The framework decides by it whether and when it presents the frame again.</summary>
public enum PresentResult
{
    /// <summary>
    /// The window has it. When it looks the same as the last one, nothing was done, except for a frame with <see cref="WindowFrame.WantsShown"/>.
    /// Whether a person has seen it, only <see cref="IWindowSink.FrameShown"/> tells.
    /// </summary>
    Shown,

    /// <summary>The window has changed meanwhile. The same frame is presented once more at once, and after a second time at the next <see cref="IWindowSink.FrameDue"/>.</summary>
    Again,

    /// <summary>All images of the window wait for the display. The frame is presented again at the next <see cref="IWindowSink.FrameDue"/>.</summary>
    Later,

    /// <summary>
    /// Nobody can see the window. The platform calls <see cref="IWindowSink.StateChanged"/> or <see cref="IWindowSink.Exposed"/> when somebody can, and gets
    /// the newest frame then.
    /// </summary>
    Hidden,
}
