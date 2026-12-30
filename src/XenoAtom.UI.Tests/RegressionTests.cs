// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Faults that a review has found.</summary>
[TestClass]
public sealed class RegressionTests
{
    private static TestApplication Show(Visual content, double scale = 1) =>
        new(() => new Window("Review") { Content = content, Width = 200, Height = 100 }, scale);

    private sealed class UnboundedParent(Visual child) : Panel(child)
    {
        protected override SizeHints OnMeasure(MeasureContext context) => context.Measure(Children[0], LayoutConstraints.Unbounded);
        protected override void OnArrange(ArrangeContext context) => context.Arrange(Children[0], RectF64.FromSize(0, 0, 5, 20));
    }

    private sealed class CorrectingWide(State<int> wanted) : Visual
    {
        protected override SizeHints OnMeasure(MeasureContext context)
        {
            if (context.Constraints.MaxWidth < 100)
                return new(new SizeF64(5, 20));
            var width = wanted.Value;
            if (width == 100) wanted.Value = 110;
            return new(new SizeF64(width, 10));
        }
    }

    [TestMethod]
    public void CorrectedValueInAMeasure_ReachesTheParent()
    {
        var wanted = new State<int>(100) { IsCorrected = true };
        var panel = new UnboundedParent(new CorrectingWide(wanted));
        using var app = Show(panel);
        var first = panel.Size.Width;
        wanted.Value = 130;
        app.Turn();
        Assert.AreEqual((110d, 130d), (first, panel.Size.Width));
    }

    [TestMethod]
    public void TextKindThatComesBack_ReachesTheTextInAPanel()
    {
        var text = new TextBlock("words");
        var button = new Button(new ZStack(text));
        using var app = Show(button);
        var before = app.Capture();
        button.Kind = ButtonKind.Primary;
        app.Turn();
        button.Kind = default;
        app.Turn();
        Assert.AreEqual((TextKind.Label, true), (text.InheritedText, app.Capture().Pixels.SequenceEqual(before.Pixels)));
    }

    [TestMethod]
    public void TextFromRightToLeft_IsInANarrowerWindow()
    {
        static TextBlock Create() => new TextBlock("שלום") { HorizontalAlignment = HorizontalAlignment.Stretch };
        var text = Create();
        using var app = Show(text);
        app.Resize(new SizeF64(100, 100));
        var after = app.Capture();
        var left = text.Shown!.Lines[0].Left;
        app.Dispose();
        var fresh = Create();
        using var other = new TestApplication(() => new Window("Review") { Content = fresh, Width = 100, Height = 100 });
        Assert.AreEqual((fresh.Shown!.Lines[0].Left, true), (left, after.Pixels.SequenceEqual(other.Capture().Pixels)));
    }

    [TestMethod]
    public void TextFromRightToLeft_IsMovedOnce()
    {
        var text = new TextBlock("שלום") { HorizontalAlignment = HorizontalAlignment.Stretch, FlowDirection = FlowDirection.RightToLeft };
        using var app = Show(text);
        var line = text.Shown!.Lines[0];
        Assert.AreEqual(0, line.Left, "The whole line is moved to the right edge, once.");
    }

    [TestMethod]
    public void HiddenInTheFrame_LosesTheKeyboard()
    {
        var items = new BindableList<bool>([true]);
        var button = new Button("Go");
        var clicks = 0;
        button.Clicked += (_, _) => clicks++;
        using var app = Show(new ForEach<bool, int>(items, static _ => 1, item => button.IsVisible(() => item.Value)));
        Assert.IsTrue(button.Focus());
        items[0] = false;
        app.Turn();
        Assert.IsFalse(button.IsVisible);
        var focused = button.IsFocused;
        app.PressKey(Key.Enter);
        Assert.AreEqual((false, 0), (focused, clicks));
    }

    private sealed class Refocus : Visual
    {
        protected internal override bool IsFocusable => true;
        protected internal override void OnFocusLost() => Focus();
    }

    [TestMethod]
    public void LeavingVisual_CannotTakeTheKeyboardAgain()
    {
        var first = new Refocus();
        var flag = new State<bool>(true);
        using var app = Show(new If(flag, () => first));
        Assert.IsTrue(first.Focus());
        flag.Value = false;
        app.Turn();
        Assert.IsNull(app.Window.FocusedVisual);
    }

