// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text.Json;
using XenoAtom.UI.Docking;

namespace XenoAtom.UI.Tests;

/// <summary>The layout of a docking area as a value, without a view.</summary>
[TestClass]
public sealed class DockLayoutTests
{
    private static DockLayout Ide => new DockLayout(new DockGroup("a.cs", "b.cs", "c.cs"))
        .WithTools(DockSide.Left, DockSplit.Column(new DockGroup("files", "search"), "outline"), 260)
        .WithTools(DockSide.Bottom, new DockGroup("problems", "output"), 200);

    [TestMethod]
    public void Move_BesideAGroup_GivesItTheHalf()
    {
        var layout = Ide.Move("b.cs", DockPlace.Beside("a.cs", DockSide.Right));
        AssertLayout("documents row([a.cs*, c.cs] | [b.cs*])\nleft 260 column([files*, search] | [outline*])\nbottom 200 [problems*, output]", layout);

        // The third one gets the half of its neighbor, in the same split.
        layout = layout.Move("c.cs", DockPlace.Beside("b.cs", DockSide.Left));
        var split = (DockSplit)layout.Documents;
        Assert.AreEqual("row([a.cs*] | [c.cs*] | [b.cs*])", split.ToString());
        CollectionAssert.AreEqual(new[] { 0.5, 0.25, 0.25 }, split.Shares);

        // Below is another direction, so it is a split in the split.
        layout = layout.Move("a.cs", DockPlace.Beside("b.cs", DockSide.Bottom));
        Assert.AreEqual("row([c.cs*] | column([b.cs*] | [a.cs*]))", layout.Documents.ToString());
        CollectionAssert.AreEqual(new[] { 0.5, 0.5 }, ((DockSplit)layout.Documents).Shares);
    }

    [TestMethod]
    public void Move_IntoARow_GoesBeforeATab()
    {
        Assert.AreEqual("[c.cs*, a.cs, b.cs]", Ide.Move("c.cs", DockPlace.Before("a.cs")).Documents.ToString());
        Assert.AreEqual("[b.cs, c.cs, a.cs*]", Ide.Move("a.cs", DockPlace.With("b.cs")).Documents.ToString());
        Assert.AreEqual("[a.cs, b.cs*, c.cs]", Ide.Move("b.cs", DockPlace.Before("c.cs")).Documents.ToString());

        // A tool can go to the documents.
        Assert.AreEqual("[a.cs, outline*, b.cs, c.cs]", Ide.Move("outline", DockPlace.Before("b.cs")).Documents.ToString());
    }

    [TestMethod]
    public void Move_ToItsOwnPlace_IsTheSameLayout()
    {
        var layout = Ide.Activate("outline");
        Assert.AreSame(layout, layout.Move("outline", DockPlace.With("outline")));
        Assert.AreSame(layout, layout.Move("outline", DockPlace.Beside("outline", DockSide.Left)));
        Assert.AreSame(layout, layout.Move("unknown", DockPlace.Documents));
    }

    [TestMethod]
    public void Edge_MakesTheSideWider_AndGivesItBack()
    {
        var layout = Ide.Move("c.cs", DockPlace.Edge(DockSide.Left, 140));
        Assert.AreEqual(400, layout[DockSide.Left]!.Length);
        Assert.AreEqual("row([c.cs*] | column([files*, search] | [outline*]))", layout[DockSide.Left]!.Content.ToString());
        Assert.AreEqual(0.35, ((DockSplit)layout[DockSide.Left]!.Content).Shares[0], 1e-9);

        layout = layout.Move("c.cs", DockPlace.Documents);
        Assert.AreEqual(260, layout[DockSide.Left]!.Length, 1e-9);

        // A side without tools gets its own.
        layout = Ide.Move("outline", DockPlace.Edge(DockSide.Right));
        Assert.AreEqual("[outline*]", layout[DockSide.Right]!.Content.ToString());
        Assert.AreEqual("[files*, search]", layout[DockSide.Left]!.Content.ToString());
    }

