// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace Files.Tests;

/// <summary>Several open folders: tabs, two folders beside each other, how each looks, and what is there again at the next start.</summary>
[TestClass]
public sealed class PaneTests
{
    [TestMethod]
    public void ATab_KeepsItsOwnWayAndSelection()
    {
        using var bench = new FilesBench();
        bench.Open("Letters");
        bench.Row("Garden.txt").Click();
        bench.App.PressKey(Key.T, KeyModifiers.Control);
        bench.WaitForFiles();
        Assert.AreEqual("Practice disk", bench.Pane.Current!.Name);
        Assert.IsFalse(bench.Pane.CanGoBack);
        bench.Open("Code");

        bench.App.PressKey(Key.Tab, KeyModifiers.Control);
        bench.WaitForFiles();
        Assert.AreEqual("Letters", bench.Pane.Current!.Name);
        Assert.AreEqual("Garden.txt", bench.View.GetSelected().Single().Name);
        bench.App.PressKey(Key.Left, KeyModifiers.Alt);
        bench.PassUntil(() => bench.Pane.Current!.Name == "Practice disk");
        CollectionAssert.AreEqual((string[])["Practice disk", "Code"], GetTabs(bench));
    }

    [TestMethod]
    public void AClosedTab_ComesBack_AndTheLastOneStays()
    {
        using var bench = new FilesBench();
        bench.App.Run(() => bench.Files.OpenTabOf(bench.Session.Find(bench.Path("Letters"))));
        bench.WaitForFiles();
        bench.App.PressKey(Key.W, KeyModifiers.Control);
        bench.WaitForFiles();
        CollectionAssert.AreEqual((string[])["Practice disk"], GetTabs(bench));
        bench.App.PressKey(Key.W, KeyModifiers.Control);
        CollectionAssert.AreEqual((string[])["Practice disk"], GetTabs(bench), "A window without a folder shows nothing.");
        bench.App.PressKey(Key.T, KeyModifiers.Control | KeyModifiers.Shift);
        bench.PassUntil(() => bench.Pane.Current?.Name == "Letters");
        CollectionAssert.AreEqual((string[])["Practice disk", "Letters"], GetTabs(bench));

        // Nobody reads the folders of a tab that is closed.
        bench.App.PressKey(Key.W, KeyModifiers.Control);
        bench.WaitForFiles();
        Assert.DoesNotContain("Letters", bench.Session.Readers.Keys.Select(static folder => folder.Name));
    }

    /// <summary>The middle button and Ctrl with Enter open a folder apart, from the files and from the places.</summary>
    [TestMethod]
    [DataRow(FilesView.List)]
    [DataRow(FilesView.Tiles)]
    public void AFolder_OpensInATabOfItsOwn(FilesView view)
    {
        using var bench = new FilesBench();
        bench.Show(view);
        Press(bench, bench.Row("Letters"));
        bench.PassUntil(() => GetTabs(bench) is ["Practice disk", "Letters"]);
        bench.App.Run(() => bench.Files.Tabs.SelectedTab = bench.Files.Tabs.Tabs[0]);
        bench.WaitForFiles();
        bench.Row("Code").Click();
        bench.App.PressKey(Key.Enter, KeyModifiers.Control);
        bench.PassUntil(() => GetTabs(bench).Contains("Code"));
        Assert.HasCount(3, GetTabs(bench));
    }

    [TestMethod]
    public void FilesOnATab_GoToItsFolder()
    {
        using var bench = new FilesBench();
        bench.App.Run(() => bench.Files.OpenTabOf(bench.Session.Find(bench.Path("Letters"))));
        bench.App.Run(() => bench.Files.Tabs.SelectedTab = bench.Files.Tabs.Tabs[0]);
        bench.WaitForFiles();
        bench.Drag("Read me.txt", bench.App.Find(Role.Tab, "Letters"));
        bench.PassUntil(() => bench.Source.Look(bench.Path("Letters/Read me.txt")) is not null && !bench.Names.Contains("Read me.txt"));
    }