    private sealed class Callback : Visual
    {
        public Action? Leaving { get; set; }
        public Action? Entering { get; set; }
        protected override void OnDetached() => Leaving?.Invoke();
        protected override void OnAttached() => Entering?.Invoke();
    }

    [TestMethod]
    public void FailedOnDetached_LeavesATreeThatWorks()
    {
        var first = new Callback();
        var next = new Probe(2, 2);
        var flag = new State<int>(0);
        var slot = new ComputedVisual(() => flag.Value == 0 ? first : next);
        using var app = Show(slot);
        var errors = new List<Exception>();
        app.Application.Failed += errors.Add;
        first.Leaving = () => throw new NotSupportedException();
        flag.Value = 1;
        app.Turn();
        first.Leaving = null;
        flag.Value = 2;
        app.Turn();
        Assert.AreEqual((1, true), (errors.Count, next.Window == app.Window), string.Join(" ", errors.Select(e => e.Message)));
    }

    [TestMethod]
    public void FailedOnAttached_LeavesRowsThatWork()
    {
        var first = new Callback { Entering = () => throw new NotSupportedException() };
        var next = new Probe(1, 1);
        var panel = new VStack();
        var items = new BindableList<int>();
        var rows = new ForEach<int, int>(items, static i => i, i => i.Value == 1 ? first : next, panel);
        using var app = Show(rows);
        var errors = new List<Exception>();
        app.Application.Failed += errors.Add;
        items.Add(1);
        items.Add(2);
        app.Turn();
        Assert.AreEqual((1, 2, panel, app.Window), (errors.Count, panel.Children.Length, next.Parent, next.Window), $"The rows are there, and the app hears of the error. {next.Parent} {string.Join(" ", errors.Select(e => e.Message))}");
    }

    [TestMethod]
    public void OnAttached_CannotTakeAnotherRow()
    {
        var first = new Callback();
        var second = new Probe(2, 2);
        var other = new VStack();
        first.Entering = () => other.Add(second);
        var panel = new VStack();
        var items = new BindableList<int>();
        var rows = new ForEach<int, int>(items, static i => i, i => i.Value == 1 ? first : second, panel);
        using var app = Show(new VStack(other, rows));
        var failures = new List<Exception>();
        app.Application.Failed += failures.Add;
        items.Add(1);
        items.Add(2);
        app.Turn();
        Assert.IsFalse(other.Children.Length > 0 && panel.Children.Length == 2, string.Join(" ", failures.Select(e => e.Message)));
    }

    [TestMethod]
    public void OnDetached_CanRemoveASibling()
    {
        var earlier = new Probe(1, 1);
        var later = new Probe(2, 2);
        var middle = new Callback();
        var panel = new VStack(earlier, middle, later);
        using var app = Show(panel);
        middle.Leaving = () => panel.Remove(earlier);
        panel.Remove(middle);
        middle.Leaving = null;
        var remaining = panel.Children[0];
        Assert.AreSame(later, remaining);
    }

    [TestMethod]
    public void OnAttached_CanAddASibling()
    {
        var first = new Callback();
        var panel = new VStack(first);
        var count = 0;
        var next = new Callback { Entering = () => count++ };
        first.Entering = () => panel.Add(next);
        using var app = Show(panel);
        Assert.AreEqual(1, count);
    }

    private sealed class Mutator(State<bool> add, Visual extra) : Panel
    {
        protected override void OnRender(DrawContext context)
        {
            if (add.Value) Add(extra);
        }
    }

    [TestMethod]
    public void AddWhileDrawing_ThrowsAndChangesNothing()
    {
        var add = new State<bool>(false);
        var extra = new Probe(1, 1);
        var panel = new Mutator(add, extra);
        using var app = Show(panel);
        var errors = new List<Exception>();
        app.Application.Failed += errors.Add;
        add.Value = true;
        app.Turn();
        Assert.AreEqual((1, 0, true), (errors.Count, panel.Children.Length, extra.Parent is null));
    }

    private sealed class ThrowingDraw(State<bool> fail) : Visual
    {
        protected override void OnRender(DrawContext context)
        {
            if (fail.Value) throw new NotSupportedException();
        }
    }

