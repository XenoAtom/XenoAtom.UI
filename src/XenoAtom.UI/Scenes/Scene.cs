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

    /// <summary>Gets or sets whether the window thread has not taken this scene yet.</summary>
    public bool IsFresh { get; set; }

    public Color Background { get; private set; }

    /// <summary>Gets the number of the <see cref="Metrics"/>.</summary>
    public long MetricsVersion { get; private set; }

    /// <summary>Gets the metrics for which the layout was made.</summary>
    public WindowMetrics Metrics { get; private set; }

    /// <summary>Gets the number of this scene in its window. The next scene has the next number.</summary>
    public long Number { get; private set; }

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
        Background = background;
        Metrics = metrics;
        MetricsVersion = metricsVersion;
        Number = number;
    }

    public void Add(Segment segment, PointF64 offset)
    {
        segment.AddUse();
        _nodes.Add(new SceneNode(segment, offset));
    }

    /// <summary>Finds the visual at a place of the window.</summary>
    /// <returns>The number of the visual on top, or 0.</returns>
    public int HitTest(PointF64 position)
    {
        var nodes = _nodes.AsSpan();
        for (var i = nodes.Length - 1; i >= 0; i--)
        {
            ref readonly var node = ref nodes[i];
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
}

/// <summary>A picture and its place in the window.</summary>
/// <param name="Segment">The picture.</param>
/// <param name="Offset">Its place.</param>
internal readonly record struct SceneNode(Segment Segment, PointF64 Offset);
