// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace XenoAtom.UI;

public partial class Visual
{
    // Few visuals have effects, so the others do not even have a field for them.
    private static readonly ConditionalWeakTable<Visual, VisualEffects> s_effects = [];

    private bool _hasEffects;

    // Whether what is directly in this visual glides, comes and goes as a structure wants it: this one, or the one around it.
    private bool _movesChildren;

    // Whether something has sent this visual on a way, such as a list its rows.
    private bool _hasGlided;

    /// <summary>
    /// Gets or sets how this visual goes to another place that the layout gives it. By default it is there at once.
    /// </summary>
    /// <remarks>
    /// When the visual becomes larger, it shows more and more of its new picture, so a text never stretches. When it becomes smaller, it is so at once.
    ///
    /// Only the picture takes time. In a <see cref="Controls.ForEach{T, TKey}"/> each row glides too.
    /// <see cref="Position"/> is the new place at once, and the pointer finds the visual where it is seen. When the size of the window changes, the visual
    /// follows without a motion.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public Motion Animation
    {
        get => GetEffects().Animation;
        set
        {
            GetEffects().Animation = value;
            MoveRows();
        }
    }

    /// <summary>
    /// Gets or sets how visible this visual and everything in it is, from 0 to 1. By default 1. It fades as one picture, so its parts do not show through each other. With 0
    /// it is not seen, but it keeps its room and still gets the pointer: see <see cref="IsVisible"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public double Opacity
    {
        get => GetEffects().Opacity;
        set => GetEffects().Opacity = value;
    }

    /// <summary>Gets the effects, or <see langword="null"/> when nobody has asked for them.</summary>
    internal VisualEffects? Effects => _hasEffects && s_effects.TryGetValue(this, out var effects) ? effects : null;

    /// <summary>Gets the effects, and creates them when there are none.</summary>
    internal VisualEffects GetEffects()
    {
        VerifyAccess();
        if (Effects is { } effects)
        {
            return effects;
        }

        effects = new VisualEffects();
        s_effects.Add(this, effects);
        _hasEffects = true;

        // Nobody could read them until now. The visual around says where this one is.
        PlaceParent?.Group?.Invalidate();
        return effects;
    }

    /// <summary>Gets what scrolls the content of this visual, or <see langword="null"/>.</summary>
    internal virtual Scroller? Scroller => null;

    /// <summary>Gets what scrolls this visual, or <see langword="null"/> when it does not go with a scroll viewer.</summary>
    internal ScrollLink? ScrolledBy => PlaceParent?.Scroller is { } scroller && ReferenceEquals(scroller.Content, this) ? new ScrollLink(scroller, scroller.ContentFactor, null) : FollowedScroll;

    /// <summary>Gets what scrolls this visual although it is not the content of the scroll viewer.</summary>
    internal virtual ScrollLink? FollowedScroll => null;

    /// <summary>Gets whether this visual is a group of its own in a scene, because it can move or fade.</summary>
    /// <param name="owner">The structure that decides how it comes and goes, or <see langword="null"/>.</param>
    internal bool HasMover(out Visual? owner)
    {
        owner = PlaceParent is { _movesChildren: true } parent ? (parent.HasContentOnly ? parent : parent.Parent) : null;
        return _hasEffects || owner is not null || ScrolledBy is not null || _hasGlided;
    }

    /// <summary>Gets what sends this visual on a way to its place. From now on it is a group of its own in the scene.</summary>
    internal Mover StartGlide()
    {
        KeepReadyToGlide();
        SystemWindow!.InvalidateScene();

        // Something else can have effects for it already.
        HasMover(out var owner);
        return SystemWindow.Motions.Get(this, owner);
    }

    /// <summary>Makes this visual a group of its own already now, so that something in it can leave while it glides.</summary>
    internal void KeepReadyToGlide()
    {
        if (!_hasGlided)
        {
            _hasGlided = true;
            PlaceParent?.Group?.Invalidate();
        }
    }

    /// <summary>This visual shows something else, which is at its place at once. So it needs nothing any more that lets it glide.</summary>
    internal void EndGlide()
    {
        if (_hasGlided)
        {
            _hasGlided = false;
            PlaceParent?.Group?.Invalidate();
        }
    }

    /// <summary>Gets how long the transition of what is in this visual takes, when the times come from <see cref="Application.Motions"/>.</summary>
    internal virtual (Motion Coming, Motion Leaving)? GetControlTransition(MotionSettings motions) => null;

    /// <summary>For a list: lets its rows glide too.</summary>
    private protected virtual void MoveRows()
    {
    }

    /// <summary>Says that what is directly in this visual can move.</summary>
    internal void MoveChildren()
    {
        if (!_movesChildren)
        {
            _movesChildren = true;
            Group?.Invalidate();
        }
    }

    /// <summary>
    /// Scrolls all that is around this visual as far as necessary, until the user can see it with some room around it. It happens after the next layout, so a
    /// visual that was just added is found. The content is there at once, or after <see cref="MotionSettings.Scroll"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void ScrollIntoView() => ScrollLater(null);

