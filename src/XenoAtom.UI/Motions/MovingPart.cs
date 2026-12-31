// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI;

/// <summary>Remembers where a part of a visual is, such as the thumb of a switch.</summary>
internal sealed class MovingPart(WindowMotions motions, int number, int part, MovingPart? next)
{
    private MovingPlace _place = new(default);
    private PointF64 _target;
    private Motion _motion;
    private double _tempo = Motion.NormalTempo;
    private long _scene = -1;

    // Whether it follows a value that comes in steps, and when the last step came since it was at its place at once.
    private bool _isEven;
    private TimeSpan? _lastStep;

    // What decides, beside the value, where it is, and whether this is something else than in the scene before.
    private (SizeF64 Size, bool IsRightToLeft, ControlRenderer? Renderer, PointF64 Center, double Radius) _shape;
    private bool _hasNewShape;

    public int Part => part;

    /// <summary>Gets another part of the same visual.</summary>
    public MovingPart? Next => next;

    /// <summary>Sets where it is from now on. A sector is something else with another center or radius: its sides are lengths on its edge.</summary>
    public void SetTarget(PointF64 target, Motion motion, double tempo, bool isEven, Visual visual, PointF64 center, double radius)
    {
        (_target, _motion, _tempo, _isEven) = (target, motion, tempo, isEven);
        if (!isEven)
        {
            // The picture would be made again for each change of what is read here.
            return;
        }

        var shape = (visual.Size, visual.IsRightToLeft, visual is Control control ? visual.Scope!.GetRenderer(control) : null, center, radius);
        _hasNewShape |= shape != _shape;
        _shape = shape;
    }

    /// <summary>Begins the group of the part in a scene. What is in it has its place in the group around, so only the way is added to it.</summary>
    public void BeginGroup(Scene scene)
    {
        if (motions.IsComposing)
        {
            // With another shape the same value is somewhere else, and that is no step.
            if (_scene != motions.Scenes.Before || motions.HasNoWays || motions.IsReduced || _hasNewShape)
            {
                (_place, _lastStep) = (new MovingPlace(_target), null);
            }
            else if (_isEven)
            {
                motions.Follow(ref _place, _target, _motion.GetDuration(_tempo), ref _lastStep);
            }
            else
            {
                motions.Go(ref _place, _target, _motion, _tempo);
            }

            (_scene, _hasNewShape) = (motions.Scenes.Last, false);
        }

        scene.BeginGroup(new SceneGroup { Number = number, Part = part, Offset = _target, Opacity = 1 });
        _place.AddTo(scene, motions.Clock);
    }
}
