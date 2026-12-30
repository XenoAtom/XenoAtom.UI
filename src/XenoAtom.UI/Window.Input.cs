// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI;

public partial class Window
{
    private readonly Dictionary<int, Visual> _targets = [];
    private Visual? _focused;
    private Visual? _hovered;
    private WindowView? _pointerView;
    private Visual? _captured;
    private PointerButton _capturedButton;
    private PointerButton _pressedButton;

    // The mouse, or one of the fingers.
    private (PointerKind Kind, long Id) _capturedPointer;
    private (PointerKind Kind, long Id) _pressedPointer;

    /// <summary>Gets the visual that has the keyboard, or <see langword="null"/>.</summary>
    public Visual? FocusedVisual => _focused;

    /// <summary>
    /// Gets whether a visual shows that it has the keyboard. It does after a key, and not after the pointer was used: then the user knows where it is.
    /// </summary>
    [Bindable]
    public partial bool IsFocusVisible { get; private set; }

    /// <summary>Gets where the mouse is, or <see langword="null"/> when it is not over the window.</summary>
    internal PointF64? PointerPosition { get; private set; }

    /// <summary>Handles an event of the window system, and tells the logs which event it is.</summary>
    internal void HandleInput(WindowView view, in InputEvent input)
    {
        // A handler can close this window.
        var application = Application!;
        application.Changes?.BeginInput(this, input);
        Frames?.BeginInput(input.Kind, input.Time);
        var actedAt = PersonActedAt;
        PersonActedAt = input.IsFromProgram ? null : input.Time;
        try
        {
            Dispatch(view, input);
        }
        finally
        {
            PersonActedAt = actedAt;

            // Also after a handler that has failed: what comes later is not because of this input.
            Frames?.EndInput();
            application.Changes?.EndInput();
        }
    }

    /// <summary>Handles a text of the window system, and tells the logs that there is one. They do not get to know the text.</summary>
    internal void HandleText(in TextInputEvent input)
    {
        var application = Application!;
        application.Changes?.BeginText(this);
        Frames?.BeginInput(kind: null, input.Time);
        try
        {
            Dispatch(input);
        }
        finally
        {
            Frames?.EndInput();
            application.Changes?.EndInput();
        }
    }

    /// <summary>Handles an event of the window system.</summary>
    /// <param name="view">The window that tells it: this one, or the one of a popup.</param>
    /// <param name="input">The event, with a place in this window.</param>
    internal void Dispatch(WindowView view, in InputEvent input)
    {
        if (input.IsPointer)
        {
            if (input.Kind is InputEventKind.PointerLeft && !ReferenceEquals(view, _pointerView))
            {
                // The pointer has gone into a popup, or back, and the other window says so later.
                return;
            }

            _pointerView = view;
        }

        // It can have been hidden since the last frame.
        ReleaseHidden();
        if (GetModalWindow() is { } modal && input.Kind is not (InputEventKind.PointerLeft or InputEventKind.PointerCanceled))
        {
            // The system can keep the input away itself. Not each one does.
            if (input.Kind == InputEventKind.PointerPressed)
            {
                modal.Activate();
            }

            return;
        }

        if (_captured is not null && input.IsPointer && (input.PointerKind, input.PointerId) != _capturedPointer)
        {
            // Another finger does nothing while a visual has the first one.
            return;
        }

        if (input is { IsPointer: true, PointerKind: PointerKind.Mouse })
        {
            PointerPosition = input.Kind is InputEventKind.PointerLeft or InputEventKind.PointerCanceled ? null : input.Position;
            Overlay?.OnPointerMoved();
        }
        else if (input.Kind is InputEventKind.KeyDown or InputEventKind.KeyUp && Application?.PreviewKey?.Invoke(this, input) == true)
        {
            return;
        }

        switch (input.Kind)
        {
            case InputEventKind.PointerMoved:
            case InputEventKind.PointerPressed:
            case InputEventKind.PointerReleased:
            case InputEventKind.PointerScrolled:
                DispatchPointer(input);
                break;
            case InputEventKind.PointerLeft:
                SetHovered(null);
                break;
            case InputEventKind.PointerCanceled:
                CancelPointer();
                break;
            case InputEventKind.KeyDown:
            case InputEventKind.KeyUp:
                DispatchKey(input);
                break;
        }
    }

    /// <summary>The keyboard goes to another window. The key and the button will go up there.</summary>
    private void Deactivate()
    {
        CancelPointer();
        _focused?.OnFocusLost();
        DismissLayers();
    }

    internal void Capture(Visual visual)
    {
        if (_pressedButton != PointerButton.None)
        {
            (_captured, _capturedButton, _capturedPointer) = (visual, _pressedButton, _pressedPointer);
        }
    }

