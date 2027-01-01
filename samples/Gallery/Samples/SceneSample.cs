// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>A small engine that computes its pixels, so it runs on each computer. One for a GPU looks the same from outside.</summary>
internal static class SceneSample
{
    public static Visual Create()
    {
        var angle = new State<double>(40);
        return new VStack(
            new SceneView<double>(() => angle.Value, new Moon()) { Name = "Moon", Description = "The light comes from the side", Height = 220, CornerRadius = 8 },
            new Slider(angle) { Name = "Light", Minimum = -180, Maximum = 180, HorizontalAlignment = HorizontalAlignment.Stretch }) { Spacing = 12, HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    private sealed class Moon : BitmapSceneEngine<double>
    {
        // It runs only when the angle or the size has changed.
        protected override void Render(BitmapSceneFrame frame)
        {
            var (lightX, lightZ) = Math.SinCos(double.DegreesToRadians(State));
            var (width, height) = (frame.Size.Width, frame.Size.Height);
            var radius = height * .4;
            using var pixels = frame.Bitmap.LockWrite();
            for (var y = 0; y < height; y++)
            {
                var row = pixels.GetRow(y);
                for (var x = 0; x < width; x++)
                {
                    var (ballX, ballY) = ((x + .5 - (width * .5)) / radius, (y + .5 - (height * .5)) / radius);
                    var inside = 1 - (ballX * ballX) - (ballY * ballY);
                    var light = inside <= 0 ? 0 : .05 + (.95 * Math.Max(0, (ballX * lightX) + (Math.Sqrt(inside) * lightZ)));
                    var level = Math.Sqrt(light) * Math.Clamp(inside * radius * .5, 0, 1);
                    (row[x * 4], row[(x * 4) + 1], row[(x * 4) + 2], row[(x * 4) + 3]) = ((byte)(44 + (150 * level)), (byte)(26 + (194 * level)), (byte)(22 + (226 * level)), 255);
                }
            }
        }
    }
}