    [TestMethod]
    public void FailureInAClip_LeavesTheOthersToThePointer()
    {
        var fail = new State<bool>(false);
        var clipped = new ZStack(new ThrowingDraw(fail)) { Width = 15, Height = 30, ClipToBounds = true };
        for (var i = 0; i < 24; ++i) clipped.Add(new Probe(1, 1));
        var button = new Button("Go");
        using var app = Show(new HStack(clipped, button));
        Assert.IsTrue(clipped.StartsGroup);
        var point = new PointF64(25, 10);
        app.MovePointer(point);
        Assert.IsTrue(button.IsHovered);
        var errors = new List<Exception>();
        app.Application.Failed += errors.Add;
        fail.Value = true;
        app.Turn();
        button.Kind = ButtonKind.Primary;
        app.Turn();
        Assert.HasCount(1, errors);
        Assert.AreEqual(button.Number, app.Window.View!.Scenes.Front.HitTest(point));
    }

    private sealed class ManyQueries(Visual child, State<bool> changed) : Panel(child)
    {
        protected override SizeHints OnMeasure(MeasureContext context)
        {
            if (changed.Value)
                return context.Measure(Children[0], new LayoutConstraints(80, 100));
            for (var i = 1; i < 16; i++)
                context.Measure(Children[0], new LayoutConstraints(i, 100));
            return context.Measure(Children[0], new LayoutConstraints(16, 100));
        }
        protected override void OnArrange(ArrangeContext context) => context.Arrange(Children[0], RectF64.FromSize(0, 0, 16, 100));
    }

    private sealed class Fanout(Visual child) : Panel(child)
    {
        protected override SizeHints OnMeasure(MeasureContext context)
        {
            if (context.Constraints.MaxWidth >= 80)
            {
                for (var i = 81; i < 96; i++)
                    context.Measure(Children[0], new LayoutConstraints(i, 100));
            }
            return context.Measure(Children[0], context.Constraints);
        }
    }

    [TestMethod]
    public void QuestionsFromBefore_LeaveRoomForNewOnes()
    {
        using (var fresh = Show(new ManyQueries(new Fanout(new Probe(100, 10)), new State<bool>(true))))
            Assert.AreEqual(100d, fresh.Window.Content!.Size.Width);
        var changed = new State<bool>(false);
        var leaf = new Probe(100, 10);
        var root = new ManyQueries(new Fanout(leaf), changed);
        using var app = Show(root);
        changed.Value = true;
        app.Turn();
        Assert.AreEqual(100d, root.Size.Width);
    }

    [TestMethod]
    public void MaximumOfAStructure_EndsOnAPixel()
    {
        var child = new Probe(90, 20);
        var wrapper = new If(true, () => child) { MaxWidth = 31.25 };
        var adjacent = new Probe(20, 20);
        using var app = Show(new HStack(wrapper, adjacent));
        Assert.AreEqual((32d, 32d, 32d), (child.Size.Width, wrapper.Size.Width, adjacent.Position.X));
    }

    [TestMethod]
    [DoNotParallelize] // Its memory comes from a pool that all tests share.
    public void TextWithSeveralQuestions_AllocatesNothing()
    {
        var value = new State<double>(1);
        var text = new TextBlock(() => $"{value.Value:F1} MiB of {128} files out of a huge directory");
        var grid = new Grid().Columns(Track.Auto.Max(160)).Cell(0, 0, text);
        using var app = Show(new HStack(grid, new Probe(130, 10)));
        var layout = text.Shown;
        var bytes = app.Allocations(() => {
            value.Value += .001;
            app.Turn();
        });
        Assert.AreEqual(0L, bytes, $"width {text.Size.Width}, same layout {ReferenceEquals(layout, text.Shown)}");
    }

    [TestMethod]
    public void HighButton_StandsOnTheLineOfTheTexts()
    {
        var first = new TextBlock("same");
        var second = new TextBlock("same") { Kind = TextKind.Label };
        using var app = Show(new HStack(new Button(first) { Height = 50 }, second));
        Assert.AreEqual(first.GetPositionInWindow().Y, second.GetPositionInWindow().Y);
    }

