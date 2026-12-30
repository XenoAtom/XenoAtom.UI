// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Two parts with a seam between them that the user moves: with the pointer, with a finger, or with the arrow keys.</summary>
/// <remarks>
/// <para>
/// It keeps the <see cref="Share"/> of the first part, so both parts grow with the window. No part gets smaller than its content allows: that is its
/// <see cref="Visual.MinWidth"/>, and all of it for a content that does not shrink. Put a long content into a <see cref="ScrollViewer"/>.
/// </para>
/// <para>A part that is hidden leaves all the room to the other one, and the seam goes with it.</para>
/// <code>
/// new Splitter(new Plate(files), new Plate(text)).Share(share)
/// </code>
/// </remarks>
public sealed partial class Splitter : Visual
{
    // So much more than the seam takes the pointer, at each side.
    private const double Reach = 3;

    private readonly SplitterHandle _handle;
    private readonly PartFrame _first;
    private readonly PartFrame _second;

    // Whether somebody has moved the seam. Only then the share outlives a hot reload.
    private bool _isUsed;

    /// <summary>Initializes a new instance of the <see cref="Splitter"/> class without parts.</summary>
    public Splitter()
    {
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
        // In a window that is too small, a part can be larger than its place.
        AddChild(_first = new PartFrame().ClipToBounds(() => Room.IsTooSmall));
        AddChild(_second = new PartFrame().ClipToBounds(() => Room.IsTooSmall));

        // It is above both.
        AddChild(_handle = new SplitterHandle(this));
    }

