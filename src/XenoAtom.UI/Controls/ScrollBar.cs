// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI.Controls;

/// <summary>Shows how far a <see cref="ScrollViewer"/> is scrolled. The user drags its thumb, or presses beside it for a page.</summary>
/// <remarks>The window thread moves the thumb and scrolls. The scroll viewer creates its bars itself.</remarks>
public sealed partial class ScrollBar : Control
{
    // Around the track, and the shortest thumb that a hand can take.
    private const double Room = 2;
    private const double MinThumb = 24;

    private readonly ScrollViewer _viewer;

    internal ScrollBar(ScrollViewer viewer, bool isVertical) => (_viewer, IsVertical) = (viewer, isVertical);

    /// <summary>Gets whether it scrolls up and down.</summary>
    public bool IsVertical { get; }

    /// <summary>Gets whether the user has pressed on it.</summary>
    [Bindable]
    public partial bool IsPressed { get; private set; }

    /// <summary>Gets the place of the thumb when the content is at its start. It has no size when everything can be seen.</summary>
    public RectF64 Thumb
    {
        get
        {
            var (viewport, extent) = (_viewer.Viewport, _viewer.Extent);
            var bar = GetSceneBar(IsVertical ? viewport.Height : viewport.Width, IsVertical ? extent.Height : extent.Width);
            return bar.Thumb <= 0 ? default
                : IsVertical ? RectF64.FromSize(0, bar.Start, Size.Width, bar.Thumb)
                : RectF64.FromSize(IsRightToLeft ? Size.Width - bar.Start - bar.Thumb : bar.Start, 0, bar.Thumb, Size.Height);
        }
    }

    /// <summary>Gets the scroll viewer.</summary>
    internal ScrollViewer Viewer => _viewer;

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => true;

    /// <inheritdoc/>
    internal override bool IsComposable => false;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetScrollBar(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        var (offset, max) = (_viewer.Offset, _viewer.MaxOffset);
        var (value, end) = IsVertical ? (offset.Y, max.Y) : (offset.X, max.X);
        if (end > 0)
        {
            semantics.Role = Role.ScrollBar;
            semantics.Range = new SemanticRange(value, 0, end, _viewer.Step);
            semantics.Actions |= SemanticActions.Increase | SemanticActions.Decrease;
        }
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        if (request.Action is not (SemanticActions.Increase or SemanticActions.Decrease))
        {
            return base.OnAction(request);
        }

        var step = request.Action == SemanticActions.Increase ? _viewer.Step : -_viewer.Step;
        return _viewer.TryScrollBy(IsVertical ? 0 : step, IsVertical ? step : 0);
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        // The window thread has scrolled already.
        e.IsHandled = true;
        if (e.Button == PointerButton.Left)
        {
            IsPressed = true;
            CapturePointer();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e) => (IsPressed, e.IsHandled) = (false, true);

    /// <inheritdoc/>
    protected internal override void OnPointerCanceled() => IsPressed = false;

    /// <summary>Gets the bar for a scene.</summary>
    internal SceneBar GetSceneBar(double viewport, double extent)
    {
        var track = (IsVertical ? Size.Height : Size.Width) - (2 * Room);
        return !(track > 0 && extent > viewport)
            ? default
            : new SceneBar(Number, Room, track, Math.Clamp(track * viewport / extent, Math.Min(MinThumb, track), track));
    }
}