    [TestMethod]
    public void VisualOverALimitedShare_GetsItsNaturalSize()
    {
        var child = new Probe(100, 15) { Shrink = 1 };
        var grid = new Grid { HorizontalAlignment = HorizontalAlignment.Start }.Columns(Track.Share(1).Max(10), Track.Share(1)).Cell(0, 0, 1, 2, child);
        using var app = Show(grid);
        Assert.AreEqual(100d, child.Size.Width);
    }

    [TestMethod]
    public void TextKindAndWidthInOneFrame_EndAsANewWindow()
    {
        static TextBlock Make(int i) => new TextBlock
        {
            Kind = new[] { TextKind.Body, TextKind.Title, TextKind.Overline, TextKind.Headline }[i % 4],
            Text = new[] { "some words that cover the width", "one", "two\nmore", "a rather longer text than the rest", "" }[i % 5]
        };
        static HStack Wrap(TextBlock t, int i) => new HStack(t, new Probe(30, 10)) { Width = 60 + (i % 7) * 17 };
        var text = Make(0);
        var row = Wrap(text, 0);
        var states = new List<(SizeF64, string, int, byte[])>();
        using (var app = Show(row, 1.25))
        {
            for (var i = 0; i < 140; ++i)
            {
                var wanted = Make(i);
                (text.Kind, text.Text, row.Width) = (wanted.Kind, wanted.Text, 60 + (i % 7) * 17);
                app.Turn();
                states.Add((text.Size, text.Shown!.Text.ToString(), text.Shown.Lines.Length, app.Capture().Pixels.ToArray()));
            }
        }
        for (var i = 0; i < states.Count; ++i)
        {
            var fresh = Make(i);
            using var app = Show(Wrap(fresh, i), 1.25);
            var (size, written, lines, picture) = states[i];
            Assert.AreEqual((fresh.Size, fresh.Shown!.Text.ToString(), fresh.Shown.Lines.Length, true),
                (size, written, lines, app.Capture().Pixels.SequenceEqual(picture)), $"step {i}");
        }
    }

    [TestMethod]
    public void GroupsWithClipsAndDirections_EndAsANewWindow()
    {
        static (ZStack, Button, VStack, HStack) Create()
        {
            var child = new Button("Click") { MinWidth = 100 };
            var group = new ZStack(child) { Width = 60, Height = 30 };
            var parent = new VStack(group) { Width = 90, Height = 40 };
            var outer = new HStack(new Probe(20, 10), parent, new Button("ok"));
            return (group, child, parent, outer);
        }

        static void Set(ZStack group, VStack parent, HStack outer, int i)
        {
            var count = new[] { 19, 22, 23, 24, 25, 30, 20 }[i % 7];
            while (group.Children.Length < count) group.Add(new Probe(0, 0));
            while (group.Children.Length > count) group.Remove(group.Children[^1]);
            parent.IsVisible = (i % 3) != 0;
            group.ClipToBounds = (i & 1) != 0;
            parent.ClipToBounds = (i & 2) != 0;
            outer.FlowDirection = (i & 4) == 0 ? FlowDirection.LeftToRight : FlowDirection.RightToLeft;
            parent.Margin = new InsetsF64(i % 5, i % 4);
        }

        static string Hits(TestApplication app, Button child)
        {
            var scene = app.Window.View!.Scenes.Front;
            return string.Concat(Enumerable.Range(0, 200).Where(i => scene.HitTest(new PointF64(i, 20)) == child.Number).Select(i => $"{i},"));
        }

        var (group, child, parent, outer) = Create();
        var states = new List<(byte[], string)>();
        using (var app = Show(outer, 1.25))
        {
            for (var i = 0; i < 105; i++)
            {
                Set(group, parent, outer, i);
                app.Turn();
                states.Add((app.Capture().Pixels.ToArray(), Hits(app, child)));
            }
        }
        for (var i = 0; i < states.Count; ++i)
        {
            var (g, c, p, o) = Create();
            Set(g, p, o, i);
            using var app = Show(o, 1.25);
            var (picture, hits) = states[i];
            Assert.AreEqual((true, Hits(app, c)), (app.Capture().Pixels.SequenceEqual(picture), hits), $"step {i}");
        }
    }

