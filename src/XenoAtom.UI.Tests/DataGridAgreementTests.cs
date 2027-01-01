// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A grid that was used for a while looks the same as a new one with the same items and columns: its rows, strips and titles are used again for others.</summary>
[TestClass]
public sealed partial class DataGridAgreementTests
{
    private const int ActionsPerLife = 30;

    public static IEnumerable<object[]> Seeds
    {
        get
        {
            var (actions, first) = RandomTests.Settings;
            return Enumerable.Range(first * 10_000, Math.Max(16, actions / ActionsPerLife / 8)).Select(static seed => new object[] { seed });
        }
    }

    [TestMethod]
    [DynamicData(nameof(Seeds))]
    public void RandomActions_ShowWhatANewGridShows(int seed)
    {
        var random = new Random(seed);
        var steps = Enumerable.Range(0, ActionsPerLife).Select(_ => new Step(random.Next(17), random.Next(), random.Next())).ToList();
        if (Play(steps, seed) is not { } reason)
        {
            return;
        }

        for (var count = steps.Count / 2; count > 0; count /= 2)
        {
            for (var i = steps.Count - count; i >= 0; i -= count)
            {
                var fewer = steps.Where((_, index) => index < i || index >= i + count).ToList();
                if (Play(fewer, seed) is { } next)
                {
                    (steps, reason) = (fewer, next);
                }
            }
        }

        Assert.Fail($"Seed {seed}:\n{string.Join('\n', steps)}\n{reason}");
    }

