// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Helpers;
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
    private const int MaxLines = 4;

    // From this change of the text on, its lines use their memory again. A text that is set once more, such as after loading, still stays.
    private const int ChangesOfALiveText = 2;

    // The lines for the last questions, the newest first: a panel asks first without a limit, and then with the width that it can give.
    private TextLines? _lines;
    private int _version;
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
        _ = IsRightToLeft;
        var style = GetStyle(context.TextKind, context.Sizes);
        var width = context.Bounds.Width;
        var lines = _lines is { } newest && newest.Style == style ? GetLines(newest, width) : ReadLines(style, width);
        Layout = new ShownText(lines, lines.Version);
    }

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        if (Shown is { } lines)
        {
            // From right to left, all lines end at the same place, which is the right edge.
            var left = IsRightToLeft && lines.Lines is [var line, ..] ? Size.Width - line.Left - line.Width : 0;
            lines.Draw(context, new PointF64(left, 0), Color);
        }
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        semantics.Role = Role.Text;
        semantics.Name = Source is null ? Text : Shown?.Text.ToString();
    }

    private ThemeText GetStyle(TextKind inherited, ThemeSizes sizes) => sizes.GetText(Kind is var own and not TextKind.Inherited ? own : inherited);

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
        var isAtRight = Bind.IsRightToLeft.Peek();
        for (TextLines? before = null, lines = _lines; lines is not null; (before, lines) = (lines, lines.Next))
        {
            if (lines.AreFor(text, style, maxWidth, isAtRight))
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
        var free = TakeFree(text, style, maxWidth);
        if (free is null || application.Changes is not null)
        {
            // The change log tells also the text from before, so its lines have to stay as they are.
            free = new TextLines(isReusable: _changes == ChangesOfALiveText);
        }

        free.Fill(application.Texts, text, style, maxWidth, isAtRight, ++_version);
        (free.Next, _lines) = (_lines, free);
        return free;
    }

    /// <summary>Takes lines out of the list whose memory a text can use, and those that nobody needs any more.</summary>
    private TextLines? TakeFree(ReadOnlySpan<char> text, in ThemeText style, double maxWidth)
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

            if (isOld && (best is null || lines.IsFor(style, maxWidth)))
            {
                (best, beforeBest) = (lines, before);
            }

            before = lines;
        }

        if (best is not null)
        {
            Remove(best, beforeBest);
        }
        else if (count == MaxLines)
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
