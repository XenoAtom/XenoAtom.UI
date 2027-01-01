// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Helpers;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI;

/// <summary>
/// Remembers where a visual with effects is, and brings it into the scenes. It reads the effects itself, so a visual that fades is not recorded again. Only
/// the UI thread uses it.
/// </summary>
internal sealed class Mover(Window window, Visual visual) : Run, IVisualRun
{
    private readonly WindowMotions _motions = window.Motions;
    private VisualEffects? _effects;

    // What decides how the visual comes and goes: a structure around it, or the layer itself.
    private Visual? _owner;
    private MovingPlace _place = new(default);
    private Motion _animation;
    private double _opacity = 1;
    private double _speed = 1;
    private Transition _transition;
    private Motion _coming;
    private Motion _leaving;

    // The last scene that it was in, the one around it there, and its group. A place in another group cannot be compared.
    private long _scene = -1;
    private ViewMotions? _view;
    private Mover? _around;
    private int _group;
    private MovingPlace? _last;

    // How a docking area shows it, and from which corner it grows: from its own one when it is or was a small picture.
    private VisualFrame? _frame;
    private bool _isFromCorner;

    // How far above its place it is now, or that it has just come, when something sends it to its place. It can have had another height there.
    private (SizeF64 Shift, bool IsComing, double Height, Motion Motion)? _glide;

    // How long the next change of the place takes, when it is not as always.
    private Motion? _once;

    public Visual Visual => visual;

    public override int Order => Phase.Record.GetOrder(visual.Depth);

    public override bool IsPure => true;

    /// <summary>Gets whether it was not in the scene before. What is in it is simply there then.</summary>
    public bool IsNew { get; private set; }

    /// <summary>Gets whether it was in a scene already.</summary>
    public bool HasPlace => _scene != -1;

    /// <summary>Gets whether the visual opens or closes at the moment.</summary>
    public bool IsOpening => HasPlace && !_place.Bottom.HasEnded(_motions.Clock);

    /// <summary>Gets what has left and is still seen in this one, or <see langword="null"/>.</summary>
    public List<LeavingPicture>? Leaving { get; private set; }

    public override string ToString() => $"Effects of {visual}";

    /// <summary>Says where the effects come from.</summary>
    /// <param name="effects">Those of the visual, or <see langword="null"/>.</param>
    /// <param name="owner">What decides how the visual comes and goes, or <see langword="null"/>.</param>
    public void SetSources(VisualEffects? effects, Visual? owner)
    {
        if (!ReferenceEquals(_effects, effects) || !ReferenceEquals(_owner, owner))
        {
            (_effects, _owner) = (effects, owner);
            Invalidate();
        }
    }

    /// <summary>Begins the group of the visual in a scene.</summary>
    /// <param name="scene">The scene.</param>
    /// <param name="offset">The place that the layout gives, in the group around.</param>
    /// <param name="around">The one with effects around this one, or <see langword="null"/>.</param>
    public void BeginGroup(Scene scene, PointF64 offset, Mover? around)
    {
        if (_motions.IsComposing)
        {
            Move(offset, around);
            (_view, _scene, _around, _group) = (_motions.View, _motions.Scenes.Last, around, scene.Groups.Length);
        }

        var size = visual.Bind.Size.Peek();
        var group = new SceneGroup { Number = visual.Number, Offset = offset, Opacity = _opacity, Origin = _isFromCorner ? default : new PointF64(size.Width / 2, size.Height / 2) };
        if (visual.ScrolledBy is { } link)
        {
            ref readonly var scroll = ref link.Scroller.Scroll;
            group.ScrollFactor = new SizeF64(scroll.IsRightToLeft ? link.Factor.Width : -link.Factor.Width, -link.Factor.Height);
            group.IsScrolled = link.IsContent;

            // What only goes with it comes after the content.
            group.Scroll = link.IsContent ? scene.AddScroll(scroll with { IsEnabled = scroll.IsEnabled && window.CanScroll(visual) }) : scene.FindScroll(scroll.Number);
        }

        scene.BeginGroup(group);
        _place.AddTo(scene, _motions.Clock, hasEdges: _frame?.Surface is not null, isSmall: _frame is { Zoom: not 1 });
        if (_frame?.Surface is { } surface)
        {
            scene.AddFrame(surface, _frame.IsCut);
        }

        LeavingPicture.HandBack(_motions, Leaving);
        LeavingPicture.AddTo(scene, Leaving);
    }

