// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>One of the choices of a <see cref="SegmentedControl"/>, which makes it.</summary>
public sealed partial class SegmentButton : Pressable
{
    private readonly SegmentedControl _control;
    private readonly int _index;

    internal SegmentButton(SegmentedControl control, int index, Visual content)
    {
        ArgumentNullException.ThrowIfNull(content);
        (_control, _index, Grow) = (control, index, 1);
        SetOnlyChild(content);
    }

    /// <summary>Gets whether it is chosen.</summary>
    public bool IsChosen => _control.ChosenIndex == _index;

    /// <summary>Gets what is on it.</summary>
    public Visual Content => GetOnlyChild()!;

    /// <inheritdoc/>
    /// <remarks>The keyboard is on the whole control.</remarks>
    protected internal override bool IsFocusable => false;

    /// <inheritdoc/>
    /// <remarks><see cref="IsChosen"/> has the bit 4. A pointer that goes along the row leaves no trail.</remarks>
    protected override int FadingStates => IsChosen ? 4 : 0;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetSegmentButton(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Role = Role.RadioButton;
        semantics.Actions |= SemanticActions.Select;
        semantics.Position = new SemanticPosition(_index, _control.Segments.Length);
        if (IsChosen)
        {
            semantics.States |= SemanticStates.Selected;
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

    /// <inheritdoc/>
    protected override void OnPress() => _control.Choose(_index);
}