    [TestMethod]
    public void FilesOnAPlace_GoThere()
    {
        using var bench = new FilesBench();
        bench.App.Run(() => bench.Session.SetPinned(bench.Session.Find(bench.Path("Letters"))!, isPinned: true));
        bench.Open("Code");
        bench.Drag("kettle.cs", bench.App.Find(Role.ListItem, "Letters"));
        bench.PassUntil(() => bench.Source.Look(bench.Path("Letters/kettle.cs")) is not null);
        Assert.AreEqual("Code", bench.Pane.Current!.Name, "Files that fall on a place do not open it.");
    }

    [TestMethod]
    public void TwoFolders_AreBesideEachOther_AndTheKeysWorkInOne()
    {
        using var bench = new FilesBench(new SizeF64(1500, 800));
        bench.Open("Letters");
        bench.App.PressKey(Key.D, KeyModifiers.Control);
        bench.WaitForFiles();
        bench.Open("Code");
        CollectionAssert.AreEqual((string[])["Letters | Code"], GetTabs(bench));
        var (first, second) = (bench.App.FindAll(Role.Grid, static node => node.Name == "Files")[0], bench.App.FindAll(Role.Grid, static node => node.Name == "Files")[1]);
        Assert.AreEqual(first.Bounds.Width, second.Bounds.Width, 1);

        // A press in the other one makes it the active one, and what is copied goes where the keys work.
        bench.Row("Garden.txt").Click();
        Assert.AreEqual("Letters", bench.Pane.Current!.Name);
        bench.App.PressKey(Key.C, KeyModifiers.Control);
        bench.App.PressKey(Key.F6);
        Assert.AreEqual("Code", bench.Pane.Current!.Name);
        bench.App.PressKey(Key.V, KeyModifiers.Control);
        bench.PassUntil(() => bench.Source.Look(bench.Path("Code/Garden.txt")) is not null);

        bench.App.PressKey(Key.D, KeyModifiers.Control);
        CollectionAssert.AreEqual((string[])["Letters"], GetTabs(bench));
        Assert.HasCount(1, bench.App.FindAll(Role.Grid, static node => node.Name == "Files"));
    }

    [TestMethod]
    [DataRow(820)]
    [DataRow(1012)]
    [DataRow(1280)]
    [DataRow(1320)]
    public void TwoFolders_HaveRoom_BeforeThePreviewAndTheNamesOfThePlaces(int width)
    {
        using var bench = new FilesBench(new SizeF64(width, 700));
        bench.Open("Letters");
        bench.App.PressKey(Key.D, KeyModifiers.Control);
        bench.WaitForFiles();
        Assert.HasCount(2, bench.App.FindAll(Role.Grid, static node => node.Name == "Files"));
        Assert.AreEqual(width >= 1320 ? 1 : 0, bench.App.FindAll(Role.ScrollArea, static node => node.Name == "Preview").Count);
    }

    [TestMethod]
    public void TwoFolders_InASmallWindow_ShowTheActiveOne()
    {
        using var bench = new FilesBench(new SizeF64(700, 700));
        bench.Open("Letters");
        bench.App.PressKey(Key.D, KeyModifiers.Control);
        bench.Open("Code");
        Assert.HasCount(1, bench.App.FindAll(Role.Grid, static node => node.Name == "Files"));
        Assert.IsNotNull(bench.Row("kettle.cs"));
        bench.App.PressKey(Key.F6);
        bench.App.FinishMotion();
        Assert.IsNotNull(bench.Row("Garden.txt"));
    }

    [TestMethod]
    public void AFolderWithPictures_ShowsTiles_UntilSomebodyChooses()
    {
        using var bench = new FilesBench();
        bench.Open("Pictures");
        Assert.AreEqual(FilesView.Tiles, bench.Pane.Look.View);
        bench.App.PressKey(Key.D3, KeyModifiers.Control);
        Assert.AreEqual(FilesView.List, bench.Pane.Look.View);
        bench.Open("Letters");
        Assert.AreEqual(FilesView.List, bench.Pane.Look.View);
        bench.App.PressKey(Key.D2, KeyModifiers.Control);
        bench.Open("Pictures");
        Assert.AreEqual(FilesView.List, bench.Pane.Look.View, "It is as somebody has left it.");
        bench.Open("Letters");
        Assert.AreEqual(FilesView.Wall, bench.Pane.Look.View);
    }

