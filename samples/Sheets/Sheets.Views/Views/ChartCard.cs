// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Sheets.Model;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Layout;
using XenoAtom.UI.Rendering;

namespace Sheets.Views;

/// <summary>A chart on a sheet: its head moves it, and its corner makes it larger.</summary>
internal sealed class ChartCard
{
    public ChartCard(BookView view, Sheet sheet, SheetChart chart)
    {
        var numbers = new Computed<SelectionChart?>(() => view.FindChart(sheet, chart.Data));
        Pin = new CellPin(view.GetSource(sheet), chart.Place, Create());

        Visual Create()
        {
            var menu = new Menu(
                new MenuItem("Go to its cells", () => view.GoTo(sheet, chart.Data)) { Icon = Icons.Target },
                new MenuSeparator(),
                new MenuItem("Remove the chart", () => view.RemoveChart(sheet, chart)) { Icon = Icons.Trash, IsDanger = true });
            var more = Button.IconOnly(new Command("More about the chart", static () => { }) { Icon = Icons.More });
            more.Kind = ButtonKind.Quiet;
            _ = more.Click(() => menu.Open(more));
            var title = new TextBlock { Kind = TextKind.Subheading, MaxLines = 1, Margin = new InsetsF64(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }.Text(() => numbers.Value?.Title ?? "Chart");
            var head = new Handle(title, CursorShape.Move, delta => view.MoveChart(Pin!, chart, delta), isDone => view.EndMove(Pin!, chart, isDone, "Move the chart"))
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
            };
            var corner = new Handle(new Icon(SheetIcons.Corner) { Color = ThemeColor.InkFaint, Margin = new InsetsF64(4, 4, 2, 2) }, CursorShape.ResizeFalling, delta => view.ResizeChart(Pin!, chart, delta), isDone => view.EndMove(Pin!, chart, isDone, "Change the size of the chart"))
            {
                HorizontalAlignment = HorizontalAlignment.End,
                VerticalAlignment = VerticalAlignment.Bottom,
            };
            var content = new ZStack(
                new If(() => numbers.Value is not null, () => new ComputedVisual(() => SheetCharts.Create(numbers.Value, "Chart on the sheet")) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch })
                {
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch,
                },
                new TextBlock("Its cells have no numbers beside each other.") { Color = ThemeColor.InkFaint, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }.IsVisible(() => numbers.Value is null))
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                Margin = new InsetsF64(14, 0, 14, 12),
            };
            var card = new Ground(new ZStack(
                new EdgeLayout { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }
                    .Top(new EdgeLayout { HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new InsetsF64(0, 4, 6, 2) }.Right(more).Center(head))
                    .Center(content),
                corner) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch });
            _ = card.ContextMenu(menu);
            return card;
        }
    }

    /// <summary>Gets it with its place.</summary>
    public CellPin Pin { get; }

    /// <summary>The ground below it, with an edge that tells it from the cells.</summary>
    private sealed class Ground : Visual
    {
        public Ground(Visual content)
        {
            (HorizontalAlignment, VerticalAlignment) = (HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
            Margin = new InsetsF64(3);
            AddChild(content);
        }

        protected override SizeHints OnMeasure(MeasureContext context) => context.Measure(Children[0], context.Constraints);

        protected override void OnArrange(ArrangeContext context) => context.Arrange(Children[0], context.Bounds);

        protected override void OnRender(DrawContext context)
        {
            var radius = context.Sizes.ControlRadius;
            context.Fill(context.Bounds, radius, ThemeColor.Plate);
            context.Outline(context.Bounds, radius, 1, ThemeColor.LineStrong);
            context.Draw(Children[0]);
        }
    }

    /// <summary>What the hand holds to drag.</summary>
    private sealed class Handle : Visual
    {
        private readonly Action<SizeF64> _drag;
        private readonly Action<bool> _end;
        private PointF64? _start;

        /// <param name="content">What is seen there.</param>
        /// <param name="cursor">The cursor.</param>
        /// <param name="drag">Gets how far the pointer is from where it has begun.</param>
        /// <param name="end">Gets whether the hand has let it go, and did not give up.</param>
        public Handle(Visual content, CursorShape cursor, Action<SizeF64> drag, Action<bool> end)
        {
            (_drag, _end) = (drag, end);
            Cursor = cursor;
            AddChild(content);
        }

        protected override bool IsPointerTarget => true;

        protected override SizeHints OnMeasure(MeasureContext context) => context.Measure(Children[0], context.Constraints);

        protected override void OnArrange(ArrangeContext context) => context.Arrange(Children[0], context.Bounds);

        protected override void OnPointerPressed(ref PointerEvent e)
        {
            if (e.Button == PointerButton.Left)
            {
                _start = e.PositionInWindow;
                e.IsHandled = true;
            }
        }

        protected override void OnPointerMoved(ref PointerEvent e)
        {
            if (_start is { } start && e.IsDragging)
            {
                _drag(new SizeF64(e.PositionInWindow.X - start.X, e.PositionInWindow.Y - start.Y));
                e.IsHandled = true;
            }
        }

        protected override void OnPointerReleased(ref PointerEvent e) => End(isDone: true);

        protected override void OnPointerCanceled() => End(isDone: false);

        private void End(bool isDone)
        {
            if (_start is not null)
            {
                _start = null;
                _end(isDone);
            }
        }
    }
}
