// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Collections;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI;

public partial class Window
{
    private readonly Dictionary<int, Visual> _targets = [];

    // The keys that a program has pressed and that are not up yet. A person can use other ones meanwhile.
    private UnsafeList<(Key Key, PhysicalKey PhysicalKey)> _keysOfProgram = new();

    /// <summary>Handles an event of the window system, and tells the logs which event it is.</summary>
    /// <returns><see langword="true"/> when something in the window used the event.</returns>
    internal bool HandleInput(WindowView view, in InputEvent input)
    {
        // A handler can close this window.
        var application = Application!;
        var isFromProgram = IsEndOfProgram(input) || input.IsFromProgram;
        if (input.Kind is InputEventKind.KeyDown or InputEventKind.KeyUp && GetModalWindow() is null)
        {
            // The logs ask who gets the key, and leave it out when this is a secret. So the focus moves before they do, and not again after it.
            if (!SettleFocus())
            {
                return false;
            }
        }

        var writer = input is { Kind: InputEventKind.KeyDown, MissedCharacter.Value: > 0 } ? FindWriter() : null;
        application.Changes?.BeginInput(this, input);
        Frames?.BeginInput(input.Kind, input.FirstTime ?? input.Time, input.Time);
        var actedAt = PersonActedAt;
        PersonActedAt = isFromProgram ? null : input.Time;
        var isHandled = false;
        try
        {
            isHandled = Dispatch(view, isFromProgram == input.IsFromProgram ? input : input with { IsFromProgram = isFromProgram });
        }
        finally
        {
            // A handler can fail, and what comes after it is not because of this event.
            PersonActedAt = actedAt;
            Frames?.EndInput();
            application.Changes?.EndInput();
        }

        if (writer is not null && !_isKeyUsed && View is { } own)
        {
            // As the text that comes after a key. The key that has moved the keyboard itself writes nothing.
            var text = input.MissedCharacter.ToString();
            if (HandleText(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = text, Caret = text.Length, Time = input.Time, IsFromProgram = isFromProgram }, own.TextSession, writer))
            {
                isHandled = true;
            }
        }

