// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI.Inspection;

/// <summary>A copy of what a window shows, or of a part of it. The UI thread makes it, and any thread can draw it.</summary>
internal sealed class PictureDrawing
{
    // The renderer adds a pattern to gradients, which repeats after so many pixels. A part begins at the same place of it as the window does.
    private const int PatternSize = 8;

    private readonly Picture? _picture;
    private readonly Point32 _start;
    private readonly Size32 _pixels;
    private readonly RenderOptions _options;
    private readonly PictureResult _result;

    private PictureDrawing(PictureStatus status) => _result = new PictureResult(status);

    private PictureDrawing(Picture picture, Point32 start, Size32 pixels, in RenderOptions options, PictureResult result)
        => (_picture, _start, _pixels, _options, _result) = (picture, start, pixels, options, result);

    /// <summary>Draws with the CPU.</summary>
    public PictureResult Draw() => _picture is null
        ? _result
        : new PictureResult(PictureStatus.Ready)
        {
            Bitmap = DrawPixels(_picture),
            Window = _result.Window,
            Scene = _result.Scene,
            Origin = _result.Origin,
            Scale = _result.Scale,
            IsCut = _result.IsCut,
        };

    private Bitmap DrawPixels(Picture picture)
    {
        var all = picture.ToBitmap(new Size32(_start.X + _pixels.Width, _start.Y + _pixels.Height), _options);
        return _start == default ? all : new Bitmap(_pixels, all.Format, all.Alpha, all.Pixels[((_start.Y * all.Stride) + (_start.X * 4))..], all.Stride);
    }

    /// <summary>Checks what does not depend on the window.</summary>
    /// <exception cref="ArgumentException">A number in the request makes no sense.</exception>
    public static void Verify(in PictureRequest request)
    {
        if (!(request.Scale >= 0 && double.IsFinite(request.Scale)))
        {
            throw new ArgumentException($"A scale is a positive number, or 0 for the one of the window, and not {Invariant(request.Scale)}.", nameof(request));
        }

        if (request.Padding is { } padding && !(padding >= 0 && double.IsFinite(padding)))
        {
            throw new ArgumentException($"A padding is not negative, and not {Invariant(padding)}.", nameof(request));
        }

        if (request.Region is { } region && !(region.IsFinite && region.Width > 0 && region.Height > 0))
        {
            throw new ArgumentException($"The region {region} is empty or not finite.", nameof(request));
        }
    }

    /// <summary>Copies the last scene.</summary>
    /// <param name="target">A visual in a window, or <see langword="null"/> when it has left.</param>
    /// <param name="request">A request that <see cref="Verify"/> has accepted.</param>
    /// <exception cref="ArgumentException">The picture would be too large.</exception>
    public static PictureDrawing Create(Visual? target, in PictureRequest request)
    {
        if (target?.Window is not { } window)
        {
            return new PictureDrawing(PictureStatus.Gone);
        }

        if (window.LastScene is not { } scene)
        {
            return new PictureDrawing(PictureStatus.NotReady);
        }

        var scale = request.Scale == 0 ? window.Scale : request.Scale;
        var wanted = SnapshotBuilder.GetBounds(target);
        if (request.Region is { } region)
        {
            wanted = RectF64.Intersect(wanted, region);
        }

        // What nobody sees has no surroundings either.
        var visible = SnapshotBuilder.GetVisibleBounds(target);
        var seen = RectF64.Intersect(wanted, visible);
        if (!(seen.Width > 0 && seen.Height > 0))
        {
            return new PictureDrawing(PictureStatus.NotVisible);
        }

        var padding = request.Padding ?? (request.Region is not null || ReferenceEquals(target, window) ? 0 : PictureRequest.DefaultPadding);
        var area = RectF64.Intersect(seen.Inflate(padding), window.Bounds);

        // The pixels are those of the whole window, so the edges go outward to the next one.
        var (left, right) = GetPixels(area.Left, area.Right, window.Size.Width, scale);
        var (top, bottom) = GetPixels(area.Top, area.Bottom, window.Size.Height, scale);
        var (width, height) = (right - left, bottom - top);
        var start = new Point32((int)(left % PatternSize), (int)(top % PatternSize));
        if (!((start.X + width) * (start.Y + height) <= PictureRequest.MaxPixels))
        {
            throw new ArgumentException($"A picture of {Invariant(width)} × {Invariant(height)} pixels is too large. The limit is {PictureRequest.MaxPixels} pixels.", nameof(request));
        }

        var options = new RenderOptions
        {
            Background = scene.Background,
            Transform = Matrix3x2F64.CreateScale(scale) * Matrix3x2F64.CreateTranslation(start.X - left, start.Y - top),
        };
        var result = new PictureResult(PictureStatus.Ready)
        {
            Window = window.GetNodeRef(),
            Scene = scene.Number,
            Origin = new PointF64(left / scale, top / scale),
            Scale = scale,
            IsCut = !visible.Contains(wanted) || (request.Region is { } whole && !window.Bounds.Contains(whole)),
        };
        return new PictureDrawing(Record(window, scene, scale, request.ShowNumbers, request.ShowSecrets), start, new Size32((int)width, (int)height), options, result);
    }

