// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>A plane on which an app draws with XenoAtom.Drawing, and on which nodes stand that the user presses and moves.</summary>
/// <remarks>
/// <code>
/// var plan = new Canvas
/// {
///     Name = "Plan",
///     CanNavigate = true,
///     Nodes = { design, build, release },
///     Ground = context => context.Line(design.Area.Center, build.Area.Center, 2, ThemeColor.InkFaint),
/// };
/// </code>
/// <para>
/// <see cref="Ground"/> draws below the nodes, and <see cref="Overlay"/> above them. Both draw again when something changes that they have read. What the user touches is better a
/// <see cref="CanvasNode"/>: it draws itself, and only when it changes.
/// </para>
/// <para>
/// With <see cref="CanNavigate"/> a wheel zooms, and a drag on the ground moves what is seen, also one with the middle button over a node. Two fingers on a touch pad move it, and zoom with Ctrl, or Cmd
/// on a Mac. Keys: the arrows go from node to node, with Alt they move the node, and with Shift what is seen. <c>+</c> and <c>-</c> zoom, and <c>0</c> shows all.
/// </para>
/// <para>Nothing is mirrored from right to left: a plan has the same places for everybody.</para>
/// </remarks>
public sealed partial class Canvas : Visual
{
    private const double WheelZoom = 1.25;

    // How far fingers move the plane for one step of a wheel, and how much of the nodes stays in view when somebody moves it away.
    private const double FingerStep = 50;
    private const double Rest = 40;

    // The room around a node that comes into view, and around all of them.
    private const double Room = 16;

    // A node can draw a shadow outside of its place.
    private const double Outside = 32;

    private readonly ReusableTexts _texts = new();

    // The point of the plane that the pointer holds, and the one that it may hold as soon as it moves.
    private PointF64? _hold;
    private bool _isPanning;

    /// <summary>Initializes a new instance of the <see cref="Canvas"/> class.</summary>
    public Canvas()
    {
        (ClipToBounds, FocusScope, FlowDirection) = (true, FocusScope.Group, FlowDirection.LeftToRight);
        Nodes = new CanvasNodeCollection(this);
    }

    /// <summary>Gets the nodes. A later one lies above an earlier one.</summary>
    public CanvasNodeCollection Nodes { get; }

    /// <summary>Gets or sets what draws below the nodes, such as the lines between them, or <see langword="null"/>.</summary>
    [Bindable]
    public partial CanvasPainter? Ground { get; set; }

    /// <summary>Gets or sets what draws above the nodes, such as a frame that the user draws around some, or <see langword="null"/>.</summary>
    [Bindable]
    public partial CanvasPainter? Overlay { get; set; }

    /// <summary>Gets or sets whether the user can zoom and move what is seen. By default not: then it is a drawing that stays at its place.</summary>
    [Bindable]
    public partial bool CanNavigate { get; set; }

    /// <summary>Gets or sets how large everything is. 2 is twice as large. It is between <see cref="MinZoom"/> and <see cref="MaxZoom"/> when the user changes it.</summary>
    [Bindable]
    public partial double Zoom { get; set; } = 1;

    /// <summary>Gets or sets the smallest zoom for the user.</summary>
    [Bindable]
    public partial double MinZoom { get; set; } = .1;

    /// <summary>Gets or sets the largest zoom for the user.</summary>
    [Bindable]
    public partial double MaxZoom { get; set; } = 8;

    /// <summary>Gets or sets the point of the plane at the upper left corner. By default the zero, so without a zoom a unit of the plane is one of the window.</summary>
    [Bindable]
    public partial PointF64 Origin { get; set; }

    /// <summary>
    /// Gets or sets whether all of <see cref="Extent"/> is seen, in the middle and never larger than it is. It stays so when the window or a node changes, until the user moves or zooms. Then
    /// <see cref="Zoom"/> and <see cref="Origin"/> count again.
    /// </summary>
    [Bindable]
    public partial bool ShowsAll { get; set; }

