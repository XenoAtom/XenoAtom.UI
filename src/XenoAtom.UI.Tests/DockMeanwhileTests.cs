// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Docking;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What the app and the user do at the same time: neither takes back what the other one has done, and the rules count at the moment of the change.</summary>
[TestClass]
public sealed class DockMeanwhileTests
{
    private static readonly SizeF64 s_window = new(400, 300);

    // ---- During a drag

    /// <summary>The app was told that the pane has closed. One with the same name that comes later is a new one.</summary>
    [TestMethod]
    public void APaneThatClosesAndComesBackDuringItsDrag_IsANewOne()
    {
        using var ide = new DockStage(DockStage.Ide);
        var before = ide.Dock.Find("a.cs");
        ide.Lift("a.cs");
        ide.App.MovePointer(new PointF64(950, 300));
        ide.App.Run(() => ide.Dock.Layout = ide.Dock.Layout.Remove("a.cs"));
        ide.App.Turn();
        ide.App.Run(() => ide.Dock.Show("a.cs", DockPlace.Documents));
        ide.App.Turn();
        ide.App.PointerUp();
        ide.App.Turn();
        Assert.AreEqual("b.cs, a.cs", ide.Documents);
        Assert.AreNotSame(before, ide.Dock.Find("a.cs"));
        Assert.AreEqual(2, ide.Made.Count(static name => name == "a.cs"));
        Assert.IsTrue(ide.Content("a.cs").IsFocused);
    }

    /// <summary>The title is long in a wide row and short in a narrow one, and what the drag shows makes the row narrow.</summary>
    [TestMethod]
    public void ATabThatComesDuringADrag_DoesNotMoveThePlaces()
    {
        using var ide = new DockStage(new DockLayout(new DockGroup("a.cs", "b.cs")).WithTools(DockSide.Left, new DockGroup("files"), 200));
        var view = ide.Tab("a.cs").View!;
        ide.Lift("files");
        ide.App.Run(() =>
        {
            ide.Dock.Show("added.cs", DockPlace.Before("a.cs"), takesFocus: false);
            ide.Dock.Find("added.cs")!.Bind.Title.BindTo(new Computed<string>(() => view.Size.Width > 600 ? "a very long name of a file.cs" : "x"));
        });
        ide.App.Turn();
        var (ground, drag) = ((DockGround)view.Parent!, ide.Dock.Drag!);
        ide.App.MovePointer(new PointF64(500, 300));
        var places = GetPlaces();
        ide.App.MovePointer(new PointF64(960, 300));
        Assert.IsLessThan(600, view.Size.Width);
        CollectionAssert.AreEqual(places, GetPlaces());
        ide.App.PointerUp();

        List<DockPlace?> GetPlaces() => ide.Get(() => Enumerable.Range(205, 780).Select(x => ground.Hit(drag, new PointF64(x, 12))).ToList());
    }

