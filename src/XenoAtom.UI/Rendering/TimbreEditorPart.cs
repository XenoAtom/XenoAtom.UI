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
