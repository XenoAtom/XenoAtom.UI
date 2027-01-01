// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Shows a part of something that is larger, and scrolls it with a wheel, fingers, the bars and keys.</summary>
/// <remarks>
/// <para>
/// A scroll belongs to the window thread, so it goes on while the app works. <see cref="Offset"/> hears of it. Everything in the content is laid out and
/// recorded, and only what can be seen is drawn. For many thousand rows use a list that creates only those.
/// </para>
/// <para>In a direction in which it scrolls, the content gets all the room that it wants. In the other one it gets the room of the scroll viewer.</para>
/// </remarks>
/// <example>
/// <code>
/// new ScrollViewer(new VStack(rows).Spacing(4))
/// </code>
/// </example>
public sealed partial class ScrollViewer : Control
{
    // Lines of text for a step of the wheel or an arrow key.
    private const int LinesInStep = 3;

    // What a page has in common with the one before, in steps.
    private const double StepsInCommon = 1;

    private Scroller? _scroller;
    private Run? _bars;
    private Visual? _content;
    // The motion of the last ScrollTo, and only for where that goes.
    private (PointF64 Offset, Motion Motion) _motion;

    /// <summary>Initializes a new instance of the <see cref="ScrollViewer"/> class that scrolls up and down.</summary>
    public ScrollViewer()
    {
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
    }

    /// <summary>Initializes a new instance of the <see cref="ScrollViewer"/> class that scrolls up and down.</summary>
    /// <param name="content">What is in it.</param>
    /// <exception cref="ArgumentNullException"><paramref name="content"/> is <see langword="null"/>.</exception>
    public ScrollViewer(Visual content) : this()
    {
        ArgumentNullException.ThrowIfNull(content);
        Content = content;
    }

    /// <summary>Gets or sets what is in the scroll viewer.</summary>
    /// <exception cref="InvalidOperationException">The visual is in another one already.</exception>
    public Visual? Content
    {
        get => Children.Length == 0 ? null : _content;
        set
        {
            if (ReferenceEquals(value, _content))
            {
                return;
            }

            if (_content is { } old)
            {
                _content = null;
                RemoveChild(old);
            }

            if (value is not null)
            {
                // The bars are above it.
                InsertChild(0, value);
                _content = value;
            }
        }
    }

    /// <summary>Gets or sets in which directions it scrolls. By default up and down.</summary>
    [Bindable]
    public partial ScrollDirections Directions { get; set; } = ScrollDirections.Vertical;

    /// <summary>
    /// Gets or sets how far the content is scrolled. This is where it goes: a wheel changes it once for each step, and the picture gets there a moment later.
    /// </summary>
    /// <remarks>
    /// After a write the content is there at once, see <see cref="ScrollTo"/> for a motion. A write wins over a scroll that rolls out. A value beyond the end
    /// becomes the end in the next frame. From right to left, X counts from the right side.
    /// </remarks>
    [Bindable(IsCorrected = true)]
    public partial PointF64 Offset { get; set; }

    /// <summary>Gets the place in this visual in which the content is seen, without the bars.</summary>
    [Bindable]
    public partial RectF64 Viewport { get; private set; }

    /// <summary>Gets the size of all that can be scrolled. It is never smaller than the <see cref="Viewport"/>.</summary>
    [Bindable]
    public partial SizeF64 Extent { get; private set; }

    /// <summary>Gets the largest <see cref="Offset"/>.</summary>
    public PointF64 MaxOffset
    {
        get
        {
            var (extent, viewport, directions) = (Extent, Viewport, Directions);
            return new PointF64(
                (directions & ScrollDirections.Horizontal) != 0 && !FitsInto(extent.Width, viewport.Width) ? extent.Width - viewport.Width : 0,
                (directions & ScrollDirections.Vertical) != 0 && !FitsInto(extent.Height, viewport.Height) ? extent.Height - viewport.Height : 0);
        }
    }

    /// <summary>Gets the scroll bar at the right side, or <see langword="null"/> while nothing has scrolled up and down.</summary>
    internal ScrollBar? VerticalBar { get; private set; }

    internal ScrollBar? HorizontalBar { get; private set; }

    /// <summary>Gets or sets the number of the last write of the app.</summary>
    internal long ScrollVersion { get; set; }

    /// <summary>Gets the content without a dependency of the current run.</summary>
    internal Visual? UntrackedContent => _content;