    internal bool SetFocus(Visual? visual)
    {
        VerifyAccess();
        if (visual is not null && (!visual.IsFocusable || !visual.IsEffectivelyEnabled || !visual.IsEffectivelyVisible || !ReferenceEquals(visual.Window, this) || visual.IsLeaving || IsBehindModalLayer(visual)))
        {
            return false;
        }

        if (ReferenceEquals(visual, _focused))
        {
            return true;
        }

        var old = _focused;
        _focused = visual;
        try
        {
            if (old is not null)
            {
                old.IsFocused = false;
                old.OnFocusLost();
            }
        }
        finally
        {
            // The visual that has lost the keyboard can have given it to a third one. It can also have failed, and the new one has the keyboard nevertheless.
            if (visual is not null && ReferenceEquals(_focused, visual))
            {
                visual.IsFocused = true;
            }
        }

        return ReferenceEquals(_focused, visual);
    }

    /// <summary>Gives a text to the visual with the keyboard.</summary>
    internal void Dispatch(in TextInputEvent input)
    {
        // It can have been hidden since the last frame.
        ReleaseHidden();
        if (_focused is { IsEffectivelyEnabled: true } focused && GetModalWindow() is null)
        {
            focused.OnTextInput(input);
        }
    }

    private void DispatchPointer(in InputEvent input)
    {
        // The scene that the user has seen can be old. What was hidden since, or is behind a new dialog, gets nothing.
        var target = _targets.GetValueOrDefault(input.Target);
        if (target is not null && (!target.IsEffectivelyVisible || IsBehindModalLayer(target)))
        {
            target = null;
        }

        // While a visual has the pointer, no other one shows that the pointer is over it.
        SetHovered(_captured is null || (target is not null && IsInPlace(_captured, target)) ? target : null);
        if (input.Kind == InputEventKind.PointerPressed)
        {
            IsFocusVisible = false;
            if (_captured is null)
            {
                if (DismissLayers(target, input.Position))
                {
                    return;
                }

                FocusFrom(target);
            }

            (_pressedButton, _pressedPointer) = (input.Button, (input.PointerKind, input.PointerId));
        }

        try
        {
            if (_captured is { } captured)
            {
                var isInside = target is not null && IsInPlace(captured, target);
                var e = new PointerEvent(target ?? captured, input, isInside);
                if (input.Kind == InputEventKind.PointerReleased && input.Button == _capturedButton)
                {
                    // The handler can open something that takes the pointer again.
                    (_captured, _capturedButton) = (null, PointerButton.None);
                    captured.OnPointerReleased(ref e);
                    SetHovered(target is { Window: not null } ? target : null);
                }
                else
                {
                    Send(captured, input.Kind, ref e);
                }
            }
            else if (target is not null)
            {
                var e = new PointerEvent(target, input, isInside: true);
                for (var visual = target; visual is not null && !e.IsHandled; visual = visual.PlaceParent)
                {
                    if (visual.IsEffectivelyEnabled)
                    {
                        Send(visual, input.Kind, ref e);
                    }
                }
            }
        }
        finally
        {
            _pressedButton = PointerButton.None;
        }

        static void Send(Visual visual, InputEventKind kind, ref PointerEvent e)
        {
            switch (kind)
            {
                case InputEventKind.PointerPressed:
                    visual.OnPointerPressed(ref e);
                    break;
                case InputEventKind.PointerReleased:
                    visual.OnPointerReleased(ref e);
                    break;
                case InputEventKind.PointerScrolled:
                    visual.OnPointerScrolled(ref e);
                    break;
                default:
                    visual.OnPointerMoved(ref e);
                    break;
            }
        }
    }

    private void DispatchKey(in InputEvent input)
    {
        var e = new KeyEvent(input);
        if (input.Kind == InputEventKind.KeyDown)
        {
            IsFocusVisible = true;
        }

        for (var visual = _focused ?? GetFocusRoot(); visual is not null && !e.IsHandled; visual = visual is Layer { IsModal: true } ? null : visual.Parent)
        {
            if (!visual.IsEffectivelyEnabled)
            {
                continue;
            }

            if (input.Kind == InputEventKind.KeyDown)
            {
                visual.OnKeyDown(ref e);
            }
            else
            {
                visual.OnKeyUp(ref e);
            }
        }

        if (!e.IsHandled && input is { Kind: InputEventKind.KeyDown, Key: Key.Tab, Modifiers: KeyModifiers.None or KeyModifiers.Shift })
        {
            MoveFocus(isBackwards: input.Modifiers == KeyModifiers.Shift);
        }
    }

