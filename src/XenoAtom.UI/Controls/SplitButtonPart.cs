// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>One of the two parts of a <see cref="SplitButton"/>. The control makes them, and <see cref="Skin.GetSplitButtonPart"/> draws them.</summary>
public sealed class SplitButtonPart : Pressable
{
    internal SplitButtonPart(SplitButton owner, bool isArrow) => (Owner, IsArrow) = (owner, isArrow);

    /// <summary>Gets the button to which it belongs.</summary>
    public SplitButton Owner { get; }

    /// <summary>Gets whether it opens the menu.</summary>
    public bool IsArrow { get; }

    /// <summary>Gets whether it is down: somebody holds it, or its menu is open.</summary>
    public bool IsDown => IsPressed || (IsArrow && Owner.IsMenuOpen);

    /// <summary>Gets what is on it. The arrow has nothing, because a renderer draws it.</summary>
    public Visual? Content
    {
        get => GetOnlyChild();
        internal set => SetOnlyChild(value);
    }

    /// <inheritdoc/>
    protected override bool TakesEnter => true;

    /// <inheritdoc/>
    protected override int FadingStates => Owner.Kind == ButtonKind.Quiet ? 0 : base.FadingStates | (IsDown ? 2 : 0);

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetSplitButtonPart(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        (semantics.Role, semantics.Actions) = (Role.Button, semantics.Actions | SemanticActions.Press);
        if (IsArrow)
        {
            semantics.Name = Owner.MenuName ?? UIStrings.Of(this).OtherActions;
            semantics.States |= Owner.IsMenuOpen ? SemanticStates.Expanded : SemanticStates.Collapsed;
            semantics.Actions |= Owner.IsMenuOpen ? SemanticActions.Collapse : SemanticActions.Expand;
        }
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        switch (request.Action)
        {
            case SemanticActions.Expand when IsArrow:
                Act();
                return true;
            case SemanticActions.Collapse when IsArrow:
                Owner.Menu.Close();
                return true;
            default:
                return base.OnAction(request);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        base.OnKeyDown(ref e);
        if (!e.IsHandled && e is { Key: Key.Down, Modifiers: KeyModifiers.None or KeyModifiers.Alt })
        {
            e.IsHandled = true;
            if (!e.IsRepeat)
            {
                Owner.OpenMenu();
            }
        }
    }

    /// <inheritdoc/>
    protected override void OnPress()
    {
        if (IsArrow)
        {
            Owner.OpenMenu();
        }
        else
        {
            Owner.OnMainPressed();
        }
    }
}
