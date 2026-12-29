// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Collections;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Scenes;

/// <summary>
/// All that the window thread needs to draw a window, and to find what is under the pointer. It has no reference to a visual: the app can go on
/// and change everything while the window thread draws it.
/// </summary>
internal sealed class Scene
{
    private UnsafeList<SceneNode> _nodes = new();

    // The clips that are open while the scene is filled, each one within the one before.
    private UnsafeList<RectF64> _clips = new();

    /// <summary>Gets or sets whether the window thread has not taken this scene yet.</summary>
    public bool IsFresh { get; set; }

    public Color Background { get; private set; }

    /// <summary>Gets the number of the <see cref="Metrics"/>.</summary>
    public long MetricsVersion { get; private set; }

    /// <summary>Gets the metrics for which the layout was made.</summary>
    public WindowMetrics Metrics { get; private set; }

    /// <summary>Gets the number of this scene in its window. The next scene has the next number.</summary>
    public long Number { get; private set; }

    /// <summary>Gets or sets the number of the picture of the overlay in this scene, or 0 without one. See <see cref="SceneOverlay.Version"/>.</summary>
    public long OverlayVersion { get; set; }

    /// <summary>Gets the places in the window that a picture must not show, when somebody has looked for them. Only a copy for pictures has them.</summary>
    public List<RectF64>? Secrets { get; set; }

    /// <summary>Gets the pictures in the order in which they are drawn.</summary>
    public ReadOnlySpan<SceneNode> Nodes => _nodes.AsSpan();

    /// <summary>Starts a new scene in the memory of an old one.</summary>
    public void Reset(Color background, in WindowMetrics metrics, long metricsVersion, long number)
    {
        foreach (ref readonly var node in _nodes.AsSpan())
        {
            node.Segment.Release();
        }

        _nodes.Clear();
        Secrets?.Clear();
        _clips.Clear();
        Background = background;
        Metrics = metrics;
        MetricsVersion = metricsVersion;
        Number = number;
    }

    public void Add(Segment segment, PointF64 offset)
    {
        segment.AddUse();
        _nodes.Add(new SceneNode(segment, offset, _clips.Count > 0 ? _clips.Peek() : null));
    }

    /// <summary>Makes this the same scene as another one. Both use the same pictures.</summary>
    public void CopyFrom(Scene other)
    {
        Reset(other.Background, other.Metrics, other.MetricsVersion, other.Number);
        foreach (ref readonly var node in other.Nodes)
        {
            node.Segment.AddUse();
            _nodes.Add(node);
        }
    }

    /// <summary>Cuts off what is added until <see cref="PopClip"/>.</summary>
    /// <param name="clip">The place in the window. What is outside of the clips around it is cut off too.</param>
    public void PushClip(RectF64 clip) => _clips.Push(_clips.Count > 0 ? Intersect(_clips.Peek(), clip) : clip);

    public void PopClip() => _clips.Pop();

    /// <summary>Copies all pictures to their places, without what is cut off.</summary>
    public void DrawTo(PictureRecorder recorder)
    {
        foreach (ref readonly var node in _nodes.AsSpan())
        {
            var place = Matrix3x2F64.CreateTranslation(node.Offset.X, node.Offset.Y);
            if (node.Clip is { } clip)
            {
                using (recorder.Clip(clip))
                {
                    recorder.Draw(node.Segment.Recorder, place);
                }
            }
            else
            {
                recorder.Draw(node.Segment.Recorder, place);
            }
        }
    }

    /// <summary>Finds the visual at a place of the window.</summary>
    /// <returns>The number of the visual on top, or 0.</returns>
    public int HitTest(PointF64 position)
    {
        var nodes = _nodes.AsSpan();
        for (var i = nodes.Length - 1; i >= 0; i--)
        {
            ref readonly var node = ref nodes[i];
            if (node.Clip is { } clip && !clip.Contains(position))
            {
                continue;
            }

            var local = new PointF64(position.X - node.Offset.X, position.Y - node.Offset.Y);
            var areas = node.Segment.Areas.AsSpan();
            for (var j = areas.Length - 1; j >= 0; j--)
            {
                if (areas[j].Bounds.Contains(local))
                {
                    return areas[j].Visual;
                }
            }
        }

        return 0;
    }

    /// <summary>Two that do not touch give one without a size. It must not be the empty one, which stands at 0, 0 and could be drawn there.</summary>
    private static RectF64 Intersect(RectF64 a, RectF64 b)
    {
        var (left, top) = (Math.Max(a.Left, b.Left), Math.Max(a.Top, b.Top));
        return new RectF64(left, top, Math.Max(left, Math.Min(a.Right, b.Right)), Math.Max(top, Math.Min(a.Bottom, b.Bottom)));
    }
}

/// <summary>A picture and its place in the window.</summary>
/// <param name="Segment">The picture.</param>
/// <param name="Offset">Its place.</param>
/// <param name="Clip">The part of the window in which it is drawn, or <see langword="null"/> for the whole one.</param>
internal readonly record struct SceneNode(Segment Segment, PointF64 Offset, RectF64? Clip);
