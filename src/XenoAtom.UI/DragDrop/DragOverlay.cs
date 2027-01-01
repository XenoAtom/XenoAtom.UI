// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.DragDrop;

/// <summary>
/// Lies above a window while the user drags something over it: the picture at the pointer, a mark on the target and on all others that would take it. After the end it stays until the picture has
/// gone to its place.
/// </summary>
internal partial class DragOverlay : Visual
{
    // Beside the pointer, so that the user sees where it drops.
    private const double Distance = 14;

    private readonly DragCard? _card;

    // The visual with a ground behind its content.
    private Visual? _ground;

    // Where the hand holds a row, and otherwise null.
    private readonly PointF64? _grip;

    /// <param name="data">What is dragged, or <see langword="null"/> when the system shows a picture of it.</param>
    /// <param name="grip">Where the hand holds the row that is dragged, or <see langword="null"/>.</param>
    public DragOverlay(DragData? data, PointF64? grip = null)
    {
        IsHitTestVisible = false;
        if (data is null)
        {
            return;
        }

        if (data is { Picture: null, Text: null, Rows: { } rows } && rows.CreatePicture() is { } row)
        {
            _card = new DragCard(row, rows.Count, rows.Size);
            _grip = grip is { } at ? new PointF64(at.X * _card.Zoom, at.Y) : null;
        }
        else
        {
            _card = new DragCard(data.Picture ?? CreateContent(data), data.Rows?.Count ?? 1, null);
        }

        AddChild(_card);
    }

    /// <summary>Gets whether it shows a picture of what is dragged, besides the mark.</summary>
    public bool HasPicture => _card is not null;

    /// <summary>Gets whether it marks the visual that takes it, and the others.</summary>
    private protected virtual bool HasMark => true;

    /// <summary>Gets or sets where the pointer is in the window.</summary>
    [Bindable]
    public partial PointF64 Place { get; set; }

    /// <summary>Gets where the picture is, so that it does not cover what somebody looks at now.</summary>
    [Bindable]
    private partial HeldPlace Held { get; set; }

    /// <summary>Gets where the picture goes at the end, or <see langword="null"/> while it is in the hand.</summary>
    [Bindable]
    private partial RectF64? Landing { get; set; }

    /// <summary>Gets who takes it now, or <see langword="null"/>.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial Visual? Target { get; private set; }

    /// <summary>Gets who knows it and has refused it, when nobody takes it.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial Visual? Refuser { get; private set; }

    /// <summary>Gets or sets all visuals of the window that would take it.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial IReadOnlyList<Visual> Offers { get; set; } = [];

    /// <summary>Gets the part of <see cref="Target"/> that is marked, or <see langword="null"/> for all of it.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial RectF64? Mark { get; private set; }

    /// <summary>Lets go of the picture of the app, which goes into another window, or into the next drag.</summary>
    public virtual void Clear()
    {
        _card?.Release();
        SetGround(null, DropStage.None, null);
        EndOffers();
    }

    private void SetGround(Visual? visual, DropStage stage, RectF64? mark)
    {
        if (!HasMark || visual is IDropWatcher)
        {
            visual = null;
        }

        if (_ground is { } last && !ReferenceEquals(last, visual))
        {
            (last.Input?.Drag as DragParts)?.SetGround(last, DropStage.None, null);
        }

        _ground = visual;
        if (visual?.Input?.Drag is DragParts parts)
        {
            parts.SetGround(visual, stage, mark);
        }
    }

    /// <summary>Nobody offers to take it any more.</summary>
    public void EndOffers()
    {
        foreach (var offer in Offers)
        {
            (offer as IDropWatcher)?.OnDrag(DropStage.None, null, null);
        }

        Offers = [];
    }

    /// <summary>The pointer is somewhere, and <see cref="Show"/> or <see cref="Refuse"/> has said over what. The picture follows at once. Only its way to the other side of the pointer takes time.</summary>
    /// <param name="place">The place in the window.</param>
    public void Follow(PointF64 place)
    {
        Place = place;
        if (_card is null)
        {
            return;
        }

        // A row in the hand would cover the row onto which it goes.
        var held = Bind.Mark.Peek() is null ? HeldPlace.InHand : HeldPlace.Below;
        var size = _card.Bind.Size.Peek();
        if ((Bind.Target.Peek() ?? Bind.Refuser.Peek()) is IDropWatcher watcher && RectF64.Intersect(watcher.FindWords().Inflate(4), GetBounds(place, size, held)) is { Width: > 0, Height: > 0 })
        {
            held = HeldPlace.Above;
        }

        var before = Bind.Held.Peek();
        if (held == before)
        {
            return;
        }

        Held = held;
        if (ControlMotions.Room is var motion && motion != Motion.None)
        {
            var (from, to) = (GetBounds(place, size, before), GetBounds(place, size, held));
            SystemWindow?.Motions.Get(_card, null).GlideFrom(new SizeF64(from.Left - to.Left, from.Top - to.Top), motion with { HasFirstStep = true });
        }
    }

