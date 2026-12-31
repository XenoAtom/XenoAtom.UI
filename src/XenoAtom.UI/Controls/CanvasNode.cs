// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>A thing on a <see cref="Canvas"/>, such as a card. It has a place in the units of the canvas, and draws itself in them.</summary>
/// <remarks>
/// <code>
/// public sealed class Card(string title) : CanvasNode
/// {
///     protected override void OnDraw(CanvasContext context)
///     {
///         context.Surface(context.Bounds, 8, ThemeColor.Float, Relief.Float);
///         context.Text(title, context.Bounds.Deflate(12), TextKind.LabelStrong, ThemeColor.Ink);
///     }
/// }
/// </code>
/// <para>
/// It is a visual as all others: a tooltip, a context menu, a cursor, the keyboard, a test and a screen reader find it. Give it a <see cref="Visual.Name"/>, and a <see cref="Description"/> when its
/// picture says more than that.
/// </para>
/// </remarks>
public abstract partial class CanvasNode : Visual
{
    // What an arrow moves without a grid of the canvas.
    private const double KeyStep = 8;

    private readonly ReusableTexts _texts = new();
    private bool _isPressed;
    private bool _isMoving;

    // Where the pointer holds it, from its corner, and where it was.
    private SizeF64 _grip;
    private RectF64 _start;

    /// <summary>Occurs when the user has pressed it, with the pointer, with Enter or with Space. With a handler it is a button for the keyboard and for a screen reader.</summary>
    [RoutedEvent]
    public partial event EventHandler<RoutedEventArgs>? Clicked;

    /// <summary>Occurs when the user has moved it, once at the end of the move. <see cref="Area"/> follows the pointer before.</summary>
    [RoutedEvent]
    public partial event EventHandler<CanvasNodeMovedEventArgs>? Moved;

    /// <summary>Gets or sets its place and its size, in the units of the canvas. A move of the user changes it.</summary>
    [Bindable]
    public partial RectF64 Area { get; set; }

    /// <summary>Gets or sets whether the user can move it: with the pointer, and with Alt and the arrows.</summary>
    [Bindable]
    public partial bool CanMove { get; set; }

    /// <summary>Gets or sets how round its corners are, in the units of the canvas. The pointer and the ring of the keyboard follow them.</summary>
    [Bindable]
    public partial double CornerRadius { get; set; }

    /// <summary>Gets or sets what its picture says besides the <see cref="Visual.Name"/>, such as "Done". A screen reader reads it after the name.</summary>
    [Bindable]
    public partial string? Description { get; set; }

    /// <summary>Gets whether somebody can move it now. Nobody can while its place follows a function.</summary>
    private bool IsMovable => CanMove && HasOwnPlace;

    // The app can let it follow a function also while somebody moves it.
    private bool HasOwnPlace => Bind.Area.CanBeWritten();

    /// <summary>Gets the canvas in which it is, or <see langword="null"/>.</summary>
    public Canvas? Canvas => Parent as Canvas;

    /// <summary>Gets whether the user moves it now.</summary>
    [Bindable]
    public partial bool IsMoving { get; private set; }

    /// <summary>Gets the size and the zoom with which the canvas shows it. Unlike <see cref="Area"/> they stay the same while somebody moves the node or the plane.</summary>
    [Bindable]
    internal partial (SizeF64 Size, double Zoom) Shown { get; set; } = (default, 1);

    /// <inheritdoc/>
    internal sealed override bool StartsPictures => true;

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => true;

    /// <inheritdoc/>
    protected internal override bool IsFocusable => CanMove || HasListener(ClickedEvent);

    /// <inheritdoc/>
    protected internal override double PointerRadius => CornerRadius * Shown.Zoom;

    /// <inheritdoc/>
    protected internal override DragDirections TouchDrag => CanMove ? DragDirections.Horizontal | DragDirections.Vertical : DragDirections.None;

    /// <summary>Draws it. The zero is its upper left corner, and <see cref="CanvasContext.Bounds"/> has its size.</summary>
    /// <param name="context">What it draws with, in the units of the canvas.</param>
    /// <remarks>
    /// It only reads: a write to a property throws. What it has read draws it again when it changes. So do not read <see cref="Area"/> here: it changes with each move, and the picture does not.
    /// </remarks>
    protected abstract void OnDraw(CanvasContext context);

    /// <inheritdoc/>
    protected sealed override SizeHints OnMeasure(MeasureContext context) => default;

