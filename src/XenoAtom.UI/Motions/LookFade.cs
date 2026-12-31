// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Scenes;

namespace XenoAtom.UI;

/// <summary>The look that a control had before, which fades on top of the new one. It takes no pointer.</summary>
internal sealed class LookFade(WindowMotions motions)
{
    /// <summary>The group of the look among the parts of a control.</summary>
    private const int Part = -1;

    private MovingValue _opacity;
    private bool _hasStarted;

    /// <summary>Gets the look. The fade has one use of it.</summary>
    public Segment? Picture { get; private set; }

    /// <summary>Gets the place of the control in the picture.</summary>
    public PointF64 Offset { get; private set; }

    /// <summary>Gets whether nobody sees it any more.</summary>
    public bool HasEnded => _hasStarted && _opacity.HasEnded(motions.Clock);

    /// <summary>Gets how much of it the user sees.</summary>
    public double Opacity => _opacity.GetPoint(motions.Clock).Position;

    public void Start(Segment picture, PointF64 offset) => (Picture, Offset, _opacity, _hasStarted) = (picture, offset, new MovingValue(1), false);

    public void Release()
    {
        Picture?.Release();
        Picture = null;
        motions.Return(this);
    }

    public void AddTo(Scene scene, PointF64 offset, int number, Motion motion, double speed)
    {
        if (motions.IsComposing && !_hasStarted)
        {
            _hasStarted = true;
            if (motions.HasNoWays)
            {
                _opacity = new MovingValue(0);
            }
            else
            {
                _opacity = new MovingValue(1 - WindowMotions.FirstStep);
                motions.Fade(ref _opacity, 0, motion, speed);
            }
        }

        if (!_hasStarted || HasEnded)
        {
            return;
        }

        scene.BeginGroup(new SceneGroup { Number = number, Part = Part, Offset = offset, Opacity = 1, IsLeaving = true });
        _opacity.AddTo(scene, MovingParts.Opacity, motions.Clock);
        scene.Add(Picture!, default);
        scene.EndGroup();
    }
}
