// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>The part of a <see cref="TextField"/> with the text. It draws the text, the selection, what an input method has in work, and the caret.</summary>
internal sealed partial class TextView : Visual
{
    // Room for the caret at both ends of the text. Otherwise the clip would cut it off.
    private const double Inset = 2;

    private readonly TextField _field;

    public TextView(TextField field)
    {
        _field = field;
        ClipToBounds = true;

        // The room for the caret is not between the text and what is beside it.
        Margin = new InsetsF64(-Inset, 0, -Inset, 0);
    }

    /// <summary>Gets what is drawn, beside the lines of the editor.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    internal partial ShownEdit Shown { get; private set; }

    /// <summary>Lets the caret begin to blink again.</summary>
    public TimeSpan BlinkStart
    {
        set => Shown = Bind.Shown.Peek() with { BlinkStart = value };
    }

    private TextEditor Editor => _field.Editor;

    /// <summary>Gets whether a short text stands at the right. A number does, unless the window goes from right to left.</summary>
    private bool IsAtRight => IsRightToLeft != _field.IsNumeric;

    private double Room => Math.Max(0, Bind.Size.Peek().Width - (2 * Inset));

    /// <summary>Shows what the editor has now, with the caret in the view.</summary>
    public void Update()
    {
        var shown = Bind.Shown.Peek();
        if (shown.Version != Editor.Version && SystemWindow is not null && Editor.Look.Texts is not null)
        {
            Shown = shown with { Version = Editor.Version, Left = FindLeft(shown.Left), HasText = Editor.Text.Length > 0 };
        }
    }

    /// <summary>Finds the place in the text at a point of this visual.</summary>
    public (TextPosition Position, TextRange Character) HitTest(PointF64 point) => Editor.HitTest(new PointF64(point.X - Inset - Bind.Shown.Peek().Left, point.Y - GetTop()));

    /// <summary>Gets the middle of the caret before a character, in this visual. A place outside of the text is the nearest one in it.</summary>
    public PointF64 GetCaretPlace(int index)
    {
        var caret = Editor.GetCaret(new TextPosition(Math.Clamp(index, 0, Editor.SeenLength)));
        return new PointF64(caret.Left + Bind.Shown.Peek().Left + Inset, GetTop() + ((caret.Top + caret.Bottom) / 2));
    }

