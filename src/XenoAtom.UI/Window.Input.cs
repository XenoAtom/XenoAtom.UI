// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Collections;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI;

public partial class Window
{
    private readonly Dictionary<int, Visual> _targets = [];

    // The keys that a program has pressed and that are not up yet. A person can use other ones meanwhile.
    private UnsafeList<(Key Key, PhysicalKey PhysicalKey)> _keysOfProgram = new();

    /// <summary>Handles an event of the window system, and tells the logs which event it is.</summary>
    internal void HandleInput(WindowView view, in InputEvent input)
    {
        // A handler can close this window.
        var application = Application!;
        var isFromProgram = IsEndOfProgram(input) || input.IsFromProgram;
        application.Changes?.BeginInput(this, input);
        Frames?.BeginInput(input.Kind, input.Time);
        var actedAt = PersonActedAt;
        PersonActedAt = isFromProgram ? null : input.Time;
        try
        {
            Dispatch(view, isFromProgram == input.IsFromProgram ? input : input with { IsFromProgram = isFromProgram });
        }
        finally
        {
            // A handler can fail, and what comes after it is not because of this event.
            PersonActedAt = actedAt;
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
        var actedAt = PersonActedAt;
        PersonActedAt = input.IsFromProgram ? null : input.Time;
        try
        {
            Dispatch(input);
        }
        finally
        {
            PersonActedAt = actedAt;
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

        if (_captured is not null && input.IsPointer && !_press.IsOf(input))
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

        if (input.Kind is InputEventKind.PointerPressed or InputEventKind.PointerScrolled or InputEventKind.KeyDown)
        {
            HideTooltip();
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
                FocusNeighbor();
                DispatchKey(input);
                break;
        }

        if (input.IsPointer)
        {
            UpdateCursor();
            UpdateTooltip(input);
        }
    }

    /// <summary>Gets whether a person lets go what a program has pressed. Both together are not an act of the person.</summary>
    private bool IsEndOfProgram(in InputEvent input)
    {
        if (input.Kind is not (InputEventKind.KeyDown or InputEventKind.KeyUp))
        {
            return input.Kind == InputEventKind.PointerReleased && _press.IsOf(input) && _press.IsFromProgram;
        }

        var index = -1;
        for (var i = 0; i < _keysOfProgram.Count && index < 0; i++)
        {
            // The meaning of a key can be another one when it goes up, such as after a change of the layout.
            var (key, physicalKey) = _keysOfProgram[i];
            index = (key != Key.None && key == input.Key) || (physicalKey != PhysicalKey.None && physicalKey == input.PhysicalKey) ? i : -1;
        }

        if (input.Kind == InputEventKind.KeyDown)
        {
            if (index < 0 && input.IsFromProgram)
            {
                _keysOfProgram.Add((input.Key, input.PhysicalKey));
            }

            return false;
        }

        if (index >= 0)
        {
            _keysOfProgram.RemoveAt(index);
        }

        return index >= 0;
    }

    /// <summary>The keyboard goes to another window. The key and the button will go up there.</summary>
    private void Deactivate()
    {
        CancelPointer();
        (_firstKey, _isKeyUsed) = (null, false);
        _keysOfProgram.Clear();
        HideTooltip();
        _focused?.OnFocusLost();
        DismissLayers();
    }

    /// <summary>Gives a text to the visual with the keyboard.</summary>
    internal void Dispatch(in TextInputEvent input)
    {
        // It can have been hidden since the last frame.
        ReleaseHidden();
        FocusNeighbor();
        if (_isKeyUsed && input.Kind == TextInputEventKind.Commit)
        {
            // The key with this character has done something else.
            return;
        }

        if (_focused is { IsEffectivelyEnabled: true } focused && GetModalWindow() is null)
        {
            focused.OnTextInput(input);
        }
    }

    private void DispatchKey(in InputEvent input)
    {
        var e = new KeyEvent(input);
        if (input.Kind != InputEventKind.KeyDown)
        {
            _isKeyUsed = false;
            SendKey(KeySource, isDown: false, ref e);
            return;
        }

        if (IsModifier(input.PhysicalKey))
        {
            SendKey(KeySource, isDown: true, ref e);
            return;
        }

        _isKeyUsed = true;
        if (_firstKey is { } first)
        {
            EndSequence(first, e);
            return;
        }

        if ((input.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.System)) == 0)
        {
            // Ctrl and S is no way through the window.
            IsFocusVisible = true;
        }

        SendKey(KeySource, isDown: true, ref e);
        if (!e.IsHandled && Application is not null)
        {
            _isKeyUsed = false;
            NavigateWith(input);
        }

        static bool IsModifier(PhysicalKey key) => key is >= PhysicalKey.ShiftLeft and <= PhysicalKey.SystemRight;
    }

    private void SendKey(Visual source, bool isDown, ref KeyEvent e)
    {
        using var route = new EventRoute(source, isKey: true);
        if (!isDown)
        {
            for (var i = 0; i < route.Count && !e.IsHandled; i++)
            {
                if (route[i] is { IsEffectivelyEnabled: true } visual)
                {
                    visual.OnKeyUp(ref e);
                    if (!e.IsHandled)
                    {
                        (visual.Input?.Find(Visual.KeyUpEvent) as KeyEventHandler)?.Invoke(visual, ref e);
                    }
                }
            }

            return;
        }

        for (var i = route.Count - 1; i >= 0 && !e.IsHandled; i--)
        {
            if (route[i] is { Input: { } input, IsEffectivelyEnabled: true } visual)
            {
                (input.Find(Visual.PreviewKeyDownEvent) as KeyEventHandler)?.Invoke(visual, ref e);
            }
        }

        // A command that is off keeps its key from those around it. Else the key does what it does without a command.
        var pressed = KeyGesture.Find(e);
        var press = new KeyPress(source, Application!.KeyboardStyle, source.IsTextTarget, e.IsRepeat, e.IsFromProgram);
        for (var i = 0; i < route.Count && !e.IsHandled; i++)
        {
            if (route[i] is not { IsEffectivelyEnabled: true } visual)
            {
                continue;
            }

            visual.OnKeyDown(ref e);
            if (!e.IsHandled)
            {
                Press(visual.Input?.Commands, ref e);
            }

            if (!e.IsHandled)
            {
                (visual.Input?.Find(Visual.KeyDownEvent) as KeyEventHandler)?.Invoke(visual, ref e);
            }
        }

        if (!e.IsHandled && Application is { OwnCommands: { } commands } && HasCommandsOfApplication(route))
        {
            Press(commands, ref e);
        }

        void Press(IKeyTable? commands, ref KeyEvent e)
        {
            if (commands is null || pressed is not { } key)
            {
                return;
            }

            switch (commands.Press(first: null, key, press))
            {
                case KeyUse.Run:
                    e.IsHandled = true;
                    break;
                case KeyUse.Begin:
                    (e.IsHandled, _firstKey) = (true, key);
                    break;
                case KeyUse.Off:
                    pressed = null;
                    break;
            }
        }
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
            (_focused, FocusedVisual) = (null, null);
            lost.IsFocused = false;
        }
    }

