// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI.Inspection;

/// <summary>A copy of what a window shows, or of a part of it. The UI thread makes it, and any thread can draw it.</summary>
internal sealed class PictureDrawing
{
    // The renderer adds a pattern to gradients, which repeats after so many pixels. A part begins at the same place of it as the window does.
    private const int PatternSize = 8;

    // Nobody adds anything to it.
    private static readonly HashSet<int> s_none = [];

    private readonly Picture? _picture;
    private readonly Point32 _start;
    private readonly Size32 _pixels;
    private readonly RenderOptions _options;
    private readonly PictureResult _result;

    private PictureDrawing(PictureStatus status) => _result = new PictureResult(status);

    private PictureDrawing(Picture picture, Point32 start, Size32 pixels, in RenderOptions options, PictureResult result)
        => (_picture, _start, _pixels, _options, _result) = (picture, start, pixels, options, result);

    /// <summary>Gets what ends when the images of the engines in the picture are there, or <see langword="null"/>.</summary>
    public Task? Wait { get; private init; }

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
            CoveredBy = _result.CoveredBy,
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
    /// <param name="scenes">What gets the images of engines, or <see langword="null"/> when nobody waits for those on a GPU.</param>
    /// <exception cref="ArgumentException">The picture would be too large.</exception>
    public static PictureDrawing Create(Visual? target, in PictureRequest request, SceneReading? scenes)
    {
        if (target?.SystemWindow is not { } window)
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
        var surface = Layer.GetSurface(target);
        var area = RectF64.Intersect(seen.Inflate(padding), surface).Offset(new SizeF64(-surface.Left, -surface.Top));

        // The pixels are those of the whole window, so the edges go outward to the next one.
        var (left, right) = GetPixels(area.Left, area.Right, surface.Width, scale);
        var (top, bottom) = GetPixels(area.Top, area.Bottom, surface.Height, scale);
        var (width, height) = (right - left, bottom - top);
        var start = new Point32((int)(left % PatternSize), (int)(top % PatternSize));
        if (!((start.X + width) * (start.Y + height) <= PictureRequest.MaxPixels))
        {
            throw new ArgumentException($"A picture of {Invariant(width)} × {Invariant(height)} pixels is too large. The limit is {PictureRequest.MaxPixels} pixels.", nameof(request));
        }

        var options = new RenderOptions
        {
            Background = scene.Background,
            Transform = Matrix3x2F64.CreateTranslation(-surface.Left, -surface.Top) * Matrix3x2F64.CreateScale(scale) * Matrix3x2F64.CreateTranslation(start.X - left, start.Y - top),
        };
        var result = new PictureResult(PictureStatus.Ready)
        {
            Window = window.GetNodeRef(),
            Scene = scene.Number,
            Origin = new PointF64(surface.Left + (left / scale), surface.Top + (top / scale)),
            Scale = scale,
            CoveredBy = SnapshotBuilder.FindOver(target, seen)?.GetNodeRef() ?? default,
            IsCut = !visible.Contains(wanted) || (request.Region is { } whole && !surface.Contains(whole)),
        };
        return new PictureDrawing(Record(window, scene, scale, request, scenes), start, new Size32((int)width, (int)height), options, result) { Wait = scenes?.Wait };
    }

    /// <summary>Copies the pictures of a scene. The window uses their memory again for the next one.</summary>
    private static Picture Record(Window window, Scene scene, double scale, in PictureRequest request, SceneReading? scenes)
    {
        var recorder = new PictureRecorder();
        var seen = request.ShowSecrets ? scene : scene.Covered ?? scene;
        seen.RestsPulses = request.RestsPulses;
        seen.Resolve(window.Motions.LookAtAll());
        seen.Collector = scenes;
        seen.DrawTo(recorder);
        seen.Collector = null;

        if (request.ShowNumbers)
        {
            AddNumbers(recorder, window, scale);
        }

        if (request.Above is { } above)
        {
            recorder.Draw(above, Matrix3x2F64.Identity);
        }

        return recorder.Finish();
    }

    /// <summary>Gives a scene that was just made a second one without what is in secrets, when it has some.</summary>
    /// <param name="scene">A copy of the scene.</param>
    /// <param name="window">The window.</param>
    /// <param name="before">
    /// The <see cref="Scene.AroundSecrets"/> of the scene before. Nobody can ask what has left, so this tells whether there was a secret in its last picture.
    /// With <see langword="null"/> nobody knows, and then such pictures are hidden.
    /// </param>
    public static void CoverSecrets(Scene scene, Window window, HashSet<int>? before)
    {
        var numbers = FindAroundSecrets(scene, window, before, out var again, out var hasLeaving);
        if (again is not null)
        {
            scene.Covered = Record(scene, window, again);
        }
        else if (hasLeaving)
        {
            scene.Covered = new Scene();
            scene.Covered.CopyFrom(scene);
        }

        scene.AroundSecrets = numbers;
        scene.Covered?.HideLeaving(scene.AroundSecrets);
    }

