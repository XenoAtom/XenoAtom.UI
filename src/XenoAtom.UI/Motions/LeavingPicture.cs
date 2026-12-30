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
    private int _group = group;
    private bool _hasStarted;

    // The last scene that had it, in which it has the group.
    private long _scene = scene;

    /// <summary>Takes the pictures out of a list whose visuals have come back, and tells those where they are seen.</summary>
    public static void HandBack(WindowMotions motions, List<LeavingPicture>? pictures)
    {
        for (var i = (motions.IsComposing ? pictures?.Count ?? 0 : 0) - 1; i >= 0; i--)
        {
            if (motions.Find(pictures![i]._number) is { } mover)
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
        // What is around it can have been hidden meanwhile. Then the last scene does not have it. Another scene is only a copy of the last one for a picture.
        if (_scene != (motions.IsComposing ? motions.Scenes.Before : motions.Scenes.Last))
        {
            return false;
        }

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
                motions.Fade(ref _place.Fade, chosen.Fades ? 0 : 1, motion, tempo);
                motions.Grow(ref _place.Scale, chosen.Scale, motion, tempo);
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
            (_group, _scene) = (scene.Groups.Length, motions.Scenes.Last);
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
