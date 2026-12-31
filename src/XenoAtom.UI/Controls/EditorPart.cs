// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>The layers of a <see cref="DocumentEditor"/>, from the back to the front. An <see cref="EditorPartRenderer"/> reads from <see cref="EditorPart.Kind"/> which one it draws.</summary>
public enum EditorPartKind
{
    /// <summary>What is behind the text and does not go to the side, such as the ground of the current line.</summary>
    Back,

    /// <summary>What is behind the letters: the selection and other marks.</summary>
    Marks,

    /// <summary>The letters.</summary>
    Text,

    /// <summary>The carets, and the lines below a text in work of an input method.</summary>
    Carets,
}

/// <summary>
/// A part of the picture of a <see cref="DocumentEditor"/>: each one has pictures of its own, so a caret that moves does not draw the text again. The editor makes them, and an
/// <see cref="EditorPartRenderer"/> says how they look.
/// </summary>
public sealed partial class EditorPart : Control
{
    // The space before a text behind the end of a line, in characters.
    private const int LineTextGap = 4;

    /// <summary>The lines of a picture. While the text is scrolled, the pictures in the middle stay the same.</summary>
    internal const int LinesInPicture = 4;

    internal EditorPart(DocumentEditor editor, EditorPartKind kind) => (Editor, Kind) = (editor, kind);

    /// <summary>Gets the editor.</summary>
    public DocumentEditor Editor { get; }

    /// <summary>Gets what this part shows.</summary>
    public EditorPartKind Kind { get; }

    /// <summary>Gets or sets where this part is seen in the surface.</summary>
    [Bindable]
    internal partial RectF64 SeenPart { get; set; }

    /// <summary>Gets whether this part goes to the side with the text.</summary>
    internal bool IsScrolledAcross => Kind != EditorPartKind.Back;

    /// <inheritdoc/>
    internal override bool StartsPictures => true;

    /// <inheritdoc/>
    internal override ScrollLink? FollowedScroll => IsScrolledAcross && Editor.ScrollPart.Scroller is { } scroller ? new ScrollLink(scroller, new SizeF64(1, 0), SeenPart) : null;

    /// <inheritdoc/>
    protected override int FadingStates => 0;

    private EditorLines Lines => Editor.Lines;

    /// <summary>Gets where this part begins in the text.</summary>
    private PointF64 Origin => Editor.Surface.Bind.Places.Peek().Origin;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetEditorPart(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
    }

    /// <summary>For the renderer: draws the text that is seen while there is no other one.</summary>
    /// <param name="context">What it draws with.</param>
    /// <param name="text">The text.</param>
    /// <param name="place">Its upper left corner.</param>
    /// <param name="color">Its color.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    public void DrawPlaceholder(DrawContext context, string text, PointF64 place, ThemeColor color)
    {
        ArgumentNullException.ThrowIfNull(text);
        var look = Lines.Look;

        // It has the rows that are seen: somebody who scrolls an empty field finds nothing.
        var rules = look.Wraps ? new TextRules { Side = look.Side, MaxLines = Math.Max(1, (int)((Size.Height + .01) / Lines.RowHeight)), Trimming = TextTrimming.End } : default;
        var lines = new TextLines(isReusable: false);
        lines.Fill(look.Texts, text, new TextLook(look.Style) { Rules = rules }, look.MaxWidth, version: 0);
        lines.Draw(context, new PointF64(place.X + TextSides.GetLeft(lines, look.Side, look.MaxWidth, look.Side == TextSide.Right), place.Y), color);
    }

    /// <summary>For the renderer: draws what this part shows.</summary>
    internal void Draw(DrawContext context, EditorPartRenderer renderer)
    {
        // The lines and the carets are no properties. These tell when they are other ones.
        _ = Editor.LinesVersion;
        switch (Kind)
        {
            case EditorPartKind.Back:
                Editor.DrawBack(this, context, renderer);
                break;
            case EditorPartKind.Marks:
                DrawMarks(context, renderer);
                break;
            case EditorPartKind.Text:
                DrawText(context, renderer);
                break;
            default:
                DrawCarets(context, renderer);
                break;
        }
    }

