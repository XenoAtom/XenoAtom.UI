// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What the review of the list has found: items that change between an input and the next frame, and what outlives a row.</summary>
[TestClass]
[DoNotParallelize]
public sealed class ListReviewTests
{
    private static ListView<string, string> Make(BindableList<string> items) => new(items, static x => x) { ItemContent = static (item, _) => new TextBlock(() => item.Value), RowHeight = 28, RowMotion = Motion.None };

    private static TestApplication Show(Visual list) => new(() => new Window("Review") { Width = 300, Height = 240, Content = list }, new TestOptions { KeyboardStyle = KeyboardStyle.Windows });

    [TestMethod]
    public void AToolPressesARow_WhoseItemHasMovedMeanwhile()
    {
        var items = new BindableList<string>(["A", "B", "C"]);
        string? activated = null;
        var list = Make(items).OnActivated(e => activated = e.Value);
        using var app = Show(list);
        var node = app.Inspector.GetNode(list.Rows.Find(1)!);
        app.Run(() => {
            items.RemoveAt(0);
            app.Inspector.Perform(node, SemanticActions.Press, default);
        });
        Assert.AreNotEqual("C", activated);
    }

    [TestMethod]
    public void ADoubleClick_ActivatesItsItem_WhenTheSelectionChangesTheList()
    {
        var items = new BindableList<string>(["A", "B", "C"]);
        string? activated = null;
        var list = Make(items).OnActivated(e => activated = e.Value);
        using var app = Show(list);
        app.Find(Role.ListItem, "B").Click();
        list.Selection.Clear();
        list.OnSelectionChanged(_ => items.RemoveAt(0));
        app.Find(Role.ListItem, "B").Click();
        Assert.AreEqual("B", activated);
    }

    [TestMethod]
    public void AListWithoutAWindow_CanChange()
    {
        var items = new BindableList<string>(["A", "B", "C"]);
        var list = Make(items);
        using var app = Show(list);
        app.Run(() => app.Window.Content = null);
        app.Turn();
        items.RemoveAt(0);
        list.GoTo(1);
    }

    [TestMethod]
    public void APlaceBeforeTheStart_IsTheFirstItem_AlsoWithoutAHeight()
    {
        var heights = new ItemHeights();
        heights.Reset(2, 20);
        heights.Set(0, 0);
        Assert.AreEqual(0, heights.Find(-1));
    }

    [TestMethod]
    public void TheCurrentRow_DoesNotFollowTheClock_WhenItIsScrolledAway()
    {
        var ticks = 0;
        var list = new ListView<int, int>(new BindableList<int>(Enumerable.Range(0, 1000)), static x => x) { ItemContent = (item, _) => new TextBlock("here").Opacity(() => item.Value == 0 ? 1 - ((++ticks * 0) + (Clock.Seconds % 1)) : 1), RowHeight = 28 };
        using var app = Show(list);
        list.GoTo(0);
        app.Advance(TimeSpan.FromMilliseconds(100));
        Assert.IsGreaterThan(1, ticks);
        list.ScrollTo(500, Motion.None);
        app.Turn();
        var before = ticks;
        app.Advance(TimeSpan.FromMilliseconds(200));
        Assert.AreEqual(before, ticks);
    }

    [TestMethod]
    public void AJump_ToRowsOfDifferentHeights_AllocatesNothing()
    {
        var list = new ListView<int, int>(new BindableList<int>(Enumerable.Range(0, 100_000)), static x => x) { ItemContent = static (item, _) => new TextBlock("here").Height(() => item.Value % 2 == 0 ? 30 : 40) };
        using var app = new TestApplication(() => new Window("Review") { Width = 400, Height = 600, Content = list }, new TestOptions { Threads = TestThreads.Two });
        var step = 0;
        void Scroll() => list.ScrollTo(++step % 20 * 300, Motion.None);
        for (var i = 0; i < 20; i++)
        {
            // The list learns the heights of these rows, and needs memory to keep them.
            app.Allocations(Scroll);
        }

        var bytes = app.AllocationsByThread(Scroll);
        Assert.AreEqual((0L, 0L), ((long)bytes.UIThread, (long)bytes.WindowThread));
    }

