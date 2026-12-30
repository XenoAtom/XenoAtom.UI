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
    private double _width;

    public PagePlace(Visual page) : base(page) => _page = page;

    /// <summary>Scrolls to what the person was looking at, as far as necessary. The columns call it when they have changed.</summary>
    public void KeepInView() => _seen?.ScrollIntoView(Motion.None);

    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var room = context.Constraints.MaxWidth;
        var insets = new InsetsF64(GetMargin(room), 30, GetMargin(room), 40);
        var hints = context.Measure(_page, new LayoutConstraints(Math.Min(room - insets.Size.Width, GetMax(context.Sizes)), double.PositiveInfinity));
        return new SizeHints(new SizeF64(double.IsInfinity(room) ? hints.Natural.Width + insets.Size.Width : room, hints.Natural.Height + insets.Size.Height)) { GrowX = 1, ShrinkX = 1 };
    }

    protected override void OnArrange(ArrangeContext context)
    {
        // All in it still stands where it was.
        _seen = FindSeen();
        var room = context.Bounds.Width;
        if (_width != 0 && _width != room && _seen is Control)
        {
            // Texts with more or fewer lines move the control with the keyboard too. Of a section, the person still sees enough.
            KeepInView();
        }

        _width = room;
        var width = Math.Min(room - (2 * GetMargin(room)), GetMax(context.Sizes));
        context.Arrange(_page, new RectF64((room - width) / 2, 30, (room + width) / 2, context.Bounds.Height - 40), HorizontalAlignment.Stretch, VerticalAlignment.Top);
    }

    private static double GetMargin(double room) => room < WidthOfNarrow ? MarginOfNarrow : MarginOfWide;

    private static double GetMax(ThemeSizes sizes) => MaxPageWidth * Math.Max(1, sizes.TextScale);

    /// <summary>Finds the control with the keyboard when the person sees it, or else the section that takes the most of the view. At the top of the page there is nothing to keep.</summary>
    private Visual? FindSeen()
    {
        using var untracked = Run.Untracked();
        ScrollViewer? viewer = null;
        for (var visual = Parent; visual is not null && viewer is null; visual = visual.Parent)
        {
            viewer = visual as ScrollViewer;
        }

        if (viewer is null)
        {
            return null;
        }

        var top = viewer.GetPositionInWindow().Y;
        var bottom = top + viewer.Size.Height;
        if (Window?.FocusedVisual is { } focused && IsInPage(focused) && GetSeen(focused) > 0)
        {
            return focused;
        }

        var (best, most) = ((Visual?)null, 0d);
        if (viewer.Offset.Y > 0)
        {
            Visit(_page);
        }

        return best;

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

        bool IsInPage(Visual? visual)
        {
            while (visual is not null && !ReferenceEquals(visual, this))
            {
                visual = visual.Parent;
            }

            return visual is not null;
        }
    }
}
