// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A program that shows 100,000 services of a computer, 50 of them with a value that never rests.</summary>
[TestClass]
public sealed class ServicesTests
{
    private const int Count = 100_000;
    private const int LiveCount = 50;
    private readonly LiveState<double>[] _loads = [.. Enumerable.Range(0, LiveCount).Select(static _ => new LiveState<double>(0))];
    private int _step;

    [TestMethod]
    [DoNotParallelize]
    public void LiveValues_CostOneUpdateForEachFrame_AlsoWhileSomebodyScrolls()
    {
        var grid = Create();
        using var app = Show(grid);
        Write(app, 300);
        var seen = grid.Rows.Rows.ToArray().Count(static row => row.Bind.Index.Peek() < LiveCount);
        var work = app.CountWork(() => Write(app, 1000));
        Assert.AreEqual((60, 60), (work.Scenes, work.Frames), $"{work}");
        Assert.AreEqual(0, work.Arranged, $"{work}");
        Assert.IsLessThanOrEqualTo(60 * seen, work.RecordedGroups, $"Only the rows of the values draw again: {work}");
        Assert.AreEqual(0, app.Allocations(() => Write(app, 100)));

        // Each row, text and number of the way has been there.
        for (var i = 0; i < 20; i++)
        {
            Scroll();
        }

        Assert.AreEqual(0, app.Allocations(Scroll));

        // The way there and back takes fewer scenes than those after which the window forgets the memory of a picture that it has not needed.
        void Scroll()
        {
            for (var i = 0; i < 20; i++)
            {
                app.Send(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = new PointF64(200, 200), Scroll = new ScrollDelta(0, i < 10 ? 1 : -1) });
                Write(app, 17);
            }
        }
    }

    [TestMethod]
    public void AfterASortAndAPage_AnActionReachesTheServiceWithTheKeyboard()
    {
        var activated = new List<int>();
        var grid = Create();
        grid.OnActivated(e => activated.Add(e.Value.Key));
        using var app = Show(grid);
        FindRow(7).Click();
        Assert.AreEqual(7, GetCurrent());

        // The numbers go down, so the first services come to the end.
        app.Find(Role.ColumnHeader, "Number").Click();
        app.Find(Role.ColumnHeader, "Number").Click();
        app.WaitUntil(() => !grid.IsArranging);
        Assert.AreEqual((7, Count - 8), (GetCurrent(), grid.CurrentIndex));
        app.PressKey(Key.Enter);
        app.PressKey(Key.PageUp);
        var current = GetCurrent();
        Assert.IsGreaterThan(7, current);
        app.PressKey(Key.Enter);

        // A tool has found the row at its old place. The row that has its visual then is another one.
        var row = FindRow(current);
        app.Run(() => grid.Sorts.Clear());
        app.Turn();
        Assert.AreEqual((current, current), (GetCurrent(), grid.CurrentIndex));
        app.PressKey(Key.Enter);
        row.Press();
        CollectionAssert.AreEqual(new[] { 7, current, current, current }, activated);

        TestNode FindRow(int key) => app.FindAll(Role.Row).Single(row => row.Name?.StartsWith($"Service {key},", StringComparison.Ordinal) == true);

        int GetCurrent() => grid.TryGetCurrent(out var service) ? service.Key : -1;
    }

    private static TestApplication Show(DataGrid<Service, int> grid)
        => new(() => new Window("Services") { Width = 700, Height = 600, Content = grid }, new TestOptions { Culture = CultureInfo.InvariantCulture });

    private DataGrid<Service, int> Create()
    {
        var items = new BindableList<Service>(Enumerable.Range(0, Count).Select(i => new Service(i, $"Service {i}", i < LiveCount ? _loads[i] : null)));
        return new DataGrid<Service, int>(items, static item => item.Key)
        {
            Name = "Services",
            ItemText = static item => item.Name,
            Columns =
            {
                new TextColumn<Service>("Name", static item => item.Name) { Width = Track.Share(1) },
                new NumberColumn<Service, int>("Number", static item => item.Key) { Width = Track.Fixed(100) },
                new NumberColumn<Service, double>("Load", static item => item.Load?.Value ?? 0) { Unit = "%", Format = "00.0", Width = Track.Fixed(100) },
                new LampColumn<Service>("State", static item => item.Load is null ? LampState.Off : LampState.Ok, static item => item.Load is null ? "Stopped" : "Running") { Width = Track.Fixed(100) },
            },
        };
    }

    /// <summary>Another thread writes all values, once for each millisecond.</summary>
    private void Write(TestApplication app, int milliseconds)
    {
        for (var i = 0; i < milliseconds; i++)
        {
            _step++;
            for (var j = 0; j < LiveCount; j++)
            {
                _loads[j].Set((_step * (j + 1) % 1000) / 10.0);
            }

            app.Advance(TimeSpan.FromMilliseconds(1));
        }
    }

    private sealed record Service(int Key, string Name, LiveState<double>? Load);
}
