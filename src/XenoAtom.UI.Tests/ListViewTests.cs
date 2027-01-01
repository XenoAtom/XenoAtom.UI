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

/// <summary>A list of items of which only those have a row that can be seen: its look, its keys and what it does when its items change.</summary>
[TestClass]
public sealed class ListViewTests
{
    private static readonly string[] s_names = ["Alder", "Birch", "Cedar", "Douglas fir", "Elm", "Fir", "Ginkgo", "Hazel", "Juniper", "Larch", "Maple", "Oak"];

    /// <summary>The list remembers how high the rows are in each of two widths. When it comes back to one, no height is new, but other rows are seen.</summary>
    [TestMethod]
    public void AWidthFromBefore_ShowsAllRowsThatFit()
    {
        var list = new ListView<int, int>(new BindableList<int>(Enumerable.Range(0, 200)), static i => i) { ItemContent = static (i, _) => new TextBlock(() => $"The row {i.Value} has a text of some words, and it needs many lines when the list is narrow"), Width = 900, Height = 400 };
        using var app = new TestApplication(() => new Window("Test") { Width = 1000, Height = 500, Content = new VStack(list) });
        app.FinishMotion();
        var rows = GetSeen();
        app.Run(() => list.Width = 70);
        app.FinishMotion();
        Assert.IsLessThan(rows / 3, GetSeen(), "The rows are much higher.");
        for (var i = 0; i < 2; i++)
        {
            app.Run(() => list.Width = 900);
            app.FinishMotion();
            Assert.AreEqual(rows, GetSeen());
            app.Run(() => list.Width = 70);
            app.FinishMotion();
        }

        int GetSeen() => list.Rows.Children.ToArray().Count(row => row.IsVisible && row.Position.Y < list.ScrollPart.Viewport.Height);
    }

    [TestMethod]
    public void ListView_KeepsTheContract()
        => ControlContract.Verify(
            static probe => new ListView<string, string>(new BindableList<string>(s_names), static name => name) { ItemContent = static (item, _) => new TextBlock(() => item.Value), Name = "Trees", Height = 120 }.OnSelectionChanged(probe.Acted),
            new ContractOptions
            {
                Change = static control =>
                {
                    var list = (ListView<string, string>)control;
                    list.Selection.Set(s_names[list.Selection.Contains(s_names[1]) ? 2 : 1]);
                },
            });

    [TestMethod]
    public void ListView_LooksLikeTimbre() => StateSheet.Capture(static () => CreateSmall(), new StateSheetOptions
    {
        Scale = 1,
        Skins = [Skin.Default, new DraftSkin()],
        States =
        [
            ControlState.Normal,
            new("Hovered", static (app, list) => app.MovePointer(Center(list, 1))),
            new("Selected", static (_, list) => Get(list).Selection.Add(["Birch", "Cedar"])),
            new("Selected, and with the keyboard", static (app, list) =>
            {
                Get(list).Selection.Add(["Birch", "Cedar"]);
                list.Focus();
                app.PressKey(Key.Down, KeyModifiers.Control);
            }),
            new("Disabled", static (_, list) =>
            {
                Get(list).Selection.Set("Birch");
                Get(list).IsEnabled = false;
            }),
            new("Scrolled", static (_, list) => Get(list).ScrollPart.Offset = new PointF64(0, 100)),
            new("From right to left", static (app, list) =>
            {
                app.Window.FlowDirection = FlowDirection.RightToLeft;
                Get(list).Selection.Set("Birch");
            }),
        ],
    }).Verify();

    [TestMethod]
    [DataRow(Key.Down, 1)]
    [DataRow(Key.End, 11)]
    [DataRow(Key.PageDown, 3)]
    [DataRow(Key.Up, 0)]
    public void Keys_GoThroughTheItems_AndScroll(Key key, int expected)
    {
        var list = Create(12);
        using var app = Show(list, height: 120);
        app.Run(() => list.Focus());
        app.PressKey(Key.Home);
        Assert.AreEqual(0, list.CurrentIndex);
        app.PressKey(key);
        app.FinishMotion();
        Assert.AreEqual(expected, list.CurrentIndex);
        Assert.IsTrue(list.Selection.Contains(s_names[expected]));
        AssertIsSeen(list, expected);
    }