    /// <summary>Takes the pointer and the keyboard away from a visual that is not visible any more, and the pointer from one that cannot be used.</summary>
    /// <returns>Whether there was one.</returns>
    internal bool ReleaseHidden()
    {
        var isReleased = false;
        if (_captured is { } captured && !(captured.IsEffectivelyVisible && captured.IsEffectivelyEnabled))
        {
            CancelPress();
            isReleased = true;
        }

        if (_focused is { IsEffectivelyVisible: false } hidden)
        {
            // The outer one that is hidden goes as a whole.
            for (var visual = hidden; visual.PlaceParent is { } parent; visual = parent)
            {
                if (!visual.Bind.IsVisible.Peek())
                {
                    KeepFocusPlace(parent, parent.UntrackedChildren.IndexOf(visual), visual);
                }
            }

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
        ForgetTooltip(visual);
        if (ReferenceEquals(visual, _captured))
        {
            CancelPress();
        }

        if (ReferenceEquals(visual, _press.Source))
        {
            _press.Source = null;
        }

        if (ReferenceEquals(visual, _focused))
        {
            SetFocus(null);
        }

        if (visual.IsFocusable)
        {
            for (var around = visual; around is not null; around = around.PlaceParent)
            {
                if (around.Input is { } input && ReferenceEquals(input.LastFocused, visual))
                {
                    input.LastFocused = null;
                }
            }
        }

        // What is around it stays hovered until the next event says otherwise.
        if (_hovered is not null && IsInPlace(visual, _hovered))
        {
            SetHovered(visual.PlaceParent);
        }
    }
}