    private void DrawText(DrawContext context, EditorPartRenderer renderer)
    {
        if (Editor.ShownPlaceholder is { } placeholder)
        {
            renderer.DrawPlaceholder(this, context, placeholder, default);
        }

        var (origin, isPlain, picture) = (Origin, !Editor.IsEffectivelyEnabled, -1);
        var colors = Lines.Colors;
        foreach (var line in Lines.Shown)
        {
            foreach (var part in line.Parts)
            {
                if (line.Index / LinesInPicture != picture || line.IsLong)
                {
                    picture = line.Index / LinesInPicture;
                    context.BeginPicture();
                }

                var place = Lines.GetOffset(line, part);
                colors.Begin(context.Recorder, context.Theme, isPlain ? ThemeColor.InkOff : ThemeColor.Ink, isPlain);
                part.Layout.Draw(colors, context.PlaceText(part.Layout.Lines, new PointF64(place.Width - origin.X, place.Height - origin.Y)));
                colors.End();
            }

            Editor.DrawOverLine(context, GetPlace(line));
        }

        DrawLineEnds(context, renderer);
    }

    /// <summary>Draws what is behind the end of the lines: the mark of one that is folded, and what an app says. The first of the most important notes has the place.</summary>
    private void DrawLineEnds(DrawContext context, EditorPartRenderer renderer)
    {
        var notes = Editor.Notes;
        var shown = Lines.Shown;
        var next = 0;
        foreach (var line in shown)
        {
            PlacedNote? found = null;
            for (; next < notes.Length && notes[next].Start <= line.Start + line.Length; next++)
            {
                if (notes[next].Start >= line.Start && notes[next].Note is { LineText.Length: > 0 } note && (found is null || found.Note.Rank < note.Rank))
                {
                    found = notes[next];
                }
            }

            if (line.Parts is not [.., { } last] || last.Number != line.PartCount - 1)
            {
                continue;
            }

            var gap = LineTextGap * Lines.CharacterWidth;
            if (Editor.IsFolded(line.Index))
            {
                var mark = Editor.GetFoldMark(line);
                renderer.DrawFoldMark(this, context, mark.Offset(new SizeF64(-Origin.X, -Origin.Y)));
                gap += mark.Width;
            }

            if (found is null)
            {
                continue;
            }

            var end = Lines.GetCaret(EditorLines.AtEnd(new DocumentLine(line.Index, line.Start, line.Length, 0)));
            var color = Editor.IsEffectivelyEnabled ? renderer.GetLineTextColor(found.Note.Kind) : ThemeColor.InkOff;
            context.Text(Lines.GetLayoutOf(found), new PointF64(end.Left + gap - Origin.X, end.Top - Origin.Y), color);
        }
    }

    private EditorLinePlace GetPlace(EditorLine line) => new(line.Index + 1, -Origin.X, Lines.GetTop(line.Index) - Origin.Y, Lines.RowHeight, Lines.GetHeight(line.Index));

    private void DrawMarks(DrawContext context, EditorPartRenderer renderer)
    {
        _ = Editor.CaretsVersion;
        var carets = Editor.CaretList.Items;
        var isUsed = Editor.IsFocused;
        if (Lines.Shown is not [var first, ..] shown)
        {
            return;
        }

        foreach (var line in shown)
        {
            Editor.DrawBehindLine(context, GetPlace(line));
        }

        var (start, end) = (first.Start, shown[^1].Start + shown[^1].Length);
        DrawMatches(context, renderer, new TextRange(start, end));
        if (Editor.FindMarkedPair() is var (one, other))
        {
            DrawMark(context, renderer, new TextRange(one, one + 1), EditorMarkKind.Bracket);
            DrawMark(context, renderer, new TextRange(other, other + 1), EditorMarkKind.Bracket);
        }

        for (var i = Editor.FindCaret(start); i < carets.Length && carets[i].Start <= end; i++)
        {
            if (!carets[i].IsEmpty)
            {
                var range = new TextRange(carets[i].Start, carets[i].End);
                DrawSelection(context, renderer, range, isUsed);
                if (Editor.SpaceMarks == EditorSpaceMarks.Selected)
                {
                    DrawSpaces(context, renderer, range);
                }
            }
        }

        if (Editor.SpaceMarks == EditorSpaceMarks.All)
        {
            DrawSpaces(context, renderer, new TextRange(start, end));
        }

        foreach (var note in Editor.Notes)
        {
            if (note.Start > end)
            {
                break;
            }

            if (note.Note.IsProblem && note.End >= start)
            {
                DrawWave(context, renderer, note);
            }
        }
    }

