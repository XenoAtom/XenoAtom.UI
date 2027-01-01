// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI;

/// <summary>Remembers where a part of a visual is, such as the thumb of a switch.</summary>
internal sealed class MovingPart(WindowMotions motions, int number, int part, MovingPart? next)
{
    // From less than this a mark seems to fly in.
    private const double StartScale = .5;

    private MovingPlace _place = new(default);
    private PointF64 _target;
    private (PointF64 Place, SizeF64 Room)? _start;
    private Motion _motion;
    private double _speed = 1;
    private long _scene = -1;

    // Whether it follows a value that comes in steps, and when the last step came since it was at its place at once.
    private bool _isEven;
    private TimeSpan? _lastStep;

    // What decides, beside the value, where it is, and whether this is something else than in the scene before.
    private (SizeF64 Size, bool IsRightToLeft, ControlRenderer? Renderer, PointF64 Center, double Radius) _shape;
    private bool _hasNewShape;
    private bool _comes;
    private bool _fadesIn;
    private MovingPlace? _last;

    public int Part => part;

    /// <summary>Gets another part of the same visual.</summary>
    public MovingPart? Next => next;

    /// <summary>Sets where it is from now on. A sector is something else with another center or radius: its sides are lengths on its edge.</summary>
    public void SetTarget(PointF64 target, Motion motion, double speed, bool isEven, Visual visual, (PointF64 Place, SizeF64 Room)? start, PointF64 center, double radius)
    {
        (_target, _motion, _speed, _isEven, _start) = (target, motion, speed, isEven, start);

        // Only what follows a value reads more, because the picture is made again for each change of what is read here.
        var shape = isEven
            ? (visual.Size, visual.IsRightToLeft, visual is Control control ? visual.Scope!.GetRenderer(control) : null, center, radius)
            : (default, visual.Bind.IsRightToLeft.Peek(), null, center, radius);
        _hasNewShape |= shape != _shape;
        _shape = shape;
    }

    /// <summary>Gets whether it grows, or will in the next scene.</summary>
    public bool IsComing => _comes || !_place.Scale.HasEnded(motions.Clock);

    /// <summary>Lets it grow to its size once, where it is.</summary>
    public void Come(Motion motion, double speed) => (_motion, _speed, _target, _comes) = (motion, speed, default, true);

    /// <summary>Gets whether it was in no scene yet.</summary>
    public bool IsNew => _scene == -1;

    /// <summary>Gets whether it is in the scene with a number, and in no later one.</summary>
    public bool IsIn(long scene) => _scene == scene;

    /// <summary>Gets where it is.</summary>
    public MovingPlace Place => _place;

    /// <summary>Lets it fade in when it is in a scene for the first time.</summary>
    public void FadeIn(Motion motion, double speed) => (_motion, _speed, _target, _fadesIn) = (motion, speed, default, true);

    /// <summary>Lets it go on from another one that is still seen, when it is in a scene for the first time.</summary>
    public void ComeBackFrom(in MovingPlace place) => _last = place;

    /// <summary>Begins the group of the part in a scene. What is in it has its place in the group around, so only the way is added to it.</summary>
    /// <param name="scene">The scene.</param>
    /// <param name="origin">The place in the group around that stays where it is while the part grows.</param>
    public void BeginGroup(Scene scene, PointF64 origin)
    {
        if (motions.IsComposing)
        {
            // With another shape the same value is somewhere else, and that is no step.
            if (_fadesIn && IsNew && _motion != Motion.None && !motions.HasNoWays && !motions.IsReduced)
            {
                _place = new MovingPlace(_target) { Fade = _last?.Fade ?? new MovingValue(WindowMotions.FirstStep) };
                motions.Fade(ref _place.Fade, 1, _motion, _speed);
            }
            else if (_comes && !motions.HasNoWays && !motions.IsReduced)
            {
                _place = new MovingPlace(_target) { Fade = new MovingValue(0), Scale = new MovingValue(StartScale) };
                motions.Fade(ref _place.Fade, 1, _motion, _speed);
                motions.Grow(ref _place.Scale, 1, _motion, _speed);
            }
            else if (_scene != motions.Scenes.Before || motions.HasNoWays || motions.IsReduced || _hasNewShape)
            {
                _place = new MovingPlace(_target);
                FieldHelper.Clear(ref _lastStep);
            }
            else if (_isEven)
            {
                motions.Follow(ref _place, _target, _motion.GetDuration(_speed), ref _lastStep);
            }
            else
            {
                // A way that has not ended goes along, with its speed.
                if (_start is { } start)
                {
                    Start(ref _place.X, start.Place.X, start.Room.Width);
                    Start(ref _place.Y, start.Place.Y, start.Room.Height);
                }

                motions.Go(ref _place, _target, _motion, _speed);
            }

            FieldHelper.Clear(ref _start);
            (_scene, _hasNewShape, _comes) = (motions.Scenes.Last, false, false);
        }

        scene.BeginGroup(new SceneGroup { Number = number, Part = part, Offset = _target, Opacity = 1, Origin = origin });
        _place.AddTo(scene, motions.Clock);
    }

    /// <summary>Puts the way somewhere else. Where it is seen then can be outside of its room, and there it stops at the edge.</summary>
    private void Start(ref MovingValue value, double place, double room)
    {
        value.MoveTo(place);
        var now = value.GetPoint(motions.Clock).Position;
        if (now < 0 || now > room)
        {
            value = new MovingValue(Math.Clamp(now, 0, Math.Max(0, room)));
        }
    }
}
