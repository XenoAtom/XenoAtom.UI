// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A row in a <see cref="TreeView{T, TKey}"/>: an arrow when something is in the item, its icon and its content. The tree makes it, and <see cref="Skin.GetTreeRow"/> draws it.</summary>
public sealed partial class TreeRow : ItemRow, ITreeItemRow
{
    private readonly ITree _tree;
    private readonly Func<IconData?>? _getIcon;
    private readonly Func<string?> _getText;
    private Spinner? _spinner;

    internal TreeRow(ItemsView owner, ITree tree, Func<string?> getText, Func<IconData?>? getIcon) : base(owner) => (_tree, _getText, _getIcon) = (tree, getText, getIcon);

    /// <summary>Gets how deep the item is in others. It is 0 for those that are in no other one.</summary>
    [Bindable]
    public partial int Level { get; internal set; }

    /// <summary>Gets whether there is something in the item, or whether nobody knows yet.</summary>
    [Bindable]
    public partial bool HasChildren { get; internal set; }

    /// <summary>Gets whether what is in the item has its rows below this one.</summary>
    [Bindable]
    public partial bool IsExpanded { get; internal set; }

    /// <summary>Gets whether what is in the item is on its way.</summary>
    [Bindable]
    public partial bool IsLoading { get; internal set; }

    /// <summary>Gets the icon of the item, or <see langword="null"/>.</summary>
    public IconData? Icon => _getIcon?.Invoke();

    /// <summary>Gets whether the content begins behind the room for an icon. In a tree with icons all do, so that they stand below each other.</summary>
    public bool HasIconRoom => _getIcon is not null;

    /// <summary>Gets the deepest level of all rows. A renderer finds out with it how far apart the levels can be.</summary>
    public int DeepestLevel => _tree.DeepestLevel;

    /// <inheritdoc/>
    internal override double Indent => TreeShape.GetArrowTarget(TreeShape.GetStart(Bind.Level.Peek(), _tree.DeepestLevel, Bind.Size.Peek().Width, Scope!.Sizes), 0, Scope!.Sizes).Left;

    /// <summary>Gets the field in which somebody writes another name, or <see langword="null"/>. A renderer gives it the place of the <see cref="ItemRow.Content"/>.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial Visual? Editor { get; private set; }

    /// <summary>Gets what shows in the place of the arrow that something is on its way, or <see langword="null"/>. It is not seen in the first moment, and until then the arrow is still there.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial Spinner? SpinnerPart { get; private set; }

    /// <summary>Gets or sets where a press opens and closes the item, from the start of the row and with <see cref="Visual.IsRightToLeft"/> from its right side. A renderer sets it with the places of the parts.</summary>
    public RectF64 ArrowPlace { get; set; }

    /// <summary>Gets or sets which one of those beside it the item is.</summary>
    [Bindable]
    internal partial SemanticPosition Place { get; set; }

    bool ITreeItemRow.HitsArrow(in PointerEvent e)
    {
        var point = e.GetPosition(this);
        return Bind.HasChildren.Peek() && ArrowPlace.Contains(new PointF64(IsRightToLeft ? Bind.Size.Peek().Width - point.X : point.X, point.Y));
    }

    void ITreeItemRow.ShowPlace(int level, bool hasChildren, bool isExpanded, bool isLoading, SemanticPosition place)
    {
        (Level, HasChildren, IsExpanded, Place) = (level, hasChildren, isExpanded, place);
        ShowLoading(isLoading);
    }

    /// <summary>Has a sign that something is on its way as long as this is so.</summary>
    private void ShowLoading(bool isLoading)
    {
        IsLoading = isLoading;
        if (isLoading && _spinner is null)
        {
            AddChild(_spinner = new Spinner());
            SpinnerPart = _spinner;
        }
        else if (!isLoading && _spinner is not null)
        {
            SpinnerPart = null;
            RemoveChild(_spinner);
            _spinner = null;
        }
    }

    internal void StartEdit(Visual editor)
    {
        AddChild(editor);
        Editor = editor;
    }

    internal void EndEdit(Visual editor)
    {
        Editor = null;
        RemoveChild(editor);
    }

    /// <inheritdoc/>
    internal override void OnFocusLeft(Visual? next) => _tree.OnFocusLeft(this, next);

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetTreeRow(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Role = Role.TreeItem;
        semantics.Name = _getText();
        semantics.Level = Level;
        semantics.Position = Place;
        if (HasChildren)
        {
            semantics.States |= IsExpanded ? SemanticStates.Expanded : SemanticStates.Collapsed;
            semantics.Actions |= IsExpanded ? SemanticActions.Collapse : SemanticActions.Expand;
        }

        if (IsLoading)
        {
            semantics.States |= SemanticStates.Busy;
        }
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request) => request.Action switch
    {
        SemanticActions.Expand => _tree.Open(this, isOpen: true),
        SemanticActions.Collapse => _tree.Open(this, isOpen: false),
        _ => base.OnAction(request),
    };
}

/// <summary>What a row knows of its tree. The type of the items is only known to the tree.</summary>
internal interface ITree
{
    int DeepestLevel { get; }

    /// <summary>Opens or closes the item of a row for a person or a program.</summary>
    bool Open(ItemRow row, bool isOpen);

    /// <summary>Reads again what is in an item, after it was not possible.</summary>
    void TryAgain(TreeWaitingRow row);

    void OnFocusLeft(ItemRow row, Visual? next);
}
