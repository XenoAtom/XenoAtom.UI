// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

// What an app puts between two lines.
public abstract partial class DocumentEditor
{
    private readonly List<LineVisual> _lineVisuals = [];

    // The one that the scroll viewer has just scrolled to.
    private LineVisual? _shownVisual;

    internal ReadOnlySpan<LineVisual> LineVisuals => CollectionsMarshal.AsSpan(_lineVisuals);

    /// <summary>
    /// Puts a visual below a line, such as a comment of a review. The lines after it move down as far as it is high. It is as wide as the view, does not go to the side with the text, and is no part of
    /// the document. It goes with its line while somebody writes, and is not seen while the line is folded.
    /// </summary>
    /// <param name="line">The number of the line. The first one is 1.</param>
    /// <param name="visual">The visual. Several below one line stand below each other.</param>
    /// <exception cref="ArgumentNullException"><paramref name="visual"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="line"/> is not a line of the text.</exception>
    /// <exception cref="InvalidOperationException">The visual is somewhere else already, or the calling thread is not the UI thread.</exception>
    public void AddBelowLine(int line, Visual visual)
    {
        ArgumentNullException.ThrowIfNull(visual);
        Sync();
        ArgumentOutOfRangeException.ThrowIfLessThan(line, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(line, TextNode.GetLineCount(Root));
        var item = new LineVisual(visual) { Position = TextNode.GetLine(Root, line - 1).Start };
        Surface.AddBelow(item.Holder);
        _lineVisuals.Add(item);
        Lines.GetSpaceBelow = GetSpaceBelow;
        Surface.Invalidate();
    }

    /// <summary>Takes away what <see cref="AddBelowLine"/> has added. Another document has none of them.</summary>
    /// <param name="visual">The visual.</param>
    /// <returns>Whether it was here.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public bool RemoveBelowLine(Visual visual)
    {
        Sync();
        var index = _lineVisuals.FindIndex(item => ReferenceEquals(item.Content, visual));
        if (index < 0)
        {
            return false;
        }

        var item = _lineVisuals[index];
        var line = Lines.GetLineIndex(item.Position);
        _lineVisuals.RemoveAt(index);
        Surface.RemoveBelow(item.Holder);
        item.Holder.Release();
        KeepPlace();
        Lines.ForgetHeight(line);
        Surface.Invalidate();
        return true;
    }

    /// <summary>Gets the height of all that stands below a line.</summary>
    private double GetSpaceBelow(int line)
    {
        var space = 0.0;
        foreach (var item in LineVisuals)
        {
            space += Lines.GetLineIndex(item.Position) == line ? item.Height : 0;
        }

        return space;
    }

    /// <summary>Gets where something below a line is, in the text. It is called when the lines have their places.</summary>
    internal double GetTopOf(LineVisual visual)
    {
        var line = Lines.GetLineIndex(visual.Position);
        var place = Lines.GetTop(line) + Lines.GetHeight(line);
        var isAfter = false;
        foreach (var item in LineVisuals)
        {
            isAfter |= ReferenceEquals(item, visual);
            place -= isAfter && Lines.GetLineIndex(item.Position) == line ? item.Height : 0;
        }

        return place;
    }

    /// <summary>Gets whether something below a line has another place or height than the last time. The size of all together can still be the same.</summary>
    private bool HaveLineVisualsMoved()
    {
        var haveMoved = false;
        foreach (var item in LineVisuals)
        {
            var place = (GetTopOf(item), item.Height);
            haveMoved |= item.Place != place;
            item.Place = place;
        }

        return haveMoved;
    }

    /// <summary>The layout has measured what stands below the lines. When it has another height than before, the lines get other places.</summary>
    internal void SettleLineVisuals()
    {
        foreach (var item in LineVisuals)
        {
            if (!item.Holder.IsVisible || item.Height == item.MeasuredHeight)
            {
                continue;
            }

            KeepPlace();
            item.Height = item.MeasuredHeight;

            // The space is there at once, so that the view goes with what is seen.
            var line = Lines.GetLineIndex(item.Position);
            Lines.ForgetHeight(line);
            Lines.KeepSpaceBelow(line);
            Surface.Invalidate();
        }
    }

    private void MoveLineVisuals(ReadOnlySpan<TextChange> changes)
    {
        foreach (var item in LineVisuals)
        {
            foreach (ref readonly var change in changes)
            {
                item.Position = change.Move(item.Position, staysBefore: false);
            }
        }
    }

    /// <summary>Lets the lines find their heights again when a change can give a visual another line. It is called before and after the lines go with the text.</summary>
    private void ForgetSpaces(ReadOnlySpan<TextChange> changes)
    {
        var hasOtherLines = false;
        foreach (ref readonly var change in changes)
        {
            hasOtherLines |= change.OldLineCount > 1 || change.NewLineCount > 1;
        }

        if (hasOtherLines && HasLook)
        {
            foreach (var item in LineVisuals)
            {
                Lines.ForgetHeight(Lines.GetLineIndex(item.Position));
            }
        }
    }

    /// <summary>Hides what stands below a line that is folded, and keeps the space for the others, also far away from what is seen.</summary>
    private void UpdateLineVisuals()
    {
        foreach (var item in LineVisuals)
        {
            var line = Lines.GetLineIndex(item.Position);
            item.Holder.IsVisible = !Lines.IsHidden(line);
            Lines.KeepSpaceBelow(line);
        }
    }

    /// <summary>The scroll viewer goes to something below a line, for example because the keyboard is there now.</summary>
    internal void OnLineVisualShown(Visual holder)
    {
        _shownVisual = _lineVisuals.Find(item => ReferenceEquals(item.Holder, holder));
        if (_shownVisual is not null)
        {
            Surface.Invalidate();
        }
    }

    /// <summary>Makes the lines around something that is shown now. Nobody has seen them until now, so they get other heights, and it is the one thing that stays where it is meanwhile.</summary>
    private void KeepShownVisual(SizeF64 viewport)
    {
        var item = _shownVisual;
        _shownVisual = null;
        if (item is null || !_lineVisuals.Contains(item) || !item.Holder.IsVisible)
        {
            return;
        }

        var place = GetTopOf(item) + Above - Shift;
        var line = Lines.GetLineIndex(item.Position);
        _ = Lines.GetCaret(new TextPosition(TextNode.GetLine(Root, line).End));
        var (around, left) = (viewport.Height * (1 + Around), ScrollPart.Bind.Offset.Peek().X);
        Lines.Show(Lines.GetAnchor(GetTopOf(item)), around, around, left, left + viewport.Width);

        // It hangs on the line behind it, so that its own line can get another height too.
        _kept = (new EditorAnchor(line + 1, 0, GetTopOf(item) - Lines.GetTop(line + 1)), place);
    }

    private void ForgetLineVisuals()
    {
        _shownVisual = null;
        foreach (var item in LineVisuals)
        {
            Surface.RemoveBelow(item.Holder);
            item.Holder.Release();
        }

        _lineVisuals.Clear();
    }
}

/// <summary>Something below a line of an editor.</summary>
internal sealed class LineVisual(Visual content)
{
    public Visual Content => content;

    /// <summary>Gets what holds it. It is hidden while the line is folded, so that the visibility of the visual itself stays a thing of the app.</summary>
    public LineVisualHolder Holder { get; } = new(content);

    /// <summary>Gets or sets a place in its line.</summary>
    public int Position { get; set; }

    /// <summary>Gets or sets the height for which the lines have made room.</summary>
    public double Height { get; set; }

    /// <summary>Gets or sets the place and the height that the layout has got.</summary>
    public (double Top, double Height) Place { get; set; }

    /// <summary>Gets or sets the height that the layout has found.</summary>
    public double MeasuredHeight { get; set; }
}

/// <summary>Holds the visual of a <see cref="LineVisual"/>.</summary>
internal sealed class LineVisualHolder : Visual
{
    public LineVisualHolder(Visual content) => SetOnlyChild(content);

    /// <summary>Lets the visual go, so that the app can put it somewhere else.</summary>
    public void Release() => SetOnlyChild(null);
}
