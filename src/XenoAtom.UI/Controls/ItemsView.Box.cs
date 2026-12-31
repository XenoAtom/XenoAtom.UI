// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

public abstract partial class ItemsView
{
    // It is there from the first press on that can begin a rectangle.
    private SelectionBox? _box;

    private protected abstract SelectionBox CreateBox();

    /// <summary>Gets whether the place that was pressed in a row belongs to no item, although the rows can be dragged.</summary>
    private protected virtual bool IsFreePart(ItemRow row, in PointerEvent e) => false;

    /// <summary>Gets whether the pointer is between or behind the items. The header of a group is no item.</summary>
    private bool IsEmptyPlace(ItemRow? row, in PointerEvent e)
    {
        var (place, viewport) = (e.GetPosition(ScrollPart), ScrollPart.Bind.Viewport.Peek());
        return RowCount > 0 && place.X >= viewport.Left && place.X < viewport.Right && place.Y >= viewport.Top && place.Y < viewport.Bottom
            && (row is not null || ReferenceEquals(e.Source, this) || ReferenceEquals(e.Source, ScrollPart) || ReferenceEquals(e.Source, _rows));
    }

    /// <summary>
    /// Selects the items that a rectangle touches, which somebody draws from an empty place. Its first corner stays with the items there while the list is scrolled, and while other items come and go.
    /// </summary>
    private protected abstract class SelectionBox(ItemsView list)
    {
        // An app can move the list, or put a row with details into it, after each change of the selection, and that changes it again. Nobody sees more than some of that.
        private const int MostFollows = 20;

        private enum Step
        {
            /// <summary>No button is down that is for the rectangle.</summary>
            None,

            /// <summary>The button is down, and the pointer has not moved.</summary>
            Pressed,

            Drawn,

            /// <summary>The user has gone back, and the button is still down.</summary>
            Canceled,
        }

        private Step _step;

        // Where the pointer is in the window.
        private PointF64 _pointer;

        // Where it was pressed in the content: an item, how far below the top of its line, and how far from the left.
        private (int Index, double Below, double X) _start;
        private TouchedLines _touched;

        // Since the user has moved something: how large the view was then, and how often the selection has followed the list.
        private SizeF64 _view;
        private int _follows;
        private int _userScrolls;

        // What is touched has to be found again: other items are there.
        private bool _isOld;
        private (ItemLayout Layout, int Version) _shape;

        // Where the content was, and whether a message is on its way because it is somewhere else now.
        private double _seen;
        private bool _isWaiting;
        private Action? _update;

        private SelectionFrame? _frame;
        private UITimer? _pull;

        // A rectangle that begins near an edge does not scroll before the pointer was away from it.
        private bool _canPull;

        /// <summary>Gets whether the button is down for the rectangle, also when the user has gone back with Escape.</summary>
        public bool IsPressed => _step != Step.None;

        /// <summary>Gets whether somebody draws, or has gone back while the button is still down. Then what the pointer does is for nobody else.</summary>
        public bool HasPointer => _step >= Step.Drawn;

        /// <summary>Gets whether the user sees the rectangle.</summary>
        public bool IsDrawn => _step == Step.Drawn;

        /// <summary>Remembers what is selected, before a press changes it.</summary>
        /// <param name="keeps">Whether it stays selected beside what the rectangle touches.</param>
        private protected abstract void Begin(bool keeps);

        /// <summary>Selects what is touched now, and no longer what only was touched before.</summary>
        /// <param name="old">What was touched.</param>
        /// <param name="now">What is touched.</param>
        /// <param name="isOther">Whether other items can be at these places than before.</param>
        /// <returns>Whether the selection is another one now.</returns>
        private protected abstract bool Select(in TouchedLines old, in TouchedLines now, bool isOther);

        /// <summary>Selects what was selected before the press.</summary>
        private protected abstract void Restore();

        /// <summary>Selects the touched items that are not here as soon as they are.</summary>
        private protected abstract void Complete(in TouchedLines touched);

        /// <summary>Lets go of what was selected before.</summary>
        private protected abstract void Clear();

