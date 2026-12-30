// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>What the user takes to move the seam of a <see cref="Splitter"/>. It is wider than what is seen. The splitter creates it itself.</summary>
/// <remarks>
/// Tab comes to it, and the arrow keys, Home and End move it. A press with the pointer leaves the keyboard where it is: who makes a pane larger goes on writing in it.
/// </remarks>
public sealed partial class SplitterHandle : Control
{
    // How far an arrow key goes.
    private const double Step = 16;

    private readonly Visual _owner;
    private readonly ISplit _splitter;

    // Where the pointer has taken the seam, from its start.
    private double _taken;
    private double _pointer;
    private (double Share, bool IsUsed) _before;

    // The share that the pointer has made since it holds the seam, or NaN.
    private double _moved;

    /// <param name="owner">The visual with both parts.</param>
    /// <param name="splitter">The same one.</param>
    internal SplitterHandle(Visual owner, ISplit splitter)
    {
        (_owner, _splitter) = (owner, splitter);
        this.IsVisible(() => splitter.HasSeam);
        this.Cursor(() => !splitter.CanMove ? null : splitter.IsVertical ? CursorShape.ResizeVertical : CursorShape.ResizeHorizontal);
    }

    /// <summary>Gets whether the user holds it.</summary>
    [Bindable]
    public partial bool IsPressed { get; private set; }

    /// <summary>Gets whether it moves up and down, between two parts of which one is below the other.</summary>
    public bool IsVertical => _splitter.IsVertical;

    /// <summary>Gets the place of the seam in this visual, which reaches over it at both sides.</summary>
    public RectF64 Seam
    {
        get
        {
            var (size, seam) = (Size, _splitter.Room.Seam);
            return IsVertical ? RectF64.FromSize(0, (size.Height - seam) / 2, size.Width, seam) : RectF64.FromSize((size.Width - seam) / 2, 0, seam, size.Height);
        }
    }

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => _splitter.CanMove;

    /// <inheritdoc/>
    protected internal override bool IsFocusable => _splitter.CanMove;

    /// <inheritdoc/>
    internal override bool IsFocusedByPress => false;

    /// <inheritdoc/>
    /// <remarks>So a <see cref="ScrollViewer"/> around the splitter does not take the finger.</remarks>
    protected internal override DragDirections TouchDrag => IsVertical ? DragDirections.Vertical : DragDirections.Horizontal;

    /// <inheritdoc/>
    /// <remarks>Hover has the bit 1, and <see cref="IsPressed"/> the bit 2.</remarks>
    protected override int FadingStates => base.FadingStates | (IsPressed ? 2 : 0);

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetSplitterHandle(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        if (_splitter.Room is not { Total: > 0 } room)
        {
            return;
        }

        semantics.Role = Role.Splitter;
        semantics.Name = UIStrings.Of(this).ResizeParts;
        semantics.Range = new SemanticRange(room.Length / room.Total, room.Min / room.Total, room.Max / room.Total, Step / room.Total);
        if (_splitter.CanMove)
        {
            semantics.Actions |= SemanticActions.Increase | SemanticActions.Decrease | SemanticActions.SetValue;
        }

        if (IsPressed)
        {
            semantics.States |= SemanticStates.Pressed;
        }
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        var room = PeekRoom();
        switch (request.Action)
        {
            case SemanticActions.Increase or SemanticActions.Decrease when _splitter.CanMove:
                _splitter.MoveTo(room.Length + (request.Action == SemanticActions.Increase ? Step : -Step));
                return true;
            case SemanticActions.SetValue when _splitter.CanMove && double.TryParse(request.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var share) && share is >= 0 and <= 1:
                _splitter.MoveTo(share * room.Total);
                return true;
            default:
                return base.OnAction(request);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        if (e.Button == PointerButton.Left && _splitter.CanMove)
        {
            _pointer = GetPlace(e);
            (_taken, _before, _moved) = (_pointer - PeekRoom().Length, _splitter.Peek(), double.NaN);
            (IsPressed, e.IsHandled) = (true, true);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerMoved(ref PointerEvent e)
    {
        if (IsPressed)
        {
            // The window repeats the last move after a new layout. The hand has not moved then, and what the app has written stays.
            if (GetPlace(e) is var place && place != _pointer)
            {
                _pointer = place;
                _splitter.MoveTo(place - _taken);
                _moved = _splitter.Peek().Share;
            }

            e.IsHandled = true;
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        if (e.Button == PointerButton.Left && IsPressed)
        {
            (IsPressed, e.IsHandled) = (false, true);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerCanceled()
    {
        if (IsPressed)
        {
            IsPressed = false;
            _splitter.GoBack(_before, _moved);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        if (e.Modifiers != KeyModifiers.None || !_splitter.CanMove)
        {
            return;
        }

        var toEnd = !IsVertical && IsRightToLeft ? -Step : Step;
        double? way = e.Key switch
        {
            Key.Left when !IsVertical => -toEnd,
            Key.Right when !IsVertical => toEnd,
            Key.Up when IsVertical => -toEnd,
            Key.Down when IsVertical => toEnd,
            Key.Home => double.NegativeInfinity,
            Key.End => double.PositiveInfinity,
            _ => null,
        };
        if (way is { } distance)
        {
            _splitter.MoveTo(PeekRoom().Length + distance);
            e.IsHandled = true;
        }
    }

    private SplitterRoom PeekRoom()
    {
        using var untracked = Run.Untracked();
        return _splitter.Room;
    }

    /// <summary>Gets how far the pointer is from the start of the first part.</summary>
    private double GetPlace(in PointerEvent e)
    {
        var place = e.GetPosition(_owner);
        return IsVertical ? place.Y : IsRightToLeft ? _owner.Size.Width - place.X : place.X;
    }
}