    /// <summary>Scrolls all that is around this visual as far as necessary, until the user can see it with some room around it.</summary>
    /// <param name="motion">How long it takes.</param>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void ScrollIntoView(Motion motion) => ScrollLater(motion);

    /// <summary>Gets how much of the viewport something covers that stays at its top, when a child is there. It is minus infinity for a child that is the one that stays, and is seen already.</summary>
    internal virtual double GetCovered(Visual child) => 0;

    /// <summary>Called on the content of a scroll viewer that scrolls to a child, or to something in it, because somebody asked to see it.</summary>
    internal virtual void OnChildShown(Visual child)
    {
    }

    private void ScrollLater(Motion? motion)
    {
        VerifyAccess();
        for (var visual = this; visual is not null; visual = visual.PlaceParent)
        {
            if (visual.ScrolledBy is not null || visual.PlaceParent is { CanBringIntoView: true })
            {
                SystemWindow!.ScrollLater(this, motion);
                return;
            }
        }
    }

    /// <summary>Gets how long what a control does by itself takes. Out of a window it takes no time.</summary>
    internal MotionSettings ControlMotions => SystemWindow?.Application?.ControlMotions ?? MotionSettings.None;

    /// <summary>
    /// Gets whether no scroll viewer around this visual hides it, now or on the way to where its content goes. The window can still be behind another one, and the visual behind something else.
    /// </summary>
    internal bool CanBeSeen()
    {
        if (SystemWindow is not { } window || !IsEffectivelyVisible)
        {
            return false;
        }

        // Something without a size can get one when it runs, so it counts as long as its place can be seen.
        var bounds = new RectF64(default, Bind.Size.Peek());
        for (var visual = this; visual is not null; visual = visual.PlaceParent)
        {
            if (window.Motions.Find(visual.Number) is { } mover)
            {
                bounds = Union(bounds, mover.Move(bounds));
            }

            var position = visual.Bind.Position.Peek();
            bounds = bounds.Offset(new SizeF64(position.X, position.Y));
            if (visual.ScrolledBy is { } scroller)
            {
                var viewport = scroller.Viewport;
                bounds = Union(bounds.Offset(scroller.PeekShift()), bounds.Offset(scroller.GetShift(scroller.Scroller.GetOffsetOnWay())));
                bounds = new RectF64(Math.Max(bounds.Left, viewport.Left), Math.Max(bounds.Top, viewport.Top), Math.Min(bounds.Right, viewport.Right), Math.Min(bounds.Bottom, viewport.Bottom));
                if (bounds.Right < bounds.Left || bounds.Bottom < bounds.Top)
                {
                    return false;
                }
            }
        }

        return true;

        static RectF64 Union(RectF64 a, RectF64 b) => new(Math.Min(a.Left, b.Left), Math.Min(a.Top, b.Top), Math.Max(a.Right, b.Right), Math.Max(a.Bottom, b.Bottom));
    }

    /// <summary>Gets where something in this visual is in the layout, from the place in the window where the user sees and points at it. While the visual is on its way, these are two places.</summary>
    /// <param name="seen">The place in the window, such as that of the pointer.</param>
    /// <returns>The place in the window when nothing moves.</returns>
    internal PointF64 ToLayout(PointF64 seen)
    {
        if (SystemWindow is not { Motions.IsEmpty: false })
        {
            return seen;
        }

        var (bounds, origin, size) = (GetSeenBounds(), GetPositionInWindow(), Bind.Size.Peek());
        return new PointF64(
            origin.X + ((seen.X - bounds.Left) * (bounds.Width > 0 ? size.Width / bounds.Width : 1)),
            origin.Y + ((seen.Y - bounds.Top) * (bounds.Height > 0 ? size.Height / bounds.Height : 1)));
    }

    /// <summary>Gets where this visual is in the last frame that the user has seen. Something that moves is not at its place in the layout yet.</summary>
    /// <param name="isScrolled">Whether each scroll counts as arrived. Who scrolls and asks in the same turn wants this.</param>
    internal RectF64 GetSeenBounds(bool isScrolled = false)
    {
        if (SystemWindow is not { Motions: { IsEmpty: false } motions })
        {
            return new RectF64(GetPositionInWindow(), Size);
        }

        motions.LookAt(this);
        var bounds = new RectF64(default, Bind.Size.Peek());
        for (var visual = this; visual is not null; visual = visual.PlaceParent)
        {
            if (visual is Layer layer)
            {
                // It goes with its anchor.
                bounds = bounds.Offset(layer.GetSeenShift(motions.Clock));
            }

            bounds = motions.Find(visual.Number)?.Move(bounds) ?? bounds;
            var position = visual.Bind.Position.Peek();
            var shift = (isScrolled ? visual.ScrolledBy?.PeekShift() : visual.ScrolledBy?.GetSeenShift(motions.Clock)) ?? default;
            bounds = bounds.Offset(new SizeF64(position.X + shift.Width, position.Y + shift.Height));
        }

        return bounds;
    }
}
