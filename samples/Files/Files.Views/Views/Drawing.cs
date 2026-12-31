// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using Files.Model;
using XenoAtom.UI;
using XenoAtom.UI.Rendering;

namespace Files.Views;

/// <summary>A small drawing of a fixed size, which grows with the texts.</summary>
internal sealed class Drawing(FilesContext context, SizeF64 size, Action<DrawContext, RectF64> draw) : Visual
{
    /// <summary>Makes the sign of a folder: a colored plate for a place that each system has, and otherwise a folder in its color.</summary>
    public static Drawing ForFolder(FilesContext context, Func<Folder?> get, double height)
        => new(context, new SizeF64(height * 1.12, height), (draw, place) =>
        {
            if (get() is not { } folder)
            {
                return;
            }

            if (folder.Place is null)
            {
                draw.DrawFolder(place, FileHues.Get(folder.Color), null, null);
            }
            else
            {
                draw.DrawChip(place, FileHues.Get(folder.Color), FileHues.GetIcon(folder));
            }
        });

    protected override SizeHints OnMeasure(MeasureContext measure) => new(measure.RoundUp(new SizeF64(size.Width * context.TextScale, size.Height * context.TextScale)));

    protected override void OnRender(DrawContext context) => draw(context, context.Bounds);
}

/// <summary>What takes the room in a folder: one bar, with a part in the color of each type. The names and numbers are beside it, so nobody has to know the colors.</summary>
internal sealed class TypeBar(Func<TypeBar.Parts?> get) : Visual
{
    private const double Thickness = 7;
    private const double Seam = 1.5;

    protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(40, Thickness)) { GrowX = 1 };

    protected override void OnRender(DrawContext context)
    {
        var bounds = context.Bounds;
        context.Fill(bounds, Thickness / 2, ThemeColor.Well);
        if (get() is not { Total: > 0 } parts)
        {
            return;
        }

        using var clip = context.Recorder.Clip(new RoundedRectF64(bounds, Thickness / 2), context.Transform);
        var start = 0.0;
        for (var type = 0; type < parts.Sizes.Count; type++)
        {
            Draw(context, parts.Sizes[type], FileHues.Get((FileType)type), ref start, parts.Total);
        }

        // What is used and belongs to no type that somebody has counted.
        Draw(context, parts.Used - parts.Sizes.Sum(), ThemeColor.InkFaint, ref start, parts.Total);
    }

    private void Draw(DrawContext context, long size, ThemeColor hue, ref double start, long total)
    {
        var width = context.Bounds.Width * size / total;
        if (width < .5)
        {
            return;
        }

        var (bounds, part) = (context.Bounds, Math.Max(1, width - Seam));
        context.Fill(RectF64.FromSize(IsRightToLeft ? bounds.Right - start - part : bounds.Left + start, bounds.Top, part, bounds.Height), hue);
        start += width;
    }

    /// <summary>What a bar shows.</summary>
    /// <param name="Sizes">The bytes of each <see cref="FileType"/>, or nothing when nobody has counted them.</param>
    /// <param name="Used">All bytes that are used.</param>
    /// <param name="Total">The bytes that the whole bar stands for.</param>
    public sealed record Parts(IReadOnlyList<long> Sizes, long Used, long Total);
}

/// <summary>How much of a disk is used. It is quiet until the disk is nearly full.</summary>
internal sealed class DiskBar(Func<DiskSpace?> get) : Visual
{
    private const double Thickness = 6;

    /// <summary>Gets whether so little is free that somebody should know.</summary>
    public static bool IsNearlyFull(DiskSpace? space) => space is { Total: > 0 } && space.Free < space.Total / 10;

    protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(40, Thickness)) { GrowX = 1 };

    protected override void OnRender(DrawContext context)
    {
        var bounds = context.Bounds;
        context.Fill(bounds, Thickness / 2, ThemeColor.Well);
        if (get() is { Total: > 0 } space)
        {
            var width = Math.Max(Thickness, bounds.Width * (space.Total - space.Free) / space.Total);
            context.Fill(RectF64.FromSize(IsRightToLeft ? bounds.Width - width : 0, 0, width, Thickness), Thickness / 2, IsNearlyFull(space) ? ThemeColor.Fault : ThemeColor.InkFaint);
        }

        if (context.Theme.Mode == ThemeMode.HighContrast)
        {
            context.Outline(bounds, Thickness / 2, 1, ThemeColor.LineStrong);
        }
    }
}

/// <summary>The colors of a picture beside each other.</summary>
internal sealed class ColorRow(Func<ImmutableArray<Color>> get) : Visual
{
    private const double Gap = 4;

    protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(120, 22)) { GrowX = 1 };

    protected override void OnRender(DrawContext context)
    {
        var colors = get();
        var width = (context.Bounds.Width + Gap) / Math.Max(1, colors.Length);
        for (var i = 0; i < colors.Length; i++)
        {
            var place = RectF64.FromSize(i * width, 0, width - Gap, context.Bounds.Height);
            context.Fill(place, 5, colors[i]);
            context.Outline(place, 5, 1, ThemeColor.Line);
        }
    }
}
