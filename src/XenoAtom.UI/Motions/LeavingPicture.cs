// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Scenes;

namespace XenoAtom.UI;

/// <summary>
/// The last picture of a visual that has left its window. It goes from scene to scene until it has faded, and then the window thread does not draw it any more.
/// Nothing in it takes the pointer.
/// </summary>
internal sealed class LeavingPicture(WindowMotions motions, int number, long scene, int group, MovingPlace place, Transition transition, Motion motion, double tempo)
{
    private readonly int _number = number;
    private MovingPlace _place = place;

    // The last scene that has its pictures, and its group there.
    private long _scene = scene;
    private int _group = group;
    private bool _hasStarted;

    /// <summary>
    /// Gets whether the last scene has its pictures. When what is around it was hidden for a scene, they are gone, and nobody has to see the rest of the way.
    /// </summary>
    private bool IsThere => _scene == (motions.IsComposing ? motions.Scenes.Before : motions.Scenes.Last);

    /// <summary>Takes the pictures out of a list whose visuals have come back, and tells those where they are seen.</summary>
    public static void HandBack(WindowMotions motions, List<LeavingPicture>? pictures)
    {
        for (var i = (motions.IsComposing ? pictures?.Count ?? 0 : 0) - 1; i >= 0; i--)
        {
            if (pictures![i].IsThere && motions.Find(pictures[i]._number) is { } mover)
            {
                mover.ComeBackFrom(pictures[i]._place);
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
            if (motions.HasNoWays || (_hasStarted && _place.HasEnded(motions.Clock)))
            {
                return false;
            }

            if (!_hasStarted)
            {
                _hasStarted = true;
                var (x, y) = (_place.X.Curve.Target, _place.Y.Curve.Target);
                var chosen = motions.Choose(transition);
                motions.Go(ref _place, new PointF64(x + chosen.Way.Width, y + chosen.Way.Height), motion, tempo);
                if (chosen.Fades && chosen.Head > 0 && _place.Fade.HasEnded(motions.Clock))
                {
                    _place.Fade = new MovingValue(1 - chosen.Head);
                }

                motions.Fade(ref _place.Fade, chosen.Fades ? 0 : 1, motion, tempo);
                motions.Grow(ref _place.Scale, chosen.Scale, motion, tempo);
                if (chosen.Covers)
                {
                    // It goes with what glides over it.
                    motions.MoveEdge(ref _place.Bottom, 0, motions.Room.Motion, tempo);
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

        scene.BeginGroup(old with { Offset = new PointF64(_place.X.Curve.Target, _place.Y.Curve.Target), IsLeaving = true });
        _place.AddTo(scene, motions.Clock);
        scene.AddContent(last, index);
        scene.EndGroup();
        if (old.Clip is not null)
        {
            scene.PopClip();
        }

        return true;
    }
}