        /// <summary>The button has gone down at a place from which a rectangle can begin.</summary>
        public void Press(in PointerEvent e)
        {
            End();
            var (place, rows) = (e.GetPosition(list._rows), list._rows);
            var index = rows.FindIndex(place.Y);
            _start = (index, place.Y - rows.GetPlace(Math.Max(0, index)).Top, place.X);
            (_pointer, _touched, _step, _canPull, _isOld) = (e.PositionInWindow, TouchedLines.None, Step.Pressed, false, true);
            GetPull();
            Begin(keeps: (e.Modifiers & (KeyModifiers.Shift | list.PrimaryKey)) != 0);
        }

        /// <summary>The pointer has moved so far that the user wants it.</summary>
        public void MoveTo(PointF64 pointer)
        {
            if (_step == Step.Canceled)
            {
                return;
            }

            _pointer = pointer;
            if (_step == Step.Pressed)
            {
                _step = Step.Drawn;
                list._rows.Frame = _frame = new SelectionFrame();
            }

            Update();
            if (_step == Step.Drawn && GetPull() != 0)
            {
                if (_pull is not { IsRunning: true })
                {
                    (_pull ??= new UITimer(EdgeScroll.Interval, Pull) { IsRepeating = true }).Start();
                }
            }
            else
            {
                _pull?.Stop();
            }
        }

        /// <summary>The button has gone up. What is touched stays selected, and the keys go on from there.</summary>
        public void Finish()
        {
            if (IsDrawn && (_isOld || _shape != list._rows.Shape))
            {
                // Other items are at the rectangle than those that are selected, and what the user sees counts. The app hears of it, and can take the list away.
                Update();
            }

            var (isDrawn, touched) = (IsDrawn, _touched);
            if (isDrawn && !touched.IsEmpty)
            {
                var (start, pointer) = (GetStart(), GetPointer());
                var isDown = pointer.Y >= start.Y;
                if (list.FindTouched(touched, isFirst: isDown, start.X) is >= 0 and var from && list.FindTouched(touched, isFirst: !isDown, pointer.X) is >= 0 and var to)
                {
                    list._ways++;
                    list.RangeStart = from;
                    list.SetCurrent(to, motion: null);
                    Complete(touched);
                }
            }

            End();
        }

        /// <summary>Escape: all is as before the press.</summary>
        public void Cancel()
        {
            Restore();
            End();
            _step = Step.Canceled;
        }

        /// <summary>Lets go of all, and leaves the selection as it is.</summary>
        public void End()
        {
            if (_step == Step.None)
            {
                return;
            }

            _step = Step.None;
            _pull?.Stop();
            if (_frame is not null)
            {
                list._rows.Frame = _frame = null;
            }

            Clear();
        }

        /// <summary>An item has come, gone or moved.</summary>
        public void Follow(in ListChange change)
        {
            _isOld = true;
            if (_start.Index >= 0)
            {
                var next = ItemRows.MoveIndex(_start.Index, change);
                _start.Index = next >= 0 ? next : Math.Min(change.Index, list.Bind.RowCount.Peek() - 1);
            }
        }

        /// <summary>All items can be other ones.</summary>
        public void Reset(int count)
        {
            _isOld = true;
            _start.Index = Math.Min(_start.Index, count - 1);
        }

        /// <summary>The rows for a frame are known. When other ones are under the pointer, the selection changes after it, because the app hears of that.</summary>
        public void OnRowsFound()
        {
            if (_step == Step.Drawn && !_isWaiting && (_isOld || _seen != GetSeen() || _shape != list._rows.Shape) && list.SystemWindow?.Application is { } application)
            {
                _isWaiting = true;
                application.Dispatcher.Post(_update ??= () =>
                {
                    _isWaiting = false;
                    if (_step == Step.Drawn && list.SystemWindow is not null)
                    {
                        Update(isMoved: false);
                    }
                });
            }
        }

        /// <summary>Items that were not here have come.</summary>
        public void OnLoaded()
        {
            if (_step == Step.Drawn)
            {
                _isOld = true;
                Update();
            }
        }

