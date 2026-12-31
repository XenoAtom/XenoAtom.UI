// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Docking;

/// <summary>The list for Ctrl+Tab: the panes in the order in which they were used. It goes to one of them when Ctrl goes up.</summary>
internal sealed partial class DockSwitcher : Visual
{
    /// <summary>So many panes are in it. An older one is found in the list of a row of tabs.</summary>
    public const int MostRows = 16;

    private const double ListWidth = 360;
    private const double Side = 6;

    // How far below the upper edge it is, as a part of the height.
    private const double Top = .16;

    private readonly Action<DockPane> _choose;
    private readonly Row[] _rows;
    private Layer? _layer;

    private DockSwitcher(List<DockPane> panes, int current, Action<DockPane> choose)
    {
        _choose = choose;
        _rows = [.. panes.Select(pane => new Row(this, pane))];
        Current = current;
        foreach (var row in _rows)
        {
            AddChild(row);
        }
    }

    public bool IsOpen => _layer?.IsOpen == true;

    [Bindable(Kind = PropertyKind.Picture)]
    private partial int Current { get; set; }

    /// <inheritdoc/>
    protected internal override bool IsFocusable => true;

    /// <summary>Opens the list.</summary>
    /// <param name="view">What it stands over, in the window with the keyboard: this one hears when Ctrl goes up.</param>
    /// <param name="panes">The panes, the active one first.</param>
    /// <param name="step">1 for the pane that was used before the active one, and -1 for the last one.</param>
    /// <param name="choose">Goes to a pane.</param>
    /// <param name="closed">Called when the list closes.</param>
    /// <returns>The list, or <see langword="null"/> when it cannot open.</returns>
    public static DockSwitcher? Open(Visual view, List<DockPane> panes, int step, Action<DockPane> choose, Action closed)
    {
        var switcher = new DockSwitcher(panes, (step + panes.Count) % panes.Count, choose);

        // The panes can be scrolled away, in part or as a whole, and the keys go to the list all the same. So it belongs to the window, and does not go with the panes.
        var window = view.SystemWindow!;
        var seen = SnapshotBuilder.GetVisibleBounds(view) is { Width: > 0, Height: > 0 } part ? part : new RectF64(default, window.Bind.Size.Peek());
        var side = Math.Max(0, (seen.Width - ListWidth) / 2);
        var place = new FloatPlace(window, PopupSide.Bottom, default, new PointF64(Math.Round(view.IsRightToLeft ? seen.Right - side - 1 : seen.Left + side), Math.Round(seen.Top + (seen.Height * Top))));
        Layer.OpenFloat(FloatKind.List, new FloatPlate(switcher), view, place, isDismissedOutside: true, layer => switcher._layer = layer);
        if (switcher._layer is not { IsOpen: true } opened)
        {
            return null;
        }

        opened.Closed += _ => closed();
        switcher.Focus();
        switcher.Tell();
        return switcher;
    }

