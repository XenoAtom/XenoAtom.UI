// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A choice in the open list of a <see cref="ComboBox"/> or a <see cref="ComboBox{T}"/>. The field makes it, and <see cref="Skin.GetComboRow"/> draws it.</summary>
public sealed class ComboRow : ItemRow
{
    private readonly ComboList _list;
    private readonly ComboPart _part;
    private readonly State<int> _choice;

    internal ComboRow(ComboList list, ComboPart part, State<int> choice) : base(list)
    {
        (_list, _part, _choice) = (list, part, choice);
        SetContent(new TextBlock(() => Text) { MaxLines = 1, Trimming = TextTrimming.End });
    }

    /// <summary>Gets what a user reads.</summary>
    public string Text => _choice.Value is var choice && choice < _part.Combo.ChoiceCount ? _part.Combo.GetChoiceText(choice) : ""; // The list can have become shorter, and the row goes a moment later.

    /// <summary>Gets whether the field has this choice now.</summary>
    public bool IsChosen => _part.Combo.ChosenIndex == _choice.Value;

    /// <summary>Gets the visual with <see cref="Text"/>. A renderer gives it its place and draws it.</summary>
    public Visual Label => Content!;

    /// <inheritdoc/>
    protected override int FadingStates => 0;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetComboRow(this);
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        e.IsHandled = true;
        if (e.Button == PointerButton.Left)
        {
            _list.GoTo(this);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        e.IsHandled = true;
        if (e is { Button: PointerButton.Left, IsInside: true })
        {
            _part.Take(_choice.Peek());
        }
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Name = Text;
        semantics.Actions = (semantics.Actions & ~SemanticActions.Press) | SemanticActions.Select;
        if (IsChosen)
        {
            semantics.States |= SemanticStates.Selected;
        }
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request) => request.Action == SemanticActions.Select ? _part.Take(_choice.Peek()) : base.OnAction(request);
}