    /// <summary>Gets or sets what there is to see, or <see langword="null"/> for all nodes. The user cannot leave it. Set it when the drawing is more than its nodes.</summary>
    [Bindable]
    public partial RectF64? Extent { get; set; }

    /// <summary>Gets or sets the distance of the lines on which a node stands that the user moves, or 0 for each place.</summary>
    [Bindable]
    public partial double Grid { get; set; }

    /// <summary>Gets or sets what a person who does not see it has to know: what is there, and what it says. A screen reader reads it after the name.</summary>
    [Bindable]
    public partial string? Description { get; set; }

    /// <summary>Gets how large everything is now, also while <see cref="ShowsAll"/> decides it.</summary>
    public double ActualZoom => View.Zoom;

    /// <summary>Gets the part of the plane that is seen.</summary>
    public RectF64 Seen => View.ToPlane(Bounds);

    /// <summary>Gets where the plane is, on whole pixels.</summary>
    internal CanvasView View
    {
        get
        {
            var (view, pixels) = (ExactView, Window?.Scale ?? 1);
            return new CanvasView(view.Zoom, Round(view.Left, pixels), Round(view.Top, pixels));
        }
    }

    /// <summary>Gets where the plane is between the pixels. The next step of the user begins here: from whole pixels, many steps would move it away from the pointer.</summary>
    private CanvasView ExactView
    {
        get
        {
            if (ShowsAll && FindExtent() is { } extent && Size is { Width: > 0, Height: > 0 } size)
            {
                var fit = Math.Min((size.Width - (2 * Room)) / Math.Max(1, extent.Width), (size.Height - (2 * Room)) / Math.Max(1, extent.Height));

                // MinZoom is a limit for the user. Here it would leave some out. A canvas without room for anything shows it very small.
                var small = fit > 0 ? Math.Min(fit, 1) : 1e-12;
                return new CanvasView(small, ((size.Width - (extent.Width * small)) / 2) - (extent.Left * small), ((size.Height - (extent.Height * small)) / 2) - (extent.Top * small));
            }

            var (zoom, origin) = (GetPositive(Zoom, 1), Origin);
            return new CanvasView(zoom, GetFinite(-origin.X * zoom), GetFinite(-origin.Y * zoom));
        }
    }

    private bool CanGo => CanNavigate && CanChangeView;

    /// <summary>Gets whether what is seen can change. It cannot while it follows a function. One for <see cref="ShowsAll"/> counts only while it says yes.</summary>
    private bool CanChangeView => ((Binding)Bind.Zoom).CanBeWritten() && ((Binding)Bind.Origin).CanBeWritten() && (((Binding)Bind.ShowsAll).CanBeWritten() || !ShowsAll);

    /// <inheritdoc/>
    internal override bool StartsPictures => true;

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => CanNavigate;

    /// <inheritdoc/>
    protected internal override bool IsFocusable => CanNavigate;