    /// <summary>Gets where the picture is in the window while somebody drags it.</summary>
    private RectF64 GetBounds(PointF64 pointer, SizeF64 size, HeldPlace held)
    {
        if (_grip is { } grip && held == HeldPlace.InHand)
        {
            return RectF64.FromSize(pointer.X - grip.X, pointer.Y - grip.Y, size.Width, size.Height);
        }

        // On the other side where there is no room.
        var room = SystemWindow?.Bind.Size.Peek() ?? default;
        var left = IsRightToLeft ? pointer.X - Distance - size.Width : pointer.X + Distance;
        left = left + size.Width > room.Width ? pointer.X - Distance - size.Width : left < 0 ? pointer.X + Distance : left;
        var isAbove = held == HeldPlace.Above || pointer.Y + Distance + size.Height > room.Height;
        return RectF64.FromSize(left, isAbove ? pointer.Y - Distance - size.Height : pointer.Y + Distance, size.Width, size.Height);
    }

    /// <summary>Shows who takes it, or nobody.</summary>
    /// <param name="target">The visual that takes it.</param>
    /// <param name="mark">The part of it, or <see langword="null"/> for all of it.</param>
    /// <param name="effect">What a drop does.</param>
    public void Show(Visual? target, RectF64? mark, DropEffect effect)
    {
        (Target, Mark, Refuser) = (target, mark, null);
        SetGround(target, DropStage.Over, mark is { Width: > 0, Height: > 0 } ? mark : null);
        if (_card is not null)
        {
            (_card.Effect, _card.IsRefused, _card.Reason) = (effect, false, null);
        }
    }

    /// <summary>Shows who has refused it.</summary>
    public void Refuse(Visual refuser, string? reason)
    {
        (Target, Mark, Refuser) = (null, null, reason is null ? null : refuser);
        SetGround(Bind.Refuser.Peek(), DropStage.Refused, null);
        if (_card is not null)
        {
            (_card.Effect, _card.IsRefused, _card.Reason) = (DropEffect.None, true, refuser is IDropWatcher ? null : reason);
        }
    }

