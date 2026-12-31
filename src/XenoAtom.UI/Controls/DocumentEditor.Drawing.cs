// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

public abstract partial class DocumentEditor
{
    /// <summary>Gets what stands in the editor while there is no text.</summary>
    internal string? ShownPlaceholder => Placeholder is { Length: > 0 } text && Document.Length == 0 && _composition.Text is not { Length: > 0 } ? text : null;

    /// <summary>Draws what is behind the text.</summary>
    internal void DrawBack(EditorPart part, DrawContext context, EditorPartRenderer renderer)
    {
        _ = CaretsVersion;
        var main = CaretList.Main;
        if (!IsCode || CaretList.HasSelection || !IsEffectivelyEnabled)
        {
            return;
        }

        // Only the line in which somebody writes: with a selection this is not one line.
        var line = Lines.GetLineIndex(main.Caret.Index);
        var shown = Lines.Shown;
        if (shown is [var first, ..] && line >= first.Index && line <= shown[^1].Index && !Lines.IsHidden(line))
        {
            var top = Lines.GetTop(line) - Surface.Bind.Places.Peek().Origin.Y;
            renderer.DrawCurrentLine(part, context, RectF64.FromSize(0, top, context.Bounds.Width, Lines.GetHeight(line)), IsFocused);
        }
    }

    /// <summary>Finds the two brackets at the main caret, for those that know what a bracket is.</summary>
    internal virtual (int First, int Second)? FindMarkedPair() => null;

    /// <summary>Gets whether the glyphs at a caret are there: its line is not folded, and its part of a long line is in view.</summary>
    internal bool IsShown(TextPosition caret)
    {
        var index = Lines.GetLineIndex(caret.Index);
        foreach (var line in Lines.Shown)
        {
            if (line.Index == index)
            {
                var place = caret.Index - line.Start;
                foreach (var part in line.Parts)
                {
                    if (place >= part.Start && place <= part.Start + part.Length)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        return false;
    }

    /// <summary>Finds the first caret whose selection goes beyond a place.</summary>
    internal int FindCaret(int position)
    {
        var items = CaretList.Items;
        var (start, end) = (0, items.Length);
        while (start < end)
        {
            var middle = (start + end) / 2;
            (start, end) = items[middle].End < position ? (middle + 1, end) : (start, middle);
        }

        return start;
    }
}
