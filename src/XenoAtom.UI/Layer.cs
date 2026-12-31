// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.ExceptionServices;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI;

/// <summary>
/// What lies above a window: the place of a menu, a hint or a dialog. It fills the window, and its content stands somewhere in it.
/// </summary>
/// <remarks>
/// <para>
/// In the tree it belongs to the visual that has opened it. So it inherits the theme, keys go on to its owner, and it closes when its owner leaves the
/// window. It is not one of the children of its owner, which knows nothing of it when it measures, arranges and draws. The window draws all layers after
/// its content, the last one on top.
/// </para>
/// <para>The pointer never goes from a layer to its owner: a click in a menu is no click on the button of the menu.</para>
/// </remarks>
internal sealed partial class Layer : Visual
{
    private Visual? _lastFocused;

    // Its content can close it while it comes into the window. This waits until it is there.
    private bool _isOpening;
    private CloseReason? _closesWith;

    // What is in it can close it again while it leaves.
    private bool _isClosing;

    // How much of the way of its anchor it goes: 1, or 0 where the edge of the window holds it.
    private SizeF64 _following = new(1, 1);

    /// <summary>
    /// The space that what stands at an owner keeps to each edge of the window: <c>space.sm</c> of Timbre. When the owner is nearer to the edge, its distance counts. A window of
    /// its own needs none.
    /// </summary>
    internal const double EdgeMargin = 8;

    public Layer() => SetOnlyChild(Frame = new LayerFrame(this));

    /// <summary>Called once when the layer has closed.</summary>
    public event Action<CloseReason>? Closed;

    /// <summary>Gets what lies above the window.</summary>
    public required Visual Content
    {
        get => Frame.Content!;
        init => Frame.Content = value;
    }

    /// <summary>Gets whether nothing behind it can be used: no pointer, no key and no focus goes there.</summary>
    public bool IsModal { get; init; }

    /// <summary>
    /// Gets whether it closes when the user presses outside of it, or works with another window. The press does nothing else.
    /// </summary>
    public bool IsDismissedOutside { get; init; }

    /// <summary>Gets whether it closes with a press outside of it and of its owner, or when the user works with another window, and the press still does what it does there.</summary>
    public bool PassesPress { get; init; }

    /// <summary>Gets whether a press on its content is one for it, also when what was opened in it is above it: a menu closes its submenu itself.</summary>
    public bool KeepsInnerLayers { get; init; }

    /// <summary>Gets whether it was opened in a menu, so that the pointer goes past it to the items there. A press outside of both goes to the outer one.</summary>
    public bool IsInner { get; init; }

    /// <summary>Gets whether it only says something, such as a hint. It changes nothing of what the user does, and the keyboard comes back only when it was in it.</summary>
    public bool IsPassive { get; init; }

    /// <summary>Gets whether it stands in the lower corner at the end of the lines when it has no <see cref="Anchor"/>.</summary>
    public bool IsInCorner { get; init; }

    /// <summary>Gets whether no key goes on to the owner.</summary>
    public bool KeepsKeys { get; init; }

    /// <summary>Gets or sets what says whether it still has a reason to be open, or <see langword="null"/>. Otherwise it closes with the next frame.</summary>
    public Func<bool>? HasReason { get; set; }

    /// <summary>Gets the visual at which the content stands, or <see langword="null"/> for the center of the window.</summary>
    public Visual? Anchor { get; init; }

    /// <summary>Gets a point in the <see cref="Anchor"/> at which the content stands, or <see langword="null"/> for the whole one.</summary>
    public PointF64? AnchorPoint { get; init; }

    /// <summary>Gets the space around the <see cref="Anchor"/>. On the <see cref="Side"/> it is a distance.</summary>
    public InsetsF64 AnchorMargin { get; init; }

    /// <summary>Gets the side of the <see cref="Anchor"/>. From right to left, <see cref="PopupSide.Right"/> is at the left: where a line ends.</summary>
    public PopupSide Side { get; init; }

