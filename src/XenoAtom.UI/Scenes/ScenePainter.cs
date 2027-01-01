// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace XenoAtom.UI.Scenes;

/// <summary>Draws the image of an engine at its place.</summary>
internal sealed class ScenePainter : FigurePainter
{
    public static ScenePainter Default { get; } = new();

    public override RectF64 GetBounds(in SceneFigure figure) => figure.Place;

    public override TimeSpan GetNextChange(in SceneFigure figure, TimeSpan time, double pixels, out bool isInStep)
    {
        isInStep = false;
        var request = Unsafe.As<SceneRequest>(figure.Look!);
        return request.IsRunning && request.Drawing.CanRun(request) ? time : TimeSpan.MaxValue;
    }

    public override void Draw(in SceneFigure figure, PictureRecorder recorder, PathBuilder path, in Matrix3x2F64 transform, double pixels, TimeSpan time, bool rests, SceneCollector? collector)
    {
        var (request, place, matrix) = (Unsafe.As<SceneRequest>(figure.Look!), figure.Place, transform);
        var size = new Size32(GetPixels(place.Width, pixels), GetPixels(place.Height, pixels));
        if (transform is { M11: 1, M22: 1, M12: 0, M21: 0 })
        {
            // Each pixel of the engine is one of the window. In a window with a scale of 1.5 the place can begin between two.
            var (left, top) = (Math.Round((place.Left + transform.M31) * pixels) / pixels, Math.Round((place.Top + transform.M32) * pixels) / pixels);
            (place, matrix) = (RectF64.FromSize(left, top, size.Width / pixels, size.Height / pixels), Matrix3x2F64.Identity);
        }

        // A tool that cannot wait takes the last image, because no engine draws on its thread.
        var image = collector is null ? request.Drawing.GetSnapshot(version: 0) : collector.GetImage(request, size, pixels, time);
        if (image is null)
        {
            return;
        }

        using (request.Radius > 0 ? recorder.Clip(new RoundedRectF64(place, request.Radius), matrix) : default)
        {
            recorder.DrawImage(image, place, default, matrix);
        }
    }

    private static int GetPixels(double length, double pixels) => (int)Math.Clamp(Math.Round(length * pixels), 1, 16384);
}
