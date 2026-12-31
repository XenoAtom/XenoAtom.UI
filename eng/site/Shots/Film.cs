// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Testing;

namespace Shots;

/// <summary>Draws over the window.</summary>
/// <param name="frame">The frame.</param>
/// <param name="transform">From the window to the frame.</param>
internal delegate void FilmOver(PictureRecorder frame, in Matrix3x2F64 transform);

/// <summary>Takes the frames of a moving picture while somebody uses the app. Time only passes in <see cref="Pass"/>, so each run gives the same frames.</summary>
/// <param name="app">The app, as the still picture shows it.</param>
/// <param name="take">Takes a frame. It gets what is drawn over the window, or <see langword="null"/>.</param>
internal sealed class Film(TestApplication app, Action<FilmOver?> take)
{
    /// <summary>How long a frame is seen. A reader sees a movement at this speed, and the file stays small.</summary>
    public static readonly TimeSpan FrameTime = TimeSpan.FromMilliseconds(50);

    public TestApplication App => app;

    /// <summary>Gets the time since the first frame.</summary>
    public TimeSpan Time { get; private set; }

    /// <summary>Gets or sets what is drawn over the window, such as the pointer of an agent.</summary>
    public FilmOver? Over { get; set; }

    /// <summary>Lets time pass, and takes a frame for each step of it.</summary>
    /// <param name="seconds">The time.</param>
    /// <param name="beforeFrame">What happens before each frame. It gets the part of the time that is over, from 0 to 1.</param>
    public void Pass(double seconds, Action<double>? beforeFrame = null)
    {
        var count = (int)Math.Round(seconds / FrameTime.TotalSeconds);
        for (var i = 1; i <= count; i++)
        {
            beforeFrame?.Invoke((double)i / count);
            app.Advance(FrameTime);
            Time += FrameTime;
            take(Over);
        }
    }
}