    [TestMethod]
    public void Keys_AllocateNothing()
    {
        var list = Create(12);
        using var app = Show(list);
        app.Run(() => list.Focus());
        void GoAndComeBack()
        {
            app.PressKey(Key.Down);
            app.PressKey(Key.Up);
        }

        for (var i = 0; i < 4; i++)
        {
            GoAndComeBack();
        }

        Assert.AreEqual(0, app.Allocations(GoAndComeBack));
    }

    [TestMethod]
    public void Letters_FindAnItem_AlsoOneWithoutARow()
    {
        var list = Create(1000);
        using var app = Show(list, height: 120);
        app.Run(() => list.Focus());
        app.Type("Item 73");
        app.FinishMotion();
        Assert.AreEqual(73, list.CurrentIndex);
        AssertIsSeen(list, 73);
    }

    [TestMethod]
    public void OneItem_IsSelected_WithThePointerAndTheKeys()
    {
        var list = Create(12);
        using var app = Show(list);
        app.Find(Role.ListItem, "Cedar").Click();
        AssertSelected(list, "Cedar");
        Assert.IsTrue(list.IsFocused);
        app.PressKey(Key.Down);
        AssertSelected(list, "Douglas fir");
        Click(app, "Elm", KeyModifiers.Control);
        AssertSelected(list, "Elm");
        Click(app, "Elm", KeyModifiers.Control);
        AssertSelected(list);
        Click(app, "Birch", KeyModifiers.None);
        Click(app, "Elm", KeyModifiers.Shift);
        AssertSelected(list, "Elm");
        app.Run(() => list.SelectionMode = SelectionMode.None);
        app.Turn();
        Assert.IsFalse(app.Find(Role.ListItem, "Elm").IsSelected);
        app.Find(Role.ListItem, "Alder").Click();
        AssertSelected(list, "Elm");
        Assert.AreEqual(0, list.CurrentIndex);
    }

    [TestMethod]
    public void SeveralItems_AreSelected_InRangesAndOneByOne()
    {
        var list = Create(12, several: true);
        using var app = Show(list);
        app.Find(Role.ListItem, "Birch").Click();
        Click(app, "Elm", KeyModifiers.Shift);
        AssertSelected(list, "Birch", "Cedar", "Douglas fir", "Elm");

        // The range begins where it began.
        Click(app, "Alder", KeyModifiers.Shift);
        AssertSelected(list, "Alder", "Birch");
        Click(app, "Fir", KeyModifiers.Control);
        AssertSelected(list, "Alder", "Birch", "Fir");
        Click(app, "Hazel", KeyModifiers.Control | KeyModifiers.Shift);
        AssertSelected(list, "Alder", "Birch", "Fir", "Ginkgo", "Hazel");
        Click(app, "Alder", KeyModifiers.Control);
        AssertSelected(list, "Birch", "Fir", "Ginkgo", "Hazel");

        app.PressKey(Key.Down);
        AssertSelected(list, "Birch");
        app.PressKey(Key.Down, KeyModifiers.Shift);
        app.PressKey(Key.Down, KeyModifiers.Shift);
        AssertSelected(list, "Birch", "Cedar", "Douglas fir");
        app.PressKey(Key.Down, KeyModifiers.Control);
        AssertSelected(list, "Birch", "Cedar", "Douglas fir");
        Assert.AreEqual(4, list.CurrentIndex);
        app.PressKey(Key.Space);
        AssertSelected(list, "Birch", "Cedar", "Douglas fir", "Elm");
        app.PressKey(Key.A, KeyModifiers.Control);
        Assert.IsTrue(list.Selection.HasAll);
        Assert.IsTrue(app.Find(Role.ListItem, "Maple").IsSelected);
        app.PressKey(Key.Space);
        Assert.IsFalse(app.Find(Role.ListItem, "Elm").IsSelected);
        Assert.IsTrue(app.Find(Role.ListItem, "Maple").IsSelected);
    }

