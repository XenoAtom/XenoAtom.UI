// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>The numbers of the lines, at the side of a <see cref="CodeEditor"/>. A press selects the line.</summary>
public sealed class EditorNumbers : EditorMargin
{
    // The numbers that have glyphs, each at the place of its last digits, so a scroll makes only those that come.
    private (int Number, ReusableTextLayout Layout)[] _numbers = [];
    private ThemeText _style;
    private TextLayoutOptions? _options;

    internal EditorNumbers(DocumentEditor editor) : base(editor)
    {
    }

    /// <inheritdoc/>
    protected override double GetWidth(double characterWidth)
    {
        // The text does not move with each line that comes. From 100 lines on, a few more digits have room already.
        var digits = 3;
        for (var count = Editor.Document.LineCount; count >= 1000; count /= 10)
        {
            digits++;
        }

        return (digits + 2) * characterWidth;
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetEditorNumbers(this);
    }

    /// <summary>For a renderer: draws the numbers.</summary>
    /// <param name="context">The context of <see cref="ControlRenderer{TControl}.Render"/>.</param>
    /// <param name="padding">The space between a number and the text.</param>
    /// <param name="ink">The color of the numbers.</param>
    /// <param name="currentInk">The color of the number of the line with the main caret.</param>
    public void DrawNumbers(DrawContext context, double padding, ThemeColor ink, ThemeColor currentInk)
    {
        _ = Editor.LinesVersion;
        var lines = Editor.Lines.Shown;
        var (texts, style, current) = (Editor.Lines.Look.Texts, Editor.Lines.Look.Style, Editor.Line);
        if (texts is null)
        {
            return;
        }

        if (_style != style || _numbers.Length < lines.Length)
        {
            Array.Resize(ref _numbers, Math.Max(_numbers.Length, lines.Length + (lines.Length / 2)));
            foreach (ref var number in _numbers.AsSpan())
            {
                number = (0, number.Layout ?? new ReusableTextLayout());
            }

            _style = style;
            _options = texts.GetOptions(style, double.PositiveInfinity, new TextRules { Wrapping = TextWrapping.NoWrap });
        }

        Span<char> digits = stackalloc char[11];
        foreach (var line in lines)
        {
            if (line.Index % EditorPart.LinesInPicture == 0)
            {
                context.BeginPicture();
            }

            var number = line.Index + 1;
            ref var made = ref _numbers[number % _numbers.Length];
            if (made.Number != number)
            {
                _ = number.TryFormat(digits, out var length, default, CultureInfo.InvariantCulture);
                texts.Build(new TextParts(digits[..length], style), _options!, made.Layout);
                made.Number = number;
            }

            context.Text(made.Layout, new PointF64(context.Bounds.Width - padding - made.Layout.Width, Editor.Lines.GetTop(line.Index) - Origin), number == current ? currentInk : ink);
        }
    }
}
