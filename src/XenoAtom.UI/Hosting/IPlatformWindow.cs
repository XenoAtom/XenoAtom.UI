// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>A window of an <see cref="IWindowPlatform"/>. It is used on the window thread only.</summary>
public interface IPlatformWindow : IDisposable
{
    /// <summary>Gets how large the window is.</summary>
    WindowMetrics Metrics { get; }

    /// <summary>Changes the title.</summary>
    /// <param name="title">The title.</param>
    void SetTitle(string title);

    /// <summary>Shows a frame.</summary>
    /// <param name="frame">The whole content, in units. It is valid during the call. The platform finds out what differs from the last frame.</param>
    /// <param name="background">What is behind it.</param>
    /// <returns>What has become of it.</returns>
    PresentResult Present(PictureRecorder frame, Color background);
}
