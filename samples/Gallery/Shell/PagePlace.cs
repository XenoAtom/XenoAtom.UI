// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace Gallery.Shell;

/// <summary>The place of a page: with a margin, and in the middle of a window that is wider than the page needs.</summary>
internal sealed class PagePlace : Panel
{
    // In units with texts of 100 %. More would only make the distances larger.
    private const double MaxPageWidth = 1960;

    private const double MarginOfNarrow = 20;
    private const double MarginOfWide = 36;
    private const double WidthOfNarrow = 560;

    private readonly Visual _page;
    private Visual? _seen;
    private (SizeF64 View, double Offset, Visual? Focused) _last;

    public PagePlace(Visual page) : base(page) => _page = page;

    /// <summary>Scrolls to what the person was looking at, as far as necessary. The columns call it when they have changed.</summary>
    public void KeepInView()
    {
        // The columns can also change without this page. Then the person can have scrolled to something else before, and it stays. A page that gets shorter scrolls to its new end itself.
        using var untracked = Run.Untracked();
        if (_seen is not null && FindViewer() is { Offset.Y: var offset } viewer && (offset == _last.Offset || offset == Math.Min(_last.Offset, viewer.MaxOffset.Y)))
        {
            _seen.ScrollIntoView(Motion.None);
        }
    }

    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var room = context.Constraints.MaxWidth;
        var insets = new InsetsF64(GetMargin(room), 30, GetMargin(room), 40);
        var hints = context.Measure(_page, new LayoutConstraints(context.Round(GetPageWidth(room, context.Sizes)), double.PositiveInfinity));
        return new SizeHints(new SizeF64(double.IsInfinity(room) ? hints.Natural.Width + insets.Size.Width : room, hints.Natural.Height + insets.Size.Height)) { GrowX = 1, ShrinkX = 1 };
    }

    protected override void OnArrange(ArrangeContext context)
    {
        var room = context.Bounds.Width;
        if (FindViewer() is { } viewer)
        {
            See(viewer, new SizeF64(room, viewer.Size.Height));
        }

        var width = context.Round(GetPageWidth(room, context.Sizes));
        context.Arrange(_page, RectF64.FromSize(context.Round((room - width) / 2), 30, width, context.Bounds.Height - 70), HorizontalAlignment.Stretch, VerticalAlignment.Top);
    }

    private static double GetMargin(double room) => room < WidthOfNarrow ? MarginOfNarrow : MarginOfWide;

    private static double GetPageWidth(double room, ThemeSizes sizes) => Math.Clamp(room - (2 * GetMargin(room)), 0, MaxPageWidth * Math.Max(1, sizes.TextScale));

    /// <summary>Remembers what the person sees, before the visuals of the page get other places.</summary>
    private void See(ScrollViewer viewer, SizeF64 view)
    {
        using var untracked = Run.Untracked();
        var now = (view, viewer.Offset.Y, Window?.FocusedVisual);
        if (now == _last)
        {
            // One layout can come here several times, and only the first time everything still stands where the person saw it.
            return;
        }

        // The view has its new height already, and the person saw what was in the old one.
        var before = _last.View;
        _last = now;
        (_seen, var hasKeyboard) = FindSeen(viewer, before.Height > 0 ? before.Height : view.Height);
        if (hasKeyboard && before != default && before != view)
        {
            // Texts with more or fewer lines move the control with the keyboard too, and a lower window hides it. Of a section, the person still sees enough.
            KeepInView();
        }
    }

    private ScrollViewer? FindViewer()
    {
        for (var visual = Parent; visual is not null; visual = visual.Parent)
        {
            if (visual is ScrollViewer viewer)
            {
                return viewer;
            }
        }

        return null;
    }

    /// <summary>Finds the control with the keyboard when the person sees all of it, or else the section that takes the most of the view. At the top of the page there is nothing to keep.</summary>
    private (Visual? Seen, bool HasKeyboard) FindSeen(ScrollViewer viewer, double height)
    {
        var top = viewer.GetPositionInWindow().Y;
        var bottom = top + height;
        if (FindInPage(Window?.FocusedVisual) is { } focused && GetSeen(focused) > focused.Size.Height - 1)
        {
            return (focused, true);
        }

        var (best, most) = ((Visual?)null, 0d);
        if (viewer.Offset.Y > 0)
        {
            Visit(_page);
        }

        return (best, false);

        void Visit(Visual visual)
        {
            if (visual is Flow flow)
            {
                foreach (var child in flow.Children)
                {
                    Visit(child);
                }
            }
            else if (GetSeen(visual) is var seen && seen > most)
            {
                (best, most) = (visual, seen);
            }
        }

        double GetSeen(Visual visual)
        {
            var start = visual.GetPositionInWindow().Y;
            return Math.Min(bottom, start + visual.Size.Height) - Math.Max(top, start);
        }

        // Something in a list can be scrolled away in there. So the list counts.
        Visual? FindInPage(Visual? visual)
        {
            var found = visual;
            for (; visual is not null && !ReferenceEquals(visual, this); visual = visual.Parent)
            {
                found = visual is ScrollViewer ? visual : found;
            }

            return visual is null ? null : found;
        }
    }
}
