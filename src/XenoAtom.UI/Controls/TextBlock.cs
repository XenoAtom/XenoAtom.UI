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
public sealed partial class TextBlock : Visual
{
    // More questions than a grid in a stack has open at the same time.
    private const int MaxQuestions = 4;

    // From this change of the text on, its lines use their memory again. A text that is set once more, such as after loading, still stays.
    private const int ChangesOfALiveText = 2;

    private static readonly EventHandler<ContextRequestedEventArgs> s_openMenu = OpenMenu;

    // The lines for the last questions, the newest first: a panel asks first without a limit, and then with the width that it can give.
    private TextLines? _lines;
    private int _version;
    private TextSelection? _selection;
    private byte _changes;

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

    /// <summary>
    /// Gets or sets whether the user can select the text with the pointer, and copy it with the keys of the system or a menu. The keyboard does not stop at such a text.
    /// </summary>
    public bool IsSelectable
    {
        get => _selection is not null;
        set
        {
            VerifyAccess();
            if (value && _selection is null)
            {
                // With a cursor, the pointer finds the text.
                _selection = new TextSelection(this);
                Cursor = CursorShape.Text;
                ContextRequested += s_openMenu;
            }
            else if (!value && _selection is { } selection)
            {
                selection.End();
                _selection = null;
                Cursor = null;
                ContextRequested -= s_openMenu;
                if (IsFocused)
                {
                    Window!.SetFocus(null);
                }
            }
        }
    }

    /// <summary>Gets whether a part of the text is not shown. A function that reads it runs again when it changes, such as one for a tooltip.</summary>
    public bool IsTrimmed => Shown is { IsTrimmed: true };

    /// <summary>Gets what the user has selected, or <see langword="null"/> when nobody can select.</summary>
    internal TextSelection? Selection => _selection;

    /// <inheritdoc/>
    protected internal override bool IsFocusable => _selection is not null;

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
        var lines = _lines is { } newest && newest.Style == style ? GetLines(newest, width) : ReadLines(style, width);
        Layout = new ShownText(lines, lines.Version, GetSide(IsRightToLeft));
    }

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        if (Shown is { } lines)
        {
            var position = new PointF64(GetLeft(lines), 0);
            _selection?.Draw(context, lines, position);
            lines.Draw(context, position, Color);
        }
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        semantics.Role = Role.Text;
        semantics.Name = Source is null ? Text : Shown?.Text.ToString();
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e) => _selection?.Press(ref e);

    /// <inheritdoc/>
    protected internal override void OnPointerMoved(ref PointerEvent e) => _selection?.Move(ref e);

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e) => _selection?.Release(ref e);

    /// <inheritdoc/>
    protected internal override void OnPointerCanceled() => _selection?.Cancel();

    /// <inheritdoc/>
    protected internal override void OnFocusLost() => _selection?.LoseFocus();

    /// <inheritdoc/>
    protected override void OnDetached() => _selection?.End();

    internal override void OnFocusGot() => _selection?.GetFocus();

    /// <summary>Shows the menu of the text, except when the app has a handler of its own here.</summary>
    private static void OpenMenu(object? sender, ContextRequestedEventArgs e)
    {
        var text = (TextBlock)sender!;
        if (ReferenceEquals(text.Input!.Find(ContextRequestedEvent), s_openMenu))
        {
            text._selection?.OpenMenu(e);
        }
    }

    /// <summary>Gets where the lines start, from the left edge.</summary>
    internal double GetLeft(TextLines lines)
    {
        var side = Layout.Side;
        if (side == TextSide.Left || lines.Lines is not [var line, ..])
        {
            return 0;
        }

        // Several lines meet at their side already, so all of them move by the same. What is wider than its place goes on at the end of the line.
        var room = Size.Width - line.Width;
        var left = room < 0 ? (IsRightToLeft ? room : 0) : side == TextSide.Center ? room / 2 : room;
        return left - line.Left;
    }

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

    /// <summary>Gets the lines of a text that others have already, for another width.</summary>
    private TextLines GetLines(TextLines same, double maxWidth)
    {
        // New lines can use the memory of the old ones, where the text is.
        var text = same.Text;
        using var copy = new PooledBuffer<char>(text.Length);
        text.CopyTo(copy.Span);
        return GetLines(copy.Span[..text.Length], same.Style, maxWidth);
    }

    private TextLines GetLines(ReadOnlySpan<char> text, in ThemeText style, double maxWidth)
    {
        // A size ends on a pixel, and there a text can lose the last bits of its width. It must not get a second line for this.
        maxWidth += RoundingTolerance / Window!.Scale;

        // The side is only read when the text gets its place, which measures nothing again.
        var look = new TextLook(style)
        {
            Rules = new TextRules { Side = GetSide(Bind.IsRightToLeft.Peek()), Wrapping = Wrapping, MaxLines = Math.Max(0, MaxLines), Trimming = Trimming },
            Spans = Spans,
        };
        for (TextLines? before = null, lines = _lines; lines is not null; (before, lines) = (lines, lines.Next))
        {
            if (lines.AreFor(text, look, maxWidth))
            {
                MakeNewest(lines, before);
                return lines;
            }
        }

        if (_lines is { } newest && !newest.Has(text) && _changes < ChangesOfALiveText)
        {
            _changes++;
        }

        var application = Window.Application!;
        var free = TakeFree(text);
        if (free is null || application.Changes is not null)
        {
            // The change log tells also the text from before, so its lines have to stay as they are.
            free = new TextLines(isReusable: _changes == ChangesOfALiveText);
        }

        free.Fill(application.Texts, text, look, maxWidth, ++_version);
        (free.Next, _lines) = (_lines, free);
        return free;
    }

    private TextSide GetSide(bool isRightToLeft) => TextAlign switch
    {
        TextAlign.Center => TextSide.Center,
        TextAlign.End => isRightToLeft ? TextSide.Left : TextSide.Right,
        _ => isRightToLeft ? TextSide.Right : TextSide.Left,
    };

    /// <summary>Takes lines out of the list whose memory a text can use, and those that nobody needs any more.</summary>
    private TextLines? TakeFree(ReadOnlySpan<char> text)
    {
        TextLines? best = null, beforeBest = null, before = null;
        var count = 0;
        for (var lines = _lines; lines is not null; lines = lines.Next)
        {
            count++;
            var isOld = !lines.Has(text);
            if (isOld && !lines.IsReusable)
            {
                // Nobody asks for this text again.
                Remove(lines, before);
                count--;
                continue;
            }

            if (isOld && best is null)
            {
                (best, beforeBest) = (lines, before);
            }

            before = lines;
        }

        if (best is not null)
        {
            Remove(best, beforeBest);
        }
        else if (count == MaxQuestions)
        {
            // All have the text of now, for more widths than anybody asks for. The last one was not used for the longest time.
            TextLines last = _lines!, beforeLast = null!;
            while (last.Next is { } next)
            {
                (beforeLast, last) = (last, next);
            }

            Remove(last, beforeLast);
            best = last.IsReusable ? last : null;
        }

        return best;
    }

    private void MakeNewest(TextLines lines, TextLines? before)
    {
        if (before is not null)
        {
            Remove(lines, before);
            (lines.Next, _lines) = (_lines, lines);
        }
    }

    private void Remove(TextLines lines, TextLines? before)
    {
        if (before is null)
        {
            _lines = lines.Next;
        }
        else
        {
            before.Next = lines.Next;
        }
    }
}
