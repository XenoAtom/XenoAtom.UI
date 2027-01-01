// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.ExceptionServices;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI;

public partial class Window
{
    // The first number of the groups around a layer, among the parts of it.
    private const int AroundPart = -4;

    // In the order in which they are drawn: the last one is on top.
    private readonly List<Layer> _layers = [];

    // Nothing in the modal layer could have the keyboard when it opened. A structure in it gets its content only with the next frame.
    private bool _focusesModal;

    // The same for a popup that takes the keyboard.
    private Visual? _focusesLater;

    /// <summary>Gets or sets what tells the menus of this window to the system, or <see langword="null"/>. A dialog turns them off.</summary>
    internal Run? MenuOwner { get; set; }

    // The number of the layer that was opened last.
    private long _lastLayer;

    internal IReadOnlyList<Layer> Layers => _layers;

    /// <summary>Gets how far above the content of the window a layer is.</summary>
    internal int IndexOf(Layer layer) => _layers.IndexOf(layer);

    /// <summary>Gets the layer that keeps everything behind it from being used.</summary>
    /// <remarks>One that belongs to a window in this one counts only while the user works with that window.</remarks>
    internal Layer? ModalLayer => FindModalLayer(Inner?.Active);

    /// <summary>Finds the dialog that has to be answered first in this window, or in a window in it.</summary>
    internal Layer? FindModalLayer(Window? inner)
    {
        for (var i = _layers.Count - 1; i >= 0; i--)
        {
            if (_layers[i] is { IsModal: true } layer && (layer.InnerOwner is not { } owner || owner.IsSelfOrAround(inner)))
            {
                return layer;
            }
        }

        return null;
    }

    /// <summary>
    /// Gets whether a visual cannot be used, because a dialog has to be answered first. The buttons of the window can be: a dialog in a window does not keep its user from
    /// putting the window away, as with a title of the system.
    /// </summary>
    internal bool IsBehindModalLayer(Visual visual)
    {
        if (Inner?.IsBlocked(visual) == true)
        {
            return true;
        }

        for (var i = _layers.Count - 1; i >= 0; i--)
        {
            if (_layers[i] is not { IsModal: true } layer)
            {
                continue;
            }

            if (layer.IsSelfOrAround(visual))
            {
                return false;
            }

            // The dialog of a window in this one keeps only what is in that window.
            if (layer.InnerOwner is not { } owner || owner.IsSelfOrAround(visual))
            {
                return visual is not Controls.WindowButton;
            }
        }

        return false;
    }

    /// <summary>Gets whether the user can come to a visual, and no dialog is over it, in this window or as a window of its own.</summary>
    internal bool CanUse(Visual visual) => !_isBlocked && !IsBehindModalLayer(visual);

    /// <summary>Gets whether the user can scroll what is in this window now. Behind a dialog, also a finger that is still there scrolls no more.</summary>
    internal bool CanScroll(Visual content) => CanUse(content);

    /// <summary>Adds the pictures of the window to a scene: its content, and the layers above it that have no window of their own.</summary>
    /// <param name="scene">The scene.</param>
    /// <param name="cover">What nobody may see in it, or <see langword="null"/> to show all.</param>
    internal void AddTo(Scene scene, SecretCover? cover = null)
    {
        if (!Motions.IsComposing)
        {
            Motions.LookAt(this);
        }

        AddTo(scene, Group!, default, around: null, cover);
        LeavingPicture.HandBack(Motions, Motions.Leaving);
        foreach (var layer in _layers)
        {
            if (layer.Group is not { } group)
            {
                continue;
            }

            if (layer.View is not null)
            {
                // What comes and goes is in the other window.
                AddTo(scene, group, layer.GetPositionInWindow(), around: null, cover);
                continue;
            }

            var follows = BeginFollowing(scene, layer);
            AddTo(scene, group, layer, layer.GetPositionInWindow(), cover);
            for (var i = 0; i < follows; i++)
            {
                scene.EndGroup();
            }
        }

        LeavingPicture.AddTo(scene, Motions.Leaving);
    }

