// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;

namespace XenoAtom.UI.Controls;

/// <summary>A control that is on or off, and that a press turns around. It has no look and no role.</summary>
/// <remarks>
/// When <see cref="IsOn"/> follows a function, a press does not change it. Then the app does, in <see cref="Toggled"/>:
/// <code>
/// new CheckBox("All").IsOn(() => services.All(static s => s.IsOn)).OnToggled(_ => TurnAll())
/// </code>
/// </remarks>
public abstract partial class Toggleable : Pressable
{
    // Whether it had a mark in its last picture.
    private DrawnMark _drawn;

    // Whether somebody has pressed it. Only then a value outlives a hot reload: else it is the one of the new code.
    private bool _isUsed;

    /// <summary>Initializes a new instance of the <see cref="Toggleable"/> class.</summary>
    protected Toggleable()
    {
    }

    /// <summary>Called after a press, with the pointer, with a key or by a screen reader, and not when the app sets <see cref="IsOn"/>.</summary>
    [RoutedEvent]
    public partial event EventHandler<RoutedEventArgs>? Toggled;

    /// <summary>Gets or sets whether it is on.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial bool IsOn { get; set; }

    /// <summary>Gets or sets what is on the control or beside its mark, such as a text. It can be pressed too.</summary>
    /// <exception cref="InvalidOperationException">The visual is in another one already.</exception>
    public Visual? Content
    {
        get => GetOnlyChild();
        set => SetOnlyChild(value);
    }

    /// <inheritdoc/>
    /// <remarks><see cref="IsOn"/> has the bit 4.</remarks>
    protected override int FadingStates => base.FadingStates | (IsOn ? 4 : 0);

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Actions |= SemanticActions.Toggle;
        semantics.Toggle = IsOn ? SemanticToggle.On : SemanticToggle.Off;
        (Content as DescribedText)?.Describe(ref semantics);
    }

    /// <inheritdoc/>
    protected internal override void OnReloaded(Visual old)
    {
        if (old is Toggleable { _isUsed: true } toggle)
        {
            _isUsed = true;
            TakeState(toggle);
        }
    }

    /// <summary>Gets whether the mark in the next picture was not there before.</summary>
    internal bool TakeNewMark(bool hasMark) => _drawn.Take(this, hasMark);

    /// <summary>Takes over what a press has changed in the control that was here before hot reload.</summary>
    private protected virtual void TakeState(Toggleable old) => Turn(old.IsOn);

    /// <inheritdoc/>
    protected override void OnPress()
    {
        _isUsed = true;
        TurnAround();
        Raise(ToggledEvent);
    }

    /// <summary>Changes the state as a press does.</summary>
    private protected virtual void TurnAround() => Turn(!IsOn);

    /// <summary>Sets <see cref="IsOn"/>, unless only the app can.</summary>
    private protected void Turn(bool isOn)
    {
        if (Bind.IsOn.CanBeWritten())
        {
            IsOn = isOn;
        }
    }
}
