// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Text;

/// <summary>Texts that a visual draws itself, by their number. Their memory is used again for the next ones, so a visual that changes all the time allocates nothing.</summary>
internal sealed class ReusableTexts
{
    private readonly List<TextLines> _lines = [];
    private int _count;
    private int _version;

    /// <summary>Gets a text by its number.</summary>
    public TextLines this[int index] => _lines[index];

    /// <summary>Gets the number of texts.</summary>
    public int Count
    {
        get => _count;
        set => _count = Math.Min(value, _count);
    }

    /// <summary>Adds a text of one line.</summary>
    /// <returns>Its number.</returns>
    public int Add(Visual visual, ReadOnlySpan<char> text, TextKind kind, double maxWidth = double.PositiveInfinity)
        => Add(visual, text, kind, new TextRules { Wrapping = TextWrapping.NoWrap, MaxLines = 1, Trimming = TextTrimming.End }, maxWidth);

    /// <summary>Adds a text.</summary>
    /// <returns>Its number.</returns>
    public int Add(Visual visual, ReadOnlySpan<char> text, TextKind kind, in TextRules rules, double maxWidth)
    {
        if (_count == _lines.Count)
        {
            _lines.Add(new TextLines(isReusable: true));
        }

        var lines = _lines[_count];
        var look = new TextLook(visual.Scope!.Sizes.GetText(kind)) { Rules = rules };
        if (lines.Version == 0 || !lines.AreFor(text, look, maxWidth))
        {
            lines.Fill(visual.SystemWindow!.Application!.Texts, text, look, maxWidth, ++_version);
        }

        return _count++;
    }

    /// <summary>Draws a text of one line with its upper left corner at a place.</summary>
    public void Draw(DrawContext context, int index, double left, double top, ThemeColor color)
    {
        var lines = _lines[index];
        lines.Draw(context, new PointF64(left - (lines.Lines is [var line, ..] ? line.Left : 0), top), color);
    }
}
