// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.DragDrop;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

internal sealed partial class RowDrag<T, TKey>
{
    /// <summary>Lets the user move the items of a tree.</summary>
    /// <param name="tree">The tree of the list.</param>
    /// <param name="canMove">Says whether an item can go to a place.</param>
    public void SetMove(TreeSource<T, TKey> tree, Func<T, TreePlace<T>, bool> canMove)
    {
        var places = GetPlaces(tree);
        if (places.CanMoveTo is null)
        {
            BeSource();
            DragParts.Get(list).AddTarget(new OwnTreeRows(this, places), list);
        }

        places.CanMoveTo = canMove;
    }

    /// <summary>Takes something at a place in a tree.</summary>
    public void AddTarget<TData>(TreeSource<T, TKey> tree, Action<DropEvent, TreePlace<T>, TData?> over, Action<DropEvent, TreePlace<T>, TData> drop)
        where TData : class
    {
        var places = GetPlaces(tree);
        var target = new InTree<TData>(this, places, over, drop);
        places.Targets.Add(target);
        DragParts.Get(list).AddTarget(target, list);
    }

    private TreePlaces GetPlaces(TreeSource<T, TKey> tree)
    {
        if (_tree is not TreePlaces places)
        {
            _tree = places = new TreePlaces(this, tree);
        }

        return places;
    }

    /// <summary>What a tree has to do with drag and drop that the other lists do not have. NativeAOT leaves it out of an app without such a tree.</summary>
    private abstract class TreeMoves
    {
        /// <summary>Gets whether the user can move items.</summary>
        public abstract bool CanMove { get; }

        /// <inheritdoc cref="RowDrag.Move"/>
        public abstract void Move(int step);

        /// <summary>Gets whether somebody drags an item around the one of a row.</summary>
        public abstract bool IsInLifted(int index, List<int> lifted);

        /// <inheritdoc cref="RowDrag{T, TKey}.HasBetween"/>
        public abstract bool HasBetween(DropEvent e, DragData? data, int index, bool isBelow);

        /// <summary>Counts the rows that are not in the item of another one of them.</summary>
        public int CountApart(List<int> rows)
        {
            var count = 0;
            for (var i = 0; i < rows.Count; i++)
            {
                count += IsInLifted(rows[i], rows) ? 0 : 1;
            }

            return count;
        }
    }

    /// <param name="Parent">The row of the item in which it is, or -1.</param>
    /// <param name="Index">Before which item it is there.</param>
    /// <param name="Level">The level of what comes there.</param>
    /// <param name="Row">The row above which the line is, or the one of the <paramref name="Parent"/>.</param>
    private readonly record struct Spot(int Parent, int Index, int Level, int Row)
    {
        /// <summary>Gets whether somebody points at the item, and not between two.</summary>
        public bool IsOnParent => Parent >= 0 && Row == Parent;
    }

    private sealed class TreePlaces(RowDrag<T, TKey> owner, TreeSource<T, TKey> tree) : TreeMoves
    {
        private ItemsView<T, TKey> List => owner.List;

        /// <summary>Gets or sets what says whether an item can go to a place, or <see langword="null"/> when the user cannot move items.</summary>
        public Func<T, TreePlace<T>, bool>? CanMoveTo { get; set; }

        public List<DropTarget> Targets { get; } = [];

        public int Current => List.CurrentIndex;

        /// <inheritdoc/>
        /// <remarks>While the tree shows only some items, or in another order, a place between two of them says nothing.</remarks>
        public override bool CanMove
        {
            get
            {
                List.UpdateNow();
                return CanMoveTo is not null && !tree.HasQuery;
            }
        }

        /// <inheritdoc/>
        public override bool IsInLifted(int index, List<int> lifted) => IsIn(tree.GetParent(index), lifted);