    /// <summary>Copies the pictures of a scene. The window uses their memory again for the next one.</summary>
    private static Picture Record(Window window, Scene scene, double scale, bool showNumbers, bool showSecrets)
    {
        var recorder = new PictureRecorder();
        window.Motions.Refresh();
        scene.Resolve(window.Motions.Clock);
        scene.DrawTo(recorder);
        if (!showSecrets)
        {
            var cover = window.Scope!.Theme[ThemeColor.InkOff];
            foreach (var secret in scene.Secrets ?? [])
            {
                recorder.FillRect(scene.GetBounds(secret), cover);
            }
        }

        if (showNumbers)
        {
            AddNumbers(recorder, window, scale);
        }

        return recorder.Finish();
    }

    /// <summary>
    /// Writes the places of all secrets into a scene that was just made. A control can show its text for a moment, and nobody should read it from a picture.
    /// </summary>
    public static void FindSecrets(Scene scene, Window window)
    {
        var secrets = scene.Secrets ??= [];
        secrets.Clear();
        Find(window, isInSecret: false);
        foreach (var layer in window.Layers)
        {
            Find(layer, isInSecret: false);
        }

        void Find(Visual visual, bool isInSecret)
        {
            // Layout gives no size to what is hidden. With one, it was hidden after the scene was made.
            if (!visual.IsVisible && visual.Size == default)
            {
                return;
            }

            isInSecret = isInSecret || SnapshotBuilder.Describe(visual).IsSecret;
            if (isInSecret)
            {
                // What is in it can be larger than the visual itself.
                secrets.Add(GetArea(scene, visual));
            }

            foreach (var child in visual.UntrackedChildren)
            {
                Find(child, isInSecret);
            }
        }
    }

    /// <summary>Gets the place of a visual in a scene, without what is cut off. In something that moves it is the place in there.</summary>
    private static SceneArea GetArea(Scene scene, Visual visual)
    {
        var bounds = visual.Bounds;
        while (true)
        {
            if (visual.ClipToBounds || visual.PlaceParent is null)
            {
                bounds = RectF64.Intersect(bounds, visual.Bounds);
            }

            if (visual.Effects is not null && scene.FindGroup(visual.Number) is >= 0 and var group)
            {
                return new SceneArea(group, bounds);
            }

            bounds = bounds.Offset(new SizeF64(visual.Position.X, visual.Position.Y));
            if (visual.PlaceParent is not { } around)
            {
                return new SceneArea(-1, bounds);
            }

            visual = around;
        }
    }

    private static void AddNumbers(PictureRecorder recorder, Window window, double scale)
    {
        // The same size in pixels with each scale, but never smaller than a person can read.
        var unit = 1 / Math.Clamp(scale, .1, 2);
        var style = new ThemeText(9 * unit, 11 * unit, 600, IsMono: true);
        var theme = window.Scope!.Theme;
        var (mark, ink) = (theme[ThemeColor.Signal], theme[ThemeColor.Plate]);
        foreach (var node in window.GetSemanticTree().Nodes)
        {
            if (!node.IsVisible || node.Role == Role.Window)
            {
                continue;
            }

            var bounds = node.Bounds;
            recorder.StrokeRect(bounds.Deflate(unit / 2), new Stroke(unit), mark);
            var text = window.Application!.Texts.Create(node.Number.ToString(CultureInfo.InvariantCulture), style, double.PositiveInfinity, isAtRight: false);
            var label = RectF64.FromSize(bounds.Left, bounds.Top, text.Width + (4 * unit), text.Height);
            recorder.FillRect(label, mark);
            text.Draw(recorder, new PointF64(label.Left + (2 * unit), label.Top), ink);
        }
    }

    private static (double From, double To) GetPixels(double from, double to, double window, double scale)
    {
        // An edge that a rounding error puts beside a whole pixel is on it.
        const double tolerance = 1e-6;
        var end = Math.Max(1, Math.Round(window * scale));
        var first = Math.Clamp(Math.Min(Math.Floor((from * scale) + tolerance), Math.Ceiling(to * scale) - 1), 0, end - 1);
        return (first, Math.Clamp(Math.Ceiling((to * scale) - tolerance), first + 1, end));
    }

    private static string Invariant(double value) => value.ToString(CultureInfo.InvariantCulture);
}