    /// <summary>All three show the same files and share the selection.</summary>
    [TestMethod]
    public void TheSelection_StaysInEachView()
    {
        using var bench = new FilesBench();
        bench.Open("Letters");
        bench.Row("Garden.txt").Click();
        foreach (var view in (FilesView[])[FilesView.Tiles, FilesView.Wall, FilesView.List])
        {
            bench.Show(view);
            Assert.AreEqual("Garden.txt", bench.View.GetSelected().Single().Name);
            Assert.IsTrue(bench.Row("Garden.txt").IsSelected, $"{view}");
        }
    }

    [TestMethod]
    public void AChip_LeavesOnlySomeFiles_AndItsNumberIsTrue()
    {
        using var bench = new FilesBench();
        bench.Open("Code");
        var chips = bench.App.FindAll(Role.ToggleButton).Where(static node => node.Value?.Contains("item", StringComparison.Ordinal) == true).Select(static node => (Name: node.Name!, Count: int.Parse(node.Value!.Split("= ")[^1].Split(' ')[0], System.Globalization.CultureInfo.InvariantCulture))).ToArray();
        Assert.HasCount(5, chips, bench.App.GetTree());
        Assert.AreEqual(chips[0].Count, chips.Skip(1).Sum(static chip => chip.Count), "All files have one type.");
        foreach (var (name, count) in chips.Skip(1))
        {
            bench.App.Find(Role.ToggleButton, name).Click();
            Assert.HasCount(count, bench.Names, name);
        }

        bench.App.Find(Role.ToggleButton, "All").Click();
        Assert.HasCount(4, bench.Names);

        // With a search they work together, and another folder begins without a choice.
        bench.App.Find(Role.ToggleButton, "Documents").Click();
        bench.App.Find(Role.SearchBox, "Search").Fill("e");
        bench.PassUntil(() => bench.View is { IsSearching: false, Filter.Term: "e" });
        CollectionAssert.AreEqual((string[])["readme.md"], bench.Names);
        bench.Open("Letters");
        Assert.IsFalse(bench.View.Filter.HasChoice);
        Assert.HasCount(3, bench.Names);
    }

    [TestMethod]
    public void TheHead_GetsSmallWhenSomebodyReadsOn_AndNoFileMoves()
    {
        using var bench = new FilesBench(new SizeF64(1200, 800), create: static time =>
        {
            var disk = new Files.Sources.PracticeFiles(time);
            for (var i = 0; i < 200; i++)
            {
                disk.AddFile($"Many/File {i:000}.txt", i);
            }

            return disk;
        });
        bench.Open("Many");
        bench.App.FinishMotion();
        var title = bench.Files.Active.Head.Title;
        var height = title.Size.Height;
        Assert.IsGreaterThan(20, height);
        bench.App.Run(() => bench.List.ScrollPart.ScrollTo(new PointF64(0, 30), Motion.None));
        bench.App.FinishMotion();
        Assert.IsTrue(title.IsVisible, "A small step changes nothing.");
        var (row, before) = (bench.Row("File 010.txt"), bench.Row("File 010.txt").Bounds.Top);
        bench.App.Run(() => bench.List.ScrollPart.ScrollTo(new PointF64(0, 130), Motion.None));
        bench.App.FinishMotion();
        Assert.IsFalse(title.IsVisible);
        Assert.AreEqual(before - 100, bench.Row("File 010.txt").Bounds.Top, 1, "It is where it is without the change.");
        Assert.IsNotNull(row);
        bench.App.Run(() => bench.List.ScrollPart.ScrollTo(default, Motion.None));
        bench.App.FinishMotion();
        Assert.IsTrue(title.IsVisible);
    }

