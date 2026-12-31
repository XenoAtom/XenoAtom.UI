// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the parts of a <see cref="DocumentEditor"/>. The editor says what is where, and this one how it looks.</summary>
public abstract class EditorPartRenderer : ControlRenderer<EditorPart>
{
    /// <inheritdoc/>
    public override SizeHints Measure(EditorPart control, MeasureContext context) => default;

    /// <inheritdoc/>
    public override void Render(EditorPart control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        control.Draw(context, this);
    }

    /// <summary>Gets the color of a part of a line that a colorizer has found. By default all of them have the color of the text.</summary>
    /// <param name="kind">What it is.</param>
    /// <returns>The color, or <see cref="ThemeColor.Inherited"/> for the one of the text. It has to be readable on the current line and on a selection too.</returns>
    protected internal virtual ThemeColor GetTextColor(TextColorKind kind) => ThemeColor.Inherited;

    /// <summary>Draws the ground of the line with the caret.</summary>
    /// <param name="control">The part.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the line, from one side of the editor to the other.</param>
    /// <param name="isUsed">Whether the editor has the keyboard.</param>
    protected internal abstract void DrawCurrentLine(EditorPart control, DrawContext context, RectF64 place, bool isUsed);

    /// <summary>Draws the ground of what is selected in a row.</summary>
    /// <param name="control">The part.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place, as high as the row.</param>
    /// <param name="isUsed">Whether the editor has the keyboard.</param>
    protected internal abstract void DrawSelection(EditorPart control, DrawContext context, RectF64 place, bool isUsed);

    /// <summary>Draws the ground of a part of the text that says something about it. It is behind the selection and the letters.</summary>
    /// <param name="control">The part.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place, as high as the row.</param>
    /// <param name="kind">What it says. A renderer that does not know a kind draws nothing.</param>
    protected internal abstract void DrawMark(EditorPart control, DrawContext context, RectF64 place, EditorMarkKind kind);

    /// <summary>Draws the line below a part of the text with a problem.</summary>
    /// <param name="control">The part.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the text, as high as the row.</param>
    /// <param name="kind">What it says: <see cref="EditorNoteKind.Error"/>, <see cref="EditorNoteKind.Warning"/> or <see cref="EditorNoteKind.Information"/>.</param>
    protected internal abstract void DrawWave(EditorPart control, DrawContext context, RectF64 place, EditorNoteKind kind);

    /// <summary>Draws the mark at the end of a line that is still seen while those below it are folded. A press on it shows them again.</summary>
    /// <param name="control">The part.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the mark, as high as the row.</param>
    protected internal abstract void DrawFoldMark(EditorPart control, DrawContext context, RectF64 place);

    /// <summary>Draws the ground of a line with an <see cref="EditorNoteKind.Current"/>.</summary>
    /// <param name="control">The part.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the line, from one side of the editor to the other.</param>
    protected internal abstract void DrawActiveLine(EditorPart control, DrawContext context, RectF64 place);

    /// <summary>Draws the mark of a space or of a tab, see <see cref="DocumentEditor.SpaceMarks"/>.</summary>
    /// <param name="control">The part.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the space, as high as the row.</param>
    /// <param name="isTab">Whether it is a tab.</param>
    protected internal abstract void DrawSpace(EditorPart control, DrawContext context, RectF64 place, bool isTab);

    /// <summary>Gets the color of the text that an app puts behind the end of a line. By default it is as quiet as a comment for each kind: the wave and the sign say already what it is.</summary>
    /// <param name="kind">What the note says.</param>
    /// <returns>The color.</returns>
    protected internal virtual ThemeColor GetLineTextColor(EditorNoteKind kind) => ThemeColor.InkFaint;

    /// <summary>Draws what is seen while there is no text.</summary>
    /// <param name="control">The part.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="text">The text. Use <see cref="EditorPart.DrawPlaceholder"/>.</param>
    /// <param name="place">Its upper left corner.</param>
    protected internal abstract void DrawPlaceholder(EditorPart control, DrawContext context, string text, PointF64 place);

    /// <summary>Draws a caret. It blinks already.</summary>
    /// <param name="control">The part.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place, as high as the row, and without a width.</param>
    protected internal abstract void DrawCaret(EditorPart control, DrawContext context, RectF64 place);

    /// <summary>Draws the line below a text in work of an input method.</summary>
    /// <param name="control">The part.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the text, as high as the row.</param>
    /// <param name="isActive">Whether the user chooses another text for this part now.</param>
    protected internal abstract void DrawComposition(EditorPart control, DrawContext context, RectF64 place, bool isActive);
}
