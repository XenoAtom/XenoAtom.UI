// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

public abstract partial class ItemsView<T, TKey>
{
    /// <inheritdoc/>
    private protected sealed override SelectionBox CreateBox() => new Box(this);

    /// <summary>Selects by keys. What is touched is a set of its own, so an item is right also after others have come and gone.</summary>
    private sealed class Box(ItemsView<T, TKey> list) : SelectionBox(list)
    {
        private ItemSelection<TKey>? _before;
        private bool _keeps;

        // Whether nothing was drawn yet. The press on an item has selected something, which a rectangle that keeps the others does not mean.
        private bool _isFirst;
        private HashSet<TKey> _inside = [];
        private HashSet<TKey> _next = [];

        private protected override void Begin(bool keeps)
        {
            list.EndLater();
            var selection = list.Bind.Selection.Peek();
            (_before, _keeps, _isFirst) = (new ItemSelection<TKey>(selection.Comparer), keeps, true);
            _before.CopyFrom(selection);
            if (!ReferenceEquals(_inside.Comparer, selection.Comparer))
            {
                (_inside, _next) = (new HashSet<TKey>(selection.Comparer), new HashSet<TKey>(selection.Comparer));
            }
        }

        private protected override bool Select(in TouchedLines old, in TouchedLines now, bool isOther)
        {
            var (selection, version) = (list.Bind.Selection.Peek(), list.Bind.Selection.Peek().Version);
            list.Select((Box: this, Old: old, Now: now, IsOther: isOther), static (selection, change) =>
            {
                var box = change.Box;
                var hasChanged = box._isFirst && box._keeps && selection.CopyFrom(box._before!);
                box._isFirst = false;
                try
                {
                    // An item that is not here any more has no key by which it could be taken out.
                    if (change.IsOther || !box.TryMove(selection, change.Old, change.Now, ref hasChanged))
                    {
                        box.SelectAgain(selection, change.Now, ref hasChanged);
                    }
                }
                finally
                {
                    selection.Change(hasChanged);
                }
            });
            return selection.Version != version;
        }

        private protected override void Restore() => list.Select(_before!, static (selection, before) => selection.Change(selection.CopyFrom(before)));

        private protected override void Complete(in TouchedLines touched)
        {
            if (!list._source.IsPaged)
            {
                return;
            }

            // The places are those of now. When the items come, a line can have other ones.
            var isIn = new bool[touched.Last - touched.First + 1];
            var hasMissing = false;
            for (var line = touched.First; line <= touched.Last; line = list.Rows.GetLine(line).Last + 1)
            {
                var (first, last) = list.Rows.GetTouched(line, touched);
                for (var i = first; i <= last; i++)
                {
                    isIn[i - touched.First] = true;
                    hasMissing |= !list._items.IsLoaded(i);
                }
            }

            if (hasMissing)
            {
                var selection = list.Bind.Selection.Peek();
                list.SelectLater(touched.First, touched.Last, keepsOthers: true, selection, selection.Version, isIn);
            }
        }

        private protected override void Clear()
        {
            _before = null;
            _inside.Clear();
            _next.Clear();
        }

        /// <summary>Changes only the items at which the rectangle has moved.</summary>
        private bool TryMove(ItemSelection<TKey> selection, in TouchedLines old, in TouchedLines now, ref bool hasChanged)
        {
            if (old.IsEmpty || now.IsEmpty || old.Left != now.Left || old.Right != now.Right || old.First > now.Last || now.First > old.Last)
            {
                return TryMove(selection, old, now, old.First, old.Last, ref hasChanged) && (now.IsEmpty || TryMove(selection, old, now, now.First, now.Last, ref hasChanged));
            }

            // All lines between are touched as before.
            return TryMove(selection, old, now, Math.Min(old.First, now.First), Math.Max(old.First, now.First) - 1, ref hasChanged)
                && TryMove(selection, old, now, Math.Min(old.Last, now.Last) + 1, Math.Max(old.Last, now.Last), ref hasChanged);
        }

        private bool TryMove(ItemSelection<TKey> selection, in TouchedLines old, in TouchedLines now, int from, int to, ref bool hasChanged)
        {
            var rows = list.Rows;
            for (int line = from, end; line <= to; line = end + 1)
            {
                (_, end) = rows.GetLine(line);
                var (was, isNow) = (rows.GetTouched(line, old), rows.GetTouched(line, now));
                for (var i = was.First; i <= was.Last; i++)
                {
                    if ((i < isNow.First || i > isNow.Last) && !list.IsHeader(i))
                    {
                        if (list.GetKeyAt(i) is not (true, { } key))
                        {
                            return false;
                        }

                        Take(selection, key, isInside: false, ref hasChanged);
                    }
                }

                for (var i = isNow.First; i <= isNow.Last; i++)
                {
                    if ((i < was.First || i > was.Last) && list.GetKeyAt(i) is (true, { } key))
                    {
                        Take(selection, key, isInside: true, ref hasChanged);
                    }
                }
            }

            return true;
        }

        private void SelectAgain(ItemSelection<TKey> selection, in TouchedLines now, ref bool hasChanged)
        {
            _next.Clear();
            for (var line = now.First; line <= now.Last; line = list.Rows.GetLine(line).Last + 1)
            {
                var (first, last) = list.Rows.GetTouched(line, now);
                for (var i = first; i <= last; i++)
                {
                    if (list.GetKeyAt(i) is (true, { } key))
                    {
                        _next.Add(key);
                    }
                }
            }

            (_inside, _next) = (_next, _inside);
            foreach (var key in _next)
            {
                if (!_inside.Contains(key))
                {
                    hasChanged |= selection.Put(key, WasSelected(key));
                }
            }

            foreach (var key in _inside)
            {
                hasChanged |= selection.Put(key, isSelected: true);
            }
        }

        private void Take(ItemSelection<TKey> selection, TKey key, bool isInside, ref bool hasChanged)
        {
            _ = isInside ? _inside.Add(key) : _inside.Remove(key);
            hasChanged |= selection.Put(key, isInside || WasSelected(key));
        }

        private bool WasSelected(TKey key) => _keeps && _before!.Contains(key);
    }
}
