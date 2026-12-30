// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>The time for a function that runs in each frame.</summary>
/// <example>
/// <code>
/// new TextBlock("live").Opacity(() => .7 + (.3 * Math.Sin(Clock.Seconds * 4)));
/// </code>
/// </example>
public static class Clock
{
    /// <summary>
    /// Gets the seconds since the start of the application, at the time of the last frame. A function that reads it in a binding runs again in the next frame.
    /// </summary>
    /// <remarks>
    /// <para>
    /// It runs on the UI thread, so it stands still while a handler works. A <see cref="Pulse"/> does not. It stops when the visual is hidden, scrolled away or
    /// gone, and when the user wants less motion. So it is for something that moves, and not for a text with the time, which wants a timer.
    /// </para>
    /// <para>
    /// Some visuals share a picture. A function that only changes how something is drawn, such as its color, goes on while the user can see any part of this picture.
    /// </para>
    /// </remarks>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread of an application.</exception>
    public static double Seconds => Application.Current.FrameClock.Read();
}