    /// <summary>The app opens a pane in the group that the user holds, and it may not go where the others go.</summary>
    [TestMethod]
    [DataRow("new.cs")]
    [DataRow("new")]
    public void AGroupThatGetsAPaneDuringItsDrag_Stays(string name)
    {
        using var ide = new DockStage(DockStage.Ide);
        ide.App.MovePointer(new PointF64(670, ide.Tab("output").GetPositionInWindow().Y + 12));
        ide.App.PointerDown();
        ide.App.MovePointer(new PointF64(600, 300));
        ide.App.MovePointer(new PointF64(995, 300));
        Assert.IsTrue(ide.Dock.Drag is { IsGroup: true });
        ide.App.Run(() =>
        {
            ide.Dock.Show(name, DockPlace.With("output"), takesFocus: false);
            ide.Dock.Find(name)!.CanMove = false;
        });
        ide.App.Turn();
        ide.App.PointerUp();
        Assert.AreEqual(DockSide.Bottom, ide.Dock.Layout.SideOf(name));
        Assert.AreEqual(DockSide.Bottom, ide.Dock.Layout.SideOf("output"));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AToolThatClosesOrFoldsBelowADrag_IsNoPlaceAnyMore(bool folds)
    {
        using var ide = new DockStage(DockStage.Ide.WithTools(DockSide.Right, new DockGroup("alone"), 200));
        ide.Lift("outline");
        ide.App.MovePointer(ide.Place("alone").Center);
        Assert.AreEqual(DockPlace.With("alone"), ide.Dock.Drag!.Place);
        ide.App.Run(() => ide.Dock.Layout = folds ? ide.Dock.Layout.Fold("alone", true) : ide.Dock.Layout.Close("alone"));
        ide.App.Turn();
        Assert.AreNotEqual(DockPlace.With("alone"), ide.Dock.Drag!.Place);
        ide.App.PointerUp();
        ide.App.Turn();
        Assert.AreNotEqual(DockSide.Right, ide.Dock.Layout.SideOf("outline"));
        Assert.IsNotNull(ide.Tab("outline").Page.Window);
    }

    /// <summary>The hand can rest, and the user sees at once that the pane goes nowhere.</summary>
    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(2)]
    public void ADragThatIsForbiddenMeanwhile_ShowsNoPlace(int way)
    {
        using var ide = new DockStage(DockStage.Ide);
        ide.Lift("outline");
        ide.App.MovePointer(new PointF64(990, 300));
        Assert.AreEqual(DockSide.Right, ide.Dock.Shown.SideOf("outline"));
        ide.App.Run(() =>
        {
            switch (way)
            {
                case 0:
                    ide.Dock.IsLocked = true;
                    break;
                case 1:
                    ide.Dock.Find("outline")!.CanMove = false;
                    break;
                default:
                    ide.Missing.Add("outline");
                    ide.Dock.Refresh("outline");
                    break;
            }
        });
        ide.App.Turn();
        Assert.IsNull(ide.Dock.Drag!.Place);
        Assert.AreEqual(DockSide.Left, ide.Dock.Shown.SideOf("outline"));
        ide.App.PointerUp();
        Assert.AreEqual(DockSide.Left, ide.Dock.Layout.SideOf("outline"));
    }

    /// <summary>The middle of the window is one place for a pane that floats there, and the app can want only a part of it.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void TheRuleOfTheApp_IsAskedForEachPlaceOfAWindowThatFloats(bool isLeftRight)
    {
        using var ide = new DockStage(DockStage.Ide, new TestOptions { Features = PlatformFeatures.None });
        ide.Dock.Accepts = (pane, next) => next.WindowOf(pane.Key)?.Place is not { } place || place.X < 570 == isLeftRight;
        ide.Lift("outline");
        ide.App.MovePointer(new PointF64(530, 250));
        Assert.AreEqual(isLeftRight, ide.Dock.Drag!.Place is not null);
        ide.App.MovePointer(new PointF64(650, 250));
        Assert.AreEqual(!isLeftRight, ide.Dock.Drag!.Place is not null);
        ide.App.PointerUp();
        Assert.AreEqual(!isLeftRight, ide.Dock.Layout.WindowOf("outline") is not null);
    }

    // ---- In a row

    [TestMethod]
    public void ATabThatClosesWhileItMovesInItsRow_IsClosed()
    {
        using var ide = new DockStage(DockStage.Ide);
        HoldInRow(ide, "output");
        ide.App.Run(() => ide.Dock.Layout = ide.Dock.Layout.Close("output"));
        ide.App.Turn();
        ide.App.PointerUp();
        Assert.IsTrue(ide.Dock.Layout.Find("output") is { IsClosed: true });
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ATabThatMayNotMoveAnyMore_GoesBackInItsRow(bool locks)
    {
        using var ide = new DockStage(new DockLayout(new DockGroup("a.cs", "b.cs", "c.cs")));
        HoldInRow(ide, "a.cs");
        ide.App.Run(() =>
        {
            if (locks)
            {
                ide.Dock.IsLocked = true;
            }
            else
            {
                ide.Dock.Find("a.cs")!.CanMove = false;
            }
        });
        ide.App.PointerUp();
        ide.App.Turn();
        Assert.AreEqual("a.cs, b.cs, c.cs", ide.Documents);
        Assert.AreEqual(0, ide.Tab("a.cs").View!.IndexOf(ide.Tab("a.cs")));
    }

    // ---- With a menu or a question open

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(2)]
    public void TheMenu_MovesNothingThatIsForbiddenMeanwhile(int way)
    {
        using var ide = new DockStage(DockStage.Ide);
        ide.OpenMenu("output");
        ide.App.Find(Role.MenuItem, UIStrings.English.MovePane).Click();
        ide.App.Run(() =>
        {
            switch (way)
            {
                case 0:
                    ide.Dock.IsLocked = true;
                    break;
                case 1:
                    ide.Dock.Find("output")!.CanMove = false;
                    break;
                default:
                    ide.Dock.Accepts = static (_, _) => false;
                    break;
            }
        });
        ide.App.Find(Role.MenuItem, UIStrings.English.GetWindowSide(DockSide.Left)).Click();
        ide.App.Turn();
        Assert.AreEqual(DockSide.Bottom, ide.Dock.Layout.SideOf("output"));
    }