    /// <summary>Gets how far a step goes.</summary>
    internal double Step => LinesInStep * Scope!.Sizes.GetText(TextKind.Body).LineHeight;

    /// <summary>
    /// Gets whether the keys are for the control around it, which moves a choice with them. The content follows the choice, and that control has the keyboard.
    /// </summary>
    internal bool LeavesKeys { get; init; }

    /// <summary>
    /// Gets whether its smallest height is the one of its content, and not 0, for a list that is as high as its first rows. It can still be smaller.
    /// </summary>
    internal bool TellsMinHeight { get; init; }

    /// <summary>
    /// Gets or sets how high the content is known to be before it is measured, for a list that makes only some of its rows. So these are measured once, with the room beside the scroll bar.
    /// </summary>
    internal double KnownHeight { get; set; }

    /// <summary>
    /// Gets or sets the width that the widest of these rows has needed so far, or 0. All of them take the whole width, so that nobody uses their size for another one.
    /// </summary>
    [Bindable(Kind = PropertyKind.Content)]
    internal partial double NeededWidth { get; set; }

    /// <summary>
    /// Gets or sets what says how wide the content is when it has a width, or <see langword="null"/>. Then the content is only as wide as the viewport, and does not go to the side itself: it has parts that
    /// follow the scroll, and others that stay.
    /// </summary>
    internal Func<double, double>? GetWidthAcross { get; set; }

    /// <summary>
    /// Gets or sets the size of all that can be scrolled when nobody has to measure the content for it, or <see langword="null"/>. Then the content is as large as the viewport and does not move: its
    /// parts follow the scroll.
    /// </summary>
    [Bindable(Kind = PropertyKind.Content)]
    internal partial SizeF64? FixedExtent { get; set; }

    /// <summary>Gets or sets from which offset to which one the content has something to show, for the same list. It is empty for all others.</summary>
    [Bindable]
    internal partial (double Start, double End) MadeRows { get; set; }

    /// <summary>Gets or sets the same for the columns of a grid that makes only those near the viewport.</summary>
    [Bindable]
    internal partial (double Start, double End) MadeColumns { get; set; }

    /// <summary>Gets whether the user can scroll, and not only the app.</summary>
    internal bool CanWriteOffset => Bind.Offset.CanWrite;

    internal override Scroller? Scroller => _scroller;

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => true;

    /// <inheritdoc/>
    internal override bool IsComposable => false;

    /// <inheritdoc/>
    /// <remarks>It has the keyboard when nothing in it can have it. Otherwise nobody could scroll a long text with keys. Without any room nobody would see it.</remarks>
    protected internal override bool IsFocusable => !LeavesKeys && MaxOffset != default && Viewport is { Width: > 0, Height: > 0 } && _content is { } content && !HasFocusable(content);

    /// <summary>Scrolls to an offset.</summary>
    /// <param name="offset">Where the content goes. A value beyond the end is the end.</param>
    /// <param name="motion">How long it takes. <see cref="Offset"/> has the new value at once.</param>
    public void ScrollTo(PointF64 offset, Motion motion)
    {
        VerifyAccess();
        var isOther = Bind.Offset.Peek() != offset;
        Offset = offset;
        if (isOther)
        {
            _motion = (offset, motion);
        }
    }

    /// <summary>Scrolls from where the content goes now.</summary>
    /// <param name="x">How far to the end of a line.</param>
    /// <param name="y">How far down.</param>
    /// <param name="motion">How long it takes.</param>
    public void ScrollBy(double x, double y, Motion motion)
    {
        VerifyAccess();
        var (offset, max) = (Bind.Offset.Peek(), PeekMaxOffset());
        ScrollTo(new PointF64(Math.Clamp(offset.X + x, 0, max.X), Math.Clamp(offset.Y + y, 0, max.Y)), motion);
    }