    private void DrawMatches(DrawContext context, EditorPartRenderer renderer, TextRange seen)
    {
        _ = Editor.SearchVersion;
        if (Editor.Matches is not { Search: not null } matches)
        {
            return;
        }

        var main = Editor.CaretList.Main;
        foreach (var match in matches.Get(seen))
        {
            if (match.Length > 0)
            {
                DrawMark(context, renderer, match, match.Start == main.Start && match.End == main.End ? EditorMarkKind.CurrentMatch : EditorMarkKind.Match);
            }
        }
    }

    private void DrawWave(DrawContext context, EditorPartRenderer renderer, PlacedNote note)
    {
        if (note.End > note.Start)
        {
            DrawAreas(context, renderer, new TextRange(note.Start, note.End), kind: null, note.Note.Kind);
        }
        else if (new TextPosition(note.Start) is var place && Editor.IsShown(place))
        {
            var caret = Lines.GetCaret(place);
            renderer.DrawWave(this, context, RectF64.FromSize(caret.Left - Origin.X, caret.Top - Origin.Y, Lines.CharacterWidth, caret.Height), note.Note.Kind);
        }
    }

    private void DrawMark(DrawContext context, EditorPartRenderer renderer, TextRange range, EditorMarkKind kind) => DrawAreas(context, renderer, range, kind, default);

    /// <summary>Draws a mark behind a part of the text or a wave below it, as far as it has glyphs.</summary>
    private void DrawAreas(DrawContext context, EditorPartRenderer renderer, TextRange range, EditorMarkKind? kind, EditorNoteKind note)
    {
        var shown = Lines.Shown;
        var (first, last) = (0, shown.Length);
        while (first < last)
        {
            var middle = (first + last) / 2;
            (first, last) = shown[middle].Start + shown[middle].Length < range.Start ? (middle + 1, last) : (first, middle);
        }

        var areas = new PooledBuffer<RectF64>(4);
        try
        {
            var shift = new SizeF64(-Origin.X, -Origin.Y);
            for (; first < shown.Length && shown[first].Start < range.End; first++)
            {
                foreach (var part in shown[first].Parts)
                {
                    if (shown[first].Start + part.Start >= range.End || shown[first].Start + part.Start + part.Length <= range.Start)
                    {
                        continue;
                    }

                    var count = Lines.GetAreas(shown[first], part, range, ref areas);
                    foreach (var area in areas.Span[..count])
                    {
                        if (kind is { } mark)
                        {
                            renderer.DrawMark(this, context, area.Offset(shift), mark);
                        }
                        else
                        {
                            renderer.DrawWave(this, context, area.Offset(shift), note);
                        }
                    }
                }
            }
        }
        finally
        {
            areas.Dispose();
        }
    }

    private void DrawSelection(DrawContext context, EditorPartRenderer renderer, TextRange range, bool isUsed)
    {
        var areas = new PooledBuffer<RectF64>(16);
        try
        {
            var origin = Origin;
            var shift = new SizeF64(-origin.X, -origin.Y);
            foreach (var line in Lines.Shown)
            {
                var end = line.Start + line.Length;
                if (range.End <= line.Start || range.Start > end)
                {
                    continue;
                }

                foreach (var part in line.Parts)
                {
                    var count = Lines.GetAreas(line, part, range, ref areas);
                    foreach (var area in areas.Span[..count])
                    {
                        renderer.DrawSelection(this, context, area.Offset(shift), isUsed);
                    }
                }

                if (range.End > end && line.Parts is [.., { } lastPart] && lastPart.Number == line.PartCount - 1)
                {
                    // The line break is selected too.
                    var caret = Lines.GetCaret(new TextPosition(end) { IsAfterPrevious = line.Length > 0 });
                    renderer.DrawSelection(this, context, RectF64.FromSize(caret.Left, caret.Top, Lines.CharacterWidth, caret.Height).Offset(shift), isUsed);
                }
            }
        }
        finally
        {
            areas.Dispose();
        }
    }

