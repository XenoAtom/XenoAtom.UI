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
    private const double CaretWidth = 1.5;

    // Some users set a very large number, so that the caret stands still.
    private static readonly TimeSpan s_longestBlink = TimeSpan.FromMinutes(1);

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
        if (shown.Version != Editor.Version && Window is not null && Editor.Look.Texts is not null)
        {
            Shown = shown with { Version = Editor.Version, Left = FindLeft(shown.Left), HasText = Editor.Text.Length > 0 };
        }
    }

    /// <summary>Finds the place in the text at a point of this visual.</summary>
    public TextHit HitTest(PointF64 point) => Editor.Layout.HitTest(new PointF64(point.X - Inset - Bind.Shown.Peek().Left, point.Y - GetTop()));

    /// <summary>Gets the line with the caret, in this visual, and the place of the caret in it.</summary>
    public (RectF64 Line, double Caret) GetCaretLine()
    {
        // The input method can hide its caret, and its list of candidates still needs a place.
        var layout = Editor.Layout;
        var position = Editor.SeenCaret ?? new TextPosition(Editor.SeenComposition.Start);
        var line = layout.Lines[layout.GetLineIndex(position)];
        var size = Bind.Size.Peek();
        var caret = Math.Clamp(layout.GetCaret(position).Left + Bind.Shown.Peek().Left + Inset, 0, size.Width);
        return (RectF64.FromSize(0, GetTop() + line.Top, size.Width, line.Height), caret);
    }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        // The text never changes the size: a field that grows with each letter would push away what is beside it.
        SetLook(this, context.Sizes);
        var line = Editor.Layout.Lines[0];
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
        var (editor, layout, top) = (Editor, Editor.Layout, GetTop());
        var origin = new PointF64(Inset + shown.Left, top);
        if (layout.Text.IsEmpty && shown.Placeholder is { } placeholder)
        {
            placeholder.Draw(context, new PointF64(IsAtRight ? Size.Width - Inset - placeholder.Width : Inset, top), ThemeColor.InkFaint);
        }

        var isUsed = _field.IsFocused;
        if (isUsed && !IsAtRight && !layout.Text.IsEmpty && !editor.IsComposing && shown.Placeholder is { } picture && _field.FindRest() is >= 0 and var rest)
        {
            // The picture stands so that its rest begins where the text ends.
            var end = origin.X + layout.GetCaret(new TextPosition(layout.Text.Length) { IsAfterPrevious = true }).Left;
            using (context.Clipping(new RectF64(end, 0, Math.Max(end, Size.Width), Size.Height)))
            {
                picture.Draw(context, new PointF64(end - picture.GetCaret(rest).Left, top), ThemeColor.InkFaint);
            }
        }

        FillRange(context, editor.SeenSelection, origin, isUsed ? ThemeColor.AccentSoft : ThemeColor.Choice);
        context.Text(layout, origin, ThemeColor.Inherited);
        if (editor.IsComposing)
        {
            DrawComposition(context, origin);
        }

        if (isUsed && _field.ShowsCaret && editor.SeenCaret is { } position)
        {
            var caret = layout.GetCaret(position, CaretWidth).Offset(new SizeF64(origin.X, origin.Y));
            var height = Math.Min(caret.Height, 16 * context.Theme.Sizes.TextScale);
            caret = RectF64.FromSize(caret.Left - (CaretWidth / 2), caret.Top + ((caret.Height - height) / 2), CaretWidth, height);
            var time = Window!.Application!.SystemSettings.CaretBlinkTime ?? TimeSpan.FromSeconds(.5);
            if (time <= TimeSpan.Zero || time > s_longestBlink)
            {
                context.Fill(caret, ThemeColor.Accent);
                return;
            }

            // The system says how long it takes, whatever the tempo of the theme is.
            var period = new Motion(time * 2 * (context.Theme.Tempo / Motion.NormalTempo));
            using (context.Pulsing(Pulse.Blink(period) with { Start = shown.BlinkStart }))
            {
                context.Fill(caret, ThemeColor.Accent);
            }
        }
    }

    /// <summary>Gives the editor what it needs to place its text.</summary>
    /// <param name="shown">A visual in the window: this one, or the field when nothing shows the text.</param>
    /// <param name="sizes">The sizes of the theme.</param>
    internal void SetLook(Visual shown, ThemeSizes sizes)
        => Editor.Look = new EditorLook(shown.Window!.Application!.Texts, sizes.GetText(_field.IsNumeric || _field.IsCode ? TextKind.Numeric : TextKind.Body), double.PositiveInfinity);

    /// <summary>The line is in the middle, on a whole pixel.</summary>
    private double GetTop() => Round(Math.Max(0, Bind.Size.Peek().Height - Editor.Layout.Height) / 2, Window?.Scale ?? 1);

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
        var (layout, room) = (Editor.Layout, Room);
        using var untracked = Run.Untracked();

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

        using var areas = GetAreas(range, out var count);
        foreach (var area in areas.Span[..count])
        {
            context.Fill(area.Offset(new SizeF64(origin.X, origin.Y)), color);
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

        // A gap between two parts says where one ends.
        var height = isActive ? 2 : 1;
        var bottom = origin.Y + Editor.Layout.Lines[0].Baseline + 4;
        using var areas = GetAreas(range, out var count);
        foreach (var area in areas.Span[..count])
        {
            context.Fill(RectF64.FromSize(origin.X + area.Left + .5, bottom + area.Top - (height / 2d), Math.Max(1, area.Width - 1), height), isActive ? ThemeColor.Accent : ThemeColor.InkSoft);
        }
    }

    private PooledBuffer<RectF64> GetAreas(TextRange range, out int count)
    {
        var areas = new PooledBuffer<RectF64>(8);
        count = Editor.Layout.GetSelection(range, areas.Span);
        if (count > areas.Length)
        {
            areas.Dispose();
            areas = new PooledBuffer<RectF64>(count);
            count = Editor.Layout.GetSelection(range, areas.Span);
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