        /// <summary>Gets whether a row is one of some, or is in the item of one of them.</summary>
        public bool IsIn(int row, List<int> rows)
        {
            for (; row >= 0; row = tree.GetParent(row))
            {
                if (rows.BinarySearch(row) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        /// <inheritdoc/>
        public override bool HasBetween(DropEvent e, DragData? data, int index, bool isBelow)
        {
            if (!HasPlacesIn(tree.GetParent(index), out _) && !(isBelow && HasPlacesIn(index, out _)))
            {
                return false;
            }

            if (owner.IsOwn(data) && CanMove && WouldMove(e))
            {
                return true;
            }

            for (var i = 0; i < Targets.Count; i++)
            {
                if (Targets[i].TryFind(data, out _))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Gets the place as the app sees it.</summary>
        public TreePlace<T> ToPlace(in Spot spot) => spot.Parent >= 0 ? new(true, List.GetItem(spot.Parent), spot.Index) : new(false, default, spot.Index);

        /// <summary>Finds the place of a drop, and shows it.</summary>
        /// <param name="e">The drop.</param>
        /// <returns>The place, or <see langword="null"/>.</returns>
        public Spot? Find(DropEvent e)
        {
            var index = owner.Find(e, out var depth, out _);
            if (index < 0)
            {
                return null;
            }

            var found = index >= List.RowCount ? GetEnd() : e.IsPaste ? FindPaste(index) : FindAt(index, depth, e.GetPosition(List.Rows).X);
            if (found is { } spot)
            {
                e.Mark = owner.ToMark(e, GetMark(spot));
            }

            return found;
        }

        /// <summary>Gets the place behind all items that are in no other one.</summary>
        private Spot? GetEnd() => HasPlacesIn(-1, out var count) ? new Spot(-1, count, 0, List.RowCount) : null;

        /// <summary>A paste goes into the current item, when others can be in it, and otherwise after it.</summary>
        private Spot? FindPaste(int index)
            => GetItemsIn(index) is { IsNone: false } items ? GetInside(index, items) : GetAfter(index, tree.GetEnd(index));

        private Spot? FindAt(int index, double depth, double x)
        {
            var items = GetItemsIn(index);
            var hasPlaces = HasPlacesIn(tree.GetParent(index), out _);

            // An item that takes others has its middle for that, and all of it when nothing can go beside it.
            var edge = items.IsNone ? .5 : hasPlaces ? .25 : 0;
            if (!items.IsNone && depth >= edge && depth <= 1 - edge)
            {
                return GetInside(index, items);
            }

            if (depth <= .5)
            {
                return hasPlaces && List.GetKeyAt(index).IsHere ? new Spot(tree.GetParent(index), tree.GetPlaceInLevel(index).Index, tree.GetLevel(index), index) : null;
            }

            var (next, level) = (index + 1, tree.GetLevel(index));
            var nextLevel = next < List.RowCount ? tree.GetLevel(next) : 0;
            if (nextLevel > level)
            {
                // The line is above the first one in the item.
                return HasPlacesIn(index, out _) ? new Spot(index, 0, nextLevel, next) : null;
            }

            // Below the last item in another one, the place can be in each of those that end here. The pointer says in which one.
            var wanted = Math.Clamp(FindLevel(index, x), nextLevel, level);
            while (tree.GetLevel(index) > wanted)
            {
                index = tree.GetParent(index);
            }

            return GetAfter(index, next);
        }

        private static Spot GetInside(int index, TreeItems<T> items, int level) => new(index, items.List?.Count ?? items.Paged?.Count ?? 0, level, index);

        private Spot GetInside(int index, TreeItems<T> items) => GetInside(index, items, tree.GetLevel(index) + 1);

        private Spot? GetAfter(int index, int next)
            => HasPlacesIn(tree.GetParent(index), out _) && List.GetKeyAt(index).IsHere ? new Spot(tree.GetParent(index), tree.GetPlaceInLevel(index).Index + 1, tree.GetLevel(index), next) : null;

        /// <summary>Gets what is in an item that is here. Another row stands for nothing that can take something.</summary>
        private TreeItems<T> GetItemsIn(int index) => List.GetKeyAt(index).IsHere ? tree.GetItems(index) : default;

        /// <summary>Gets whether a place between the items in another one says something: all of them are here, in the order of their list.</summary>
        private bool HasPlacesIn(int parent, out int count)
        {
            var items = tree.GetItemsIn(parent).List;
            count = items?.Count ?? 0;
            return items is not null && !tree.HasQuery;
        }

        /// <summary>Gets the level whose arrows are below the pointer.</summary>
        private int FindLevel(int index, double x)
        {
            var (first, step, bounds) = GetLevels(index);
            return (int)Math.Floor(((List.IsRightToLeft ? bounds.Right - x : x - bounds.Left) - first) / step);
        }

        private (double First, double Step, RectF64 Bounds) GetLevels(int index)
        {
            var (bounds, sizes) = (((ITreeControl<T, TKey>)List).GetTreePlace(List.Rows.GetBounds(index)), List.Scope!.Sizes);
            var first = TreeShape.GetStart(0, tree.DeepestLevel, bounds.Width, sizes);
            return (first, TreeShape.GetStart(1, tree.DeepestLevel, bounds.Width, sizes) - first, bounds);
        }

        /// <summary>Gets the row, or a line between two that begins at the level of the place.</summary>
        private RectF64 GetMark(in Spot spot)
        {
            if (spot.IsOnParent)
            {
                return List.Rows.GetSeenBounds(spot.Row);
            }

            if (List.RowCount == 0)
            {
                return new RectF64(double.NegativeInfinity, List.Rows.GetPlace(0).Top, double.PositiveInfinity, List.Rows.GetPlace(0).Top);
            }

            var last = Math.Min(spot.Row, List.RowCount - 1);
            var (top, height) = List.Rows.GetPlace(last);
            top += spot.Row > last ? height : 0;
            var (first, step, bounds) = GetLevels(last);
            var start = first + (spot.Level * step);
            return List.IsRightToLeft ? new RectF64(double.NegativeInfinity, top, bounds.Right - start, top) : new RectF64(bounds.Left + start, top, double.PositiveInfinity, top);
        }

        /// <summary>Gets whether items can go to a place. It is asked for each move of the pointer.</summary>
        /// <param name="rows">Their rows, in their order.</param>
        /// <param name="spot">The place.</param>
        public bool CanGo(List<int> rows, in Spot spot)
        {
            if (rows.Count == 0 || tree.HasQuery || tree.GetItemsIn(spot.Parent).OwnList is null || IsIn(spot.Parent, rows))
            {
                return false;
            }

            var place = ToPlace(spot);
            for (var i = 0; i < rows.Count; i++)
            {
                if (!IsInLifted(rows[i], rows) && !(tree.GetItemsIn(tree.GetParent(rows[i])).OwnList is not null && CanMoveTo!(List.GetItem(rows[i]), place)))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Moves items of the app to a place. What is in them goes along.</summary>
        public void Move(List<int> rows, in Spot spot)
        {
            var target = tree.GetItemsIn(spot.Parent).OwnList!;
            var (place, landed, current) = (spot.Index, new List<TKey>(), List.GetKeyAt(List.CurrentIndex));
            var moved = new List<(BindableList<T> List, int Index, T Item)>();
            var isOneList = true;
            foreach (var row in rows)
            {
                if (!IsInLifted(row, rows))
                {
                    var source = tree.GetItemsIn(tree.GetParent(row)).OwnList!;
                    isOneList &= ReferenceEquals(source, target);
                    moved.Add((source, tree.GetPlaceInLevel(row).Index, List.GetItem(row)));
                    landed.Add(List.GetKey(row));
                }
            }

            if (spot.Parent >= 0)
            {
                // Somebody who puts something into a closed item wants to see where it is.
                ((ITreeControl<T, TKey>)List).Expanded.Add(List.GetKey(spot.Parent));
            }

            List.Rows.KeepPlacesForDrop();
            if (isOneList)
            {
                _ = RowDrag<T, TKey>.Move(target, [.. moved.Select(static item => item.Index)], place);
            }
            else
            {
                for (var i = moved.Count - 1; i >= 0; i--)
                {
                    var (source, index, _) = moved[i];
                    source.RemoveAt(index);
                    place -= ReferenceEquals(source, target) && index < place ? 1 : 0;
                }

                foreach (var (_, _, item) in moved)
                {
                    target.Insert(place++, item);
                }
            }

            if (current is (true, { } key) && List.IndexOf(key) is >= 0 and var again)
            {
                List.GoTo(again);
            }

            if (List.FindRows([.. landed]) is { Count: > 0 } now)
            {
                owner.Land(now[0], tree.GetEnd(now[^1]) - now[0], tree.GetPlaceInLevel(now[0]).Index);
            }
        }

        /// <inheritdoc/>
        /// <remarks>It moves items beside each other among those around them. To go into another item there are Cut and Paste.</remarks>
        public override void Move(int step)
        {
            var current = List.CurrentIndex;
            if (!List.GetKeyAt(current).IsHere || List.GetDraggedRows(current) is not { } dragged)
            {
                return;
            }

            var rows = dragged.FindAll(row => !IsInLifted(row, dragged));
            var parent = tree.GetParent(rows[0]);
            if (rows.Exists(row => tree.GetParent(row) != parent))
            {
                return;
            }

            var (first, last) = (tree.GetPlaceInLevel(rows[0]), tree.GetPlaceInLevel(rows[^1]).Index);
            var place = GetNextPlace(first.Index, last, rows.Count, step);
            if (place >= 0 && place <= first.Count && new Spot(parent, place, tree.GetLevel(rows[0]), rows[0]) is var spot && CanGo(rows, spot))
            {
                Move(rows, spot);
            }
        }
    }

    /// <summary>The user drops items of the tree at another place in it.</summary>
    private sealed class OwnTreeRows(RowDrag<T, TKey> owner, TreePlaces places) : DropTarget
    {
        public override int Order => 1;

        public override RectF64? FindLanding(DragData data) => data.Rows!.FindPlace();

        public override bool TryFind(DragData? data, out object? content)
        {
            content = owner.IsOwn(data) && places.CanMove ? data!.Rows : null;
            return content is not null;
        }

        public override void Over(DropEvent e, DragData? data, object? content)
        {
            if (!WouldMove(e) || Find(e, (Dragged)content!, owner.FindAgain((Dragged)content!)) is null)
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
            var rows = owner.List.FindRows(((Dragged)content).Keys);
            var spot = places.CanMove ? Find(e, (Dragged)content, rows) : null;

            // Nobody else has taken it, so the source of the drag has nothing to do.
            e.Effect = DropEffect.None;
            if (spot is { } place)
            {
                places.Move(rows, place);
            }
        }

        private Spot? Find(DropEvent e, Dragged dragged, List<int> rows)
        {
            // One that is in a closed item now, or has gone, is not found. Somebody who moves several items means all of them.
            if (places.CountApart(rows) != dragged.Apart)
            {
                return null;
            }

            // What was cut is mostly the current item still. Nothing goes into itself or beside itself, and it stays cut.
            return places.Find(e) is { } spot && places.CanGo(rows, spot) && !(e.IsPaste && places.IsIn(places.Current, rows)) ? spot : null;
        }
    }

    /// <summary>The user drops something of the app, or from outside, at a place in the tree.</summary>
    private sealed class InTree<TData>(RowDrag<T, TKey> owner, TreePlaces places, Action<DropEvent, TreePlace<T>, TData?> over, Action<DropEvent, TreePlace<T>, TData> drop) : DropTarget
        where TData : class
    {
        // The rows that have come with the last drop.
        private (int First, int Count)? _new;

        public override int Order => 1;

        public override RectF64? FindLanding(DragData data) => _new is var (first, _) ? owner.List.FindInWindow(first) : null;

        public override bool TryFind(DragData? data, out object? content) => DropTarget<TData>.CanFind(data, out content);

        public override void Over(DropEvent e, DragData? data, object? content)
        {
            if (Find(e, data) is { } spot)
            {
                over(e, places.ToPlace(spot), (TData?)content);
            }
            else
            {
                e.Effect = DropEffect.None;
            }
        }

        public override void Drop(DropEvent e, DragData data, object content)
        {
            if (Find(e, data) is not { } spot)
            {
                e.Effect = DropEffect.None;
                return;
            }

            var findNew = owner.List.WatchNew();
            drop(e, places.ToPlace(spot), (TData)content);
            _new = findNew();
            if (_new is var (first, count))
            {
                owner.Land(first, count, place: null);
            }
        }

        /// <summary>Finds the place. In an item of the tree that somebody drags there is none.</summary>
        private Spot? Find(DropEvent e, DragData? data)
            => places.Find(e) is { } spot && !(owner.IsOwn(data) && places.IsIn(spot.Parent, owner.FindAgain((Dragged)data!.Rows!))) ? spot : null;
    }
}