    [TestMethod]
    public void MoveGroup_TakesAllItsTabs()
    {
        var layout = Ide.MoveGroup("search", DockPlace.Edge(DockSide.Right));
        Assert.AreEqual("[files*, search]", layout[DockSide.Right]!.Content.ToString());

        // The group is the same one, so a view can move it.
        Assert.AreEqual(GetGroupId(layout, "files"), GetGroupId(layout.MoveGroup("files", DockPlace.Edge(DockSide.Top)), "files"));

        // Also when it was all that is in the middle, which stays as another one.
        layout = Ide.MoveGroup("a.cs", DockPlace.Window(new SizeF64(600, 400)));
        Assert.AreEqual(GetGroupId(layout, "a.cs"), GetGroupId(layout.Activate("b.cs"), "a.cs"));
        Assert.AreNotEqual(GetGroupId(layout, "a.cs"), layout.Documents.Id);

        Assert.AreEqual("[a.cs, files*, search, b.cs, c.cs]", Ide.MoveGroup("files", DockPlace.Before("b.cs")).Documents.ToString());

        static int GetGroupId(DockLayout layout, string key) => layout.GroupOf(key)!.Id;
    }

    [TestMethod]
    public void Close_KeepsThePlace_AndRemoveDoesNot()
    {
        var layout = Ide.Close("outline");
        Assert.AreEqual("column([files*, search] | [outline (closed)])", layout[DockSide.Left]!.Content.ToString());
        Assert.IsTrue(layout.Find("outline")!.Value.IsClosed);
        Assert.AreEqual(Ide.Activate("outline"), layout.Show("outline"));

        layout = Ide.Remove("outline");
        Assert.AreEqual("[files*, search]", layout[DockSide.Left]!.Content.ToString());
        Assert.IsNull(layout.Find("outline"));

        // The middle stays.
        layout = Ide.Remove("a.cs").Remove("b.cs").Remove("c.cs");
        Assert.AreEqual("[]", layout.Documents.ToString());
        Assert.AreEqual("[d.cs*]", layout.Show("d.cs", DockPlace.Documents).Documents.ToString());
    }

    [TestMethod]
    public void Remove_OpensTheTabThatWasUsedBefore()
    {
        var layout = Ide.Activate("a.cs").Activate("c.cs");
        Assert.AreEqual("[a.cs*, b.cs]", layout.Remove("c.cs").Documents.ToString());

        // Without one it is the next tab, and at the end the one before.
        layout = Ide.WithItem("a.cs");
        Assert.AreEqual("[b.cs*, c.cs]", layout.Remove("a.cs").Documents.ToString());
        layout = new DockLayout(new DockGroup("only", "last")).Show("last");
        Assert.AreEqual("[only*]", layout.Remove("last").Documents.ToString());
    }

    [TestMethod]
    public void Show_APreview_GivesItsTabToTheNext()
    {
        var layout = Ide.Show(new DockItem("x.cs") { IsPreview = true }, DockPlace.Before("b.cs"));
        Assert.AreEqual("[a.cs, x.cs*, b.cs, c.cs]", layout.Documents.ToString());

        layout = layout.Show(new DockItem("y.cs") { IsPreview = true }, DockPlace.Documents);
        Assert.AreEqual("[a.cs, y.cs*, b.cs, c.cs]", layout.Documents.ToString());

        // Looked at again it is still one, and opened for good it stays.
        Assert.IsTrue(layout.Show(new DockItem("y.cs") { IsPreview = true }, DockPlace.Documents).Find("y.cs")!.Value.IsPreview);
        layout = layout.Show("y.cs", DockPlace.Documents);
        Assert.IsFalse(layout.Find("y.cs")!.Value.IsPreview);
        layout = layout.Show(new DockItem("z.cs") { IsPreview = true }, DockPlace.Documents);
        Assert.AreEqual("[a.cs, y.cs, b.cs, c.cs, z.cs*]", layout.Documents.ToString());

        // Who moves it wants to keep it.
        Assert.IsFalse(layout.Move("z.cs", DockPlace.Before("a.cs")).Find("z.cs")!.Value.IsPreview);
    }

    [TestMethod]
    public void MoveGroup_WithAPreviewOntoAnother_KeepsBoth()
    {
        var layout = new DockLayout(new DockGroup(new DockItem("a") { IsPreview = true })).Show(new DockItem("b") { IsPreview = true }, DockPlace.Beside("a", DockSide.Right));
        layout = layout.MoveGroup("b", DockPlace.With("a"));
        Assert.AreEqual("[a, b*]", layout.Documents.ToString());
        Assert.AreEqual(1, layout.Items.Count(item => item.IsPreview));
    }

