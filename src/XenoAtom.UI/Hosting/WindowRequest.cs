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

    /// <summary>
    /// Gets the native window or view in which this window is embedded, or <see langword="null"/> for a window of its own.
    /// </summary>
    public NativeWindow? Parent { get; init; }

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

    /// <summary>
    /// Gets whether the user must close this window before the <see cref="Owner"/> can be used again. It is <see langword="false"/> when it blocks only a window in an area of the owner: the framework does this itself.
    /// </summary>
    public bool IsModal { get; init; }

    /// <summary>
    /// Gets whether something in the window takes what the user drops from another application. Otherwise the system should not offer the window for it. The platform tells of it with
    /// <see cref="IWindowSink.Drag"/>.
    /// </summary>
    public bool TakesDrops { get; init; }

    /// <summary>Gets who draws the frame of the window.</summary>
    public WindowFrameKind Frame { get; init; }

    /// <summary>
    /// Gets whether the window is a small one with tools. The system has it in no list of windows, such as the task bar. A platform that cannot do this shows it as another window with an
    /// <see cref="Owner"/>.
    /// </summary>
    public bool IsTool { get; init; }

    /// <summary>Gets whether the user cannot change the size, neither at an edge nor by filling the display. <see cref="IPlatformWindow.Update"/> can change this.</summary>
    public bool HasFixedSize { get; init; }

    /// <summary>
    /// Gets whether the window stays above those of all applications. <see cref="IPlatformWindow.Update"/> can change this. A platform that cannot do it shows the window as another one.
    /// </summary>
    public bool IsAlwaysOnTop { get; init; }

    /// <summary>
    /// Gets whether what is behind the window should be seen where a frame is transparent. The platform says with <see cref="WindowMetrics.IsTransparent"/> whether it is so. This does not change
    /// while the window is open.
    /// </summary>
    public bool IsTransparent { get; init; }

    /// <summary>
    /// Gets how the user holds the window, or <see langword="null"/>. While it is there, the platform moves the window with the mouse, from when it opens and also outside of the windows of the
    /// application, and <see cref="IPlatformWindow.FindWindow"/> does not find it. A new one opens at the pointer, and not where the platform remembers it by the <see cref="Key"/>. It comes only
    /// with <see cref="PlatformFeatures.HeldWindows"/>.
    /// </summary>
    public WindowGrip? Grip { get; init; }

    /// <summary>
    /// Gets where a popup wants to be. A window with an <see cref="Owner"/> can have a place too: it opens there, and in the middle of its owner without one. A place that the platform remembers by
    /// the <see cref="Key"/> comes first.
    /// </summary>
    public PopupPlacement Placement { get; init; }

    /// <summary>
    /// Gets the window in which this one was seen until now, or <see langword="null"/>. It is there when a window leaves an area of another one, or when the user tears something out. The new window
    /// then opens where <see cref="Placement"/> says in the coordinates of that window, so that it seems to stay where it is. This comes before the place and the size of the <see cref="Key"/>.
    /// A platform that knows no places leaves it out, and needs it no more after <see cref="IWindowPlatform.Create"/>.
    /// </summary>
    public IPlatformWindow? PlacedIn { get; init; }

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
    public RectF64 Find(SizeF64 size, RectF64 room) => Find(size, room, Anchor, margin: 0, smallest: default);

    /// <summary>Finds the place, with some space to the edges of the room.</summary>
    /// <remarks>
    /// To each edge the popup keeps the margin, or the distance that its owner has to this edge when that is smaller. So it stays aligned with an owner at an edge, and it never moves
    /// by more than its owner, unless it goes to the other side of it.
    /// </remarks>
    /// <param name="size">The size that the popup wants.</param>
    /// <param name="room">Where a popup can be.</param>
    /// <param name="owner">What the popup stands at, without the space around it that <see cref="Anchor"/> has.</param>
    /// <param name="margin">The largest space to an edge.</param>
    /// <param name="smallest">The size below which the margin makes no popup.</param>
    internal RectF64 Find(SizeF64 size, RectF64 room, RectF64 owner, double margin, SizeF64 smallest)
    {
        if (IsRightToLeft)
        {
            // The same calculation in a mirror.
            var place = (this with { IsRightToLeft = false, Anchor = Mirror(Anchor) }).Find(size, Mirror(room), Mirror(owner), margin, smallest);
            return Mirror(place);
        }

        if (Side == PopupSide.Over)
        {
            return FindOver(size, room, margin, smallest);
        }

        var isVertical = Side is PopupSide.Bottom or PopupSide.Top;
        var isAfter = Side is PopupSide.Bottom or PopupSide.Right;

        // Along is the direction in which the popup opens, and across the one of the edge where it starts.
        var (along, across) = isVertical ? (size.Height, size.Width) : (size.Width, size.Height);
        var (roomStart, roomEnd) = isVertical ? (room.Top, room.Bottom) : (room.Left, room.Right);
        var (edgeStart, edgeEnd) = isVertical ? (room.Left, room.Right) : (room.Top, room.Bottom);
        var (anchorStart, anchorEnd) = isVertical ? (Anchor.Top, Anchor.Bottom) : (Anchor.Left, Anchor.Right);
        var start = isVertical ? Anchor.Left : Anchor.Top;
        var (spaceLeft, spaceTop, spaceRight, spaceBottom) = GetSpaces(room, owner, margin);
        var (spaceBefore, spaceAfter) = isVertical ? (spaceTop, spaceBottom) : (spaceLeft, spaceRight);
        var (spaceStart, spaceEnd) = isVertical ? (spaceLeft, spaceRight) : (spaceTop, spaceBottom);
        var (smallestAlong, smallestAcross) = isVertical ? (smallest.Height, smallest.Width) : (smallest.Width, smallest.Height);

        var (before, after) = (anchorStart - roomStart, roomEnd - anchorEnd);
        var (roomBefore, roomAfter) = (before - spaceBefore, after - spaceAfter);
        if ((Changes & PopupChanges.Flip) != 0 && along > (isAfter ? roomAfter : roomBefore) && (isAfter ? roomBefore > roomAfter : roomAfter > roomBefore))
        {
            isAfter = !isAfter;
        }

        if ((Changes & PopupChanges.Shrink) != 0)
        {
            // It gets smaller as soon as the space does, and not only when nothing is left of it. Otherwise it would lose all of the space at once.
            var side = Math.Max(0, isAfter ? after : before);
            along = Math.Min(along, Math.Max(isAfter ? roomAfter : roomBefore, Math.Min(side, smallestAlong)));
            across = (Changes & PopupChanges.Slide) != 0
                ? Shorten(across, edgeEnd - edgeStart, 2 * margin, smallestAcross)
                : Shorten(across, edgeEnd - start, margin, smallestAcross);
        }

        if ((Changes & PopupChanges.Slide) != 0)
        {
            start = Slide(start, across, edgeStart, edgeEnd, spaceStart, spaceEnd);
        }

        var position = isAfter ? anchorEnd : anchorStart - along;
        return isVertical ? RectF64.FromSize(start, position, across, along) : RectF64.FromSize(position, start, along, across);
    }

    private RectF64 FindOver(SizeF64 size, RectF64 room, double margin, SizeF64 smallest)
    {
        var (canSlide, canShrink) = ((Changes & PopupChanges.Slide) != 0, (Changes & PopupChanges.Shrink) != 0);

        // The space around the owner puts the text of the popup over the one of the owner. The margin does not take that away.
        var (spaceLeft, spaceTop, spaceRight, spaceBottom) = GetSpaces(room, Anchor, margin);
        var (left, width) = (Anchor.Left, size.Width);
        if (canShrink && canSlide)
        {
            width = Shorten(width, room.Width, 2 * margin, smallest.Width);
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
            // The margin gives way before the content gets smaller than it can be.
            var least = Math.Min(smallest.Height, size.Height);
            var (most, end) = (Math.Max(top, room.Top), Math.Min(bottom, room.Bottom));
            (top, bottom) = (Math.Max(top, room.Top + spaceTop), Math.Min(bottom, room.Bottom - spaceBottom));
            bottom = Math.Min(end, Math.Max(bottom, top + least));
            top = Math.Max(most, Math.Min(top, bottom - least));
            (spaceTop, spaceBottom) = (Math.Clamp(top - room.Top, 0, spaceTop), Math.Clamp(room.Bottom - bottom, 0, spaceBottom));
        }

        if (canSlide)
        {
            left = Slide(left, width, room.Left, room.Right, spaceLeft, spaceRight);
            var height = canShrink ? Math.Max(bottom - top, Math.Min(Math.Min(SmallestHeight, size.Height), room.Height)) : size.Height;
            top = Slide(top, height, room.Top, room.Bottom, spaceTop, spaceBottom);
            bottom = top + height;
        }

        return RectF64.FromSize(left, top, width, Math.Max(0, bottom - top));
    }

    /// <summary>
    /// Gets a length that fits. What does not fit leaves the margin free too, unless it would be smaller than it can be. The margin comes with what is missing, so nothing jumps while the
    /// room gets smaller.
    /// </summary>
    internal static double Shorten(double length, double room, double margin, double smallest)
    {
        room = Math.Max(0, room);
        return length <= room ? length : Math.Max(room - Math.Min(margin, length - room), Math.Min(room, smallest));
    }

    /// <summary>Gets whether a place has the space to each edge that <see cref="Find(SizeF64, RectF64, RectF64, double, SizeF64)"/> keeps when there is room for it.</summary>
    internal static bool HasSpaces(RectF64 place, RectF64 room, RectF64 owner, double margin)
    {
        const double tolerance = .01;
        var (left, top, right, bottom) = GetSpaces(room, owner, margin);
        return place.Left - room.Left >= left - tolerance && place.Top - room.Top >= top - tolerance
            && room.Right - place.Right >= right - tolerance && room.Bottom - place.Bottom >= bottom - tolerance;
    }

    /// <summary>Gets where a length begins that has to be between two edges. Without room for both spaces, what is there is shared between them.</summary>
    private static double Slide(double start, double length, double from, double to, double spaceStart, double spaceEnd)
    {
        var free = Math.Max(0, to - from - length);
        return spaceStart + spaceEnd > free
            ? from + (free * spaceStart / (spaceStart + spaceEnd))
            : Math.Max(from + spaceStart, Math.Min(start, to - spaceEnd - length));
    }

    /// <summary>Gets the space that a popup keeps to each edge.</summary>
    private static (double Left, double Top, double Right, double Bottom) GetSpaces(RectF64 room, RectF64 owner, double margin)
    {
        return (Get(owner.Left - room.Left), Get(owner.Top - room.Top), Get(room.Right - owner.Right), Get(room.Bottom - owner.Bottom));

        // An owner beyond the edge has a distance too.
        double Get(double distance) => Math.Min(margin, Math.Abs(distance));
    }

    private static RectF64 Mirror(RectF64 rect) => new(-rect.Right, rect.Top, -rect.Left, rect.Bottom);
}

/// <summary>The side of its anchor at which a popup opens, such as below a button.</summary>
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