    /// <summary>Draws a mark for each space and each tab in a part of the text.</summary>
    private void DrawSpaces(DrawContext context, EditorPartRenderer renderer, TextRange range)
    {
        var areas = new PooledBuffer<RectF64>(4);
        try
        {
            var shift = new SizeF64(-Origin.X, -Origin.Y);
            Span<char> letters = stackalloc char[256];
            foreach (var line in Lines.Shown)
            {
                foreach (var part in line.Parts)
                {
                    var end = Math.Min(line.Start + part.Start + part.Length, range.End);
                    for (var start = Math.Max(line.Start + part.Start, range.Start); start < end; start += letters.Length)
                    {
                        var read = letters[..Math.Min(letters.Length, end - start)];
                        TextNode.CopyTo(Editor.Root!, start, read);
                        for (var i = read.IndexOfAny(' ', '\t'); i >= 0;)
                        {
                            var count = Lines.GetAreas(line, part, new TextRange(start + i, start + i + 1), ref areas);
                            foreach (var area in areas.Span[..count])
                            {
                                renderer.DrawSpace(this, context, area.Offset(shift), read[i] == '\t');
                            }

                            var next = read[(i + 1)..].IndexOfAny(' ', '\t');
                            i = next < 0 ? -1 : i + 1 + next;
                        }
                    }
                }
            }
        }
        finally
        {
            areas.Dispose();
        }
    }

    private void DrawCarets(DrawContext context, EditorPartRenderer renderer)
    {
        // Without a frame nobody would tell the input method that the text cannot be changed any more.
        _ = (Editor.CaretsVersion, Editor.CanEdit);
        if (Editor.ComposedText.Text is { Length: > 0 } && Editor.IsShown(Editor.CaretList.Main.Caret))
        {
            DrawComposition(context, renderer);
        }

        if (!Editor.IsFocused || !Editor.IsEffectivelyEnabled || Lines.Shown.IsEmpty)
        {
            return;
        }

        var time = CaretShape.GetBlinkTime(SystemWindow!);
        if (time == TimeSpan.Zero)
        {
            DrawAll(context);
            return;
        }

        using (CaretShape.Blinking(context, time, Editor.BlinkStart))
        {
            DrawAll(context);
        }

        void DrawAll(DrawContext context)
        {
            var shown = Lines.Shown;
            var carets = Editor.CaretList.Items;
            var (end, origin) = (shown[^1].Start + shown[^1].Length, Origin);
            for (var i = Editor.FindCaret(shown[0].Start); i < carets.Length && carets[i].Start <= end; i++)
            {
                var caret = carets[i].Caret;
                RectF64 place;
                if (caret.Index < shown[0].Start || caret.Index > end || !Editor.IsShown(caret))
                {
                    continue;
                }

                if (i == Editor.CaretList.MainIndex && Editor.ComposedText is { Text.Length: > 0 } composition)
                {
                    if (composition.Caret < 0)
                    {
                        // The input method shows a caret of its own.
                        continue;
                    }

                    place = Lines.GetComposedCaret(composition.Caret);
                }
                else
                {
                    place = Lines.GetCaret(caret);
                }

                renderer.DrawCaret(this, context, place.Offset(new SizeF64(-origin.X, -origin.Y)));
            }
        }
    }

    /// <summary>The text in work has a line below it, and a thick one where the user chooses now.</summary>
    private void DrawComposition(DrawContext context, EditorPartRenderer renderer)
    {
        var composition = Editor.ComposedText;
        var areas = new PooledBuffer<RectF64>(8);
        try
        {
            if (composition.Parts is not { Length: > 0 } parts)
            {
                Underline(context, new TextRange(0, composition.Text.Length), isActive: false);
                return;
            }

            foreach (var part in parts)
            {
                Underline(context, new TextRange(part.Start, part.Start + part.Length), part.IsActive);
            }
        }
        finally
        {
            areas.Dispose();
        }

        void Underline(DrawContext context, TextRange range, bool isActive)
        {
            var (count, origin) = (Lines.GetComposedAreas(range, ref areas), Origin);
            foreach (var area in areas.Span[..count])
            {
                renderer.DrawComposition(this, context, area.Offset(new SizeF64(-origin.X, -origin.Y)), isActive);
            }
        }
    }
}