    /// <summary>Says where the last picture of the visual is seen, before the visual comes back into a scene.</summary>
    public void ComeBackFrom(in MovingPlace place) => _last = place;

    /// <summary>Lets the visual go once from another place to the one that the layout gives it.</summary>
    /// <param name="shift">How far below its place the user has seen it.</param>
    /// <param name="motion">How long it takes.</param>
    public void GlideFrom(double shift, Motion motion) => GlideFrom(new SizeF64(0, shift), motion);

    /// <inheritdoc cref="GlideFrom(double, Motion)"/>
    /// <param name="shift">How far from its place the user has seen it.</param>
    /// <param name="motion">How long it takes.</param>
    public void GlideFrom(SizeF64 shift, Motion motion) => _glide = (shift, false, double.NaN, motion);

    /// <summary>Lets the visual glide to the place that the next layout gives it. After that it is at each new place at once again.</summary>
    /// <param name="motion">How long it takes.</param>
    public void GlideOnce(Motion motion) => _once = motion;

    /// <summary>Lets the visual come at its place.</summary>
    /// <param name="motion">How long it takes.</param>
    public void Come(Motion motion) => _glide = (default, true, double.NaN, motion);

    /// <summary>Lets the visual go from another place, and be seen up to an edge that goes from its old height to its new one.</summary>
    /// <param name="shift">How far below its place the user has seen it.</param>
    /// <param name="height">The height that it had, or <see cref="double.NaN"/> when it is the same.</param>
    /// <param name="motion">How long it takes.</param>
    public void MakeRoom(double shift, double height, Motion motion) => _glide = (new SizeF64(0, shift), false, height, motion);

    /// <summary>Gets where something in the visual is seen, when nothing around the visual moves.</summary>
    /// <param name="bounds">The place in the visual.</param>
    /// <returns>The place where it is while the visual is on its way.</returns>
    public RectF64 Move(RectF64 bounds)
    {
        var clock = _motions.Clock;
        var size = visual.Bind.Size.Peek();
        var scale = _place.Scale.GetPoint(clock).Position;
        var origin = _isFromCorner ? default : new PointF64(size.Width / 2, size.Height / 2);
        var x = _place.X.GetPoint(clock).Position - _place.X.Curve.Target + (origin.X * (1 - scale));
        var y = _place.Y.GetPoint(clock).Position - _place.Y.Curve.Target + (origin.Y * (1 - scale));
        return new RectF64((bounds.Left * scale) + x, (bounds.Top * scale) + y, (bounds.Right * scale) + x, (bounds.Bottom * scale) + y);
    }

    /// <summary>The visual shows something else. Where it was says nothing about this.</summary>
    public void Renew()
    {
        (_place, _last, _isFromCorner) = (new MovingPlace(default), null, false);
        FieldHelper.Clear(ref _glide);
        FieldHelper.Clear(ref _once);
        (_scene, _view, _around, _group, IsNew) = (-1, null, null, 0, false);
        Leaving = null;
    }

