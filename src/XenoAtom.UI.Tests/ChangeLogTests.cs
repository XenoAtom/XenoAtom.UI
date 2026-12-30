// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive.Inspection;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed partial class ChangeLogTests
{
    [TestMethod]
    public void AClick_IsToldFromTheInputToTheScene()
    {
        var count = new State<int>(2) { Name = "count" };
        var button = new Button("Click").Id("go").Click(() => count.Value++);
        var text = new TextBlock(() => $"Clicked {count.Value} times");
        using var app = Create(new VStack(text, button));
        app.Find("go").Hover();
        using var listening = app.Inspector.Changes.Listen();
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = app.Find("go").Bounds.Center, Button = PointerButton.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = app.Find("go").Bounds.Center, Button = PointerButton.Left });
        var (window, stack, label, click) = (Number(app, app.Window), Number(app, app.Window.Content!), Number(app, text), Number(app, button));
        var size = FormattableString.Invariant($"{text.Size.Width:0.##} × {text.Size.Height:0.##}");
        var log = WithoutTimes(app.Inspector.Changes.ToString());
        Assert.Contains($"""
              PointerReleased on Button #go [{click}]
                Button #go [{click}].IsPressed: True → False
                  Record of Window [{window}], 5 visuals
                State<Int32> "count".Value: 2 → 3
                  Measure of TextBlock [{label}], same size
            """.ReplaceLineEndings("\n"), log);
        Assert.Contains($"""
                  Measure of TextBlock [{label}], same size {size}
                    Arrange of TextBlock [{label}]
                      TextBlock [{label}].Layout: "Clicked 2 times" → "Clicked 3 times", by the arrange of [{label}]
            """.ReplaceLineEndings("\n"), log);
        Assert.Contains($"Scene {app.Window.SceneNumber} of Window [{window}]", log);
        Assert.IsGreaterThan(0, stack);
    }

    [TestMethod]
    public void VisualsThatRunAgainForTheSameReason_AreOneLine()
    {
        var write = new ChangeEntry { Number = 1, Kind = ChangeKind.Write, Subject = "List", Name = "Offset", OldValue = "0", NewValue = "40" };
        var rows = Enumerable.Range(10, 7).Select(static i => new ChangeEntry
        {
            Number = i, Cause = 1, Kind = ChangeKind.Run, Run = RunKind.Record, Subject = "Row", Target = new NodeRef(i, 0), Visuals = 4,
        }).ToArray();
        var scene = new ChangeEntry { Number = 99, Kind = ChangeKind.Scene, Subject = "Window", Target = new NodeRef(1, 0), Scene = 2 };

        Assert.AreEqual("    Record of 7 × Row, 4 visuals each: [10], [11], [12], [13], [14] … [16]", Join(rows));
        Assert.AreEqual("    Record of 4 × Row, 4 visuals each: [10], [11], [12], [13]", Join(rows[..4]));
        Assert.HasCount(3, Join(rows[..3]).Split('\n'), "A few keep their lines.");

        // A Computed can say that nothing is different for a row, and then it does not run.
        Assert.AreEqual("    Record of 7 × Row, not drawn again: [10], [11], [12], [13], [14] … [16]", Join([.. rows.Select(static row => row with { Visuals = 0 })]));
        Assert.AreEqual("    Record of Row [10], not drawn again", Join([rows[0] with { Visuals = 0 }]));

        // What is different has a line of its own, and so has a row that has caused something.
        rows[4] = rows[4] with { Id = "own" };
        Assert.HasCount(4, Join(rows).Split('\n'));
        rows[4] = rows[4] with { Id = null };
        var withEffect = Join([.. rows, rows[5] with { Number = 50, Cause = 15, Subject = "Text" }]);
        Assert.StartsWith("    Record of 5 × Row", withEffect);
        Assert.Contains("\n      Record of Text [15]", withEffect);

        string Join(ChangeEntry[] runs)
        {
            var log = ChangeWriter.Write([write, .. runs, scene]).TrimEnd().ReplaceLineEndings("\n").Split('\n');
            Assert.Contains("Offset: 0 → 40", log[1]);
            return string.Join('\n', log[2..]);
        }
    }

    [TestMethod]
    public void NobodyListens_NothingIsWritten()
    {
        using var app = Create(new Button("Go"));
        Assert.IsEmpty(app.Inspector.Changes.GetEntries());
        Assert.AreEqual("", app.Inspector.Changes.ToString());
        var first = app.Inspector.Changes.Listen();
        var second = app.Inspector.Changes.Listen();
        first.Dispose();
        first.Dispose();
        app.Find(Role.Button).Hover();
        Assert.IsNotEmpty(app.Inspector.Changes.GetEntries());
        second.Dispose();
        Assert.IsEmpty(app.Inspector.Changes.GetEntries());
        Assert.IsNull(app.Application.Changes);

        // The thread can have another listener again, and the end of the app ends the log.
        app.Inspector.Changes.Listen();
        app.Dispose();
        using var other = Create(new Button("Go"));
        using var listening = other.Inspector.Changes.Listen();
    }

    [TestMethod]
    public void Causes_AreToldForToolsAndCode()
    {
        var probe = new Probe(50, 20);
        var button = new Button("Go").Click(() => probe.Wanted = new SizeF64(60, 20));
        using var app = Create(new VStack(probe, button));
        using var listening = app.Inspector.Changes.Listen();
        app.Find(Role.Button).Press();
        app.Inspector.SetProperty(app.Inspector.GetNode(probe), "Wanted", "70, 20");
        app.Turn();
        app.Application.Dispatcher.Post(() => probe.Wanted = new SizeF64(80, 20));
        app.Turn();
        var writes = app.Inspector.Changes.GetEntries().Where(static entry => entry is { Kind: ChangeKind.Write, Name: "Wanted" }).ToArray();
        var causes = writes.Select(write => app.Inspector.Changes.GetEntries().FirstOrDefault(entry => entry.Number == write.Cause)).ToArray();
        CollectionAssert.AreEqual(new[] { "Press", "SetProperty Wanted", null }, causes.Select(static cause => cause.Name).ToArray());
        CollectionAssert.AreEqual(new[] { "50 × 20", "60 × 20", "70 × 20" }, writes.Select(static write => write.OldValue).ToArray());
        Assert.AreEqual("80 × 20", writes[^1].NewValue);
        var measure = app.Inspector.Changes.GetEntries().Last(entry => entry is { Kind: ChangeKind.Run, Run: RunKind.Measure } && entry.Cause == writes[^1].Number);
        Assert.AreEqual(("70 × 20", "80 × 20"), (measure.OldValue, measure.NewValue));
    }

    [TestMethod]
    public void EachWindow_HasItsOwnCausesAndItsTime()
    {
        var clock = new State<int>(1) { Name = "both" };
        var (left, right) = (new Probe(50, 20), new Probe(50, 20));
        using var app = Create(new VStack(left, new TextBlock(() => $"{clock.Value}")));
        var other = new Window("Other") { Content = new VStack(right, new TextBlock(() => $"{clock.Value}")) };
        app.Application.Show(other);
        app.Turn();
        app.Turn();
        using var listening = app.Inspector.Changes.Listen();
        app.Run(() =>
        {
            left.Wanted = new SizeF64(60, 20);
            right.Wanted = new SizeF64(70, 20);
            clock.Value = 2;
        });
        app.Turn();
        var scenes = app.Inspector.Changes.ToString().Split("Scene ", StringSplitOptions.RemoveEmptyEntries);
        Assert.HasCount(2, scenes);
        Assert.Contains("60 × 20", scenes[0]);
        Assert.DoesNotContain("70 × 20", scenes[0]);
        Assert.Contains("70 × 20", scenes[1]);
        Assert.DoesNotContain("60 × 20", scenes[1]);
        Assert.IsTrue(scenes.All(static scene => scene.Contains("\"both\".Value: 1 → 2", StringComparison.Ordinal) && scene.Split("Layout: \"1\" → \"2\"").Length == 2));
    }

    [TestMethod]
    [DataRow(long.MinValue)]
    [DataRow(-2L)]
    [DataRow(-1L)]
    public void ANumberBeforeTheFirst_GivesAll(long after)
    {
        var count = new State<int>(0);
        using var app = new TestApplication(() => new Window("Test") { Content = new TextBlock(() => $"{count.Value}") });
        using var listening = app.Inspector.Changes.Listen();
        count.Value++;
        app.Turn();
        Assert.IsNotEmpty(app.Inspector.Changes.GetEntries());
        Assert.HasCount(app.Inspector.Changes.GetEntries().Length, app.Inspector.Changes.GetEntries(after));
    }

    [TestMethod]
    public void AWriteThatWakesNothingNew_IsToldWithItsWindow()
    {
        var (left, right) = (new Probe(50, 20), new Probe(50, 20));
        using var app = Create(new VStack(left, new TextBlock(() => $"{right.Fill}")));
        var other = new Window("Other") { Content = new VStack(right) };
        app.Application.Show(other);
        app.Turn();
        app.Turn();
        using var listening = app.Inspector.Changes.Listen();
        app.Run(() =>
        {
            left.Wanted = new SizeF64(60, 20);
            right.Wanted = new SizeF64(70, 20);
            right.Wanted = new SizeF64(71, 20);
            right.Fill = ThemeColor.Signal;
        });
        app.Turn();
        var scenes = app.Inspector.Changes.ToString().Split("Scene ", StringSplitOptions.RemoveEmptyEntries);
        Assert.HasCount(2, scenes);
        Assert.DoesNotContain("71 × 20", scenes[0]);
        Assert.Contains("70 × 20 → 71 × 20", scenes[1]);
        Assert.IsTrue(scenes.All(static scene => scene.Contains(".Fill:", StringComparison.Ordinal)), "Both windows show it.");
    }

    [TestMethod]
    public void AWriteThatIsNotTold_ReplacesNoEntry()
    {
        // The layout writes something that nobody reads, and there is no scene after it.
        var (trigger, unread) = (new State<int>(0), new State<int>(0));
        using var app = Create(new Follower(new Probe(5, 5)) { Arranged = () => unread.Value = trigger.Value });
        using var listening = app.Inspector.Changes.Listen();
        for (var i = 1; i < 700; i++)
        {
            trigger.Value = i;
            app.Turn();
            var numbers = app.Inspector.Changes.GetEntries().Select(static entry => entry.Number).ToArray();
            CollectionAssert.AreEqual(Enumerable.Range(0, numbers.Length).Select(index => numbers[0] + index).ToArray(), numbers);
        }

        Assert.IsGreaterThan(1000, app.Inspector.Changes.GetEntries()[^1].Number);
    }

    [TestMethod]
    public void Explain_TellsOnlyWhatLedToAVisual()
    {
        var (left, right) = (new Probe(50, 20), new Probe(50, 20));
        using var app = Create(new VStack(left, right));
        using var listening = app.Inspector.Changes.Listen();
        left.Wanted = new SizeF64(60, 20);
        right.Wanted = new SizeF64(70, 20);
        app.Turn();
        var entries = app.Inspector.Changes.Explain(app.Inspector.GetNode(left));
        Assert.IsTrue(entries.Any(static entry => entry is { Kind: ChangeKind.Write, NewValue: "60 × 20" }));
        Assert.IsFalse(entries.Any(static entry => entry is { Kind: ChangeKind.Write, NewValue: "70 × 20" }));
    }

    [TestMethod]
    public void ALayoutThatRepeats_IsTold()
    {
        var probe = new Probe(10, 10);
        var follower = new Follower(probe);
        using var app = Create(new VStack(follower, probe));
        using var listening = app.Inspector.Changes.Listen();
        probe.Wanted = new SizeF64(10, 30);
        app.Turn();
        var again = app.Inspector.Changes.GetEntries().Where(static entry => entry.IsRepeat).ToArray();
        Assert.IsTrue(again.Any(entry => entry.Target == app.Inspector.GetNode(follower) && entry.Run == RunKind.Measure));
        var write = app.Inspector.Changes.GetEntries().Single(entry => entry.Number == again[0].Cause);
        Assert.AreEqual((ChangeKind.Write, "Size", RunKind.Arrange), (write.Kind, write.Name, write.Writer));
        Assert.Contains("Again: Measure of Follower", app.Inspector.Changes.ToString());
    }

    [TestMethod]
    public void TheLog_KeepsTheLastEntries()
    {
        var probe = new Probe(50, 20);
        using var app = Create(probe);
        using var listening = app.Inspector.Changes.Listen();
        for (var i = 0; i < 700; i++)
        {
            probe.Fill = probe.Fill == ThemeColor.Accent ? ThemeColor.Ink : ThemeColor.Accent;
            app.Turn();
        }

        var entries = app.Inspector.Changes.GetEntries();
        Assert.HasCount(1000, entries);
        CollectionAssert.AreEqual(Enumerable.Range(0, 1000).Select(i => entries[0].Number + i).ToArray(), entries.Select(static entry => entry.Number).ToArray());
        Assert.HasCount(10, app.Inspector.Changes.GetEntries(entries[^11].Number));
        Assert.IsEmpty(app.Inspector.Changes.GetEntries(entries[^1].Number));
        Assert.IsNotEmpty(app.Inspector.Changes.ToString());
    }

    [TestMethod]
    [DoNotParallelize]
    public void Hover_AllocatesNothing()
    {
        using var app = Create(new VStack(new Button("Go"), new Button("Other")));
        var place = app.Find(Role.Button, "Go").Bounds.Center;
        using var listening = app.Inspector.Changes.Listen();
        Assert.AreEqual(0, app.Allocations(() =>
        {
            app.MovePointer(place);
            app.LeavePointer();
        }));
        Assert.IsNotEmpty(app.Inspector.Changes.GetEntries());
    }

    [TestMethod]
    public void AFailedHandler_IsNotTheCauseOfWhatComesLater()
    {
        var count = new State<int>(1) { Name = "count" };
        using var app = Create(new VStack(new TextBlock(() => $"{count.Value}"), new Button("Go").Id("go").Click(static () => throw new InvalidOperationException("Failed"))));
        using var listening = app.Inspector.Changes.Listen();
        var place = app.Find("go").Bounds.Center;
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = place, Button = PointerButton.Left });
        Assert.ThrowsExactly<InvalidOperationException>(() => app.Window.HandleInput(app.Window.View!, new InputEvent
        {
            Kind = InputEventKind.PointerReleased, Position = place, Button = PointerButton.Left, Target = Number(app, app.Find<Button>(static _ => true).Visual),
        }));

        // The next message of the same turn.
        count.Value = 5;
        app.Turn();
        var log = app.Inspector.Changes.ToString().ReplaceLineEndings("\n");
        Assert.Contains("\n  State<Int32> \"count\".Value: 1 → 5", log, log);
    }

    [TestMethod]
    public void Functions_HaveTheirPlace()
    {
        var count = new State<int>(1);
        var twice = new Computed<int>(() => count.Value * 2);
        using var app = Create(new Button("Go").Width(new Computed<double>(() => twice.Value)));
        app.Turn();
        var origin = app.Inspector.GetDetails(app.Inspector.GetNode(app.Window.Content!))!.Properties.Single(static property => property.Name == "Width").Origin!;
        Assert.Contains("function in ChangeLogTests.cs:", origin.ToString());
        Assert.Contains("State<Int32>", origin.ToString());
    }

    internal static string WithoutTimes(string log) => System.Text.RegularExpressions.Regex.Replace(log, @", [\d.]+ ms after the first change", "");

    private static int Number(TestApplication app, Visual visual) => app.Inspector.GetNode(visual).Number;

    private static TestApplication Create(Visual content) => new(() => new Window("Test") { Width = 400, Height = 200, Content = content });

    private sealed class Follower(Visual other) : Visual
    {
        public Action? Arranged { get; init; }

        protected override void OnArrange(Rendering.ArrangeContext context) => Arranged?.Invoke();

        protected override SizeHints OnMeasure(Rendering.MeasureContext context) => new(new SizeF64(10, other.Size.Height));
    }
}