    [TestMethod]
    public void Pinned_ComesFirst()
    {
        var layout = Ide.WithItem(new DockItem("c.cs") { IsPinned = true });
        Assert.AreEqual("[c.cs, a.cs*, b.cs]", layout.Documents.ToString());
        Assert.AreEqual("[c.cs, b.cs*, a.cs]", layout.Move("b.cs", DockPlace.Before("c.cs")).Documents.ToString());
    }

    [TestMethod]
    public void Add_StaysBehindTheOpenTab()
    {
        var layout = Ide.Add("d.cs", DockPlace.With("a.cs"));
        Assert.AreEqual("[a.cs*, b.cs, c.cs, d.cs]", layout.Documents.ToString());
        Assert.AreEqual(0, layout.Recent.Length);
    }

    [TestMethod]
    public void Documents_IsTheGroupThatWasUsedLast()
    {
        var layout = Ide.Move("c.cs", DockPlace.Beside("a.cs", DockSide.Right)).Activate("a.cs").Activate("files");
        Assert.AreEqual("row([a.cs, b.cs, d.cs*] | [c.cs*])", layout.Show("d.cs", DockPlace.Documents).Documents.ToString());
        Assert.AreEqual("row([a.cs*, b.cs] | [c.cs, d.cs*])", layout.Activate("c.cs").Show("d.cs", DockPlace.Documents).Documents.ToString());
    }

    [TestMethod]
    public void Fold_IsForToolsOnly()
    {
        var layout = Ide.Fold("files", true);
        Assert.IsTrue(layout.GroupOf("search")!.IsFolded);
        Assert.IsFalse(layout.GroupOf("outline")!.IsFolded);
        Assert.IsTrue(layout.Activate("search").GroupOf("search")!.IsFolded, "It opens above the content and stays folded.");
        Assert.IsFalse(layout.Show("search").GroupOf("search")!.IsFolded);

        Assert.IsFalse(Ide.Fold("a.cs", true).GroupOf("a.cs")!.IsFolded);
        Assert.IsFalse(layout.MoveGroup("files", DockPlace.DocumentsEdge(DockSide.Left)).GroupOf("files")!.IsFolded);

        layout = Ide.Fold(DockSide.Left, true);
        Assert.IsTrue(layout.GroupOf("files")!.IsFolded && layout.GroupOf("outline")!.IsFolded);
        Assert.AreEqual(Ide, layout.Fold(DockSide.Left, false));
    }

    [TestMethod]
    public void Windows_HaveNamesThatStay()
    {
        var layout = Ide.Move("a.cs", DockPlace.Window(new SizeF64(600, 400))).Move("b.cs", DockPlace.Floating(RectF64.FromSize(10, 20, 300, 200)));
        Assert.AreEqual("window-1", layout.WindowOf("a.cs")!.Id);
        Assert.AreEqual("window-2", layout.WindowOf("b.cs")!.Id);
        Assert.AreEqual(new PointF64(10, 20), layout.WindowOf("b.cs")!.Place);

        // The last pane that leaves closes the window. The other one keeps its name, and a new one does not get it.
        layout = layout.Move("a.cs", DockPlace.Documents);
        Assert.AreEqual(1, layout.Windows.Length);
        Assert.AreEqual("window-2", layout.WindowOf("b.cs")!.Id);
        Assert.AreEqual("window-1", layout.Move("c.cs", DockPlace.Window(new SizeF64(600, 400))).WindowOf("c.cs")!.Id);
    }

    [TestMethod]
    public void Maximize_EndsWithItsPane()
    {
        var layout = Ide.Maximize("b.cs");
        Assert.AreEqual((DockKey)"b.cs", layout.Maximized);
        Assert.IsNull(layout.Remove("b.cs").Maximized);
        Assert.IsNull(layout.Move("b.cs", DockPlace.Window(new SizeF64(600, 400))).Maximized);
        Assert.IsNull(layout.Maximize(null).Maximized);
    }

    [TestMethod]
    public void WithDocumentsOf_MovesOnlyTheTools()
    {
        var debug = new DockLayout(new DockGroup("old.cs", "welcome")).WithTools(DockSide.Right, new DockGroup("locals", "files"), 300);
        var edit = Ide.Move("b.cs", DockPlace.Beside("a.cs", DockSide.Right)).Move("c.cs", DockPlace.Window(new SizeF64(600, 400)));
        var layout = debug.WithDocumentsOf(edit, key => key.Name.EndsWith(".cs", StringComparison.Ordinal));
        AssertLayout("documents row([a.cs*, welcome] | [b.cs*])\nright 300 [locals*, files]\nwindow window-1 [c.cs*]", layout);
        CollectionAssert.AreEqual(new DockKey[] { "c.cs", "b.cs" }, layout.Recent);
    }

