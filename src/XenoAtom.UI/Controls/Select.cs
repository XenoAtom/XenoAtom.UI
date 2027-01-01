// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>The part of a <see cref="Select{T}"/> that does not depend on the type of its value: a button that shows the chosen text, and a list that opens over it.</summary>
/// <remarks>
/// The list opens so that the chosen row is where the button has the same text, also at the edge of the screen. The arrows, Enter or Space open it. In the list the
/// arrows, Home, End, Page Up and Page Down go to a row, letters go to the row that begins with them, Enter or Space choose, and Escape closes it.
/// </remarks>
public abstract partial class Select : ChoiceControl
{
    // For more choices nobody waits until each one is measured.
    private const int MostMeasured = 200;

    private SelectList? _list;
    private Layer? _layer;
    private Computed<double>? _widest;
    private ThemeText _widestStyle;

    private protected Select()
    {
        SetOnlyChild(new TextBlock { Wrapping = TextWrapping.NoWrap, MaxLines = 1 }.Text(() => ChosenText ?? Placeholder));
    }

    /// <summary>Gets or sets what is shown while nothing is chosen.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial string? Placeholder { get; set; }

    /// <summary>Gets whether its list is open.</summary>
    [Bindable]
    public partial bool IsOpen { get; private set; }

    /// <summary>Gets whether a finger is on it, or the button of the mouse has opened its list and is still down.</summary>
    [Bindable]
    public partial bool IsPressed { get; private set; }

    /// <summary>Gets how many choices there are.</summary>
    public abstract int ChoiceCount { get; }

    /// <summary>Gets the text of the choice that it has now, or <see langword="null"/>.</summary>
    public string? ChosenText => ChosenIndex is >= 0 and var index ? GetChoiceText(index) : null;

    /// <summary>For a renderer: gets the visual with the text that the closed control shows.</summary>
    public TextBlock Label => (TextBlock)GetOnlyChild()!;

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => true;

    /// <inheritdoc/>
    /// <remarks>
    /// Hover has the bit 1, and <see cref="IsPressed"/> the bit 2. <see cref="IsOpen"/> has none: a list closes when somebody has chosen, and the text from before would fade over the new one.
    /// </remarks>
    protected override int FadingStates => (IsHovered ? 1 : 0) | (IsPressed ? 2 : 0);

    /// <summary>Opens the list. It does nothing when the list is open, without choices, or while the control is disabled.</summary>
    /// <exception cref="InvalidOperationException">The control is not in a window, or this is not the UI thread.</exception>
    public void Open()
    {
        if (IsOpen || !IsEffectivelyEnabled || GetChoiceCount() == 0)
        {
            return;
        }

        var list = new SelectList(this);
        try
        {
            Layer.OpenFloat(FloatKind.List, list, this, list.GetPlace(), isDismissedOutside: true, layer =>
            {
                (_layer, _list, IsOpen) = (layer, list, true);
                layer.Closed += _ =>
                {
                    (_layer, _list, IsOpen) = (null, null, false);
                    KeepChoice(-1);
                };
            });
        }
        catch when (_layer?.IsOpen != true)
        {
            (_layer, _list, IsOpen) = (null, null, false);
            throw;
        }

        if (ReferenceEquals(_list, list))
        {
            list.TakeKeyboard();
        }
    }

    /// <summary>Closes the list, and nothing is chosen. It does nothing when the list is closed.</summary>
    /// <exception cref="InvalidOperationException">This is not the UI thread.</exception>
    public void Close() => _layer?.Close();

    /// <summary>Gets the text of a choice.</summary>
    /// <param name="index">The index of the choice.</param>
    /// <returns>The text.</returns>
    /// <exception cref="ArgumentOutOfRangeException">There is no such choice.</exception>
    public abstract string GetChoiceText(int index);

