// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using SDL3;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>The place of a window between two runs.</summary>
[TestClass]
public sealed class SdlPlacementTests
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"XenoAtom.UI.{Guid.NewGuid():N}");

    private string File => Path.Combine(_folder, "windows.txt");

    [TestCleanup]
    public void Clean()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [TestMethod]
    public void Placement_ComesBack()
    {
        var first = new SdlPlacement(-1200, 40, new SizeF64(640.5, 400), true);
        var second = new SdlPlacement(1, 2, new SizeF64(3, 4), false);
        var placements = new SdlPlacements(_folder);
        placements.Keep("main window ü", first);
        placements.Keep("b", second);
        placements.Keep("b", second with { X = 5 });
        var again = new SdlPlacements(_folder);
        Assert.AreEqual(first, again.Find("main window ü"));
        Assert.AreEqual(second with { X = 5 }, again.Find("b"));
        Assert.IsNull(again.Find("c"));
        Assert.IsEmpty(Directory.GetFiles(_folder, "*.tmp"), "No temporary file is left.");
    }

    [TestMethod]
    public void TwoInstances_KeepTheirWindows()
    {
        var (one, two) = (new SdlPlacements(_folder), new SdlPlacements(_folder));
        Assert.IsNull(one.Find("a"));
        Assert.IsNull(two.Find("a"));
        one.Keep("a", new SdlPlacement(1, 1, new SizeF64(10, 10), false));
        two.Keep("b", new SdlPlacement(2, 2, new SizeF64(20, 20), false));
        var all = new SdlPlacements(_folder);
        Assert.IsNotNull(all.Find("a"));
        Assert.IsNotNull(all.Find("b"));
    }

    [TestMethod]
    public void TwoInstances_WithTheSameWindow_KeepTheLastPlace()
    {
        var place = new SdlPlacement(120, 90, new SizeF64(300, 200), false);
        var (one, two) = (new SdlPlacements(_folder), new SdlPlacements(_folder));
        one.Keep("main", place);
        two.Keep("main", place with { X = 250 });

        // This instance has written the same before, and the file has another place now.
        one.Keep("main", place);
        Assert.AreEqual(place, new SdlPlacements(_folder).Find("main"));
    }

    [TestMethod]
    [Timeout(30_000)]
    public void InstancesThatCloseAtTheSameTime_LoseNoWindow()
    {
        const int instances = 6, windows = 15;
        using var start = new Barrier(instances);
        var threads = Enumerable.Range(0, instances).Select(instance => new Thread(() =>
        {
            var placements = new SdlPlacements(_folder);
            start.SignalAndWait();
            for (var i = 0; i < windows; i++)
            {
                placements.Keep($"{instance}-{i}", new SdlPlacement(instance, i, new SizeF64(300, 200), false));
            }
        })).ToArray();
        Array.ForEach(threads, static thread => thread.Start());
        Array.ForEach(threads, static thread => thread.Join());
        Assert.HasCount(instances * windows, System.IO.File.ReadAllLines(File));
        Assert.IsEmpty(Directory.GetFiles(_folder, "*.tmp"));
    }

    [TestMethod]
    [Timeout(30_000)]
    public void InstanceThatHangs_StopsNoOther()
    {
        Directory.CreateDirectory(_folder);
        using var held = new FileStream(File + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        new SdlPlacements(_folder).Keep("main", new SdlPlacement(1, 2, new SizeF64(3, 4), false));
        Assert.IsLessThan(5000, watch.ElapsedMilliseconds);
        Assert.IsNotNull(new SdlPlacements(_folder).Find("main"));
    }

    [TestMethod]
    public void FileThatCannotBeReplaced_LeavesNoOther()
    {
        Directory.CreateDirectory(File);
        new SdlPlacements(_folder).Keep("main", new SdlPlacement(1, 2, new SizeF64(3, 4), false));
        Assert.IsEmpty(Directory.GetFiles(_folder, "*.tmp"));
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("a")]
    [DataRow("a 1 2 3 4")]
    [DataRow("a 1 2 NaN 4 0")]
    [DataRow("a 1 2 -3 4 0")]
    [DataRow("a 1 2 1e300 4 0")]
    [DataRow("a 99999999999 2 3 4 0")]
    [DataRow("a 1,5 2 3 4 0")]
    [DataRow("a 1 2 3 4 2")]
    [DataRow("a 1 2 3 4 broken")]
    [DataRow("a 1 2 3 4 ")]
    public void LineThatIsBroken_IsLeftOut(string line)
    {
        Directory.CreateDirectory(_folder);
        System.IO.File.WriteAllLines(File, [line, SdlPlacements.Format("good", new SdlPlacement(1, 2, new SizeF64(3, 4), false))]);
        var placements = new SdlPlacements(_folder);
        Assert.IsNull(placements.Find("a"));
        Assert.IsNotNull(placements.Find("good"));
    }

    [TestMethod]
    public void WithoutAFolder_NothingIsKept()
    {
        var placements = new SdlPlacements(null);
        placements.Keep("a", new SdlPlacement(1, 2, new SizeF64(3, 4), false));
        Assert.IsNull(placements.Find("a"));

        // The folder is a file.
        System.IO.File.WriteAllText(_folder, "");
        placements = new SdlPlacements(_folder);
        placements.Keep("a", new SdlPlacement(1, 2, new SizeF64(3, 4), false));
        System.IO.File.Delete(_folder);
    }

    [TestMethod]
    [Timeout(30_000)]
    public void Window_OpensWhereItWasClosed()
    {
        var request = new WindowRequest("Test", new SizeF64(300, 200)) { Key = "main" };
        Run(request, window =>
        {
            Assert.AreEqual(new SizeF64(300, 200), window.Size);
            SDL.SetWindowPosition(window.NativeWindow, 120, 90);
            SDL.SetWindowSize(window.NativeWindow, 340, 210);
        });
        Run(request, window =>
        {
            Assert.AreEqual(new SizeF64(340, 210), window.Size);
            SDL.GetWindowPosition(window.NativeWindow, out var x, out var y);
            Assert.AreEqual((120, 90), (x, y));
        });

        // What the content needs counts more than the last size.
        Run(request with { SizeToContent = true }, static window => Assert.AreEqual(new SizeF64(300, 200), window.Size));

        // Another window, and one without a name, know nothing of it.
        Run(request with { Key = "other" }, static window => Assert.AreEqual(new SizeF64(300, 200), window.Size));
        Run(request with { Key = null }, static window => Assert.AreEqual(new SizeF64(300, 200), window.Size));
        Assert.HasCount(2, System.IO.File.ReadAllLines(File));
    }

    [TestMethod]
    [Timeout(30_000)]
    public void WindowOnADisplayThatIsGone_OpensOnAnother()
    {
        var placements = new SdlPlacements(_folder);
        placements.Keep("main", new SdlPlacement(-5000, 300, new SizeF64(340, 210), false));
        Run(new WindowRequest("Test", new SizeF64(300, 200)) { Key = "main" }, static window =>
        {
            SDL.GetWindowPosition(window.NativeWindow, out var x, out _);
            Assert.IsGreaterThanOrEqualTo(0, x);
            Assert.AreEqual(new SizeF64(340, 210), window.Size);
        });
    }

    [TestMethod]
    [Timeout(30_000)]
    public void WindowThatFillsTheDisplay_KeepsItsLastPlace()
    {
        var place = new SdlPlacement(120, 90, new SizeF64(340, 210), IsMaximized: true);
        new SdlPlacements(_folder).Keep("main", place);
        Run(new WindowRequest("Test", new SizeF64(300, 200)) { Key = "main", State = WindowState.FullScreen }, static _ => { });
        Assert.AreEqual(place with { IsMaximized = false }, new SdlPlacements(_folder).Find("main"));

        // One that never had a place opens where the system wants it, and not in the corner.
        var places = new List<(int X, int Y)>();
        Run(new WindowRequest("Test", new SizeF64(300, 200)) { Key = "new", State = WindowState.FullScreen }, static _ => { });
        foreach (var key in new[] { "new", "another" })
        {
            Run(new WindowRequest("Test", new SizeF64(300, 200)) { Key = key }, window =>
            {
                SDL.GetWindowPosition(window.NativeWindow, out var x, out var y);
                places.Add((x, y));
            });
        }

        Assert.AreEqual(places[1], places[0]);
    }

    [TestMethod]
    [DataRow(-400, 400, 1.0, false)]
    [DataRow(-400, 400, 2.0, true)] // 800 pixels, of which 400 are on the display
    [DataRow(-330, 400, 1.0, false)]
    [DataRow(-320, 400, 1.0, true)]
    [DataRow(920, 400, 2.0, true)]
    [DataRow(921, 400, 2.0, false)]
    public void Title_HasToBeOnTheDisplay(int x, double width, double scale, bool isOn)
        => Assert.AreEqual(isOn, SdlWindow.IsTitleOn(new SdlPlacement(x, 40, new SizeF64(width, 200), false), new SDL.Rect { X = 0, Y = 30, W = 1000, H = 700 }, scale));

    [TestMethod]
    [Timeout(30_000)]
    public void WindowThatIsSmallerNow_DoesNotOpenBesideTheDisplay()
    {
        // With its last size it would reach the display, and with the one of its content it does not.
        new SdlPlacements(_folder).Keep("main", new SdlPlacement(-800, 90, new SizeF64(960, 210), false));
        Run(new WindowRequest("Test", new SizeF64(100, 100)) { Key = "main", SizeToContent = true }, static window =>
        {
            SDL.GetWindowPosition(window.NativeWindow, out var x, out _);
            Assert.IsGreaterThanOrEqualTo(0, x);
        });
    }

    [TestMethod]
    [Timeout(30_000)]
    public void SizeThatIsNotAllowedNow_IsLimited()
    {
        new SdlPlacements(_folder).Keep("main", new SdlPlacement(10, 90, new SizeF64(90_000, 90_000), false));
        Run(new WindowRequest("Test", new SizeF64(100, 100)) { Key = "main", MaxSize = new SizeF64(400, 300) }, static window => Assert.AreEqual(new SizeF64(400, 300), window.Size));
    }

    private void Run(WindowRequest request, Action<SdlWindow> use)
    {
        using var test = new SdlFrameTests.Setup(TimeProvider.System, new ApplicationInfo(), request with { Key = null });
        var platform = (SdlPlatform)test.Platform;
        platform.Placements = new SdlPlacements(_folder);
        var window = (SdlWindow)platform.Create(request, test);
        window.Present(new WindowFrame { Picture = new PictureRecorder(), Metrics = window.Metrics!.Value });
        platform.Wait(false);
        use(window);
        platform.Wait(false);
        window.Dispose();
    }
}
