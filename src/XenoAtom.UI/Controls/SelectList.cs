// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The open list of a <see cref="Select"/>. A row has the keyboard, as in a menu.</summary>
internal sealed class SelectList : Visual, IItemList, ILiesOver
{
    private const double PlatePadding = 4;

    // More rows scroll. At the edge of the screen there can be fewer, and with less than the second number the list moves instead.
    private const int MostRows = 12;
    private const int FewestRows = 5;

    private readonly Select _select;
    private readonly SelectRows _rows;
    private readonly ScrollViewer _viewer;
    private Run? _update;

    // The row that lies over the control, how much of the rows is above the list then, and how far they are scrolled for it.
    private int _first;
    private double _above;
    private double? _offset;

    // Somebody has gone to another row, so the list does not scroll by itself any more.
    private bool _isUsed;

    // The pointer when it was heard last. And where the button went down that has opened the list, until it goes up, and whether the pointer was at another row since.
    private PointF64? _pointer;
    private PointF64? _pressedAt;
    private bool _hasSlid;

    // The row on which a press has begun. It goes into view, and the pointer is over another one then.
    private int _pressed = -1;

    public SelectList(Select select)
    {
        _select = select;
        _rows = new SelectRows { HorizontalAlignment = HorizontalAlignment.Stretch };
        UpdateRows();
        var chosen = select.GetChosenIndex();
        _first = chosen >= 0 ? chosen : Math.Max(ItemWay.Find(this, 0, 1), 0);
        select.KeepChoice(_first);
        _viewer = new ScrollViewer(_rows) { LeavesKeys = true };
        SetOnlyChild(new FloatPlate(_viewer) { Padding = new InsetsF64(PlatePadding), HorizontalAlignment = HorizontalAlignment.Stretch });
    }

    public TypeToFind Typed { get; } = new();

    CultureInfo IItemList.Language => UIStrings.Of(_select).Language;

    int IItemList.ItemCount => _rows.Children.Length;

    /// <inheritdoc/>
    /// <remarks>It has the keyboard only when no row can have it.</remarks>
    protected internal override bool IsFocusable => true;

    private int Current => (SystemWindow?.FocusedVisual as SelectItem)?.Index ?? -1;

    /// <inheritdoc/>
    public bool HasReason => _select is { IsEffectivelyEnabled: true, ChoiceCount: > 0 };

    bool IItemList.CanUse(int index) => _select.CanChoose(index);

    string IItemList.GetText(int index) => _select.GetChoiceText(index);

    /// <summary>Gets where the list opens: so far to the side that its texts are over the text of the control.</summary>
    public FloatPlace GetPlace()
    {
        if (_select.Scope?.Sizes is not { } sizes)
        {
            throw new InvalidOperationException($"{_select} is not in a window.");
        }

        var inset = PlatePadding + RowShape.GetTextStart(sizes) - SelectShape.Side;
        MinWidth = _select.Size.Width + inset + PlatePadding;
        return new FloatPlace(_select, PopupSide.Over, new InsetsF64(inset, 0));
    }

    public void TakeKeyboard()
    {
        Typed.Start(SystemWindow!);
        _pointer = SystemWindow!.PointerPosition;

        // The list has its place already, and does not scroll to the row. Who loses the keyboard can close the list.
        if (Update() && !(_first < _rows.Children.Length && SystemWindow.SetFocus(_rows.Children[_first])) && _select.IsOpen)
        {
            Focus();
        }
    }

    /// <summary>The control has opened the list with the button of a mouse, which is still down.</summary>
    public void BeginSlide(PointF64 position) => _pressedAt = position;

    /// <summary>The user goes to a row with the button down.</summary>
    public void Slide(PointF64 position)
    {
        if (_pressedAt is { } start && Update())
        {
            // Back at the first row, it is a choice too. When the button went down, the rows had no place yet.
            _hasSlid |= GoWithPointer(position) != FindRow(start);
        }
    }

    /// <summary>The button goes up. After a click the list stays open.</summary>
    public void EndSlide(PointF64 position, bool isDragging)
    {
        if (!Update())
        {
            return;
        }

        if (isDragging && _pressedAt is { } start)
        {
            // The window system does not tell each place on the way.
            _hasSlid |= FindRow(position) != FindRow(start);
        }

        _pressedAt = null;
        if (_hasSlid && !_select.Take(FindRow(position)))
        {
            _select.Close();
        }
    }

