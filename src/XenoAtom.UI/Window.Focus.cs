// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Input;

namespace XenoAtom.UI;

public partial class Window
{
    private Visual? _focused;

    // Where the keyboard was when its visual went away: before the child with this index. A Tab goes on from here.
    private (Visual Parent, int Index)? _focusPlace;

    // The visual that has just lost the keyboard because it went away. Until the next frame it can come back, and another one can take its place.
    private Visual? _lostFocus;

    /// <summary>Gets the visual that has the keyboard, or <see langword="null"/>.</summary>
    [Bindable]
    public partial Visual? FocusedVisual { get; private set; }

    /// <summary>
    /// Gets whether a visual shows that it has the keyboard. It does after a key, and not after the pointer was used: then the user knows where it is.
    /// </summary>
    [Bindable]
    public partial bool IsFocusVisible { get; private set; }

    /// <summary>Gets where a key begins its way: at the visual with the keyboard, or where it was.</summary>
    internal Visual KeySource => _focused ?? GetFocusPlace()?.Parent ?? (Visual?)ModalLayer ?? Inner?.Active ?? this;

    /// <summary>Gets the visual that has the keyboard, or the place where it was.</summary>
    internal Visual? KeyPlace => _focused ?? GetFocusPlace()?.Parent;

    /// <summary>A key with Alt or Ctrl has moved the keyboard. <see cref="IsFocusVisible"/> does not follow such a key by itself, because most of them are shortcuts.</summary>
    internal void ShowFocus() => SetFocusVisible(true);

    private void SetFocusVisible(bool isVisible)
    {
        IsFocusVisible = isVisible;
        Inner?.Mirror();
    }

    /// <summary>For the side of the system window: lets a window in it know what the user would see of the keyboard.</summary>
    internal void MirrorFocus(Visual? focused, bool isFocusVisible) => (FocusedVisual, IsFocusVisible) = (focused, isFocusVisible);

    /// <summary>Remembers what has the keyboard, before the window goes to another place.</summary>
    internal void KeepFocus()
    {
        if (FocusedVisual is { } focused)
        {
            GetInput().LastFocused = focused;
        }
    }

    /// <summary>Gives the keyboard to what had it in another place.</summary>
    internal void FocusLast()
    {
        if (Input?.LastFocused is { } last && IsInPlace(this, last))
        {
            SetFocus(last);
        }
    }

    /// <summary>Gives the keyboard to a window in this one: to the visual that had it there last, or else to the window itself.</summary>
    /// <param name="root">The window, or the dialog that has to be answered first in it.</param>
    internal void FocusRoot(Visual root)
    {
        if (root is Layer)
        {
            if (!root.IsSelfOrAround(_focused))
            {
                FocusIn(root);
            }

            return;
        }

        if (!IsInPlace(root, KeySource) && (root.Input?.LastFocused is not { } last || !IsInPlace(root, last) || !SetFocus(last)))
        {
            FocusNothingIn(root);
        }
    }

    /// <summary>Takes the keyboard from the control that has it. The keys go to a window, and Tab begins at its first control.</summary>
    internal void FocusNothingIn(Visual root)
    {
        FieldHelper.Clear(ref _focusPlace);
        _lostFocus = null;
        SetFocus(null);
        if (_focused is null)
        {
            _focusPlace = (root, 0);
            Inner?.OnFocusMoved();
        }
    }

    /// <summary>Called after a visual has lost the keyboard: with it, and with the one that has it now. Somebody who needs it only for a while listens here, and no visual pays for it.</summary>
    internal event Action<Visual, Visual?>? KeyboardMoved;

    internal bool SetFocus(Visual? visual)
    {
        VerifyAccess();
        if (visual is not null)
        {
            if (!CanFocus(visual))
            {
                return false;
            }

            FieldHelper.Clear(ref _focusPlace);
            _lostFocus = null;
            visual.MarkUsed();
        }

        if (ReferenceEquals(visual, _focused))
        {
            return true;
        }

        var old = _focused;
        _focused = visual;
        FieldHelper.Clear(ref _firstKey);
        if (visual is not null)
        {
            foreach (var layer in _layers)
            {
                layer.OnFocusMoved(old, visual);
            }
        }

        try
        {
            FocusedVisual = visual;
            EndComposition(old);
            if (old is not null)
            {
                old.IsFocused = false;
                old.OnFocusLost();

                // When a menu closes, nobody has the keyboard until its owner has it again. So this is no way out of the owner.
                for (var around = visual is null ? old.PlaceParent : old.Parent; around is not null; around = visual is null ? around.PlaceParent : around.Parent)
                {
                    around.OnFocusLeft(visual);
                }

                KeyboardMoved?.Invoke(old, visual);
            }
        }
        finally
        {
            // The visual that has lost the keyboard can have given it to a third one. It can also have failed, and the new one has the keyboard nevertheless.
            if (visual is not null && ReferenceEquals(_focused, visual))
            {
                visual.IsFocused = true;
                visual.OnFocusGot();
                for (var around = visual; around is not null; around = around.PlaceParent)
                {
                    if (around.Input is { } input)
                    {
                        input.LastFocused = visual;
                    }
                }
            }
        }

        Inner?.OnFocusMoved();
        return ReferenceEquals(_focused, visual);
    }

