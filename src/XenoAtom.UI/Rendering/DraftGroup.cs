// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a group as a frame, with its title in the upper line.</summary>
public class DraftGroup : TimbreGroup
{
    private const double Side = 12;

    /// <summary>Gets the renderer.</summary>
    public static new DraftGroup Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(Group control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        const double Gap = 4;
        var (bounds, label) = (context.Bounds, control.Label);
        var hasTitle = HasTitle(control);
        var top = hasTitle ? Math.Floor(label.Size.Height / 2) : 0;
        context.Fill(new RectF64(0, top, 1, bounds.Bottom), ThemeColor.Line);
        context.Fill(new RectF64(bounds.Right - 1, top, bounds.Right, bounds.Bottom), ThemeColor.Line);
        context.Fill(new RectF64(0, bounds.Bottom - 1, bounds.Right, bounds.Bottom), ThemeColor.Line);
        var (start, end) = hasTitle ? (label.Position.X - Gap, label.Position.X + label.Size.Width + Gap) : (bounds.Right, bounds.Right);
        context.Fill(new RectF64(0, top, Math.Max(0, start), top + 1), ThemeColor.Line);
        if (end < bounds.Right)
        {
            context.Fill(new RectF64(end, top, bounds.Right, top + 1), ThemeColor.Line);
        }
    }

    private protected override double TitleLeft => Side;

    private protected override InsetsF64 GetPadding(Group control, ThemeSizes sizes)
        => new(Side, HasTitle(control) ? sizes.GetText(TextKind.Overline).LineHeight + 4 : Side, Side, Side);
}