    /// <summary>In each view, and in the folder on the other side, which becomes the active one.</summary>
    [TestMethod]
    [DataRow(FilesView.Tiles)]
    [DataRow(FilesView.Wall)]
    [DataRow(FilesView.List)]
    public void ARectangle_SelectsFiles_AndMovesNone(FilesView view)
    {
        using var bench = new FilesBench(new SizeF64(1500, 800));
        bench.Open("Letters");
        bench.Show(view);
        bench.App.PressKey(Key.D, KeyModifiers.Control);
        bench.WaitForFiles();
        bench.Open("Code");
        bench.Show(view);
        var files = bench.App.FindAll(view == FilesView.List ? Role.Grid : Role.List, static node => node.Name == "Files")[0].Bounds;
        var first = bench.Row("Garden.txt").Bounds;

        // From below all files to the first ones.
        Send(InputEventKind.PointerMoved, new PointF64(first.Center.X, files.Bottom - 12), PointerButtons.None);
        Send(InputEventKind.PointerPressed, new PointF64(first.Center.X, files.Bottom - 12), PointerButtons.Left);
        Assert.AreEqual("Letters", bench.Pane.Current!.Name);
        Send(InputEventKind.PointerMoved, new PointF64(first.Center.X, files.Center.Y), PointerButtons.Left);
        Send(InputEventKind.PointerMoved, new PointF64(first.Left + 4, files.Top), PointerButtons.Left);
        Send(InputEventKind.PointerReleased, new PointF64(first.Left + 4, files.Top), PointerButtons.None);
        CollectionAssert.IsSubsetOf((string[])["Garden.txt"], bench.View.GetSelected().Select(static file => file.Name).ToArray());
        if (view == FilesView.List)
        {
            Assert.HasCount(bench.Names.Length, bench.View.GetSelected());
        }

        // A click at an empty place takes all of it back.
        bench.Pass(1);
        Send(InputEventKind.PointerPressed, new PointF64(first.Center.X, files.Bottom - 80), PointerButtons.Left);
        Send(InputEventKind.PointerReleased, new PointF64(first.Center.X, files.Bottom - 80), PointerButtons.None);
        Assert.IsEmpty(bench.View.GetSelected());
        Assert.HasCount(3, bench.Names);

        void Send(InputEventKind kind, PointF64 place, PointerButtons held)
            => bench.App.Send(new InputEvent { Kind = kind, Position = place, HeldButtons = held, Button = kind == InputEventKind.PointerMoved ? PointerButton.None : PointerButton.Left });
    }

    [TestMethod]
    public void TheBarForSeveralFiles_HidesNoFile()
    {
        using var bench = new FilesBench(new SizeF64(700, 600), create: static time =>
        {
            var disk = new Files.Sources.PracticeFiles(time);
            for (var i = 0; i < 60; i++)
            {
                disk.AddFile($"Many/File {i:000}.txt", i);
            }

            return disk;
        });
        bench.Open("Many");
        var bottom = bench.App.Find(Role.Grid, "Files").Bounds.Bottom;
        var last = bench.App.FindAll(Role.Row).Last(row => row.Bounds.Center.Y < bottom && row.Name?.StartsWith("File", StringComparison.Ordinal) == true);
        last.Click();
        bench.App.FinishMotion();
        var bar = bench.App.Find(Role.Button, "Select nothing");
        var row = bench.App.FindAll(Role.Row).Single(static row => row.IsSelected);
        Assert.IsLessThan(bar.Bounds.Top, row.Bounds.Bottom, "The row that somebody has pressed is below the bar.");
        bench.App.PressKey(Key.End);
        bench.App.FinishMotion();
        Assert.IsLessThan(bar.Bounds.Top, bench.Row("File 059.txt").Bounds.Bottom);
        bench.App.Find(Role.Button, "Select nothing").Click();
        Assert.IsEmpty(bench.View.GetSelected());
    }