    /// <summary>The visual leaves the window. Its last picture stays until it is gone, unless the user has not seen it.</summary>
    public void Leave()
    {
        if (IsInvalid && _owner is not null && window.Application is not null)
        {
            // The app can have other settings since a moment.
            using var untracked = Untracked();
            ReadEffects();
        }

        if (_owner is null || _transition == Transition.None || _leaving == Motion.None || _view is null || _scene != _view.Scenes.Last || _around is { IsDisposed: true })
        {
            return;
        }

        var (place, group, transition) = (_place, _group, _transition);
        var edges = new SizeF64(double.NaN, double.NaN);
        var layer = visual as Layer;
        if (layer is not null)
        {
            // Its anchor can still be on its way, or gone. The last picture stays where the user sees it.
            _view.Refresh();
            var shift = layer.GetSeenShift(_view.Clock);
            place.X.MoveTo(place.X.Curve.Target + shift.Width);
            place.Y.MoveTo(place.Y.Curve.Target + shift.Height);
            if (transition.IsOfLayer)
            {
                if (layer.IsModal)
                {
                    // The content has gone, and only what was behind it gets its light back.
                    group = _view.LastScene!.FindPart(group, Layer.ScrimPart);
                    if (group < 0 || _motions.FindPart(layer.Number, Layer.ScrimPart) is not { } scrim)
                    {
                        return;
                    }

                    transition = Transition.Fade;
                    place = scrim.Place;
                    place.Fade = new MovingValue(Math.Min(place.Fade.GetPoint(_view.Clock).Position, 1 - WindowMotions.FirstStep));
                }
                else if (!layer.TryGetClosing(ref place, _view.Clock, out edges, out transition))
                {
                    return;
                }
            }
        }

        var picture = new LeavingPicture(_motions, visual.Number, _scene, group, place, transition, _leaving, _speed) { Edges = edges, Layer = _transition.IsOfLayer ? layer : null };
        if (_around is null)
        {
            _view.Leaving.Add(picture);
        }
        else
        {
            (_around.Leaving ??= []).Add(picture);
        }

        window.InvalidateScene();
    }

    protected override void Execute()
    {
        // What nobody sees does not have to be up to date.
        if (!visual.IsEffectivelyVisible)
        {
            return;
        }

        ReadEffects();
        window.InvalidateScene();
    }

    private void ReadEffects()
    {
        var opacity = _effects?.Opacity ?? 1;
        _opacity = (double.IsNaN(opacity) ? 1 : Math.Clamp(opacity, 0, 1)) * (_effects?.IsLifted == true ? VisualEffects.LiftedOpacity : 1);
        _animation = _effects?.Animation ?? default;
        _frame = _effects?.Frame;
        var application = window.Application!;
        _speed = application.MotionSpeed;
        if (_owner?.Effects is { } owner)
        {
            (_transition, _coming, _leaving) = (owner.Transition, owner.Coming, owner.Leaving);
            if (_owner.GetControlTransition(application.ControlMotions) is { } times)
            {
                (_coming, _leaving) = times;
                _transition = _coming == Motion.None && _leaving == Motion.None ? Transition.None : _transition;
            }

            if (application.IsStill)
            {
                _transition = Transition.None;
            }

            if (_animation == Motion.None && !ReferenceEquals(_owner, visual.Parent) && !ReferenceEquals(_owner, visual))
            {
                // A row glides with the motion of its list.
                _animation = owner.Animation;
            }
        }
    }

    protected override void OnInvalidated(in RunInvalidation invalidation) => window.Queue.Enqueue(this, invalidation);