    /// <summary>A visual goes out of its parent, and it or one in it can have the keyboard.</summary>
    /// <param name="parent">The parent.</param>
    /// <param name="index">Where the next visual will be.</param>
    /// <param name="child">The visual that goes.</param>
    internal void KeepFocusPlace(Visual parent, int index, Visual child)
    {
        if (HasFocusPlaceIn(child))
        {
            // A window in an area can have the keyboard without a control in it that has it.
            var lost = _focused ?? _lostFocus ?? (Inner?.Active is { } active && child.IsSelfOrAround(active) ? child : null);
            (_focusPlace, _lostFocus) = ((parent, index), lost);
            Application?.Loop.RequestFrame();
        }
    }

    /// <summary>What is in a control goes to another place in it. The keyboard comes back to the visual that has it now, when this one is still in the window then.</summary>
    /// <param name="control">The control, which stays.</param>
    /// <remarks>A menu of something in the control closes. A dialog of the control itself stays as it is.</remarks>
    internal void TakeFocusOutOf(Visual control)
    {
        try
        {
            CloseLayers(layer => IsInside(layer.Parent) || IsInside(layer.Anchor));
        }
        finally
        {
            // Who hears that an edit has ended can give the keyboard to another one in it, but not without an end.
            for (var i = 0; i < 100 && IsInside(_focused ?? _focusPlace?.Parent); i++)
            {
                KeepFocusPlace(control, 0, control);
                if (_focused is null)
                {
                    break;
                }

                SetFocus(null);
            }
        }

        bool IsInside(Visual? visual) => !ReferenceEquals(visual, control) && IsInPlace(control, visual);
    }

    /// <summary>Gets whether the keyboard is in a visual or in a menu of it, or was there when its own visual went away.</summary>
    internal bool HasFocusPlaceIn(Visual visual) => (_focused ?? _focusPlace?.Parent) is { } place && visual.IsSelfOrAround(place);

    /// <summary>The keyboard should go to a visual, or to one near it.</summary>
    internal void FocusNear(Visual visual)
    {
        // One that is on its way out has left its place already, and the window knows this place.
        if (ReferenceEquals(visual.SystemWindow, this) && visual.PlaceParent is { } parent && parent.UntrackedChildren.IndexOf(visual) is var index and >= 0)
        {
            (_focusPlace, _lostFocus) = ((parent, index), visual);
            Application?.Loop.RequestFrame();
        }
    }

    private bool CanFocus(Visual visual) => visual.IsFocusable && !visual.IsMadeByRenderer && visual.IsEffectivelyEnabled && visual.IsEffectivelyVisible
        && ReferenceEquals(visual.SystemWindow, this) && !visual.IsLeaving && !IsBehindModalLayer(visual);

    private bool CanStopAt(Visual visual) => visual.IsFocusStop && CanFocus(visual);

    private (Visual Parent, int Index)? GetFocusPlace()
        => _focusPlace is var (parent, index) && ReferenceEquals(parent.SystemWindow, this) && !IsBehindModalLayer(parent) ? (parent, Math.Min(index, parent.UntrackedChildren.Length)) : null;

    /// <summary>Gets whether the visual with the keyboard has gone, so the next key goes to another one, which is not known yet.</summary>
    internal bool IsFocusMoving => _lostFocus is not null || _focused is { IsEffectivelyVisible: false };

    /// <summary>Gets whether a visual gets the keyboard because another one has gone, and not because somebody wants it there.</summary>
    internal bool IsHandingFocusOver { get; private set; }

    /// <summary>What gets the keyboard until the end of the block has it only because another visual has gone.</summary>
    internal FocusHandOver HandFocusOver() => new(this);

