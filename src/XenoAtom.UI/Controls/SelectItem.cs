// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>A row in the open list of a <see cref="Select"/>. The control makes it, and <see cref="Skin.GetSelectItem"/> draws it.</summary>
public sealed class SelectItem : Control
{
    private readonly Select _select;

    internal SelectItem(Select select, int index)
    {
        (_select, Index) = (select, index);

        // The list can have become shorter, and the row goes a moment later.
        SetOnlyChild(new TextBlock { Wrapping = TextWrapping.NoWrap, MaxLines = 1 }.Text(() => index < select.ChoiceCount ? select.GetChoiceText(index) : ""));
        this.IsEnabled(() => select.CanChoose(index));
    }

    /// <summary>Gets which choice it is.</summary>
    public int Index { get; }

    /// <summary>Gets whether the control has this choice now.</summary>
    public bool IsChosen => _select.ChosenIndex == Index;

    /// <summary>Gets its text.</summary>
    public TextBlock Label => (TextBlock)GetOnlyChild()!;

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => true;

    /// <inheritdoc/>
    protected internal override bool IsFocusable => true;

    /// <inheritdoc/>
    /// <remarks>The eye follows the row to which somebody goes, so the last one does not stay.</remarks>
    protected override int FadingStates => 0;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetSelectItem(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        semantics.Role = Role.ListItem;
        semantics.Name = Label.Text;
        semantics.Actions |= SemanticActions.Select;
        semantics.Position = new SemanticPosition(Index, _select.ChoiceCount);
        if (IsChosen)
        {
            semantics.States |= SemanticStates.Selected;
        }
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request) => request.Action == SemanticActions.Select ? _select.Take(Index) : base.OnAction(request);

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e) => FindList()?.HandleKey(ref e);

    /// <inheritdoc/>
    protected internal override TextInputRequest? GetTextInput() => FindList()?.Typed.GetRequest(this);

    /// <inheritdoc/>
    protected internal override void OnTextInput(in TextInputEvent e) => FindList()?.OnText(e);

    private SelectList? FindList()
    {
        for (var visual = PlaceParent; visual is not null; visual = visual.PlaceParent)
        {
            if (visual is SelectList list)
            {
                return list;
            }
        }

        return null;
    }
}