    [TestMethod]
    public void AClick_OnAnItemThatGoesWithThePress_SelectsNoOther()
    {
        var items = new BindableList<string>(["A", "B", "C"]);
        var list = Make(items);
        list.PreviewPointerPressed += (Visual _, ref PointerEvent e) => items.RemoveAt(1);
        using var app = Show(list);
        app.Find(Role.ListItem, "B").Click();
        Assert.IsFalse(list.Selection.Contains("C"));
    }

    [TestMethod]
    public void AFieldThatChangesTheList_WhenItsRowGoes_BreaksNothing()
    {
        var items = new BindableList<string>(["A", "B", "C"]);
        var list = new ListView<string, string>(items, static x => x) { ItemContent = (item, _) => new TextBox().Name(() => item.Value).OnCommitted(_ => items.RemoveAt(0)) };
        using var app = Show(list);
        var box = (TextBox)list.Rows.Find(1)!.Content!;
        app.Run(() => box.Focus());
        app.Type("draft");
        items.RemoveAt(1);
        app.Turn();
        Assert.AreEqual(1, list.ItemCount);
        Assert.AreEqual("C", ((TextBox)list.Rows.Find(0)!.Content!).Name);
    }

    [TestMethod]
    public void AFieldThatClearsTheList_WhenAKeyLeavesIt_BreaksNothing()
    {
        var items = new BindableList<string>(["A", "B", "C"]);
        var list = new ListView<string, string>(items, static x => x) { ItemContent = (item, _) => new TextBox().Name(() => item.Value).OnCommitted(_ => items.Clear()) };
        using var app = Show(list);
        var box = (TextBox)list.Rows.Find(1)!.Content!;
        app.Run(() => box.Focus());
        app.Type("draft");
        app.PressKey(Key.Down);
        Assert.AreEqual(0, list.ItemCount);
    }

    [TestMethod]
    public void TheCurrentItem_StaysCurrent_WhenTheListIsFilledAgain()
    {
        var items = new BindableList<string>(["A", "B", "C"]);
        var list = Make(items);
        using var app = Show(list);
        app.Find(Role.ListItem, "B").Click();
        app.Run(() => { items.Clear(); items.AddRange(["B", "C", "A"]); });
        Assert.AreEqual(0, list.CurrentIndex);
    }

    [TestMethod]
    public void ARange_BeginsAtItsItem_AfterASort()
    {
        var items = new BindableList<string>(["A", "B", "D", "C", "E"]);
        var list = Make(items);
        list.SelectionMode = SelectionMode.Several;
        using var app = Show(list);
        app.Find(Role.ListItem, "B").Click();
        app.PressKey(Key.Down, KeyModifiers.Shift);
        app.Run(() => (items[2], items[3]) = (items[3], items[2]));
        app.PressKey(Key.Down, KeyModifiers.Shift);
        Assert.AreEquivalent(new[] { "B", "C", "D", "E" }, list.Selection.Keys);
    }

    [TestMethod]
    public void AScreenReader_GoesToAnItem()
    {
        var list = Make(new BindableList<string>(["A", "B", "C"]));
        using var app = Show(list);
        app.Run(() => SemanticReading.Perform(app.Application, app.Inspector.GetNode(list), SemanticActions.GoToItem, "2", ActionOrigin.ScreenReader));
        Assert.AreEqual(2, list.CurrentIndex);
    }

    [TestMethod]
    public void ARowWithATextSelectedByAScreenReader_GetsNoOtherItem()
    {
        var items = new BindableList<int>(Enumerable.Range(0, 1000));
        var list = new ListView<int, int>(items, static x => x) { ItemContent = static (_, _) => new TextBox().Text("shared text"), RowHeight = 28 };
        using var app = Show(list);
        var row = list.Rows.Find(1)!;
        var box = (TextBox)row.Content!;
        app.Run(() => SemanticReading.SelectText(app.Application, app.Inspector.GetNode(box), new SemanticSelection(1, 4)));
        Assert.IsFalse(box.Editor.Selection.IsEmpty);
        list.ScrollTo(500, Motion.None);
        app.Turn();
        Assert.AreEqual(-1, row.Index, "No other item gets the row.");
    }