    internal readonly ref struct FocusHandOver
    {
        private readonly Window? _window;
        private readonly bool _before;

        public FocusHandOver(Window window) => (_window, _before, window.IsHandingFocusOver) = (window, window.IsHandingFocusOver, true);

        public void Dispose() => _window?.IsHandingFocusOver = _before;
    }

    /// <summary>
    /// Gives the keyboard to the neighbor of a visual that has gone, in the same scope: first to one after it, then to one before it. Without one nobody has it, and keys go to
    /// where it was.
    /// </summary>
    /// <returns>Whether somebody has got it.</returns>
    private bool FocusNeighbor()
    {
        if (_lostFocus is not { } lost)
        {
            return false;
        }

        _lostFocus = null;
        if (_focused is not null || GetFocusPlace() is not var (parent, index))
        {
            return false;
        }

        using var handOver = HandFocusOver();
        // It has only moved to another place.
        if (SetFocus(lost) || (lost.FocusHeir is { } heir && SetFocus(heir)))
        {
            return true;
        }

        for (var around = parent; around is not null; around = around.PlaceParent)
        {
            if (around.KeepsFocus && SetFocus(around))
            {
                return true;
            }
        }

        var scope = parent;
        while (!scope.TakesWholePlace && scope is { Input: null or { FocusScope: FocusScope.None }, PlaceParent: { } around })
        {
            scope = around;
        }

        var children = parent.UntrackedChildren;
        for (var next = index < children.Length ? children[index] : GetNext(parent, scope, skipsChildren: true); next is not null; next = GetNext(next, scope))
        {
            if (CanStopAt(next))
            {
                return SetFocus(next);
            }
        }

        for (var previous = index > 0 ? GetLast(children[index - 1]) : parent; previous is not null; previous = GetPrevious(previous, scope))
        {
            if (CanStopAt(previous))
            {
                return SetFocus(previous);
            }
        }

        return false;
    }

    /// <summary>Gives the keyboard to the nearest visual around another one that can have it. When there is none, it stays where it is.</summary>
    private void FocusFrom(Visual? visual)
    {
        // The keyboard stays where it is while the user presses on a popup that cannot have it.
        for (; visual is not null; visual = visual.PlaceParent)
        {
            if (!visual.IsFocusedByPress || SetFocus(visual))
            {
                return;
            }
        }
    }

    /// <summary>Does what a key does that nobody has used.</summary>
    /// <returns><see langword="true"/> when the key caused navigation or dismissed a layer.</returns>
    private bool NavigateWith(in InputEvent input)
    {
        switch (input.Key)
        {
            case Key.Tab when input.Modifiers is KeyModifiers.None or KeyModifiers.Shift:
                return MoveFocus(isBackwards: input.Modifiers == KeyModifiers.Shift);
            case Key.F6 when input.Modifiers is KeyModifiers.None or KeyModifiers.Shift:
                return MovePane(isBackwards: input.Modifiers == KeyModifiers.Shift);
            case Key.Menu when input.Modifiers == KeyModifiers.None:
            case Key.F10 when input.Modifiers == KeyModifiers.Shift:
                return KeySource.RequestContext(position: null);
            case Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End when input.Modifiers == KeyModifiers.None:
                return MoveInGroup(input.Key);
            case Key.Escape when input.Modifiers == KeyModifiers.None:
                if (FindDismissed() is { } layer)
                {
                    layer.Close();
                    return true;
                }

                if (_focused is { IsLeftWithEscape: true, PlaceParent: { } parent } field)
                {
                    // Tab goes on after the field, and Shift+Tab goes back into it.
                    _focusPlace = (parent, parent.UntrackedChildren.IndexOf(field) + 1);
                    SetFocus(null);
                    return true;
                }

                return false;
            default:
                return Inner?.Navigate(input) == true;
        }
    }