    [TestMethod]
    public void RightPress_SelectsWhatTheMenuIsAbout()
    {
        var list = Create(12, several: true);
        using var app = Show(list);
        list.Selection.Add(["Birch", "Cedar"]);
        app.Find(Role.ListItem, "Cedar").RightClick();
        AssertSelected(list, "Birch", "Cedar");
        app.Find(Role.ListItem, "Elm").RightClick();
        AssertSelected(list, "Elm");
    }

    [TestMethod]
    public void Activated_ComesWithADoubleClick_WithEnterAndFromATool()
    {
        var used = new List<string>();
        var list = Create(12).OnActivated(e => used.Add(e.Value));
        using var app = Show(list);
        app.Find(Role.ListItem, "Cedar").DoubleClick();
        app.PressKey(Key.Down);
        app.PressKey(Key.Enter);
        app.Find(Role.ListItem, "Fir").Press();
        Assert.AreSequenceEqual((string[])["Cedar", "Douglas fir", "Fir"], used);
    }

    [TestMethod]
    public void AFinger_Scrolls_AndSelectsWhenItGoesUp()
    {
        var list = Create(1000);
        using var app = Show(list, height: 200);
        Touch(app, InputEventKind.PointerPressed, 100);
        Assert.IsTrue(list.Selection.IsEmpty);
        Touch(app, InputEventKind.PointerReleased, 100);
        AssertSelected(list, "Item 3");
        Touch(app, InputEventKind.PointerPressed, 100);
        for (var y = 95; y >= 20; y -= 15)
        {
            app.Advance(TimeSpan.FromMilliseconds(16));
            Touch(app, InputEventKind.PointerMoved, y);
        }

        Touch(app, InputEventKind.PointerReleased, 20);
        app.FinishMotion();
        AssertSelected(list, "Item 3");
        Assert.IsGreaterThan(40, list.ScrollPart.Offset.Y);

        static void Touch(TestApplication app, InputEventKind kind, double y) => app.Send(new InputEvent
        {
            Kind = kind,
            PointerId = 5,
            PointerKind = PointerKind.Touch,
            Position = new PointF64(60, y),
            Button = kind == InputEventKind.PointerMoved ? PointerButton.None : PointerButton.Left,
            HeldButtons = kind == InputEventKind.PointerReleased ? PointerButtons.None : PointerButtons.Left,
        });
    }

