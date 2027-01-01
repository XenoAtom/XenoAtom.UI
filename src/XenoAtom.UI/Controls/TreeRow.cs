// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>
/// A row in a <see cref="TreeView{T, TKey}"/>. From its start to its end it has an arrow when something is in the item, the check box, the icon, the content, the badge, and at the edge the end or the actions. A
/// second line can be below the content. The tree makes it, and <see cref="Skin.GetTreeRow"/> draws it.
/// </summary>
public sealed partial class TreeRow : ItemRow, ITreeItemRow
{
    private readonly ITree _tree;
    private readonly Func<IconData?>? _getIcon;
    private readonly Func<ThemeColor>? _getIconColor;
    private readonly Func<string?> _getText;
    private Spinner? _spinner;

    internal TreeRow(ItemsView owner, ITree tree, Func<string?> getText, Func<IconData?>? getIcon, Func<ThemeColor>? getIconColor) : base(owner)
        => (_tree, _getText, _getIcon, _getIconColor) = (tree, getText, getIcon, getIconColor);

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

    /// <summary>Gets the color of the <see cref="Icon"/>, or <see cref="ThemeColor.Inherited"/> for the usual one.</summary>
    public ThemeColor IconColor => _getIconColor?.Invoke() ?? default;

    /// <summary>Gets whether the content begins behind the room for an icon. In a tree with icons all do, so that they stand below each other.</summary>
    public bool HasIconRoom => _getIcon is not null || IconPart is not null;

    /// <summary>Gets the check box of the item, or <see langword="null"/>. It is not visible for an item without one. See <see cref="TreeView{T, TKey}.Checks"/>.</summary>
    public CheckBox? CheckPart { get; private set; }

    /// <summary>Gets what stands in the place of the <see cref="Icon"/>, or <see langword="null"/>. See <see cref="TreeView{T, TKey}.IconContent"/>.</summary>
    public Visual? IconPart { get; private set; }

    /// <summary>Gets what stands behind the content, or <see langword="null"/>. See <see cref="TreeView{T, TKey}.BadgeContent"/>.</summary>
    public Visual? BadgePart { get; private set; }

    /// <summary>Gets the line below the content, or <see langword="null"/>. It is not visible for an item without one. See <see cref="TreeView{T, TKey}.ItemDetail"/>.</summary>
    public Visual? DetailPart { get; private set; }

    /// <summary>Gets what stands at the end of the row, or <see langword="null"/>. Where the actions are shown, it is not. See <see cref="TreeView{T, TKey}.ItemEnd"/>.</summary>
    public Visual? EndPart { get; private set; }

    /// <summary>
    /// Gets or sets how far the middle of the first line is from the top of the row. What stands beside the content is at this height, also when the row has several lines. A renderer sets it with
    /// the places of the parts, and draws the arrow and the icon with it.
    /// </summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial double LineCenter { get; set; }

    /// <summary>Gets or sets which parts have no room. A renderer that gives them their places sets it, so that the keyboard and a screen reader do not find what nobody sees.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    internal partial (bool Badge, bool End, bool Actions) HasNoRoom { get; set; }

    /// <inheritdoc/>
    internal override bool ShowsChild(Visual child)
        => ReferenceEquals(child, EndPart) ? !HasNoRoom.End : ReferenceEquals(child, BadgePart) ? !HasNoRoom.Badge : !ReferenceEquals(child, Bind.ActionsPart.Peek()) || !HasNoRoom.Actions;

    /// <inheritdoc/>
    internal override bool HasOwnPress(Visual pressed) => base.HasOwnPress(pressed) || CheckPart?.IsSelfOrAround(pressed) == true;

    /// <inheritdoc/>
    internal override bool LetsActionsFloat => false;

    /// <inheritdoc/>
    internal override bool IsEdited => Editor is not null;

    /// <summary>Gets whether a line shows each level around the item, see <see cref="TreeView{T, TKey}.ShowsLines"/>.</summary>
    public bool ShowsLines => _tree.ShowsLines;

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

    /// <summary>Adds what stands beside the content. It is called once, before the tree shows the row.</summary>
    internal void SetParts(CheckBox? check, Visual? icon, Visual? badge, Visual? detail, Visual? end)
    {
        (CheckPart, IconPart, BadgePart, DetailPart, EndPart) = (Add(check), Add(icon), Add(badge), Add(detail), Add(end));

        TPart? Add<TPart>(TPart? part)
            where TPart : Visual
        {
            if (part is not null)
            {
                AddChild(part);
            }

            return part;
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
        semantics.Help = Join(Join(ReadPart(DetailPart), ReadPart(BadgePart)), ReadPart(EndPart));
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

        if (CheckPart is { IsCollapsed: false } check)
        {
            semantics.Actions |= SemanticActions.Toggle;
            semantics.Toggle = check.IsMixed ? SemanticToggle.Mixed : check.IsOn ? SemanticToggle.On : SemanticToggle.Off;
        }
    }

    /// <summary>Gets what a screen reader says for a part: its name, or its text.</summary>
    private static string? ReadPart(Visual? part) => part is null || part.IsCollapsed ? null : part.Name ?? (part as TextBlock)?.Shown?.Text.ToString();

    private static string? Join(string? first, string? second) => string.IsNullOrEmpty(first) ? string.IsNullOrEmpty(second) ? null : second : string.IsNullOrEmpty(second) ? first : $"{first}, {second}";

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request) => request.Action switch
    {
        SemanticActions.Expand => _tree.Open(this, isOpen: true),
        SemanticActions.Collapse => _tree.Open(this, isOpen: false),
        SemanticActions.Toggle => CheckPart is { IsCollapsed: false } check && check.OnAction(request),
        _ => base.OnAction(request),
    };
}

/// <summary>What a row knows of its tree. The type of the items is only known to the tree.</summary>
internal interface ITree
{
    int DeepestLevel { get; }

    /// <summary>Gets whether lines join the items that belong together. In a grid, the cells have lines of their own.</summary>
    bool ShowsLines => false;

    /// <summary>Opens or closes the item of a row for a person or a program.</summary>
    bool Open(ItemRow row, bool isOpen);

    /// <summary>Reads again what is in an item, after it was not possible.</summary>
    void TryAgain(TreeWaitingRow row);

    void OnFocusLeft(ItemRow row, Visual? next);
}
