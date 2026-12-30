// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text;
using XenoAtom.Drawing;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>
/// What can be seen of an application whose layers can have windows of their own. It leaves out which layer has one and where it is, because a layer keeps
/// its window until it closes. When all layers are at the same places, the picture is the same too, in whichever windows they are.
/// </summary>
internal sealed record SeenPopups(string Tree, List<(string Type, RectF64 Bounds)> InLayers, double Pixel, Bitmap Picture)
{
    public static SeenPopups Create(TestApplication app, RandomWorld world)
    {
        var tree = new StringBuilder();
        var inLayers = new List<(string, RectF64)>();
        Visit(world.Shown!, 0, (visual, depth) =>
            tree.Append(' ', depth * 2).Append(CultureInfo.InvariantCulture, $"{visual.GetType().Name} {visual.Position} {visual.Size}").AppendLine());
        foreach (var layer in app.Window.Layers)
        {
            Visit(layer.Content, 0, (visual, depth) => inLayers.Add((visual.GetType().Name, new RectF64(depth == 0 ? visual.GetPositionInWindow() : visual.Position, visual.Size))));
        }

        return new SeenPopups(tree.ToString(), inLayers, 1 / world.Scale, app.Inspector.Render(new PictureRequest()).Bitmap!);

        static void Visit(Visual visual, int depth, Action<Visual, int> action)
        {
            action(visual, depth);
            if (!visual.IsCollapsed)
            {
                foreach (var child in visual.UntrackedChildren)
                {
                    Visit(child, depth + 1, action);
                }
            }
        }
    }

    public string? Compare(SeenPopups other)
    {
        if (Tree != other.Tree)
        {
            return $"Expected:\n{Tree}\nActual:\n{other.Tree}";
        }

        // Edges are on whole pixels, so at another place a size can be another one by a pixel.
        var areSame = InLayers.Count == other.InLayers.Count;
        for (var i = 0; i < InLayers.Count && areSame; i++)
        {
            var ((type, bounds), (otherType, otherBounds)) = (InLayers[i], other.InLayers[i]);
            areSame = type == otherType && Math.Abs(bounds.Width - otherBounds.Width) < 1.01 * Pixel && Math.Abs(bounds.Height - otherBounds.Height) < 1.01 * Pixel;
        }

        if (!areSame)
        {
            return $"Expected:\n{string.Join('\n', InLayers)}\nActual:\n{string.Join('\n', other.InLayers)}";
        }

        return InLayers.SequenceEqual(other.InLayers) && !Picture.Pixels.SequenceEqual(other.Picture.Pixels)
            ? $"{BitmapComparison.Compare(Picture, other.Picture)} The pictures differ, with layers at {string.Join(", ", InLayers)}.\n{Tree}"
            : null;
    }

    /// <summary>Checks that each layer is in exactly one window, which shows it where the pointer finds it, and that no window is left of one that has closed.</summary>
    public static void Verify(TestApplication app)
    {
        var window = app.Window;
        Assert.AreEqual(window.Layers.Count(static layer => layer.HasWindow), app.Platform.Popups.Count, "A closed layer has left its window, or an open one has none.");
        var isTop = true;
        for (var i = window.Layers.Count - 1; i >= 0; i--)
        {
            var layer = window.Layers[i];
            Assert.AreEqual(layer.HasWindow, layer.View is not null);
            Assert.AreEqual(layer.HasWindow, layer.WindowPlace is not null);
            if (layer.Content is not Plate { Children: [Button button] } || !layer.IsEffectivelyVisible)
            {
                isTop &= layer.HasWindow;
                continue;
            }

            var bounds = new RectF64(button.GetPositionInWindow(), button.Size);
            var center = new PointF64((bounds.Left + bounds.Right) / 2, (bounds.Top + bounds.Bottom) / 2);
            var owner = window.View!.Scenes.Front;
            if (layer.WindowPlace is { } place)
            {
                var front = layer.View!.Scenes.Front;
                Assert.AreEqual(button.Number, front.HitTest(new PointF64(center.X - place.Left, center.Y - place.Top)), $"Layer {i} at {place}");
                Assert.IsTrue(place.Contains(bounds), $"The window at {place} is too small for {bounds}.");
                Assert.AreNotEqual(button.Number, owner.HitTest(center), $"Layer {i} is in two windows.");
            }
            else
            {
                if (isTop && window.Bounds.Contains(center))
                {
                    Assert.AreEqual(button.Number, owner.HitTest(center), $"Layer {i}");
                }

                isTop = false;
            }
        }
    }
}