    /// <summary>Gives the keyboard to the next stop in the order of the tree. After the last one comes the first one.</summary>
    private bool MoveFocus(bool isBackwards)
    {
        var root = GetFocusRoot();
        var (visual, isStart) = (root, true);
        if (_focused is not null)
        {
            visual = FindGroup(_focused, root) ?? _focused;
        }
        else if (GetFocusPlace() is var (parent, index))
        {
            var children = parent.UntrackedChildren;
            visual = isBackwards ? index > 0 ? GetLast(children[index - 1]) : parent : index < children.Length ? children[index] : GetLast(parent);

            // The place can be after the last one there, which is not the next stop.
            isStart = !isBackwards && index >= children.Length;
            if (!isBackwards && index > 0 && FindGroup(parent, root) is { } around and not IItemGroup && children[index - 1].IsSelfOrAround(FindIn(around)))
            {
                // The user has left the field to which the group would give the keyboard back, and Tab goes on after the group.
                (visual, isStart) = (around, true);
            }
        }

        // The second time everything was seen once.
        for (var ends = 0; ends < 2;)
        {
            var group = FindGroup(visual, root);

            // The items of a group are a stop where the group begins. Between them can be stops that are not items.
            var isPassed = group is IItemGroup && !ReferenceEquals(group, visual);
            visual = isPassed ? visual : group ?? visual;
            if (!isStart && !isPassed && (group is not null ? FindIn(group) : CanStopAt(visual) ? visual : null) is { } stop)
            {
                if (SetFocus(stop))
                {
                    stop.OnReachedByTab();
                }

                stop.ScrollIntoView();
                return true;
            }

            isStart = false;
            var next = isBackwards ? GetPrevious(visual, root) : GetNext(visual, root, skipsChildren: group is not null and not IItemGroup);
            if (next is null)
            {
                ends++;
                next = isBackwards ? GetLast(root) : root;
            }

            visual = next;
        }

        return false;
    }

    /// <summary>Finds the control in a scope to which the keyboard comes back, or the first one.</summary>
    private Visual? FindIn(Visual scope)
    {
        // A group in a group can have items that belong to the one around it.
        var (isGroup, root) = (HasScope(scope, FocusScope.Group), GetFocusRoot());
        if (scope is IItemGroup { Entry: { } entry } && CanFocus(entry))
        {
            return entry;
        }

        if (scope.Input?.LastFocused is { } last && IsInPlace(scope, last) && CanFocus(last) && Belongs(last))
        {
            return last;
        }

        for (var visual = scope; visual is not null; visual = GetNext(visual, scope))
        {
            if (CanStopAt(visual) && Belongs(visual))
            {
                return visual;
            }
        }

        return null;

        bool Belongs(Visual visual) => !isGroup || ReferenceEquals(FindGroup(visual, root), scope);
    }

    /// <summary>Finds the outer group around a visual. What is in it is one stop.</summary>
    private static Visual? FindGroup(Visual visual, Visual root)
    {
        Visual? group = null;
        for (var around = visual; around is not null; around = ReferenceEquals(around, root) ? null : around.PlaceParent)
        {
            if (HasScope(around, FocusScope.Group) && (around is not IItemGroup items || ReferenceEquals(around, visual) || items.HasItem(visual)))
            {
                group = around;
            }
        }

        return group;
    }

    /// <summary>Goes to the next control of a group in the direction of an arrow, as the user sees it. After the last one of a line comes the first one.</summary>
    private bool MoveInGroup(Key key)
    {
        if (_focused is not { IsTextTarget: false } focused)
        {
            return false;
        }

        var group = focused;
        while (group is not null && !HasScope(group, FocusScope.Group))
        {
            group = group.PlaceParent;
        }

        if (group is null)
        {
            return false;
        }

        var from = GetBounds(focused);
        var (best, bestScore) = ((Visual?)null, double.PositiveInfinity);
        for (var visual = group; visual is not null; visual = GetNext(visual, group))
        {
            if (!ReferenceEquals(visual, focused) && CanStopAt(visual))
            {
                var score = key switch
                {
                    Key.Home => best is null ? 0 : double.PositiveInfinity,
                    Key.End => 0,
                    Key.Left or Key.Right => GetScore(from.Left, from.Right, from.Top, from.Bottom, GetBounds(visual) is var to ? (to.Left, to.Right, to.Top, to.Bottom) : default, key == Key.Right),
                    _ => GetScore(from.Top, from.Bottom, from.Left, from.Right, GetBounds(visual) is var to ? (to.Top, to.Bottom, to.Left, to.Right) : default, key == Key.Down),
                };
                if (score < bestScore || (key == Key.End && score == 0))
                {
                    (best, bestScore) = (visual, score);
                }
            }
        }

        // It can be the first or the last one itself.
        if (best is not null && !(key == Key.Home && IsBefore(focused, best, group)) && !(key == Key.End && IsBefore(best, focused, group)))
        {
            SetFocus(best);
            best.ScrollIntoView();
            return true;
        }

        return false;

        static RectF64 GetBounds(Visual visual) => new(visual.GetPositionInWindow(), visual.Bind.Size.Peek());

        // A small one is near. What is not in the line comes after all that is, and what is on the other side comes last.
        static double GetScore(double start, double end, double top, double bottom, (double Start, double End, double Top, double Bottom) to, bool isForwards)
        {
            const double room = .5;
            const double beside = 1e6;
            var way = isForwards ? to.Start - end : start - to.End;
            var gap = Math.Max(0, Math.Max(to.Top - bottom, top - to.Bottom) + room);
            return way >= -room ? way + (gap > 0 ? beside + gap * 2 : 0)
                : gap > 0 ? double.PositiveInfinity
                : beside * beside + (isForwards ? to.Start : -to.End);
        }
    }