    /// <summary>Gets what can happen when there is no room.</summary>
    public PopupChanges Changes { get; init; } = PopupChanges.Flip | PopupChanges.Slide | PopupChanges.Shrink;

    /// <summary>Gets the color over all that is behind it.</summary>
    public ThemeColor Scrim { get; init; }

    /// <summary>Gets the shadow below the content.</summary>
    public Shadow Shadow
    {
        get => HasFloatShadow ? (Scope?.Theme ?? Theme.Nocturne).FloatShadow : field;
        init;
    }

    /// <summary>Gets whether the <see cref="Shadow"/> is the <see cref="Theme.FloatShadow"/> of the theme around the owner, also after the app has changed it.</summary>
    public bool HasFloatShadow { get; init; }

    /// <summary>Gets the radius of the corners of the shadow.</summary>
    public double ShadowRadius { get; init; }

    /// <summary>Gets whether it belongs to a visual that is a secret, although its owner is another one.</summary>
    public bool IsOfSecret { get; init; }

    public bool IsOpen => SystemWindow is not null;

    /// <summary>Says how the layer comes and goes, before it opens. Its <see cref="Scrim"/> moves with it, and has room for a tenth of the window.</summary>
    public void SetTransition(Transition transition, Motion coming, Motion leaving)
    {
        var effects = GetEffects();
        (effects.Transition, effects.Coming, effects.Leaving) = (transition, coming, leaving);
    }

    /// <summary>Says how a layer of a control comes and goes when the theme lets controls move. Otherwise it does both at once. The theme of that moment counts.</summary>
    public void SetControlTransition(Transition transition, Motion coming, Motion leaving)
    {
        IsOfControl = true;
        SetTransition(transition, coming, leaving);
    }

    /// <summary>Gets whether the transition is for <see cref="Theme.AnimatesControls"/> only.</summary>
    internal bool IsOfControl { get; private set; }

    /// <summary>Gets the window in an area to which it belongs, or <see langword="null"/>. A dialog of one keeps only what is in that window.</summary>
    internal Window? InnerOwner => SystemWindow is { Inner: not null } system && Parent!.Window is { } window && !ReferenceEquals(window, system) ? window : null;

    /// <summary>Gets the content with its shadow.</summary>
    internal LayerFrame Frame { get; }

    protected internal override bool IsPointerTarget => (IsModal && InnerOwner is null) || (IsDismissedOutside && !IsInner);

    protected internal override void OnPointerMoved(ref Input.PointerEvent e)
    {
        if (ReferenceEquals(e.Source, this))
        {
            (Content as IHearsOutside)?.OnPointerMovedOutside(e.PositionInWindow);
        }
    }

    // The user can still move the window below it.
    protected internal override WindowPart? WindowPart => null;

    /// <summary>Opens the layer above all others of the window.</summary>
    /// <param name="owner">The visual to which it belongs.</param>
    /// <exception cref="InvalidOperationException">The layer is open, or the owner is not in a window.</exception>
    public void Open(Visual owner)
    {
        VerifyAccess();
        if (owner.SystemWindow is not { } window)
        {
            throw new InvalidOperationException($"{owner} is not in a window.");
        }

        if (IsOpen)
        {
            throw new InvalidOperationException($"{this} is open already.");
        }

        _lastFocused = IsPassive ? null : window.FocusedVisual;
        _isOpening = true;
        try
        {
            AttachLayer(owner);
        }
        catch
        {
            _lastFocused = null;
            DetachLayer();
            throw;
        }
        finally
        {
            _isOpening = false;
        }

        try
        {
            if (ReferenceEquals(owner.SystemWindow, window))
            {
                window.OnLayerOpened(this);
            }
        }
        catch
        {
            // The visual that had the keyboard can fail. Then nobody gets to know the layer, so nobody could close it.
            try
            {
                Close(CloseReason.Dismissed);
            }
            catch
            {
                // The first error says what has happened.
            }

            throw;
        }

        if (_closesWith is not null || !ReferenceEquals(owner.SystemWindow, window))
        {
            Close(_closesWith ?? CloseReason.Dismissed);
        }
    }

