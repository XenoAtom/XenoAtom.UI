// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A list whose items are in groups with a header each.</summary>
[TestClass]
public sealed class ListGroupTests
{
    private const double Height = 28;
    private const double Padding = 4;

    [TestMethod]
    public void TheGroups_HaveAHeaderEach_InTheOrderOfTheirNames()
    {
        using var app = Show(Create(["b1", "a1", "b2", "a2", "c1"]));
        Assert.AreSequenceEqual(["a (2)", "a1", "a2", "b (2)", "b1", "b2", "c (1)", "c1"], GetRows(app));
    }

    [TestMethod]
    public void AListWithGroups_KeepsTheContract() => ControlContract.Verify(static probe => CreateTrees().OnSelectionChanged(probe.Acted), new ContractOptions
    {
        Change = static control =>
        {
            var selection = ((ListView<string, string>)control).Selection;
            selection.Set(selection.Contains("Birch") ? "Cedar" : "Birch");
        },
    });

    [TestMethod]
    public void AListWithGroups_LooksLikeTimbre() => StateSheet.Capture(static () => CreateTrees(), new StateSheetOptions
    {
        Scale = 1,
        Skins = [Skin.Default, new DraftSkin()],
        States =
        [
            ControlState.Normal,
            new("Selected", static (_, node) => Get(node).Selection.Set("Birch")),
            new("Below the header", static (_, node) => Get(node).ScrollPart.Offset = new PointF64(0, 46)),
            new("Pushed away", static (_, node) => Get(node).ScrollPart.Offset = new PointF64(0, 128)),
            new("Disabled", static (_, node) => Get(node).IsEnabled = false),
        ],
    }).Verify();

    [TestMethod]
    public void TheGroupOrder_PutsTheGroupsInAnotherOne()
    {
        using var app = Show(new ListView<string, string>(new BindableList<string>(["a1", "c1", "b1"]), static s => s) { ItemContent = static (s, _) => new TextBlock(() => s.Value), ItemGroup = static s => s[..1], GroupOrder = static (a, b) => string.CompareOrdinal(b, a), GroupHeader = CreateHeader });
        Assert.AreSequenceEqual(["c (1)", "c1", "b (1)", "b1", "a (1)", "a1"], GetRows(app));
    }

    [TestMethod]
    public void TheKeys_GoPastTheHeaders()
    {
        var list = Create(["a1", "a2", "b1"]);
        using var app = Show(list);
        app.Run(() => list.Focus());
        app.PressKey(Key.Home);
        Assert.AreSequenceEqual(["a1"], list.Selection.Keys);
        app.PressKey(Key.Down);
        app.PressKey(Key.Down);
        Assert.AreSequenceEqual(["b1"], list.Selection.Keys);
        app.PressKey(Key.Down);
        Assert.AreSequenceEqual(["b1"], list.Selection.Keys);
        app.PressKey(Key.Up);
        Assert.AreSequenceEqual(["a2"], list.Selection.Keys);
        list.SelectionMode = SelectionMode.Several;
        app.PressKey(Key.Down, KeyModifiers.Shift);
        Assert.AreEquivalent(["a2", "b1"], list.Selection.Keys);
    }

    [TestMethod]
    public void AClickOnAHeader_SelectsNothing()
    {
        var list = Create(["a1", "b1"]);
        using var app = Show(list);
        app.Find(Role.Heading, "b (1)").Click();
        Assert.IsTrue(list.Selection.IsEmpty);
        Assert.AreEqual(-1, list.CurrentIndex);
    }

    [TestMethod]
    public void Items_ComeAndGo_WithTheirGroup()
    {
        var items = new BindableList<string>(["a1", "c1"]);
        var list = Create(items);
        using var app = Show(list);
        app.Find(Role.ListItem, "c1").Click();
        app.Run(() => items.AddRange(["b1", "c2"]));
        Assert.AreSequenceEqual(["a (1)", "a1", "b (1)", "b1", "c (2)", "c1", "c2"], GetRows(app));
        Assert.AreEqual(5, list.CurrentIndex);
        app.Run(() => items.Remove("a1"));
        Assert.AreSequenceEqual(["b (1)", "b1", "c (2)", "c1", "c2"], GetRows(app));
        app.Run(() => items.Remove("c1"));
        Assert.AreSequenceEqual(["b (1)", "b1", "c (1)", "c2"], GetRows(app));
        Assert.IsTrue(list.TryGetCurrent(out var current) && current == "c2", $"{current}");
        app.Run(items.Clear);
        Assert.IsEmpty(GetRows(app));
    }

    [TestMethod]
    public void AScreenReader_HearsTheItems_WithoutTheHeaders()
    {
        var list = Create(["a1", "a2", "b1"]);
        using var app = Show(list);
        Assert.AreEqual(3, app.Find(Role.List).Node.ItemCount);
        Assert.AreEqual(new SemanticPosition(2, 3), app.Find(Role.ListItem, "b1").Node.Position);
        app.Find(Role.List).GoToItem(2);
        Assert.AreEqual(4, list.CurrentIndex);
    }

