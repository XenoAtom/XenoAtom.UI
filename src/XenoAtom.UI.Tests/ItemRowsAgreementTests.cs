// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>
/// The list beside a simple one that has a visual for each item. Whatever somebody does with both, they show the same pixels: also while they scroll, and after rows have got other items.
/// </summary>
[TestClass]
public sealed class ItemRowsAgreementTests
{
    private const int ActionsPerLife = 60;

    public static IEnumerable<object[]> Seeds
    {
        get
        {
            var (actions, first) = RandomTests.Settings;
            return Enumerable.Range(first * 10_000, Math.Max(24, actions / ActionsPerLife / 4)).Select(static seed => new object[] { seed });
        }
    }

    [TestMethod]
    [DynamicData(nameof(Seeds))]
    public void RandomActions_ShowWhatASimpleListShows(int seed)
    {
        var random = new Random(seed);
        var isUniform = seed % 2 == 0;
        var start = random.Next(3) switch { 0 => random.Next(6), 1 => 40, _ => 300 };
        var steps = Enumerable.Range(0, ActionsPerLife).Select(_ => new Step(random.Next(14), random.Next(), random.Next())).ToList();
        if (Play(steps, isUniform, start, seed) is not { } reason)
        {
            return;
        }

        var all = steps;

        // As few as possible, so that somebody can read them.
        for (var count = steps.Count / 2; count > 0; count /= 2)
        {
            for (var i = steps.Count - count; i >= 0; i -= count)
            {
                var fewer = steps.Where((_, index) => index < i || index >= i + count).ToList();
                if (Play(fewer, isUniform, start, seed) is not null)
                {
                    steps = fewer;
                }
            }
        }

        // With two threads a failure can depend on time. Then the reason of the first run counts, with all of its actions.
        if (Play(steps, isUniform, start, seed) is { } shortReason)
        {
            reason = shortReason;
        }
        else
        {
            (steps, reason) = (all, $"It depends on time: the shortest list of actions, with {steps.Count} of them, has passed when it was played again. The first run:\n{reason}");
        }

        Assert.Fail($"Seed {seed}, {(isUniform ? "one height" : "different heights")}, {start} items:\n{string.Join('\n', steps)}\n{reason}");
    }

    private static string? Play(List<Step> steps, bool isUniform, int start, int seed)
    {
        try
        {
            using var stage = new Stage(isUniform, start, seed % 3 == 2 ? 1.5 : 1);
            stage.Verify();
            foreach (var step in steps)
            {
                stage.Do(step);
            }

            return null;
        }
        catch (Exception exception)
        {
            return exception.ToString();
        }
    }

    private readonly record struct Step(int Kind, int A, int B);

    private sealed record Item(int Key, string Text);

    private sealed class Stage : IDisposable
    {
        private const double Width = 160;
        private readonly bool _isUniform;
        private readonly bool _hasTwoThreads = new TestOptions().Threads == TestThreads.Two;
        private readonly BindableList<Item> _items = [];
        private readonly TestApplication _app;
        private readonly ListView<Item, int> _list;
        private readonly ScrollViewer _simple;
        private readonly VStack _simpleRows;
        private double _height = 200;
        private double _width = Width;
        private int _next;
        private int _looks;

        public Stage(bool isUniform, int count, double scale)
        {
            _isUniform = isUniform;
            _items.AddRange(Enumerable.Range(0, count).Select(i => Create(i * 7)));
            _list = new ListView<Item, int>(_items, static item => item.Key) { ItemContent = (item, _) => CreateContent(item), SelectionMode = SelectionMode.None, RowMotion = Motion.None };
            _simpleRows = new VStack(new ForEach<Item, int>(_items, static item => item.Key, static item => new SimpleRow(CreateContent(item)))) { Margin = new InsetsF64(4), HorizontalAlignment = HorizontalAlignment.Stretch };
            _simple = new ScrollViewer(new ZStack(_simpleRows) { HorizontalAlignment = HorizontalAlignment.Stretch }) { LeavesKeys = true };
            Place();
            _app = new TestApplication(() => new Window("Test") { Width = 420, Height = 320, Content = new Canvas(_list, _simple).Use(new QuietSkin()) }, scale);
        }

