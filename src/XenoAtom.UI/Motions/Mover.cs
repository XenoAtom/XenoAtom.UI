// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Phases;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI;

/// <summary>
/// Remembers where a visual with effects is, and brings it into the scenes. It reads the effects itself, so a visual that fades is not recorded again. Only
/// the UI thread uses it.
/// </summary>
internal sealed class Mover(Window window, Visual visual, VisualEffects effects) : Run
{
    private readonly WindowMotions _motions = window.Motions;
    private MovingValue _x;
    private MovingValue _y;
    private Motion _animation;
    private double _opacity = 1;
    private double _tempo = Motion.NormalTempo;

    // The last scene that it was in, and the one around it there. A place in another group cannot be compared.
    private long _scene = -1;
    private Mover? _around;

    public override int Order => Phase.Record.GetOrder(visual.Depth);

    public override bool IsPure => true;

    public override string ToString() => $"Effects of {visual}";

    /// <summary>Begins the group of the visual in a scene.</summary>
    /// <param name="scene">The scene.</param>
    /// <param name="offset">The place that the layout gives, in the group around.</param>
    /// <param name="around">The one with effects around this one, or <see langword="null"/>.</param>
    public void BeginGroup(Scene scene, PointF64 offset, Mover? around)
    {
        // The inspector can ask for a copy of the last scene. That moves nothing.
        if (_scene != _motions.Scene)
        {
            if (_scene != _motions.Scene - 1 || _motions.HasNoWays || !ReferenceEquals(_around, around))
            {
                (_x, _y) = (new MovingValue(offset.X), new MovingValue(offset.Y));
            }
            else if (_motions.IsResized)
            {
                _x.MoveTo(offset.X);
                _y.MoveTo(offset.Y);
            }
            else
            {
                _motions.Go(ref _x, offset.X, _animation, _tempo);
                _motions.Go(ref _y, offset.Y, _animation, _tempo);
            }

            (_scene, _around) = (_motions.Scene, around);
        }

        scene.BeginGroup(new SceneGroup { Number = visual.Number, Offset = offset, Opacity = _opacity });
        _x.AddTo(scene, MovingParts.X, _motions.Clock);
        _y.AddTo(scene, MovingParts.Y, _motions.Clock);
    }

    /// <summary>Gets where something in the visual is seen, when nothing around the visual moves.</summary>
    /// <param name="bounds">The place in the visual.</param>
    /// <returns>The place where it is while the visual is on its way.</returns>
    public RectF64 Move(RectF64 bounds)
        => bounds.Offset(new SizeF64(_x.GetPoint(_motions.Clock).Position - _x.Curve.Target, _y.GetPoint(_motions.Clock).Position - _y.Curve.Target));

    protected override void Execute()
    {
        // What nobody sees does not have to be up to date.
        if (visual.IsEffectivelyVisible)
        {
            var opacity = effects.Opacity;
            _opacity = double.IsNaN(opacity) ? 1 : Math.Clamp(opacity, 0, 1);
            (_animation, _tempo) = (effects.Animation, visual.Scope!.Theme.Tempo);
            window.InvalidateScene();
        }
    }

    protected override void OnInvalidated(in RunInvalidation invalidation) => window.Queue.Enqueue(this, invalidation);
}