        return isHandled;
    }

    /// <summary>Called for a key that no control, no handler and no command has used, also none of the application.</summary>
    internal event KeyEventHandler? UnusedKey;

    /// <summary>Takes the keyboard away from what was hidden since the last frame, and gives it to its neighbor.</summary>
    /// <returns>Whether the window is still open. A handler of the lost focus can close it.</returns>
    private bool SettleFocus()
    {
        if (_focusesLater is not null || _focusesModal)
        {
            // What has just opened gets its content with a frame, and somebody already writes into it.
            FrameNow();
            if (!CanFrame)
            {
                // Nobody sees it, and the old field must not get what is for the new one.
                FrameUnseen();
                FocusModal();
            }
        }

        // A handler can hide the next one too, but not without an end.
        for (var i = 0; i < 100 && (ReleaseHidden() | FocusNeighbor()); i++)
        {
        }

        return View is not null;
    }

    /// <summary>A drag of the application has gone on as a drag of the system, or that has ended.</summary>
    internal void HandleDragOut(in UIMessage message)
    {
        if (message.Kind == UIMessageKind.DraggedOut)
        {
            Application?.Drags?.DraggedOut(this);
        }
        else
        {
            Application?.Drags?.DragOutEnded(this, message.Effect);
        }
    }

    /// <summary>Handles what the window system tells about something from another application.</summary>
    /// <param name="input">The event, with a place in this window.</param>
    /// <param name="content">What it is, or <see langword="null"/>.</param>
    internal void HandleDrag(in InputEvent input, DropContent? content)
    {
        var application = Application!;
        application.Changes?.BeginInput(this, input);
        Frames?.BeginInput(input.Kind, input.Time, input.Time);
        var actedAt = PersonActedAt;
        PersonActedAt = input.IsFromProgram ? null : input.Time;
        try
        {
            application.Drags?.HandleOutside(this, input, content);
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
    /// <returns><see langword="true"/> when something in the window used the event.</returns>
    internal bool Dispatch(WindowView view, in InputEvent input)
    {
        if (input.IsPointer)
        {
            if (input.Kind is InputEventKind.PointerLeft && !ReferenceEquals(view, _pointerView))
            {
                // The pointer has gone into a popup, or back, and the other window says so later.
                return false;
            }

            _pointerView = view;
        }

        if (Application?.Drags?.Handle(this, input) == true)
        {
            if (input.IsPointer)
            {
                UpdateCursor();
            }

            return true;
        }

        // It can have been hidden since the last frame. For a key, this was done before.
        if (input.Kind is not (InputEventKind.KeyDown or InputEventKind.KeyUp))
        {
            ReleaseHidden();
        }

        if (GetModalWindow() is { } modal && input.Kind is not (InputEventKind.PointerLeft or InputEventKind.PointerCanceled))
        {
            // The system can keep the input away itself. Not each one does.
            if (input.Kind == InputEventKind.PointerPressed)
            {
                modal.BringBack();
            }

            return true;
        }

        if (_captured is not null && input.IsPointer && !_press.IsOf(input))
        {
            // Another finger does nothing while a visual has the first one.
            return true;
        }

        if (input is { IsPointer: true, PointerKind: PointerKind.Mouse })
        {
            PointF64? position = input.Kind is InputEventKind.PointerLeft or InputEventKind.PointerCanceled ? null : input.Position;
            (IsPointerResting, PointerPosition) = (position is not null && position == PointerPosition, position);
            Overlay?.OnPointerMoved();
        }
        else if (input.IsPointer)
        {
            // A finger or a pen is somewhere else than the mouse.
            IsPointerResting = false;
        }
        else if (input.Kind is InputEventKind.KeyDown or InputEventKind.KeyUp && Application?.PreviewKey?.Invoke(this, input) == true)
        {
            // Its text is for nobody either.
            _isKeyUsed = input.Kind == InputEventKind.KeyDown;
            return true;
        }

        if (input.Kind is InputEventKind.PointerPressed or InputEventKind.PointerScrolled or InputEventKind.KeyDown)
        {
            HideTooltip();
        }

        var isHandled = false;
        switch (input.Kind)
        {
            case InputEventKind.PointerMoved:
            case InputEventKind.PointerPressed:
            case InputEventKind.PointerReleased:
            case InputEventKind.PointerScrolled:
                isHandled = DispatchPointer(input);
                break;
            case InputEventKind.PointerLeft:
                SetHovered(null);
                break;
            case InputEventKind.PointerCanceled:
                CancelPointer();
                break;
            case InputEventKind.KeyDown:
            case InputEventKind.KeyUp:
                isHandled = DispatchKey(input);
                break;
        }

        if (input.IsPointer)
        {
            UpdateCursor();
            UpdateTooltip(input);
        }

        return isHandled;
    }

    /// <summary>Gets whether a person ends what a program has begun: lets go or repeats a key that it has pressed, or types the second key of a sequence. Both together are not an act of the person.</summary>
    private bool IsEndOfProgram(in InputEvent input)
    {
        if (input.Kind is not (InputEventKind.KeyDown or InputEventKind.KeyUp))
        {
            return input.Kind is InputEventKind.PointerReleased or InputEventKind.PointerMoved && _press.IsOf(input) && _press.IsFromProgram;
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

            return index >= 0 || (_firstKey is not null && _isFirstKeyOfProgram);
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
        FieldHelper.Clear(ref _firstKey);
        _isKeyUsed = false;
        _keysOfProgram.Clear();
        if (_isComposing)
        {
            EndComposition();
        }

        HideTooltip();
        _focused?.OnFocusLost();
        if (Application?.ColorRequest is null)
        {
            DismissLayers();
        }
    }

    private bool DispatchKey(in InputEvent input)
    {
        var e = new KeyEvent(input);
        if (input.Kind != InputEventKind.KeyDown)
        {
            _isKeyUsed = false;
            EndResults(isDown: false);
            if (input.IsCanceled)
            {
                for (var visual = KeySource; visual is not null; visual = visual.Parent)
                {
                    visual.OnKeyCanceled();
                }
            }

            SendKey(KeySource, isDown: false, ref e);
            return e.IsHandled;
        }

        if (input.Target != 0 && input.Target != _focused?.Number)
        {
            return false;
        }

        if (_isComposing)
        {
            // It is for the input method: Enter confirms its text, and an arrow chooses a candidate. Not each system keeps it away itself.
            _isKeyUsed = false;
            return true;
        }

        if (IsModifier(input.PhysicalKey))
        {
            SendKey(KeySource, isDown: true, ref e);
            return e.IsHandled;
        }

        EndResults(isDown: true);
        _isKeyUsed = true;
        if (_firstKey is { } first)
        {
            EndSequence(first, e);
            return true;
        }

        if ((input.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.System)) == 0)
        {
            // Ctrl and S is no way through the window.
            SetFocusVisible(true);
        }

        if (input.Key == Key.Escape && _press.IsDragging && _captured is { IsEffectivelyEnabled: true } held && (held.ShowsWindow || !held.IsSelfOrAround(KeySource)))
        {
            // The hand holds something, and Escape means this, wherever the keyboard is.
            held.OnKeyDown(ref e);
            if (e.IsHandled)
            {
                return true;
            }
        }

        SendKey(KeySource, isDown: true, ref e);
        if (e.IsHandled)
        {
            return true;
        }

        if (Application is not null)
        {
            _isKeyUsed = false;
            return NavigateWith(input);
        }

        return false;

        static bool IsModifier(PhysicalKey key) => key is >= PhysicalKey.ShiftLeft and <= PhysicalKey.SystemRight;
    }

    private void SendKey(Visual source, bool isDown, ref KeyEvent e)
    {
        using var route = new EventRoute(source, isKey: true);
        if (!isDown)
        {
            for (var i = 0; i < route.Count && !e.IsHandled; i++)
            {
                if (route[i] is not { } visual)
                {
                    continue;
                }

                if (!visual.IsEffectivelyEnabled)
                {
                    visual.OnKeyCanceled();
                }
                else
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
            if (route[i] is { Input: { } input, IsEffectivelyEnabled: true } visual && !IsBlocked(visual))
            {
                (input.Find(Visual.PreviewKeyDownEvent) as KeyEventHandler)?.Invoke(visual, ref e);
            }
        }

        for (var i = route.OwnCount - 1; i >= 0 && !e.IsHandled && Application is not null; i--)
        {
            if (route[i] is { IsEffectivelyEnabled: true } visual && !IsBlocked(visual))
            {
                visual.OnPreviewKey(ref e);
            }
        }

        if (e.IsHandled || Application is null)
        {
            // The handler can have closed the window.
            return;
        }

        // A command that is off keeps its key from those around it. Else the key does what it does without a command.
        var pressed = KeyGesture.Find(e);
        var press = new KeyPress(source, Application.KeyboardStyle, source.IsTextTarget, e.IsRepeat, e.IsFromProgram);
        for (var i = 0; i < route.Count && !e.IsHandled; i++)
        {
            if (route[i] is not { IsEffectivelyEnabled: true } visual || IsBlocked(visual))
            {
                continue;
            }

            if (i < route.OwnCount)
            {
                // What a popup belongs to hears of its keys, but does nothing with them by itself: Enter in the popup of a button is no press of the button.
                visual.OnKeyDown(ref e);
            }

            if (!e.IsHandled)
            {
                Press(visual.Input?.Commands, ref e);
            }

            if (!e.IsHandled)
            {
                (visual.Input?.Find(Visual.KeyDownEvent) as KeyEventHandler)?.Invoke(visual, ref e);
            }
        }

        if (!e.IsHandled && Application is { OwnCommands: { } commands } && HasCommandsOfApplication(route) && !IsBlocked(this))
        {
            Press(commands, ref e);
        }

        // Cut, Copy and Paste of what is dragged, after all keys and commands of the app.
        for (var i = 0; i < route.OwnCount && !e.IsHandled && Application is not null; i++)
        {
            if (route[i] is { IsEffectivelyEnabled: true, Input.Drag: { } drag } visual && !IsBlocked(visual))
            {
                drag.OnKeyDown(visual, ref e);
            }
        }

        if (!e.IsHandled && Application is not null && ReferenceEquals(route[route.Count - 1], this) && !IsBlocked(this))
        {
            UnusedKey?.Invoke(this, ref e);
        }

        if (!ReferenceEquals(KeySource, source))
        {
            // The key goes up at another visual.
            for (var i = 0; i < route.Count; i++)
            {
                route[i]?.OnKeyCanceled();
            }
        }

        // A handler can have opened a dialog. The key was not for what is behind it.
        bool IsBlocked(Visual visual) => IsBehindModalLayer(visual) || GetModalWindow() is not null;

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
                    (e.IsHandled, _firstKey, _isFirstKeyOfProgram) = (true, key, e.IsFromProgram);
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
        CloseLayers(static layer => layer.Parent is { SystemWindow: null } || layer.Anchor is { SystemWindow: null });

        if (_focused is { SystemWindow: null } lost)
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
                if (!visual.IsPresent)
                {
                    KeepFocusPlace(parent, parent.UntrackedChildren.IndexOf(visual), visual);
                }
            }

            SetFocus(null);
            isReleased = true;
        }

        // The menu of a button that nobody sees.
        isReleased |= CloseLayers(static layer => layer.Parent is { IsEffectivelyVisible: false } || layer.Anchor is { IsEffectivelyVisible: false });

        isReleased |= CloseLayers(static layer => layer.Content is ILiesOver { HasReason: false } || layer.HasReason?.Invoke() == false);
        return isReleased;
    }

    /// <summary>The window has closed. When it opens again, nothing is down.</summary>
    private void LeaveInput()
    {
        _keysOfProgram.Clear();
        FieldHelper.Clear(ref _firstKey);
        _isKeyUsed = false;
        FieldHelper.Clear(ref _press);
        FieldHelper.Clear(ref _lastPress);
        (_pointerView, PointerPosition, IsPointerResting) = (null, null, false);
        _afterPress = null;
        _holding?.Stop();
    }

    /// <summary>A program can hold a key while hot reload makes the window again.</summary>
    private void TakeKeysFrom(Window old)
    {
        foreach (var key in old._keysOfProgram)
        {
            _keysOfProgram.Add(key);
        }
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
            _holding?.Stop();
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
