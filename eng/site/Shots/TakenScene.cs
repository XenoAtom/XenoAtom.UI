// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Studio;
using XenoAtom.Drawing;
using XenoAtom.UI.Controls;

namespace Shots;

/// <summary>Shows the scene of the gallery as its engine has drawn it with a GPU. The computer that takes the pictures of the website may have none.</summary>
internal sealed class TakenScene : BitmapSceneEngine<StudioState>
{
    protected override void Render(BitmapSceneFrame frame)
    {
        var isDark = State.Background.ToOklab().Lightness < .5;
        using var file = typeof(TakenScene).Assembly.GetManifestResourceStream(isDark ? "scene-dark.jpg" : "scene-light.jpg")!;
        var recorder = new PictureRecorder();
        var picture = Bitmap.Load(file);

        // An engine shows the same height in each view, and less at the sides of a narrow one
        var width = (double)frame.Size.Height * picture.Width / picture.Height;
        recorder.DrawImage(picture, RectF64.FromSize((frame.Size.Width - width) / 2, 0, width, frame.Size.Height));
        var image = recorder.ToBitmap(frame.Size, new RenderOptions()).ConvertTo(BitmapFormat.Bgra8Srgb);
        using var pixels = frame.Bitmap.LockWrite();
        for (var y = 0; y < frame.Size.Height; y++)
        {
            image.Pixels.Slice(y * image.Stride, frame.Size.Width * 4).CopyTo(pixels.GetRow(y));
        }
    }
}