    private static string? Play(List<Step> steps, int seed)
    {
        try
        {
            using var stage = new Stage(seed);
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

    private sealed record Item(int Key, string Name, double Memory, LampState Lamp, bool IsOn);

    private sealed class Stage : IDisposable
    {
        private readonly BindableList<Item> _items = [];
        private readonly DataGrid<Item, int> _grid;
        private readonly Canvas _canvas;
        private readonly TestApplication _app;
        private readonly double _scale;
        private readonly bool _hasGroups;
        private SizeF64 _size = new(320, 220);
        private FlowDirection _direction;
        private int _next;

        public Stage(int seed)
        {
            (_scale, _hasGroups) = (seed % 3 == 2 ? 1.5 : 1, seed % 5 == 4);
            _items.AddRange(Enumerable.Range(0, seed % 4 == 0 ? 5 : 60).Select(Create));
            _grid = CreateGrid(_items);
            _canvas = new Canvas(_grid);
            Place();
            _app = new TestApplication(() => new Window("Test") { Width = 1300, Height = 400, Content = _canvas }, new TestOptions { Culture = CultureInfo.InvariantCulture, Scale = _scale });
        }

        public void Dispose() => _app.Dispose();

        public void Do(Step step)
        {
            var (a, b, count) = (step.A, step.B, _items.Count);
            var column = _grid.Columns[a % _grid.Columns.Count];
            switch (step.Kind)
            {
                case 0:
                    _app.Run(() => _items.Insert(a % (count + 1), Create(b)));
                    break;
                case 1 when count > 0:
                    _app.Run(() => _items.RemoveAt(a % count));
                    break;
                case 2 when count > 0:
                    _app.Run(() => _items[a % count] = _items[a % count] with { Memory = b % 100, Lamp = (LampState)(b % 4) });
                    break;
                case 3 when count > 0:
                    _app.Run(() => _items.Move(a % count, b % count));
                    break;
                case 4:
                    _app.Run(() => Columns.Sort(column, adds: b % 3 == 0));
                    break;
                case 5:
                    _app.Run(() => Columns.Resize(column, b % 300));
                    break;
                case 6:
                    _app.Run(() => Columns.Move(column, b % 7 == 0 ? null : _grid.Columns[b % _grid.Columns.Count]));
                    break;
                case 7:
                    _app.Run(() => column.IsVisible = !column.IsVisible);
                    break;
                case 8:
                    _app.Run(() => (_grid.FrozenColumns, _grid.FrozenColumnsAtEnd) = (a % 4, b % 3));
                    break;
                case 9:
                    _app.Run(() => _grid.ShowsFilters = !_grid.ShowsFilters);
                    break;
                case 10:
                    _app.Run(() => _grid.Columns.First(static item => item.Name == "Name").Filter = (b % 3) switch { 0 => "", 1 => "1", _ => "item" });
                    break;
                case 11:
                    _size = new SizeF64(120 + (a % 500), 60 + (b % 300));
                    _app.Run(Place);
                    break;
                case 12:
                    _direction = (FlowDirection)(a % 2);
                    _app.Run(() => _grid.FlowDirection = _direction);
                    break;
                case 13 when count > 0:
                    _app.Run(() => _grid.Selection.Set(_items[a % count].Key));
                    break;
                case 14:
                    _app.Run(() => column.Priority = b % 3);
                    break;
                default:
                    var max = _grid.ScrollPart.MaxOffset;
                    _app.Run(() => _grid.ScrollPart.ScrollTo(new PointF64(Math.Floor(max.X * (a % 11) / 10), Math.Floor(max.Y * (b % 11) / 10)), Motion.None));
                    break;
            }

            _app.Turn();
            if (step.Kind == 2)
            {
                // A bar goes evenly to another value of its item. In all other cases it must be there at once, also in a row that another item had.
                _app.FinishMotion();
            }

            Verify(step);
        }

        private GridColumns Columns => ((IDataGrid)_grid).Columns;

        private void Verify(Step step)
        {
            var other = CreateGrid(_items);
            other.Columns.Clear();
            other.Columns.AddRange(_grid.Columns.Select(Copy));
            other.Sorts.AddRange(_grid.Sorts.Select(sort => new DataGridSort(other.Columns.Single(item => item.Name == sort.Column.Name), sort.IsDescending)));
            (other.FrozenColumns, other.FrozenColumnsAtEnd, other.ShowsFilters) = (_grid.FrozenColumns, _grid.FrozenColumnsAtEnd, _grid.ShowsFilters);
            foreach (var key in _grid.Selection.Keys)
            {
                other.Selection.Add(key);
            }

            (other.Width, other.Height, other.FlowDirection) = (_size.Width, _size.Height, _direction);
            _app.Run(() => _canvas.SetOther(other));
            _app.Turn();
            _app.Run(() => other.ScrollPart.ScrollTo(_grid.ScrollPart.Offset, Motion.None));
            _app.Turn();
            Assert.AreEqual(_grid.ScrollPart.Offset, other.ScrollPart.Offset, $"after {step}");
            var one = Capture();

            // Both at the same place: a text further to the right can be rounded in another way.
            _app.Run(() => _canvas.IsSwapped = true);
            _app.Turn();
            var comparison = BitmapComparison.Compare(one, Capture());
            _app.Run(() => _canvas.IsSwapped = false);
            _app.Turn();
            Assert.IsTrue(comparison.IsEqual, $"{comparison} after {step} at {_grid.ScrollPart.Offset} of {_grid.ScrollPart.MaxOffset}, {_grid.Rows.Rows.Length} rows, columns {string.Join(", ", _grid.Columns.Select(static item => $"{item.Name} {item.Width} {item.IsVisible}"))}");
        }

        private static DataGridColumn<Item> Copy(DataGridColumn<Item> column)
        {
            var copy = CreateColumns().Single(item => item.Name == column.Name);
            (copy.Width, copy.IsVisible, copy.Priority, copy.Filter) = (column.Width, column.IsVisible, column.Priority, column.Filter);
            return copy;
        }

        private DataGrid<Item, int> CreateGrid(BindableList<Item> items)
        {
            var grid = new DataGrid<Item, int>(items, static item => item.Key) { ItemGroup = _hasGroups ? static item => $"Group {item.Key % 5}" : null };
            grid.Columns.AddRange(CreateColumns());
            return grid;
        }

        // A column with the width of its content keeps the widest one that was seen, so there is none here.
        private static DataGridColumn<Item>[] CreateColumns() =>
        [
            new TextColumn<Item>("Name", static item => item.Name) { Width = Track.Share(1) },
            new LampColumn<Item>("State", static item => item.Lamp, static item => item.Lamp.ToString()) { Width = Track.Fixed(90) },
            new NumberColumn<Item, double>("Memory", static item => item.Memory) { Width = Track.Fixed(80), Format = "0.0", Unit = "MiB" },
            new CheckColumn<Item>("On", static item => item.IsOn) { Width = Track.Fixed(60), Write = static (_, _) => { } },
            new VisualColumn<Item>("Bar", static item => new ProgressBar().Value(() => item.Value.Memory / 100), static _ => "") { Width = Track.Share(2) },
        ];

        private Bitmap Capture() => _app.Capture(RectF64.FromSize(0, 0, _size.Width, _size.Height));

        private void Place() => (_grid.Width, _grid.Height) = (_size.Width, _size.Height);

        private Item Create(int number) => new(_next, $"item {_next++}", number % 100, (LampState)(number % 4), number % 2 == 0);
    }

    /// <summary>The grid that is used, and the new one beside it.</summary>
    private sealed partial class Canvas : Visual
    {
        private const double Left = 640;
        private Visual? _other;

        public Canvas(Visual grid) => AddChild(grid);

        [Bindable]
        public partial bool IsSwapped { get; set; }

        public void SetOther(Visual other)
        {
            if (_other is { } old)
            {
                RemoveChild(old);
            }

            AddChild(_other = other);
        }

        protected override void OnArrange(ArrangeContext context)
        {
            var isOther = IsSwapped;
            foreach (var child in Children)
            {
                context.Arrange(child, RectF64.FromSize(isOther ? Left : 0, 0, child.Width, child.Height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
                isOther = !isOther;
            }
        }
    }
}