    [TestMethod]
    public void FixedSize_WinsOverTheRoom()
    {
        var (probe, high) = (new Probe(10, 10) { Width = 80 }, new Probe(10, 10) { Height = 300, MaxHeight = 150 });
        using var app = new TestApplication(() => new Window("Test") { Width = 20, Height = 100, Content = new ZStack(probe, high) });
        Assert.AreEqual(new SizeF64(80, 10), probe.Size);
        Assert.AreEqual(new SizeF64(10, 150), high.Size);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(1.75)]
    public void MaximumOfAStructure_WinsOverItsContent(double scale)
    {
        var (wide, small) = (new If(true, static () => new Probe(100, 10)) { MaxWidth = 50 }, new If(true, static () => new Probe(10, 10) { MinWidth = 60 }) { MaxWidth = 40 });
        using var app = Show(new VStack(wide, small), scale);
        Assert.AreEqual(Math.Ceiling(50 * scale), wide.Size.Width * scale, 1e-6);
        Assert.AreEqual(Math.Ceiling(40 * scale), small.Size.Width * scale, 1e-6);
    }

    [TestMethod]
    public void HiddenBeforeTheFrame_GetsNoKeyAndNoClick()
    {
        var clicks = 0;
        var button = new Button("Go").Click(() => clicks++);
        using var app = Show(button);
        Assert.IsTrue(button.Focus());
        button.IsVisible = false;
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Enter });
        Assert.AreEqual(0, clicks);

        button.IsVisible = true;
        app.Turn();
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = new PointF64(10, 10), Button = PointerButton.Left });
        Assert.IsTrue(button.IsPressed);
        button.IsVisible = false;
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = new PointF64(10, 10), Button = PointerButton.Left });
        Assert.AreEqual(0, clicks);
    }

    [TestMethod]
    public void ButtonThatIsTooLong_KeepsItsWidthInAWrapStack()
    {
        var button = new Button("Very long button text that does not shrink");
        var text = new TextBlock("Very long text that gets several lines instead");
        using var app = new TestApplication(() => new Window("Test") { Width = 60, Height = 200, Content = new WrapStack(button, text) });
        Assert.IsTrue(button.Size.Width > 100, $"{button.Size}");
        Assert.IsTrue(text.Size.Width <= 60, $"{text.Size}");
    }

    [TestMethod]
    public void EdgeOfADockLayout_ShrinksInARow()
    {
        var dock = new DockLayout().Left(new TextBlock("A very long sidebar label that should wrap when room is tight"));
        var button = new Button("OK");
        using var app = Show(new HStack(dock, button));
        Assert.AreEqual(200, button.Position.X + button.Size.Width);
    }

    [TestMethod]
    public void GridWithLimitedShares_DoesNotGrow()
    {
        var grid = new Grid().Columns(Track.Share(1).Max(50)).Cell(0, 0, new Probe(20, 10));
        var half = new Grid().Columns(Track.Share(1).Max(50), Track.Share(1)).Cell(0, 0, new Probe(20, 10));
        using var app = Show(new VStack(grid, half));
        Assert.AreEqual((50, 200), (grid.Size.Width, half.Size.Width));
    }

    [TestMethod]
    public void NegativeSpacingInAGrid_GivesNoPlaceBackwards()
    {
        var both = new Probe(1, 1) { HorizontalAlignment = HorizontalAlignment.Stretch };
        var grid = new Grid { ColumnSpacing = -50, HorizontalAlignment = HorizontalAlignment.Start }.Columns(Track.Auto, Track.Auto)
            .Cell(0, 0, new Probe(20, 10)).Cell(0, 1, new Probe(20, 10)).Cell(1, 0, 1, 2, both);
        using var app = Show(grid);
        Assert.AreEqual(RectF64.FromSize(0, 10, 1, 1), both.Bounds.Offset(new SizeF64(both.Position.X, both.Position.Y)));
    }

    [TestMethod]
    public void AlmostWholePixels_AreWhole()
    {
        double[] lengths = [10.9999995, 10.0000005];
        Layout.FlexAllocator.RoundToPixels(1, lengths);
        CollectionAssert.AreEqual(new double[] { 11, 10 }, lengths);
    }
}
