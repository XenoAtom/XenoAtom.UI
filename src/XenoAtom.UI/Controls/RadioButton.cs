// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>One of the choices of a <see cref="RadioGroup"/>. <see cref="RadioButton{T}"/> has the value for which it stands.</summary>
public abstract partial class RadioButton : Pressable
{
    // Whether it had its dot in its last picture.
    private DrawnMark _drawn;

    private protected RadioButton()
    {
    }

    /// <summary>Gets the group in which the button is, or <see langword="null"/>. Without one, nothing happens when it is pressed.</summary>
    [Bindable]
    public partial RadioGroup? RadioGroup { get; private protected set; }

    /// <summary>Gets whether it is chosen: the group has its value.</summary>
    public abstract bool IsOn { get; }

    /// <summary>Gets or sets what is beside the mark, such as a text. It can be pressed too.</summary>
    /// <exception cref="InvalidOperationException">The visual is in another one already.</exception>
    public Visual? Content
    {
        get => GetOnlyChild();
        set => SetOnlyChild(value);
    }

    /// <inheritdoc/>
    /// <remarks><see cref="IsOn"/> has the bit 4. A pointer that goes along the row leaves no trail.</remarks>
    protected override int FadingStates => IsOn ? 4 : 0;

    /// <summary>Gets whether the dot in the next picture was not there before.</summary>
    internal bool TakeNewMark(bool hasMark) => _drawn.Take(this, hasMark);

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetRadioButton(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Role = Role.RadioButton;
        semantics.Actions |= SemanticActions.Select;
        (Content as DescribedText)?.Describe(ref semantics);
        if (IsOn)
        {
            semantics.States |= SemanticStates.Selected;
        }

        if (RadioGroup is { } group)
        {
            var (count, index) = ItemTree.Count(group, this, withDisabled: true);
            semantics.Position = index >= 0 ? new SemanticPosition(index, count) : null;
        }
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        if (request.Action != SemanticActions.Select)
        {
            return base.OnAction(request);
        }

        Act();
        return true;
    }

    /// <summary>Gets <see cref="IsOn"/>, and nobody hears of a change.</summary>
    internal bool IsChosen()
    {
        using var untracked = Run.Untracked();
        return IsOn;
    }
}
