// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A row in a <see cref="SelectionList{T, TKey}"/>: a check box and the content of its item. The list makes it, and <see cref="Skin.GetCheckRow"/> draws it.</summary>
public sealed partial class CheckRow : ItemRow
{
    private readonly ICheckList _list;
    private readonly Func<string?> _getText;

    internal CheckRow(ItemsView owner, ICheckList list, Func<string?> getText) : base(owner) => (_list, _getText) = (list, getText);

    /// <summary>Gets whether the item is checked.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial bool IsChecked { get; internal set; }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetCheckRow(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Name = _getText();
        semantics.Actions |= SemanticActions.Toggle;
        semantics.Toggle = IsChecked ? SemanticToggle.On : SemanticToggle.Off;
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request) => request.Action == SemanticActions.Toggle ? _list.Toggle(this) : base.OnAction(request);
}

/// <summary>What a row knows of its list. The type of the items is only known to the list.</summary>
internal interface ICheckList
{
    /// <summary>Turns the check of a row around, for a person or a program.</summary>
    bool Toggle(CheckRow row);
}
