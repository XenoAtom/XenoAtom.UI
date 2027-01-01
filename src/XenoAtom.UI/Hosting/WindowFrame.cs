// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>The picture of a window that the framework gives to a platform to show. Nobody keeps it, or something in it, after <see cref="IPlatformWindow.Present"/>.</summary>
public readonly ref struct WindowFrame
{
    /// <summary>Gets the whole content, in units.</summary>
    public required PictureRecorder Picture { get; init; }

    /// <summary>Gets what is behind it. Only a popup, or a window with <see cref="WindowRequest.IsTransparent"/>, can have one that is not opaque.</summary>
    public Color Background { get; init; }

    /// <summary>Gets the size for which the layout was made. The window can have another one meanwhile.</summary>
    public WindowMetrics Metrics { get; init; }

    /// <summary>Gets what the places of the window are for the system, when the system draws no title. In a window without a frame there can be a title too: with it the user moves the window.</summary>
    public ReadOnlySpan<WindowPartArea> Parts { get; init; }

    /// <summary>
    /// Gets the views of engines in the picture, see <see cref="Controls.SceneView{TState}"/>. A presenter for a GPU draws them before the picture. A platform that gives its frame on to one needs nothing
    /// of this, and a platform that draws with the CPU can leave it out.
    /// </summary>
    public ReadOnlySpan<SceneDrawing> Scenes { get; init; }

    /// <summary>Gets the number of the frame. It grows with each frame of the window, and <see cref="IWindowSink.FrameShown"/> names it.</summary>
    public long FrameId { get; init; }

    /// <summary>
    /// Gets whether <see cref="IWindowSink.FrameShown"/> is wanted. Then the platform shows the frame also when it looks the same as the last one.
    /// </summary>
    public bool WantsShown { get; init; }
}

/// <summary>A place in a window that the system uses, also while the application is busy.</summary>
/// <param name="Bounds">The place, in units.</param>
/// <param name="Part">What it is for.</param>
public readonly record struct WindowPartArea(RectF64 Bounds, WindowPart Part);

/// <summary>What a place in a window is for.</summary>
public enum WindowPart
{
    /// <summary>The application. It is for a control that lies in the title.</summary>
    Content,

    /// <summary>
    /// The title, with which the user moves the window. The system takes the pointer there, so for a press the platform sends <see cref="Input.InputEventKind.PointerPressed"/>
    /// and <see cref="Input.InputEventKind.PointerCanceled"/> right after it. So a press on the title closes an open menu, as one beside it does.
    /// A platform that cannot do it has <see cref="PlatformFeatures.SilentTitle"/>.
    /// </summary>
    Title,

    /// <summary>The button that makes the window small.</summary>
    Minimize,

    /// <summary>The button that makes the window fill the display, or not any more.</summary>
    Maximize,

    /// <summary>The button that closes the window.</summary>
    Close,

    /// <summary>The upper edge.</summary>
    Top,

    /// <summary>The upper right corner.</summary>
    TopRight,

    /// <summary>The right edge.</summary>
    Right,

    /// <summary>The lower right corner.</summary>
    BottomRight,

    /// <summary>The lower edge.</summary>
    Bottom,

    /// <summary>The lower left corner.</summary>
    BottomLeft,

    /// <summary>The left edge.</summary>
    Left,

    /// <summary>The upper left corner.</summary>
    TopLeft,
}
