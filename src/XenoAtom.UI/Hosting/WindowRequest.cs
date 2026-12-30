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

    /// <summary>
    /// Gets whether <see cref="Size"/> is what the content needs. Then the user cannot change it, the platform remembers no other one, and an
    /// <see cref="IPlatformWindow.Update"/> with another size changes the window, unless the system keeps the old size.
    /// </summary>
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

    /// <summary>
    /// Gets whether something in the window takes what the user drops from another application. Otherwise the system should not offer the window for it. The platform tells of it with
    /// <see cref="IWindowSink.Drag"/>.
    /// </summary>
    public bool TakesDrops { get; init; }

    /// <summary>Gets who draws the frame of the window.</summary>
    public WindowFrameKind Frame { get; init; }

    /// <summary>Gets where a popup wants to be.</summary>
    public PopupPlacement Placement { get; init; }

    /// <summary>
    /// Gets the edges of a popup that are only for its shadow. They are in <see cref="Size"/>, and do not count for the place: they can lie over the
    /// anchor and outside of the display. A platform that cannot make the popup transparent leaves them away, see <see cref="WindowMetrics.IsTransparent"/>.
    /// </summary>
    public InsetsF64 Insets { get; init; }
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

    /// <summary>The application, as a part of what it draws. <see cref="WindowFrame.Parts"/> tells the system what is where. This is the default of a <see cref="Window"/>.</summary>
    Content,

    /// <summary>Nobody.</summary>
    None,
}

/// <summary>Where a popup wants to be. The platform finds the place, and tells it with <see cref="WindowMetrics.PlaceInOwner"/>.</summary>
/// <param name="Anchor">The place in the owner to which the popup belongs, such as the button of a menu, in units.</param>
/// <param name="Side">The side of the anchor on which it opens.</param>
/// <param name="Changes">What can happen when there is no room.</param>
public readonly record struct PopupPlacement(RectF64 Anchor, PopupSide Side, PopupChanges Changes)
{
    /// <summary>
    /// Gets whether the text of the owner runs from right to left. Then a popup starts at the right end of the anchor, and <see cref="PopupSide.Right"/> is
    /// at the left.
    /// </summary>
    public bool IsRightToLeft { get; init; }

    /// <summary>
    /// Gets how far below its upper edge the popup has what belongs over the anchor, for <see cref="PopupSide.Over"/>: the upper edge of the anchor is there.
    /// </summary>
    public double Line { get; init; }

    /// <summary>
    /// Gets how high the popup stays with <see cref="PopupSide.Over"/> when both <see cref="PopupChanges.Shrink"/> and <see cref="PopupChanges.Slide"/> are
    /// allowed. Until then an edge of the room cuts it, and what is over the anchor stays there. Only then it moves away from the anchor.
    /// </summary>
    public double SmallestHeight { get; init; }

    /// <summary>Finds the place, for a platform or a layer that has to do it itself.</summary>
    /// <param name="size">The size that the popup wants.</param>
    /// <param name="room">Where a popup can be, in the same coordinates as <see cref="Anchor"/>: the window, or the display without its bars.</param>
    /// <returns>The place. It can be outside of the room when <see cref="Changes"/> does not allow enough.</returns>
    public RectF64 Find(SizeF64 size, RectF64 room)
    {
        if (IsRightToLeft)
        {
            // The same calculation in a mirror.
            var place = (this with { IsRightToLeft = false, Anchor = Mirror(Anchor) }).Find(size, Mirror(room));
            return Mirror(place);
        }

        if (Side == PopupSide.Over)
        {
            return FindOver(size, room);
        }

        var isVertical = Side is PopupSide.Bottom or PopupSide.Top;
        var isAfter = Side is PopupSide.Bottom or PopupSide.Right;

        // Along is the direction in which the popup opens, and across the one of the edge where it starts.
        var (along, across) = isVertical ? (size.Height, size.Width) : (size.Width, size.Height);
        var (roomStart, roomEnd) = isVertical ? (room.Top, room.Bottom) : (room.Left, room.Right);
        var (edgeStart, edgeEnd) = isVertical ? (room.Left, room.Right) : (room.Top, room.Bottom);
        var (anchorStart, anchorEnd) = isVertical ? (Anchor.Top, Anchor.Bottom) : (Anchor.Left, Anchor.Right);
        var start = isVertical ? Anchor.Left : Anchor.Top;

        var (before, after) = (anchorStart - roomStart, roomEnd - anchorEnd);
        if ((Changes & PopupChanges.Flip) != 0 && along > (isAfter ? after : before) && (isAfter ? before > after : after > before))
        {
            isAfter = !isAfter;
        }

        if ((Changes & PopupChanges.Shrink) != 0)
        {
            along = Math.Min(along, Math.Max(0, isAfter ? after : before));
            across = Math.Min(across, Math.Max(0, (Changes & PopupChanges.Slide) != 0 ? edgeEnd - edgeStart : edgeEnd - start));
        }

        if ((Changes & PopupChanges.Slide) != 0)
        {
            start = Math.Max(edgeStart, Math.Min(start, edgeEnd - across));
        }

        var position = isAfter ? anchorEnd : anchorStart - along;
        return isVertical ? RectF64.FromSize(start, position, across, along) : RectF64.FromSize(position, start, along, across);
    }

    private RectF64 FindOver(SizeF64 size, RectF64 room)
    {
        var (canSlide, canShrink) = ((Changes & PopupChanges.Slide) != 0, (Changes & PopupChanges.Shrink) != 0);
        var (left, width) = (Anchor.Left, size.Width);
        if (canShrink && canSlide)
        {
            width = Math.Min(width, room.Width);
        }
        else if (canShrink)
        {
            var right = Math.Min(left + width, room.Right);
            left = Math.Max(left, room.Left);
            width = Math.Max(0, right - left);
        }

        var (top, bottom) = (Anchor.Top - Line, Anchor.Top - Line + size.Height);
        if (canShrink)
        {
            (top, bottom) = (Math.Max(top, room.Top), Math.Min(bottom, room.Bottom));
        }

        if (canSlide)
        {
            left = Math.Max(room.Left, Math.Min(left, room.Right - width));
            var height = canShrink ? Math.Max(bottom - top, Math.Min(Math.Min(SmallestHeight, size.Height), room.Height)) : size.Height;
            top = Math.Max(room.Top, Math.Min(top, room.Bottom - height));
            bottom = top + height;
        }

        return RectF64.FromSize(left, top, width, Math.Max(0, bottom - top));
    }

    private static RectF64 Mirror(RectF64 rect) => new(-rect.Right, rect.Top, -rect.Left, rect.Bottom);
}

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

    /// <summary>Over the anchor, and both start at the left. <see cref="PopupPlacement.Line"/> says which part of the popup lies on it.</summary>
    Over,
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