    /// <summary>The drag has ended. The picture leaves the hand and goes to a place in the window.</summary>
    /// <param name="place">The place.</param>
    /// <param name="motion">How long it takes.</param>
    public void Land(RectF64 place, Motion motion)
    {
        Show(null, null, DropEffect.None);
        EndOffers();
        _card!.Animation = motion with { HasFirstStep = true };
        Landing = place;
    }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(context.Constraints.MaxWidth, context.Constraints.MaxHeight));

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        if (_card is null)
        {
            return;
        }

        var (room, place) = (context.Bounds, Place);
        var size = context.Measure(_card, new LayoutConstraints(room.Width / 2, room.Height)).Natural;
        double left, top;
        if (Landing is { } landing)
        {
            // A small picture comes into the middle of a large place, and a row to where it begins.
            left = size.Width < landing.Width && _grip is null ? landing.Center.X - (size.Width / 2) : IsRightToLeft ? landing.Right - size.Width : landing.Left;
            top = landing.Center.Y - (size.Height / 2);
        }
        else
        {
            (left, top) = GetBounds(place, size, Held) is var bounds ? (bounds.Left, bounds.Top) : default;
        }

        // The place is one of the window, and the layout mirrors what it gets.
        context.Arrange(_card, RectF64.FromSize(IsRightToLeft ? room.Width - left - size.Width : left, top, size.Width, size.Height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
    }

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        if (HasMark)
        {
            DrawMarks(context);
        }

        base.OnRender(context);
    }

    private void DrawMarks(DrawContext context)
    {
        var (target, refuser, offers) = (Target, Refuser, Offers);
        for (var i = 0; i < offers.Count; i++)
        {
            if (!ReferenceEquals(offers[i], target) && !ReferenceEquals(offers[i], refuser) && !IsCovered(offers[i]) && Find(offers[i], null) is var (offer, offerRadius))
            {
                offers[i].Scope!.GetDropLook().DrawOffer(context, offer, offerRadius);
            }
        }

        if (refuser is not null && Find(refuser, null) is var (refusal, refusalRadius))
        {
            refuser.Scope!.GetDropLook().DrawRefusal(context, refusal, refusalRadius);
        }

        if (target is null)
        {
            return;
        }

        var look = target.Scope?.GetDropLook();
        if (Mark is { } mark && (mark.Width == 0 || mark.Height == 0))
        {
            if (Find(target, null) is var (whole, wholeRadius))
            {
                look?.DrawTarget(context, whole, wholeRadius);
            }

            if (Find(target, mark) is var (line, _))
            {
                look?.DrawBetween(context, new PointF64(target.IsRightToLeft ? line.Right : line.Left, line.Top), new PointF64(target.IsRightToLeft ? line.Left : line.Right, line.Bottom));
            }
        }
        else if (Find(target, Mark) is var (area, radius))
        {
            look?.DrawTarget(context, area, radius);
        }
    }

    /// <summary>Finds what can be seen of a visual, or of the plate that has nothing else.</summary>
    internal (RectF64 Area, double Radius)? Find(Visual visual, RectF64? mark)
    {
        if (!ReferenceEquals(visual.SystemWindow, SystemWindow) || visual.Scope is null || visual is IDropWatcher || !visual.IsEffectivelyVisible)
        {
            return null;
        }

        var (area, radius) = DragParts.GetFace(visual, mark);
        return GetSeenPart(visual, area) is { } seen ? (seen, radius) : null;
    }

    /// <summary>Gets whether another window in the same area lies over something of a visual. Its edge would be drawn over that window.</summary>
    internal static bool IsCovered(Visual visual)
    {
        for (var around = visual; around is not null; around = around.PlaceParent)
        {
            if (around is not WindowBorder border || GetSeenPart(visual, new RectF64(default, visual.Size)) is not { } seen)
            {
                continue;
            }

            var windows = border.Area.Windows;
            for (var i = windows.Count - 1; i >= 0 && !ReferenceEquals(windows[i].InnerPlace, border); i--)
            {
                if (windows[i].InnerPlace is WindowBorder { IsVisible: true } other && GetSeenPart(other, new RectF64(default, other.Size)) is { } cover && RectF64.Intersect(seen, cover) is { Width: > 0, Height: > 0 })
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Gets the part of a visual that the user can see, in the window. The run that asks hears when something scrolls or moves.</summary>
    private static RectF64? GetSeenPart(Visual target, RectF64 area)
    {
        for (var visual = target; visual is not null; visual = visual.PlaceParent)
        {
            if (visual is Layer { HasWindow: true })
            {
                // A window of its own lies over this one, and hides the marks.
                return null;
            }

            if (visual.ClipToBounds && !ReferenceEquals(visual, target))
            {
                if (Cut(area, new RectF64(default, visual.Size)) is not { } inside)
                {
                    return null;
                }

                area = inside;
            }

            var position = visual.Position;
            area = area.Offset(new SizeF64(position.X, position.Y));
            if (visual.ScrolledBy is { } scroller)
            {
                area = area.Offset(scroller.GetShift());
                if (Cut(area, scroller.Viewport) is not { } scrolled)
                {
                    return null;
                }

                area = scrolled;
            }
        }

        return area;
    }

    /// <summary>Cuts an area at a place. The line between two rows has no height, and one between two tiles no width: for <see cref="RectF64.Intersect"/> they are nothing.</summary>
    /// <returns>What is left, or <see langword="null"/>.</returns>
    private static RectF64? Cut(RectF64 area, RectF64 place)
    {
        var (left, top, right, bottom) = (Math.Max(area.Left, place.Left), Math.Max(area.Top, place.Top), Math.Min(area.Right, place.Right), Math.Min(area.Bottom, place.Bottom));
        return IsSeen(left, right, area.Width) && IsSeen(top, bottom, area.Height) ? new RectF64(left, top, right, bottom) : null;

        static bool IsSeen(double from, double to, double length) => length > 0 ? from < to : from <= to;
    }

    private Visual CreateContent(DragData data)
    {
        if (data.Text is { } text)
        {
            return Create(text);
        }

        if (data.Find<FileList>() is { } files)
        {
            return files.Count == 1 ? Create(VisibleText.Of(files[0].Name)) : new TextBlock(() => UIText.Fill(UIStrings.Of(this).GetFileCount(files.Count), files.Count, "N0")) { MaxWidth = 240 };
        }

        // Of a long text only the beginning says what it is.
        return Create(data.Find<string>() is { } content ? content.Trim() is { Length: > 80 } trimmed ? trimmed[..80] : content.Trim() : data.DefaultText ?? "");

        // Without words, a sign says that something is in the hand.
        static Visual Create(string text) => VisibleText.OfLines(text) is var line && string.IsNullOrWhiteSpace(line) ? new Icon(Icons.Layers) : new TextBlock(line) { MaxWidth = 240, MaxLines = 1 };
    }

    internal enum HeldPlace
    {
        /// <summary>A row is where the hand has taken it, and all else is <see cref="Below"/>.</summary>
        InHand,

        /// <summary>Below the pointer, at its side.</summary>
        Below,

        /// <summary>Above the pointer, at its side.</summary>
        Above,
    }
}
