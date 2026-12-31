// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>What an <see cref="IWindowPlatform"/> can do. It is known before the first window, and does not change.</summary>
[Flags]
public enum PlatformFeatures
{
    /// <summary>One window with a frame of the system.</summary>
    None = 0,

    /// <summary>An application can have more than one window at a time. Without it, the others stand over the content of the first one.</summary>
    SeveralWindows = 1,

    /// <summary>A window of the kind <see cref="WindowKind.Popup"/>, which can be larger than its owner. Without it, popups are drawn in the window.</summary>
    Popups = 2,

    /// <summary>What is behind a popup can be seen through it.</summary>
    Transparency = 4,

    /// <summary>Text comes as <see cref="IWindowSink.TextInput"/>, also from an input method.</summary>
    TextInput = 8,

    /// <summary>The input method can ask for the text around the caret, and delete a part of it.</summary>
    TextAroundCaret = 16,

    /// <summary>The system uses <see cref="WindowFrame.Parts"/>, so an application can draw its own title bar.</summary>
    WindowParts = 32,

    /// <summary>Files and other things can be dropped on a window.</summary>
    DragAndDrop = 64,

    /// <summary>The platform tells when a frame was seen, with <see cref="IWindowSink.FrameShown"/>.</summary>
    FrameShown = 128,

    /// <summary>The platform tells when a window is covered by others, with <see cref="WindowState.Covered"/>.</summary>
    Covered = 256,

    /// <summary>
    /// With <see cref="WindowParts"/>: the system draws the buttons of a window over the content, at <see cref="WindowMetrics.SystemButtons"/>, as macOS does. Without it,
    /// the title bar of the application has them.
    /// </summary>
    SystemButtons = 512,

    /// <summary>
    /// With <see cref="WindowParts"/>: the system draws neither a border nor a shadow around a window with <see cref="WindowFrameKind.Content"/>, as on most desktops with
    /// Linux. Then the window draws a thin line at its edges, or nobody would see where it ends.
    /// </summary>
    PlainEdges = 1024,

    /// <summary>
    /// With <see cref="WindowParts"/>: the platform cannot tell a press on a <see cref="WindowPart.Title"/>, as SDL with Wayland on a system that is too old. Then the window has no such part while a
    /// menu or something else is open that closes with a press beside it. So the first press closes it, and the next one moves the window.
    /// </summary>
    SilentTitle = 2048,

    /// <summary>The system shows the menus of a <see cref="Controls.MenuBar"/> itself, see <see cref="IPlatformWindow.SetMenu"/>, as macOS does at the top of the screen.</summary>
    SystemMenu = 4096,

    /// <summary>What the user drags out of the windows of the application goes on as a drag of the system, to another application, see <see cref="IPlatformWindow.DragOut"/>.</summary>
    DragOut = 8192,

    /// <summary>
    /// A window can go with the pointer while a button is down, see <see cref="WindowRequest.Grip"/>. Without it, such as with Wayland, what the user drags out of a window gets its own one at the
    /// drop, where the system wants it.
    /// </summary>
    HeldWindows = 16384,
}
