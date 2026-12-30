// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A visual that decides while the app runs what is in it: <see cref="If"/>, <see cref="ForEach{T, TKey}"/>,
/// <see cref="ComputedVisual"/> or a <see cref="Component"/>.</summary>
/// <remarks>
/// <para>
/// For the layout it is as if the content stood there itself: its alignment and its share of the room count for the panel around. Without a
/// content it takes no room and no spacing. What is set on the structure itself, such as a margin, comes around this. A structure
/// that stretches is filled by its content, unless the content has an alignment of its own.
/// </para>
/// <para>The content is there from the first frame on, and not before the structure is in a window.</para>
/// </remarks>
public abstract class Structure : Visual
{
    private BuildRun? _build;

    // What the panel around means with "Auto".
    private HorizontalAlignment _horizontal;
    private VerticalAlignment _vertical;

    private protected Structure()
    {
    }

    /// <summary>Gets the visual that is shown now, or <see langword="null"/>.</summary>
    private protected Visual? Content => GetOnlyChild();

    internal sealed override bool HasContentOnly => true;

    private protected override bool IsEmpty => Content is not { IsCollapsed: false };

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context) => Content is { } content ? context.Measure(content, context.Constraints) : default;

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        if (Content is { } content)
        {
            // Who aligns the structure itself has meant what is in it, which has the size of the content or, with Stretch, the whole room.
            var horizontal = HorizontalAlignment == HorizontalAlignment.Auto ? _horizontal : HorizontalAlignment.Stretch;
            var vertical = VerticalAlignment == VerticalAlignment.Auto ? _vertical : VerticalAlignment.Stretch;
            context.Arrange(content, context.Bounds, horizontal, vertical);
        }
    }

    /// <summary>Gets the visual whose children come and go.</summary>
    private protected virtual Visual Holder => this;

    /// <summary>Says how what is in this structure comes and goes.</summary>
    internal void SetTransition(Transition transition, Motion coming, Motion leaving)
    {
        var effects = GetEffects();
        (effects.Transition, effects.Coming, effects.Leaving) = (transition, coming, leaving);
        Holder.MoveChildren();
    }

    /// <summary>Decides what is in this structure. It runs again when something changes that it has read.</summary>
    internal abstract void UpdateContent();

    /// <summary>Decides again what is in this structure, before the next frame or in this one.</summary>
    private protected void InvalidateContent() => _build?.Invalidate();

    /// <inheritdoc/>
    internal sealed override IEnumerable<Run> GetRuns() => _build is null ? base.GetRuns() : base.GetRuns().Prepend(_build);

    /// <summary>Shows another visual. When this is not possible, nothing changes.</summary>
    private protected void SetContent(Visual? content)
    {
        if (content is null)
        {
            SetChildren([]);
        }
        else
        {
            SetChildren([content]);
        }
    }

    internal sealed override (double Grow, double Shrink) GetShares(bool isVertical)
    {
        var (grow, shrink) = base.GetShares(isVertical);
        if (Content is { } content && (double.IsNaN(grow) || double.IsNaN(shrink)))
        {
            var (contentGrow, contentShrink) = content.GetShares(isVertical);
            (grow, shrink) = (double.IsNaN(grow) ? contentGrow : grow, double.IsNaN(shrink) ? contentShrink : shrink);
        }

        return (grow, shrink);
    }

    internal sealed override VerticalAlignment GetVerticalAlignment()
        => VerticalAlignment is VerticalAlignment.Auto && Content is { } content ? content.GetVerticalAlignment() : VerticalAlignment;

    internal sealed override void SetDefaultAlignment(HorizontalAlignment horizontal, VerticalAlignment vertical)
    {
        if ((horizontal, vertical) != (_horizontal, _vertical))
        {
            (_horizontal, _vertical) = (horizontal, vertical);
            InvalidateArrange();
        }
    }

    internal sealed override void StartBuild(Window window)
    {
        _build = new BuildRun(this);
        window.Queue.Enqueue(_build);
    }

    internal sealed override void EndBuild()
    {
        _build?.Dispose();
        _build = null;
    }
}