    /// <summary>Gets whether a visual comes before another one in the order of the tree.</summary>
    private static bool IsBefore(Visual visual, Visual other, Visual scope)
    {
        for (var next = scope; next is not null; next = GetNext(next, scope))
        {
            if (ReferenceEquals(next, visual))
            {
                return true;
            }

            if (ReferenceEquals(next, other))
            {
                return false;
            }
        }

        return false;
    }

    /// <summary>Goes to the next pane of the window, and of what lies above it, such as a message.</summary>
    private bool MovePane(bool isBackwards)
    {
        Visual? current = null;
        for (var visual = KeySource; visual is not null && current is null; visual = visual.PlaceParent)
        {
            current = HasScope(visual, FocusScope.Pane) ? visual : null;
        }

        var (first, last, before, after, hasPassed) = ((Visual?)null, (Visual?)null, (Visual?)null, (Visual?)null, false);
        var modal = ModalLayer;
        if (modal is null)
        {
            Search(Inner?.Active ?? this);
        }

        for (var i = modal is null ? 0 : _layers.IndexOf(modal); i < _layers.Count; i++)
        {
            Search(_layers[i]);
        }

        var pane = isBackwards ? before ?? last : after ?? first;
        if (pane is null && current is not null && GetLayer(current) is { IsPassive: true } passive && passive.GiveKeyboardBack())
        {
            return true;
        }

        if (pane is not null && FindIn(pane) is { } target)
        {
            SetFocus(target);
            target.ScrollIntoView();
            return true;
        }

        return false;

        void Search(Visual root)
        {
            for (var visual = root; visual is not null; visual = GetNext(visual, root))
            {
                if (!HasScope(visual, FocusScope.Pane))
                {
                    continue;
                }

                if (ReferenceEquals(visual, current))
                {
                    hasPassed = true;
                }
                else if (FindIn(visual) is not null)
                {
                    first ??= visual;
                    last = visual;
                    before = hasPassed ? before : visual;
                    after ??= hasPassed ? visual : null;
                }
            }
        }
    }

    internal static Layer? GetLayer(Visual visual)
    {
        var around = visual;
        while (around is not Layer && around.PlaceParent is { } parent)
        {
            around = parent;
        }

        return around as Layer;
    }

    private static bool HasScope(Visual visual, FocusScope scope) => visual.Input is { } input && (input.FocusScope & scope) != 0;

    /// <summary>Gets the next visual in the order of the tree, or <see langword="null"/> after the last one. What cannot be used has none in it.</summary>
    private static Visual? GetNext(Visual visual, Visual root, bool skipsChildren = false)
    {
        if (!skipsChildren && visual.HasTabStops && visual.Bind.IsVisible.Peek() && visual.Bind.IsEnabled.Peek() && visual.UntrackedChildren is [var first, ..])
        {
            return first;
        }

        for (; !ReferenceEquals(visual, root) && visual.PlaceParent is { } parent; visual = parent)
        {
            var siblings = parent.UntrackedChildren;
            var index = siblings.IndexOf(visual) + 1;
            if (index < siblings.Length)
            {
                return siblings[index];
            }
        }

        return null;
    }

    /// <summary>Gets the visual before another one in the order of the tree, or <see langword="null"/> before the first one.</summary>
    private static Visual? GetPrevious(Visual visual, Visual root)
    {
        if (ReferenceEquals(visual, root) || visual.PlaceParent is not { } parent)
        {
            return null;
        }

        var siblings = parent.UntrackedChildren;
        var index = siblings.IndexOf(visual) - 1;
        return index < 0 ? parent : GetLast(siblings[index]);
    }

    private static Visual GetLast(Visual visual)
    {
        while (visual.HasTabStops && visual.UntrackedChildren is [.., var last])
        {
            visual = last;
        }

        return visual;
    }
}
