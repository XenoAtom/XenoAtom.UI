// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>What stands above the rows of a <see cref="DataGrid{T, TKey}"/>: the titles of the columns, and the fields for the filters. The grid makes it.</summary>
/// <remarks>
/// Tab comes to it. Left, Right, Home and End go to a title, and Space and Enter sort by it, with Shift in addition to the others. With Ctrl, or ⌘ on a Mac, Left and Right make the column narrower
/// and wider, and with Shift too they bring it to another place.
/// </remarks>
public sealed partial class DataGridHeader : Control
{
    private readonly DataGridTitles _scrolled;
    private readonly LeavingParts _leaving;
    private DataGridTitles? _frozen;
    private DataGridTitles? _frozenAtEnd;

    internal DataGridHeader(ItemsView grid, GridColumns columns)
    {
        (Grid, Columns, _leaving) = (grid, columns, new LeavingParts(this, RemoveChild));
        HorizontalAlignment = HorizontalAlignment.Stretch;
        AddChild(_scrolled = new DataGridTitles(this, ColumnPart.Scrolled));
    }

    internal ItemsView Grid { get; }

    internal GridColumns Columns { get; }

    /// <summary>Gets the column whose title the keys are for.</summary>
    [Bindable]
    internal partial DataGridColumn? Current { get; private set; }

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => true;

    /// <inheritdoc/>
    protected internal override bool IsFocusable => Columns.Places is { Items.Length: > 0 };

    /// <inheritdoc/>
    /// <remarks>Who sorts with the pointer goes on in the rows with the keys.</remarks>
    internal override bool IsFocusedByPress => false;

    /// <summary>Makes the titles that are needed now.</summary>
    internal void Update()
    {
        _leaving.Update();
        var hasFrozen = Columns.Places!.Frozen > 0;
        if (hasFrozen && _frozen is null)
        {
            // Tab comes to these first.
            InsertChild(0, _frozen = new DataGridTitles(this, ColumnPart.Start));
        }
        else if (!hasFrozen && _frozen is { } part)
        {
            _frozen = null;
            _leaving.Add(part);
        }

        var hasEnd = Columns.Places.ScrolledEnd < Columns.Places.Items.Length;
        if (hasEnd && _frozenAtEnd is null)
        {
            InsertChild(_frozen is null ? 1 : 2, _frozenAtEnd = new DataGridTitles(this, ColumnPart.End));
        }
        else if (!hasEnd && _frozenAtEnd is { } last)
        {
            _frozenAtEnd = null;
            _leaving.Add(last);
        }

        _frozen?.Update();
        _scrolled.Update();
        _frozenAtEnd?.Update();
    }

    /// <summary>For a renderer: measures the titles and the filters.</summary>
    /// <param name="context">The context of <see cref="ControlRenderer{TControl}.Measure"/>.</param>
    /// <returns>The size.</returns>
    public SizeHints MeasureTitles(MeasureContext context)
    {
        _ = Children.Length;
        var height = context.Measure(_scrolled, LayoutConstraints.Unbounded).Natural.Height;
        height = _frozen is { } part ? Math.Max(height, context.Measure(part, LayoutConstraints.Unbounded).Natural.Height) : height;
        height = _frozenAtEnd is { } last ? Math.Max(height, context.Measure(last, LayoutConstraints.Unbounded).Natural.Height) : height;
        return new SizeHints { Natural = new SizeF64(0, height), ShrinkX = 1, GrowX = 1 };
    }

