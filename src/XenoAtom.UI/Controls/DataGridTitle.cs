// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The title of a column. A click sorts the items by it, and the hand can bring it to another place. The grid makes it.</summary>
public sealed partial class DataGridTitle : Pressable
{
    private readonly DataGridHeader _header;
    private bool _adds;

    internal DataGridTitle(DataGridHeader header, DataGridColumn column)
    {
        _header = header;
        Column = column;
        VerticalAlignment = VerticalAlignment.Stretch;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        SetOnlyChild(new TextBlock { Wrapping = TextWrapping.NoWrap, Trimming = TextTrimming.End }.Text(() => Column.ShownTitle));
    }

    /// <summary>Gets the column. A title whose column is scrolled far away gets another one.</summary>
    [Bindable]
    public partial DataGridColumn Column { get; internal set; }

    /// <summary>Gets the text of the title.</summary>
    public Visual Label => GetOnlyChild()!;

    /// <summary>Gets whether the items are sorted by this column, and in which direction: whether the largest one comes first, or <see langword="null"/>.</summary>
    public bool? IsDescending => _header.Columns.FindSort(Column)?.Sort.IsDescending;

    /// <summary>Gets whether the items are sorted by this column, and the grid still looks for their order, because they are very many. See <see cref="ItemsView.IsArranging"/>.</summary>
    public bool IsArranging => IsDescending is not null && _header.Grid.IsArranging;

    /// <summary>Gets which one it is of several columns by which the items are sorted, from 1 on, or 0 when it is the only one or none.</summary>
    public int SortNumber => _header.Columns.Sorts.Count > 1 ? _header.Columns.FindSort(Column)?.Number ?? 0 : 0;

    /// <summary>Gets whether the keys of the header are for this title now.</summary>
    public bool ShowsCurrent => ReferenceEquals(_header.Current, Column) && _header.IsFocused && SystemWindow is { IsFocusVisible: true };

    /// <summary>Gets whether the hand has taken it to another place.</summary>
    [Bindable]
    public partial bool IsMoving { get; private set; }

    /// <inheritdoc/>
    /// <remarks>The whole header has the keyboard.</remarks>
    protected internal override bool IsFocusable => false;

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => Column.IsSortable || Column.CanMove;

    /// <inheritdoc/>
    protected internal override DragDirections TouchDrag => Column.CanMove ? DragDirections.Horizontal : DragDirections.None;

    /// <summary>For a renderer: tells how wide the title is with all that belongs to it. A column that goes by its content is never narrower.</summary>
    /// <param name="width">The width.</param>
    public void TellWidth(double width)
    {
        _ = _header.Columns.Fits;
        if (Column.Width.Kind == TrackKind.Auto)
        {
            _header.Columns.Tell(Column, width);
        }
    }

    /// <inheritdoc/>
    /// <remarks>It stands in a row, where a pointer that moves would leave a trail.</remarks>
    protected override int FadingStates => 0;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetDataGridTitle(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Role = Role.ColumnHeader;
        semantics.Name = Column.ShownTitle is { Length: > 0 } title ? title : Column.Name;
        semantics.Value = IsDescending is { } isDescending ? isDescending ? UIStrings.Of(this).SortedDescending : UIStrings.Of(this).SortedAscending : null;
        semantics.Help = Column.Group;
        if (_header.Columns.Places is { } places && places.IndexOf(Column) is >= 0 and var index)
        {
            semantics.Position = new SemanticPosition(index, places.Items.Length);
        }

        semantics.Actions |= (Column.IsSortable ? SemanticActions.Press : 0) | (Column.IsResizable ? SemanticActions.Increase | SemanticActions.Decrease : 0) | SemanticActions.ScrollIntoView;
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        if (request.Action is SemanticActions.Increase or SemanticActions.Decrease && Column.IsResizable)
        {
            _header.Columns.ResizeBy(Column, request.Action == SemanticActions.Increase ? GridColumns.Step : -GridColumns.Step);
            return true;
        }

        return base.OnAction(request);
    }

    /// <inheritdoc/>
    protected internal override void OnPointerMoved(ref PointerEvent e)
    {
        base.OnPointerMoved(ref e);
        if (e.IsHandled && Column.CanMove && (IsMoving || e.IsDragging))
        {
            IsMoving = true;
            Strip.ShowInsertion(Column, e.GetPosition(Strip).X);
        }
        else if (IsMoving)
        {
            Strip.HideInsertion();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        if (IsMoving && e.Button == PointerButton.Left)
        {
            e.IsHandled = true;
            var place = Strip.FindInsertion(Column, e.GetPosition(Strip).X);
            CancelPress();
            EndMove();
            if (place is var (before, _) && Column.CanMove)
            {
                _header.Columns.Move(Column, before);
            }

            return;
        }

        _adds = (e.Modifiers & KeyModifiers.Shift) != 0;
        base.OnPointerReleased(ref e);
        _adds = false;
    }

    /// <inheritdoc/>
    protected internal override void OnPointerCanceled()
    {
        base.OnPointerCanceled();
        EndMove();
    }

    /// <inheritdoc/>
    protected override void OnPress() => _header.Columns.Sort(Column, _adds);

    private DataGridTitles Strip => (DataGridTitles)Parent!;

    private void EndMove()
    {
        IsMoving = false;
        (Parent as DataGridTitles)?.HideInsertion();
    }
}
