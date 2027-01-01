// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Helpers;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

// Where the lines are. There are two ways to count: the text begins at 0, and in the scroll viewer there is some space above it. While lines above the view have got another height and no frame
// has shown it, the two differ by a shift too.
public abstract partial class DocumentEditor
{
    // What is made before and after the viewport, in viewports, and when more is made.
    private const double Around = .5;
    private const double Least = .25;

    // How far lines are made ahead of a scroll that is on its way, in viewports. Behind this, the place moves on before anybody sees the line.
    private const double Ahead = 2;

    // How much is seen beside a caret at the edge, in characters.
    private const int BesideCaret = 4;

    // The parts begin at a multiple of this, so that a number is exact also in a line of 10 MB and in the middle of a million lines.
    private const double StepOfOrigin = 16_384;

    // What keeps its place on the screen, and where that was in the scroll viewer.
    private (EditorAnchor Anchor, double Place)? _kept;

    // How much of the view is below what stands in the corner, with the space around it.
    private SizeF64 _corner;

    // The space around the text that the renderer has asked for, without the one for the corner.
    private InsetsF64 _padding;

    // Whether the main caret has to come into view.
    private bool _reveals;

    // The part of the text that has glyphs, as long as the lines have this version.
    private RectF64 _made;
    private int _madeVersion = -1;

    // What the pictures show.
    private (int Version, double Top, PointF64 Origin) _shownLines = (-1, 0, default);

    /// <summary>Gets whether it is known how the text looks. It is not before the first frame.</summary>
    private bool HasLook => Lines.Look.Texts is not null;

    /// <summary>Gets how far a page goes. Two rows are seen again.</summary>
    private double PageHeight
    {
        get
        {
            var rows = Math.Max(1, Math.Floor(ScrollPart.Bind.Viewport.Peek().Height / Lines.RowHeight) - 2);
            return rows * Lines.RowHeight;
        }
    }

    /// <summary>Gets how much further down the lines are than the scroll viewer knows.</summary>
    private double Shift => _kept is var (anchor, place) ? Lines.GetPlace(anchor) + Above - place : 0;

    /// <summary>Gets the space above the text.</summary>
    private double Above => Visual.Round(Surface.Bind.Padding.Peek(), Lines.Look.Scale).Top;

    /// <summary>Gets where the text begins in the scroll viewer when it is not scrolled to the side.</summary>
    private double Before => Surface.Bind.Places.Peek().MarginWidth + Visual.Round(Surface.Bind.Padding.Peek(), Lines.Look.Scale).Left;

    /// <summary>For a renderer: measures the text and its scroll bars. The size does not depend on the letters, because an editor that grows with each one would push away what is beside it.</summary>
    /// <param name="context">The context of <see cref="ControlRenderer{TControl}.Measure"/>.</param>
    /// <param name="padding">The space around the text, which scrolls with it.</param>
    /// <returns>The size. It is as high as the text, but not less than a few rows, and not more than a page, or than its rows when it is a field.</returns>
    public SizeHints MeasureContent(MeasureContext context, InsetsF64 padding)
    {
        _padding = padding;
        if (CornerPart is null)
        {
            FieldHelper.Clear(ref _corner);
            SetPadding(padding);
        }

        var hints = context.Measure(ScrollPart, context.Constraints);

        var style = GetStyle(context.Sizes);
        var room = Visual.Round(padding, context.Scale).Size;
        var row = RoundRow(style.LineHeight, context.Scale);
        var (least, most) = NaturalRows;
        var height = Math.Clamp(hints.Natural.Height, (least * row) + room.Height, (most * row) + room.Height);
        return new SizeHints
        {
            Min = context.RoundUp(new SizeF64(0, row + room.Height)),
            Natural = context.RoundUp(new SizeF64(60 * style.Size * .6, height)),
            GrowX = IsField ? 0 : 1,
            GrowY = IsField ? 0 : 1,
            ShrinkX = 1,
            ShrinkY = 1,

            // The label of a field stands at the first line.
            Baseline = IsField ? padding.Top + SystemWindow!.Application!.Texts.GetBaseline(style) : null,
        };
    }