    private void Move(PointF64 offset, Mover? around)
    {
        var animation = _once ?? _animation;
        FieldHelper.Clear(ref _once);
        IsNew = _scene != _motions.Scenes.Before || _motions.HasNoWays || !ReferenceEquals(_around, around);

        // A layer fills the window, and only a part of it is seen.
        var size = _transition.IsOfLayer ? ((Layer)visual).GetExtent() : visual.Bind.Size.Peek();
        var zoom = _frame?.Zoom ?? 1;
        if (_frame is not null)
        {
            _isFromCorner |= zoom != 1;
        }

        var edges = (Right: new MovingValue(size.Width), Bottom: new MovingValue(size.Height));
        if (_effects?.Flight is { } flight)
        {
            _effects.Flight = null;
            if (!_motions.HasNoWays && !_motions.IsResized && !_motions.IsReduced)
            {
                var (origin, from) = (around?.Visual.GetPositionInWindow() ?? default, flight.From);
                _isFromCorner = true;
                _place = new MovingPlace(new PointF64(from.Left - origin.X, from.Top - origin.Y))
                {
                    Scale = new MovingValue(flight.Zoom), Right = new MovingValue(from.Width / flight.Zoom), Bottom = new MovingValue(from.Height / flight.Zoom),
                };
                _motions.Go(ref _place, offset, flight.Motion, _speed);
                _motions.Grow(ref _place.Scale, zoom, flight.Motion, _speed);
                _motions.Resize(ref _place, size, flight.Motion, _speed);
                return;
            }
        }

        if (_glide is var (shift, isComing, height, motion))
        {
            FieldHelper.Clear(ref _glide);
            if (!_motions.HasNoWays && !_motions.IsResized)
            {
                var bottom = _place.Bottom;
                _place = IsNew ? new MovingPlace(offset) : _place;
                (_place.Right, _place.Bottom) = edges;
                if (!double.IsNaN(height) && !_motions.IsReduced)
                {
                    // One that is still on its way goes on from what is seen.
                    _place.Bottom = IsNew || bottom.HasEnded(_motions.Clock) ? new MovingValue(height) : bottom;
                    _motions.MoveEdge(ref _place.Bottom, size.Height, motion, _speed);
                }

                var (across, down) = _motions.IsReduced ? default : (shift.Width, shift.Height);
                if (across != 0)
                {
                    _place.X.MoveTo(offset.X + across);
                }

                _place.Y.MoveTo(offset.Y + down);
                _place.Fade = isComing ? new MovingValue(0) : _place.Fade;
                _motions.Go(ref _place, offset, motion, _speed);
                _motions.Fade(ref _place.Fade, 1, motion, _speed);
                return;
            }
        }

        if (!IsNew)
        {
            if (_motions.IsResized)
            {
                // What the hand does with the edge of the window has no motion. A way that has not ended goes along, and with it the edge up to which something is seen.
                _place.X.MoveTo(offset.X);
                _place.Y.MoveTo(offset.Y);
                _place.Right.MoveTo(size.Width);
                _place.Bottom.MoveTo(size.Height);
            }
            else if (_motions.IsReduced)
            {
                // Something can have started before the user wanted less.
                (_place.X, _place.Y, _place.Scale) = (new MovingValue(offset.X), new MovingValue(offset.Y), new MovingValue(zoom));
                (_place.Right, _place.Bottom) = edges;
            }
            else
            {
                _motions.Go(ref _place, offset, animation, _speed);
                if (_frame is null)
                {
                    _motions.Reveal(ref _place, size, animation, _speed);
                }
                else
                {
                    _motions.Resize(ref _place, size, animation, _speed);
                    _motions.Grow(ref _place.Scale, zoom, animation, _speed);
                }
            }

            return;
        }

        var last = _last;
        (_last, _place) = (null, new MovingPlace(offset) { Right = edges.Right, Bottom = edges.Bottom, Scale = new MovingValue(zoom) });
        if (_owner is null || _transition == Transition.None || _motions.HasNoWays || around is { IsNew: true })
        {
            return;
        }

        if (last is { } seen)
        {
            _place = seen;
            if (_transition.IsOfLayer)
            {
                _motions.MoveEdge(ref _place.Right, size.Width, _coming, _speed);
                _motions.MoveEdge(ref _place.Bottom, size.Height, _coming, _speed);
            }
            else
            {
                (_place.Right, _place.Bottom) = edges;
            }
        }
        else
        {
            _place.Start(offset, _motions.Choose(_transition.IsOfLayer ? ((Layer)visual).GetOpening() : _transition));
        }

        _motions.Go(ref _place, offset, _coming, _speed);
        _motions.Fade(ref _place.Fade, 1, _coming, _speed);
        _motions.Grow(ref _place.Scale, 1, _coming, _speed);
    }
}
