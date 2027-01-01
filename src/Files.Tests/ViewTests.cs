// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using Files.Sources;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Tests;

namespace Files.Tests;

/// <summary>How the app looks with the practice disk. Each picture was looked at before it was accepted.</summary>
[TestClass]
public class ViewTests
{
    [TestMethod]
    [DataRow(1500, 900, true)]
    [DataRow(1100, 760, false)]
    [DataRow(900, 640, true)]
    [DataRow(620, 700, false)]
    [DataRow(420, 640, true)]
    public void Tiles(int width, int height, bool isDark)
    {
        using var bench = Create(width, height, isDark ? Theme.Nocturne : Theme.Aubade);
        bench.Open("Pictures");
        bench.Row("First light.jpg").Click();
        Settle(bench);
        bench.App.Verify($"{width}");
    }

    [TestMethod]
    [DataRow(1500, 900, false)]
    [DataRow(620, 700, true)]
    [DataRow(420, 640, false)]
    public void AList(int width, int height, bool isDark)
    {
        using var bench = Create(width, height, isDark ? Theme.Nocturne : Theme.Aubade);
        bench.Open("Downloads");
        Settle(bench);
        bench.App.Verify($"{width}");
    }

    /// <summary>Files without a picture: each has a page with its sign and its ending, in the color of its type.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void PagesAsTiles(bool isDark)
    {
        using var bench = Create(1200, 760, isDark ? Theme.Nocturne : Theme.Aubade);
        bench.Open("Downloads");
        bench.Show(FilesView.Tiles);
        bench.Row("Kettle 2.1.dmg").Click();
        Settle(bench);
        bench.App.Verify(isDark ? "Nocturne" : "Aubade");
    }

    [TestMethod]
    public void AWall()
    {
        using var bench = Create(1200, 760, Theme.Nocturne);
        bench.Open("Pictures");
        bench.Show(FilesView.Wall);
        bench.Row("Red dunes.jpg").Click();
        Settle(bench);
        bench.App.Verify();
    }

    [TestMethod]
    [DataRow(1500)]
    [DataRow(420)]
    public void FromRightToLeft(int width)
    {
        using var bench = Create(width, 760, Theme.Nocturne);
        bench.App.Run(() => bench.Files.Context.Window.FlowDirection = FlowDirection.RightToLeft);
        bench.Open("Pictures");
        Settle(bench);
        bench.App.Verify($"{width}");
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void TwoFolders(bool isDark)
    {
        using var bench = Create(1500, 760, isDark ? Theme.Nocturne : Theme.Marcato);
        bench.Open("Pictures");
        bench.App.PressKey(Key.D, KeyModifiers.Control);
        bench.Open("Music");
        Settle(bench);
        bench.App.Verify(isDark ? "Nocturne" : "Marcato");
    }

    [TestMethod]
    public void Several()
    {
        using var bench = Create(1500, 760, Theme.Aubade);
        bench.Open("Pictures");
        bench.Row("First light.jpg").Click();
        bench.App.PressKey(Key.Right, KeyModifiers.Shift);
        bench.App.PressKey(Key.Right, KeyModifiers.Shift);
        Settle(bench);
        bench.App.Verify();
    }

    [TestMethod]
    [DataRow(1500, 900, FilesView.Tiles)]
    [DataRow(1000, 800, FilesView.List)]
    public void TheOptions(int width, int height, FilesView view)
    {
        using var bench = Create(width, height, Theme.Nocturne);
        bench.Open("Pictures");
        bench.Show(view);
        Settle(bench);
        bench.App.Find(Role.Button, "View options").Click();
        Settle(bench, hasMenu: true);
        bench.App.Verify($"{view}");
    }

    [TestMethod]
    [DataRow("Letters", "Garden.txt")]
    [DataRow("Kettle", "Program.cs")]
    public void AText(string folder, string name)
    {
        using var bench = Create(1200, 760, Theme.Nocturne);
        bench.Open($"Documents/{folder}");
        bench.Row(name).Click();
        Settle(bench);
        bench.App.Verify(folder);
    }

    [TestMethod]
    public void ASound()
    {
        using var bench = Create(1200, 760, Theme.Aubade);
        bench.Open("Music/Night train");
        bench.Row("02 Rails.wav").Click();
        Settle(bench);
        bench.App.Verify();
    }

    [TestMethod]
    [DataRow(Key.B, "Places")]
    [DataRow(Key.P, "Preview")]
    public void ASideInASmallWindow(Key key, string name)
    {
        using var bench = Create(420, 640, Theme.Nocturne);
        bench.Open("Downloads");
        bench.Row("Wallpaper.jpg").Click();
        Settle(bench);
        bench.App.PressKey(key, KeyModifiers.Control);
        Settle(bench);
        bench.App.Verify(name);
    }

    [TestMethod]
    public void TheTree()
    {
        using var bench = Create(1200, 760, Theme.Aubade);
        bench.ShowTree();
        bench.Open("Documents");
        Settle(bench);
        bench.App.Verify();
    }

    [TestMethod]
    public void ASearch()
    {
        using var bench = Create(1200, 760, Theme.Nocturne);
        Settle(bench);
        bench.App.Find(Role.SearchBox, "Search").Fill("in");
        bench.PassUntil(() => bench.View is { Filter.Term: "in", IsSearching: false });
        Settle(bench);
        bench.App.Verify();
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void NothingIsThere(bool isAway)
    {
        using var bench = new FilesBench(new SizeF64(1000, 640));
        if (isAway)
        {
            bench.Open("Letters");
            bench.Disk.IsAway = true;
            bench.PassUntil(() => bench.View.Error is not null);
            Assert.IsFalse(bench.App.Find(Role.Button, "New folder").IsEnabled);
        }
        else
        {
            bench.Open("Empty");
        }

        bench.App.FinishMotion();
        bench.App.Verify(isAway ? "Away" : "Empty");
    }

    [TestMethod]
    [DataRow(1500, 900)]
    [DataRow(620, 700)]
    public void LargeTexts(int width, int height)
    {
        using var bench = Create(width, height, Theme.Aubade with { TextScale = 2 });
        bench.Open("Downloads");
        bench.Row("Kettle 2.1.dmg").Click();
        Settle(bench);
        bench.App.Verify($"{width}");
    }

    private static FilesBench Create(int width, int height, Theme theme) => new(new SizeF64(width, height), theme, PracticeFiles.CreateSample);

    /// <summary>Waits for the small pictures and for what the preview reads.</summary>
    private static void Settle(FilesBench bench, bool hasMenu = false)
    {
        // A picture that has come can make room for the next one, which is asked for when it is drawn.
        for (var i = 0; i < 5; i++)
        {
            bench.App.FinishMotion();
            bench.PassUntil(() => bench.Files.Context.Contents.Waiting == 0 && !bench.View.IsReading && (bench.Files.Preview.Entry is null || bench.Files.Preview.Content is not null));
            bench.Pass(.1);
        }

        // A list keeps some of the rows that it needed when it was higher, and the disk decides what was there first. After a moment in a low window it has those that it needs.
        if (!hasMenu)
        {
            var size = bench.App.FindWindow("Files").Size;
            bench.App.Resize(new SizeF64(size.Width, 320));
            bench.App.Resize(size);
        }

        bench.App.FinishMotion();
    }
}