    /// <summary>For a renderer: gets how wide the widest text is that the control can show. So its width stays when another one is chosen.</summary>
    /// <param name="context">The context of <see cref="ControlRenderer{TControl}.Measure"/>.</param>
    /// <param name="kind">The kind of its text.</param>
    /// <returns>The width.</returns>
    public double GetWidestText(MeasureContext context, TextKind kind)
    {
        var style = context.Sizes.GetText(kind);
        if (_widest is null || _widestStyle != style)
        {
            // In a method of its own: a closure here would be made with each call.
            (_widestStyle, _widest) = (style, CreateWidest(style));
        }

        return _widest.Value;
    }

    /// <summary>Gets whether a choice can be chosen. One that is not there cannot.</summary>
    internal abstract bool CanChoose(int index);

    /// <summary>Keeps the value of a choice, to find it again when the choices change. With -1 it forgets it.</summary>
    internal abstract void KeepChoice(int index);

    /// <summary>Finds the choice of <see cref="KeepChoice"/>, or -1.</summary>
    /// <param name="current">Where it was. Two choices can have the same value.</param>
    internal abstract int FindKept(int current);

    /// <summary>Closes the list and chooses a row of it.</summary>
    /// <returns>Whether it can be chosen.</returns>
    internal bool Take(int index)
    {
        if (!IsOpen || !IsEffectivelyEnabled || !CanChoose(index))
        {
            return false;
        }

        // Who hears of the choice sees the control as it is after it.
        Close();
        Choose(index);
        Raise(CellEditing.FinishedEvent);
        return true;
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetSelect(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        semantics.Role = Role.ComboBox;
        semantics.Value = ChosenText;
        semantics.Help = semantics.Value is null ? Placeholder : null;
        semantics.States |= IsOpen ? SemanticStates.Expanded : SemanticStates.Collapsed;
        semantics.Actions |= IsOpen ? SemanticActions.Collapse : SemanticActions.Expand;
        if (IsPressed)
        {
            semantics.States |= SemanticStates.Pressed;
        }
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        switch (request.Action)
        {
            case SemanticActions.Expand:
                // A list does not stay open while its control is out of sight.
                ScrollIntoView(Motion.None);
                Open();
                return IsOpen;
            case SemanticActions.Collapse:
                Close();
                return true;
            default:
                return base.OnAction(request);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        if (e.Button != PointerButton.Left)
        {
            return;
        }

        (e.IsHandled, IsPressed) = (true, true);

        // A finger can still begin to scroll what is around it.
        if (e.Kind != PointerKind.Touch)
        {
            Open();
            _list?.BeginSlide(e.PositionInWindow);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerMoved(ref PointerEvent e)
    {
        if (!IsPressed)
        {
            return;
        }

        e.IsHandled = true;
        if (e.Kind != PointerKind.Touch && e.IsDragging)
        {
            _list?.Slide(e.PositionInWindow);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        if (e.Button != PointerButton.Left || !IsPressed)
        {
            return;
        }

        (e.IsHandled, IsPressed) = (true, false);
        if (e.Kind != PointerKind.Touch)
        {
            _list?.EndSlide(e.PositionInWindow, e.IsDragging);
        }
        else if (e.IsInside)
        {
            Open();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerCanceled() => IsPressed = false;

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        var opens = e.Modifiers switch
        {
            KeyModifiers.None => e.Key is Key.Enter or Key.Space or Key.Down or Key.Up,
            KeyModifiers.Alt => e.Key is Key.Down or Key.Up,
            _ => false,
        };
        if (opens)
        {
            e.IsHandled = true;
            if (!e.IsRepeat)
            {
                Open();
            }
        }
    }

    private Computed<double> CreateWidest(ThemeText style) => new(() =>
    {
        var texts = SystemWindow!.Application!.Texts;
        var width = Placeholder is { Length: > 0 } placeholder ? texts.Measure(new TextParts(placeholder, style)) : 0;
        for (var i = Math.Min(ChoiceCount, MostMeasured) - 1; i >= 0; i--)
        {
            width = Math.Max(width, texts.Measure(new TextParts(GetChoiceText(i), style)));
        }

        return width;
    });

    private int GetChoiceCount()
    {
        using var untracked = Run.Untracked();
        return ChoiceCount;
    }
}
