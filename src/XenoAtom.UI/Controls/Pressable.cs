// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>A control that does something when it is pressed: with the pointer, with a key, or by a screen reader. It has no look and no role.</summary>
/// <remarks>
/// With the pointer it acts when it is released over it, so that a user can still change their mind. Space acts when it goes up. A press ends without an act when the
/// control goes, is hidden or disabled, or when a dialog opens.
/// </remarks>
public abstract partial class Pressable : Control
{
    private Presser _pressedBy;

    /// <summary>Initializes a new instance of the <see cref="Pressable"/> class.</summary>
    protected Pressable()
    {
    }

    private enum Presser
    {
        None,
        Pointer,
        Key,
    }

    /// <summary>Gets whether the control is down now.</summary>
    [Bindable]
    public partial bool IsPressed { get; private set; }

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => true;

    /// <inheritdoc/>
    protected internal override bool IsFocusable => true;

    /// <inheritdoc/>
    /// <remarks>Hover has the bit 1, and <see cref="IsPressed"/> the bit 2.</remarks>
    protected override int FadingStates => (IsHovered ? 1 : 0) | (IsPressed ? 2 : 0);

    /// <summary>
    /// Gets whether Enter presses the control too. By default <see langword="false"/>: in a dialog, Enter is for its main button, unless the keyboard is on another button.
    /// </summary>
    protected virtual bool TakesEnter => false;

    /// <summary>Gets whether the control acts when it goes down and while it is held, and not when it goes up.</summary>
    private protected virtual bool ActsWhileHeld => false;

    /// <summary>Does what a user does who presses the control. One that is not enabled does nothing.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void Press()
    {
        VerifyAccess();
        using var act = ProgramAct.Begin();
        Act();
    }

    /// <summary>Does what the control is for. It is called for each press, and only while the control is enabled.</summary>
    protected abstract void OnPress();

    /// <summary>Called when the pointer holds a control with <see cref="ActsWhileHeld"/>.</summary>
    private protected virtual void OnHoldStarted()
    {
    }

    /// <summary>Called when nothing holds the control any more.</summary>
    private protected virtual void OnHoldEnded()
    {
    }

    /// <summary>Acts when the control is enabled.</summary>
    internal void Act()
    {
        if (IsEffectivelyEnabled)
        {
            OnPress();
        }
    }

    /// <summary>Ends a press that has begun. Nothing happens.</summary>
    private protected void CancelPress() => Cancel(_pressedBy);

    /// <inheritdoc/>
    /// <remarks>
    /// It says whether the control is down. A button adds <see cref="SemanticActions.Press"/>, and what is on or off <see cref="SemanticActions.Toggle"/>: a screen reader does
    /// both with a press.
    /// </remarks>
    protected internal override void Describe(ref Semantics semantics)
    {
        if (IsPressed)
        {
            semantics.States |= SemanticStates.Pressed;
        }
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        if (request.Action is not (SemanticActions.Press or SemanticActions.Toggle))
        {
            return base.OnAction(request);
        }

        Act();
        return true;
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        if (e.Button == PointerButton.Left && _pressedBy == Presser.None)
        {
            Down(Presser.Pointer);
            e.IsHandled = true;
            if (ActsWhileHeld)
            {
                OnHoldStarted();
            }
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerMoved(ref PointerEvent e)
    {
        if (_pressedBy == Presser.Pointer)
        {
            IsPressed = e.IsInside;
            e.IsHandled = true;
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        if (e.Button == PointerButton.Left && _pressedBy == Presser.Pointer)
        {
            e.IsHandled = true;
            Up(isClick: e.IsInside && !ActsWhileHeld);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerCanceled() => Cancel(Presser.Pointer);

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        if (e.Modifiers != KeyModifiers.None)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Enter when TakesEnter:
                e.IsHandled = true;
                if (!e.IsRepeat || ActsWhileHeld)
                {
                    Act();
                }

                break;
            case Key.Space:
                e.IsHandled = true;
                if (_pressedBy == Presser.None && !e.IsRepeat)
                {
                    Down(Presser.Key);
                }

                // The system repeats a key that is held.
                if (ActsWhileHeld && _pressedBy == Presser.Key)
                {
                    Act();
                }

                break;
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyUp(ref KeyEvent e)
    {
        if (e.Key == Key.Space && _pressedBy == Presser.Key)
        {
            e.IsHandled = true;
            Up(isClick: !ActsWhileHeld);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyCanceled() => Cancel(Presser.Key);

    /// <inheritdoc/>
    protected internal override void OnFocusLost() => Cancel(Presser.Key);

    /// <inheritdoc/>
    protected override void OnDetached() => CancelPress();

    private void Down(Presser presser) => (_pressedBy, IsPressed) = (presser, true);

    private void Up(bool isClick)
    {
        // The control is up before the app hears of it: the app can remove it, or show a dialog.
        OnHoldEnded();
        (_pressedBy, IsPressed) = (Presser.None, false);
        if (isClick)
        {
            Act();
        }
    }

    private void Cancel(Presser presser)
    {
        if (presser != Presser.None && _pressedBy == presser)
        {
            Up(isClick: false);
        }
    }
}
