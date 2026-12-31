// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;
using XenoAtom.UI.DragDrop;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI.Docking;

/// <summary>What the pointer holds while a pane is dragged: its own tab, exactly where it was taken, and below it its own content as a small live picture.</summary>
internal sealed class DockCard : DragOverlay
{
    // How large the content is seen at most.
    private const double Largest = .5;
    private const double Widest = 300;

    // Of the small picture, against its width.
    private const double Highest = .9;

    private readonly DockDrag _drag;
    private readonly Body _body;
    private readonly DockMark _window;

    public DockCard(DockDrag drag)
        : base(null)
    {
        _drag = drag;

        // It goes with the hand, so nothing of it moves by itself.
        AddChild(_window = new DockMark(static mode => mode == ThemeMode.Light ? .1 : .035, static () => Motion.None));
        AddChild(_body = new Body(drag));
    }

    /// <summary>Gets or sets what a key does while the keyboard moves it, or <see langword="null"/> while the pointer does. It says whether the key was for it.</summary>
    public Func<Key, bool>? KeyPressed { get; set; }

    /// <inheritdoc/>
    protected internal override bool IsFocusable => KeyPressed is not null;

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e) => e.IsHandled = KeyPressed?.Invoke(e.Key) ?? false;

    /// <inheritdoc/>
    /// <remarks>The view shows where the pane lands.</remarks>
    private protected override bool HasMark => false;

    /// <inheritdoc/>
    public override void Clear() => _body.Release();

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        // The place of the pointer is one of the window, and the layout mirrors what it gets.
        var (place, size, grip) = (Place, _body.WantedSize, _drag.Grip);
        var inset = context.Sizes.PlateRadius;
        var top = place.Y - grip.Y;
        var left = IsRightToLeft ? context.Bounds.Width - (place.X - grip.X + _drag.TabSize.Width + inset) : place.X - grip.X - inset;

        // As large as the window that the pane gets here. The layout mirrors this too.
        var window = _drag.View.FindFloatingPlace(_drag, place) ?? default;
        window = IsRightToLeft ? RectF64.FromSize(context.Bounds.Width - window.Right, window.Top, window.Width, window.Height) : window;
        context.Arrange(_window, window, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        context.Arrange(_body, RectF64.FromSize(left, top, size.Width, size.Height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
    }

    /// <summary>The tab and the content. What is in it moves by itself, also while it goes with the pointer.</summary>
    private sealed class Body : Visual
    {
        private readonly DockDrag _drag;
        private readonly Sheet _sheet;

        // How many panes of a group are not seen.
        private readonly TextBlock? _others;

        public Body(DockDrag drag)
        {
            _drag = drag;
            GetEffects();
            drag.Tab.Page.Fill();
            var zoom = Math.Min(Largest, Widest / Math.Max(1, drag.From.Width));
            AddChild(_sheet = new Sheet(drag, zoom));
            AddChild(drag.Tab);
            if (drag.Panes.Count > 1)
            {
                AddChild(_others = new TextBlock(string.Create(CultureInfo.CurrentCulture, $"+{drag.Panes.Count - 1}")) { Kind = TextKind.LabelStrong, Color = ThemeColor.AccentInk });
            }

            WantedSize = new SizeF64(Math.Max(drag.From.Width * zoom, drag.TabSize.Width + 40), drag.TabSize.Height + (_sheet.SeenSize.Height * zoom));
        }

        public SizeF64 WantedSize { get; }

        /// <summary>Lets go of both. They fly from here to where they are next.</summary>
        public void Release()
        {
            if (!ReferenceEquals(_drag.Tab.Parent, this))
            {
                return;
            }

            // The layer is closed already, and its places are the last ones that the user has seen.
            var (tab, page) = (_drag.Tab, _drag.Tab.Page);
            var motion = _drag.View.ControlMotions.Room;
            var (at, sheet) = (tab.GetPositionInWindow(), _sheet.GetPositionInWindow());
            var seen = _sheet.SeenSize;
            RemoveChild(tab);
            _sheet.Release(page);
            tab.IsLifted = false;
            tab.GetEffects().Flight = new VisualFlight(RectF64.FromSize(at.X, at.Y, _drag.TabSize.Width, _drag.TabSize.Height), 1, motion);
            page.GetEffects().Flight = new VisualFlight(RectF64.FromSize(sheet.X, sheet.Y, seen.Width * _sheet.Zoom, seen.Height * _sheet.Zoom), _sheet.Zoom, motion);
        }

        /// <inheritdoc/>
        protected override SizeHints OnMeasure(MeasureContext context) => new(WantedSize);

        /// <inheritdoc/>
        protected override void OnArrange(ArrangeContext context)
        {
            var (tab, seen) = (_drag.TabSize, _sheet.SeenSize);
            context.Arrange(_sheet, RectF64.FromSize(0, tab.Height - TimbreTabView.Overlap, seen.Width, seen.Height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
            context.Arrange(_drag.Tab, RectF64.FromSize(context.Sizes.PlateRadius, 0, tab.Width, tab.Height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
            if (_others is not null)
            {
                context.Arrange(_others, RectF64.FromSize(context.Sizes.PlateRadius + tab.Width + 6, 0, 40, tab.Height), HorizontalAlignment.Start, VerticalAlignment.Center);
            }
        }
    }

    /// <summary>The content of the pane, laid out as large as it was and seen small.</summary>
    private sealed class Sheet : Visual
    {
        private readonly SizeF64 _size;

        public Sheet(DockDrag drag, double zoom)
        {
            (_size, Zoom) = (drag.From.Size, zoom);
            SeenSize = new SizeF64(_size.Width, Math.Min(_size.Height, _size.Width * Highest));
            var effects = GetEffects();
            effects.Bind.Frame.BindTo(new Computed<VisualFrame?>(() => Scope is not { } scope ? null : new VisualFrame
            {
                Surface = new SceneFrame { Theme = scope.Theme, Radius = scope.Sizes.PlateRadius / zoom, Relief = Relief.Lit, Shadow = scope.Theme.FloatShadow },
                Zoom = zoom,
                IsCut = true,
            }));
            effects.Flight = new VisualFlight(drag.From, 1, drag.View.ControlMotions.Room);
            drag.Tab.Page.GetEffects().Flight = null;
            AddChild(drag.Tab.Page);
        }

        public double Zoom { get; }

        /// <summary>Gets its size as it is laid out. A high content is cut.</summary>
        public SizeF64 SeenSize { get; }

        public void Release(Visual page) => RemoveChild(page);

        /// <inheritdoc/>
        protected override SizeHints OnMeasure(MeasureContext context) => new(SeenSize);

        /// <inheritdoc/>
        protected override void OnArrange(ArrangeContext context)
        {
            foreach (var child in Children)
            {
                context.Arrange(child, RectF64.FromSize(0, 0, _size.Width, _size.Height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
            }
        }
    }
}
