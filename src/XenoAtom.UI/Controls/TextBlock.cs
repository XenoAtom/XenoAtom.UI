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
    // What the layout was made from.
    private TextLayout? _layout;
    private ThemeText _style;
    private double _maxWidth;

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

    /// <summary>What is drawn. It is written while the text is measured.</summary>
    [Bindable]
    private partial TextLayout? Layout { get; set; }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var kind = Kind is var own and not TextKind.Inherited ? own : context.TextKind;
        var style = context.Sizes.GetText(kind);
        var maxWidth = context.Constraints.MaxWidth;
        var text = Source is { } source ? source() : Text;
        try
        {
            if (_layout is null || style != _style || !IsRightFor(_layout, maxWidth) || !TextService.IsSame(text.Characters, _layout.Text, style))
            {
                _layout = context.Application.Texts.Create(text.Characters, style, maxWidth);
                (_style, _maxWidth) = (style, maxWidth);
                Layout = _layout;
            }
        }
        finally
        {
            text.Dispose();
        }

        return new SizeHints
        {
            Natural = new SizeF64(_layout.Width, _layout.Height),
            Baseline = _layout.Lines is [var line, ..] ? line.Baseline : null,
        };
    }

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        if (Layout is { } layout)
        {
            context.Text(layout, default, Color);
        }
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        semantics.Role = Role.Text;
        semantics.Name = Source is null ? Text : Bind.Layout.Peek()?.Text;
    }

    /// <summary>Gets whether the lines would end at the same places with another width.</summary>
    private bool IsRightFor(TextLayout layout, double maxWidth) => maxWidth == _maxWidth || (layout.Lines.Length <= 1 && layout.Width <= maxWidth);
}
