// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Does something when it is pressed.</summary>
/// <remarks>
/// <code>
/// new Button("Save").Primary().Click(() => document.Save())
/// </code>
/// With the pointer, the button acts when it is released over it, so that a user can still change their mind. Enter acts at once, and Space when it goes up.
/// </remarks>
public sealed partial class Button : Control
{
    private Presser _pressedBy;

    /// <summary>Initializes a new instance of the <see cref="Button"/> class.</summary>
    public Button()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="Button"/> class.</summary>
    /// <param name="content">What is on it, such as a text.</param>
    public Button(Visual content) => Content = content;

    /// <summary>
    /// Initializes a new instance of the <see cref="Button"/> class for a command. It has its text, and is off while the command is.
    /// </summary>
    /// <param name="command">The command.</param>
    /// <exception cref="ArgumentNullException"><paramref name="command"/> is <see langword="null"/>.</exception>
    public Button(Command command)
    {
        // Nothing else of a button knows of commands, so a native application without them has none of their code.
        ArgumentNullException.ThrowIfNull(command);
        Content = new TextBlock().Text(() => command.Text);
        this.IsEnabled(() => command.IsEnabled);

        // The text alone would say what the button says already.
        GetInput().Tooltip = new Tooltip(() => command.Description ?? (command.Gesture.IsEmpty ? null : command.Text), command.Gesture);
        Clicked += (_, e) => command.Execute(e);
    }

    /// <summary>Called when the button was pressed: with the pointer, with a key, or by a screen reader.</summary>
    [RoutedEvent]
    public partial event EventHandler<RoutedEventArgs>? Clicked;

    private enum Presser
    {
        None,
        Pointer,
        Key,
    }

    /// <summary>Gets or sets what is on the button.</summary>
    /// <exception cref="InvalidOperationException">The visual is in another one already.</exception>
    public Visual? Content
    {
        get => GetOnlyChild();
        set => SetOnlyChild(value);
    }

    /// <summary>Gets or sets what the button is for.</summary>
    [Bindable]
    public partial ButtonKind Kind { get; set; }

    /// <summary>Gets whether the button is down now.</summary>
    [Bindable]
    public partial bool IsPressed { get; private set; }

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => true;

    /// <inheritdoc/>
    protected internal override bool IsFocusable => true;

    /// <inheritdoc/>
    protected override int FadingStates => base.FadingStates | (IsPressed ? 2 : 0);

    /// <summary>Does what a user does who presses the button. A button that is not enabled does nothing.</summary>
    public void Press()
    {
        VerifyAccess();

        // The code can run because of something else that a person has done.
        var window = Window;
        var actedAt = window?.PersonActedAt;
        window?.PersonActedAt = null;
        try
        {
            OnPressed();
        }
        finally
        {
            window?.PersonActedAt = actedAt;
        }
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetButton(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        semantics.Role = Role.Button;
        semantics.Actions |= SemanticActions.Press;
        if (IsPressed)
        {
            semantics.States |= SemanticStates.Pressed;
        }
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        if (request.Action != SemanticActions.Press)
        {
            return base.OnAction(request);
        }

        OnPressed();
        return true;
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        if (e.Button == PointerButton.Left && _pressedBy == Presser.None)
        {
            Down(Presser.Pointer);
            e.IsHandled = true;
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
            Up(isClick: e.IsInside);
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
            case Key.Enter:
                e.IsHandled = true;
                if (!e.IsRepeat)
                {
                    OnPressed();
                }

                break;
            case Key.Space:
                e.IsHandled = true;
                if (_pressedBy == Presser.None && !e.IsRepeat)
                {
                    Down(Presser.Key);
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
            Up(isClick: true);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnFocusLost() => Cancel(Presser.Key);

    /// <inheritdoc/>
    protected override void OnDetached() => (_pressedBy, IsPressed) = (Presser.None, false);

    private void OnPressed()
    {
        if (IsEffectivelyEnabled)
        {
            Raise(ClickedEvent);
        }
    }

    private void Down(Presser presser) => (_pressedBy, IsPressed) = (presser, true);

    private void Up(bool isClick)
    {
        // The button is up before the app hears of it: the app can remove it, or show a dialog.
        (_pressedBy, IsPressed) = (Presser.None, false);
        if (isClick)
        {
            OnPressed();
        }
    }

    private void Cancel(Presser presser)
    {
        if (_pressedBy == presser)
        {
            Up(isClick: false);
        }
    }
}