    [TestMethod]
    public void TheMenu_MovesAPaneWhereItIsSeen()
    {
        using var ide = new DockStage(DockStage.Ide.Fold(DockSide.Left, true));
        ide.OpenMenu("output");
        ide.App.Find(Role.MenuItem, UIStrings.English.MovePane).Click();
        ide.App.Find(Role.MenuItem, UIStrings.English.GetWindowSide(DockSide.Left)).Click();
        ide.App.Turn();
        Assert.AreEqual(DockSide.Left, ide.Dock.Layout.SideOf("output"));
        Assert.IsTrue(ide.Content("output").IsFocused);
    }

    /// <summary>The question was about a window. Its pane is somewhere else when the answer comes.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TheAnswerForAWindow_DoesNotCloseAPaneThatHasLeftIt(bool intoNewWindow)
    {
        using var ide = new DockStage(DockStage.Ide.Move("b.cs", DockPlace.Window(s_window)));
        var answer = new TaskCompletionSource();
        ide.Dock.Closing += async _ => await answer.Task;
        var window = ide.Tab("b.cs").Window!;
        ide.App.Run(window.RequestClose);
        ide.App.Run(() => ide.Dock.Layout = ide.Dock.Layout.Move("b.cs", DockPlace.With("a.cs")));
        ide.App.Turn();
        Assert.IsFalse(window.IsOpen);
        if (intoNewWindow)
        {
            ide.App.Run(() => ide.Dock.Layout = ide.Dock.Layout.Move("b.cs", DockPlace.Window(s_window)));
            ide.App.Turn();
        }

        ide.App.Run(answer.SetResult);
        ide.App.Turn();
        Assert.IsNotNull(ide.Dock.Layout.Find("b.cs"));
        Assert.IsTrue(ide.Tab("b.cs").Window is { IsOpen: true } now && now != window);
    }

    // ---- Between two frames

    /// <summary>The app has made the pane before, and nobody has seen it yet.</summary>
    [TestMethod]
    public void APreviewThatChangesBeforeItsFirstFrame_Stays()
    {
        var pane = new DockPane("mine.cs", static () => new TextBox()) { IsDocument = true };
        using var ide = new DockStage(DockStage.Ide, key => key.Name == "mine.cs" ? pane : null);
        ide.App.Run(() =>
        {
            ide.Dock.Show(new DockItem("mine.cs") { IsPreview = true }, DockPlace.Documents);
            pane.IsChanged = true;
            ide.Dock.Show(new DockItem("next.cs") { IsPreview = true }, DockPlace.Documents);
        });
        Assert.IsTrue(ide.Dock.Layout.Find("mine.cs") is { IsPreview: false });
    }

    [TestMethod]
    public void TwoMovesOfASeamInOneFrame_LeaveWhatTheAppOpensBetweenThem()
    {
        using var ide = new DockStage(DockStage.Ide);
        var ground = (DockGround)ide.Tab("a.cs").View!.Parent!;
        var seam = ground.Seen.Seams.First(static seam => seam.Split is null);
        ide.App.Run(() =>
        {
            ground.MoveSeam(seam, seam.Length + 10);
            ground.MoveSeam(seam, seam.Length + 12);
            ide.Dock.Show("new.cs", DockPlace.Documents);
            ground.MoveSeam(seam, seam.Length + 15);
        });
        ide.App.Turn();
        Assert.IsNotNull(ide.Dock.Layout.Find("new.cs"));
        Assert.AreEqual(seam.Length + 12, ide.Dock.Layout[(DockSide)seam.First]!.Length, 1);
    }

