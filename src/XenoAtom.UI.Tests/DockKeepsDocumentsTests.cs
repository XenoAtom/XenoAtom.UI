// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Docking;

namespace XenoAtom.UI.Tests;

/// <summary>A document can have a text that is nowhere else, so none closes without a question.</summary>
[TestClass]
public sealed class DockKeepsDocumentsTests
{
    private static readonly UIStrings s_words = UIStrings.English;

    private static readonly DockLayout s_mixed = new DockLayout(new DockGroup("a.cs")).WithTools(DockSide.Left, new DockGroup("files", "b.cs"), 200);

    [TestMethod]
    public void ADocumentAtASide_GoesToTheOthers_WithAnotherLayout()
    {
        var next = DockStage.Ide.WithDocumentsOf(s_mixed, static key => key.Name.EndsWith(".cs", StringComparison.Ordinal));
        Assert.AreEqual("a.cs, b.cs", string.Join(", ", DockLayout.GroupsOf(next.Documents).Single().Items.Select(static item => item.Key)));
        Assert.AreEqual("files, outline", string.Join(", ", DockLayout.GroupsOf(next[DockSide.Left]!.Content).SelectMany(static group => group.Items).Select(static item => item.Key)));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ADocumentAtASide_StaysOpen_WhenTheLayoutChanges(bool resets)
    {
        using var ide = new DockStage(DockLayout.Empty);
        ide.Dock.AddLayout("edit", DockStage.Ide);
        ide.Dock.AddLayout("run", DockStage.Ide);
        ide.App.Turn();
        ide.App.Run(() => ide.Dock.Layout = ide.Dock.Layout.Move("b.cs", DockPlace.With("files")));
        ide.App.Turn();
        var content = ide.Content("b.cs");
        ide.App.Run(() =>
        {
            if (resets)
            {
                ide.Dock.ResetLayout();
            }
            else
            {
                ide.Dock.ShowLayout("run");
            }
        });
        ide.App.Turn();
        Assert.AreEqual("a.cs, b.cs", ide.Documents);
        Assert.AreSame(content, ide.Content("b.cs"));
        Assert.AreEqual(1, ide.Made.Count(static name => name == "b.cs"));
    }

    [TestMethod]
    public void TheNextGroupOfADocument_IsNeverOneOfTools()
    {
        using var ide = new DockStage(DockStage.Ide);
        ide.OpenMenu("b.cs");
        ide.App.Find(Role.MenuItem, s_words.MovePane).Click();
        Assert.IsEmpty(ide.App.FindAll(Role.MenuItem, s_words.NextGroup));
    }

    [TestMethod]
    public void TheNextGroupOfADocument_IsTheNextOneOfDocuments()
    {
        using var ide = new DockStage(DockStage.Ide);
        ide.App.Run(() => ide.Dock.Layout = ide.Dock.Layout.Show("c.cs", DockPlace.Beside("a.cs", DockSide.Right)));
        ide.App.Turn();
        ide.OpenMenu("c.cs");
        ide.App.Find(Role.MenuItem, s_words.MovePane).Click();
        ide.App.Find(Role.MenuItem, s_words.NextGroup).Click();
        Assert.AreEqual("a.cs, b.cs, c.cs", ide.Documents);
    }

    /// <summary>The tool is in front, and behind it are documents.</summary>
    [TestMethod]
    public void AGroupWithADocument_GoesToNoSide()
    {
        using var ide = new DockStage(new DockLayout(DockSplit.Row(new DockGroup("a.cs"), new DockGroup("outline", "b.cs"))).WithTools(DockSide.Left, new DockGroup("files"), 200));
        ide.App.MovePointer(new PointF64(ide.Tab("b.cs").GetPositionInWindow().X + ide.Tab("b.cs").Size.Width + 40, 12));
        ide.App.PointerDown();
        ide.App.MovePointer(new PointF64(600, 300));
        foreach (var point in (PointF64[])[new(995, 300), new(500, 596), new(100, 300), new(4, 300)])
        {
            ide.App.MovePointer(point);
            Assert.IsNull(ide.Dock.Bind.Previewed.Peek()!.SideOf("b.cs"), $"{point}");
        }

        ide.App.PointerUp();
    }

    /// <summary>Somebody has written in the preview since, and another file was looked at.</summary>
    [TestMethod]
    public void Undo_KeepsAPreviewThatStaysNow()
    {
        using var ide = new DockStage(DockStage.Ide);
        ide.Dock.Show(new DockItem("p.cs") { IsPreview = true }, DockPlace.Documents);
        Close(ide, "outline");
        ide.Dock.Find("p.cs")!.IsChanged = true;
        ide.App.Turn();
        ide.Dock.Show(new DockItem("q.cs") { IsPreview = true }, DockPlace.Documents);
        ide.App.Turn();
        Assert.AreEqual("a.cs, b.cs, p.cs, q.cs", ide.Documents);
        ide.App.Run(() => ide.Dock.Undo());
        ide.App.Turn();
        Assert.AreEqual("a.cs, b.cs, p.cs, q.cs", ide.Documents);
        Assert.IsFalse(ide.Dock.Layout.Find("outline")!.Value.IsClosed);
        Assert.IsFalse(ide.Dock.Layout.Find("p.cs")!.Value.IsPreview);
        Assert.IsTrue(ide.Dock.Layout.Find("q.cs")!.Value.IsPreview);
    }

    [TestMethod]
    public void Undo_BringsAClosedPreviewBack_BesideTheNewOne()
    {
        using var ide = new DockStage(DockStage.Ide);
        ide.Dock.Show(new DockItem("p.cs") { IsPreview = true }, DockPlace.Documents);
        Close(ide, "p.cs");
        ide.Dock.Show(new DockItem("q.cs") { IsPreview = true }, DockPlace.Documents);
        ide.App.Turn();
        ide.App.Run(() => ide.Dock.Undo());
        ide.App.Turn();
        Assert.AreEqual("a.cs, b.cs, p.cs, q.cs", ide.Documents);
    }

    [TestMethod]
    public void Undo_KeepsATool_ThatWasShownSince()
    {
        using var ide = new DockStage(DockStage.Ide.Close("outline"));
        ide.Drag("problems", new PointF64(995, 300));
        ide.Dock.Show("outline");
        ide.App.Turn();
        ide.App.Run(() => ide.Dock.Undo());
        ide.App.Turn();
        Assert.IsNull(ide.Dock.Layout[DockSide.Right]);
        Assert.IsFalse(ide.Dock.Layout.Find("outline")!.Value.IsClosed);
    }

    [TestMethod]
    public void Undo_KeepsAPin_ThatIsNewer()
    {
        using var ide = new DockStage(DockStage.Ide);
        Close(ide, "outline");
        ide.App.Run(() => ide.Dock.Layout = ide.Dock.Layout.WithItem(new DockItem("b.cs") { IsPinned = true }));
        ide.App.Run(() => ide.Dock.Undo());
        Assert.IsTrue(ide.Dock.Layout.Find("b.cs")!.Value.IsPinned);
    }

    private static void Close(DockStage ide, string name)
    {
        ide.App.Turn();
        ide.App.Run(() => _ = ide.Dock.CloseAsync([ide.Dock.Find(name)!]));
        ide.App.Turn();
        Assert.IsTrue(ide.Dock.Layout.Find(name) is null or { IsClosed: true });
    }
}
