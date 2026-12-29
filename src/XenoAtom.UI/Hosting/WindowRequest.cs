// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>The window that an application asks a platform for.</summary>
/// <param name="Title">The title.</param>
/// <param name="Size">The size of the content, in units of 1/96 inch at a scale of 1.</param>
public readonly record struct WindowRequest(string Title, SizeF64 Size)
{
    /// <summary>Gets what the window is for.</summary>
    public WindowKind Kind { get; init; }

    /// <summary>Gets the window to which this one belongs. It stays above it, and is closed before it.</summary>
    public IPlatformWindow? Owner { get; init; }

    /// <summary>Gets a name by which the platform remembers the size and the place of the window between two runs, or <see langword="null"/>.</summary>
    public string? Key { get; init; }

    /// <summary>Gets whether <see cref="Size"/> is what the content needs. Then the platform remembers no other size.</summary>
    public bool SizeToContent { get; init; }

    /// <summary>Gets the smallest size of the content, in units.</summary>
    public SizeF64 MinSize { get; init; }

    /// <summary>Gets the largest size of the content, in units. A length of 0 has no limit.</summary>
    public SizeF64 MaxSize { get; init; }

    /// <summary>
    /// Gets how the window is shown at its start: <see cref="WindowState.Hidden"/> to minimize it, <see cref="WindowState.Maximized"/>, <see cref="WindowState.FullScreen"/>
    /// or none of them. Later <see cref="IPlatformWindow.SetState"/> changes it.
    /// </summary>
    public WindowState State { get; init; }

    /// <summary>Gets the icon, or <see langword="null"/> for the one of the program.</summary>
    public Bitmap? Icon { get; init; }

    /// <summary>Gets whether the user must close this window before the <see cref="Owner"/> can be used again.</summary>
    public bool IsModal { get; init; }

    /// <summary>Gets who draws the frame of the window.</summary>
    public WindowFrameKind Frame { get; init; }

    /// <summary>Gets where a popup wants to be.</summary>
    public PopupPlacement Placement { get; init; }
}

/// <summary>What a window is for.</summary>
public enum WindowKind
{
    /// <summary>A window that the user moves and closes.</summary>
    Normal,

    /// <summary>A menu, a list or a hint of its owner. It gets the pointer. Keys and text stay with the owner.</summary>
    Popup,
}

/// <summary>Who draws the frame of a window: its title, buttons and edges.</summary>
public enum WindowFrameKind
{
    /// <summary>The system.</summary>
    System,

    /// <summary>The application, as a part of its content. <see cref="WindowFrame.Parts"/> tells the system what is where.</summary>
    Content,

    /// <summary>Nobody.</summary>
    None,
}

/// <summary>Where a popup wants to be. The platform finds the place, and tells it with <see cref="WindowMetrics.PlaceInOwner"/>.</summary>
/// <param name="Anchor">The place in the owner to which the popup belongs, such as the button of a menu, in units.</param>
/// <param name="Side">The side of the anchor on which it opens.</param>
/// <param name="Changes">What can happen when there is no room.</param>
public readonly record struct PopupPlacement(RectF64 Anchor, PopupSide Side, PopupChanges Changes);

/// <summary>A side of the anchor of a popup.</summary>
public enum PopupSide
{
    /// <summary>Below, and both start at the left.</summary>
    Bottom,

    /// <summary>Above, and both start at the left.</summary>
    Top,

    /// <summary>At the right, and both start at the top.</summary>
    Right,

    /// <summary>At the left, and both start at the top.</summary>
    Left,
}

/// <summary>What a platform can do with a popup that has no room. It tries them in this order.</summary>
[Flags]
public enum PopupChanges
{
    /// <summary>Nothing.</summary>
    None = 0,

    /// <summary>Open on the other side.</summary>
    Flip = 1,

    /// <summary>Move along the edge of the anchor.</summary>
    Slide = 2,

    /// <summary>Get smaller.</summary>
    Shrink = 4,
}