    /// <summary>Gets whether something of a secret can be in a scene that was just made.</summary>
    /// <param name="scene">The scene.</param>
    /// <param name="window">The window.</param>
    /// <param name="aroundSecrets">The <see cref="Scene.AroundSecrets"/> of the scene before, or <see langword="null"/> when nobody knows them. It gets those of this one.</param>
    public static bool HasSecret(Scene scene, Window window, ref HashSet<int>? aroundSecrets)
    {
        aroundSecrets = FindAroundSecrets(scene, window, aroundSecrets, out _, out _);
        return aroundSecrets.Count > 0;
    }

    /// <summary>Finds the <see cref="Scene.AroundSecrets"/>.</summary>
    /// <param name="scene">A scene that was just made.</param>
    /// <param name="window">Its window.</param>
    /// <param name="before">Those of the scene before, or <see langword="null"/> when nobody knows them.</param>
    /// <param name="again">The groups that have to be recorded again without what is in the secrets, or <see langword="null"/>.</param>
    /// <param name="hasLeaving">Whether there was one in the last picture of something that leaves.</param>
    private static HashSet<int> FindAroundSecrets(Scene scene, Window window, HashSet<int>? before, out HashSet<RecordRun>? again, out bool hasLeaving)
    {
        (again, hasLeaving) = (null, false);
        HashSet<int>? numbers = null;
        FindSecrets(window, ref numbers, ref again);
        foreach (var layer in window.Layers)
        {
            FindSecrets(layer, ref numbers, ref again);
        }

        foreach (ref readonly var group in scene.Groups)
        {
            if (group.IsLeaving && before?.Contains(group.Number) != false)
            {
                hasLeaving = true;
                (numbers ??= []).Add(group.Number);
            }
        }

        // Most windows have no secret, and then this needs no memory.
        return numbers ?? s_none;
    }

    /// <summary>
    /// Does the same for a scene that was made some time ago. The app can have hidden or removed a secret since then, so nothing of it is used, and nobody
    /// knows what is in the pictures of what leaves.
    /// </summary>
    public static void CoverSecretsAfterwards(Scene scene, Window window)
    {
        var leaving = new HashSet<int>();
        foreach (ref readonly var group in scene.Groups)
        {
            if (group.IsLeaving)
            {
                leaving.Add(group.Number);
            }
        }

        scene.Covered = Record(scene, window, again: null);
        scene.Covered.HideLeaving(leaving);
    }

    private static Scene Record(Scene scene, Window window, HashSet<RecordRun>? again)
    {
        var covered = new Scene();
        try
        {
            covered.Reset(scene.Background, scene.Metrics, scene.MetricsVersion, scene.Number);
            var cover = new SecretCover(IsCovered, again);
            window.AddTo(covered, cover);
            window.AddPopupsTo(covered, cover);
            return covered;
        }
        catch
        {
            covered.Reset(default, default, 0, 0);
            throw;
        }
    }

    private static bool IsCovered(Visual visual) => visual is Layer or LayerFrame ? SnapshotBuilder.IsSecret(visual) : SnapshotBuilder.Describe(visual).IsSecret;

    /// <summary>Finds the secrets in a visual.</summary>
    /// <param name="visual">The visual.</param>
    /// <param name="numbers">Gets the visuals in and around them.</param>
    /// <param name="groups">Gets the groups that have to be recorded again without them.</param>
    private static void FindSecrets(Visual visual, ref HashSet<int>? numbers, ref HashSet<RecordRun>? groups)
    {
        if (!IsCovered(visual))
        {
            foreach (var child in visual.UntrackedChildren)
            {
                FindSecrets(child, ref numbers, ref groups);
            }

            return;
        }

        if (visual is Layer { Frame.Group: { } own })
        {
            // In a window of its own the content has pictures that do not belong to those of the layer.
            (groups ??= []).Add(own);
        }

        AddAll(visual, numbers ??= []);
        for (var around = visual; around is not null; around = around is Layer ? null : around.Parent)
        {
            numbers.Add(around.Number);
            if (around.Group is { } group)
            {
                (groups ??= []).Add(group);
            }
        }

        static void AddAll(Visual visual, HashSet<int> numbers)
        {
            numbers.Add(visual.Number);
            foreach (var child in visual.UntrackedChildren)
            {
                AddAll(child, numbers);
            }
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
            var text = window.Application!.Texts.Create(node.Number.ToString(CultureInfo.InvariantCulture), style);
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