    /// <summary>Closes the layer, and those that belong to it. The keyboard goes back to where it was before.</summary>
    public void Close() => Close(CloseReason.User);

    /// <summary>The keyboard goes to another visual. A passive layer does not take it when it opens, so it learns here to whom it gives it back.</summary>
    internal void OnFocusMoved(Visual? old, Visual visual)
    {
        if (!IsPassive)
        {
            return;
        }

        if (IsSelfOrAround(visual))
        {
            if (old is not null && !IsSelfOrAround(old))
            {
                _lastFocused = old;
            }
        }
        else if (Window.GetLayer(visual) is null)
        {
            // A dialog or a menu gives it back to this layer.
            _lastFocused = null;
        }
    }

    /// <summary>The keyboard leaves a layer that stays open.</summary>
    /// <returns>Whether the visual that had it before has it again. It can have gone, also into another window.</returns>
    internal bool GiveKeyboardBack()
    {
        var last = _lastFocused;
        _lastFocused = null;
        return last?.SystemWindow is { } window && ReferenceEquals(window, SystemWindow) && window.SetFocus(last);
    }

    /// <summary>Gets whether a place in the window is on the content.</summary>
    public bool IsOnContent(PointF64 position) => new RectF64(Content.GetPositionInWindow(), Content.Size).Contains(position);

    internal void Close(CloseReason reason)
    {
        if (SystemWindow is not { } window || _isClosing)
        {
            return;
        }

        VerifyAccess();
        if (_isOpening)
        {
            _closesWith ??= reason;
            return;
        }

        (_closesWith, _isClosing) = (null, true);
        var owner = Parent;
        var hadFocus = window.FocusedVisual is null || IsSelfOrAround(window.FocusedVisual);
        window.OnLayerClosing(this);
        var view = TakeWindow();

        // Code of the app runs in each of these steps. It can fail, and the layer has to be gone and to say so in each case.
        ExceptionDispatchInfo? error = null;
        try
        {
            DetachLayer();
        }
        catch (Exception exception)
        {
            error = ExceptionDispatchInfo.Capture(exception);
        }
        finally
        {
            // The layers in this one have closed theirs, and they belong to it for the platform.
            view?.Close();
            _isClosing = false;
        }

        try
        {
            // What has left can have opened something meanwhile.
            window.ForgetLost();
        }
        catch (Exception exception)
        {
            error ??= ExceptionDispatchInfo.Capture(exception);
        }

        _hasFailed = false;
        try
        {
            // A layer in this one that has closed can have opened another one, which has the keyboard now.
            if (hadFocus && window.FocusedVisual is null && _lastFocused is { } last && !(ReferenceEquals(last.SystemWindow, window) && window.SetFocus(last)) && owner is not null)
            {
                // It has gone meanwhile.
                window.FocusNear(owner);
            }
        }
        catch (Exception exception)
        {
            error ??= ExceptionDispatchInfo.Capture(exception);
        }

        _lastFocused = null;
        try
        {
            Closed?.Invoke(reason);
        }
        catch (Exception exception)
        {
            error ??= ExceptionDispatchInfo.Capture(exception);
        }

        error?.Throw();
    }

    protected internal override void Describe(ref Semantics semantics)
    {
        semantics.IsSecret = IsOfSecret;
        if (IsModal)
        {
            semantics.Role = Role.Dialog;
            semantics.States |= SemanticStates.Modal;
        }
    }

    // The window gives it its size, and the content is measured together with its place.
    protected override SizeHints OnMeasure(MeasureContext context) => new(Size);