    /// <summary>For a renderer: measures the content and the bars that it needs.</summary>
    /// <param name="context">The context of <see cref="ControlRenderer{TControl}.Measure"/>.</param>
    /// <param name="barSize">The width of the vertical bar, which is the height of the other one.</param>
    /// <returns>The size. In a direction in which it scrolls it can shrink to nothing.</returns>
    public SizeHints MeasureContent(MeasureContext context, double barSize)
    {
        if (Children.Length == 0 || _content is null)
        {
            return default;
        }

        var (isHorizontal, isVertical) = ((Directions & ScrollDirections.Horizontal) != 0, (Directions & ScrollDirections.Vertical) != 0);
        var room = new SizeF64(context.Constraints.MaxWidth, context.Constraints.MaxHeight);
        if (FixedExtent is { } all)
        {
            var beside = FindBars(room, all, isHorizontal, isVertical, context.Round(barSize));
            return new SizeHints { Natural = new SizeF64(all.Width + beside.Width, all.Height + beside.Height), ShrinkX = 1, ShrinkY = 1 };
        }

        var hints = context.Measure(_content, GetConstraints(new SizeF64(GetFirstWidth(room, isHorizontal, context.Round(barSize)), room.Height), isHorizontal, isVertical));
        var bars = FindBars(room, GetSize(hints.Natural, GetWidthBeside(room, hints.Natural, isVertical, context.Round(barSize))), isHorizontal, isVertical, context.Round(barSize));
        if (bars != default && NeedsRoom(isHorizontal, isVertical))
        {
            hints = context.Measure(_content, GetConstraints(new SizeF64(room.Width - bars.Width, room.Height - bars.Height), isHorizontal, isVertical));
        }

        if (NeededWidth is > 0 and var needed && needed < hints.Natural.Width)
        {
            hints = hints with { Natural = new SizeF64(needed, hints.Natural.Height) };
        }

        hints = hints.Inflate(new InsetsF64(0, 0, bars.Width, bars.Height));
        return new SizeHints
        {
            Min = new SizeF64(isHorizontal ? 0 : hints.Smallest.Width, isVertical ? TellsMinHeight ? hints.Min.Height : 0 : hints.Smallest.Height),
            Natural = hints.Natural,
            GrowX = hints.GrowX,
            GrowY = hints.GrowY,
            Baseline = hints.Baseline,
            ShrinkX = isHorizontal ? 1 : hints.ShrinkX,
            ShrinkY = isVertical ? 1 : hints.ShrinkY,
        };
    }

