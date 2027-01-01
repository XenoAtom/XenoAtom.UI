// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Helpers;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI;

public partial class Window
{
    // The room around a visual that is scrolled into view, so that the user sees that something comes after it.
    private const double ScrollRoom = 12;

    private (Visual Visual, Motion? Motion, RectF64? Part)? _scrollsTo;

    /// <summary>Gets or sets what makes the handler of the wheel and the fingers for a window thread. The first scroll viewer sets it, before its first scene.</summary>
    internal Func<UILoop, WindowView, MotionClock, PointerFilter>? CreateScrollInput { get; set; }

    /// <summary>The content of a scroll viewer goes somewhere else.</summary>
    internal void OnScrolled(Visual viewer)
    {
        // The window thread keeps the wheel for itself, so this is how the window hears of it.
        _hasScrolledTooltip |= IsTooltipIn(viewer);
        if (_layers.Count > 0 || _hasScrolledTooltip)
        {
            Application?.Loop.RequestFrame();
        }
    }

    /// <summary>Scrolls to a visual after the next layout. Of several only the last one counts.</summary>
    /// <param name="visual">The visual.</param>
    /// <param name="motion">How long it takes, or <see langword="null"/> when each scroll viewer does it as its theme says.</param>
    /// <param name="part">The part of the visual that should be seen, or <see langword="null"/> for all of it.</param>
    internal void ScrollLater(Visual visual, Motion? motion, RectF64? part = null)
    {
        _scrollsTo = (visual, motion, part);
        Application?.Loop.RequestFrame();
    }

    /// <summary>Does what <see cref="ScrollLater"/> has asked for, when everything has its place.</summary>
    /// <returns>Whether something was asked.</returns>
    private bool ScrollNow()
    {
        if (_scrollsTo is not var (visual, motion, part))
        {
            return false;
        }

        FieldHelper.Clear(ref _scrollsTo);
        if (!ReferenceEquals(visual.SystemWindow, this) || !visual.IsEffectivelyVisible)
        {
            return false;
        }

        var bounds = part ?? new RectF64(default, visual.Bind.Size.Peek());
        Visual? child = null;
        for (var inner = visual; inner is not null; (child, inner) = (inner, inner.PlaceParent))
        {
            var position = inner.Bind.Position.Peek();
            bounds = bounds.Offset(new SizeF64(position.X, position.Y));
            if (inner.ScrolledBy is { } scroller)
            {
                // The one around it scrolls to where the visual is then.
                bounds = bounds.Offset(scroller.ScrollTo(bounds, ScrollRoom, child is null ? 0 : inner.GetCovered(child), motion ?? scroller.Scroller.Viewer.ControlMotions.Scroll));

                if (child is not null)
                {
                    inner.OnChildShown(child);
                }

                // What the viewport cuts off cannot be seen in any case.
                var seen = RectF64.Intersect(bounds, scroller.Viewport);
                bounds = seen.Width > 0 && seen.Height > 0 ? seen : bounds;
            }

            if (inner.PlaceParent is { } around)
            {
                bounds = bounds.Offset(around.BringIntoView(bounds));
            }
        }

        return true;
    }
}
