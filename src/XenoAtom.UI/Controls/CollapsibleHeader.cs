// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The title of a <see cref="Collapsible"/>, which opens and closes it. The control makes it, and <see cref="Skin.GetCollapsibleHeader"/> draws it.</summary>
public sealed class CollapsibleHeader : Pressable
{
    private readonly TextBlock _label;
    private readonly TextBlock _summary;

    internal CollapsibleHeader(Collapsible owner)
    {
        Owner = owner;
        AddChild(_label = new TextBlock { Wrapping = TextWrapping.NoWrap, Trimming = TextTrimming.End }.Text(() => owner.Title));
        AddChild(_summary = new TextBlock { Wrapping = TextWrapping.NoWrap, Trimming = TextTrimming.End }.Text(() => owner.Summary));
    }

    /// <summary>Gets the control to which it belongs.</summary>
    public Collapsible Owner { get; }

    /// <summary>Gets the visual with the title.</summary>
    public Visual Label => _label;

    /// <summary>Gets the visual with the <see cref="Collapsible.Summary"/>.</summary>
    public Visual SummaryPart => _summary;

    /// <inheritdoc/>
    protected override bool TakesEnter => true;

    /// <inheritdoc/>
    /// <remarks>In an <see cref="Accordion"/> it stands in a row, where a pointer that moves would leave a trail.</remarks>
    protected override int FadingStates => 0;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetCollapsibleHeader(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        (semantics.Role, semantics.Name, semantics.Value) = (Role.Button, Owner.Title, Owner.Summary);
        semantics.States |= Owner.IsExpanded ? SemanticStates.Expanded : SemanticStates.Collapsed;
        semantics.Actions |= SemanticActions.Press | (Owner.IsExpanded ? SemanticActions.Collapse : SemanticActions.Expand);
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        if (request.Action is not (SemanticActions.Expand or SemanticActions.Collapse))
        {
            return base.OnAction(request);
        }

        if (Owner.Bind.IsExpanded.Peek() != (request.Action == SemanticActions.Expand))
        {
            Act();
        }

        return true;
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        base.OnKeyDown(ref e);
        if (!e.IsHandled && e.Modifiers == KeyModifiers.None && Owner.Accordion?.Find(Owner, e.Key) is { } next)
        {
            e.IsHandled = true;
            next.HeaderPart.Focus();
            next.HeaderPart.ScrollIntoView();
        }
    }

    /// <inheritdoc/>
    protected override void OnPress() => Owner.Toggle();
}
