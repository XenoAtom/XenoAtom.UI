// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Rendering;

/// <summary>The parts of an editor in the design system Timbre. A caret and a selection look as in a field.</summary>
public class TimbreEditorPart : EditorPartRenderer
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreEditorPart Default { get; } = new();

    /// <inheritdoc/>
    /// <remarks>Each color says one thing in all languages. The text itself is most of the code and has none, and comments are quieter than all else.</remarks>
    protected internal override ThemeColor GetTextColor(TextColorKind kind) => kind switch
    {
        TextColorKind.Keyword => ThemeColor.AccentInk,
        TextColorKind.String => ThemeColor.OkInk,
        TextColorKind.Number => ThemeColor.CautionInk,
        TextColorKind.Comment => ThemeColor.InkFaint,
        TextColorKind.Type or TextColorKind.Directive => ThemeColor.CodeType,
        TextColorKind.Name or TextColorKind.CommentTag => ThemeColor.CodeName,
        TextColorKind.Error => ThemeColor.FaultInk,
        _ => ThemeColor.Inherited,
    };

    /// <inheritdoc/>
    /// <remarks>A hairline above and one below. A ground would be a second selection, and louder than the first.</remarks>
    protected internal override void DrawCurrentLine(EditorPart control, DrawContext context, RectF64 place, bool isUsed)
    {
        context.Fill(RectF64.FromSize(place.Left, place.Top, place.Width, 1), ThemeColor.Line);
        context.Fill(RectF64.FromSize(place.Left, place.Bottom - 1, place.Width, 1), ThemeColor.Line);
    }

    /// <inheritdoc/>
    protected internal override void DrawSelection(EditorPart control, DrawContext context, RectF64 place, bool isUsed)
        => context.Fill(place, new ThemeColor(GetSelectionColor(context.Theme, isUsed)));

    /// <summary>Gets the ground of what is selected. It is quieter than in a field, because all colors of code have to be readable on it.</summary>
    internal static Color GetSelectionColor(Theme theme, bool isUsed)
    {
        var color = theme[isUsed ? ThemeColor.AccentSoft : ThemeColor.Hover];
        return isUsed && theme.Mode != ThemeMode.HighContrast ? color.WithAlpha(.7f) : color;
    }

    /// <inheritdoc/>
    /// <remarks>What the search has found is yellow, and the one that is selected has a line around it too. So has a bracket at the caret, without a color.</remarks>
    protected internal override void DrawMark(EditorPart control, DrawContext context, RectF64 place, EditorMarkKind kind)
    {
        if (GetMarkColors(kind) is not var (ground, line))
        {
            return;
        }

        // It is a bit larger than the letters, and leaves a pixel to the row above.
        var around = kind == EditorMarkKind.Bracket ? 0 : 1;
        var area = RectF64.FromSize(place.Left - around, place.Top + 1, place.Width + (2 * around), Math.Max(1, place.Height - 2));
        context.Fill(area, 2, ground);
        if (!line.IsInherited)
        {
            context.Outline(area, 2, 1, line);
        }
    }

    /// <summary>Gets the ground of a mark and the line around it, or <see langword="null"/> for one without a look. The line is <see cref="ThemeColor.Inherited"/> when it has none.</summary>
    /// <param name="kind">What the mark says.</param>
    protected virtual (ThemeColor Ground, ThemeColor Line)? GetMarkColors(EditorMarkKind kind) => kind switch
    {
        EditorMarkKind.Match => (ThemeColor.CautionSoft, ThemeColor.Inherited),
        EditorMarkKind.CurrentMatch => (ThemeColor.CautionSoft, ThemeColor.CautionInk),
        EditorMarkKind.Bracket => (ThemeColor.Hover, ThemeColor.LineStrong),
        _ => null,
    };

    /// <inheritdoc/>
    protected internal override void DrawWave(EditorPart control, DrawContext context, RectF64 place, EditorNoteKind kind) => WaveShape.Draw(context, place, EditorNoteLook.GetColor(kind));

    /// <inheritdoc/>
    /// <remarks>Three points on a small plate, as a button with more behind it.</remarks>
    protected internal override void DrawFoldMark(EditorPart control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        var plate = place.Deflate(new InsetsF64(0, 3));
        context.Fill(plate, 3, ThemeColor.Hover);
        context.Outline(plate, 3, 1, ThemeColor.Line);
        var (x, y) = (Math.Round(plate.Center.X) - 1, Math.Round(plate.Center.Y) - 1);
        for (var i = -1; i <= 1; i++)
        {
            context.Fill(RectF64.FromSize(x + (i * 4), y, 2, 2), control.IsEffectivelyEnabled ? ThemeColor.InkSoft : ThemeColor.InkOff);
        }
    }

    /// <inheritdoc/>
    /// <remarks>It is ember, because the machine stands there.</remarks>
    protected internal override void DrawActiveLine(EditorPart control, DrawContext context, RectF64 place) => context.Fill(place, new ThemeColor(GetActiveLineColor(context.Theme)));

    /// <summary>Gets the ground of the line where a program stands. All colors of code are readable on it.</summary>
    internal static Color GetActiveLineColor(Theme theme) => theme.Mode == ThemeMode.HighContrast ? theme[ThemeColor.SignalSoft] : theme[ThemeColor.SignalSoft].WithAlpha(.7f);

    /// <inheritdoc/>
    /// <remarks>A point in the middle for a space. A tab has a line that ends where the next letter begins.</remarks>
    protected internal override void DrawSpace(EditorPart control, DrawContext context, RectF64 place, bool isTab)
    {
        var (size, y) = (2 * context.Theme.Sizes.TextScale, (place.Top + place.Bottom) / 2);
        if (!isTab)
        {
            context.Fill(RectF64.FromSize(((place.Left + place.Right) / 2) - (size / 2), y - (size / 2), size, size), size / 2, ThemeColor.InkFaint);
            return;
        }

        context.Fill(new RectF64(place.Left + 2, y - .5, Math.Max(place.Left + 3, place.Right - 2), y + .5), ThemeColor.InkFaint);
        context.Fill(RectF64.FromSize(Math.Max(place.Left + 2, place.Right - 3), y - (1.5 * size), 1, 3 * size), ThemeColor.InkFaint);
    }

    /// <inheritdoc/>
    protected internal override void DrawPlaceholder(EditorPart control, DrawContext context, string text, PointF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        control.DrawPlaceholder(context, text, place, ThemeColor.InkFaint);
    }

    /// <inheritdoc/>
    protected internal override void DrawCaret(EditorPart control, DrawContext context, RectF64 place) => CaretShape.Draw(context, place, 16 * context.Theme.Sizes.TextScale);

    /// <inheritdoc/>
    protected internal override void DrawComposition(EditorPart control, DrawContext context, RectF64 place, bool isActive)
        => CaretShape.Underline(context, place, place.Bottom - 1.5, isActive);
}