    /// <summary>Adds what has a window of its own, at the place where the user sees it. This is for a picture of all.</summary>
    internal void AddPopupsTo(Scene scene, SecretCover? cover = null)
    {
        foreach (var layer in _layers)
        {
            if (layer.WindowPlace is { } place && layer.IsEffectivelyVisible)
            {
                // What moves in it has its place in the other window.
                Motions.LookAt(layer);
                scene.PushClip(place);
                scene.BeginGroup(new SceneGroup { Number = layer.Number, Part = AroundPart, Opacity = 1, Offset = layer.Frame.GetPositionInWindow(), IsWindow = true });
                AddPopupTo(scene, layer, cover);
                scene.EndGroup();
                scene.PopClip();
            }
        }
    }

    /// <summary>Adds the content of a layer that has a window of its own.</summary>
    internal void AddPopupTo(Scene scene, Layer layer, SecretCover? cover)
    {
        if (layer.Frame.Group is { } group)
        {
            LeavingPicture.HandBack(Motions, Motions.Leaving);
            AddTo(scene, group, layer, default, cover);
            LeavingPicture.AddTo(scene, Motions.Leaving);
        }
    }

    private void AddTo(Scene scene, RecordRun group, Layer layer, PointF64 offset, SecretCover? cover)
    {
        if (Motions.Find(layer.Number) is { } mover)
        {
            mover.BeginGroup(scene, offset, around: null);
            AddTo(scene, group, default, mover, cover);
            scene.EndGroup();
        }
        else
        {
            AddTo(scene, group, offset, around: null, cover);
        }
    }

    private static void AddTo(Scene scene, RecordRun group, PointF64 offset, Mover? around, SecretCover? cover)
    {
        if (cover is { } secrets)
        {
            group.AddCoveredTo(scene, offset, around, secrets.IsCovered, secrets.Again);
        }
        else
        {
            group.AddTo(scene, offset, around);
        }
    }

    /// <summary>
    /// A layer stands where its anchor is when the scroll has arrived. Until then, and while the app does not hear of a scroll, it goes with the anchor.
    /// </summary>
    /// <returns>The number of groups that have begun.</returns>
    private static int BeginFollowing(Scene scene, Layer layer)
    {
        var count = 0;
        Visual? visual = null;
        var factor = default(SizeF64);
        while (layer.NextScroller(ref visual, ref factor) is { } scroller)
        {
            ref readonly var scroll = ref scroller.Scroller.Scroll;
            var shift = scroller.Scroller.GetShift(scroll.Target);
            var part = new SizeF64(factor.Width * scroller.Factor.Width, factor.Height * scroller.Factor.Height);
            var group = new SceneGroup
            {
                Number = layer.Number,
                Part = AroundPart - count,
                Opacity = 1,
                Offset = new PointF64(-shift.Width * part.Width, -shift.Height * part.Height),
                Scroll = scene.FindScroll(scroll.Number),
                ScrollFactor = new SizeF64(scroll.IsRightToLeft ? part.Width : -part.Width, -part.Height),
            };
            if (group.Scroll == 0 || part == default)
            {
                continue;
            }

            scene.BeginGroup(group);
            count++;
        }

        return count;
    }

    /// <summary>Closes the layers whose anchor is scrolled out of sight, by the user or by a layout that has moved it there, and the hint of what has moved under the mouse.</summary>
    /// <returns>Whether there was one.</returns>
    private bool CloseScrolledLayers()
    {
        if (_layers.Count == 0 && !_hasScrolledTooltip)
        {
            return false;
        }

        var count = _layers.Count;
        if (_hasScrolledTooltip)
        {
            _hasScrolledTooltip = false;
            HideTooltip();
        }

        var isClosed = _layers.Count != count;
        return CloseLayers(IsScrolledAway) || isClosed;

        static bool IsScrolledAway(Layer layer)
        {
            if (layer is { IsModal: true } or not { Anchor.SystemWindow: not null })
            {
                return false;
            }

            var bounds = new RectF64(default, Layer.GetContent(layer.Anchor).Bind.Size.Peek());
            for (var visual = Layer.GetContent(layer.Anchor); visual is not null; visual = visual.PlaceParent)
            {
                var position = visual.Bind.Position.Peek();
                bounds = bounds.Offset(new SizeF64(position.X, position.Y));
                if (visual.ScrolledBy is { } scroller)
                {
                    bounds = bounds.Offset(scroller.PeekShift());
                    var viewport = scroller.Viewport;
                    if (!(bounds.Bottom > viewport.Top && bounds.Top < viewport.Bottom && bounds.Right > viewport.Left && bounds.Left < viewport.Right))
                    {
                        return true;
                    }

                    // The one around it sees only this part.
                    bounds = RectF64.Intersect(bounds, viewport);
                }
            }

            return false;
        }
    }

