// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI;

/// <summary>
/// How a layer of a control comes and goes. What is in it is opaque and complete from the first frame on, because nobody can read two texts over each other. So it only moves: it comes a short
/// way from what it stands at, and goes back behind it. Only the <see cref="Scrim"/> fades.
/// </summary>
internal sealed partial class Layer
{
    /// <summary>The part of the scene with the <see cref="Scrim"/>, which stays for a moment when the content has gone.</summary>
    internal const int ScrimPart = 1;

    // A user sees that it comes from there, and it is hardly away from its place.
    private const double WayFromAnchor = 6;
    private const double StartScale = .96;

    // Where the layout has put the content: at a side of this place, over it, or in the middle of the window.
    private PointF64 _origin;
    private PopupSide _seenSide = PopupSide.Over;

    /// <summary>Gets whether it comes and goes like all that controls open, in the times of <see cref="Application.Motions"/> at that moment.</summary>
    public bool IsOfControl
    {
        get;
        init
        {
            field = value;

            // Each layer has its own way, see GetOpening. This only says that there is one.
            SetTransition(Transition.None with { IsOfLayer = value }, default, default);
        }
    }

    /// <summary>Gets what floats in it.</summary>
    public FloatKind Kind { get; init; }

    /// <summary>Gets what something in the middle of the window grows from.</summary>
    public Visual? GrowsFrom
    {
        get;
        init
        {
            field = value;
            if (value is { SystemWindow: { } window })
            {
                var place = value.GetPositionInWindow();

                // What is scrolled away is outside of the window.
                _origin = new PointF64(Math.Clamp(place.X + (value.Size.Width / 2), 0, window.Size.Width), Math.Clamp(place.Y + (value.Size.Height / 2), 0, window.Size.Height));
            }
        }
    }

    /// <summary>Says how the layer comes and goes, before it opens. Its <see cref="Scrim"/> moves with it, and has room for a tenth of the window.</summary>
    public void SetTransition(Transition transition, Motion coming, Motion leaving)
    {
        var effects = GetEffects();
        (effects.Transition, effects.Coming, effects.Leaving) = (transition, coming, leaving);
    }

    internal override (Motion Coming, Motion Leaving)? GetControlTransition(MotionSettings motions)
        => IsOfControl ? (IsModal ? motions.Dialog : motions.Open, motions.Close) : null;

    /// <summary>Gets up to where there is something of the content and its shadow in the layer.</summary>
    internal SizeF64 GetExtent()
    {
        var (position, size) = (Frame.Bind.Position.Peek(), Frame.Bind.Size.Peek());
        return new SizeF64(position.X + size.Width, position.Y + size.Height);
    }

    /// <summary>Gets from where the layer comes.</summary>
    internal Transition GetOpening()
    {
        switch (_seenSide)
        {
            case PopupSide.Bottom:
                return Transition.Slide(0, -WayFromAnchor);
            case PopupSide.Top:
                return Transition.Slide(0, WayFromAnchor);
            case PopupSide.Right:
                return Transition.Slide(-WayFromAnchor, 0);
            case PopupSide.Left:
                return Transition.Slide(WayFromAnchor, 0);
            default:
                // The picture grows around the middle of the layer, and slides so that the place from which it comes stands still. In a window of its own it is at the corner there.
                var corner = HasWindow ? Frame.GetPositionInWindow() : default;
                var way = new SizeF64((_origin.X - corner.X - (Size.Width / 2)) * (1 - StartScale), (_origin.Y - corner.Y - (Size.Height / 2)) * (1 - StartScale));
                return Transition.Grow(StartScale).And(Transition.Slide(way.Width, way.Height));
        }
    }

    /// <summary>Prepares the last picture of the layer. It goes back behind what it stands at, so what is below it can be read again at once.</summary>
    /// <param name="place">Where the user sees the layer. It gets the first step of the way.</param>
    /// <param name="clock">The time of the last frame.</param>
    /// <param name="edges">Gets up to where it is seen at the end, or not a number for an edge that stays.</param>
    /// <param name="transition">Gets the way.</param>
    /// <returns>Whether there is a last picture. Otherwise the layer is gone at once.</returns>
    internal bool TryGetClosing(ref MovingPlace place, MotionClock clock, out SizeF64 edges, out Transition transition)
    {
        var content = new RectF64(Content.GetPositionInWindow(), Content.Size);
        edges = new SizeF64(double.NaN, double.NaN);
        switch (_seenSide)
        {
            case PopupSide.Bottom or PopupSide.Top:
                edges = new SizeF64(double.NaN, content.Top);
                place.Bottom = Cut(place.Bottom, content.Top, content.Height);
                transition = Transition.Slide(0, _seenSide == PopupSide.Top ? Push(ref place.Y, content.Height) : 0);
                return true;
            case PopupSide.Right or PopupSide.Left:
                edges = new SizeF64(content.Left, double.NaN);
                place.Right = Cut(place.Right, content.Left, content.Width);
                transition = Transition.Slide(_seenSide == PopupSide.Left ? Push(ref place.X, content.Width) : 0, 0);
                return true;
            default:
                transition = Transition.None;
                return false;
        }

        // Without a first step the frame after the action would show nothing of it.
        MovingValue Cut(in MovingValue edge, double start, double length) => new(Math.Min(edge.GetPoint(clock).Position, start + (length * (1 - WindowMotions.FirstStep))));

        double Push(ref MovingValue value, double length)
        {
            var (now, target) = (value.GetPoint(clock).Position, value.Curve.Target);
            value = new MovingValue(Math.Max(now, target + (length * WindowMotions.FirstStep)));
            return target + length - value.Curve.Target;
        }
    }

    /// <summary>
    /// Gets whether a layer that opens stands where this one has stood, so that it goes on from there. A menu does not go on from the tooltip of its button: that is smaller, and would cut it off.
    /// </summary>
    internal bool IsAgain(Layer layer) => layer is { IsOfControl: true, IsModal: false, Anchor: not null } && !IsModal
        && layer.Kind == Kind && ReferenceEquals(layer.Anchor, Anchor) && layer.AnchorPoint == AnchorPoint && layer._seenSide == _seenSide;

    private void SetSeenSide(RectF64 place, RectF64 anchor)
    {
        _origin = new PointF64(anchor.Left + (anchor.Width / 2), anchor.Top + (anchor.Height / 2));
        _seenSide = Side switch
        {
            PopupSide.Over => PopupSide.Over,
            PopupSide.Top or PopupSide.Bottom => place.Top + place.Bottom < anchor.Top + anchor.Bottom ? PopupSide.Top : PopupSide.Bottom,
            _ => place.Left + place.Right < anchor.Left + anchor.Right ? PopupSide.Left : PopupSide.Right,
        };
    }
}
