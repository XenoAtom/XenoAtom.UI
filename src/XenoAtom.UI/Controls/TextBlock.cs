// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;
using XenoAtom.UI.Phases;

namespace XenoAtom.UI.Controls;

/// <summary>Shows a text. A line that is too long goes on in the next one.</summary>
/// <remarks>
/// <code>
/// new TextBlock(() => $"Clicked {count.Value} times")
/// </code>
/// Such a text is made again when a value in it changes. A text that changes for the second time gets memory that it uses again and again, so a live value
/// allocates nothing.
/// </remarks>
public sealed partial class TextBlock : Visual, ISelectableText, ITextRegion
{
    private TextLineCache _lines;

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
    [Bindable(Kind = PropertyKind.Content)]
    public partial string? Text { get; set; }

    /// <summary>Gets or sets what writes the text, or <see langword="null"/> for <see cref="Text"/>.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial TextSource? Source { get; set; }

    /// <summary>Gets or sets what the text is for. By default the visual around decides.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial TextKind Kind { get; set; }

    /// <summary>Gets or sets the color. By default the visual around decides.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial ThemeColor Color { get; set; }

    /// <summary>Gets or sets the parts with another look, in the order of the text, or <see langword="null"/>.</summary>
    /// <remarks>
    /// <code>
    /// new TextBlock("Press Start first.") { Spans = [new TextSpan(6, 5) { Weight = 650, Color = ThemeColor.AccentInk }] }
    /// </code>
    /// What begins before the end of the span before it is cut, and so is what goes beyond the text. Set another list for a change: nobody sees one in the list.
    /// </remarks>
    [Bindable(Kind = PropertyKind.Content)]
    public partial IReadOnlyList<TextSpan>? Spans { get; set; }

    /// <summary>Gets or sets what happens to a line that is longer than its place. By default it goes on in the next line.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial TextWrapping Wrapping { get; set; }

    /// <summary>Gets or sets the largest number of lines, or 0 for no limit.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial int MaxLines { get; set; }

    /// <summary>Gets or sets what is shown when the text does not fit, because of <see cref="MaxLines"/> or <see cref="Wrapping"/>. By default <c>…</c> at the end.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial TextTrimming Trimming { get; set; }

    /// <summary>
    /// Gets or sets where the lines stand when the text has more width than it needs. A text in a panel often has only its own width, and then
    /// <see cref="Visual.HorizontalAlignment"/> gives its place.
    /// </summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial TextAlign TextAlign { get; set; }

    /// <inheritdoc/>
    internal override bool UsesDrag => IsSelectable;

    /// <inheritdoc/>
    internal override TextSelector? TextSelector => Selection?.Own;

    /// <inheritdoc/>
    Visual ISelectableText.Host => this;

    /// <inheritdoc/>
    RectF64 ISelectableText.Place => RectF64.FromSize(0, 0, Bind.Size.Peek().Width, Bind.Size.Peek().Height);

    /// <inheritdoc/>
    void ITextRegion.AddTexts(TextOrder order)
    {
        if (Shown is not null)
        {
            order.Add(this);
        }
    }

    /// <inheritdoc/>
    bool ITextRegion.TakesPointerOf(Visual visual) => true;

    /// <summary>
    /// Gets or sets whether the user can select the text with the pointer, and copy it with the keys of the system or a menu. The keyboard does not stop at such a text.
    /// </summary>
    public bool IsSelectable
    {
        get => Selection?.Own is not null;
        set
        {
            VerifyAccess();
            TextSelector.SetSelectable(this, value);
        }
    }

    /// <summary>Gets whether a part of the text is not shown. A function that reads it runs again when it changes, such as one for a tooltip.</summary>
    public bool IsTrimmed => Shown is { IsTrimmed: true };

    /// <summary>Gets what the user has selected, or <see langword="null"/> when nobody can select or has done so.</summary>
    /// <remarks>An area looks here whether the text selects alone, and then selects in it.</remarks>
    [Bindable(Kind = PropertyKind.Picture, IsCorrected = true)]
    internal partial SelectedText? Selection { get; set; }

    /// <inheritdoc/>
    SelectedText? ISelectableText.Selection
    {
        get => Selection;
        set => Selection = value;
    }

    /// <inheritdoc/>
    TextLines? ISelectableText.Shown => Shown;