        public void Do(Step step)
        {
            var (index, count) = (_items.Count == 0 ? 0 : step.A % _items.Count, 1 + (step.B % 5));
            var kept = GetFirst();
            var keeps = false;
            var before = Describe();
            switch (step.Kind)
            {
                case 0:
                    _items.Insert(step.A % (_items.Count + 1), Create(step.B));
                    keeps = true;
                    break;
                case 1:
                    var at = step.A % (_items.Count + 1);
                    for (var i = 0; i < count * 4; i++)
                    {
                        _items.Insert(at + i, Create(step.B + i));
                    }

                    keeps = true;
                    break;
                case 2 when _items.Count > 0:
                    _items.RemoveRange(index, Math.Min(count, _items.Count - index));
                    keeps = true;
                    break;
                case 3 when _items.Count > 0:
                    _items.Move(index, step.B % _items.Count);
                    break;
                case 4 when _items.Count > 0:
                    // The same item with another text, which can be higher.
                    _items[index] = Create(step.B) with { Key = _items[index].Key };
                    keeps = true;
                    break;
                case 5 when _items.Count > 0:
                    _items[index] = Create(step.B);
                    break;
                case 6 when step.B % 4 == 0:
                    _items.Clear();
                    _items.AddRange(Enumerable.Range(step.A % 1000, step.A % 90).Select(Create));
                    break;
                case 7:
                    (_width, _height) = (step.A % 3 == 0 ? Width - (step.B % 50) : _width, 20 + (step.B % 280));
                    Place();
                    break;
                case 8 when _items.Count > 0:
                    _app.Run(() => _list.ScrollTo(index, Motion.None));
                    _app.Turn();
                    Assert.IsTrue(IsSeen(index), $"{index} is not seen after {nameof(_list.ScrollTo)}. {Describe()}");
                    break;
                case 9 when _items.Count > 0:
                    _app.Run(() => _list.ScrollPart.Offset = new PointF64(0, step.A % (_list.ScrollPart.MaxOffset.Y + 1)));
                    break;
                case 10 when _items.Count > 0:
                    // Two changes at once, and a scroll that is still on its way.
                    Wheel(step.B % 2 == 0 ? 2 : -2);
                    _app.Advance(TimeSpan.FromMilliseconds(20));
                    _items.Insert(0, Create(step.A));
                    _items.RemoveAt(_items.Count - 1);
                    break;
                default:
                    Wheel(((step.A % 9) - 4) * (1 + (step.B % 3)));
                    for (var i = 0; i < step.B % 4; i++)
                    {
                        _app.Advance(TimeSpan.FromMilliseconds(16));
                        Verify();
                    }

                    break;
            }

            _app.Turn();
            if (keeps && kept is var (key, top) && _items.Any(item => item.Key == key) && _list.ScrollPart.Offset.Y is > 0 and var offset && offset < _list.ScrollPart.MaxOffset.Y - .01)
            {
                Assert.AreEqual(top, GetTop(key), .01, $"The first row that was seen, {key}, has moved. Before: {before}\nNow: {Describe()}");
            }

            Verify();
            _app.FinishMotion();
            Verify();
            Assert.IsTrue(_list.Rows.Rows.Length <= (_height * 2 / 28 * 5 / 4) + 3, $"{_list.Rows.Rows.Length} rows for {_height}.");
        }

        public void Verify()
        {
            Follow();
            var (list, simple) = (_app.Capture(new RectF64(0, 0, _width, _height)), _app.Capture(new RectF64(200, 0, 200 + _width, _height)));
            Assert.AreEqual(list.Size, simple.Size);
            var bar = (int)Math.Ceiling(12 * _app.Window.Scale);

            // An estimated height is not the right one, so the bar is somewhere else then. And on its way it is between two pixels, which the simple list never is.
            var comparison = _isUniform && GetSeen() == _simple.Offset.Y
                ? BitmapComparison.Compare(list, simple)
                : BitmapComparison.Compare(list, simple, 0, Rect32.FromSize(list.Size.Width - bar, 0, bar, list.Size.Height));
            Assert.IsTrue(comparison.IsEqual, $"{comparison} {Describe()}");
        }

        public void Dispose() => _app.Dispose();

        /// <summary>
        /// Brings the simple list to the same row at the same place. With two threads the tick of a frame can come to the list before the frame is drawn, so it has made its rows for the place in the
        /// frame before. An app shows the right ones a frame later. In a viewport of less than one row a wheel goes further in one frame than the rows ahead of it, so here the list has to look again
        /// after the frame. With one thread the frame waits for the rows, and the list gets no help.
        /// </summary>
        private void Follow()
        {
            for (var i = 0; _items.Count > 0 && i < 5; i++)
            {
                // What the user sees moves on with each frame, also with the one that shows the simple list.
                var offset = GetSeen();
                var index = Math.Clamp(_list.Rows.FindIndex(offset), 0, _items.Count - 1);
                var below = offset - _list.Rows.GetPlace(index).Top;
                _app.Run(() =>
                {
                    _simple.Offset = new PointF64(0, GetSimpleTop(index) + below);
                    if (_hasTwoThreads)
                    {
                        LookAgain();
                    }
                });
                _app.Turn();
                if (GetSeen() == offset)
                {
                    return;
                }
            }
        }