    /// <inheritdoc/>
    /// <remarks>Tab goes to a node. Only when there is none that takes the keyboard, it stops at the canvas.</remarks>
    internal override bool IsFocusStop
    {
        get
        {
            foreach (var child in UntrackedChildren)
            {
                if (child is { IsFocusable: true, IsEffectivelyEnabled: true, IsVisible: true })
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <inheritdoc/>
    /// <remarks>A finger draws, too, when the app takes the press.</remarks>
    protected internal override DragDirections TouchDrag => CanNavigate || HasListener(PointerPressedEvent) ? DragDirections.Horizontal | DragDirections.Vertical : DragDirections.None;

    /// <summary>Gets the point of the plane at a place in this visual, such as the one of the pointer: <c>canvas.ToPlane(e.GetPosition(canvas))</c>.</summary>
    public PointF64 ToPlane(PointF64 place) => View.ToPlane(place);

    /// <summary>Gets the place of a point of the plane in this visual.</summary>
    public PointF64 ToView(PointF64 point) => View.ToView(point);

    /// <summary>Zooms around a point, which stays where it is.</summary>
    /// <param name="factor">How much larger everything becomes, or smaller with less than 1. <see cref="MinZoom"/> and <see cref="MaxZoom"/> are the limits.</param>
    /// <param name="center">The point of the plane.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="factor"/> is not positive, or an argument is not finite.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void ZoomBy(double factor, PointF64 center)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(factor > 0 && double.IsFinite(factor), true, nameof(factor));
        ArgumentOutOfRangeException.ThrowIfNotEqual(double.IsFinite(center.X) && double.IsFinite(center.Y), true, nameof(center));
        VerifyAccess();
        var (view, least) = (ExactView, GetPositive(MinZoom, .1));
        var zoom = Math.Clamp(view.Zoom * factor, Math.Min(least, view.Zoom), Math.Max(Math.Max(least, GetPositive(MaxZoom, 8)), view.Zoom));
        if (zoom == view.Zoom)
        {
            // At a limit nothing changes, and ShowsAll stays.
            return;
        }

        var place = view.ToView(center);
        Show(new PointF64(center.X - (place.X / zoom), center.Y - (place.Y / zoom)), zoom);
    }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        // Without an extent nobody knows how large it has to be, so it takes the room that there is.
        return CanNavigate || Extent is not { } extent
            ? new SizeHints(context.RoundUp(new SizeF64(320, 200))) { Min = new SizeF64(40, 40), ShrinkX = 1, ShrinkY = 1, GrowX = 1, GrowY = 1 }
            : new SizeHints(context.RoundUp(new SizeF64(Math.Max(0, extent.Width), Math.Max(0, extent.Height)))) { ShrinkX = 1, ShrinkY = 1 };
    }

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        var view = View;
        foreach (var child in Children)
        {
            var node = (CanvasNode)child;
            var area = node.Area;
            var place = view.ToView(area);
            var isThere = IsFinite(place) && area is { Width: > 0, Height: > 0 };

            // A move leaves these as they are, so the node keeps its picture.
            node.Shown = (isThere ? area.Size : default, view.Zoom);
            context.Arrange(node, isThere ? place : default, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }
    }

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        var view = View;
        _texts.Count = 0;
        Ground?.Invoke(new CanvasContext(context, this, _texts, view, view.ToPlane(context.Bounds)));
        var seen = context.Bounds.Inflate(Outside * Math.Max(1, view.Zoom));
        foreach (var child in Children)
        {
            var place = new RectF64(child.Position, child.Size);
            if (place.Right > seen.Left && place.Left < seen.Right && place.Bottom > seen.Top && place.Top < seen.Bottom)
            {
                context.Draw(child);
            }
        }

        Overlay?.Invoke(new CanvasContext(context, this, _texts, view, view.ToPlane(context.Bounds)));
        if (IsFocused && Window!.IsFocusVisible)
        {
            // Inside, because what is outside is cut off.
            context.Outline(context.Bounds, 0, 2, ThemeColor.Accent);
        }
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
        => (semantics.Role, semantics.Value) = (Children.Length > 0 ? Role.Group : Role.Image, Description);

    /// <inheritdoc/>
    protected internal override void OnReloaded(Visual old)
    {
        if (CanChangeView && old is Canvas canvas)
        {
            SetView(canvas.Zoom, canvas.Origin, canvas.ShowsAll);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        if (!CanGo || e.Button is not (PointerButton.Left or PointerButton.Middle) || _isPanning)
        {
            return;
        }

        _hold = ExactView.ToPlane(e.GetPosition(this));
        if (e.Button == PointerButton.Middle)
        {
            (_isPanning, e.IsHandled) = (true, true);
        }
        else if (!HasListener(PointerPressedEvent))
        {
            // Without IsHandled, letting go at the same place is still a click on the ground. An app that listens hears of the press next, and can take it, for example for a pen.
            CapturePointer();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerMoved(ref PointerEvent e)
    {
        if (_hold is not { } hold || e.HeldButtons == PointerButtons.None)
        {
            _hold = null;
            return;
        }

        if (!_isPanning)
        {
            if (Window?.CapturedVisual is not null && HasListener(PointerPressedEvent))
            {
                // The app has taken the press.
                _hold = null;
                return;
            }

            if (!e.IsDragging)
            {
                return;
            }

            // From now on it is no click any more.
            _isPanning = true;
            Window?.EndClick();
            CapturePointer();
        }

        e.IsHandled = true;
        var (place, zoom) = (e.GetPosition(this), ActualZoom);
        Show(new PointF64(hold.X - (place.X / zoom), hold.Y - (place.Y / zoom)), zoom);
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        (e.IsHandled, _isPanning, _hold) = (e.IsHandled || _isPanning, false, null);
    }

    /// <inheritdoc/>
    protected internal override void OnPointerCanceled() => (_isPanning, _hold) = (false, null);

    /// <inheritdoc/>
    protected internal override void OnPointerScrolled(ref PointerEvent e)
    {
        if (!CanGo || (e.Scroll.X == 0 && e.Scroll.Y == 0))
        {
            return;
        }

        var (view, hasZoomKey) = (ExactView, (e.Modifiers & (KeyModifiers.Control | KeyModifiers.System)) != 0);
        if (hasZoomKey || (e.Scroll.HasSteps && Math.Abs(e.Scroll.Y) >= Math.Abs(e.Scroll.X) && (e.Modifiers & KeyModifiers.Shift) == 0))
        {
            var before = (view.Zoom, Origin, ShowsAll);
            ZoomBy(Math.Pow(WheelZoom, -e.Scroll.Y), view.ToPlane(e.GetPosition(this)));
            e.IsHandled = before != (ActualZoom, Origin, ShowsAll);
        }
        else
        {
            var seen = view.ToPlane(Bounds);
            e.IsHandled = Show(new PointF64(seen.Left + (e.Scroll.X * FingerStep / view.Zoom), seen.Top + (e.Scroll.Y * FingerStep / view.Zoom)), view.Zoom);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        if (!CanGo || (e.Modifiers & ~KeyModifiers.Shift) != 0)
        {
            return;
        }

        var (seen, zoom) = (ExactView.ToPlane(Bounds), ActualZoom);
        var (x, y) = (seen.Width / 10, seen.Height / 10);
        var center = Window?.FocusedVisual is CanvasNode node && ReferenceEquals(node.Parent, this) ? node.Area.Center : seen.Center;
        e.IsHandled = true;
        switch (e.Key)
        {
            case Key.Left when e.Modifiers == KeyModifiers.Shift:
                Show(new PointF64(seen.Left - x, seen.Top), zoom);
                break;
            case Key.Right when e.Modifiers == KeyModifiers.Shift:
                Show(new PointF64(seen.Left + x, seen.Top), zoom);
                break;
            case Key.Up when e.Modifiers == KeyModifiers.Shift:
                Show(new PointF64(seen.Left, seen.Top - y), zoom);
                break;
            case Key.Down when e.Modifiers == KeyModifiers.Shift:
                Show(new PointF64(seen.Left, seen.Top + y), zoom);
                break;
            case Key.Plus or Key.Equal:
                ZoomBy(WheelZoom, center);
                break;
            case Key.Minus:
                ZoomBy(1 / WheelZoom, center);
                break;
            case Key.D0 when FindExtent() is not null && !ShowsAll && ((Binding)Bind.ShowsAll).CanBeWritten():
                ShowsAll = true;
                break;
            default:
                e.IsHandled = false;
                break;
        }
    }

    /// <inheritdoc/>
    internal override CursorShape? FindCursor(Visual hovered, PointF64 position) => _isPanning ? CursorShape.Move : null;

    /// <inheritdoc/>
    internal override bool CanBringIntoView => CanGo;

    /// <inheritdoc/>
    internal override SizeF64 BringIntoView(RectF64 part)
    {
        if (!CanGo)
        {
            return default;
        }

        var (size, seen, zoom) = (Bind.Size.Peek(), Seen, ActualZoom);
        var way = new SizeF64(GetWay(part.Left, part.Right, size.Width), GetWay(part.Top, part.Bottom, size.Height));
        if (way != default)
        {
            SetView(zoom, new PointF64(seen.Left + (way.Width / zoom), seen.Top + (way.Height / zoom)));
        }

        return new SizeF64(-way.Width, -way.Height);

        // Of one that is larger than the canvas, its start.
        static double GetWay(double start, double end, double length) => start < Room || end - start > length - (2 * Room) ? start - Room : Math.Max(0, end + Room - length);
    }

    /// <summary>Ends <see cref="ShowsAll"/>, with everything where it is. Otherwise the plane would move under a node that the user moves.</summary>
    internal void HoldView()
    {
        if (ShowsAll && CanChangeView)
        {
            var (seen, zoom) = (Seen, ActualZoom);
            SetView(zoom, seen.TopLeft);
        }
    }

    /// <summary>Gets the nearest place on the lines of <see cref="Grid"/>.</summary>
    internal PointF64 Snap(PointF64 point)
    {
        return UsableGrid is { } grid ? new PointF64(SnapTo(point.X, grid), SnapTo(point.Y, grid)) : point;

        // A grid can be so fine that its lines have no numbers.
        static double SnapTo(double value, double grid) => Math.Round(value / grid) is var line && double.IsFinite(line) ? line * grid : value;
    }

    /// <summary>Gets the <see cref="Grid"/>, or <see langword="null"/> without one.</summary>
    internal double? UsableGrid => Grid is > 0 and var grid && double.IsFinite(grid) ? grid : null;

    internal void InsertNode(int index, CanvasNode node) => InsertChild(index, node);

    internal bool RemoveNode(CanvasNode node) => RemoveChild(node);

    internal void MoveNodeToTop(CanvasNode node)
    {
        var children = UntrackedChildren;
        if (!ReferenceEquals(children[^1], node))
        {
            // Each drag does this, so it takes no memory.
            var count = children.Length;
            var order = ArrayPool<Visual>.Shared.Rent(count);
            try
            {
                var index = children.IndexOf(node);
                children[..index].CopyTo(order);
                children[(index + 1)..].CopyTo(order.AsSpan(index));
                order[count - 1] = node;
                SetChildren(order.AsSpan(0, count));
            }
            finally
            {
                ArrayPool<Visual>.Shared.Return(order, clearArray: true);
            }
        }
    }

    /// <summary>Shows another part, but never one from which all nodes are gone.</summary>
    /// <returns>Whether another part is seen now.</returns>
    private bool Show(PointF64 origin, double zoom)
    {
        var before = View;
        if (FindExtent() is { } extent)
        {
            var size = Bind.Size.Peek();
            origin = new PointF64(Limit(origin.X, extent.Left, extent.Right, size.Width / zoom), Limit(origin.Y, extent.Top, extent.Bottom, size.Height / zoom));
        }

        SetView(zoom, origin);
        return View != before;

        double Limit(double start, double from, double to, double length)
        {
            var rest = Math.Min(Math.Min(Rest / zoom, to - from), length);
            return Math.Clamp(start, from + rest - length, Math.Max(from + rest - length, to - rest));
        }
    }

    private void SetView(double zoom, PointF64 origin, bool showsAll = false)
    {
        (Zoom, Origin) = (zoom, origin);
        if (((Binding)Bind.ShowsAll).CanBeWritten())
        {
            ShowsAll = showsAll;
        }
    }

    /// <summary>Gets what there is to see, or <see langword="null"/> when there is nothing.</summary>
    private RectF64? FindExtent()
    {
        if (Extent is { } extent)
        {
            return IsFinite(extent) && extent is { Width: >= 0, Height: >= 0 } ? extent : null;
        }

        RectF64? all = null;
        foreach (var child in Children)
        {
            if (child.IsVisible && ((CanvasNode)child).Area is var area && IsFinite(area))
            {
                all = all is { } others ? RectF64.Union(others, area) : area;
            }
        }

        return all;
    }

    private static bool IsFinite(RectF64 area) => double.IsFinite(area.Left) && double.IsFinite(area.Top) && double.IsFinite(area.Right) && double.IsFinite(area.Bottom);

    private static double GetPositive(double value, double other) => value > 0 && double.IsFinite(value) ? value : other;

    private static double GetFinite(double value) => double.IsFinite(value) ? value : 0;
}