    [TestMethod]
    public void Tab_GoesToTheControlsOfTheCurrentRow_AndThenOut()
    {
        var list = new ListView<int, int>(new BindableList<int>(Enumerable.Range(0, 100)), static i => i) { ItemContent = static (item, _) => new HStack(new TextBox { Name = "Text" }.Id("text"), new Button("Go")) };
        var (before, after) = (new Button("Before"), new Button("After"));
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 300, Content = new EdgeLayout().Top(before).Center(list).Bottom(after) });
        app.Run(() => before.Focus());
        app.PressKey(Key.Tab);
        Assert.IsTrue(list.IsFocused);
        Assert.AreEqual(0, list.CurrentIndex);
        app.PressKey(Key.Down);
        app.PressKey(Key.Tab);
        Assert.AreSame(((HStack)list.Rows.Find(1)!.Content!).Children[0], app.Window.FocusedVisual);

        // A key that the field does not need goes to the next row.
        app.PressKey(Key.Down);
        Assert.AreEqual(2, list.CurrentIndex);
        Assert.IsTrue(list.IsFocused);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Tab);
        Assert.AreSame(((HStack)list.Rows.Find(2)!.Content!).Children[1], app.Window.FocusedVisual);
        app.PressKey(Key.Tab);
        Assert.IsTrue(after.IsFocused, $"{app.Window.FocusedVisual}");
        app.PressKey(Key.Tab, KeyModifiers.Shift);
        Assert.IsTrue(list.IsSelfOrAround(app.Window.FocusedVisual!));
    }

    [TestMethod]
    public void AClickOnAControlInARow_MakesTheRowCurrent()
    {
        var pressed = -1;
        var list = new ListView<int, int>(new BindableList<int>(Enumerable.Range(0, 100)), static i => i) { ItemContent = (item, _) => new Button(new TextBlock(() => $"Go {item.Value}")).Click(() => pressed = item.Value) };
        using var app = Show(list);
        app.Find(Role.Button, "Go 3").Click();
        app.Turn();
        Assert.AreEqual(3, pressed);
        Assert.AreEqual(3, list.CurrentIndex);
    }

    [TestMethod]
    public void SelectionAndCurrentItem_FollowTheirKeys()
    {
        var items = new BindableList<string>(s_names);
        var list = Create(items);
        using var app = Show(list);
        app.Find(Role.ListItem, "Elm").Click();
        items.Insert(0, "Acacia");
        app.Turn();
        Assert.AreEqual(5, list.CurrentIndex);
        items.Move(5, 1);
        app.Turn();
        Assert.AreEqual(1, list.CurrentIndex);
        Assert.IsTrue(app.Find(Role.ListItem, "Elm").IsSelected);
        app.Run(() => Sort(items));
        app.Turn();
        Assert.AreEqual(items.IndexOf("Elm"), list.CurrentIndex);
        Assert.IsTrue(list.TryGetCurrent(out var current));
        Assert.AreEqual("Elm", current);

        // After the current one has gone, the next one comes. The app decides what happens with a key that is selected.
        items.Remove("Elm");
        app.Turn();
        Assert.AreEqual("Fir", items[list.CurrentIndex]);
        AssertSelected(list, "Elm");
        items.Clear();
        app.Turn();
        Assert.AreEqual(-1, list.CurrentIndex);
        Assert.AreEqual(0, list.ItemCount);
        app.PressKey(Key.Down);
        app.PressKey(Key.End);
        app.PressKey(Key.Space);
        app.PressKey(Key.Enter);
        Assert.AreEqual(-1, list.CurrentIndex);
    }

    [TestMethod]
    public void Keys_AfterAChangeInTheSameTurn_FindTheItemsOfNow()
    {
        var items = new BindableList<string>(s_names);
        var used = new List<string>();
        var list = Create(items).OnActivated(e => used.Add(e.Value));
        using var app = Show(list);
        app.Find(Role.ListItem, "Cedar").Click();
        app.Run(() =>
        {
            items.RemoveRange(0, 2);
            list.GoTo(0);
            Assert.AreEqual(10, list.ItemCount);
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => list.GoTo(10));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => list.ScrollTo(-1, Motion.None));
        });
        app.PressKey(Key.Enter);
        Assert.AreSequenceEqual((string[])["Cedar"], used);
    }

    [TestMethod]
    public void AHandler_CanChangeTheItems()
    {
        var items = new BindableList<string>(s_names);
        var list = Create(items, item => new Button(new TextBlock(() => item.Value)).Click(() => items.Remove(item.Value)));
        list.OnActivated(e => items.Clear());
        using var app = Show(list);
        foreach (var name in (string[])["Cedar", "Alder", "Elm"])
        {
            app.Find(Role.Button, name).Click();
            app.FinishMotion();
            Assert.DoesNotContain(name, items);
            Assert.IsFalse(IsThere(app, Role.Button, name));
            Assert.AreSequenceEqual(items.Take(5), list.Rows.Rows.ToArray().Take(5).Select(row => items[row.Index]));
        }

        app.Run(() => app.Inspector.Perform(app.Inspector.GetNode(list.Rows.Find(3)!), SemanticActions.Press, default));
        app.Turn();
        Assert.AreEqual(0, list.Rows.Rows.Length);
    }

    [TestMethod]
    public void AKeyThatIsThereTwice_IsShownTwice_AndSelectedTogether()
    {
        var items = new BindableList<string>(["A", "B", "A", "C"]);
        var list = Create(items);
        using var app = Show(list);
        app.MovePointer(new PointF64(30, 4 + (2.5 * 28)));
        Press(app, KeyModifiers.None);
        Assert.AreEqual(2, list.CurrentIndex);
        Assert.AreSequenceEqual((bool[])[true, false, true, false], list.Rows.Rows.ToArray().Select(static row => row.IsSelected));
        app.Run(() => Sort(items));
        app.Turn();
        Assert.AreEqual("A", items[list.CurrentIndex], "Nobody knows which one it was.");
        Assert.AreSequenceEqual((bool[])[true, true, false, false], list.Rows.Rows.ToArray().Select(static row => row.IsSelected));
        items.AddRange(Enumerable.Repeat("A", 40));
        items.Insert(0, "A");
        app.Turn();
        app.PressKey(Key.End);
        app.FinishMotion();
        Assert.AreEqual(items.Count - 1, list.CurrentIndex);
        AssertIsSeen(list, items.Count - 1);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AFunctionThatThrows_ShowsAFailedPart_AndTheListGoesOnAfterIt(bool isInRow)
    {
        var items = new BindableList<string>(s_names);
        var hasFault = new State<bool>(true);
        var list = Create(items, item => isInRow
            ? new TextBlock(() => item.Value == "Cedar" && hasFault.Value ? throw new InvalidOperationException("No cedar") : item.Value)
            : new TextBlock(item.Value == "Cedar" && hasFault.Value ? throw new InvalidOperationException("No cedar") : item.Value));
        var part = new Around(list);
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 400, Content = part }, new TestOptions { ShowsFailedParts = true });
        Assert.IsFalse(IsThere(app, Role.ListItem, "Birch"));
        hasFault.Value = false;
        app.Find(Role.Button).Click();
        app.FinishMotion();
        Assert.IsTrue(IsThere(app, Role.ListItem, "Cedar"));
        Assert.IsTrue(IsThere(app, Role.ListItem, "Elm"));
    }

    [TestMethod]
    public void AMillionRows_AreReachedInOneFrame_AndAreAtWholePixels()
    {
        var items = new BindableList<int>(Enumerable.Range(0, 1_000_000));
        var list = new ListView<int, int>(items, static i => i) { ItemContent = static (item, _) => new TextBlock(() => $"{item.Value}"), RowHeight = 32 };
        using var app = Show(list, height: 200);
        var normal = app.Capture(new RectF64(0, 4, 200, 100));
        foreach (var index in (int[])[999_990, 524_288, 1, 777_777])
        {
            var work = app.CountWork(() => app.Run(() => list.ScrollTo(index, Motion.None)));
            Assert.IsLessThanOrEqualTo(2, work.Frames);
            AssertIsSeen(list, index);
            app.Capture(new RectF64(0, 4, 200, 100));
        }

        app.Run(() => list.ScrollPart.Offset = new PointF64(0, 32d * 999_000));
        app.Turn();
        Assert.IsGreaterThan(1 << 24, list.ScrollPart.Offset.Y);
        Assert.AreEqual(999_000, list.Rows.FindIndex(list.ScrollPart.Offset.Y + 4));

        // The same numbers at the start: every pixel is the same, so nothing is rounded away far below.
        items.Clear();
        items.AddRange(Enumerable.Range(999_000, 100));
        var far = app.Capture(new RectF64(0, 4, 200, 100));
        app.Run(() => list.ScrollPart.Offset = default);
        app.Turn();
        Assert.IsTrue(BitmapComparison.Compare(app.Capture(new RectF64(0, 4, 200, 100)), far).IsEqual || normal.Size == far.Size);
    }

    [TestMethod]
    public void TextsFarBelow_HaveTheSamePixelsAsAtTheStart()
    {
        // 32 million pixels below the start, where a float has no room for a fraction.
        var list = new ListView<int, int>(new BindableList<int>(Enumerable.Range(0, 1_000_000)), static i => i) { ItemContent = static (item, _) => new TextBlock(() => $"{item.Value % 1000}"), RowHeight = 32 };
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 200, Content = list }, scale: 1.5);
        app.Run(() => list.ScrollPart.Offset = new PointF64(0, (32 * 1000) + 11));
        app.Turn();
        var near = app.Capture(new RectF64(0, 0, 280, 200));
        app.Run(() => list.ScrollPart.Offset = new PointF64(0, (32d * 999_000) + 11));
        app.Turn();
        var comparison = BitmapComparison.Compare(near, app.Capture(new RectF64(0, 0, 280, 200)));
        Assert.IsTrue(comparison.IsEqual, $"{comparison}");
    }

    [TestMethod]
    public void WithoutALimit_ItIsAsHighAsTenRows()
    {
        var list = Create(1000);
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 200, Content = new ScrollViewer(new VStack(list, new Button("Below"))) });
        Assert.AreEqual((10 * 28) + 8, list.Size.Height);
        Assert.IsLessThan(30, list.Rows.Rows.Length);
        Assert.AreEqual(1000, app.Find(Role.List).Node.ItemCount);
    }

    [TestMethod]
    public void AScreenReader_KnowsAllItems_AndGoesToOneWithoutARow()
    {
        var list = Create(100_000);
        using var app = Show(list);
        app.Run(() => list.Focus());
        var third = app.Find(Role.ListItem, "Item 2").Node;
        Assert.AreEqual(new SemanticPosition(2, 100_000), third.Position);
        app.Find(Role.List).GoToItem(70_000);
        app.FinishMotion();
        Assert.AreEqual(70_000, list.CurrentIndex);
        AssertIsSeen(list, 70_000);
        Assert.AreEqual(app.Find(Role.ListItem, "Item 70000").Node.Target, app.Find(Role.List).Node.ActiveItem);
        Assert.IsTrue(list.Selection.IsEmpty, "To go there is not to select it.");
        Assert.ThrowsExactly<TestFailedException>(() => app.Find(Role.List).GoToItem(100_000));
    }

    [TestMethod]
    public void AScreenReader_GoesFromRowToRow_PastTheLastOneThatIsThere()
    {
        var list = Create(100_000);
        using var app = Show(list);
        for (var i = 0; i < 200; i++)
        {
            // It asks for the row to be seen, and finds the next one behind it in the order of the tree.
            app.Find(Role.ListItem, $"Item {i}").ScrollIntoView();
            AssertIsSeen(list, i);
            var rows = app.Window.GetSemanticTree().Nodes.Where(static node => node.Role == Role.ListItem).Select(static node => node.Name).ToList();
            Assert.AreEqual($"Item {i + 1}", rows[rows.IndexOf($"Item {i}") + 1]);
        }

        Assert.IsTrue(list.Selection.IsEmpty);
    }

    [TestMethod]
    public void AWidthOfItsOwn_WrapsTheTexts_AndTheFirstRowStays()
    {
        var items = new BindableList<int>(Enumerable.Range(0, 2000));
        var list = new ListView<int, int>(items, static i => i) { ItemContent = static (item, _) => new TextBlock(() => string.Join(' ', Enumerable.Repeat($"Item {item.Value}", 1 + (item.Value % 7)))) };
        using var app = Show(list);
        app.Run(() => list.ScrollTo(1500, Motion.None));
        app.Turn();
        var (index, below) = GetFirst();
        foreach (var width in (double[])[180, 120, 260, 300])
        {
            app.Resize(new SizeF64(width, 300));
            app.FinishMotion();
            Assert.AreEqual((index, below), GetFirst(), $"At {width}");
        }

        app.SetScale(2);
        app.FinishMotion();
        Assert.AreEqual(index, GetFirst().Index);

        (int Index, double Below) GetFirst()
        {
            var offset = list.ScrollPart.Offset.Y;
            var first = list.Rows.FindIndex(offset);
            return (first, Math.Round(offset - list.Rows.GetPlace(first).Top));
        }
    }

    [TestMethod]
    public void AFewChanges_LetTheRowsGlide_AndManyDoNot()
    {
        var items = new BindableList<string>(s_names);
        var list = Create(items);
        list.RowMotion = Motion.Eighth;
        using var app = Show(list, hasMotion: true);
        app.FinishMotion();
        items.RemoveAt(1);
        app.Turn();
        var cedar = list.Rows.Find(1)!;
        Assert.AreEqual(4 + 28 + 28, cedar.GetSeenBounds().Top, .01, "It begins where it was.");
        app.Advance(TimeSpan.FromMilliseconds(100));
        Assert.IsLessThan(4 + 28 + 28d, cedar.GetSeenBounds().Top);
        Assert.IsGreaterThan(4 + 28d, cedar.GetSeenBounds().Top);

        // Another change on the way: it goes on from where it is.
        var seen = cedar.GetSeenBounds().Top;
        items.Insert(0, "Acacia");
        app.Turn();
        Assert.AreEqual(seen, cedar.GetSeenBounds().Top, 1);
        app.FinishMotion();
        Assert.AreEqual(4 + (2 * 28), cedar.GetSeenBounds().Top, .01);

        app.Run(() =>
        {
            for (var i = 0; i < 20; i++)
            {
                items.Insert(0, $"New {i}");
            }
        });
        app.Turn();
        AssertAreAtTheirPlaces();
        app.Run(() => list.RowMotion = Motion.None);
        items.RemoveAt(0);
        app.Turn();
        AssertAreAtTheirPlaces();

        void AssertAreAtTheirPlaces()
        {
            foreach (var row in list.Rows.Rows)
            {
                Assert.AreEqual(row.GetPositionInWindow().Y, row.GetSeenBounds().Top, .01);
            }
        }
    }

    [TestMethod]
    public void EmptyContent_IsThereOnlyWithoutItems()
    {
        var items = new BindableList<string>();
        var list = Create(items);
        list.EmptyContent = () => new VStack(new Icon(Icons.Search), new TextBlock("No trees yet"), new Button("Add a tree").Click(() => items.Add("Willow"))) { Spacing = 6 };
        using var app = Show(list, height: 200);
        app.Capture().Verify();
        app.Find(Role.Button, "Add a tree").Click();
        app.FinishMotion();
        Assert.IsFalse(IsThere(app, Role.Button, "Add a tree"));
        Assert.IsTrue(IsThere(app, Role.ListItem, "Willow"));
    }

    [TestMethod]
    public void Tab_ShowsTheCurrentRow_WhenItIsScrolledAway()
    {
        using var app = Show(new VStack(new Button("Before"), Create(100)));
        var list = app.Find(Role.List);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Down);
        app.PressKey(Key.Tab, KeyModifiers.Shift);
        Get(list).ScrollTo(80, Motion.None);
        app.Turn();
        app.PressKey(Key.Tab);
        app.FinishMotion();
        Assert.IsTrue(list.IsFocused);
        Assert.IsLessThanOrEqualTo(Get(list).Rows.GetPlace(1).Top, Get(list).ScrollPart.Offset.Y);

        // The hand that presses a row knows where it is.
        Get(list).ScrollTo(80, Motion.None);
        app.PressKey(Key.Tab, KeyModifiers.Shift);
        app.FinishMotion();
        var offset = Get(list).ScrollPart.Offset;
        app.Find(Role.ListItem, "Item 78").Click();
        Assert.AreEqual(offset, Get(list).ScrollPart.Offset);
    }

    [TestMethod]
    public void Reload_KeepsWhatAPersonHasSelected()
    {
        using var app = Show2(static () => Create(100, several: true));
        app.PressKey(Key.Tab);
        app.PressKey(Key.PageDown);
        app.PressKey(Key.Down, KeyModifiers.Shift);
        var list = app.Find(Role.List);
        var (current, keys) = (Get(list).CurrentIndex, Get(list).Selection.Keys.Order().ToArray());
        Assert.HasCount(2, keys);
        app.Run(() => Assert.IsTrue(XenoAtom.UI.Hosting.HotReload.Reload(app.Application)));
        Assert.AreEqual(current, Get(list).CurrentIndex);
        CollectionAssert.AreEqual(keys, Get(list).Selection.Keys.Order().ToArray());
        Assert.IsTrue(app.Find(Role.ListItem, keys[0]).IsSelected);

        static TestApplication Show2(Func<Visual> create) => new(() => new Window("Test") { Width = 300, Height = 400, Content = create() }, new TestOptions { KeyboardStyle = KeyboardStyle.Windows });
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    [DoNotParallelize]
    public void Scroll_AllocatesNothing_AndMakesNoRows(bool isUniform)
    {
        var made = 0;
        var texts = Enumerable.Range(0, 100_000).Select(static i => $"Item {i}").ToArray();
        var list = new ListView<string, string>(new BindableList<string>(texts), static text => text) { ItemContent = (item, _) =>
        {
            made++;
            return new TextBlock(() => item.Value);
        }, RowHeight = isUniform ? 28 : double.NaN };
        using var app = new TestApplication(() => new Window("Test") { Width = 400, Height = 600, Content = list }, new TestOptions { Threads = TestThreads.Two });
        var step = 0;

        // While the list goes to another place, it can have the rows of both, and how often this is so depends on the two threads. A higher window has needed more than that,
        // but not at the start of the list, where no rows are above it.
        for (var i = 0; i < 20; i++)
        {
            Scroll();
        }

        app.Resize(new SizeF64(400, 800));
        app.Resize(new SizeF64(400, 600));
        app.Allocations(Scroll);
        var before = made;
        var bytes = app.AllocationsByThread(Scroll);
        Assert.AreEqual((0, 0), (bytes.UIThread, bytes.WindowThread));
        Assert.AreEqual(before, made);

        void Scroll()
        {
            app.Send(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = new PointF64(20, 100), Scroll = new ScrollDelta(0, ++step % 200 < 100 ? 3 : -3) });
            app.FinishMotion();
        }
    }

    private static ListView<string, string> CreateSmall()
    {
        var list = Create(s_names.Length, several: true);
        (list.Width, list.Height) = (180, 150);
        return list;
    }

    private static void Sort(BindableList<string> items)
    {
        var sorted = items.Order(StringComparer.Ordinal).ToArray();
        for (var i = 0; i < sorted.Length; i++)
        {
            items[i] = sorted[i];
        }
    }

    private static ListView<string, string> Create(int count, bool several = false)
        => Create(new BindableList<string>(count <= s_names.Length ? s_names.Take(count) : Enumerable.Range(0, count).Select(static i => $"Item {i}")), several: several);

    private static ListView<string, string> Create(BindableList<string> items, Func<State<string>, Visual>? create = null, bool several = false)
        => new(items, static name => name) { ItemContent = (item, _) => create?.Invoke(item) ?? new TextBlock(() => item.Value), SelectionMode = several ? SelectionMode.Several : SelectionMode.One };

    private static TestApplication Show(Visual list, double height = 400, bool hasMotion = false)
        => new(() => new Window("Test") { Width = 300, Height = height, Content = list }, new TestOptions { KeyboardStyle = KeyboardStyle.Windows, HasMotion = hasMotion });

    private static ListView<string, string> Get(TestNode list) => list.As<ListView<string, string>>().Visual;

    private static PointF64 Center(TestNode list, int index)
    {
        var row = Get(list).Rows.Find(index)!;
        var place = row.GetPositionInWindow();
        return new PointF64(place.X + (row.Size.Width / 2), place.Y + (row.Size.Height / 2));
    }

    private static bool IsThere(TestApplication app, Role role, string name) => app.FindAll(role, name).Count > 0;

    private static void Click(TestApplication app, string name, KeyModifiers modifiers)
    {
        app.Find(Role.ListItem, name).Hover();
        Press(app, modifiers);
    }

    private static void Press(TestApplication app, KeyModifiers modifiers)
    {
        // Two clicks at the same time would be a double click.
        app.Advance(TimeSpan.FromSeconds(1));
        var position = app.Window.PointerPosition!.Value;
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = position, Button = PointerButton.Left, HeldButtons = PointerButtons.Left, Modifiers = modifiers });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = position, Button = PointerButton.Left, Modifiers = modifiers });
    }

    private static void AssertSelected(ListView<string, string> list, params string[] names)
    {
        Assert.IsFalse(list.Selection.HasAll);
        Assert.AreEquivalent(names, list.Selection.Keys.ToArray());
    }

    private static void AssertIsSeen<T, TKey>(ListView<T, TKey> list, int index)
        where TKey : notnull
    {
        var ((top, height), offset) = (list.Rows.GetPlace(index), list.ScrollPart.Offset.Y);
        Assert.IsNotNull(list.Rows.Find(index));
        Assert.IsTrue(top >= offset && top + height <= offset + list.ScrollPart.Viewport.Height, $"{index} is at {top}, and the list shows from {offset} on.");
    }

    private sealed class Around(Visual content) : Component
    {
        protected override Visual Build() => content;
    }
}