    /// <summary>Handles what the window of a layer tells.</summary>
    internal bool HandlePopup(Layer layer, in UIMessage message)
    {
        switch (message.Kind)
        {
            case UIMessageKind.Input:
                // For the visuals there is one window, and the popup is at a place in it.
                var place = layer.WindowPlace ?? default;
                var position = message.Input.Position;

                // Where nothing in the popup takes the pointer, the layer does, as in the window.
                var target = message.Input.Target == 0 ? GetNumber(layer) : message.Input.Target;
                return HandleInput(message.View, message.Input with { Position = new PointF64(place.Left + position.X, place.Top + position.Y), Target = target });
            case UIMessageKind.Drag:
                var origin = layer.WindowPlace ?? default;
                HandleDrag(message.Input with { Position = new PointF64(origin.Left + message.Input.Position.X, origin.Top + message.Input.Position.Y) }, message.Dropped);
                break;
            case UIMessageKind.Scrolled:
                message.View.Motions.Hear(this);
                break;
            case UIMessageKind.Resized:
                layer.OnWindowResized(message.Metrics, message.MetricsVersion);
                break;
            case UIMessageKind.StateChanged:
                layer.IsWindowCovered = (message.State & (WindowState.Hidden | WindowState.Covered)) != 0;
                WatchStates();
                break;
            case UIMessageKind.SceneSeen:
                OnSceneSeen(message.View, message.SceneNumber, message.Time);
                break;
            case UIMessageKind.CloseRequested:
                layer.Close(CloseReason.Dismissed);
                break;
        }

        return false;
    }

    /// <summary>Opens and changes the windows of the layers, after the layout.</summary>
    /// <returns>Whether pictures have to be made anew.</returns>
    private bool UpdatePopups()
    {
        var isChanged = false;
        for (var i = 0; i < _layers.Count; i++)
        {
            isChanged |= _layers[i].UpdateWindow();
        }

        return isChanged;
    }

    /// <summary>Finds the color with which the dialog of a window in this one covers it, or <see langword="null"/> without one.</summary>
    internal ThemeColor? FindScrim(Window inner)
    {
        var layer = _layers.FindLast(layer => layer.IsModal && !layer.Scrim.IsInherited && ReferenceEquals(layer.InnerOwner, inner));
        return layer?.Scrim;
    }

    internal void OnLayerOpened(Layer layer)
    {
        layer.Size = Size;
        layer.Order = ++_lastLayer;

        // What belongs to something behind a dialog is behind it too, such as a message that comes meanwhile. A dialog itself is always on top.
        var own = layer.IsModal ? _layers.Count - 1 : _layers.FindLastIndex(other => other.IsModal && other.IsSelfOrAround(layer));
        var dialog = _layers.FindIndex(own + 1, other => other.IsModal && (other.InnerOwner is not { } inner || inner.IsSelfOrAround(layer)));
        _layers.Insert(dialog < 0 ? _layers.Count : dialog, layer);
        if (layer.Effects is not null)
        {
            Motions.Get(layer, owner: layer);
        }

        InvalidateGroups();
        if (!layer.IsPassive)
        {
            HideTooltip();
        }

        if (!layer.IsModal)
        {
            return;
        }

        MenuOwner?.Invalidate();

        Inner?.ShowDialogs();
        if (layer.InnerOwner is { } owner && !owner.IsSelfOrAround(Inner!.Active) && !owner.IsSelfOrAround(_captured))
        {
            // The user works with another window, which goes on. The dialog gets the keyboard when they come back.
            return;
        }

        // What is behind it must not go on with a press or a key.
        CancelPointer();

        SetFocus(null);
        MoveFocus(isBackwards: false);
        _focusesModal = _focused is null;
    }