    /// <summary>Gets the line with the caret, in this visual, and the place of the caret in it.</summary>
    public (RectF64 Line, double Caret) GetCaretLine()
    {
        // The input method can hide its caret, and its list of candidates still needs a place.
        var position = Editor.SeenCaret ?? new TextPosition(Editor.SeenComposition.Start);
        var line = Editor.FirstLayout.Lines[0];
        var size = Bind.Size.Peek();
        var caret = Math.Clamp(Editor.GetCaret(position).Left + Bind.Shown.Peek().Left + Inset, 0, size.Width);
        return (RectF64.FromSize(0, GetTop() + line.Top, size.Width, line.Height), caret);
    }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        // The text never changes the size: a field that grows with each letter would push away what is beside it.
        SetLook(this, context.Sizes);
        var line = Editor.FirstLayout.Lines[0];
        return new SizeHints
        {
            Natural = new SizeF64(2 * Inset, line.Height),
            ShrinkX = 1,
            Baseline = line.Baseline,
        };
    }

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        // The field reads the text of the app here, so this runs again when the app changes it. The frame after it tells the platform whether somebody can write.
        _ = (IsRightToLeft, context.Bounds, _field.CanEdit);
        _field.ReadText();
        SetLook(this, context.Sizes);
        var shown = Bind.Shown.Peek();
        Shown = shown with { Version = Editor.Version, Left = FindLeft(shown.Left), HasText = Editor.Text.Length > 0, Placeholder = MakePlaceholder(shown.Placeholder) };
    }

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        var shown = Shown;
        var (editor, top) = (Editor, GetTop());
        var origin = new PointF64(Inset + shown.Left, top);
        var length = editor.ShownLength;
        if (length == 0 && shown.Placeholder is { } placeholder)
        {
            placeholder.Draw(context, new PointF64(IsAtRight ? Size.Width - Inset - placeholder.Width : Inset, top), ThemeColor.InkFaint);
        }

        var isUsed = _field.IsFocused;
        if (isUsed && !IsAtRight && length > 0 && !editor.IsComposing && shown.Placeholder is { } picture && _field.FindRest() is >= 0 and var rest)
        {
            // The picture stands so that its rest begins where the text ends.
            var end = origin.X + editor.GetCaret(new TextPosition(length) { IsAfterPrevious = true }).Left;
            using (context.Clipping(new RectF64(end, 0, Math.Max(end, Size.Width), Size.Height)))
            {
                picture.Draw(context, new PointF64(end - picture.GetCaret(rest).Left, top), ThemeColor.InkFaint);
            }
        }

        FillRange(context, editor.SeenSelection, origin, isUsed ? ThemeColor.AccentSoft : ThemeColor.Choice);
        foreach (ref readonly var segment in GetSegments())
        {
            context.Text(segment.Layout, new PointF64(origin.X + segment.X, origin.Y), ThemeColor.Inherited);
        }

        if (editor.IsComposing)
        {
            DrawComposition(context, origin);
        }

        if (isUsed && _field.ShowsCaret && editor.SeenCaret is { } position)
        {
            var caret = editor.GetCaret(position).Offset(new SizeF64(origin.X, origin.Y));
            var height = 16 * context.Theme.Sizes.TextScale;
            var time = CaretShape.GetBlinkTime(SystemWindow!);
            if (time == TimeSpan.Zero)
            {
                CaretShape.Draw(context, caret, height);
                return;
            }

            using (CaretShape.Blinking(context, time, shown.BlinkStart))
            {
                CaretShape.Draw(context, caret, height);
            }
        }
    }

    /// <summary>Gives the editor what it needs to place its text.</summary>
    /// <param name="shown">A visual in the window: this one, or the field when nothing shows the text.</param>
    /// <param name="sizes">The sizes of the theme.</param>
    internal void SetLook(Visual shown, ThemeSizes sizes)
        => Editor.Look = new EditorLook(shown.SystemWindow!.Application!.Texts, sizes.GetText(_field.IsNumeric || _field.IsCode ? TextKind.Numeric : TextKind.Body), double.PositiveInfinity);

    /// <summary>The line is in the middle, on a whole pixel.</summary>
    private double GetTop() => Round(Math.Max(0, Bind.Size.Peek().Height - Editor.FirstLayout.Height) / 2, SystemWindow?.Scale ?? 1);

    private TextLines? MakePlaceholder(TextLines? last)
    {
        if (_field.ShownPlaceholder is not { Length: > 0 } text)
        {
            return null;
        }

        var look = Editor.Look;
        if (last?.AreFor(text, new TextLook(look.Style), double.PositiveInfinity) == true)
        {
            return last;
        }

        var lines = new TextLines(isReusable: false);
        lines.Fill(look.Texts, text, new TextLook(look.Style), double.PositiveInfinity, version: 0);
        return lines;
    }

    /// <summary>
    /// Finds where the text starts, from the left edge of the room for it. A long text goes to the side as little as necessary, until the caret can be seen.
    /// </summary>
    private double FindLeft(double last)
    {
        var room = Room;
        using var untracked = Run.Untracked();
        last += Editor.TakeShift();
        if (Editor.Parts is { } parts)
        {
            return parts.Show(last, room, _field.IsUsed ? Editor.SeenCaret ?? new TextPosition(Editor.SeenComposition.Start) : null, isAtRight: IsAtRight && !_field.IsNumeric);
        }

        var layout = Editor.Layout;

        // The width of a line does not count the spaces at its end, and somebody who writes one wants to see it.
        var width = Math.Max(layout.Width, layout.GetCaret(new TextPosition(layout.Text.Length) { IsAfterPrevious = true }).Left);
        if (width <= room || !_field.IsUsed)
        {
            // While nobody writes, the start is what tells the most. That of a number is at the left in each window, with its minus.
            return IsAtRight && (width <= room || !_field.IsNumeric) ? room - width : 0;
        }

        var caret = layout.GetCaret(Editor.SeenCaret ?? new TextPosition(Editor.SeenComposition.Start)).Left;
        return Math.Clamp(Math.Clamp(last, -caret, room - caret), room - width, 0);
    }

    private void FillRange(DrawContext context, TextRange range, PointF64 origin, ThemeColor color)
    {
        if (range.Length == 0)
        {
            return;
        }

        foreach (ref readonly var segment in GetSegments())
        {
            using var areas = GetAreas(segment, range, out var count);
            foreach (var area in areas.Span[..count])
            {
                context.Fill(area.Offset(new SizeF64(origin.X, origin.Y)), color);
            }
        }
    }

    /// <summary>The text in work has a line below it, and a thick one where the user chooses now.</summary>
    private void DrawComposition(DrawContext context, PointF64 origin)
    {
        var count = Editor.PartCount;
        if (count == 0)
        {
            Underline(context, origin, Editor.SeenComposition, isActive: false);
            return;
        }

        for (var i = 0; i < count; i++)
        {
            var (range, isActive) = Editor.GetPart(i);
            Underline(context, origin, range, isActive);
        }
    }

    private void Underline(DrawContext context, PointF64 origin, TextRange range, bool isActive)
    {
        if (range.Length == 0)
        {
            return;
        }

        var bottom = origin.Y + Editor.FirstLayout.Lines[0].Baseline + 4;
        foreach (ref readonly var segment in GetSegments())
        {
            using var areas = GetAreas(segment, range, out var count);
            foreach (var area in areas.Span[..count])
            {
                CaretShape.Underline(context, area.Offset(new SizeF64(origin.X, 0)), bottom + area.Top, isActive);
            }
        }
    }

    /// <summary>Gets the glyphs that are in view.</summary>
    private ReadOnlySpan<FieldSegment> GetSegments()
    {
        var left = Bind.Shown.Peek().Left;
        return Editor.GetSegments(-left - Inset, Bind.Size.Peek().Width - Inset - left);
    }

    /// <summary>Gets the areas of the characters of a range that are in some glyphs, from the start of the text.</summary>
    private static PooledBuffer<RectF64> GetAreas(in FieldSegment segment, TextRange range, out int count)
    {
        range = segment.Clip(range);
        var areas = new PooledBuffer<RectF64>(8);
        count = segment.Layout.GetSelection(range, areas.Span);
        if (count > areas.Length)
        {
            areas.Dispose();
            areas = new PooledBuffer<RectF64>(count);
            count = segment.Layout.GetSelection(range, areas.Span);
        }

        foreach (ref var area in areas.Span[..count])
        {
            area = area.Offset(new SizeF64(segment.X, 0));
        }

        return areas;
    }

    /// <summary>What the picture needs beside the text.</summary>
    /// <param name="Version">The <see cref="TextEditor.Version"/>.</param>
    /// <param name="Left">Where the text starts, from the left edge of the room for it.</param>
    /// <param name="Placeholder">What is seen without a text.</param>
    /// <param name="BlinkStart">When the caret began to blink.</param>
    /// <param name="HasText">Whether the document has a text.</param>
    internal readonly record struct ShownEdit(int Version, double Left, TextLines? Placeholder, TimeSpan BlinkStart, bool HasText);
}
