// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

// What an app adds to an editor, and what an editor of an app changes in its drawing.
public abstract partial class DocumentEditor
{
    private readonly List<EditorMargin> _margins = [];

    /// <summary>Gets what stands before the text, from the left to the right.</summary>
    internal ReadOnlySpan<EditorMargin> Margins => CollectionsMarshal.AsSpan(_margins);

    /// <summary>Adds something that stands before the text, such as the numbers of the lines. It is the last one before the text.</summary>
    /// <param name="margin">The margin. It was made for this editor.</param>
    /// <exception cref="ArgumentException">The margin was made for another editor, or is already here.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="margin"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void AddMargin(EditorMargin margin) => InsertMargin(_margins.Count, margin);

    /// <summary>Takes a margin away. To hide it for some time, use <see cref="Visual.IsVisible"/>.</summary>
    /// <param name="margin">The margin.</param>
    /// <returns>Whether it was here.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public bool RemoveMargin(EditorMargin margin)
    {
        VerifyAccess();
        if (!_margins.Remove(margin))
        {
            return false;
        }

        Surface.RemoveMargin(margin);
        Surface.Invalidate();
        return true;
    }

    private protected void InsertMargin(int index, EditorMargin margin)
    {
        ArgumentNullException.ThrowIfNull(margin);
        VerifyAccess();
        if (!ReferenceEquals(margin.Editor, this) || _margins.Contains(margin))
        {
            throw new ArgumentException("A margin belongs to the editor for which it was made, and stands there once.", nameof(margin));
        }

        _margins.Insert(index, margin);
        Surface.AddMargin(margin);
        Surface.Invalidate();
    }

    /// <summary>Gets where a place in the text is, from the top left corner of this editor.</summary>
    /// <param name="position">The place in the document.</param>
    /// <returns>The left side of the character with the height of its row, and without a width, or <see langword="null"/> when nobody can see it now, such as in a line far away.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="position"/> is not in the text.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public RectF64? GetPlaceOf(int position)
    {
        BeginCommand();
        ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)position, (uint)TextLength, nameof(position));
        var caret = new TextPosition(position);
        if (!HasLook || !IsShown(caret))
        {
            return null;
        }

        var (origin, own, viewer) = (GetTextOrigin(), GetPositionInWindow(), ScrollPart.GetPositionInWindow());
        var place = Lines.GetCaret(caret).Offset(new SizeF64(origin.X - own.X, origin.Y - own.Y));
        var seen = ScrollPart.Bind.Viewport.Peek().Offset(new SizeF64(viewer.X - own.X, viewer.Y - own.Y));
        return place.Bottom > seen.Top && place.Top < seen.Bottom && place.Left >= seen.Left + Surface.Bind.Places.Peek().MarginWidth && place.Left <= seen.Right ? place : null;
    }

    /// <summary>Gets the place in the text at a point.</summary>
    /// <param name="point">The point, from the top left corner of this editor.</param>
    /// <returns>The nearest place in the document. Before the first frame it is 0.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public int GetPositionAt(PointF64 point)
    {
        BeginCommand();
        if (!HasLook)
        {
            return 0;
        }

        BeginLook();
        var own = GetPositionInWindow();
        return Lines.HitTest(ToText(new PointF64(own.X + point.X, own.Y + point.Y))).Position.Index;
    }

    /// <summary>
    /// Draws something behind the letters of a line, for an editor of an app. By default it does nothing. It runs again when the line has other glyphs or something has changed that it has read,
    /// and after <see cref="InvalidateLines"/>.
    /// </summary>
    /// <param name="context">What it draws with.</param>
    /// <param name="line">The line and its place.</param>
    protected internal virtual void DrawBehindLine(DrawContext context, EditorLinePlace line)
    {
    }

    /// <summary>Draws something above the letters of a line, for an editor of an app. By default it does nothing.</summary>
    /// <param name="context">What it draws with.</param>
    /// <param name="line">The line and its place.</param>
    protected internal virtual void DrawOverLine(DrawContext context, EditorLinePlace line)
    {
    }

    /// <summary>Draws all lines again that are seen, because something has changed for <see cref="DrawBehindLine"/> or <see cref="DrawOverLine"/> that is no property.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    protected void InvalidateLines()
    {
        VerifyAccess();
        LinesVersion = Bind.LinesVersion.Peek() + 1;
    }
}