        /// <summary>The time goes on by next to nothing, so what follows the frames runs again.</summary>
        private void LookAgain() => _app.Application.FrameClock.Tick(ApplicationInfo.GetTime(_app.Application.TimeProvider) + TimeSpan.FromTicks(++_looks));

        private double GetSeen() => _list.ScrollPart.Scroller!.GetOffsetOnWay().Y;

        private double GetSimpleTop(int index) => 4 + ((Visual)_simpleRows.UntrackedChildren[0].UntrackedChildren[0]).UntrackedChildren[index].Position.Y;

        private (int Key, double Top)? GetFirst()
        {
            var offset = GetSeen();
            var index = _items.Count == 0 ? -1 : _list.Rows.FindIndex(offset);
            return index < 0 ? null : (_items[index].Key, _list.Rows.GetPlace(index).Top - offset);
        }

        private double GetTop(int key) => _list.Rows.GetPlace(_list.IndexOf(key)).Top - GetSeen();

        private bool IsSeen(int index)
        {
            var ((top, height), offset, viewport) = (_list.Rows.GetPlace(index), _list.ScrollPart.Offset.Y, _list.ScrollPart.Viewport.Height);
            return height >= viewport ? Math.Abs(top - offset) < 5 : top >= offset - .01 && top + height <= offset + viewport + .01;
        }

        private void Wheel(double steps)
        {
            _app.Send(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = new PointF64(20, 10), Scroll = new ScrollDelta(0, steps) });

            // The look of a row under the pointer would fade while its item changes.
            _app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(410, 310) });
        }

        private void Place()
        {
            (_list.Width, _list.Height, _simple.Width, _simple.Height) = (_width, _height, _width, _height);
        }

        private Item Create(int number)
        {
            var text = new StringBuilder($"{_next}");
            for (var i = 0; !_isUniform && i < number % 9; i++)
            {
                text.Append(" word");
            }

            return new Item(_next++, text.ToString());
        }

        private string Describe()
        {
            var text = new StringBuilder($"Offset {_list.ScrollPart.Offset}, seen {GetSeen()}, max {_list.ScrollPart.MaxOffset}, viewport {_list.ScrollPart.Viewport}, simple {_simple.Offset} max {_simple.MaxOffset}; {_items.Count} items");
            foreach (var row in _list.Rows.Rows)
            {
                text.Append($" {row.Index}@{row.Position.Y}+{row.Size.Height}{(_list.Rows.IsKnown(row.Index) ? "" : "?")} '{((Item)_items[row.Index]).Text}'");
            }

            return text.ToString();
        }

        private static Visual CreateContent(State<Item> item) => new TextBlock(() => item.Value.Text);
    }

    private sealed class Canvas : Visual
    {
        public Canvas(Visual left, Visual right)
        {
            AddChild(left);
            AddChild(right);
        }

        protected override void OnArrange(ArrangeContext context)
        {
            context.Arrange(Children[0], new RectF64(0, 0, 200, context.Bounds.Height), HorizontalAlignment.Start, VerticalAlignment.Top);
            context.Arrange(Children[1], new RectF64(200, 0, 400, context.Bounds.Height), HorizontalAlignment.Start, VerticalAlignment.Top);
        }
    }

    /// <summary>What a row of the list looks like that is not selected.</summary>
    private sealed class SimpleRow : Visual
    {
        public SimpleRow(Visual content)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch;
            AddChild(content);
        }

        protected override SizeHints OnMeasure(MeasureContext context)
            => context.Measure(Children[0], context.Constraints.Deflate(context.Round(new InsetsF64(8, 3))), TextKind.Body).Inflate(context.Round(new InsetsF64(8, 3))).AtLeast(context.RoundUp(new SizeF64(0, context.Sizes.Row)));

        protected override void OnArrange(ArrangeContext context) => context.Arrange(Children[0], context.Bounds.Deflate(new InsetsF64(8, 0)), HorizontalAlignment.Stretch, VerticalAlignment.Center);
    }

    /// <summary>A row that shows nothing under the pointer, as in the simple list.</summary>
    private sealed class QuietSkin : Skin
    {
        private static readonly QuietRow s_row = new();

        public override ControlRenderer<ListRow> GetListRow(ListRow row) => s_row;
    }

    private sealed class QuietRow : TimbreListRow
    {
        protected override void DrawFace(ListRow control, DrawContext context)
        {
        }
    }
}