    /// <summary>Initializes a new instance of the <see cref="Splitter"/> class.</summary>
    /// <param name="first">The part at the start of a line, or the upper one.</param>
    /// <param name="second">The other part.</param>
    /// <exception cref="ArgumentNullException"><paramref name="first"/> or <paramref name="second"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">A part is in another visual already.</exception>
    public Splitter(Visual first, Visual second) : this()
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        (First, Second) = (first, second);
    }

    /// <summary>Gets or sets the part at the start of a line, or the upper one.</summary>
    /// <exception cref="InvalidOperationException">The visual is in another one already.</exception>
    public Visual? First
    {
        get => _first.Content;
        set => _first.Content = value;
    }

    /// <summary>Gets or sets the part at the end of a line, or the lower one.</summary>
    /// <exception cref="InvalidOperationException">The visual is in another one already.</exception>
    public Visual? Second
    {
        get => _second.Content;
        set => _second.Content = value;
    }

    /// <summary>Gets or sets how much of the room the first part has, from 0 to 1. By default it is the half.</summary>
    /// <remarks>
    /// The user changes it. When it follows a function, only the app does, and nobody can take the seam. In a window that is too small for it the parts have what they need, and
    /// the share comes back with the room.
    /// </remarks>
    [Bindable(Kind = PropertyKind.Content)]
    public partial double Share { get; set; } = .5;

    /// <summary>Gets or sets whether the parts stand one below the other. By default they stand side by side.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial bool IsVertical { get; set; }

    /// <summary>Gets where the seam is, and how far it can go.</summary>
    [Bindable]
    internal partial SplitterRoom Room { get; private set; }

    /// <summary>Gets whether the user can move the seam.</summary>
    internal bool CanMove => Room.CanMove && ((Binding)Bind.Share).CanBeWritten();

    /// <summary>Gets whether there are two parts, and a seam between them.</summary>
    internal bool HasSeam => First is { IsCollapsed: false } && Second is { IsCollapsed: false };

    /// <summary>Moves the seam as the user does.</summary>
    /// <param name="length">How long the first part is then. It stops at what the parts need.</param>
    internal void MoveTo(double length)
    {
        var room = Bind.Room.Peek();
        if (room.CanMove && !double.IsNaN(length) && ((Binding)Bind.Share).CanBeWritten())
        {
            _isUsed = true;
            Share = Math.Clamp(length, room.Min, room.Max) / room.Total;
        }
    }

    /// <summary>Gets what a move changes, for <see cref="GoBack"/>.</summary>
    internal (double Share, bool IsUsed) Peek() => (Bind.Share.Peek(), _isUsed);

    /// <summary>Undoes a move that was no one, such as the first bit of the way of a finger that scrolls.</summary>
    /// <param name="before">What it was.</param>
    /// <param name="moved">The share that the move has given it. What the app has written since then stays.</param>
    internal void GoBack((double Share, bool IsUsed) before, double moved)
    {
        if (Bind.Share.Peek() == moved && ((Binding)Bind.Share).CanBeWritten())
        {
            (Share, _isUsed) = before;
        }
    }

    /// <inheritdoc/>
    protected internal override void OnReloaded(Visual old)
    {
        if (old is Splitter { _isUsed: true } splitter && ((Binding)Bind.Share).CanBeWritten())
        {
            _isUsed = true;
            Share = splitter.Share;
        }
    }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var (first, second, isVertical, room) = (First, Second, IsVertical, context.Constraints);
        var seam = GetLength(context.Measure(_handle, room).Natural, isVertical);
        var parts = Deflate(room, seam, isVertical);
        var firstHints = context.Measure(_first, parts);
        var secondHints = context.Measure(_second, parts);
        if (!HasSeam)
        {
            // One alone has the whole room.
            return first is { IsCollapsed: false } ? context.Measure(_first, room) : second is { IsCollapsed: false } ? context.Measure(_second, room) : default;
        }

        var (natural, least) = (GetLength(firstHints.Natural, isVertical) + GetLength(secondHints.Natural, isVertical) + seam, GetLength(firstHints.Smallest, isVertical) + GetLength(secondHints.Smallest, isVertical) + seam);
        var all = isVertical ? room.MaxHeight : room.MaxWidth;
        if (double.IsFinite(all))
        {
            // How high a text is depends on the width that its part gets.
            var place = Divide(all - seam, Share, firstHints, secondHints, isVertical, Window!.Scale);
            firstHints = context.Measure(_first, WithLength(room, place.Length, isVertical));
            secondHints = context.Measure(_second, WithLength(room, place.Total - place.Length, isVertical));
        }

        var hints = firstHints.Union(secondHints);
        return new SizeHints
        {
            Min = isVertical ? new SizeF64(hints.Min.Width, least) : new SizeF64(least, hints.Min.Height),
            Natural = isVertical ? new SizeF64(hints.Natural.Width, natural) : new SizeF64(natural, hints.Natural.Height),
            GrowX = hints.GrowX,
            GrowY = hints.GrowY,
            ShrinkX = isVertical ? hints.ShrinkX : 1,
            ShrinkY = isVertical ? 1 : hints.ShrinkY,
            WidthDependsOnHeight = hints.WidthDependsOnHeight,
        };
    }

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        var (isVertical, bounds) = (IsVertical, context.Bounds);
        var seam = GetLength(context.Measure(_handle, new LayoutConstraints(bounds.Size)).Natural, isVertical);
        var parts = Deflate(new LayoutConstraints(bounds.Size), seam, isVertical);
        var firstHints = context.Measure(_first, parts);
        var secondHints = context.Measure(_second, parts);
        SplitterRoom room = default;
        var (firstPlace, secondPlace, handlePlace) = (bounds, bounds, default(RectF64));
        if (HasSeam)
        {
            room = Divide(GetLength(bounds.Size, isVertical) - seam, Share, firstHints, secondHints, isVertical, Window!.Scale) with { Seam = seam };
            var (start, end) = (room.Length, room.Length + seam);
            var reach = context.Round(Reach);
            (firstPlace, secondPlace, handlePlace) = isVertical
                ? (new RectF64(0, 0, bounds.Right, start), new RectF64(0, end, bounds.Right, Math.Max(end, bounds.Bottom)), new RectF64(0, start - reach, bounds.Right, end + reach))
                : (new RectF64(0, 0, start, bounds.Bottom), new RectF64(end, 0, Math.Max(end, bounds.Right), bounds.Bottom), new RectF64(start - reach, 0, end + reach, bounds.Bottom));
        }

        context.Arrange(_first, firstPlace, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        context.Arrange(_second, secondPlace, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        context.Arrange(_handle, handlePlace, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        Room = room;
    }

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        // The seam is a gap through which the chassis is seen. It is below the parts, so that the light around a plate falls into it.
        if (Room is { Total: > 0, Seam: > 0 } room)
        {
            var bounds = context.Bounds;
            var start = !IsVertical && IsRightToLeft ? bounds.Width - room.Length - room.Seam : room.Length;
            context.Fill(IsVertical ? RectF64.FromSize(0, start, bounds.Width, room.Seam) : RectF64.FromSize(start, 0, room.Seam, bounds.Height), ThemeColor.Chassis);
        }

        base.OnRender(context);
    }

    /// <summary>Finds the place of the seam.</summary>
    private static SplitterRoom Divide(double total, double share, in SizeHints first, in SizeHints second, bool isVertical, double scale)
    {
        if (!(total > 0))
        {
            return new SplitterRoom(0, 0, 0, 0, 0) { IsTooSmall = true };
        }

        var (firstLeast, secondLeast) = (GetLength(first.Smallest, isVertical), GetLength(second.Smallest, isVertical));
        if (firstLeast + secondLeast > total)
        {
            // Both give up the same part of what they need, and nothing can be moved.
            var length = Round(total * firstLeast / (firstLeast + secondLeast), scale);
            return new SplitterRoom(length, total, length, length, 0) { IsTooSmall = true };
        }

        var (min, max) = (Math.Max(firstLeast, total - GetLength(second.Max, isVertical)), Math.Min(total - secondLeast, GetLength(first.Max, isVertical)));
        if (min > max)
        {
            // Together they do not fill the room, however it is divided.
            (min, max) = (firstLeast, Math.Max(firstLeast, total - secondLeast));
        }

        return new SplitterRoom(Math.Clamp(Round(total * (double.IsNaN(share) ? .5 : share), scale), min, max), total, min, max, 0);
    }

    private static double GetLength(SizeF64 size, bool isVertical) => isVertical ? size.Height : size.Width;

    private static LayoutConstraints Deflate(LayoutConstraints room, double seam, bool isVertical) => WithLength(room, Math.Max(0, (isVertical ? room.MaxHeight : room.MaxWidth) - seam), isVertical);

    private static LayoutConstraints WithLength(LayoutConstraints room, double length, bool isVertical) => isVertical ? room with { MaxHeight = length } : room with { MaxWidth = length };
}