    [TestMethod]
    public void TheNextStart_IsAsTheLastEnd()
    {
        var store = new Store();
        using (var bench = new FilesBench(store: store))
        {
            bench.App.Run(() =>
            {
                bench.Session.SetPinned(bench.Session.Find(bench.Path("Code"))!, isPinned: true);
                bench.Session.SetColor(bench.Session.Find(bench.Path("Letters"))!, FolderColor.Rose);
                bench.Session.Options = bench.Session.Options with { TileWidth = 240, IsCompact = true };
            });
            bench.Open("Letters");
            bench.Show(FilesView.Tiles);
            bench.App.Run(() => bench.Files.OpenTabOf(bench.Session.Find(bench.Path("Sound"))));
            bench.WaitForFiles();
            bench.App.PressKey(Key.D, KeyModifiers.Control);
            bench.Open("Code");
            Assert.AreEqual(0, store.Writes, "It is written once, a moment after the last change.");
            bench.PassUntil(() => store.Writes > 0);
            bench.Pass(5);
            Assert.AreEqual(1, store.Writes);
        }

        using var next = new FilesBench(store: store);
        next.PassUntil(() => GetTabs(next) is ["Letters", "Sound | Code"], "The tabs are not there.");
        Assert.IsTrue(next.Files.Tabs.Tabs[1].IsSelected);
        next.App.Run(() => next.Files.Tabs.SelectedTab = next.Files.Tabs.Tabs[0]);
        next.WaitForFiles();
        Assert.AreEqual((FilesView.Tiles, FolderColor.Rose), (next.Pane.Look.View, next.Pane.Current!.Color));
        Assert.AreEqual(240, next.Session.Options.TileWidth);
        Assert.IsTrue(next.Session.Options.IsCompact);
        CollectionAssert.AreEqual((string[])["Code"], next.Session.Pins.Select(static folder => folder.Name).ToArray());
        Assert.IsFalse(next.Pane.CanGoBack, "The way of the last time is over.");
    }

    [TestMethod]
    [DataRow("{")]
    [DataRow("[]")]
    [DataRow("""{ "Tabs": [null, { "Path": "x" }, { "Path": "/nowhere" }], "Pins": ["/nowhere", null], "Options": null, "SelectedTab": 99, "Folders": [null] }""")]
    public void AMemoryThatIsWrong_StopsNoStart(string text)
    {
        using var bench = new FilesBench(store: new Store { Text = text });
        Assert.AreEqual("Practice disk", bench.Pane.Current!.Name);
        Assert.HasCount(1, GetTabs(bench));
    }

    [TestMethod]
    public void TheLastChange_IsWritten_WhenTheWindowHasGone()
    {
        using var isOpen = new ManualResetEventSlim(true);
        using var isWriting = new ManualResetEventSlim();
        var store = new Store { Gate = isOpen, IsWriting = isWriting };
        using (var bench = new FilesBench(store: store))
        {
            bench.Open("Letters");
            isOpen.Reset();
            bench.PassUntil(() => isWriting.IsSet);
            bench.Open("Sound");

            // The disk is slow with the first write when the second one begins.
            _ = Task.Run(() =>
            {
                Thread.Sleep(20);
                isOpen.Set();
            });
        }

        StringAssert.Contains(store.Text!, "Sound");
        Assert.AreEqual(1, store.MostAtOnce);
    }

    private static string[] GetTabs(FilesBench bench) => [.. bench.App.FindAll(Role.Tab).Select(static tab => tab.Name!)];

    private static void Press(FilesBench bench, TestNode node)
    {
        var position = node.Bounds.Center;
        bench.App.MovePointer(position);
        bench.App.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Button = PointerButton.Middle, Position = position });
        bench.App.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Button = PointerButton.Middle, Position = position });
    }

    /// <summary>Keeps the memory of the app for the next one.</summary>
    private sealed class Store : IFilesStore
    {
        private int _atOnce;

        public string? Text { get; set; }

        public int Writes { get; private set; }

        public int MostAtOnce { get; private set; }

        public ManualResetEventSlim? Gate { get; init; }

        public ManualResetEventSlim? IsWriting { get; init; }

        public string? Read() => Text;

        public void Write(string text)
        {
            MostAtOnce = Math.Max(MostAtOnce, Interlocked.Increment(ref _atOnce));
            IsWriting?.Set();
            Gate?.Wait();
            (Text, Writes) = (text, Writes + 1);
            Interlocked.Decrement(ref _atOnce);
        }
    }
}