    /// <inheritdoc/>
    protected sealed override void OnRender(DrawContext context)
    {
        var (size, zoom) = Shown;
        _texts.Count = 0;
        OnDraw(new CanvasContext(context, this, _texts, new CanvasView(zoom, 0, 0), new RectF64(default, size)));
        if (IsFocused && SystemWindow!.IsFocusVisible)
        {
            context.FocusRing(context.Bounds, CornerRadius * zoom);
        }
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        var isButton = HasListener(ClickedEvent);
        (semantics.Role, semantics.Value) = (isButton ? Role.Button : Role.Group, Description);
        semantics.Help ??= CanMove ? UIStrings.Of(this).MoveNode : null;
        if (isButton && IsEffectivelyEnabled)
        {
            semantics.Actions |= SemanticActions.Press;
        }
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        if (request.Action != SemanticActions.Press || !IsEffectivelyEnabled || !HasListener(ClickedEvent))
        {
            return base.OnAction(request);
        }

        Raise(ClickedEvent);
        return true;
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        if (e.Button != PointerButton.Left || !(CanMove || HasListener(ClickedEvent)))
        {
            return;
        }

        (e.IsHandled, _isPressed, _isMoving, _start) = (true, true, false, Area);
        if (Canvas is { } canvas)
        {
            var place = canvas.ToPlane(e.GetHeldPosition(canvas));
            _grip = new SizeF64(place.X - _start.Left, place.Y - _start.Top);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerMoved(ref PointerEvent e)
    {
        if (!_isPressed)
        {
            return;
        }

        e.IsHandled = true;
        if (!e.IsDragging || !(_isMoving ? HasOwnPlace : IsMovable) || Canvas is not { } canvas)
        {
            return;
        }

        if (!_isMoving)
        {
            canvas.HoldView();
            canvas.MoveNodeToTop(this);
            (_isMoving, IsMoving) = (true, true);
        }

        var place = canvas.ToPlane(e.GetHeldPosition(canvas));
        MoveTo(canvas.Snap(new PointF64(place.X - _grip.Width, place.Y - _grip.Height)));
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        if (e.Button != PointerButton.Left || !_isPressed)
        {
            return;
        }

        e.IsHandled = true;
        var (wasMoving, start) = (_isMoving, _start);
        EndPress();
        if (wasMoving)
        {
            if (HasOwnPlace)
            {
                TellMove(start);
            }
        }
        else if (e.IsInside)
        {
            Raise(ClickedEvent);
        }
    }

    /// <inheritdoc/>
    /// <remarks>It goes back to where it was.</remarks>
    protected internal override void OnPointerCanceled()
    {
        GoBack();
        EndPress();
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        if (!IsFocused)
        {
            return;
        }

        if (e.Key == Key.Escape && _isMoving)
        {
            // The button is still down, and does nothing any more.
            GoBack();
            EndPress();
            e.IsHandled = true;
        }
        else if (e.Key is Key.Enter or Key.Space && e.Modifiers == KeyModifiers.None && !e.IsRepeat && HasListener(ClickedEvent))
        {
            e.IsHandled = true;
            Raise(ClickedEvent);
        }
        else if ((e.Modifiers & ~KeyModifiers.Shift) == KeyModifiers.Alt && IsMovable && !_isPressed && Canvas is { } canvas && GetWay(e.Key) is { } way)
        {
            e.IsHandled = true;
            canvas.HoldView();
            var (start, step) = (Area, (e.Modifiers & KeyModifiers.Shift) != 0 ? 1 : canvas.UsableGrid ?? KeyStep);
            MoveTo(new PointF64(start.Left + (way.X * step), start.Top + (way.Y * step)));
            this.ScrollIntoView();
            TellMove(start);
        }

        static PointF64? GetWay(Key key) => key switch
        {
            Key.Left => new PointF64(-1, 0),
            Key.Right => new PointF64(1, 0),
            Key.Up => new PointF64(0, -1),
            Key.Down => new PointF64(0, 1),
            _ => null,
        };
    }

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        EndPress();
        base.OnDetached();
    }

    private void EndPress() => (_isPressed, _isMoving, IsMoving) = (false, false, false);

    private void GoBack()
    {
        if (_isMoving && HasOwnPlace)
        {
            Area = _start;
        }
    }

    private void MoveTo(PointF64 corner) => Area = RectF64.FromSize(corner.X, corner.Y, Area.Width, Area.Height);

    private void TellMove(RectF64 start)
    {
        if (start != Area && HasListener(MovedEvent))
        {
            Raise(MovedEvent, new CanvasNodeMovedEventArgs(start, Area));
        }
    }
}
