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
    /// <summary>Makes the sign of a folder: a line in the color of the texts, or in the one that somebody has given it.</summary>
    public static Drawing ForFolder(FilesContext context, Func<Folder?> get, double side, Func<bool>? isOpen = null)
        => new(context, new SizeF64(side, side), (draw, place) =>
        {
            if (get() is { } folder)
            {
                draw.Icon(FileHues.GetIcon(folder), place, FileHues.Get(folder) ?? (isOpen?.Invoke() == true ? ThemeColor.AccentInk : ThemeColor.InkSoft));
            }
        });

    protected override SizeHints OnMeasure(MeasureContext measure) => new(measure.RoundUp(new SizeF64(size.Width * context.TextScale, size.Height * context.TextScale)));

    protected override void OnRender(DrawContext context) => draw(context, context.Bounds);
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