    /// <summary>Goes to the next one.</summary>
    public void Step(int step)
    {
        Current = (Bind.Current.Peek() + step + _rows.Length) % _rows.Length;
        Tell();
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.Name) = (Role.List, UIStrings.Of(this).SwitchPane);

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        var step = e.Key switch
        {
            Key.Tab => (e.Modifiers & KeyModifiers.Shift) != 0 ? -1 : 1,
            Key.Down => 1,
            Key.Up => -1,
            _ => 0,
        };
        e.IsHandled = true;
        if (step != 0)
        {
            Step(step);
        }
        else if (e.Key is Key.Enter or Key.Space)
        {
            Choose(_rows[Bind.Current.Peek()].Pane);
        }
        else if (e.Key == Key.Escape)
        {
            _layer?.Close();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyUp(ref KeyEvent e)
    {
        // Opened from a menu, nobody holds Ctrl, and no key with it comes up.
        if (e.PhysicalKey is PhysicalKey.ControlLeft or PhysicalKey.ControlRight)
        {
            e.IsHandled = true;
            Choose(_rows[Bind.Current.Peek()].Pane);
        }
    }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
        => new(new SizeF64(Math.Min(ListWidth, context.Constraints.MaxWidth), (_rows.Length * context.Sizes.Row) + (2 * context.Round(Side))));

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        var (side, height) = (context.Round(Side), context.Sizes.Row);
        for (var i = 0; i < _rows.Length; i++)
        {
            context.Arrange(_rows[i], RectF64.FromSize(side, side + (i * height), context.Bounds.Width - (2 * side), height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }
    }

    // The keyboard stays at the list, so a screen reader does not see where it is.
    private void Tell() => SystemWindow?.Announce(_rows[Bind.Current.Peek()].Pane.Bind.Title.Peek());

    private void Choose(DockPane pane)
    {
        if (IsOpen)
        {
            _layer!.Close();
            _choose(pane);
        }
    }

    /// <summary>A pane in the list.</summary>
    private sealed class Row : Visual
    {
        private readonly DockSwitcher _switcher;
        private readonly HStack _content;

        public Row(DockSwitcher switcher, DockPane pane)
        {
            (_switcher, Pane) = (switcher, pane);
            var icon = new Icon().Data(() => pane.Icon).Color(() => pane.Tint ?? ThemeColor.InkSoft).IsVisible(() => pane.Icon is not null);
            var kind = new TextBlock { Kind = TextKind.Caption, Color = ThemeColor.InkFaint, MaxLines = 1 }.Text(() => pane.IsChanged ? UIStrings.Of(this).TabIsNotSaved : "");
            AddChild(_content = new HStack(icon, new TextBlock { MaxLines = 1 }.Text(() => pane.Title).Grow(1), kind) { Spacing = 9 });
        }

        public DockPane Pane { get; }

        private bool IsCurrent => ReferenceEquals(_switcher._rows[_switcher.Current], this);

        /// <inheritdoc/>
        protected internal override bool IsPointerTarget => true;

        /// <inheritdoc/>
        protected internal override void Describe(ref Semantics semantics)
        {
            (semantics.Role, semantics.Name) = (Role.ListItem, Pane.Title);
            semantics.Actions |= SemanticActions.Press;
            semantics.States |= IsCurrent ? SemanticStates.Selected : SemanticStates.None;
        }

        /// <inheritdoc/>
        protected internal override bool OnAction(in SemanticRequest request)
        {
            if (request.Action != SemanticActions.Press)
            {
                return base.OnAction(request);
            }

            _switcher.Choose(Pane);
            return true;
        }

        /// <inheritdoc/>
        protected internal override void OnPointerPressed(ref PointerEvent e) => e.IsHandled = e.Button == PointerButton.Left;

        /// <inheritdoc/>
        protected internal override void OnPointerClicked(ref PointerEvent e)
        {
            e.IsHandled = true;
            _switcher.Choose(Pane);
        }

        /// <inheritdoc/>
        protected override SizeHints OnMeasure(MeasureContext context) => context.Measure(_content, context.Constraints);

        /// <inheritdoc/>
        protected override void OnArrange(ArrangeContext context)
        {
            var side = context.Round(RowShape.Side);
            context.Arrange(_content, new RectF64(side, 0, Math.Max(side, context.Bounds.Width - side), context.Bounds.Height), HorizontalAlignment.Stretch, VerticalAlignment.Center);
        }

        /// <inheritdoc/>
        protected override void OnRender(DrawContext context)
        {
            var radius = context.Theme.Sizes.ControlRadius;
            if (IsCurrent)
            {
                context.Surface(context.Bounds, radius, ThemeColor.AccentSoft, Relief.Selection);
            }
            else if (IsHovered)
            {
                context.Fill(context.Bounds, radius, ThemeColor.Hover);
            }

            context.Draw(_content, ThemeColor.Ink);
        }
    }
}