    /// <inheritdoc/>
    ReadOnlySpan<char> ISelectableText.Text => Shown is { } lines ? lines.Text : default;

    /// <inheritdoc/>
    protected internal override bool IsFocusable => Selection?.Own is not null;

    /// <inheritdoc/>
    internal override bool IsFocusStop => false;

    /// <summary>Gets the lines that are drawn, or <see langword="null"/> before the text has got its size.</summary>
    internal TextLines? Shown => Layout.Lines;

    /// <summary>Gets what is drawn. The change log tells its text.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    internal partial ShownText Layout { get; private set; }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var lines = ReadLines(GetStyle(context.TextKind, context.Sizes), context.Constraints.MaxWidth);
        return new SizeHints
        {
            Natural = new SizeF64(lines.Width, lines.Height),
            ShrinkX = 1,
            Baseline = lines.Lines is [var line, ..] ? line.Baseline : null,
        };
    }

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        // The newest lines have the text of now, because each change of it measures again. Only their style can be another one, when the answer for
        // this style was there from before. The function of the text runs only then a second time.
        var style = GetStyle(context.TextKind, context.Sizes);
        var width = context.Bounds.Width;
        var lines = _lines.Newest is { } newest && newest.Style == style ? _lines.Get(SystemWindow!.Application!, newest, GetLook(style), GetRoom(width)) : ReadLines(style, width);
        Layout = new ShownText(lines, lines.Version, TextSides.Get(TextAlign, IsRightToLeft));
    }

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        if (Shown is { } lines)
        {
            var position = new PointF64(GetLeft(lines), 0);
            Selection?.Draw(context, lines, position);
            lines.Draw(context, position, Color);
        }
    }

    /// <summary>Gets whether a screen reader leaves it out, or <see langword="null"/>. It is for a text of a control that is drawn before somebody sees it.</summary>
    internal Func<bool>? IsQuiet { get; init; }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        if (IsQuiet?.Invoke() == true)
        {
            return;
        }

        semantics.Role = Role.Text;
        semantics.Name = Source is null ? Text : Shown?.Text.ToString();
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e) => Selection?.Own?.Press(ref e);

    /// <inheritdoc/>
    protected internal override void OnPointerMoved(ref PointerEvent e) => Selection?.Own?.Move(ref e);

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e) => Selection?.Own?.Release(ref e);

    /// <inheritdoc/>
    protected internal override void OnPointerCanceled() => Selection?.Own?.Cancel();

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e) => Selection?.Own?.KeyDown(ref e);

    /// <inheritdoc/>
    protected internal override void OnFocusLost() => Selection?.Own?.LoseFocus();

    /// <inheritdoc/>
    protected override void OnDetached() => Selection?.Leave();

    /// <inheritdoc/>
    protected internal override void OnFocusGot() => Selection?.Own?.GetFocus();

    /// <inheritdoc/>
    double ISelectableText.GetLeft(TextLines lines) => GetLeft(lines);

    internal double GetLeft(TextLines lines) => TextSides.GetLeft(lines, Layout.Side, Size.Width, IsRightToLeft);

    private ThemeText GetStyle(TextKind inherited, ThemeSizes sizes)
    {
        var style = sizes.GetText(Kind is var own and not TextKind.Inherited ? own : inherited);
        return style.IsCapitals ? style with { Language = UIStrings.Of(this).Language } : style;
    }

    /// <summary>Gets the lines of the text of now.</summary>
    private TextLines ReadLines(in ThemeText style, double maxWidth)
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

    private TextLines GetLines(ReadOnlySpan<char> text, in ThemeText style, double maxWidth) => _lines.Get(SystemWindow!.Application!, text, GetLook(style), GetRoom(maxWidth));

    /// <summary>A size ends on a pixel, and there a text can lose the last bits of its width. It must not get a second line for this.</summary>
    private double GetRoom(double maxWidth) => maxWidth + (RoundingTolerance / SystemWindow!.Scale);

    private TextLook GetLook(in ThemeText style) => new(style)
    {
        // The side is only read when the text gets its place, which measures nothing again.
        Rules = new TextRules { Side = TextSides.Get(TextAlign, Bind.IsRightToLeft.Peek()), Wrapping = Wrapping, MaxLines = Math.Max(0, MaxLines), Trimming = Trimming },
        Spans = Spans,
    };
}
