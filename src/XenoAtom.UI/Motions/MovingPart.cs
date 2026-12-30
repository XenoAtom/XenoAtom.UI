// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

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

    // Whether it follows a value that comes in steps, and when the last step came.
    private bool _isEven;
    private TimeSpan _lastStep;

    public int Part => part;

    /// <summary>Gets another part of the same visual.</summary>
    public MovingPart? Next => next;

    public void SetTarget(PointF64 target, Motion motion, double tempo, bool isEven) => (_target, _motion, _tempo, _isEven) = (target, motion, tempo, isEven);

    /// <summary>Begins the group of the part in a scene. What is in it has its place in the group around, so only the way is added to it.</summary>
    public void BeginGroup(Scene scene)
    {
        if (motions.IsComposing)
        {
            if (_scene != motions.Scenes.Before || motions.HasNoWays || motions.IsReduced)
            {
                _place = new MovingPlace(_target);
            }
            else if (_isEven)
            {
                motions.Follow(ref _place, _target, _motion.GetDuration(_tempo), ref _lastStep);
            }
            else
            {
                motions.Go(ref _place, _target, _motion, _tempo);
            }

            _scene = motions.Scenes.Last;
        }

        scene.BeginGroup(new SceneGroup { Number = number, Part = part, Offset = _target, Opacity = 1 });
        _place.AddTo(scene, motions.Clock);
    }
}