    [TestMethod]
    [DataRow(TestThreads.One)]
    [DataRow(TestThreads.Two)]
    public void TheHeader_StaysAtTheTop_UntilTheNextOnePushesItAway(TestThreads threads)
    {
        var list = Create(Enumerable.Range(0, 60).Select(static i => $"{(char)('a' + (i / 20))}{i}"));
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 240, Content = list }, new TestOptions { Threads = threads });
        Assert.AreEqual(Padding, GetTop("a (20)"));
        Scroll(300);
        Assert.AreEqual(0, GetTop("a (20)"));

        // The second group begins after 21 rows.
        var second = Padding + (21 * Height);
        Scroll(second - 10);
        Assert.AreEqual(10 - Height, GetTop("a (20)"), .001);
        Assert.AreEqual(10, GetTop("b (20)"), .001);
        Scroll(second + 100);
        Assert.AreEqual(0, GetTop("b (20)"), .001);

        double GetTop(string name) => app.Find(Role.Heading, name).Node.Bounds.Top;

        void Scroll(double offset) => app.Run(() => list.ScrollPart.Offset = new PointF64(0, offset));
    }

    [TestMethod]
    public void TheHeader_IsWhereTheLayoutSays_InThePicture_AlsoOnItsWay()
    {
        var list = Create(Enumerable.Range(0, 60).Select(static i => $"{(char)('a' + (i / 20))}{i}"));
        using var app = Show(list);
        var top = app.Capture(new RectF64(0, Padding, 200, Padding + Height));
        app.Run(() => list.ScrollPart.ScrollTo(new PointF64(0, 200), Motion.Quarter));
        for (var i = 0; i < 4; i++)
        {
            app.Advance(TimeSpan.FromMilliseconds(50));
            Assert.IsTrue(BitmapComparison.Compare(top, app.Capture(new RectF64(0, 0, 200, Height))).IsEqual, $"{list.ScrollPart.Scroller!.GetOffsetOnWay()}");
        }

        app.FinishMotion();
        Assert.IsTrue(BitmapComparison.Compare(top, app.Capture(new RectF64(0, 0, 200, Height))).IsEqual);
    }

    [TestMethod]
    public void TheCurrentRow_IsNeverBelowTheHeader()
    {
        var list = Create(Enumerable.Range(0, 60).Select(static i => $"{(char)('a' + (i / 20))}{i:00}"));
        using var app = Show(list);
        app.Run(() => list.Focus());
        app.PressKey(Key.End);
        for (var i = 58; i >= 0; i--)
        {
            app.PressKey(Key.Up);
            app.FinishMotion();
            var bounds = app.Find(Role.ListItem, $"{(char)('a' + (i / 20))}{i:00}").Node.Bounds;
            Assert.IsGreaterThanOrEqualTo(Height - .001, bounds.Top, $"{i}");
        }

        Assert.AreEqual(0, list.ScrollPart.Offset.Y);
    }

    [TestMethod]
    public void AClickAtTheTop_HitsTheHeader_AndNotTheRowBelowIt()
    {
        var pressed = 0;
        var list = new ListView<string, string>(new BindableList<string>(Enumerable.Range(0, 60).Select(static i => $"a{i}")), static s => s)
        {
            ItemContent = static (s, _) => new TextBlock(() => s.Value),
            ItemGroup = static s => s[..1],
            GroupHeader = _ => new Button("All").Click(() => pressed++),
        };
        using var app = Show(list);
        app.Run(() => list.ScrollPart.Offset = new PointF64(0, 300));
        app.Find(Role.Button, "All").Click();
        Assert.AreEqual(1, pressed);
        Assert.IsTrue(list.Selection.IsEmpty);
    }

    [TestMethod]
    public void AScrollThroughManyGroups_AllocatesNothing()
    {
        var list = new ListView<int, int>(new BindableList<int>(Enumerable.Range(0, 3000)), static i => i) { ItemContent = static (_, _) => new TextBlock("here"), RowHeight = Height, ItemGroup = static i => s_names[i / 10], GroupHeader = static _ => new TextBlock("group") };
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 240, Content = list }, new TestOptions { Threads = TestThreads.Two });
        var step = 0;
        void Scroll() => app.Run(() => list.ScrollPart.Offset = new PointF64(0, ++step * 370 % 80_000));
        for (var i = 0; i < 230; i++)
        {
            Scroll();
        }

        var bytes = app.AllocationsByThread(Scroll);
        Assert.AreEqual((0L, 0L), ((long)bytes.UIThread, (long)bytes.WindowThread));
    }

    private static readonly string[] s_names = [.. Enumerable.Range(0, 300).Select(static i => $"{i:000}")];

    private static ListView<string, string> Create(IEnumerable<string> items) => Create(new BindableList<string>(items));

    private static ListView<string, string> Create(BindableList<string> items)
        => new(items, static s => s) { ItemContent = static (s, _) => new TextBlock(() => s.Value), ItemGroup = static s => s[..1], GroupHeader = CreateHeader, RowMotion = Motion.None };

    private static ListView<string, string> CreateTrees()
        => new(new BindableList<string>(["Fir", "Birch", "Pine", "Cedar", "Elm", "Ash", "Larch", "Oak"]), static name => name)
        {
            ItemContent = static (item, _) => new TextBlock(() => item.Value),
            Name = "Trees",
            Width = 170,
            Height = 132,
            ItemGroup = static name => name is "Fir" or "Pine" or "Cedar" or "Larch" ? "Needles" : "Leaves",
            ItemOrder = string.CompareOrdinal,
        };

    private static ListView<string, string> Get(TestNode list) => list.As<ListView<string, string>>().Visual;

    private static Visual CreateHeader(State<ListGroup> group) => new TextBlock(() => $"{group.Value.Name} ({group.Value.Count})") { Kind = TextKind.Body };

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 300, Height = 240, Content = content });

    private static string?[] GetRows(TestApplication app) => [.. app.Inspector.Capture(default).Nodes.Where(static node => node.Role is Role.ListItem or Role.Heading).Select(static node => node.Name)];
}
