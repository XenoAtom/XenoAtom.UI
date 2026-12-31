// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>A text to read whose parts have different looks: strong, struck, code, a color, a link. All of it wraps as one text.</summary>
/// <remarks>
/// <code>
/// new Paragraph("Read the ", new ParagraphRun("release notes") { Link = notes }, " before you ", new ParagraphRun("install") { IsStrong = true }, ".")
/// </code>
/// Tab goes from link to link. A link opens as a <see cref="Controls.Link"/> does: only <c>http</c>, <c>https</c> and <c>mailto</c>, and <see cref="LinkOpening"/> asks the app first. A text with
/// one look is a <see cref="TextBlock"/>.
/// </remarks>
public sealed partial class Paragraph : Control, ISelectableText, ITextRegion
{
    private TextLineCache _lines;
    private RunText? _text;

    // Whether the links are made again before the end of the frame.
    private bool _isLinking;

    /// <summary>Initializes a new instance of the <see cref="Paragraph"/> class.</summary>
    public Paragraph()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="Paragraph"/> class with a text that stays.</summary>
    /// <param name="runs">The parts of the text.</param>
    /// <exception cref="ArgumentException">One of them is <see langword="null"/>.</exception>
    public Paragraph(params ReadOnlySpan<ParagraphRun> runs)
    {
        foreach (var run in runs)
        {
            if (run is null)
            {
                throw new ArgumentException("A run is null.", nameof(runs));
            }
        }

        Runs = runs.ToArray();
    }

    /// <summary>
    /// Called when a link was pressed: with the pointer, with a key, or by a screen reader. A handler that sets <see cref="RoutedEventArgs.IsHandled"/> does it instead of the link, also for
    /// addresses that the link would not open.
    /// </summary>
    [RoutedEvent]
    public partial event EventHandler<LinkOpeningEventArgs>? LinkOpening;

    /// <summary>Gets or sets the parts of the text. Set another list for a change: nobody sees one in the list.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial IReadOnlyList<ParagraphRun>? Runs { get; set; }

    /// <summary>Gets or sets what the text is for. By default the visual around decides.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial TextKind Kind { get; set; }

    /// <summary>Gets or sets the color of what has none of its own. By default the visual around decides.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial ThemeColor Color { get; set; }

    /// <summary>Gets or sets what happens to a line that is longer than its place. By default it goes on in the next line.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial TextWrapping Wrapping { get; set; }

    /// <summary>Gets or sets where the lines stand when the text has more width than it needs.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial TextAlign TextAlign { get; set; }

    /// <summary>
    /// Gets or sets whether the user can select the text and copy it, with the pointer or with keys. Tab stops at the text then.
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

    /// <summary>Gets or sets what the text is for a screen reader, or <see cref="Role.None"/> for a text. A page has headings and code.</summary>
    [Bindable]
    internal partial Role ReadAs { get; set; }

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

    /// <summary>Gets the lines that are drawn, or <see langword="null"/> before the text has got its size.</summary>
    internal TextLines? Shown => Layout.Lines;

    /// <summary>Gets what is drawn.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    internal partial ShownText Layout { get; private set; }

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

    /// <inheritdoc/>
    protected internal override bool IsFocusable => Selection?.Own is not null;

    /// <summary>Gets the text with the looks of its parts.</summary>
    private RunText Text
    {
        get
        {
            var runs = Runs;
            return _text?.IsOf(runs) == true ? _text : _text = new RunText(runs);
        }
    }

    /// <summary>For a renderer: says how large the text wants to be.</summary>
    /// <param name="context">The context of <see cref="ControlRenderer{TControl}.Measure"/>.</param>
    /// <returns>The size.</returns>
    public SizeHints MeasureText(MeasureContext context)
    {
        var text = Text;
        if (!_isLinking && !HasLinksOf(text))
        {
            // The queue does this before it goes on, and then measures again.
            _isLinking = true;
            SystemWindow!.Queue.Enqueue(new LinkRun(this));
        }

        var lines = GetLines(text, context.TextKind, context.Sizes, context.Constraints.MaxWidth);
        return new SizeHints
        {
            Natural = new SizeF64(lines.Width, lines.Height),
            ShrinkX = 1,
            Baseline = lines.Lines is [var line, ..] ? line.Baseline : null,
        };
    }