    [TestMethod]
    public void TheRows_AreInTheOrderOfTheItems_AfterAMove()
    {
        var items = new BindableList<string>(["A", "B", "C"]);
        var list = Make(items);
        using var app = Show(list);
        items.Move(0, 2);
        app.Turn();
        Assert.AreSequenceEqual(new[] { "B", "C", "A" }, app.FindAll(Role.ListItem).Select(x => x.Name));
    }

    [TestMethod]
    public void ASelection_HasNoNull()
    {
        var selection = new ItemSelection<string>();
        Assert.ThrowsExactly<ArgumentNullException>(() => selection.Add((string)null!));
    }

    [TestMethod]
    public void KeysThatFail_LeaveASelectionThatItsReadersKnow()
    {
        var selection = new ItemSelection<string>();
        var isSelected = false;
        var queue = new RunQueue(static () => { });
        using var run = queue.Add(() => isSelected = selection.Contains("A"));
        queue.Flush();
        static IEnumerable<string> Keys()
        {
            yield return "A";
            throw new InvalidOperationException();
        }

        Assert.ThrowsExactly<InvalidOperationException>(() => selection.Add(Keys()));
        queue.Flush();
        Assert.AreEqual(selection.Contains("A"), isSelected);
    }

    [TestMethod]
    public void ManyItemsAbove_LeaveTheRowsAtTheirPlace()
    {
        var items = new BindableList<int>(Enumerable.Range(0, 1000));
        var list = new ListView<int, int>(items, static x => x) { ItemContent = static (_, _) => new TextBlock("item"), RowHeight = 28, RowMotion = Motion.None };
        using var app = Show(list);
        list.ScrollTo(500, Motion.None);
        app.Turn();
        var top = list.Rows.Find(497)!.GetSeenBounds().Top;
        app.Run(() => { for(var i = 1;i <= 2000;i++) items.Insert(0, -i); });
        Assert.AreEqual(top, list.Rows.Find(2497)?.GetSeenBounds().Top);
    }

    [TestMethod]
    public void AScrollThatIsToldLate_CountsFromTheNewStart()
    {
        var items = new BindableList<int>(Enumerable.Range(0, 1000));
        var list = new ListView<int, int>(items, static x => x) { ItemContent = static (_, _) => new TextBlock("item"), RowHeight = 28, RowMotion = Motion.None };
        using var app = Show(list);
        var viewer = list.ScrollPart;
        app.Run(() => viewer.Offset = new PointF64(0, 1000));
        var late = new ToldScroll(viewer.Number, viewer.ScrollVersion, 1, new PointF64(0, 1060)) { Origin = viewer.Scroller!.Scroll.Origin };
        items.Insert(0, -1);
        app.Turn();
        Assert.AreEqual(1028, viewer.Offset.Y);
        app.Run(() => viewer.Scroller!.OnScrolled(late));
        Assert.AreEqual(1088, viewer.Offset.Y);
        app.FinishMotion();
        Assert.AreEqual(1088, viewer.Scroller!.GetOffsetOnWay().Y);
    }

    [TestMethod]
    public void AnOffsetThatTheAppCalculates_IsNotWritten()
    {
        var items = new BindableList<int>(Enumerable.Range(0, 1000));
        var list = new ListView<int, int>(items, static x => x) { ItemContent = static (_, _) => new TextBlock("item"), RowHeight = 28, RowMotion = Motion.None };
        var viewer = list.ScrollPart;
        viewer.Bind.Offset.BindTo(new Computed<PointF64>(() => new PointF64(0, 1000)));
        using var app = Show(list);
        items.Insert(0, -1);
        app.Turn();
        Assert.AreEqual(1000, viewer.Offset.Y);
    }