    // ---- What the app gives

    [TestMethod]
    [DataRow("""{"current":"run","layouts":{"third":{}}}""")]
    [DataRow("""{"current":"run","layouts":{"edit":{}}}""")]
    public void ALayoutThatTheFileDoesNotHave_IsNotShown(string json)
    {
        using var ide = new DockStage(DockLayout.Empty);
        ide.App.Run(() =>
        {
            ide.Dock.AddLayout("edit", DockStage.Ide);
            ide.Dock.AddLayout("run", DockStage.Ide.Close("files"));
            ide.Dock.AddLayout("third", DockStage.Ide);
            ide.Dock.Show("mine.cs", DockPlace.Documents);
        });
        ide.App.Turn();
        Assert.IsTrue(ide.Get(() => ide.Dock.LoadLayouts(json)));
        Assert.AreEqual("edit", ide.Dock.LayoutName);
        if (json.Contains("third", StringComparison.Ordinal))
        {
            Assert.IsNotNull(ide.Dock.Layout.Find("mine.cs"));
        }
    }

    [TestMethod]
    public void ANameWithHalfOfALetter_IsNoLayout()
    {
        using var ide = new DockStage(DockLayout.Empty);
        ide.App.Run(() => ide.Dock.AddLayout("edit", DockStage.Ide));
        Assert.IsFalse(ide.Get(() => ide.Dock.LoadLayouts("{\"layouts\":{\"edit\":{\"\uD800\":1}}}")));
    }

    /// <summary>Only the app changes the layout, and it has not closed the pane.</summary>
    [TestMethod]
    public void ATab_DoesNotClose_WhenTheLayoutFollowsAFunction()
    {
        using var ide = new DockStage(DockStage.Ide);
        var layout = new State<DockLayout>(ide.Dock.Layout);
        var isClosed = false;
        ide.App.Run(() =>
        {
            ide.Dock.Bind.Layout.BindTo(new Computed<DockLayout>(() => layout.Value));
            ide.Dock.Find("a.cs")!.Closed += (_, _) => isClosed = true;
        });
        ide.App.Turn();
        ide.App.Run(() => ide.Tab("a.cs").RequestClose());
        ide.App.Turn();
        Assert.IsFalse(isClosed);
        Assert.IsNotNull(ide.Tab("a.cs").View);
    }

    [TestMethod]
    public void APaneOfAnotherView_AsksThatOne()
    {
        using var ide = new DockStage(DockStage.Ide);
        var (first, pane) = (ide.Dock, ide.Dock.Find("a.cs")!);
        var (asksFirst, asksSecond) = (0, 0);
        var second = ide.Get(() =>
        {
            var second = new DockView(_ => pane) { Layout = new DockLayout("a.cs") };
            first.Closing += _ =>
            {
                asksFirst++;
                return ValueTask.CompletedTask;
            };
            second.Closing += e =>
            {
                asksSecond++;
                e.IsCanceled = true;
                return ValueTask.CompletedTask;
            };
            first.Layout = first.Layout.Remove("a.cs");
            return second;
        });
        ide.App.Turn();
        ide.App.Run(() => ide.App.Window.Content = second);
        ide.App.Turn();
        ide.App.Run(() => pane.Tab!.RequestClose());
        ide.App.Turn();
        Assert.AreEqual((0, 1), (asksFirst, asksSecond));
        Assert.IsNotNull(pane.Tab!.Window);
    }

    // ---- To take something back