    private void CancelPointer()
    {
        SetHovered(null);
        if (_captured is { } captured)
        {
            (_captured, _capturedButton) = (null, PointerButton.None);
            captured.OnPointerCanceled();
        }
    }

    /// <summary>Gives the keyboard to the nearest visual that can have it. When there is none, it stays where it is.</summary>
    private void FocusFrom(Visual? visual)
    {
        // The keyboard stays where it is while the user presses on a popup that cannot have it.
        for (; visual is not null; visual = visual.PlaceParent)
        {
            if (SetFocus(visual))
            {
                return;
            }
        }
    }

    /// <summary>Gives the keyboard to the next visual in the order of the tree.</summary>
    private void MoveFocus(bool isBackwards)
    {
        var root = GetFocusRoot();
        var start = _focused ?? root;
        var visual = start;
        do
        {
            visual = isBackwards ? GetPrevious(visual) : GetNext(visual, root);
            if (SetFocus(visual))
            {
                visual.ScrollIntoView();
                return;
            }
        }
        while (!ReferenceEquals(visual, start));
    }

    private static Visual GetNext(Visual visual, Visual root)
    {
        if (visual.UntrackedChildren is [var first, ..])
        {
            return first;
        }

        for (; visual.PlaceParent is { } parent; visual = parent)
        {
            var siblings = parent.UntrackedChildren;
            var index = siblings.IndexOf(visual) + 1;
            if (index < siblings.Length)
            {
                return siblings[index];
            }
        }

        return root;
    }

    private static Visual GetPrevious(Visual visual)
    {
        if (visual.PlaceParent is { } parent)
        {
            var siblings = parent.UntrackedChildren;
            var index = siblings.IndexOf(visual) - 1;
            if (index < 0)
            {
                return parent;
            }

            visual = siblings[index];
        }

        while (visual.UntrackedChildren is [.., var last])
        {
            visual = last;
        }

        return visual;
    }

    private void SetHovered(Visual? visual)
    {
        if (ReferenceEquals(visual, _hovered))
        {
            return;
        }

        var old = _hovered;
        _hovered = visual;
        for (; old is not null && !IsInPlace(old, visual); old = old.PlaceParent)
        {
            old.IsHovered = false;
        }

        for (; visual is not null; visual = visual.PlaceParent)
        {
            visual.IsHovered = true;
        }
    }

    /// <summary>
    /// Gets whether a visual is another one or in it, as the pointer sees it. What is in the menu of a button is not in the button.
    /// </summary>
    private static bool IsInPlace(Visual around, Visual? visual)
    {
        for (; visual is not null; visual = visual.PlaceParent)
        {
            if (ReferenceEquals(visual, around))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Lets go what somebody has given to visuals on their way out: a layer that closes with its owner gives the keyboard back, and its handler can
    /// open another layer.
    /// </summary>
    internal void ForgetLost()
    {
        while (_layers.FindLast(static layer => layer.Parent is { Window: null } || layer.Anchor is { Window: null }) is { } layer)
        {
            layer.Close(CloseReason.Dismissed);
        }

        if (_focused is { Window: null } lost)
        {
            _focused = null;
            lost.IsFocused = false;
        }
    }

    /// <summary>Takes the pointer and the keyboard away from a visual that is not visible any more.</summary>
    /// <returns>Whether there was one.</returns>
    internal bool ReleaseHidden()
    {
        var isReleased = false;
        if (_captured is { IsEffectivelyVisible: false } captured)
        {
            (_captured, _capturedButton) = (null, PointerButton.None);
            captured.OnPointerCanceled();
            isReleased = true;
        }

        if (_focused is { IsEffectivelyVisible: false })
        {
            SetFocus(null);
            isReleased = true;
        }

        // The menu of a button that nobody sees.
        while (_layers.FindLast(static layer => layer.Parent is { IsEffectivelyVisible: false } || layer.Anchor is { IsEffectivelyVisible: false }) is { } layer)
        {
            layer.Close(CloseReason.Dismissed);
            isReleased = true;
        }

        return isReleased;
    }

    /// <summary>A visual leaves the window. Those in it come later, one by one.</summary>
    private void ForgetInput(Visual visual)
    {
        if (ReferenceEquals(visual, _captured))
        {
            (_captured, _capturedButton) = (null, PointerButton.None);
            visual.OnPointerCanceled();
        }

        if (ReferenceEquals(visual, _focused))
        {
            SetFocus(null);
        }

        // What is around it stays hovered until the next event says otherwise.
        if (_hovered is not null && IsInPlace(visual, _hovered))
        {
            SetHovered(visual.PlaceParent);
        }
    }
}