    [TestMethod]
    public void AScrollOnItsWay_GoesToTheSameItem_WhenOthersAboveGo()
    {
        var items = new BindableList<int>(Enumerable.Range(0, 1000));
        var list = new ListView<int, int>(items, static x => x) { ItemContent = static (_, _) => new TextBlock("item"), RowHeight = 28, RowMotion = Motion.None };
        using var app = Show(list);
        var viewer = list.ScrollPart;
        app.Run(() => viewer.Offset = new PointF64(0, 27000));
        app.Run(() => viewer.ScrollTo(new PointF64(0, 27600), Motion.Quarter));
        app.Advance(TimeSpan.FromTicks(166667));
        var y = viewer.Scroller!.GetOffsetOnWay().Y;
        items.RemoveRange(0, 10);
        app.Turn();
        var now = viewer.Scroller!.GetOffsetOnWay().Y;
        app.FinishMotion();
        Assert.AreEqual(27320, viewer.Offset.Y);
        Assert.AreEqual(y-280, now, 1);
    }

    [TestMethod]
    public void AMillionRowsOfDifferentHeights_AreReached()
    {
        var items = new BindableList<int>(Enumerable.Range(0, 1_000_000));
        var list = new ListView<int, int>(items, static x => x) { ItemContent = static (item, _) => new TextBlock("item").Height(() => item.Value < 500000 ? 30 : 70), RowMotion = Motion.None };
        using var app = Show(list);
        foreach (var index in new[] { 999999, 600000, 500000, 123456 })
        {
            list.ScrollTo(index, Motion.None);
            app.Turn();
            var row = list.Rows.Find(index);
            Assert.IsNotNull(row);
            var bounds = row.GetSeenBounds();
            Assert.IsTrue(bounds.Top >= 0 && bounds.Bottom <= 240, $"{index} at {bounds}");
        }
    }

    [TestMethod]
    public void TheWheel_AllocatesNothing_AlsoWithEffectsInTheRows()
    {
        var list = new ListView<int, int>(new BindableList<int>(Enumerable.Range(0, 1000)), static x => x) { ItemContent = static (_, _) => new TextBlock("here").Opacity(.8), RowHeight = 28 };
        using var app = new TestApplication(() => new Window("Review") { Width = 400, Height = 300, Content = list }, new TestOptions { Threads = TestThreads.Two });
        list.ScrollTo(500, Motion.None);
        app.Turn();
        var step = 0;
        void Scroll()
        {
            app.Send(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = new PointF64(20, 100), Scroll = new ScrollDelta(0, ++step % 2 == 0 ? 3 : -3) });
            app.FinishMotion();
        }

