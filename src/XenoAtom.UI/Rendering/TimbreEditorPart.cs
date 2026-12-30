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
    /// <remarks>Code has four colors, and all names have the one of the text. More of them would only be louder.</remarks>
    protected internal override ThemeColor GetTextColor(TextColorKind kind) => kind switch
    {
        TextColorKind.Keyword => ThemeColor.AccentInk,
        TextColorKind.String => ThemeColor.OkInk,
        TextColorKind.Number => ThemeColor.CautionInk,
        TextColorKind.Comment or TextColorKind.Directive => ThemeColor.InkFaint,
        TextColorKind.Error => ThemeColor.FaultInk,
        _ => ThemeColor.Inherited,
    };

    /// <inheritdoc/>
    protected internal override void DrawCurrentLine(EditorPart control, DrawContext context, RectF64 place, bool isUsed) => context.Fill(place, ThemeColor.Hover);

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