    [TestMethod]
    public void WithNewToolsOf_PutsThemBesideTheirNeighbors()
    {
        // The older version had no outline and no search, and the user has moved the files to the right and closed the problems.
        var saved = new DockLayout("x.cs").WithTools(DockSide.Right, "files", 300).WithTools(DockSide.Bottom, new DockGroup(new DockItem("problems") { IsClosed = true }), 100);
        var layout = saved.WithNewToolsOf(Ide);
        AssertLayout("documents [x.cs*]\nright 300 column([files*, search] | [outline*])\nbottom 100 [problems (closed), output*]", layout);
        Assert.AreSame(layout, layout.WithNewToolsOf(Ide));

        // Without neighbors they go to their side.
        AssertLayout("documents [x.cs*]\nleft 260 column([files*, search] | [outline*])\nbottom 200 [problems*, output]", new DockLayout("x.cs").WithNewToolsOf(Ide));
    }

    [TestMethod]
    public void Json_KeepsEverything()
    {
        var layout = Ide.WithCorners(DockCorners.Bottom | DockCorners.TopRight)
            .Show(new DockItem(new DockKey("a.cs", 1)), DockPlace.Beside("a.cs", DockSide.Right))
            .Show(new DockItem("look \"here\" é.cs") { IsPreview = true }, DockPlace.Documents)
            .WithItem(new DockItem("b.cs") { IsPinned = true })
            .Close("search").Fold("problems", true)
            .Move("c.cs", DockPlace.Floating(RectF64.FromSize(1.5, 2, 300, 200)))
            .Maximize("b.cs");
        var json = layout.ToJson();
        var read = DockLayout.Parse(json);
        Assert.AreEqual(layout, read);
        Assert.AreEqual(json, read.ToJson());
        Assert.AreEqual(DockCorners.Bottom | DockCorners.TopRight, read.Corners);
    }

    [TestMethod]
    public void Json_IsTheSameInEachCulture()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            var layout = Ide.WithTools(DockSide.Left, "files", 260.5);
            StringAssert.Contains(layout.ToJson(), "260.5");
            Assert.AreEqual(layout, DockLayout.Parse(layout.ToJson()));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [TestMethod]
    public void Json_FromANewerApp_IsRead()
    {
        var layout = DockLayout.Parse("""{ "version": 1, "color": { "a": [1, 2] }, "documents": { "tabs": ["a", { "name": "b", "star": true }, "a"], "selected": "gone" }, "left": { "content": { "row": [{ "tabs": [] }, { "tabs": ["c", "b"] }], "shares": [1] } } }""");
        AssertLayout("documents [a*, b]\nleft 140 [c*]", layout);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("[]")]
    [DataRow("{")]
    [DataRow("""{ "version": 2 }""")]
    [DataRow("""{ "documents": 5 }""")]
    [DataRow("""{ "documents": { "tabs": [""] } }""")]
    [DataRow("""{ "documents": { "tabs": [{ "name": "a", "view": -1 }] } }""")]
    [DataRow("""{ "documents": { "tabs": [{ "name": "a", "pinned": "yes" }] } }""")]
    [DataRow("""{ "left": { "length": "wide" } }""")]
    [DataRow("{} {}")]
    public void Json_ThatIsNoLayout_IsRefused(string json)
    {
        Assert.ThrowsExactly<JsonException>(() => Parse(json));
        Assert.IsFalse(DockLayout.TryParse(json, out _));

        // The reader of .NET throws a class of its own.
        static void Parse(string json)
        {
            try
            {
                DockLayout.Parse(json);
            }
            catch (JsonException exception)
            {
                throw new JsonException(exception.Message);
            }
        }
    }

    [TestMethod]
    public void Parts_ThatDidNotChange_AreTheSameObjects()
    {
        var before = Ide;
        var after = before.Move("b.cs", DockPlace.Beside("a.cs", DockSide.Right));
        Assert.AreSame(before[DockSide.Left], after[DockSide.Left]);
        Assert.AreSame(before[DockSide.Bottom], after[DockSide.Bottom]);
        Assert.AreEqual(before.GroupOf("a.cs")!.Id, after.GroupOf("a.cs")!.Id);
    }

    private static void AssertLayout(string expected, DockLayout layout) => Assert.AreEqual(expected, layout.ToString());
}