    /// <summary>Gives the keyboard to the first control in what has just come, such as a popup or the page of a tab. A structure in it gets its content only with the next frame.</summary>
    internal void FocusIn(Visual visual) => _focusesLater = (visual.WantedFocus is not { } target || visual.IsSelfOrAround(target)) && FocusFirst(visual) ? null : visual;

    /// <summary>Gives the keyboard to the first control in a visual, as Tab does.</summary>
    internal bool FocusFirst(Visual visual)
    {
        if (visual.WantedFocus is { } target && visual.IsSelfOrAround(target) && FocusFirst(target))
        {
            return true;
        }

        // A group in it, such as radio buttons, says itself which of its items this is.
        if (FindIn(visual) is not { } first || !SetFocus(FindGroup(first, visual) is { } group && !ReferenceEquals(group, visual) ? FindIn(group) ?? first : first))
        {
            return false;
        }

        // The user has not chosen a place in the text of a field.
        _focused!.OnReachedByTab();
        _focused.ScrollIntoView();
        return true;
    }

    /// <summary>Gives the keyboard to a dialog or a popup whose content was not there when it opened.</summary>
    private void FocusModal()
    {
        if (_focusesLater is { } visual)
        {
            _focusesLater = null;
            if (ReferenceEquals(visual.SystemWindow, this) && !visual.IsSelfOrAround(_focused))
            {
                FocusFirst(visual);
            }
        }

        if (_focusesModal)
        {
            _focusesModal = false;
            if (_focused is null && ModalLayer is not null)
            {
                MoveFocus(isBackwards: false);
            }
        }
    }

    /// <summary>A layer is about to leave. Those that belong to it leave before, when its visuals do.</summary>
    internal void OnLayerClosing(Layer layer)
    {
        _layers.Remove(layer);
        if (layer.IsModal)
        {
            MenuOwner?.Invalidate();
            Inner?.ShowDialogs();

            // A popup behind the dialog can have a window of its own again.
            foreach (var other in _layers)
            {
                other.InvalidateArrange();
                other.Group?.Invalidate();
            }
        }

        if (_pointerView is not null && ReferenceEquals(layer.View, _pointerView))
        {
            _pointerView = null;
        }

        InvalidateGroups();
        InvalidateScene();
        WatchStates();
    }

    /// <summary>Closes the layers that belong to a visual which leaves the window, or stand at it.</summary>
    private void CloseLayersOf(Visual visual)
    {
        // As CloseLayers, without a function for each visual that leaves.
        var last = _lastLayer;
        ExceptionDispatchInfo? error = null;
        for (var i = _layers.Count - 1; i >= 0; i--)
        {
            var layer = _layers[i];
            if (layer.Order <= last && (ReferenceEquals(layer.Parent, visual) || ReferenceEquals(layer.Anchor, visual)))
            {
                Dismiss(layer, ref error);
                i = _layers.Count;
            }
        }

        error?.Throw();
    }

    /// <summary>Closes the layers over which the user has pressed, down to one that is below the pointer.</summary>
    /// <param name="target">What is below the pointer. What is open can give the press to another visual.</param>
    /// <param name="position">The place in the window.</param>
    /// <returns>Whether the press is used up.</returns>
    private bool DismissLayers(ref Visual? target, PointF64 position)
    {
        if (target is null)
        {
            return false;
        }

        // In a popup with a window of its own the user presses past what is above it.
        var root = target;
        while (root.PlaceParent is { } parent)
        {
            root = parent;
        }

        var index = root is Layer layer ? IndexOf(layer) : -1;
        var above = FindDismissed();
        if (target is not Layer { IsDismissedOutside: true } && (above is null || IndexOf(above) <= index || (root is Layer { KeepsInnerLayers: true } && root.IsSelfOrAround(above))))
        {
            return false;
        }

        if (target is Layer { Content: IHearsOutside content } && content.OnPressedOutside(position, out var next))
        {
            target = next;
            return next is null;
        }

        // The one that a handler opens for the one that closes stays.
        var last = _lastLayer;
        ExceptionDispatchInfo? error = null;
        while (FindDismissed(last) is { } top && !top.IsOnContent(position))
        {
            Dismiss(top, ref error);
        }

        error?.Throw();
        return true;
    }