    /// <summary>For a renderer: gives the content and the bars their places.</summary>
    /// <param name="context">The context of <see cref="ControlRenderer{TControl}.Arrange"/>.</param>
    /// <param name="barSize">The same as for <see cref="MeasureContent"/>.</param>
    public void ArrangeContent(ArrangeContext context, double barSize)
    {
        var room = context.Bounds.Size;
        var (viewport, extent, bars) = (room, room, default(SizeF64));
        if (Children.Length > 0 && _content is not null)
        {
            var (isHorizontal, isVertical) = ((Directions & ScrollDirections.Horizontal) != 0, (Directions & ScrollDirections.Vertical) != 0);
            if (FixedExtent is { } all)
            {
                bars = FindBars(room, all, isHorizontal, isVertical, context.Round(barSize));
                viewport = new SizeF64(room.Width - bars.Width, room.Height - bars.Height);
                extent = new SizeF64(Math.Max(all.Width, viewport.Width), Math.Max(all.Height, viewport.Height));
                context.Arrange(_content, RectF64.FromSize(0, 0, viewport.Width, viewport.Height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
            }
            else
            {
                (viewport, extent, bars) = ArrangeMeasured(context, barSize, isHorizontal, isVertical);
            }
        }

        // As in each layout, the bar stands where a line ends.
        Viewport = new RectF64(new PointF64(IsRightToLeft ? room.Width - viewport.Width : 0, 0), viewport);
        Extent = extent;
        if (VerticalBar is { } vertical)
        {
            context.Arrange(vertical, bars.Width > 0 ? RectF64.FromSize(viewport.Width, 0, bars.Width, viewport.Height) : default, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }

        if (HorizontalBar is { } horizontal)
        {
            context.Arrange(horizontal, bars.Height > 0 ? RectF64.FromSize(0, viewport.Height, viewport.Width, bars.Height) : default, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetScrollViewer(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics) => semantics.Role = Role.ScrollArea;

    /// <inheritdoc/>
    protected override void OnAttached()
    {
        // The window thread has forgotten it, or never heard of it.
        _scroller = new Scroller(SystemWindow!, this);
        SystemWindow!.Queue.Enqueue(_scroller);
        _bars = SystemWindow.Queue.Add(AddBars);
    }

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        _scroller?.Dispose();
        _bars?.Dispose();
        (_scroller, _bars) = (null, null);
    }

    /// <inheritdoc/>
    protected internal override void OnReloaded(Visual old)
    {
        if (old is ScrollViewer { Offset: var offset } && offset != default && CanWriteOffset)
        {
            Offset = offset;
        }
    }

    /// <inheritdoc/>
    /// <remarks>The window thread scrolls itself. Here comes only what a visual in the content wanted to have and has not used.</remarks>
    protected internal override void OnPointerScrolled(ref PointerEvent e)
    {
        if ((e.Modifiers & ~KeyModifiers.Shift) == KeyModifiers.None)
        {
            var (x, y) = e.Modifiers == KeyModifiers.Shift && e.Scroll.X == 0 ? (e.Scroll.Y, 0) : (e.Scroll.X, e.Scroll.Y);
            
            // The small parts that fingers give are there at once, as in the window thread.
            e.IsHandled = TryScrollBy((IsRightToLeft ? -x : x) * Step, y * Step, e.Scroll.HasSteps ? ControlMotions.Scroll : Motion.None);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        if (!LeavesKeys)
        {
            ScrollWithKey(ref e);
        }
    }

    /// <summary>Scrolls with a key that somebody else has got.</summary>
    internal void ScrollWithKey(ref KeyEvent e)
    {
        if (e.Modifiers != KeyModifiers.None)
        {
            return;
        }

        var viewport = Bind.Viewport.Peek().Height;
        var page = Math.Max(viewport / 2, viewport - (StepsInCommon * Step));
        var toRight = Bind.IsRightToLeft.Peek() ? -Step : Step;
        e.IsHandled = e.Key switch
        {
            Key.Up => TryScrollBy(0, -Step),
            Key.Down => TryScrollBy(0, Step),
            Key.Left => TryScrollBy(-toRight, 0),
            Key.Right => TryScrollBy(toRight, 0),
            Key.PageUp => TryScrollBy(0, -page),
            Key.PageDown => TryScrollBy(0, page),
            Key.Home => TryScrollToEnd(double.NegativeInfinity),
            Key.End => TryScrollToEnd(double.PositiveInfinity),
            _ => false,
        };
    }

    /// <summary>
    /// Moves the numbers of all offsets because something has become larger or smaller before what the user sees. The user sees nothing of it, also while the content is on its way.
    /// </summary>
    /// <param name="by">How much wider and higher.</param>
    /// <param name="offset">Where the content goes now. When it was going to its start or its end, it still does.</param>
    internal void MoveOrigin(SizeF64 by, PointF64 offset)
    {
        var (old, next) = (Bind.Offset.Peek(), offset);
        _scroller?.MoveOrigin(by, old, next);
        if (_motion.Offset == old)
        {
            _motion.Offset = next;
        }

        Offset = next;
    }

    /// <summary>Gets the motion with which the content goes to an offset that nobody has heard of yet.</summary>
    internal Motion PeekMotion(PointF64 offset) => _motion.Offset == offset ? _motion.Motion : Motion.None;

    /// <summary>Gets the motion with which the content goes to an offset, once.</summary>
    internal Motion TakeMotion(PointF64 offset)
    {
        var motion = _motion.Offset == offset ? _motion.Motion : Motion.None;
        _motion = default;
        return motion;
    }

    /// <summary>Scrolls when there is something left in this direction. Otherwise a scroll viewer around this one can do it.</summary>
    internal bool TryScrollBy(double x, double y) => TryScrollBy(x, y, ControlMotions.Scroll);

    private bool TryScrollBy(double x, double y, Motion motion)
    {
        if (!CanWriteOffset)
        {
            return false;
        }

        var old = Bind.Offset.Peek();
        ScrollBy(x, y, motion);
        return Bind.Offset.Peek() != old;
    }

    /// <summary>What only scrolls to the side goes there.</summary>
    private bool TryScrollToEnd(double way) => PeekMaxOffset().Y > 0 ? TryScrollBy(0, way) : TryScrollBy(way, 0);

    private void AddBars()
    {
        var directions = Directions;
        if ((directions & ScrollDirections.Vertical) != 0 && VerticalBar is null)
        {
            AddChild(VerticalBar = new ScrollBar(this, isVertical: true));
        }

        if ((directions & ScrollDirections.Horizontal) != 0 && HorizontalBar is null)
        {
            AddChild(HorizontalBar = new ScrollBar(this, isVertical: false));
        }
    }

    /// <summary>Gets the largest offset without a dependency of the current run.</summary>
    internal PointF64 PeekMaxOffset()
    {
        using var untracked = Run.Untracked();
        return MaxOffset;
    }

    /// <summary>Gets whether nothing is below what a place shows. The largest offset is a difference, so its last bits can be others than those of the place.</summary>
    internal bool IsAtBottom(double offset) => FitsInto(PeekMaxOffset().Y, offset);

    /// <summary>Gives a content its place that says itself how large it is.</summary>
    private (SizeF64 Viewport, SizeF64 Extent, SizeF64 Bars) ArrangeMeasured(ArrangeContext context, double barSize, bool isHorizontal, bool isVertical)
    {
        var room = context.Bounds.Size;
        var natural = context.Measure(_content!, GetConstraints(new SizeF64(GetFirstWidth(room, isHorizontal, context.Round(barSize)), room.Height), isHorizontal, isVertical)).Natural;
        var bars = FindBars(room, GetSize(natural, GetWidthBeside(room, natural, isVertical, context.Round(barSize))), isHorizontal, isVertical, context.Round(barSize));
        var viewport = new SizeF64(room.Width - bars.Width, room.Height - bars.Height);
        if (bars != default && NeedsRoom(isHorizontal, isVertical))
        {
            natural = context.Measure(_content!, GetConstraints(viewport, isHorizontal, isVertical)).Natural;
        }

        natural = GetSize(natural, viewport.Width);
        var extent = new SizeF64(
            isHorizontal ? Math.Max(natural.Width, viewport.Width) : viewport.Width,
            isVertical ? Math.Max(natural.Height, viewport.Height) : viewport.Height);
        context.Arrange(_content!, RectF64.FromSize(0, 0, GetWidthAcross is null ? extent.Width : viewport.Width, extent.Height), HorizontalAlignment.Stretch, VerticalAlignment.Top);
        return (viewport, extent, bars);
    }

    private LayoutConstraints GetConstraints(SizeF64 room, bool isHorizontal, bool isVertical)
        => new(isHorizontal && GetWidthAcross is null ? double.PositiveInfinity : Math.Max(0, room.Width), isVertical ? double.PositiveInfinity : Math.Max(0, room.Height));

    /// <summary>Gets whether the size of the content depends on the room beside the bars.</summary>
    private bool NeedsRoom(bool isHorizontal, bool isVertical) => GetWidthAcross is not null || !(isHorizontal && isVertical);

    /// <summary>Gets the width beside the bar that the height of the content makes necessary.</summary>
    private static double GetWidthBeside(SizeF64 room, SizeF64 content, bool isVertical, double barSize) => room.Width - (isVertical && !FitsInto(content.Height, room.Height) ? Math.Min(barSize, room.Width) : 0);

    /// <summary>Gets the size of all that can be scrolled.</summary>
    /// <param name="content">The size that the content wants.</param>
    /// <param name="width">The width that it has.</param>
    private SizeF64 GetSize(SizeF64 content, double width) => GetWidthAcross is { } get ? new SizeF64(get(width), content.Height) : content;

    /// <summary>Gets the width for the first question to the content. When it is known to be much higher than the room, there is a bar in any case.</summary>
    private double GetFirstWidth(SizeF64 room, bool isHorizontal, double barSize)
        => (!isHorizontal || GetWidthAcross is not null) && KnownHeight > 2 * room.Height ? room.Width - Math.Min(barSize, room.Width) : room.Width;

    /// <summary>Finds the room for the bars. One of them can make the other one necessary.</summary>
    private static SizeF64 FindBars(SizeF64 room, SizeF64 content, bool isHorizontal, bool isVertical, double size)
    {
        var hasVertical = isVertical && !FitsInto(content.Height, room.Height);
        var hasHorizontal = isHorizontal && !FitsInto(content.Width, room.Width - (hasVertical ? size : 0));
        hasVertical |= hasHorizontal && isVertical && !FitsInto(content.Height, room.Height - size);
        return new SizeF64(hasVertical ? Math.Min(size, room.Width) : 0, hasHorizontal ? Math.Min(size, room.Height) : 0);
    }

    private static bool HasFocusable(Visual visual)
    {
        // Nothing in what is disabled can have the keyboard.
        if (!visual.IsVisible || !visual.IsEnabled)
        {
            return false;
        }

        if (visual is { IsFocusable: true, IsFocusStop: true, IsMadeByRenderer: false })
        {
            return true;
        }

        foreach (var child in visual.PlacedChildren)
        {
            if (HasFocusable(child))
            {
                return true;
            }
        }

        return false;
    }
}
