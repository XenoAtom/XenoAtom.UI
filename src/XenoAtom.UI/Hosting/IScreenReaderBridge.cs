// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>
/// Tells the screen readers of the system what is in the windows of a platform. The package <c>XenoAtom.UI.AccessKit</c> has one, and
/// <see cref="IWindowPlatform.UseScreenReaders"/> takes it.
/// </summary>
public interface IScreenReaderBridge
{
    /// <summary>
    /// Connects a window. The platform calls it on the window thread, for each window that is no popup, while the system has not shown the window yet.
    /// </summary>
    /// <param name="window">The window. It lives longer than what this method returns.</param>
    /// <param name="semantics">Tells what is in the window, and does what a screen reader asks for. It is the one of the sink.</param>
    /// <returns>The connection, or <see langword="null"/> when there is none on this system.</returns>
    IScreenReaderWindow? Connect(in NativeWindow window, IWindowSemantics semantics);
}

/// <summary>
/// The connection of one window with the screen readers. The platform calls it on the window thread, and disposes it before the window of the system ends.
/// </summary>
public interface IScreenReaderWindow : IDisposable
{
    /// <summary>The window has got the keyboard or lost it.</summary>
    /// <param name="isActive">Whether it has it.</param>
    void SetActive(bool isActive);

    /// <summary>The window is at another place on the display. A platform whose system does not need it, or does not know it, never calls this.</summary>
    /// <param name="frame">The window with the frame of the system, in pixels of the display.</param>
    /// <param name="content">What the application draws, in pixels of the display.</param>
    void SetPlace(RectF64 frame, RectF64 content);
}