    /// <summary>For a renderer: arranges the text and its scroll bars, and <see cref="CornerPart"/> above the end of the first rows. While there is one, the text can be scrolled down below it, so that it hides nothing for ever.</summary>
    /// <param name="context">The context of <see cref="ControlRenderer{TControl}.Arrange"/>.</param>
    /// <param name="bounds">The place of the text and its scroll bars.</param>
    /// <param name="cornerSpace">The space around <see cref="CornerPart"/> in the bounds of the editor.</param>
    public void ArrangeContent(ArrangeContext context, RectF64 bounds, InsetsF64 cornerSpace)
    {
        if (CornerPart is { } corner)
        {
            // How high it is depends on the width that the editor gets. The one who lays it out can ask for other widths too, and each answer would change the space of the other ones.
            var place = context.Bounds.Deflate(cornerSpace);
            var needed = context.Measure(corner, new LayoutConstraints(place.Size)).Natural;
            _corner = new SizeF64(needed.Width + cornerSpace.Right, needed.Height + cornerSpace.Top);
            SetPadding(new InsetsF64(_padding.Left, _padding.Top + _corner.Height, _padding.Right, _padding.Bottom));
            context.Arrange(corner, place, HorizontalAlignment.End, VerticalAlignment.Top);
        }

        context.Arrange(ScrollPart, bounds, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
    }

    /// <summary>Sets the space around the text. What the user sees stays where it is.</summary>
    private void SetPadding(InsetsF64 padding)
    {
        using (Run.Untracked())
        {
            if (Surface.Bind.Padding.Peek().Top != padding.Top && HasLook && GetSeenTop() is { } top)
            {
                // What has just come may stand where somebody works.
                var (caret, first) = (GetMainCaretPlace(), top + Shift - Above);
                _reveals |= CornerPart is not null && caret.Bottom > first && caret.Top < first + ScrollPart.Bind.Viewport.Peek().Height;
                _kept ??= top < Above ? (Lines.GetAnchor(0), Above) : (Lines.GetAnchor(top - Above), top);
            }
        }

        Surface.Padding = padding;
    }

    /// <summary>Finds the lines that are seen, and makes their glyphs. It runs in the first phase of a frame, and again when the layout has given the editor another size.</summary>
    internal void UpdateView()
    {
        var (window, viewer) = (SystemWindow!, ScrollPart);
        var (scale, sizes, viewport) = (window.Scale, Scope!.Sizes, viewer.Viewport.Size);
        var colorizer = Colorizer;
        var theme = Surface.TextPart.Scope!.Theme;
        ReadSource();
        _ = ShownPlaceholder;
        var (wraps, tabSize, padding) = (WrapsLines, Math.Clamp(TabSize, 1, 32), Visual.Round(Surface.Padding, window.Scale));
        _ = Document.Version;
        Sync();

        var margins = 0.0;
        var style = GetStyle(sizes);
        style = style with { LineHeight = RoundRow(style.LineHeight, scale) };
        using (Run.Untracked())
        {
            Lines.Measure(window.Application!.Texts, style);
        }

        foreach (var margin in _margins)
        {
            margins += margin.UpdateWidth(Lines.CharacterWidth, scale);
        }

        var side = IsField && wraps && IsRightToLeft ? TextSide.Right : TextSide.Left;
        var room = Math.Max(Lines.CharacterWidth, viewport.Width - margins - padding.Left - padding.Right);
        using (Run.Untracked())
        {
            SetLook(new EditorLinesLook(window.Application.Texts, style, wraps && viewport.Width > 0 ? room : double.PositiveInfinity, scale, tabSize, IsCode) { Side = side });
            var part = Surface.TextPart;
            Colors.Set(colorizer, part.Scope!.GetRenderer(part) as EditorPartRenderer, theme);
            Colors.Update();
            _folds?.Update(window.Application);
            _below?.Update();
            if (_reveals && viewport.Height > 0)
            {
                _reveals = false;
                GoToCaret(viewport, room);
            }
            else if (viewport.Height > 0)
            {
                _below?.KeepShown(viewport);
            }
        }

        // The view follows the user from here on.
        var target = viewer.Offset;
        var seen = viewer.Scroller?.GetOffsetOnWay() ?? target;
        if (Math.Max(Math.Abs(seen.Y - target.Y), Math.Abs(seen.X - target.X)) * scale >= .5)
        {
            // Other lines are seen in the next frame.
            window.Application.FrameClock.Follow();
        }

        using (Run.Untracked())
        {
            ShowLines(seen, target, viewport);
            Colors.Start(window.Application);
            UpdateMatches(window.Application);
            TellPlaces(seen, margins, scale);
            UpdateHint(window.Application);
            UpdateCompletions(window.Application);
        }
    }

    /// <summary>Gets the look of the text. Lines of code are a bit farther apart than lines of an interface, because somebody reads many of them.</summary>
    private ThemeText GetStyle(ThemeSizes sizes)
    {
        var style = sizes.GetText(TextKind);
        return IsCode ? style with { LineHeight = style.LineHeight + 1 } : style;
    }

    /// <summary>A row is a whole number of pixels high.</summary>
    private static double RoundRow(double height, double scale) => Math.Max(1, Math.Round(height * scale)) / scale;

    /// <summary>Takes another look of the text. What is seen first stays at the top, also when the lines are wrapped somewhere else.</summary>
    private void SetLook(in EditorLinesLook look)
    {
        if (look == Lines.Look)
        {
            return;
        }

        var seen = GetSeenTop();
        if (!HasLook || seen is not > 0)
        {
            Lines.SetLook(look);
            _folds?.HideLines();
            FieldHelper.Clear(ref _kept);
            return;
        }

        // A place in the text is the only thing that both looks have in common.
        var y = Math.Max(0, seen.Value + Shift - Above);
        var (position, _, _) = Lines.HitTest(new PointF64(0, y));
        var rest = (y - Lines.GetCaret(position).Top) / Lines.RowHeight;
        Lines.SetLook(look);
        _folds?.HideLines();
        y = Lines.GetCaret(position).Top + (rest * Lines.RowHeight);
        _kept = (Lines.GetAnchor(y), seen.Value);
    }

    /// <summary>Gets what the user sees at the top, in the scroll viewer, or <see langword="null"/> before there is a view.</summary>
    private double? GetSeenTop() => ScrollPart.Scroller is { } scroller && ScrollPart.Bind.Viewport.Peek().Height > 0 ? scroller.GetOffsetOnWay().Y : null;

    /// <summary>Remembers what the user sees, before something changes above it. At the very start, new lines push the others down.</summary>
    private void KeepPlace()
    {
        if (_kept is null && HasLook && GetSeenTop() is > 0 and var top)
        {
            _kept = (Lines.GetAnchor(Math.Max(0, top - Above)), top);
            if (top < Above)
            {
                _kept = (_kept.Value.Anchor, Above);
            }
        }
    }

    /// <summary>
    /// Begins something that asks for places in the text. With it, lines can get glyphs that nobody has seen until now, and another height. What the user sees stays where it is.
    /// </summary>
    private void BeginLook()
    {
        ReadSource();
        Sync();
        KeepPlace();
        Surface.Invalidate();
    }

    /// <summary>What the user sees goes with the text.</summary>
    private void MovePlace(ReadOnlySpan<TextChange> changes)
    {
        if (_kept is var (anchor, place))
        {
            _kept = (EditorLines.Move(anchor, changes), place);
        }
    }

    /// <summary>Shows another text from its start.</summary>
    private void ForgetView()
    {
        FieldHelper.Clear(ref _kept);
        _reveals = false;
        if (ScrollPart.CanWriteOffset && ScrollPart.Bind.Offset.Peek() != default)
        {
            ScrollPart.ScrollTo(default, Motion.None);
        }

        Surface.Invalidate();
    }

    /// <summary>Brings the main caret into view with the next frame.</summary>
    private void Reveal()
    {
        _reveals = true;
        Surface.Invalidate();
    }

    /// <summary>Scrolls as little as necessary to show the main caret. When that is far away, it comes into the middle, so that somebody sees what is around it.</summary>
    private void GoToCaret(SizeF64 viewport, double room)
    {
        var viewer = ScrollPart;
        if (!viewer.CanWriteOffset)
        {
            return;
        }

        var offset = viewer.Bind.Offset.Peek();
        var caret = GetMainCaretPlace();
        var (x, y, above) = (GetLeft(caret), offset.Y, Above);
        var top = offset.Y + Shift - above;
        var covered = GetCovered(caret, x, viewport);
        var isOther = caret.Top < top + covered || caret.Bottom > top + viewport.Height;
        if (isOther)
        {
            var isFar = caret.Bottom < top - (viewport.Height / 2) || caret.Top > top + (viewport.Height * 1.5);
            var distance = Math.Max(0, isFar ? (viewport.Height - caret.Height) / 2 : caret.Top < top + covered ? covered : viewport.Height - caret.Height);

            // Lines that nobody has seen get their heights, and the caret stays where it is.
            Lines.Show(Lines.GetAnchor(caret.Top), distance + (viewport.Height * Around), viewport.Height - distance + (viewport.Height * Around), x, x + viewport.Width);
            caret = GetMainCaretPlace();
            x = GetLeft(caret);
            y = caret.Top < 1 ? 0 : Math.Max(0, caret.Top - distance + (caret.Top < distance - covered ? 0 : above));
            y += caret.Bottom > Lines.Height - 1 ? Visual.Round(Surface.Bind.Padding.Peek(), Lines.Look.Scale).Bottom : 0;
        }

        isOther |= x != offset.X;
        if (isOther)
        {
            FieldHelper.Clear(ref _kept);
            viewer.ScrollTo(new PointF64(x, y), Motion.None);
        }

        double GetLeft(RectF64 caret)
        {
            if (Lines.Look.Wraps)
            {
                return 0;
            }

            var beside = Math.Min(BesideCaret * Lines.CharacterWidth, room / 4);
            return caret.Left - beside < offset.X ? Math.Max(0, caret.Left - beside) : caret.Left + beside > offset.X + room ? caret.Left + beside - room : offset.X;
        }
    }

    /// <summary>Gets how much what stands in the corner hides of the view at a caret. Beside it, the first rows are seen as always.</summary>
    private double GetCovered(RectF64 caret, double x, SizeF64 viewport)
    {
        if (Bind.CornerPart.Peek() is null)
        {
            return 0;
        }

        return Before + caret.Right - x < Size.Width - _corner.Width ? 0 : Math.Min(_corner.Height, viewport.Height / 2);
    }

    /// <summary>Gets the place of the caret at which somebody writes, in the text of an input method when there is one.</summary>
    private RectF64 GetMainCaretPlace() => HasComposition ? Lines.GetComposedCaret(Math.Max(0, _composition.Caret)) : Lines.GetCaret(CaretList.Main.Caret);

    /// <summary>Makes the glyphs of the lines around the view, and of those that come into it while the text is scrolled.</summary>
    private void ShowLines(PointF64 seen, PointF64 target, SizeF64 viewport)
    {
        var top = seen.Y + Shift - Above;
        var (from, to) = (top, top + viewport.Height);
        if (target.Y > seen.Y)
        {
            to += Math.Min(target.Y - seen.Y, viewport.Height * Ahead);
        }
        else
        {
            from -= Math.Min(seen.Y - target.Y, viewport.Height * Ahead);
        }

        var (left, right) = (Math.Min(seen.X, target.X), Math.Max(seen.X, target.X) + viewport.Width);
        if (_madeVersion == Lines.Version && Covers(from, _made.Top, to, _made.Bottom, viewport.Height, Lines.Height) && Covers(left, _made.Left, right, _made.Right, viewport.Width, Lines.Width))
        {
            return;
        }

        KeepPlace();
        var anchor = Lines.GetAnchor(Math.Max(0, top));
        var before = Lines.GetPlace(anchor);
        var (above, below) = (before - from + (viewport.Height * Around), to - before + (viewport.Height * Around));
        (left, right) = (left - (viewport.Width * Around), right + (viewport.Width * Around));
        Lines.Show(anchor, above, below, left, right);
        Lines.Improve();
        var place = Lines.GetPlace(anchor);
        (_made, _madeVersion) = (new RectF64(left, place - above, right, place + below), Lines.Version);

        static bool Covers(double from, double madeFrom, double to, double madeTo, double viewport, double end)
            => Math.Max(0, from - (viewport * Least)) >= madeFrom - .01 && Math.Min(end, to + (viewport * Least)) <= madeTo + .01;
    }

    /// <summary>Tells the layout and the pictures what has changed.</summary>
    private void TellPlaces(PointF64 seen, double margins, double scale)
    {
        var last = Surface.Bind.Places.Peek();
        var moves = last.Moves;
        if (Math.Abs(Shift) * scale < .5)
        {
            FieldHelper.Clear(ref _kept);
        }
        else
        {
            moves++;
        }

        var shown = Lines.Shown;
        var (first, end) = shown.IsEmpty ? (0, -1) : (shown[0].Index, shown[^1].Index);
        var top = Lines.GetTop(first);
        var origin = new PointF64(Lines.Look.Wraps ? 0 : GetOrigin(Math.Max(0, seen.X)), GetOrigin(top));

        // Behind the longest line there is room for the caret, and somebody sees that it ends.
        var width = Lines.Look.Wraps ? 0 : Math.Max(1, Lines.Width + (BesideCaret * Lines.CharacterWidth));
        var bottom = end < 0 ? top : Lines.GetTop(end) + Lines.GetHeight(end);
        if (Lines.Look.Wraps && ShownPlaceholder is not null)
        {
            // It can be longer than the empty line, and goes on as far as there is something to see.
            var (padding, height) = (Visual.Round(Surface.Bind.Padding.Peek(), Lines.Look.Scale), ScrollPart.Bind.Viewport.Peek().Height);
            bottom = Math.Max(bottom, Math.Floor((height - padding.Top - padding.Bottom + .01) / Lines.RowHeight) * Lines.RowHeight);
        }

        Surface.Places = new EditorPlaces(origin, top, bottom, Lines.Height, width, margins,
            IsAtStart: first == 0 || !Lines.TryGetPrevious(first, out _), IsAtEnd: !Lines.TryGetNext(end, out _), moves, last.Spaces + (_below?.HaveMoved() == true ? 1 : 0));
        if (_shownLines != (Lines.Version, top, origin))
        {
            _shownLines = (Lines.Version, top, origin);
            LinesVersion = Bind.LinesVersion.Peek() + 1;
        }

        static double GetOrigin(double place) => Math.Floor(place / StepOfOrigin) * StepOfOrigin;
    }

    /// <summary>Called when the parts have their places. Scrolls so that the user sees at the same place what was there before.</summary>
    /// <param name="height">The height of the content now.</param>
    internal void Settle(double height)
    {
        if (_kept is null)
        {
            return;
        }

        var by = Shift;
        FieldHelper.Clear(ref _kept);
        if (!ScrollPart.CanWriteOffset || Math.Abs(by) * Lines.Look.Scale < .5 || GetSeenTop() is not { } seen)
        {
            return;
        }

        // What goes to the start still does so.
        var target = ScrollPart.Bind.Offset.Peek().Y;
        ScrollPart.MoveOrigin(new SizeF64(0, by), new PointF64(ScrollPart.Bind.Offset.Peek().X, target <= 0 && seen > 0 ? 0 : Math.Clamp(target + by, 0, Math.Max(0, height - ScrollPart.Bind.Viewport.Peek().Height))));
        Surface.Invalidate();
    }

    // ---- Places in the window

    /// <summary>Gets where the text begins in the window, as the user sees it now.</summary>
    private PointF64 GetTextOrigin()
    {
        var (viewer, viewport) = (ScrollPart.GetPositionInWindow(), ScrollPart.Bind.Viewport.Peek());
        var offset = ScrollPart.Scroller?.GetOffsetOnWay() ?? ScrollPart.Bind.Offset.Peek();
        return new PointF64(viewer.X + viewport.Left + Before - offset.X, viewer.Y + viewport.Top + Above - Shift - offset.Y);
    }

    /// <summary>Gets a point of the window in the text.</summary>
    private PointF64 ToText(PointF64 point)
    {
        var origin = GetTextOrigin();
        return new PointF64(point.X - origin.X, point.Y - origin.Y);
    }
}