    /// <summary>For a renderer: gives the titles their places above the cells.</summary>
    /// <param name="context">The context of <see cref="ControlRenderer{TControl}.Arrange"/>.</param>
    public void ArrangeTitles(ArrangeContext context)
    {
        _ = Children.Length;
        if (Columns.Places is not { } places)
        {
            return;
        }

        // The rows have some space around them, and a scroll bar beside them.
        var (bounds, frozen) = (context.Bounds, places.FrozenWidth);
        var padding = context.Round(Grid.Rows.Padding);
        var room = Math.Max(0, Grid.ScrollPart.Viewport.Width - padding.Size.Width);
        var (start, end) = (padding.Left + frozen, padding.Left + (_frozenAtEnd is null ? Math.Max(room, frozen) : places.EndLeft));
        _scrolled.SeenPart = IsRightToLeft ? new RectF64(bounds.Width - end, 0, bounds.Width - start, bounds.Height) : new RectF64(start, 0, end, bounds.Height);
        context.Arrange(_scrolled, RectF64.FromSize(start, 0, _frozenAtEnd is null ? Math.Max(places.Total, room) - frozen : places.GetWidth(ColumnPart.Scrolled), bounds.Height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        if (_frozen is { } part)
        {
            context.Arrange(part, RectF64.FromSize(padding.Left, 0, frozen, bounds.Height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }

        if (_frozenAtEnd is { } last)
        {
            context.Arrange(last, RectF64.FromSize(end, 0, places.EndWidth, bounds.Height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }
    }

    /// <summary>For a renderer: draws the titles.</summary>
    /// <param name="context">The context of <see cref="ControlRenderer{TControl}.Render"/>.</param>
    public void DrawTitles(DrawContext context)
    {
        _ = Children.Length;
        context.Draw(_scrolled);
        if (_frozen is { } part)
        {
            context.Draw(part);
        }

        if (_frozenAtEnd is { } last)
        {
            context.Draw(last);
        }

        Columns.Places?.DrawEdges(context, Round(Grid.Rows.Padding, SystemWindow!.Scale).Left, IsRightToLeft);
    }

    /// <summary>Gets the title of a column, when it has one now.</summary>
    internal DataGridTitle? FindTitle(DataGridColumn column) => _frozen?.FindTitle(column) ?? _scrolled.FindTitle(column) ?? _frozenAtEnd?.FindTitle(column);

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetDataGridHeader(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        semantics.Role = Role.Row;
        _ = Columns.Places;
        _ = Columns.Reach;
        semantics.ActiveItem = Current is { } column ? FindTitle(column) : null;
    }

    /// <inheritdoc/>
    protected internal override void OnFocusGot()
    {
        if (Columns.Bind.Places.Peek() is { Items.Length: > 0 } places && places.IndexOf(Bind.Current.Peek()) < 0)
        {
            GoTo(places, 0);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        if (!IsFocused)
        {
            // From a filter down to what it has found.
            if (e.Key == Key.Down && e.Modifiers == KeyModifiers.None)
            {
                e.IsHandled = Grid.Focus();
            }

            return;
        }

        var (primary, modifiers) = (Grid.PrimaryKey, e.Modifiers);
        if (Columns.Bind.Places.Peek() is not { Items.Length: > 0 } places)
        {
            return;
        }

        var index = Math.Max(0, places.IndexOf(Bind.Current.Peek()));
        var column = places.Items[index].Column;
        var step = e.Key switch
        {
            Key.Left => IsRightToLeft ? 1 : -1,
            Key.Right => IsRightToLeft ? -1 : 1,
            _ => 0,
        };
        if (step != 0 && modifiers == KeyModifiers.None)
        {
            e.IsHandled = true;
            GoTo(places, index + step);
        }
        else if (step != 0 && modifiers == primary)
        {
            e.IsHandled = true;
            Columns.ResizeBy(column, step * GridColumns.Step);
        }
        else if (step != 0 && modifiers == (primary | KeyModifiers.Shift))
        {
            e.IsHandled = true;
            var part = places.GetPart(index);
            var (first, end) = places.GetRange(part);
            if (column.CanMove && index + step >= first && index + step < end)
            {
                Columns.Move(column, Columns.FindBefore(places, step > 0 ? index + 2 : index - 1, part));
            }
        }
        else if (e.Key is Key.Home or Key.End && modifiers == KeyModifiers.None)
        {
            e.IsHandled = true;
            GoTo(places, e.Key == Key.Home ? 0 : places.Items.Length - 1);
        }
        else if (e.Key is Key.Space or Key.Enter && modifiers is KeyModifiers.None or KeyModifiers.Shift && column.IsSortable)
        {
            e.IsHandled = true;
            if (!e.IsRepeat)
            {
                Columns.Sort(column, adds: modifiers == KeyModifiers.Shift);
            }
        }
        else if (e.Key == Key.Down && modifiers == KeyModifiers.None)
        {
            e.IsHandled = Grid.Focus();
        }
    }

    private void GoTo(ColumnPlaces places, int index)
    {
        if ((uint)index < (uint)places.Items.Length)
        {
            Current = places.Items[index].Column;
            Columns.Show(Current);
        }
    }
}
