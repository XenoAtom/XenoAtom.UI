// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.DragDrop;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>What the rows of a list have to do with drag and drop. Only a list that uses it has one.</summary>
internal abstract class RowDrag
{
    /// <summary>Gets whether the user can drag a row now.</summary>
    public abstract bool CanDrag { get; }

    /// <summary>Somebody has pressed a row.</summary>
    /// <param name="index">The index of the row, or -1 when the press is for something else.</param>
    public abstract void Press(int index);

    /// <summary>Gets whether the app gives what is dragged, so that Copy is for it.</summary>
    public abstract bool HasData { get; }

    /// <summary>Moves the current row, or the selected ones when it is one of them, by one place.</summary>
    /// <param name="step">1 or -1.</param>
    /// <returns>Whether the user can move rows here.</returns>
    public abstract bool Move(int step);
}

/// <inheritdoc cref="RowDrag"/>
internal sealed class RowDrag<T, TKey>(ItemsView<T, TKey> list) : RowDrag
    where TKey : notnull
{
    private readonly List<BetweenRows> _between = [];
    private Func<IReadOnlyList<T>, DragData?>? _create;
    private Func<bool>? _canMove;
    private bool _isSource;

    // The item that was pressed, and where it was then. Its row can get another item while the button is down.
    private (int Index, TKey Key)? _pressed;

    /// <inheritdoc/>
    public override bool CanDrag => _create is not null || CanMove;

    /// <inheritdoc/>
    public override bool HasData => _create is not null;

    private bool CanMove => _canMove?.Invoke() == true && list.MovableItems is not null;

    public void SetSource(Func<IReadOnlyList<T>, DragData?> create)
    {
        if (_create is not null)
        {
            throw new InvalidOperationException($"The rows of {list} can be dragged already.");
        }

        BeSource();
        _create = create;
    }

    public void SetMove(Func<bool> canMove)
    {
        if (_canMove is null)
        {
            BeSource();
            DragParts.Get(list).AddTarget(new OwnRows(this), list);
        }

        _canMove = canMove;
    }

    public void AddTarget<TData>(Action<DropEvent, T, TData?> over, Action<DropEvent, T, TData> drop)
        where TData : class
        => DragParts.Get(list).AddTarget(new OnRow<TData>(this, over, drop), list);

    public void AddTarget<TData>(Action<DropEvent, int, TData> drop)
        where TData : class
    {
        var target = new BetweenRows<TData>(this, drop);
        _between.Add(target);
        DragParts.Get(list).AddTarget(target, list);
    }

    /// <inheritdoc/>
    public override void Press(int index) => _pressed = list.GetKeyAt(index) is (true, { } key) ? (index, key) : null;

    /// <inheritdoc/>
    public override bool Move(int step)
    {
        if (!CanMove)
        {
            return false;
        }

        var current = list.CurrentIndex;
        if (list.GetKeyAt(current) is not (true, { } key) || list.GetDraggedRows(current) is not { } rows)
        {
            return true;
        }

        // Rows that are apart come together at the first place.
        var isTogether = rows[^1] - rows[0] == rows.Count - 1;
        var place = step < 0 ? rows[0] - (isTogether ? 1 : 0) : rows[^1] + (isTogether ? 2 : 1);
        if (place >= 0 && place <= list.RowCount)
        {
            Move(rows, place);
            list.GoTo(list.IndexOf(key));
        }

        return true;
    }

    private void BeSource()
    {
        if (!_isSource)
        {
            DragParts.Get(list).SetSource(Create, CreateByKeys, list);

            // Before a button in the row takes the press for itself.
            list.PreviewPointerPressed += (_, ref e) => Press(e.Button == PointerButton.Left ? list.FindPressed(e.Source) : -1);
            _isSource = true;
        }
    }

    private DragData? Create()
    {
        if (_pressed is not var (index, key) || !CanDrag)
        {
            return null;
        }

        index = list.FindRow(index, key);
        return index >= 0 && list.GetDraggedRows(index) is { } rows ? Create(rows, index) : null;
    }

    /// <summary>Creates what Cut and Copy put into the clipboard: the selected rows, and without one the current row.</summary>
    private DragData? CreateByKeys()
    {
        if (!CanDrag || list.GetRowsForKeys() is not { } rows)
        {
            return null;
        }

        var data = Create(rows, rows[0]);
        if (data is not null && data.Find<string>() is null)
        {
            var text = new System.Text.StringBuilder();
            for (var i = 0; i < rows.Count; i++)
            {
                text.Append(i > 0 ? "\n" : "").Append(list.GetText(rows[i]));
            }

            data.RowsText = text.ToString();
        }

        return data;
    }

    private DragData? Create(List<int> rows, int index)
    {
        var items = new T[rows.Count];
        for (var i = 0; i < items.Length; i++)
        {
            items[i] = list.GetItem(rows[i]);
        }

        // Without a function of the app the rows can only go to another place in their list.
        var data = _create is null ? new DragData(this) { Allowed = DropEffect.Move } : _create(items);
        if (data is not null)
        {
            data.Rows = new DraggedRows(this, [.. items.Select(list.GetKey)]);
            data.DefaultText = (items.Length == 1 ? list.GetText(index) : null)
                ?? UIStrings.Of(list).GetItemCount(items.Length.ToString("N0", CultureInfo.CurrentCulture));
        }

        return data;
    }

    /// <summary>Moves items of the app to another place.</summary>
    /// <param name="rows">Where they are, in their order.</param>
    /// <param name="place">The index of the item before which they go, before any of them has moved.</param>
    private void Move(List<int> rows, int place)
    {
        var items = list.MovableItems!;
        var after = rows.BinarySearch(place);
        after = after < 0 ? ~after : after;
        for (var (i, to) = (after - 1, place); i >= 0; i--)
        {
            items.Move(rows[i], --to);
        }

        for (var (i, to) = (after, place); i < rows.Count; i++)
        {
            items.Move(rows[i], to++);
        }
    }

    /// <summary>Finds the row at the place of a drop.</summary>
    /// <param name="e">The drop.</param>
    /// <param name="depth">How far down in the row it is, from 0 to 1, and in a line of tiles how far from the start of the tile.</param>
    /// <param name="isOn">Whether it is on the row. Between two tiles it is not.</param>
    /// <returns>Its index, or the number of rows behind the last one, or -1 when the pointer is not over the place for rows.</returns>
    private int Find(DropEvent e, out double depth, out bool isOn)
    {
        (depth, isOn) = (0, true);
        list.UpdateNow();
        if (e.IsByKeys)
        {
            // A paste goes after the current row, or at the end.
            var current = list.CurrentIndex;
            var isHere = current >= 0 && list.GetKeyAt(current).IsHere;
            depth = isHere ? 1 : 0;
            return isHere ? current : list.RowCount;
        }

        var viewer = list.ScrollPart;
        var (seen, y) = (e.GetPosition(viewer), e.GetPosition(list.Rows).Y);
        var viewport = viewer.Bind.Viewport.Peek();
        if (seen.X < viewport.Left || seen.X > viewport.Right || seen.Y < viewport.Top + list.Rows.CoveredTop || seen.Y > viewport.Bottom)
        {
            return -1;
        }

        if (list.RowCount == 0)
        {
            return 0;
        }

        var index = Math.Max(0, list.Rows.FindIndex(y));
        var (top, height) = list.Rows.GetPlace(index);
        if (index == list.RowCount - 1 && y >= top + height)
        {
            return list.RowCount;
        }

        if (list.Rows.HasSides && !list.IsHeader(index))
        {
            // The place of a tile goes from its start to its end in a line.
            var x = e.GetPosition(list.Rows).X;
            index = list.Rows.FindInLine(index, x);
            var bounds = list.Rows.GetBounds(index);
            isOn = y < top + height && x >= bounds.Left && x < bounds.Right;
            depth = bounds.Width > 0 ? Math.Clamp((list.IsRightToLeft ? bounds.Right - x : x - bounds.Left) / bounds.Width, 0, 1) : 0;
            return index;
        }

        depth = height > 0 ? Math.Clamp((y - top) / height, 0, 1) : 0;
        return index;
    }

    /// <summary>Finds the place between two rows, and shows a line there.</summary>
    private int FindBetween(DropEvent e)
    {
        var index = Find(e, out var depth, isOn: out _);
        if (index < 0)
        {
            return -1;
        }

        if (list.Rows.HasSides && list.RowCount > 0)
        {
            var isAfter = depth > .5 || index == list.RowCount;
            var bounds = list.Rows.GetBounds(Math.Min(index, list.RowCount - 1));
            var x = isAfter != list.IsRightToLeft ? bounds.Right + (list.Rows.Spacing / 2) : bounds.Left - (list.Rows.Spacing / 2);
            e.Mark = ToMark(e, new RectF64(x, bounds.Top, x, bounds.Bottom));
            return index < list.RowCount && isAfter ? index + 1 : index;
        }

        index += depth > .5 ? 1 : 0;
        var top = list.RowCount == 0 ? list.Rows.GetPlace(0).Top
            : index < list.RowCount ? list.Rows.GetPlace(index).Top
            : list.Rows.GetPlace(index - 1) is var last ? last.Top + last.Height : 0;
        e.Mark = ToMark(e, new RectF64(double.NegativeInfinity, top, double.PositiveInfinity, top));
        return index;
    }

    /// <summary>Gets a part of the rows as the user sees it, in the list.</summary>
    private RectF64 ToMark(DropEvent e, RectF64 place)
    {
        var viewer = list.ScrollPart;
        var viewport = viewer.Bind.Viewport.Peek();
        var (inList, inViewer, inRows) = (e.Position, e.GetPosition(viewer), e.GetPosition(list.Rows));
        var (left, above) = (inList.X - inViewer.X, inList.Y - inViewer.Y);
        var (across, down) = (inList.X - inRows.X, inList.Y - inRows.Y);
        return new RectF64(GetX(place.Left), GetY(place.Top), GetX(place.Right), GetY(place.Bottom));

        double GetX(double x) => Math.Clamp(x + across, viewport.Left + left, viewport.Right + left);

        double GetY(double y) => Math.Clamp(y + down, viewport.Top + above, viewport.Bottom + above);
    }

    /// <summary>Gets whether a drop between two rows is possible, so that the edges of a row are for that.</summary>
    private bool HasBetween(DropEvent e, DragData? data)
    {
        if (IsOwn(data) && CanMove && WouldMove(e))
        {
            return true;
        }

        for (var i = 0; i < _between.Count; i++)
        {
            if (_between[i].TryFind(data, out _))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets whether own rows go to another place: not with a key for a copy or a link, and not when they were copied. A source that lets others move nothing means its own list.</summary>
    private static bool WouldMove(DropEvent e) => e.Effect == DropEffect.Move || (!e.IsByKeys && (e.Allowed & DropEffect.Move) == 0);

    private bool IsOwn(DragData? data) => data?.Rows is DraggedRows rows && ReferenceEquals(rows.Source, this);

    private sealed record DraggedRows(RowDrag<T, TKey> Source, TKey[] Keys);

    private abstract class BetweenRows : DropTarget
    {
        public override int Order => 1;
    }

    /// <summary>The user drops something of the app, or from outside, between two rows.</summary>
    private sealed class BetweenRows<TData>(RowDrag<T, TKey> owner, Action<DropEvent, int, TData> drop) : BetweenRows
        where TData : class
    {
        public override bool TryFind(DragData? data, out object? content)
        {
            content = null;
            return owner.List.MovableItems is not null && DropTarget<TData>.CanFind(data, out content);
        }

        public override void Over(DropEvent e, DragData? data, object? content)
        {
            if (owner.FindBetween(e) < 0)
            {
                e.Effect = DropEffect.None;
            }
        }

        public override void Drop(DropEvent e, DragData data, object content)
        {
            if (owner.FindBetween(e) is >= 0 and var index)
            {
                drop(e, index, (TData)content);
            }
            else
            {
                e.Effect = DropEffect.None;
            }
        }
    }

    /// <summary>The user drops something on a row.</summary>
    private sealed class OnRow<TData>(RowDrag<T, TKey> owner, Action<DropEvent, T, TData?> over, Action<DropEvent, T, TData> drop) : DropTarget
        where TData : class
    {
        public override int Order => 0;

        public override bool TryFind(DragData? data, out object? content) => DropTarget<TData>.CanFind(data, out content);

        public override void Over(DropEvent e, DragData? data, object? content)
        {
            if (Find(e, data) is >= 0 and var index)
            {
                e.Mark = owner.ToMark(e, owner.List.Rows.GetSeenBounds(index));
                over(e, owner.List.GetItem(index), (TData?)content);
            }
            else
            {
                e.Effect = DropEffect.None;
            }
        }

        public override void Drop(DropEvent e, DragData data, object content)
        {
            if (Find(e, data) is >= 0 and var index)
            {
                drop(e, owner.List.GetItem(index), (TData)content);
            }
            else
            {
                e.Effect = DropEffect.None;
            }
        }

        private int Find(DropEvent e, DragData? data)
        {
            var index = owner.Find(e, out var depth, out var isOn);
            return isOn && owner.List.GetKeyAt(index).IsHere && !(depth is < .25 or > .75 && owner.HasBetween(e, data)) ? index : -1;
        }
    }

    /// <summary>The user drops the rows of the list at another place in it.</summary>
    private sealed class OwnRows(RowDrag<T, TKey> owner) : BetweenRows
    {
        public override bool TryFind(DragData? data, out object? content)
        {
            content = owner.IsOwn(data) && owner.CanMove ? data!.Rows : null;
            return content is not null;
        }

        public override void Over(DropEvent e, DragData? data, object? content)
        {
            if (!WouldMove(e) || owner.FindBetween(e) < 0)
            {
                e.Effect = DropEffect.None;
            }
            else
            {
                e.SetMove();
            }
        }

        public override void Drop(DropEvent e, DragData data, object content)
        {
            var place = owner.FindBetween(e);

            // Nobody else has taken it, so the source of the drag has nothing to do.
            e.Effect = DropEffect.None;
            if (place >= 0 && owner.List.FindRows(((DraggedRows)content).Keys) is { Count: > 0 } rows)
            {
                owner.Move(rows, place);
            }
        }
    }

    private ItemsView<T, TKey> List => list;
}