    /// <summary>What the user or the app has changed since then stays as it is.</summary>
    [TestMethod]
    public void Undo_TakesBackOnlyTheClose()
    {
        using var ide = new DockStage(DockStage.Ide);
        ide.App.Run(() => _ = ide.Dock.CloseAsync([ide.Dock.Find("outline")!]));
        ide.App.Run(() => ide.Dock.Layout = ide.Dock.Layout.Fold(DockSide.Bottom, true).Move("b.cs", DockPlace.Window(s_window)));
        ide.App.Turn();
        Undo(ide);
        Assert.IsTrue(ide.Dock.Layout.Find("outline") is { IsClosed: false });
        Assert.IsTrue(ide.Dock.Layout.GroupOf("output")!.IsFolded);
        Assert.IsNotNull(ide.Dock.Layout.WindowOf("b.cs"));
    }

    [TestMethod]
    public void Undo_LeavesANewWindowWhereItIs()
    {
        using var ide = new DockStage(DockStage.Ide);
        ide.App.Run(() => _ = ide.Dock.CloseAsync([ide.Dock.Find("files")!]));
        ide.App.Run(() => ide.Dock.Show("new.cs", DockPlace.Window(s_window)));
        ide.App.Turn();
        Undo(ide);
        Assert.IsTrue(ide.Dock.Layout.Find("files") is { IsClosed: false });
        Assert.IsNotNull(ide.Dock.Layout.WindowOf("new.cs"));
    }

    /// <summary>A document that closes loses its place, and a move takes the pane out of its group.</summary>
    [TestMethod]
    public void Undo_FindsTheOldPlace_AlsoWhenSomethingElseHasMoved()
    {
        using var ide = new DockStage(new DockLayout(DockSplit.Row(new DockGroup("a.cs", "b.cs", "c.cs"), new DockGroup("d.cs"))).WithTools(DockSide.Left, DockSplit.Column("files", "outline"), 200).WithTools(DockSide.Bottom, new DockGroup("output"), 150));
        ide.App.Run(() => _ = ide.Dock.CloseAsync([ide.Dock.Find("b.cs")!]));
        ide.App.Turn();
        ide.App.Run(() => ide.Dock.Layout = ide.Dock.Layout.Fold("output", true));
        Undo(ide);
        Assert.AreEqual("a.cs, b.cs, c.cs | d.cs", ide.Documents);
        Assert.IsTrue(ide.Dock.Layout.GroupOf("output")!.IsFolded);

        // The last one of a group, and a whole group.
        ide.App.Run(() => _ = ide.Dock.CloseAsync([ide.Dock.Find("d.cs")!]));
        ide.App.Turn();
        ide.App.Run(() => ide.Dock.Layout = ide.Dock.Layout.Fold("output", false));
        Undo(ide);
        Assert.AreEqual("a.cs, b.cs, c.cs | d.cs", ide.Documents);
        Assert.IsFalse(ide.Dock.Layout.GroupOf("output")!.IsFolded);

        ide.Drag("outline", new PointF64(990, 300));
        Assert.AreEqual(DockSide.Right, ide.Dock.Layout.SideOf("outline"));
        ide.App.Run(() => ide.Dock.Layout = ide.Dock.Layout.Fold("output", true));
        Undo(ide);
        Assert.AreEqual(DockSide.Left, ide.Dock.Layout.SideOf("outline"));
        Assert.IsNull(ide.Dock.Layout[DockSide.Right]);
        Assert.IsTrue(ide.Dock.Layout[DockSide.Left]!.Content is DockSplit { IsVertical: true } split && split.Children[1] is DockGroup { Items: [{ Key.Name: "outline" }] });
        Assert.IsTrue(ide.Dock.Layout.GroupOf("output")!.IsFolded);
    }

    private static void Undo(DockStage ide)
    {
        Assert.IsTrue(ide.Get(() => ide.Dock.Undo()));
        ide.App.Turn();
    }

    private static void HoldInRow(DockStage ide, string name)
    {
        var place = ide.Tab(name).GetPositionInWindow() + new SizeF64(20, 12);
        ide.App.MovePointer(place);
        ide.App.PointerDown();
        ide.App.MovePointer(place + new SizeF64(20, 0));
        ide.App.MovePointer(place + new SizeF64(200, 0));
        Assert.IsTrue(ide.Tab(name).IsDragged);
    }
}