    public void OnText(in TextInputEvent e)
    {
        if (Update())
        {
            GoTo(Typed.OnText(e, this, Current));
        }
    }

    public (double Line, double SmallestHeight) GetLine(double height, double anchorHeight)
    {
        var (row, padding) = (_rows.RowHeight, Round(PlatePadding, SystemWindow!.Scale));
        var (all, seen) = (_rows.Children.Length * row, height - (2 * padding));
        var top = _first * row;
        _above = Math.Clamp(top - ((seen - row) / 2), 0, Math.Max(0, all - seen));
        return (padding + top - _above + ((row - anchorHeight) / 2), (FewestRows * row) + (2 * padding));
    }

    public void OnPlaced(double shift)
    {
        var offset = Math.Max(0, _above + shift);
        if (!_isUsed && _offset != offset)
        {
            _offset = offset;
            _viewer.ScrollTo(new PointF64(0, offset), Motion.None);
        }
    }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var constraints = context.Constraints;
        var hints = context.MeasureChildren(constraints, context.TextKind);
        var most = (MostRows * _rows.RowHeight) + (2 * context.Round(PlatePadding));
        if (hints.Natural.Height <= most)
        {
            return hints;
        }

        // Now there is a scroll bar.
        hints = context.MeasureChildren(new LayoutConstraints(constraints.MaxWidth, Math.Min(constraints.MaxHeight, most)), context.TextKind);
        return hints with { Natural = new SizeF64(hints.Natural.Width, Math.Min(hints.Natural.Height, most)) };
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        semantics.Role = Role.List;
        semantics.Name = _select.Name;
        semantics.ItemCount = _rows.Children.Length;
    }

    /// <inheritdoc/>
    protected override void OnAttached() => _update = SystemWindow!.Queue.Add(UpdateRows);

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        _update?.Dispose();
        _update = null;
    }

    /// <inheritdoc/>
    protected internal override TextInputRequest? GetTextInput() => Typed.GetRequest(this);

    /// <inheritdoc/>
    protected internal override void OnTextInput(in TextInputEvent e) => OnText(e);

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        // It gets the pointer for all rows, so that the user can go to another one before the button is up.
        e.IsHandled = true;
        if (e.Button == PointerButton.Left && Update())
        {
            _pressed = FindRow(e.PositionInWindow);
            GoTo(_pressed);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerMoved(ref PointerEvent e)
    {
        e.IsHandled = true;
        if (e.Kind != PointerKind.Touch && Update())
        {
            GoWithPointer(e.PositionInWindow);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        e.IsHandled = true;
        if (e.Button == PointerButton.Left && Update())
        {
            _select.Take(e.IsDragging ? FindRow(e.PositionInWindow) : _pressed);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        if (!Update())
        {
            e.IsHandled = true;
            return;
        }

        var current = Current;
        if (e.Modifiers == KeyModifiers.None && ItemWay.Find(this, current, e.Key, Math.Max(1, (int)(_viewer.Viewport.Height / Math.Max(1, _rows.RowHeight)) - 1)) is >= 0 and var next)
        {
            e.IsHandled = true;
            GoTo(next);
            return;
        }

        switch (e.Key)
        {
            case Key.Enter when !e.IsRepeat:
            case Key.Space when !e.IsRepeat && !Typed.IsTyping(e.Time):
                e.IsHandled = true;
                _select.Take(current);
                break;
            case Key.Escape:
            case Key.Up or Key.Down when e.Modifiers == KeyModifiers.Alt:
                e.IsHandled = true;
                _select.Close();
                break;
            case Key.Enter:
                e.IsHandled = true;
                break;
            default:
                GoTo(Typed.OnKey(ref e, SystemWindow!, this, current));
                break;
        }
    }

    /// <summary>Goes to the row below the pointer when the pointer has moved. The list has opened below a pointer that stays, and the user may use the keyboard.</summary>
    /// <returns>The row below the pointer, or -1.</returns>
    private int GoWithPointer(PointF64 position)
    {
        var row = FindRow(position);

        // Where it was is not known when another popup has just closed below it. Then the first event only tells the place to somebody who uses the keyboard.
        var hasMoved = position != _pointer && !SystemWindow!.IsPointerResting && !(_pointer is null && SystemWindow.IsFocusVisible);
        _pointer = position;
        if (hasMoved && _select.CanChoose(row) && row != Current)
        {
            GoTo(row);
        }

        return row;
    }

    private int GetCurrent()
    {
        using var untracked = Run.Untracked();
        return Current;
    }

    private void GoTo(int index)
    {
        if (index >= 0 && index < _rows.Children.Length)
        {
            _isUsed = true;
            if (_select.CanChoose(index))
            {
                _select.KeepChoice(index);
                _rows.Children[index].Focus();
            }
        }
    }

    /// <summary>Finds the row at a place in the window. With a button down, the events go to who has it, so nobody else says it.</summary>
    private int FindRow(PointF64 position)
    {
        // The rows are where the user sees them, also while they scroll.
        var (origin, viewport, inViewer) = (_viewer.GetPositionInWindow(), _viewer.Viewport, _viewer.ToLayout(position));
        if (_rows.RowHeight <= 0 || !viewport.Offset(new SizeF64(origin.X, origin.Y)).Contains(inViewer))
        {
            return -1;
        }

        var row = (int)Math.Floor((_rows.ToLayout(position).Y - _rows.GetPositionInWindow().Y) / _rows.RowHeight);
        return row >= 0 && row < _rows.Children.Length ? row : -1;
    }

    /// <summary>Brings the rows to the choices before somebody uses them. A change of these can wait for the next frame.</summary>
    /// <returns>Whether the list is still open. Code of the app that says which choice can be used can close it.</returns>
    private bool Update()
    {
        using var untracked = Run.Untracked();
        UpdateRows();
        return SystemWindow is not null;
    }

    /// <summary>Makes as many rows as there are choices, and goes with the current one. A row follows its text itself.</summary>
    private void UpdateRows()
    {
        var count = _select.ChoiceCount;
        var current = GetCurrent();
        var kept = SystemWindow is null ? -1 : _select.FindKept(current);
        using var untracked = Run.Untracked();
        if (SystemWindow is not null && kept < 0 && current >= 0)
        {
            // Its choice has gone. The keyboard stays there, or goes to the next row that can be used, or to the last one before it.
            var next = current < count ? ItemWay.Find(this, current, 1) : -1;
            next = next >= 0 && next < count ? next : ItemWay.Find(this, Math.Min(current, count - 1), -1);
            _select.KeepChoice(next);
            if (next >= 0 && next != current)
            {
                _rows.Children[next].Focus();
            }
        }

        if (SystemWindow is not null && kept != current)
        {
            // The row under the button has another number now, or nobody knows which one.
            _pressed = _pressed == current ? kept : -1;
        }

        _rows.SetCount(_select, count);
        if (SystemWindow is not null && kept >= 0 && kept != current && current >= 0)
        {
            _rows.Children[kept].Focus();
        }

        if (SystemWindow is not null && !_isUsed)
        {
            _first = Math.Max(0, kept >= 0 ? kept : Math.Min(_first, count - 1));
        }
    }
}

/// <summary>The rows, all with the same height.</summary>
internal sealed partial class SelectRows : Visual
{
    // An edge of the screen can make a scroll bar necessary, and then no text should lose its end.
    private const double BarWidth = 12;

    [Bindable]
    public partial double RowHeight { get; private set; }

    public void SetCount(Select select, int count)
    {
        while (Children.Length > count)
        {
            RemoveChild(Children[^1]);
        }

        while (Children.Length < count)
        {
            AddChild(new SelectItem(select, Children.Length));
        }
    }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var (width, height) = (0d, 0d);
        foreach (var row in Children)
        {
            var natural = context.Measure(row, new LayoutConstraints(context.Constraints.MaxWidth, double.PositiveInfinity)).Natural;
            (width, height) = (Math.Max(width, natural.Width), Math.Max(height, natural.Height));
        }

        RowHeight = height;
        return new SizeHints { Natural = new SizeF64(width + BarWidth, height * Children.Length), ShrinkX = 1 };
    }

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        var top = 0d;
        foreach (var row in Children)
        {
            context.Arrange(row, RectF64.FromSize(0, top, context.Bounds.Width, RowHeight), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
            top += RowHeight;
        }
    }
}