        /// <summary>Shows the rectangle, and selects what it touches.</summary>
        /// <param name="isMoved">Whether the user has moved the pointer, or the list has moved by itself.</param>
        private void Update(bool isMoved = true)
        {
            list.Sync();
            _seen = GetSeen();
            var (start, end) = (GetStart(), GetPointer());
            var area = new RectF64(Math.Min(start.X, end.X), Math.Min(start.Y, end.Y), Math.Max(start.X, end.X), Math.Max(start.Y, end.Y));

            // A tile stands in another line after a change of the width. A row stays the one with its number, whatever is learned about the heights.
            var shape = list._rows.Shape;
            var (old, isOther) = (_touched, _isOld || shape != _shape);
            var (now, viewport) = (list._rows.FindTouched(area), list.ScrollPart.Bind.Viewport.Peek().Size);

            // The app can show a bar for what is selected, which takes room from the list and moves the items. When the selection followed that, the bar could go, the items would
            // move again, and so on without end. So it waits until the user moves the pointer or scrolls, and the rectangle stays at what is selected.
            var userScrolls = list.ScrollPart.Scroller?.UserScrolls ?? 0;
            if (isMoved || userScrolls != _userScrolls)
            {
                (_view, _follows, _userScrolls) = (viewport, 0, userScrolls);
            }
            else if (_follows >= MostFollows || (!_isOld && viewport != _view && (now != old || shape != _shape)))
            {
                return;
            }

            // The part far outside of the view is seen by nobody, and with a hundred thousand rows it would be millions of pixels high.
            _frame!.Place = new RectF64(area.Left, Math.Max(area.Top, _seen - viewport.Height), area.Right, Math.Min(area.Bottom, _seen + (2 * viewport.Height)));

            (_touched, _isOld, _shape) = (now, false, shape);
            if (isOther || old != now)
            {
                // The last thing here: the app hears of it, and can take the list away.
                _follows += Select(old, now, isOther) ? 1 : 0;
            }
        }

        private double GetSeen() => list.ScrollPart.Scroller?.GetOffsetOnWay().Y ?? list.ScrollPart.Bind.Offset.Peek().Y;

        private PointF64 GetStart() => new(_start.X, list._rows.GetPlace(Math.Max(0, _start.Index)).Top + _start.Below);

        /// <summary>Gets where the pointer is in the content. Above and below the view it is at the edge, because nobody means what they do not see.</summary>
        private PointF64 GetPointer()
        {
            var (origin, viewport, width) = (list._rows.GetPositionInWindow(), list.ScrollPart.Bind.Viewport.Peek().Height, list._rows.Bind.Size.Peek().Width);
            var pointer = list.ScrollPart.ToLayout(_pointer);
            return new PointF64(Math.Clamp(pointer.X - origin.X, 0, width), Math.Clamp(pointer.Y - origin.Y, _seen, _seen + viewport));
        }

        private double GetPull()
        {
            var viewer = list.ScrollPart;
            var (place, viewport) = (viewer.ToLayout(_pointer).Y - viewer.GetPositionInWindow().Y, viewer.Bind.Viewport.Peek());
            var speed = EdgeScroll.GetSpeed(place, viewport.Top, viewport.Bottom);
            _canPull |= speed == 0 || place < viewport.Top || place > viewport.Bottom;
            return _canPull && EdgeScroll.CanScroll(speed, viewer.Bind.Offset.Peek().Y, viewer.PeekMaxOffset().Y) ? speed : 0;
        }

        private void Pull()
        {
            if (_step != Step.Drawn || GetPull() is not (not 0 and var speed))
            {
                _pull!.Stop();
                return;
            }

            list.ScrollPart.ScrollBy(0, speed * EdgeScroll.Interval.TotalSeconds, Motion.None);
            Update();
        }
    }

    /// <summary>Items that were not here can be here now.</summary>
    private protected void OnItemsLoaded() => _box?.OnLoaded();

    /// <summary>Finds an item in the first or the last line that is touched, or -1.</summary>
    /// <param name="touched">What is touched.</param>
    /// <param name="isFirst">Whether it is the first line.</param>
    /// <param name="x">Where it is in the line. The nearest one is found.</param>
    private int FindTouched(in TouchedLines touched, bool isFirst, double x)
    {
        for (var index = isFirst ? touched.First : touched.Last; touched.HasLineOf(index);)
        {
            var (line, end) = _rows.GetLine(index);
            var (first, last) = _rows.GetTouched(line, touched);
            var (nearest, distance) = (-1, double.PositiveInfinity);
            for (var i = first; i <= last; i++)
            {
                if (CanUse(i) && _rows.GetBounds(i) is var bounds && Math.Max(bounds.Left - x, x - bounds.Right) is var away && away < distance)
                {
                    (nearest, distance) = (i, away);
                }
            }

            if (nearest >= 0)
            {
                return nearest;
            }

            index = isFirst ? end + 1 : line - 1;
        }

        return -1;
    }
}