    protected override void OnArrange(ArrangeContext context)
    {
        var room = context.Bounds;
        RectF64 place;
        if (Anchor is { } anchor && ReferenceEquals(anchor.SystemWindow, SystemWindow))
        {
            // A window of its own can be larger than this one.
            var owner = GetAnchorArea(anchor);
            var placement = new PopupPlacement(owner.Inflate(AnchorMargin), Side, Changes) { IsRightToLeft = IsRightToLeft };
            var size = Measure(context, new SizeF64(double.PositiveInfinity, double.PositiveInfinity), out _);
            var over = Side == PopupSide.Over ? Content as ILiesOver : null;
            placement = SetLine(placement, over, size);
            var margin = context.Round(EdgeMargin);
            if (WantsWindow(placement, size, room, owner, margin))
            {
                place = WindowPlace?.Deflate(GetInsets()) ?? placement.Find(size, room);
                SetFollowing(new SizeF64(1, 1));
            }
            else
            {
                // A text that has to wrap does so before the margin.
                var natural = size.Width;
                size = Measure(context, room.Size, out var smallest);
                if (natural > room.Width && (Changes & PopupChanges.Shrink) != 0)
                {
                    var width = PopupPlacement.Shorten(natural, room.Width, 2 * margin, smallest.Width);
                    size = Measure(context, new SizeF64(width, room.Height), out smallest);
                }

                placement = SetLine(placement, over, size);
                place = placement.Find(size, room, owner, margin, smallest);

                // What the edge of the window holds does not go with its anchor. On the other side of the anchor, it does.
                var free = (placement with { Changes = placement.Changes & PopupChanges.Flip }).Find(size, room);
                SetFollowing(new SizeF64(place.Left != free.Left ? 0 : 1, place.Top != free.Top ? 0 : 1));
            }

            over?.OnPlaced(place.Top - (placement.Anchor.Top - placement.Line));
        }
        else
        {
            var size = Measure(context, room.Size, out _);
            var (width, height) = (Math.Min(size.Width, room.Width), Math.Min(size.Height, room.Height));
            var (left, top) = (room.Width - width, room.Height - height);

            // What is too high for the window goes out at its upper edge, because the newest message is the lowest.
            place = IsInCorner ? RectF64.FromSize(IsRightToLeft ? 0 : left, room.Height - size.Height, width, size.Height) : RectF64.FromSize(left / 2, top / 2, width, height);
            if (!IsInCorner && InnerOwner is { } owner)
            {
                // It asks something about this window, and goes with it.
                var center = GetArea(owner).Center;
                place = RectF64.FromSize(Math.Clamp(center.X - (width / 2), 0, left), Math.Clamp(center.Y - (height / 2), 0, top), width, height);
            }
        }

        // This is the place in the window, and the layout mirrors what it gets.
        var slot = place.Inflate(GetInsets());
        context.Arrange(Frame, IsRightToLeft ? RectF64.FromSize(room.Width - slot.Right, slot.Top, slot.Width, slot.Height) : slot, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
    }

    private RectF64 GetAnchorArea(Visual anchor)
    {
        var area = GetArea(anchor);
        if (AnchorPoint is { } point)
        {
            // No window system has a place for a popup at nothing.
            area = RectF64.FromSize(area.Left + point.X, area.Top + point.Y, 1, 1);
        }

        return area;
    }

    private static PopupPlacement SetLine(in PopupPlacement placement, ILiesOver? content, SizeF64 size)
    {
        if (content is null)
        {
            return placement;
        }

        var (line, smallest) = content.GetLine(size.Height, placement.Anchor.Height);
        return placement with { Line = line, SmallestHeight = smallest };
    }

    private void SetFollowing(SizeF64 following)
    {
        if (_following != following)
        {
            _following = following;
            SystemWindow!.InvalidateScene();
        }
    }

    /// <summary>Gets the size that the content wants and the smallest one that it can have, without its shadow.</summary>
    private SizeF64 Measure(ArrangeContext context, SizeF64 room, out SizeF64 smallest)
    {
        var insets = GetInsets().Size;
        var hints = context.Measure(Frame, new LayoutConstraints(room.Width + insets.Width, room.Height + insets.Height));
        smallest = WithoutInsets(hints.Smallest);
        return WithoutInsets(hints.Natural);

        SizeF64 WithoutInsets(SizeF64 size) => new(Math.Max(0, size.Width - insets.Width), Math.Max(0, size.Height - insets.Height));
    }

    protected override void OnRender(DrawContext context)
    {
        // That of a dialog of an inner window is over this window only, and its border draws it.
        if (!Scrim.IsInherited && InnerOwner is null)
        {
            // The window cuts it off. So its edge is never seen, also while the layer grows.
            context.Fill(context.Bounds.Inflate(Math.Max(context.Bounds.Width, context.Bounds.Height) / 10), Scrim);
        }

        if (!HasWindow)
        {
            context.Draw(Frame);
        }
    }

    /// <summary>Finds what scrolls the <see cref="Anchor"/>, also when it is in another layer that stands at something.</summary>
    /// <param name="visual">Gets where to go on. It begins with <see langword="null"/>.</param>
    /// <param name="factor">Gets how much of the way this layer goes with it: 1, or 0 where the edge of the window holds it.</param>
    /// <returns>The next one from inside to outside, or <see langword="null"/>.</returns>
    internal ScrollLink? NextScroller(ref Visual? visual, ref SizeF64 factor)
    {
        if (visual is null)
        {
            (visual, factor) = (this, new SizeF64(1, 1));
        }

        while (true)
        {
            // The platform has put a window of its own to where the anchor will be.
            if (visual is Layer layer)
            {
                factor = new SizeF64(factor.Width * layer._following.Width, factor.Height * layer._following.Height);
                visual = layer.View is null ? layer.GetAnchorBelow() : null;
            }
            else
            {
                visual = visual.PlaceParent;
            }

            if (visual?.ScrolledBy is { } scroller)
            {
                return scroller;
            }

            if (visual is null)
            {
                return null;
            }
        }
    }

    /// <summary>Gets how far the layer is seen from its place in the layout, because its anchor is still on its way.</summary>
    internal SizeF64 GetSeenShift(MotionClock clock)
    {
        var shift = default(SizeF64);
        Visual? visual = null;
        var factor = default(SizeF64);
        while (NextScroller(ref visual, ref factor) is { } scroller)
        {
            var (seen, target) = (scroller.Scroller.GetSeenShift(clock, isElastic: false), scroller.Scroller.ShiftInScene);
            shift = new SizeF64(shift.Width + ((seen.Width - target.Width) * factor.Width * scroller.Factor.Width), shift.Height + ((seen.Height - target.Height) * factor.Height * scroller.Factor.Height));
        }

        return shift;
    }

    /// <summary>Gets or sets the number of the layer in the order in which they were opened. It keeps it when it closes.</summary>
    internal long Order { get; set; }

    /// <summary>Gets the content of the <see cref="Anchor"/> when it is not in a layer above this one. So layers that stand at each other are no circle.</summary>
    private Visual? GetAnchorBelow()
    {
        if (Anchor is not { SystemWindow: not null } anchor)
        {
            return null;
        }

        var around = anchor;
        while (around.PlaceParent is { } parent)
        {
            around = parent;
        }

        return around is Layer layer && layer.Order >= Order ? null : GetContent(anchor);
    }

    /// <summary>Gets the visual at which a layer stands: for a structure what is in it.</summary>
    internal static Visual GetContent(Visual anchor)
    {
        while (anchor is { HasContentOnly: true, Children: [var content, ..] })
        {
            anchor = content;
        }

        return anchor;
    }

    /// <summary>Gets the place of a visual in the window. Unlike <see cref="Visual.GetPositionInWindow"/>, the run that reads it runs again when it moves.</summary>
    private static RectF64 GetArea(Visual anchor)
    {
        // A structure can have more room than what is in it.
        anchor = GetContent(anchor);
        double x = 0, y = 0;
        for (var visual = anchor; visual is not null; visual = visual.PlaceParent)
        {
            var position = visual.Position;
            var shift = visual.ScrolledBy?.GetShift() ?? default;
            x += position.X + shift.Width;
            y += position.Y + shift.Height;
        }

        return RectF64.FromSize(x, y, anchor.Size.Width, anchor.Size.Height);
    }
}
