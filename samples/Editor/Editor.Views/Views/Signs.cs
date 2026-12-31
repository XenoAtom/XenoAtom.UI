// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Model;
using XenoAtom.UI;
using XenoAtom.UI.Rendering;

namespace Editor.Views;

/// <summary>A small drawing of a fixed size, which grows with the texts.</summary>
internal sealed class Drawing(EditorContext context, SizeF64 size, Action<DrawContext, RectF64> draw) : Visual
{
    /// <summary>The usual height of the sign of a file.</summary>
    public const double SignSize = 16;

    /// <summary>Makes the sign of a kind: a small plate in its color, with its shape.</summary>
    public static Drawing ForKind(EditorContext context, Func<FileKind> get, double side = SignSize) => new(context, new SizeF64(side, side), (draw, place) => draw.DrawKind(place, get()));

    /// <summary>Makes the sign of a folder, open or closed.</summary>
    public static Drawing ForFolder(EditorContext context, Func<bool> isOpen, Func<ThemeColor> hue) => new(context, new SizeF64(SignSize, SignSize), (draw, place) => draw.Icon(isOpen() ? Signs.FolderOpen : Signs.Folder, place, hue()));

    /// <summary>Makes the mark of a text that is not saved. It has the shape and the color of the one in a tab. The name of the row says it, too.</summary>
    public static Drawing ForChange(EditorContext context) => new(context, new SizeF64(7, 7), static (draw, place) => draw.Fill(place, 2, ThemeColor.Accent));

    protected override SizeHints OnMeasure(MeasureContext measure) => new(measure.RoundUp(new SizeF64(size.Width * context.TextScale, size.Height * context.TextScale)));

    protected override void OnRender(DrawContext context) => draw(context, context.Bounds);
}

/// <summary>How much of a folder is of each kind: one bar, with a part in the color of each. The names are beside it, so nobody has to know the colors.</summary>
internal sealed class ShareBar(Func<IReadOnlyList<(FileKind Kind, double Share)>> get) : Visual
{
    private const double Thickness = 6;
    private const double Gap = 1.5;

    protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(40, Thickness)) { GrowX = 1 };

    protected override void OnRender(DrawContext context)
    {
        var bounds = context.Bounds;
        context.Fill(bounds, Thickness / 2, ThemeColor.Well);
        using var clip = context.Recorder.Clip(new RoundedRectF64(bounds, Thickness / 2), context.Transform);
        var start = 0.0;
        foreach (var (kind, share) in get())
        {
            var width = bounds.Width * share;
            if (width >= .5)
            {
                var part = Math.Max(1, width - Gap);
                context.Fill(RectF64.FromSize(IsRightToLeft ? bounds.Right - start - part : start, 0, part, bounds.Height), kind.Hue);
            }

            start += width;
        }
    }
}

/// <summary>The shapes that only this app has, and how the sign of a file is drawn.</summary>
internal static class Signs
{
    public static IconData Folder { get; } = new("M1 4.2C1 3.3 1.7 2.6 2.6 2.6H6L7.8 4.4H13.4C14.3 4.4 15 5.1 15 6V11.8C15 12.7 14.3 13.4 13.4 13.4H2.6C1.7 13.4 1 12.7 1 11.8Z") { IsFilled = true };

    public static IconData FolderOpen { get; } = new("M1 4.2C1 3.3 1.7 2.6 2.6 2.6H6L7.8 4.4H12.4C13.3 4.4 14 5.1 14 6V6.3H4.6C3.9 6.3 3.3 6.7 3.1 7.4L1.4 12.6C1.1 12.4 1 12.1 1 11.8ZM4.4 7.4H15.2L13.6 12.4C13.4 13 12.9 13.4 12.3 13.4H2.4Z") { IsFilled = true };

    /// <summary>Draws the sign of a file.</summary>
    public static void DrawKind(this DrawContext context, RectF64 place, FileKind kind)
    {
        var side = Math.Min(place.Width, place.Height);
        var box = RectF64.FromSize(place.Left + ((place.Width - side) / 2), place.Top + ((place.Height - side) / 2), side, side);
        context.Fill(box, side * .27, kind.Hue);
        var inner = side * .7;
        context.Icon(kind.Sign, RectF64.FromSize(box.Left + ((side - inner) / 2), box.Top + ((side - inner) / 2), inner, inner), GetMark(context, kind.Hue));
    }

    // The sign has to be seen on a yellow plate, too.
    private static ThemeColor GetMark(DrawContext context, ThemeColor hue)
    {
        var linear = context.GetColor(hue).ToLinear();
        return (linear.X * .2126) + (linear.Y * .7152) + (linear.Z * .0722) > .3 ? s_dark : Colors.White;
    }

    private static readonly ThemeColor s_dark = Color.FromOklch(.2, .015, 265);
}