        app.Allocations(Scroll);
        var bytes = app.AllocationsByThread(Scroll);
        Assert.AreEqual((0L, 0L), ((long)bytes.UIThread, (long)bytes.WindowThread));
    }

    [TestMethod]
    public void ARowThatScrollsIntoView_IsForgotten_WhenItGetsAnotherItem()
    {
        var list = Make(new BindableList<string>(Enumerable.Range(0, 1000).Select(x => x.ToString())));
        using var app = Show(list);
        var row = list.Rows.Find(0)!;
        app.Run(() => {
            row.ScrollIntoView(Motion.None);
            list.GoTo(100);
        });
        var bounds = list.Rows.Find(100)!.GetSeenBounds();
        Assert.IsTrue(bounds.Bottom <= 240, $"old row now {row.Index}, current at {bounds}");
    }

    [TestMethod]
    public void AClick_InAListThatScrolls_GivesTheKeyboardToTheList()
    {
        string? value = null;
        var list = Make(new BindableList<string>(Enumerable.Range(0, 100).Select(x => x.ToString()))).OnActivated(e => value = e.Value);
        using var app = Show(list);
        app.Find(Role.ListItem, "1").Click();
        app.PressKey(Key.Enter);
        Assert.AreEqual("1", value,$"Focus is {app.Window.FocusedVisual}");
    }

    [TestMethod]
    public void Tab_StopsOnceInAListThatScrolls()
    {
        var list = Make(new BindableList<string>(Enumerable.Range(0, 100).Select(x => x.ToString())));
        var after = new Button("Next");
        using var app = Show(new EdgeLayout().Center(list).Bottom(after));
        app.Run(() => list.Focus());
        app.PressKey(Key.Tab);
        Assert.AreSame(after, app.Window.FocusedVisual);
    }

    [TestMethod]
    public void AMillionRows_AtAFractionalScale_AreHitAtTheirPlace()
    {
        var items = new BindableList<int>(Enumerable.Range(0, 1_000_000));
        var list = new ListView<int, int>(items, static x => x) { ItemContent = static (i, _) => new TextBlock(() => i.Value.ToString()), RowHeight = 29, RowMotion = Motion.None };
        using var app = new TestApplication(() => new Window("Review") { Width = 300, Height = 240, Content = list }, scale:1.25);
        list.ScrollTo(999000, Motion.None);
        app.Turn();
        var row = list.Rows.Find(998999)!;
        var top = row.GetSeenBounds().Top;
        items.Insert(0, -1);
        app.Turn();
        Assert.AreEqual(top, row.GetSeenBounds().Top, .01);
        var pos = new PointF64(50, top+14);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Button = PointerButton.Left, Position = pos, HeldButtons = PointerButtons.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Button = PointerButton.Left, Position = pos });
        Assert.IsTrue(list.Selection.Contains(998999));
    }

    [TestMethod]
    public void AnotherCurrentItem_IsNoSearchThroughAll()
    {
        var calls = 0;
        var items = new BindableList<int>(Enumerable.Range(0, 100000));
        var list = new ListView<int, int>(items, x => { calls++; return x; }) { ItemContent = static (_, _) => new TextBlock("item"), RowHeight = 28 };
        using var app = Show(list);
        list.GoTo(1);
        app.Turn();
        calls = 0;
        items[1] = -1;
        app.Turn();
        Assert.IsLessThan(100000, calls);
    }

    [TestMethod]
    public void ATouch_SelectsNoOtherItem_WhenOneGoesMeanwhile()
    {
        var items = new BindableList<string>(["A", "B", "C"]);
        var list = Make(items);
        using var app = Show(list);
        var press = new InputEvent { Kind = InputEventKind.PointerPressed, Button = PointerButton.Left, HeldButtons = PointerButtons.Left, PointerId = 7, PointerKind = PointerKind.Touch, Position = new PointF64(60, 46) };
        app.Send(press);
        items.RemoveAt(0);
        app.Platform.Send(app.Platform.Windows[0], press with { Kind = InputEventKind.PointerReleased, HeldButtons = PointerButtons.None });
        app.Turn();
        Assert.IsFalse(list.Selection.Contains("C"));
    }

    [TestMethod]
    public void SelectionModeOne_HasOneItem_AlsoWithControlAndSpace()
    {
        var list = Make(new BindableList<string>(["A", "B", "C"]));
        using var app = Show(list);
        app.Find(Role.ListItem, "A").Click();
        app.PressKey(Key.Down, KeyModifiers.Control);
        app.PressKey(Key.Space, KeyModifiers.Control);
        Assert.IsFalse(list.Selection.Contains("A") && list.Selection.Contains("B"));
    }

    [TestMethod]
    public void AFieldWithTheKeyboard_KeepsItsDraft_AfterASort()
    {
        var items = new BindableList<string>(["A", "D", "C", "B"]);
        var list = new ListView<string, string>(items, static x => x) { ItemContent = static (item, _) => new TextBox().Name(() => item.Value) };
        using var app = Show(list);
        var box = (TextBox)list.Rows.Find(1)!.Content!;
        app.Run(() => box.Focus());
        app.Type("draft");
        list.GoTo(0);
        app.Turn();
        Assert.AreSame(box, app.Window.FocusedVisual, "before sort");
        app.Run(() => (items[1], items[3]) = (items[3], items[1]));
        Assert.AreSame(box, app.Window.FocusedVisual,$"after sort. Text of D is '{((TextBox)list.Rows.Find(3)!.Content!).Text}'");
    }

    [TestMethod]
    public void AnEmptyList_ThatGetsItems_MakesOnlyTheRowsThatItNeeds()
    {
        var (items, made) = (new BindableList<int>(), 0);
        var list = new ListView<int, int>(items, static x => x)
        {
            ItemContent = (item, _) => {
                made++;
                return new TextBlock(() => $"{item.Value}");
            },
        };
        using var app = new TestApplication(() => new Window("Review") { Width = 300, Height = 600, Content = list }, scale: 2);
        items.AddRange(Enumerable.Range(0, 10_000));
        app.Turn();
        Assert.IsInRange(20, 60, made);
    }

    [TestMethod]
    public void NewItems_InsteadOfAllOld_LeaveTheScrollWhereItIs()
    {
        var items = new BindableList<int>(Enumerable.Range(0, 100));
        var list = new ListView<int, int>(items, static x => x) { ItemContent = static (item, _) => new TextBlock(() => $"{item.Value}"), RowHeight = 28 };
        using var app = Show(list);
        app.Run(() => list.ScrollPart.Offset = new PointF64(0, 56));
        app.Run(() => {
            items.Clear();
            items.AddRange(Enumerable.Range(1000, 1000));
        });
        Assert.AreEqual(56, list.ScrollPart.Offset.Y);

        // The same when some at the start stay.
        app.Run(() => {
            items.RemoveRange(1, 999);
            items.AddRange(Enumerable.Range(5000, 1000));
        });
        Assert.AreEqual(56, list.ScrollPart.Offset.Y);
    }

    [TestMethod]
    public void ARowThatHasGlided_CostsNothingLater()
    {
        var items = new BindableList<int>(Enumerable.Range(0, 1000));
        var list = new ListView<int, int>(items, static x => x) { ItemContent = static (_, _) => new TextBlock("here"), RowHeight = 28 };
        using var app = new TestApplication(() => new Window("Review") { Width = 400, Height = 300, Content = list }, new TestOptions { Threads = TestThreads.Two });
        app.Run(() => items.Insert(0, -1));
        app.FinishMotion();
        var step = 0;
        void Scroll() => list.ScrollTo(++step * 7 % 900, Motion.None);
        for (var i = 0; i < 10; i++)
        {
            app.Run(Scroll);
        }

        Assert.AreEqual((0L, 0L), app.AllocationsByThread(Scroll) is var bytes ? (bytes.UIThread, bytes.WindowThread) : default);
    }

    [TestMethod]
    public void AnotherItemInARowThatHasGlided_IsAtItsPlace()
    {
        var items = new BindableList<string>(["A", "B", "C", "D"]);
        var list = new ListView<string, string>(items, static x => x) { ItemContent = static (item, _) => new TextBlock(() => item.Value), RowHeight = 28 };
        using var app = Show(list);
        app.Run(() => items.Insert(0, "First"));
        app.FinishMotion();
        app.Run(() => items[2] = "New");
        app.FinishMotion();
        var picture = app.Capture();

        // A list that has never moved shows the same.
        app.Run(() => app.Window.Content = new ListView<string, string>(items, static x => x) { ItemContent = static (item, _) => new TextBlock(() => item.Value), RowHeight = 28 });
        app.FinishMotion();
        Assert.IsTrue(BitmapComparison.Compare(picture, app.Capture()).Bounds.IsEmpty);
    }

    [TestMethod]
    public void APictureBeforeTheNextFrame_ShowsTheRowsAtTheirPlace()
    {
        var items = new BindableList<int>(Enumerable.Range(0, 1000));
        var list = new ListView<int, int>(items, static x => x) { ItemContent = static (item, _) => new TextBlock(() => $"{item.Value}"), RowHeight = 28, RowMotion = Motion.None };
        using var app = Show(list);
        list.ScrollTo(50, Motion.None);
        app.Turn();
        var places = new XenoAtom.UI.Scenes.ScrollPlaces();
        var scene = app.Window.View!.Scenes.Front;
        places.Take(scene, default, default);
        var old = scene.Scrolls[0];
        var moved = old with { Origin = new SizeF64(old.Origin.Width, old.Origin.Height + 280), Target = new PointF64(0, old.Target.Y + 280), Max = new PointF64(0, old.Max.Y + 280) };
        Assert.AreEqual(moved.Target, places.GetOffset(moved, default, out _));
    }

    [TestMethod]
    public void ThreeChangesInATurn_LeaveTheRightItemCurrent()
    {
        var items = new BindableList<string>(["A", "B", "C", "D", "E"]);
        var list = Make(items);
        using var app = Show(list);
        app.Find(Role.ListItem, "C").Click();
        app.Run(() => {
            items.RemoveAt(2);
            items.Insert(0, "X");
            items[0] = "Y";
        });
        Assert.AreEqual("D", items[list.CurrentIndex]);
    }

    [TestMethod]
    [DataRow(1.0)]
    [DataRow(1.5)]
    [DataRow(1.25)]
    [DataRow(3.0)]
    public void APlace_IsThatOfItsItem_WithEachScale(double scale)
    {
        var list = new ListView<int, int>(new BindableList<int>(Enumerable.Range(0, 100_000)), static x => x) { ItemContent = static (item, _) => new TextBlock("item"), RowHeight = 29 };
        using var app = new TestApplication(() => new Window("Review") { Width = 300, Height = 240, Content = list }, scale);
        for (var i = 0; i < 100_000; i += 7)
        {
            Assert.AreEqual(i, list.Rows.FindIndex(list.Rows.GetPlace(i).Top));
        }
    }

    [TestMethod]
    public void ARowThatCannotBeMade_IsNotThere()
    {
        var items = new BindableList<int>(Enumerable.Range(0, 3));
        var list = new ListView<int, int>(items, static x => x) { ItemContent = (item, _) => item.Value == 3 ? new Broken() : new TextBlock("item"), RowHeight = 28 };
        using var app = Show(list);
        app.Application.Failed += static _ => { };
        app.Run(() => items.Add(3));
        app.Run(() => items.RemoveAt(3));
        Assert.AreEqual(3, list.Rows.Rows.Length);
        Assert.AreEqual(3, app.FindAll(Role.ListItem).Count);
    }

    [TestMethod]
    public void TheOffset_IsNeverBeforeTheStart()
    {
        var items = new BindableList<int>(Enumerable.Range(0, 100));
        var list = new ListView<int, int>(items, static x => x) { ItemContent = static (item, _) => new TextBlock(() => $"{item.Value}"), RowHeight = 28 };
        var offsets = new List<double>();
        using var app = Show(new VStack(list.Height(200), new TextBlock(() =>
        {
            offsets.Add(list.ScrollPart.Offset.Y);
            return "";
        })));
        app.Run(() => list.ScrollPart.Offset = new PointF64(0, 56));
        app.Run(() => list.GoTo(6));
        app.Run(() => (items[0], items[6]) = (items[6], items[0]));
        app.FinishMotion();
        Assert.AreEqual(0, offsets.Min());
        Assert.AreEqual(0, offsets[^1]);
        Assert.IsGreaterThan(2, offsets.Count);
        Assert.AreEqual(0, list.CurrentIndex);
    }

    [TestMethod]
    [DataRow(TestThreads.One)]
    [DataRow(TestThreads.Two)]
    public void NewItems_CanBeScrolledTo_InTheSameTurn(TestThreads threads)
    {
        var items = new BindableList<int>(Enumerable.Range(0, 30));
        var list = new ListView<int, int>(items, static x => x) { ItemContent = static (item, _) => new TextBlock(() => $"{item.Value}"), RowHeight = 28 };
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 200, Content = list }, new TestOptions { Threads = threads });
        app.Run(() =>
        {
            items.AddRange(Enumerable.Range(30, 100));
            list.ScrollPart.Offset = new PointF64(0, 80 * 28);
        });
        Assert.IsTrue(app.Find(Role.ListItem, "82").IsVisible);
    }

    [TestMethod]
    public void TheSameRangeAgain_IsNoChange()
    {
        var list = Make(new BindableList<string>(["A", "B", "C", "D"]));
        var count = 0;
        list.SelectionMode = SelectionMode.Several;
        list.SelectionChanged += (_, _) => count++;
        using var app = Show(list);
        app.Find(Role.ListItem, "A").Click();
        app.Run(() => app.Inspector.Perform(app.Inspector.GetNode(list.Rows.Find(0)!), SemanticActions.Select, default));
        Assert.AreEqual(1, count);
        app.PressKey(Key.Down, KeyModifiers.Shift);
        app.PressKey(Key.Down, KeyModifiers.Shift);
        Assert.AreEqual(3, count);
        app.PressKey(Key.End, KeyModifiers.Shift);
        app.PressKey(Key.End, KeyModifiers.Shift);
        Assert.AreEqual(4, count);
    }

    private sealed class Broken : Visual
    {
        protected override void OnAttached() => throw new InvalidOperationException("It cannot live here.");
    }
}