    /// <summary>Closes the layers that let a press pass, unless it is on them or on the visual to which they belong.</summary>
    private void ClosePassed(Visual? target)
    {
        // Without a function when there is none.
        if (_layers.Exists(static layer => layer.PassesPress))
        {
            Close(target);
        }

        void Close(Visual? target) => CloseLayers(layer => layer.PassesPress && !layer.IsSelfOrAround(target) && layer.Parent?.IsSelfOrAround(target) != true);
    }

    /// <summary>Finds what closes with a press outside of it or with Escape. A hint above a menu does not count, and a dialog keeps what is behind it.</summary>
    /// <param name="last">The number of the last layer that counts.</param>
    private Layer? FindDismissed(long last = long.MaxValue)
    {
        for (var i = _layers.Count - 1; i >= 0; i--)
        {
            if (_layers[i].Order > last)
            {
                continue;
            }

            if (_layers[i].IsDismissedOutside)
            {
                return _layers[i];
            }

            if (_layers[i].IsModal)
            {
                break;
            }
        }

        return null;
    }

    /// <summary>The user works with another window or with a menu of the system, so what is only open for a moment closes.</summary>
    internal void DismissLayers() => CloseLayers(static layer => layer.IsDismissedOutside || layer.PassesPress);

    /// <summary>The keyboard goes to a bar with menus, so what is only open for a moment closes, but not a popup with the bar in it.</summary>
    internal void DismissLayersBeside(Visual visual) => CloseLayers(layer => layer.IsDismissedOutside && !layer.IsSelfOrAround(visual));

    /// <summary>
    /// Closes the layers of one kind, the inner ones first. One that a handler opens meanwhile stays: with one that opens itself again there would be no end. An
    /// error of a handler comes out when all have closed.
    /// </summary>
    /// <returns>Whether there was one.</returns>
    private bool CloseLayers(Predicate<Layer> isMeant)
    {
        var isClosed = false;
        var last = _lastLayer;
        ExceptionDispatchInfo? error = null;
        for (var i = _layers.Count - 1; i >= 0; i--)
        {
            var layer = _layers[i];
            if (layer.Order <= last && isMeant(layer))
            {
                Dismiss(layer, ref error);
                isClosed = true;

                // Others can have gone with it.
                i = _layers.Count;
            }
        }

        error?.Throw();
        return isClosed;
    }

    private static void Dismiss(Layer layer, ref ExceptionDispatchInfo? error)
    {
        try
        {
            layer.Close(CloseReason.Dismissed);
        }
        catch (Exception exception)
        {
            error ??= ExceptionDispatchInfo.Capture(exception);
        }
    }

    /// <summary>Gets whether something is open that closes with a press outside of it, above the dialog if there is one.</summary>
    internal bool HasDismissed => FindDismissed() is not null;

    /// <summary>
    /// Closes all menus and popups, because a dialog opens. It has no window of its own, so one of them that has could lie over it.
    /// </summary>
    /// <param name="onlyBlocked">Whether those stay that the user can still use, such as the ones of another window in an area.</param>
    internal void CloseFloats(bool onlyBlocked = false)
    {
        // A handler can open the next menu for the one that has closed. One that does it each time is not stopped here.
        for (var round = 0; round < 4 && CloseLayers(layer => layer is { IsModal: false, Anchor: not null } && (!onlyBlocked || IsBehindModalLayer(layer))); round++)
        {
        }
    }

    /// <summary>Gets where the focus goes around: the layer with the focus, the modal one, or the window.</summary>
    private Visual GetFocusRoot()
    {
        for (var visual = _focused ?? GetFocusPlace()?.Parent; visual is not null; visual = visual.Parent)
        {
            if (visual is Layer || visual is Window)
            {
                return visual;
            }
        }

        return (Visual?)ModalLayer ?? Inner?.Active ?? this;
    }
}
