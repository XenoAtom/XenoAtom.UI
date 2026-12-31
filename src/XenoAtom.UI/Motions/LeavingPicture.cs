// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Scenes;

namespace XenoAtom.UI;

/// <summary>
/// The last picture of a visual that has left its window. It goes from scene to scene until it has faded, and then the window thread does not draw it any more.
/// Nothing in it takes the pointer.
/// </summary>
internal sealed class LeavingPicture(WindowMotions motions, int number, long scene, int group, MovingPlace place, Transition transition, Motion motion, double speed)
{
    private readonly int _number = number;
    private MovingPlace _place = place;

    // The last scene that has its pictures, and its group there.
    private long _scene = scene;
    private int _group = group;
    private bool _hasStarted;
    private bool _isReduced;

    /// <summary>Gets up to where it is seen at the end of its way, or not a number for an edge that stays.</summary>
    public SizeF64 Edges { get; init; } = new(double.NaN, double.NaN);

    /// <summary>Gets the layer of which it is, when another one at the same place goes on from it.</summary>
    public Layer? Layer { get; init; }

    /// <summary>
    /// Gets whether the last scene has its pictures. When what is around it was hidden for a scene, they are gone, and nobody has to see the rest of the way.
    /// </summary>
    private bool IsThere => _scene == (motions.IsComposing ? motions.Scenes.Before : motions.Scenes.Last);

    /// <summary>Gets whether nothing of it is seen any more. When an edge has arrived, it is behind the edge, also when it still slides.</summary>
    private bool IsOver => _hasStarted && (_place.HasEnded(motions.Clock)
        || (!double.IsNaN(Edges.Width) && _place.Right.HasEnded(motions.Clock))
        || (!double.IsNaN(Edges.Height) && _place.Bottom.HasEnded(motions.Clock)));

    /// <summary>Takes the pictures out of a list whose visuals have come back, and tells those where they are seen.</summary>
    public static void HandBack(WindowMotions motions, List<LeavingPicture>? pictures)
    {
        for (var i = (motions.IsComposing ? pictures?.Count ?? 0 : 0) - 1; i >= 0; i--)
        {
            var picture = pictures![i];
            if (picture.IsThere && !picture.IsOver && (picture.Layer is { } layer ? motions.GoOnFrom(layer, picture._place) : motions.GoOnFrom(picture._number, picture._place)))
            {
                pictures.RemoveAt(i);
            }
        }
    }

    /// <summary>Adds those that are still seen to a scene, and forgets the others.</summary>
    public static void AddTo(Scene scene, List<LeavingPicture>? pictures)
    {
        for (var i = 0; i < pictures?.Count;)
        {
            if (pictures[i].TryAddTo(scene))
            {
                i++;
            }
            else
            {
                pictures.RemoveAt(i);
            }
        }
    }

    private bool TryAddTo(Scene scene)
    {
        if (!IsThere)
        {
            return false;
        }

        // Another scene is only a copy of the last one for a picture.
        if (motions.IsComposing)
        {
            if (motions.HasNoWays || IsOver || (_hasStarted && motions.IsReduced && !_isReduced))
            {
                return false;
            }

            if (!_hasStarted)
            {
                (_hasStarted, _isReduced) = (true, motions.IsReduced);
                var (x, y) = (_place.X.Curve.Target, _place.Y.Curve.Target);
                var chosen = motions.Choose(transition);
                motions.Go(ref _place, new PointF64(x + chosen.Way.Width, y + chosen.Way.Height), motion, speed);
                motions.Fade(ref _place.Fade, chosen.Fades ? 0 : 1, motion, speed);
                motions.Grow(ref _place.Scale, chosen.Scale, motion, speed);
                if (!double.IsNaN(Edges.Width))
                {
                    motions.MoveEdge(ref _place.Right, Edges.Width, motion, speed);
                }

                if (!double.IsNaN(Edges.Height))
                {
                    motions.MoveEdge(ref _place.Bottom, Edges.Height, motion, speed);
                }

                if (chosen.Covers)
                {
                    // It goes with what glides over it.
                    motions.MoveEdge(ref _place.Bottom, 0, motions.Room.Motion, speed);
                }

                if (_place.HasEnded(motions.Clock))
                {
                    return false;
                }
            }
        }

        var last = motions.LastScene!;
        var index = _group;
        ref readonly var old = ref last.Groups[index];
        if (motions.IsComposing)
        {
            (_scene, _group) = (motions.Scenes.Last, scene.Groups.Length);
        }

        if (old.Clip is { } clip)
        {
            scene.PushClip(clip);
        }

        scene.BeginGroup(old with { Offset = new PointF64(_place.X.Curve.Target, _place.Y.Curve.Target), IsLeaving = true, Frame = 0 });
        _place.AddTo(scene, motions.Clock, hasEdges: old.Frame != 0);
        if (old.Frame != 0)
        {
            scene.AddFrame(last.GetFrame(old), old.IsCut);
        }

        scene.AddContent(last, index);
        scene.EndGroup();
        if (old.Clip is not null)
        {
            scene.PopClip();
        }

        return true;
    }
}