    /// <summary>For a renderer: gives the text and its links their places.</summary>
    /// <param name="context">The context of <see cref="ControlRenderer{TControl}.Arrange"/>.</param>
    public void ArrangeText(ArrangeContext context)
    {
        var lines = GetLines(Text, context.TextKind, context.Sizes, context.Bounds.Width);
        Layout = new ShownText(lines, lines.Version, TextSides.Get(TextAlign, IsRightToLeft));
        foreach (var child in Children)
        {
            using var areas = GetAreas(((ParagraphLink)child).Range, out var count);
            var place = count == 0 ? default : areas.Span[0];
            if (IsRightToLeft)
            {
                // The words are where they are, and arranging counts from the right.
                var width = context.Bounds.Width;
                place = new RectF64(width - place.Right, place.Top, width - place.Left, place.Bottom);
            }

            context.Arrange(child, place, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }
    }

    /// <summary>For a renderer: draws what is selected and then the letters.</summary>
    /// <param name="context">The context of <see cref="ControlRenderer{TControl}.Render"/>.</param>
    /// <param name="ink">The color of what has none of its own.</param>
    /// <param name="isPlain">Whether all letters have this color, also those with one of their own, such as in a text that is disabled.</param>
    public void DrawText(DrawContext context, ThemeColor ink, bool isPlain)
    {
        if (Shown is { } lines)
        {
            var position = new PointF64(GetLeft(lines), 0);
            Selection?.Draw(context, lines, position);
            lines.Draw(context, position, ink, isPlain);
        }
    }

    /// <summary>For a renderer: gets the places of all runs that are code, one for each line.</summary>
    internal PooledBuffer<RectF64> GetCodeAreas(int index, out int count) => GetAreas(Text.Codes[index], out count);

    internal int CodeCount => Text.Codes.Count;

    /// <summary>Gets where a part of the text stands, without the spaces at the end of a line. A part in several lines has several areas.</summary>
    internal PooledBuffer<RectF64> GetAreas(TextRange range, out int count)
    {
        if (Shown is not { } lines)
        {
            count = 0;
            return default;
        }

        // The links can still be those of the text before.
        var length = lines.Text.Length;
        var areas = lines.GetAreas(new TextRange(Math.Min(range.Start, length), Math.Min(range.End, length)), out var all);
        var left = GetLeft(lines);
        var places = areas.Span;
        count = 0;
        foreach (var area in places[..all])
        {
            var line = lines.Lines[lines.FindLine(area.Center.Y)].Bounds;
            var (start, end) = (Math.Max(area.Left, line.Left), Math.Min(area.Right, line.Right));
            if (start < end)
            {
                places[count++] = new RectF64(start + left, area.Top, end + left, area.Bottom);
            }
        }

        return areas;
    }

    /// <summary>Asks the app what a link does.</summary>
    /// <returns>Whether the app has done it.</returns>
    internal bool RaiseLinkOpening(Uri address, string text) => HasListener(LinkOpeningEvent) && Raise(LinkOpeningEvent, new LinkOpeningEventArgs(address, text));

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetParagraph(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        var text = Text;
        semantics.Name = text.Text;
        if (IsSelectable)
        {
            semantics.States |= SemanticStates.ReadOnly;
        }

        // Some readers do not look into a text, and there would be its links.
        semantics.Role = ReadAs is var role and not Role.None ? role : text.Links.Count > 0 ? Role.Paragraph : Role.Text;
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
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        if (IsFocused)
        {
            Selection?.Own?.KeyDown(ref e);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnFocusLost() => Selection?.Own?.LoseFocus();

    /// <inheritdoc/>
    protected override void OnDetached() => Selection?.Leave();

    /// <inheritdoc/>
    protected internal override void OnFocusGot() => Selection?.Own?.GetFocus();

    /// <inheritdoc/>
    double ISelectableText.GetLeft(TextLines lines) => GetLeft(lines);

    internal double GetLeft(TextLines lines) => TextSides.GetLeft(lines, Layout.Side, Size.Width, IsRightToLeft);

    private TextLines GetLines(RunText text, TextKind inherited, ThemeSizes sizes, double maxWidth)
    {
        var style = sizes.GetText(Kind is var own and not TextKind.Inherited ? own : inherited);
        style = style.IsCapitals ? style with { Language = UIStrings.Of(this).Language } : style;

        // The side is only read when the text gets its place, which measures nothing again.
        var look = new TextLook(style) { Rules = new TextRules { Side = TextSides.Get(TextAlign, Bind.IsRightToLeft.Peek()), Wrapping = Wrapping }, Spans = text.GetSpans(style.Weight) };

        // A size ends on a pixel, and there a text can lose the last bits of its width. It must not get a second line for this.
        return _lines.Get(SystemWindow!.Application!, text.Text, look, maxWidth + (RoundingTolerance / SystemWindow.Scale));
    }

    private bool HasLinksOf(RunText text)
    {
        var children = Children;
        if (children.Length != text.Links.Count)
        {
            return false;
        }

        for (var i = 0; i < children.Length; i++)
        {
            if (!((ParagraphLink)children[i]).IsOf(text, text.Links[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Makes a visual for each link. Those that are there stay, so the keyboard does too while a text grows.</summary>
    private void MakeLinks()
    {
        _isLinking = false;
        if (SystemWindow is null)
        {
            return;
        }

        var text = Text;
        for (var i = 0; i < text.Links.Count; i++)
        {
            if (i == UntrackedChildren.Length)
            {
                AddChild(new ParagraphLink());
            }

            ((ParagraphLink)UntrackedChildren[i]).Set(text, text.Links[i]);
        }

        while (UntrackedChildren.Length > text.Links.Count)
        {
            RemoveChild(UntrackedChildren[^1]);
        }
    }

    private sealed class LinkRun(Paragraph paragraph) : Run, IVisualRun
    {
        public Visual Visual => paragraph;

        public override int Order => Phase.Build.GetOrder(paragraph.Depth);

        public override string ToString() => $"Links of {paragraph}";

        protected override void Execute()
        {
            using var untracked = Untracked();
            paragraph.MakeLinks();
        }
    }
}
