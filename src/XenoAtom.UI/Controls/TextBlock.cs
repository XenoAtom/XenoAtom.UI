// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>Shows a text. A line that is too long goes on in the next one.</summary>
/// <remarks>
/// <code>
/// new TextBlock(() => $"Clicked {count.Value} times")
/// </code>
/// Such a text is made again when a value in it changes. This allocates nothing, except for the glyphs of a text that is another one.
/// </remarks>
public sealed partial class TextBlock : Visual
{
    // The lines for the last questions, the newest first: a panel asks first without a limit, and then with the width that it can give.
    private Lines? _newest;
    private Lines? _older;

    /// <summary>Initializes a new instance of the <see cref="TextBlock"/> class.</summary>
    public TextBlock()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="TextBlock"/> class with a text that stays.</summary>
    /// <param name="text">The text.</param>
    public TextBlock(string? text) => Text = text;

    /// <summary>Initializes a new instance of the <see cref="TextBlock"/> class with a text that follows values.</summary>
    /// <param name="source">Writes the text. It runs again when something changes that it has read.</param>
    public TextBlock(TextSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        Source = source;
    }

    /// <summary>Gets or sets the text. It counts when there is no <see cref="Source"/>.</summary>
    [Bindable]
    public partial string? Text { get; set; }

    /// <summary>Gets or sets what writes the text, or <see langword="null"/> for <see cref="Text"/>.</summary>
    [Bindable]
    public partial TextSource? Source { get; set; }

    /// <summary>Gets or sets what the text is for. By default the visual around decides.</summary>
    [Bindable]
    public partial TextKind Kind { get; set; }

    /// <summary>Gets or sets the color. By default the visual around decides.</summary>
    [Bindable]
    public partial ThemeColor Color { get; set; }

    /// <summary>What is drawn. It is written when the text gets its size.</summary>
    [Bindable]
    internal partial TextLayout? Layout { get; set; }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var layout = ReadLines(GetStyle(context.TextKind, context.Sizes), context.Constraints.MaxWidth);
        return new SizeHints
        {
            Natural = new SizeF64(layout.Width, layout.Height),
            ShrinkX = 1,
            Baseline = layout.Lines is [var line, ..] ? line.Baseline : null,
        };
    }

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        // The newest lines have the text of now, because each change of it measures again. Only their style can be another one, when the answer for
        // this style was there from before. The function of the text runs only then a second time.
        var style = GetStyle(context.TextKind, context.Sizes);
        var width = context.Bounds.Width;
        Layout = _newest is { } newest && newest.Style == style ? GetLines(newest.Layout.Text, style, width) : ReadLines(style, width);
    }

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        if (Layout is { } layout)
        {
            context.Text(layout, new PointF64(IsRightToLeft ? Size.Width - layout.Width : 0, 0), Color);
        }
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        semantics.Role = Role.Text;
        semantics.Name = Source is null ? Text : Bind.Layout.Peek()?.Text;
    }

    private ThemeText GetStyle(TextKind inherited, ThemeSizes sizes) => sizes.GetText(Kind is var own and not TextKind.Inherited ? own : inherited);

    /// <summary>Gets the lines of the text of now.</summary>
    private TextLayout ReadLines(in ThemeText style, double maxWidth)
    {
        var text = Source is { } source ? source() : Text;
        try
        {
            return GetLines(text.Characters, style, maxWidth);
        }
        finally
        {
            text.Dispose();
        }
    }

    private TextLayout GetLines(ReadOnlySpan<char> text, in ThemeText style, double maxWidth)
    {
        // A size ends on a pixel, and there a text can lose the last bits of its width. It must not get a second line for this.
        maxWidth += RoundingTolerance / Window!.Scale;
        if (_newest is { } newest && newest.AreFor(text, style, maxWidth))
        {
            return newest.Layout;
        }

        if (_older is { } older && older.AreFor(text, style, maxWidth))
        {
            (_newest, _older) = (older, _newest);
            return older.Layout;
        }

        var layout = Window!.Application!.Texts.Create(text, style, maxWidth);
        (_newest, _older) = (new Lines(layout, style, maxWidth), _newest);
        return layout;
    }

    /// <summary>A text in lines, and what they were made from.</summary>
    private sealed record Lines(TextLayout Layout, ThemeText Style, double MaxWidth)
    {
        /// <summary>Gets whether the same text would get the same lines.</summary>
        public bool AreFor(ReadOnlySpan<char> text, in ThemeText style, double maxWidth)
            => (maxWidth == MaxWidth || (Layout.Width <= maxWidth && (maxWidth < MaxWidth || Layout.Lines.Length <= 1)))
                && style == Style
                && TextService.IsSame(text, Layout.Text, style);
    }
}
