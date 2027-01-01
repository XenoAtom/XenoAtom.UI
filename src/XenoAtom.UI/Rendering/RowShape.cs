// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>What the rows of all lists that float have in common: a mark or an icon, and a text.</summary>
internal static class RowShape
{
    public const double Side = 8;
    public const double Gap = 9;

    /// <summary>Gets where the text begins when there is a mark before it.</summary>
    public static double GetTextStart(ThemeSizes sizes) => Side + sizes.SmallIcon + Gap;

    /// <summary>Gets where an icon stands, at the left or the right side.</summary>
    public static RectF64 GetIconPlace(DrawContext context, bool isRight)
    {
        var (bounds, side) = (context.Bounds, context.Theme.Sizes.SmallIcon);
        return RectF64.FromSize(isRight ? bounds.Width - Side - side : Side, (bounds.Height - side) / 2, side, side);
    }

    /// <summary>Gives the actions of a row their place at its end, over what the row shows. In a high row or a tile they are at the top, beside its first line.</summary>
    public static void ArrangeActions(ArrangeContext context, ItemRow row)
    {
        if (!row.ShowsActions || row.ActionsPart is not { } actions)
        {
            return;
        }

        const double Edge = 4;
        var bounds = context.Bounds;
        var natural = context.Measure(actions, LayoutConstraints.Unbounded).Natural;
        var width = Math.Min(natural.Width, Math.Max(0, bounds.Width - (2 * Edge)));
        var above = context.Round(Math.Min(Edge, Math.Max(0, (bounds.Height - natural.Height) / 2)));
        context.Arrange(actions, RectF64.FromSize(bounds.Width - context.Round(Edge) - width, above, width, natural.Height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
    }

    /// <summary>Draws the actions of a row over what it shows.</summary>
    public static void DrawActions(DrawContext context, ItemRow row)
    {
        if (row.ActionsPart is { } actions)
        {
            context.Draw(actions);
        }
    }

    /// <summary>Draws what is behind a row of a list: a selected one has the accent only while the list has the keyboard.</summary>
    public static void DrawFace(DrawContext context, ItemRow row)
    {
        var radius = context.Theme.Sizes.ControlRadius;
        if (row.Face is { } ground)
        {
            CellRenderer.DrawFill(context, context.Bounds, radius, ground, GetMark(row));
        }
        else if (row.IsSelected)
        {
            var isFocused = row.IsListFocused;
            context.Surface(context.Bounds, radius, isFocused ? ThemeColor.AccentSoft : ThemeColor.Choice, isFocused ? Relief.Selection : Relief.Choice);
        }
        else if (row.IsHovered || row.IsMenuOpen)
        {
            context.Fill(context.Bounds, radius, ThemeColor.Hover);
        }
    }

    /// <summary>Draws what is behind a row in a flat look: a line below it, and a bar at the start of a selected one.</summary>
    public static void DrawFlatFace(DrawContext context, ItemRow row)
    {
        const double Bar = 3;
        var bounds = context.Bounds;
        if (row.Face is { } ground)
        {
            CellRenderer.DrawFill(context, bounds, radius: 0, ground, GetMark(row));
        }
        else if (row.IsSelected)
        {
            context.Fill(bounds, ThemeColor.Choice);
        }
        else if (row.IsHovered || row.IsMenuOpen)
        {
            context.Fill(bounds, ThemeColor.Hover);
        }

        if (row.IsSelected)
        {
            context.Fill(RectF64.FromSize(row.IsRightToLeft ? bounds.Right - Bar : 0, 0, Bar, bounds.Height), row.IsListFocused ? ThemeColor.Accent : ThemeColor.LineStrong);
        }

        context.Fill(new RectF64(0, bounds.Height - 1, bounds.Width, bounds.Height), ThemeColor.Line);
    }

    /// <summary>Gets what shows above a ground that the row is selected, or that the pointer is there.</summary>
    private static ThemeColor? GetMark(ItemRow row) => row.IsSelected ? row.IsListFocused ? ThemeColor.AccentSoft : ThemeColor.Choice : row.IsHovered || row.IsMenuOpen ? ThemeColor.Hover : null;

    /// <summary>Gets the place of a bar that stands for a text which is on its way.</summary>
    public static RectF64 GetWaitingBar(ItemRow row, SizeF64 size, double start)
    {
        // The bars are not all as long as each other, as names are not.
        ReadOnlySpan<byte> lengths = [52, 38, 60, 44, 34, 56, 48];
        const double Height = 8;
        var width = Math.Max(0, size.Width - start - Side) * lengths[Math.Max(0, row.Index) % lengths.Length] / 100;
        return RectF64.FromSize(row.IsRightToLeft ? size.Width - start - width : start, (size.Height - Height) / 2, width, Height);
    }

    /// <summary>Draws what is behind the row to which somebody has gone.</summary>
    public static void DrawCurrent(DrawContext context) => context.Surface(context.Bounds, context.Theme.Sizes.ChoiceRadius, ThemeColor.Accent, Relief.Selection);
}
